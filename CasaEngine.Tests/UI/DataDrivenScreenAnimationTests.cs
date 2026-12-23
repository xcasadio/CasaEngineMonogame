using System.Globalization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using MGUI.Core.UI.Animation;
using MGUI.Core.UI.Animation.Composition;
using MGUI.Core.UI.Animation.KeyFrames;
using MGUI.Core.UI.Animation.Targets;
using Microsoft.Xna.Framework;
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

    // When set, close_screen takes the screen off the stack as the real stack does (Hide), not only recording the call.
    private bool _closeHides;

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
            CloseScreen = screen =>
            {
                _calls.Add("close");
                if (_closeHides)
                {
                    screen.Hide();
                }
            },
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

        Assert.Contains("only 'play_sound', 'fade_screen', 'wait_fade', 'animate', 'wait_animations' and 'play_animation' can run when a screen opens.", error);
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

        Assert.Contains("only 'play_sound', 'fade_screen', 'animate', 'play_animation' and 'reset_setting' can come before a wait.", error);
    }

    // ---- Playback ----

    [Fact]
    public void PlayAnimation_DoesNotHoldTheList_TheNextActionRunsInTheSameFrame()
    {
        var envelope = Envelope(
            animations: new JArray(Animation("intro", FadeIn(duration: "00:00:02"))),
            commands: new JArray(Command("Play", Action("play_animation", "intro"), Action("play_sound", "Confirm"))));
        envelope["cancel_command"] = "Play";
        var screen = Build(envelope);
        var title = Element(screen, "lblTitle");
        Assert.Equal(1f, title.Opacity);

        screen.ReportCancel();
        screen.Update(Frame);

        Assert.Equal(new[] { "sound:Confirm" }, _calls);
        Assert.Equal(0f, title.Opacity);
        Assert.False(screen.IsCommandSuspended);
    }

    [Fact]
    public void PlayAnimation_InTheOpenCommand_StartsWithTheFade_BeforeTheFirstFrame()
    {
        var envelope = Envelope(
            animations: new JArray(Animation("intro", FadeIn())),
            commands: new JArray(Command("Open", Fade(), Action("play_animation", "intro"))));
        envelope["on_open_command"] = "Open";

        var screen = Build(envelope);

        Assert.Equal(new[] { "fade:0.5" }, _calls);
        Assert.Equal(0f, Element(screen, "lblTitle").Opacity);
        Assert.Equal(1, _desktop.Animations.ActiveCount);
    }

    [Fact]
    public void TheAnimatedValue_AtHalfASecond_IsTheSame_At30And60FramesASecond()
    {
        float at30 = OpacityAfterHalfASecond(TimeSpan.FromSeconds(1.0 / 30.0), 15);
        float at60 = OpacityAfterHalfASecond(TimeSpan.FromSeconds(1.0 / 60.0), 30);

        Assert.Equal(0.5f, at30, 0.0001f);
        Assert.Equal(at30, at60, 0.0001f);
    }

    [Fact]
    public void ARestart_StartsOverFromTheBeginning_AndRunsTheCompletedCommandOnce_TwoSecondsLater()
    {
        var envelope = Envelope(
            animations: new JArray(Animation("intro", FadeIn(duration: "00:00:02"), completedCommand: "Exit")),
            commands: new JArray(Command("Play", Action("play_animation", "intro")), Command("Exit", Action("quit"))));
        envelope["cancel_command"] = "Play";
        var screen = Build(envelope);
        var title = Element(screen, "lblTitle");

        screen.ReportCancel();
        screen.Update(Frame);
        Advance(screen, TenthOfASecond, 10);
        Assert.Equal(0.5f, title.Opacity, 0.0001f);

        screen.ReportCancel();
        screen.Update(Frame);
        Assert.Equal(0f, title.Opacity);

        Advance(screen, TenthOfASecond, 19);
        Assert.Empty(_calls);
        Assert.Equal(0.95f, title.Opacity, 0.0001f);

        Advance(screen, TenthOfASecond, 1);
        Assert.Equal(new[] { "quit" }, _calls);

        Advance(screen, TenthOfASecond, 30);
        Assert.Equal(new[] { "quit" }, _calls);
    }

    [Fact]
    public void TheCompletedCommand_RunsWhenTheAnimationEnds()
    {
        var screen = Build(OpenedBy("intro", completedCommand: "Exit"));

        Advance(screen, TenthOfASecond, 9);
        Assert.Empty(_calls);

        Advance(screen, TenthOfASecond, 1);
        Assert.Equal(new[] { "quit" }, _calls);
    }

    [Fact]
    public void TheCompletedCommand_OfASequenceEndingWithANestedGroup_RunsAfterTheNestedGroupEnds()
    {
        // Half a second of delay, then a nested sequence played twice (0.2 s of fade, 0.2 s of delay): 1.3 s in all.
        var blink = new JObject
        {
            ["kind"] = "Sequence",
            ["element"] = "lblTitle",
            ["repeatCount"] = 1,
            ["children"] = new JArray(Property("Opacity", "Single", "0", "1", "00:00:00.2"), Delay("00:00:00.2")),
        };
        var root = new JObject { ["kind"] = "Sequence", ["children"] = new JArray(Delay("00:00:00.5"), blink) };
        var envelope = Envelope(
            animations: new JArray(Animation("intro", root, completedCommand: "Exit")),
            commands: new JArray(Command("Open", Action("play_animation", "intro")), Command("Exit", Action("quit"))));
        envelope["on_open_command"] = "Open";
        var screen = Build(envelope);

        Advance(screen, TenthOfASecond, 12);
        Assert.Empty(_calls);

        Advance(screen, TenthOfASecond, 1);
        Assert.Equal(new[] { "quit" }, _calls);
    }

    [Fact]
    public void TheCompletedCommand_IsDropped_WhileAnotherCommandWaitsForAFade()
    {
        var envelope = OpenedBy("intro", completedCommand: "Exit");
        ((JArray)envelope["ui_commands"]).Add(Command("Leave", Fade(), Action("wait_fade"), Action("change_world", "Level1.world")));
        envelope["cancel_command"] = "Leave";
        var screen = Build(envelope);

        _isFadeRunning = true;
        screen.ReportCancel();
        screen.Update(Frame);
        Assert.True(screen.IsCommandSuspended);

        Advance(screen, TenthOfASecond, 12);
        _isFadeRunning = false;
        Advance(screen, TenthOfASecond, 5);

        Assert.Equal(new[] { "fade:0.5", "world:Level1.world" }, _calls);
    }

    [Fact]
    public void ASlide_MovesTheNamedElement_ByElapsedTime()
    {
        var slide = Property("RenderTransform.Translation", "Vector2", "-100,0", "0,0", element: "lblTitle");
        var envelope = Envelope(
            animations: new JArray(Animation("intro", slide)),
            commands: new JArray(Command("Open", Action("play_animation", "intro"))));
        envelope["on_open_command"] = "Open";
        var screen = Build(envelope);

        Advance(screen, TenthOfASecond, 5);

        var translation = Element(screen, "lblTitle").RenderTransform.Translation;
        Assert.Equal(-50f, translation.X, 3);
        Assert.Equal(0f, translation.Y, 3);
    }

    [Fact]
    public void AnAnimationWrittenByATool_WithNoLiveElement_LoadsAndMovesTheNamedElement()
    {
        var envelope = Envelope(
            animations: new JArray(new JObject { ["name"] = "intro", ["animation"] = SlideWrittenByATool("lblTitle") }),
            commands: new JArray(Command("Open", Action("play_animation", "intro"))));
        envelope["on_open_command"] = "Open";
        var screen = Build(envelope);
        var title = Element(screen, "lblTitle");

        Advance(screen, TenthOfASecond, 1);
        Assert.Equal(-160f, title.RenderTransform.Translation.X, 3);

        Advance(screen, TenthOfASecond, 1);
        Assert.Equal(Vector2.Zero, title.RenderTransform.Translation);
    }

    [Fact]
    public void AnAnimationWrittenByATool_NamingAnElementTheXamlDoesNotDeclare_FailsTheLoad()
    {
        var error = LoadFails(Envelope(
            animations: new JArray(new JObject { ["name"] = "intro", ["animation"] = SlideWrittenByATool("logo") })));

        Assert.Contains("Animation 'intro': root/0: cannot resolve element 'logo'.", error);
    }

    [Fact]
    public void ARootThatNamesNoElement_PlaysOnTheWindow()
    {
        var envelope = Envelope(
            animations: new JArray(Animation("intro", Property("Opacity", "Single", "0", "1"))),
            commands: new JArray(Command("Open", Action("play_animation", "intro"))));
        envelope["on_open_command"] = "Open";
        var screen = Build(envelope);

        Advance(screen, TenthOfASecond, 5);

        Assert.Equal(0.5f, Assert.Single(screen.GetWindows()).Opacity, 3);
        Assert.Equal(1f, Element(screen, "lblTitle").Opacity);
    }

    [Fact]
    public void PlayAnimation_AfterTheCloseScreenOfItsOwnList_PlaysNothing()
    {
        var envelope = Envelope(
            animations: new JArray(Animation("intro", FadeIn())),
            commands: new JArray(Command("Leave", Action("close_screen"), Action("play_animation", "intro"))));
        envelope["cancel_command"] = "Leave";
        var screen = Build(envelope);
        _closeHides = true;

        screen.ReportCancel();
        screen.Update(Frame);

        Assert.Equal(new[] { "close" }, _calls);
        Assert.Equal(0, _desktop.Animations.ActiveCount);
        Assert.Equal(1f, Element(screen, "lblTitle").Opacity);
    }

    [Fact]
    public void TheCompletedCommand_IsDropped_WhenTheScreenIsNotAtTheTop()
    {
        var screen = Build(OpenedBy("intro", completedCommand: "Exit"));

        _isTop = false;
        Advance(screen, TenthOfASecond, 12);
        _isTop = true;
        Advance(screen, TenthOfASecond, 5);

        Assert.Empty(_calls);
    }

    [Fact]
    public void ClosingTheScreen_DuringPlayback_StopsTheAnimation_AndRunsNoCompletedCommand()
    {
        var screen = Build(OpenedBy("intro", completedCommand: "Exit"));
        var title = Element(screen, "lblTitle");
        var window = Assert.Single(screen.GetWindows());
        Advance(screen, TenthOfASecond, 5);
        Assert.Equal(1, _desktop.Animations.ActiveCount);

        screen.Hide();
        _desktop.Windows.Remove(window);

        Assert.Equal(0, _desktop.Animations.ActiveCount);
        Assert.Equal(1f, title.Opacity);

        for (int i = 0; i < 20; i++)
        {
            _desktop.Animations.Update(TenthOfASecond);
        }

        Assert.Empty(_calls);
        Assert.Equal(1f, title.Opacity);
    }

    [Fact]
    public void DisposingTheScreen_DuringPlayback_StopsTheAnimation_WithoutMGUIClosingTheWindow()
    {
        var screen = Build(OpenedBy("intro", completedCommand: "Exit"));
        var title = Element(screen, "lblTitle");
        Advance(screen, TenthOfASecond, 5);

        screen.Dispose();

        Assert.Equal(0, _desktop.Animations.ActiveCount);
        Assert.Equal(1f, title.Opacity);
    }

    [Fact]
    public void APlayingAnimation_DoesNotAllocate_PerFrame()
    {
        var storyboard = Storyboard(
            Property("Opacity", "Single", "0", "1", duration: "00:00:10", element: "lblTitle"),
            Property("RenderTransform.Translation", "Vector2", "-320,0", "0,0", duration: "00:00:10", element: "btnPlain"));
        var envelope = Envelope(
            animations: new JArray(Animation("intro", storyboard, completedCommand: "Exit")),
            commands: new JArray(Command("Open", Action("play_animation", "intro")), Command("Exit", Action("quit"))));
        envelope["on_open_command"] = "Open";
        var screen = Build(envelope);
        var step = TimeSpan.FromSeconds(1.0 / 60.0);
        Advance(screen, step, 10);
        var title = Element(screen, "lblTitle");
        float before = title.Opacity;

        long allocated = AllocationWindow.Start();
        for (int i = 0; i < 120; i++)
        {
            _desktop.Animations.Update(step);
            screen.Update(Frame);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - allocated);
        Assert.True(title.Opacity > before);
        Assert.Equal(3, _desktop.Animations.ActiveCount);
    }

    // ---- Helpers ----

    private static readonly TimeSpan TenthOfASecond = TimeSpan.FromSeconds(0.1);

    // Cached: GameTime is a class, and DataDrivenScreen.Update does not read it.
    private static readonly GameTime Frame = new();

    /// <summary>One frame of the game: the desktop's animation clock advances, then the screen updates.</summary>
    private void Advance(DataDrivenScreen screen, TimeSpan step, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            _desktop.Animations.Update(step);
            screen.Update(Frame);
        }
    }

    /// <summary>A screen whose open command plays <paramref name="name"/>, a one-second fade in of the title.</summary>
    private static JObject OpenedBy(string name, string completedCommand = null)
    {
        var envelope = Envelope(
            animations: new JArray(Animation(name, FadeIn(), completedCommand)),
            commands: new JArray(Command("Open", Action("play_animation", name)), Command("Exit", Action("quit"))));
        envelope["on_open_command"] = "Open";
        return envelope;
    }

    private float OpacityAfterHalfASecond(TimeSpan step, int frames)
    {
        (var desktop, _) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        var envelope = Envelope(
            animations: new JArray(Animation("intro", FadeIn())),
            commands: new JArray(Command("Open", Action("play_animation", "intro"))));
        envelope["on_open_command"] = "Open";
        var screen = Build(envelope, desktop);

        for (int i = 0; i < frames; i++)
        {
            desktop.Animations.Update(step);
            screen.Update(Frame);
        }

        return Element(screen, "lblTitle").Opacity;
    }

    /// <summary>The document a tool writes with no live element: a sequence whose slide, from 320 pixels to the left, lasts 0.2 s.</summary>
    private static JObject SlideWrittenByATool(string elementName)
    {
        UIPropertyAnimation<Vector2> slide = new(UIBuiltInAnimationTargets.Paths.RenderTransformTranslation)
        {
            From = new Vector2(-320f, 0f),
            To = Vector2.Zero,
            Duration = TimeSpan.FromSeconds(0.2),
        };
        var root = new UISequenceAnimation().Append(slide);
        return JObject.Parse(UIAnimationSerializer.Serialize(root, new Dictionary<UIAnimation, string> { [slide] = elementName }));
    }

    private static MGElement Element(DataDrivenScreen screen, string name)
    {
        Assert.True(Assert.Single(screen.GetWindows()).TryGetElementByName(name, out MGElement element));
        return element;
    }

    private void AddSound(string name)
    {
        var id = Guid.NewGuid();
        _soundIds[name] = id;
        _ownHolds.Add(_assets.Register(id, new SoundAsset { Name = name }));
    }

    private static JObject Envelope(JArray animations = null, JArray commands = null)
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

    private DataDrivenScreen Build(JObject envelope, MGDesktop desktop = null)
    {
        desktop ??= _desktop;
        var asset = new UIScreenAsset();
        asset.Load(envelope);
        asset.SourceXamlFile = "menu.xaml";

        var screen = new DataDrivenScreen(asset, _envelopePath, _context);
        desktop.Windows.Add(screen.BuildWindow(desktop));
        return screen;
    }

    private string LoadFails(JObject envelope)
        => Assert.Throws<InvalidOperationException>(() => Build(envelope)).Message;

    private static JObject Animation(string name, JObject root, string completedCommand = null)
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

    private static JObject Property(string path, string valueType, string from, string to, string duration = "00:00:01", string element = null)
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

    /// <summary>The title goes from transparent to opaque, linearly, in one second by default.</summary>
    private static JObject FadeIn(string duration = "00:00:01") => Property("Opacity", "Single", "0", "1", duration, element: "lblTitle");

    private static JObject Delay(string duration) => new() { ["kind"] = "Delay", ["duration"] = duration };

    private static JObject Command(string name, params JObject[] actions)
        => new() { ["name"] = name, ["actions"] = new JArray(actions) };

    private static JObject Action(string type, string target = null)
        => target == null ? new JObject { ["type"] = type } : new JObject { ["type"] = type, ["target"] = target };

    private static JObject Fade() => JObject.Parse("""
        { "type": "fade_screen", "layer": "AboveUI", "blend_mode": "Subtractive", "from": [ 0, 0, 0 ], "to": [ 255, 255, 255 ], "duration_seconds": 0.5 }
        """);
}
