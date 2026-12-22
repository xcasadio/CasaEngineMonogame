using System.Globalization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>
/// The named animations of a data-driven screen (<c>ui_animations</c>) and the <c>play_animation</c> action, on a
/// headless desktop with a recording context, as in <see cref="DataDrivenScreenTests"/>.
/// </summary>
public sealed class DataDrivenScreenAnimationTests : IDisposable
{
    private const string Markup = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core"
                Left="0" Top="0" Width="320" Height="200">
          <StackPanel Orientation="Vertical" Spacing="8" Padding="16">
            <TextBlock Name="lblTitle" Text="Menu" />
            <Button Name="btnPlain" Content="Plain" />
          </StackPanel>
        </Window>
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("data-driven-screen-animation-").FullName;
    private readonly string _envelopePath;
    private readonly List<string> _calls = new();
    private readonly AssetContentManager _assets = new();
    private readonly Dictionary<string, Guid> _soundIds = new();
    private readonly List<IDisposable> _ownHolds = new();
    private readonly MGDesktop _desktop;
    private readonly UIScreenActionContext _context;
    private bool _isTop = true;
    private bool _isFadeRunning;

    public DataDrivenScreenAnimationTests()
    {
        _envelopePath = Path.Combine(_root, "menu.uiscreen");
        File.WriteAllText(Path.Combine(_root, "menu.xaml"), Markup);
        (_desktop, _) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        AddSound("Confirm");

        _context = new UIScreenActionContext
        {
            ScreenExists = name => name == "Options",
            WorldExists = name => name == "Level1.world",
            AcquireSound = name => _assets.Acquire<SoundAsset>(_soundIds[name]),
            IsTopScreen = _ => _isTop,
            OpenScreen = name => _calls.Add($"open:{name}"),
            CloseScreen = _ => _calls.Add("close"),
            ChangeWorld = name => _calls.Add($"world:{name}"),
            PlaySound = sound => _calls.Add($"sound:{sound.Name}"),
            Quit = () => _calls.Add("quit"),
            StartFade = action => _calls.Add(string.Create(CultureInfo.InvariantCulture, $"fade:{action.DurationSeconds}")),
            IsFadeRunning = () => _isFadeRunning,
            HasUIInputMapping = true,
        };
    }

    public void Dispose()
    {
        foreach (var hold in _ownHolds)
        {
            hold.Dispose();
        }

        Directory.Delete(_root, recursive: true);
    }

    // ---- Checks at load ----

    [Fact]
    public void AnAnimationWithNoName_FailsTheLoad()
    {
        var error = LoadFails(Envelope(animations: new JArray(new JObject { ["animation"] = Document(FadeIn()) })));

        Assert.Contains("An animation in 'ui_animations' has no name.", error);
    }

    [Fact]
    public void AnAnimationDeclaredTwice_FailsTheLoad()
    {
        var error = LoadFails(Envelope(animations: new JArray(Animation("intro", FadeIn()), Animation("intro", FadeIn()))));

        Assert.Contains("Animation 'intro' is declared twice.", error);
    }

    [Fact]
    public void AnAnimationWithNoDocument_FailsTheLoad()
    {
        var error = LoadFails(Envelope(animations: new JArray(new JObject { ["name"] = "intro" })));

        Assert.Contains("Animation 'intro' has no 'animation' document.", error);
    }

    [Fact]
    public void ANodeNamingAnElementTheXamlDoesNotDeclare_FailsTheLoad()
    {
        var error = LoadFails(Envelope(animations: new JArray(Animation("intro", Property("Opacity", "Single", "0", "1", element: "title")))));

        Assert.Contains("Animation 'intro': root: cannot resolve element 'title'.", error);
    }

    [Fact]
    public void AnUnknownProperty_FailsTheLoad()
    {
        var error = LoadFails(Envelope(animations: new JArray(Animation("intro", Property("Glow", "Single", "0", "1")))));

        Assert.Contains("Animation 'intro': root: references unknown animation target 'Glow'.", error);
    }

    [Fact]
    public void APropertyTheNamedElementDoesNotHave_FailsTheLoad()
    {
        var error = LoadFails(Envelope(animations: new JArray(
            Animation("intro", Property("TextBlock.TextProgress", "Double", "0", "1", element: "btnPlain")))));

        Assert.Contains("Animation 'intro': root animates 'TextBlock.TextProgress', which element 'btnPlain', a MGButton, does not have.", error);
    }

    [Fact]
    public void APropertyTheParentGroupsElementDoesNotHave_FailsTheLoad()
    {
        var storyboard = Storyboard(Property("TextBlock.TextProgress", "Double", "0", "1"));
        storyboard["element"] = "btnPlain";

        var error = LoadFails(Envelope(animations: new JArray(Animation("intro", storyboard))));

        Assert.Contains("Animation 'intro': root/0 animates 'TextBlock.TextProgress', which element 'btnPlain', a MGButton, does not have.", error);
    }

    [Fact]
    public void APropertyTheWindowDoesNotHave_OnARootThatNamesNoElement_FailsTheLoad()
    {
        var error = LoadFails(Envelope(animations: new JArray(
            Animation("intro", Storyboard(Property("TextBlock.TextProgress", "Double", "0", "1"))))));

        Assert.Contains("Animation 'intro': root/0 animates 'TextBlock.TextProgress', which the window, a MGWindow, does not have.", error);
    }

    [Fact]
    public void APropertyTheParentGroupsElementHas_Loads()
    {
        var storyboard = Storyboard(Property("TextBlock.TextProgress", "Double", "0", "1"));
        storyboard["element"] = "lblTitle";

        Build(Envelope(animations: new JArray(Animation("intro", storyboard))));
    }

    [Fact]
    public void AnUnknownDocumentVersion_FailsTheLoad_NamingTheEnvelopeAndTheAnimation()
    {
        var document = Document(FadeIn());
        document["version"] = 99;

        var error = LoadFails(Envelope(animations: new JArray(new JObject { ["name"] = "intro", ["animation"] = document })));

        Assert.StartsWith($"UIScreen asset '{_envelopePath}': Animation 'intro': Unsupported animation document version 99", error);
    }

    [Fact]
    public void AnUnknownCompletedCommand_FailsTheLoad()
    {
        var error = LoadFails(Envelope(animations: new JArray(Animation("intro", FadeIn(), completedCommand: "leave"))));

        Assert.Contains("Animation 'intro' names completed command 'leave', which 'ui_commands' does not declare.", error);
    }

    [Fact]
    public void PlayAnimation_OfAnUndeclaredAnimation_FailsTheLoad()
    {
        var error = LoadFails(Envelope(commands: new JArray(Command("Play", Action("play_animation", "intro")))));

        Assert.Contains("Command 'Play' plays animation 'intro', which 'ui_animations' does not declare.", error);
    }

    [Fact]
    public void PlayAnimation_WithNoTarget_FailsTheLoad()
    {
        var error = LoadFails(Envelope(
            animations: new JArray(Animation("intro", FadeIn())),
            commands: new JArray(Command("Play", Action("play_animation")))));

        Assert.Contains("Command 'Play' has a 'play_animation' action with no target.", error);
    }

    [Fact]
    public void PlayAnimation_AfterAFade_InTheOpenCommand_Loads()
    {
        var envelope = Envelope(
            animations: new JArray(Animation("intro", FadeIn())),
            commands: new JArray(Command("Open", Fade(), Action("play_animation", "intro"))));
        envelope["on_open_command"] = "Open";

        Build(envelope);

        Assert.Equal(new[] { "fade:0.5" }, _calls);
    }

    [Fact]
    public void AnOpenCommandWithChangeWorld_ListsPlayAnimationAmongTheAllowedActions()
    {
        var envelope = Envelope(commands: new JArray(Command("Open", Action("change_world", "Level1.world"))));
        envelope["on_open_command"] = "Open";

        var error = LoadFails(envelope);

        Assert.Contains("only 'play_sound', 'fade_screen', 'wait_fade' and 'play_animation' can run when a screen opens.", error);
    }

    [Fact]
    public void PlayAnimation_BeforeAWaitFade_Loads()
    {
        Build(Envelope(
            animations: new JArray(Animation("intro", FadeIn())),
            commands: new JArray(Command("Play", Action("play_animation", "intro"), Fade(), Action("wait_fade")))));
    }

    [Fact]
    public void AWaitFadeAfterOpenScreen_ListsPlayAnimationAmongTheActionsAllowedBeforeIt()
    {
        var error = LoadFails(Envelope(commands: new JArray(Command("Play", Action("open_screen", "Options"), Action("wait_fade")))));

        Assert.Contains("only 'play_sound', 'fade_screen' and 'play_animation' can come before a wait.", error);
    }

    // ---- Helpers ----

    private void AddSound(string name)
    {
        var id = Guid.NewGuid();
        _soundIds[name] = id;
        _ownHolds.Add(_assets.Register(id, new SoundAsset { Name = name }));
    }

    private static JObject Envelope(JArray? animations = null, JArray? commands = null)
    {
        var envelope = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "menu",
            ["ui_commands"] = commands ?? new JArray(),
        };

        if (animations != null)
        {
            envelope["ui_animations"] = animations;
        }

        return envelope;
    }

    private DataDrivenScreen Build(JObject envelope)
    {
        var asset = new UIScreenAsset();
        asset.Load(envelope);
        asset.SourceXamlFile = "menu.xaml";

        var screen = new DataDrivenScreen(asset, _envelopePath, _context);
        _desktop.Windows.Add(screen.BuildWindow(_desktop));
        return screen;
    }

    private string LoadFails(JObject envelope)
        => Assert.Throws<InvalidOperationException>(() => Build(envelope)).Message;

    private static JObject Animation(string name, JObject root, string? completedCommand = null)
    {
        var animation = new JObject { ["name"] = name, ["animation"] = Document(root) };
        if (completedCommand != null)
        {
            animation["completed_command"] = completedCommand;
        }

        return animation;
    }

    private static JObject Document(JObject root) => new() { ["version"] = 1, ["root"] = root };

    private static JObject Storyboard(params JObject[] children)
        => new() { ["kind"] = "Storyboard", ["children"] = new JArray(children) };

    private static JObject Property(string path, string valueType, string from, string to, string duration = "00:00:01", string? element = null)
    {
        var node = new JObject
        {
            ["kind"] = "Property",
            ["path"] = path,
            ["valueType"] = valueType,
            ["duration"] = duration,
            ["from"] = from,
            ["to"] = to,
        };

        if (element != null)
        {
            node["element"] = element;
        }

        return node;
    }

    /// <summary>The title goes from transparent to opaque in one second, linearly.</summary>
    private static JObject FadeIn() => Property("Opacity", "Single", "0", "1", element: "lblTitle");

    private static JObject Command(string name, params JObject[] actions)
        => new() { ["name"] = name, ["actions"] = new JArray(actions) };

    private static JObject Action(string type, string? target = null)
        => target == null ? new JObject { ["type"] = type } : new JObject { ["type"] = type, ["target"] = target };

    private static JObject Fade() => JObject.Parse("""
        { "type": "fade_screen", "layer": "AboveUI", "blend_mode": "Subtractive", "from": [ 0, 0, 0 ], "to": [ 255, 255, 255 ], "duration_seconds": 0.5 }
        """);
}
