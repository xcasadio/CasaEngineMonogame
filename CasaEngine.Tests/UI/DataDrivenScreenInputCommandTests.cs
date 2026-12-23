using System.Globalization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>
/// The commands a data-driven screen runs on the press of a named input (<c>input_commands</c>), with fake
/// <see cref="UIScreenActionContext.InputExists"/> and <see cref="UIScreenActionContext.WasInputPressed"/> delegates,
/// on a headless desktop as in <see cref="DataDrivenScreenAnimationTests"/>.
/// </summary>
public sealed class DataDrivenScreenInputCommandTests : IDisposable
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

    private static readonly TimeSpan TenthOfASecond = TimeSpan.FromSeconds(0.1);

    // Cached: GameTime is a class, and DataDrivenScreen.Update does not read it.
    private static readonly GameTime Frame = new();

    private readonly string _root = Directory.CreateTempSubdirectory("data-driven-screen-input-").FullName;
    private readonly string _envelopePath;
    private readonly List<string> _calls = new();
    private readonly AssetContentManager _assets = new();
    private readonly Dictionary<string, Guid> _soundIds = new();
    private readonly List<IDisposable> _ownHolds = new();

    // The entries of the fake UI input mapping, and those pressed on the current frame.
    private readonly HashSet<string> _mappedInputs = new(StringComparer.Ordinal) { "start", "select", "Submit" };
    private readonly HashSet<string> _pressedInputs = new(StringComparer.Ordinal);

    private readonly MGDesktop _desktop;
    private readonly UIScreenActionContext _context;
    private bool _isTop = true;
    private bool _isFadeRunning;

    public DataDrivenScreenInputCommandTests()
    {
        _envelopePath = Path.Combine(_root, "menu.uiscreen");
        File.WriteAllText(Path.Combine(_root, "menu.xaml"), Markup);
        (_desktop, _) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        AddSound("Confirm");
        _context = NewContext(withMapping: true);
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
    public void InputCommands_InAProjectWithNoUIInputMapping_FailTheLoad()
    {
        var error = LoadFails(Envelope(Input("start", "Exit")), NewContext(withMapping: false));

        Assert.Contains("'input_commands' needs a project with a UIInputMapping", error);
    }

    [Fact]
    public void AnInputCommandWithNoInput_FailsTheLoad()
    {
        var error = LoadFails(Envelope(Input("", "Exit")));

        Assert.Contains("input_commands[0] names no input.", error);
    }

    [Fact]
    public void AnInputTheUIInputMappingDoesNotDeclare_FailsTheLoad()
    {
        var error = LoadFails(Envelope(Input("pause", "Exit")));

        Assert.Contains("'input_commands' names input 'pause', which the UI input mapping does not declare.", error);
    }

    [Fact]
    public void ANavigationInput_FailsTheLoad_EvenWhenTheMappingDeclaresIt()
    {
        var error = LoadFails(Envelope(Input("Submit", "Exit")));

        Assert.Contains("navigation actions cannot run an input command.", error);
    }

    [Fact]
    public void AnInputCommandWithNoCommand_FailsTheLoad()
    {
        var error = LoadFails(Envelope(Input("start", "")));

        Assert.Contains("'input_commands' gives input 'start' no command.", error);
    }

    [Fact]
    public void AnInputCommandNamingAnUndeclaredCommand_FailsTheLoad()
    {
        var error = LoadFails(Envelope(Input("start", "Leave")));

        Assert.Contains("'input_commands' gives input 'start' command 'Leave', which 'ui_commands' does not declare.", error);
    }

    [Fact]
    public void AnEnvelopeWithNoInputCommands_LoadsInAProjectWithNoUIInputMapping()
    {
        Build(Envelope(), NewContext(withMapping: false));
    }

    // ---- Runs ----

    [Fact]
    public void APress_RunsTheCommandOnce()
    {
        var screen = Build(Envelope(Input("start", "Exit")));

        // The frame that opened the screen, which reads no input command.
        screen.Update(Frame);

        _pressedInputs.Add("start");
        screen.Update(Frame);

        Assert.Equal(new[] { "quit" }, _calls);
    }

    [Fact]
    public void APress_OnTheFrameTheScreenOpens_RunsNothing_UntilItIsPressedAgain()
    {
        var screen = Build(Envelope(Input("start", "Exit")));

        // A screen opened by a command gets its first Update on the frame of the press that ran that command.
        _pressedInputs.Add("start");
        screen.Update(Frame);
        _pressedInputs.Clear();
        screen.Update(Frame);
        Assert.Empty(_calls);

        _pressedInputs.Add("start");
        screen.Update(Frame);

        Assert.Equal(new[] { "quit" }, _calls);
    }

    [Fact]
    public void AHeldInput_DoesNotRunTheCommandAgain()
    {
        var screen = Build(Envelope(Input("start", "Exit")));

        // The frame that opened the screen, which reads no input command.
        screen.Update(Frame);

        _pressedInputs.Add("start");
        screen.Update(Frame);

        // Held: the UI input mapping reports the press on its first frame only.
        _pressedInputs.Clear();
        for (int i = 0; i < 10; i++)
        {
            screen.Update(Frame);
        }

        Assert.Equal(new[] { "quit" }, _calls);
    }

    [Fact]
    public void EachInput_RunsItsOwnCommand()
    {
        var screen = Build(Envelope(Input("start", "Exit"), Input("select", "Ping")));

        // The frame that opened the screen, which reads no input command.
        screen.Update(Frame);

        _pressedInputs.Add("select");
        screen.Update(Frame);

        Assert.Equal(new[] { "sound:Confirm" }, _calls);
    }

    [Fact]
    public void TwoEntriesOnTheSameInput_RunTheFirstDeclaredCommandOnly()
    {
        var screen = Build(Envelope(Input("start", "Exit"), Input("start", "Ping")));

        // The frame that opened the screen, which reads no input command.
        screen.Update(Frame);

        _pressedInputs.Add("start");
        screen.Update(Frame);

        Assert.Equal(new[] { "quit" }, _calls);
    }

    [Fact]
    public void APress_RunsNothing_WhenAnotherScreenIsOnTop()
    {
        var screen = Build(Envelope(Input("start", "Exit")));

        // The frame that opened the screen, which reads no input command.
        screen.Update(Frame);

        _isTop = false;
        _pressedInputs.Add("start");
        screen.Update(Frame);
        _isTop = true;
        _pressedInputs.Clear();
        screen.Update(Frame);

        Assert.Empty(_calls);
    }

    [Fact]
    public void APress_RunsNothing_WhileAnotherCommandWaitsForAFade()
    {
        var envelope = Envelope(Input("start", "Exit"));
        ((JArray)envelope["ui_commands"]).Add(Command("Leave", Fade(), Action("wait_fade"), Action("change_world", "Level1.world")));
        envelope["cancel_command"] = "Leave";
        var screen = Build(envelope);

        _isFadeRunning = true;
        screen.ReportCancel();
        screen.Update(Frame);
        Assert.True(screen.IsCommandSuspended);

        _pressedInputs.Add("start");
        screen.Update(Frame);
        _pressedInputs.Clear();
        _isFadeRunning = false;
        screen.Update(Frame);
        screen.Update(Frame);

        Assert.Equal(new[] { "fade:0.5", "world:Level1.world" }, _calls);
    }

    [Fact]
    public void APressAndAnAnimationEnd_OnTheSameFrame_RunTheInputsCommand_AndDropTheCompletedCommand()
    {
        var envelope = Envelope(Input("start", "Ping"));
        envelope["ui_animations"] = new JArray(Animation("intro", FadeIn(), completedCommand: "Exit"));
        ((JArray)envelope["ui_commands"]).Add(Command("Open", Action("play_animation", "intro")));
        envelope["on_open_command"] = "Open";
        var screen = Build(envelope);
        Advance(screen, TenthOfASecond, 9);
        Assert.Empty(_calls);

        // One frame of the game: the desktop ends the animation while it updates, then the screen reads the press.
        _desktop.Animations.Update(TenthOfASecond);
        _pressedInputs.Add("start");
        screen.Update(Frame);
        _pressedInputs.Clear();
        Advance(screen, TenthOfASecond, 10);

        Assert.Equal(new[] { "sound:Confirm" }, _calls);
    }

    [Fact]
    public void AnAnimationEnd_WhileTheCommandOfAPressWaitsForAFade_IsDropped()
    {
        var envelope = Envelope(Input("start", "Leave"));
        envelope["ui_animations"] = new JArray(Animation("intro", FadeIn(), completedCommand: "Exit"));
        ((JArray)envelope["ui_commands"]).Add(Command("Open", Action("play_animation", "intro")));
        ((JArray)envelope["ui_commands"]).Add(Command("Leave", Fade(), Action("wait_fade"), Action("change_world", "Level1.world")));
        envelope["on_open_command"] = "Open";
        var screen = Build(envelope);
        Advance(screen, TenthOfASecond, 2);

        _isFadeRunning = true;
        _pressedInputs.Add("start");
        Advance(screen, TenthOfASecond, 1);
        _pressedInputs.Clear();
        Assert.True(screen.IsCommandSuspended);

        // The animation ends while Leave waits for its fade.
        Advance(screen, TenthOfASecond, 10);
        _isFadeRunning = false;
        Advance(screen, TenthOfASecond, 5);

        Assert.Equal(new[] { "fade:0.5", "world:Level1.world" }, _calls);
    }

    [Fact]
    public void AnAnimationEnd_WithNoPress_StillRunsTheCompletedCommand()
    {
        var envelope = Envelope(Input("start", "Ping"));
        envelope["ui_animations"] = new JArray(Animation("intro", FadeIn(), completedCommand: "Exit"));
        ((JArray)envelope["ui_commands"]).Add(Command("Open", Action("play_animation", "intro")));
        envelope["on_open_command"] = "Open";
        var screen = Build(envelope);

        Advance(screen, TenthOfASecond, 10);

        Assert.Equal(new[] { "quit" }, _calls);
    }

    [Fact]
    public void AnAnimationEnd_WhileTheScreenIsFrozenUnderAModalOne_IsDropped()
    {
        var envelope = Envelope();
        envelope["ui_animations"] = new JArray(Animation("intro", FadeIn(), completedCommand: "Exit"));
        ((JArray)envelope["ui_commands"]).Add(Command("Open", Action("play_animation", "intro")));
        envelope["on_open_command"] = "Open";
        var screen = Build(envelope);

        // Frozen: ScreenStack gives the screen no Update, only FollowFocusWhileFrozen.
        _isTop = false;
        for (int i = 0; i < 12; i++)
        {
            _desktop.Animations.Update(TenthOfASecond);
            screen.FollowFocusWhileFrozen();
        }

        _isTop = true;
        Advance(screen, TenthOfASecond, 5);

        Assert.Empty(_calls);
    }

    [Fact]
    public void InputCommands_DoNotAllocate_PerFrame()
    {
        var screen = Build(Envelope(Input("start", "Exit"), Input("select", "Ping")));
        screen.Update(Frame);

        long allocated = AllocationWindow.Start();
        for (int i = 0; i < 120; i++)
        {
            screen.Update(Frame);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - allocated);
        Assert.Empty(_calls);
    }

    // ---- Helpers ----

    private UIScreenActionContext NewContext(bool withMapping) => new()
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
        HasUIInputMapping = withMapping,
        InputExists = withMapping ? _mappedInputs.Contains : null,
        WasInputPressed = withMapping ? _pressedInputs.Contains : null,
    };

    /// <summary>One frame of the game: the desktop's animation clock advances, then the screen updates.</summary>
    private void Advance(DataDrivenScreen screen, TimeSpan step, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            _desktop.Animations.Update(step);
            screen.Update(Frame);
        }
    }

    private void AddSound(string name)
    {
        var id = Guid.NewGuid();
        _soundIds[name] = id;
        _ownHolds.Add(_assets.Register(id, new SoundAsset { Name = name }));
    }

    /// <summary>An envelope with the commands Exit (quit) and Ping (a sound), and these input commands.</summary>
    private static JObject Envelope(params JObject[] inputCommands)
    {
        var envelope = new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "menu",
            ["ui_commands"] = new JArray(Command("Exit", Action("quit")), Command("Ping", Action("play_sound", "Confirm"))),
        };

        if (inputCommands.Length > 0)
        {
            envelope["input_commands"] = new JArray(inputCommands);
        }

        return envelope;
    }

    private DataDrivenScreen Build(JObject envelope, UIScreenActionContext context = null)
    {
        var asset = new UIScreenAsset();
        asset.Load(envelope);
        asset.SourceXamlFile = "menu.xaml";

        var screen = new DataDrivenScreen(asset, _envelopePath, context ?? _context);
        _desktop.Windows.Add(screen.BuildWindow(_desktop));
        return screen;
    }

    private string LoadFails(JObject envelope, UIScreenActionContext context = null)
        => Assert.Throws<InvalidOperationException>(() => Build(envelope, context)).Message;

    private static JObject Input(string input, string command) => new() { ["input"] = input, ["command"] = command };

    private static JObject Animation(string name, JObject root, string completedCommand)
        => new() { ["name"] = name, ["animation"] = new JObject { ["version"] = 1, ["root"] = root }, ["completed_command"] = completedCommand };

    /// <summary>The title goes from transparent to opaque, linearly, in one second.</summary>
    private static JObject FadeIn() => new()
    {
        ["kind"] = "Property",
        ["path"] = "Opacity",
        ["valueType"] = "Single",
        ["duration"] = "00:00:01",
        ["from"] = "0",
        ["to"] = "1",
        ["element"] = "lblTitle",
    };

    private static JObject Command(string name, params JObject[] actions)
        => new() { ["name"] = name, ["actions"] = new JArray(actions) };

    private static JObject Action(string type, string target = null)
        => target == null ? new JObject { ["type"] = type } : new JObject { ["type"] = type, ["target"] = target };

    private static JObject Fade() => JObject.Parse("""
        { "type": "fade_screen", "layer": "AboveUI", "blend_mode": "Subtractive", "from": [ 0, 0, 0 ], "to": [ 255, 255, 255 ], "duration_seconds": 0.5 }
        """);
}
