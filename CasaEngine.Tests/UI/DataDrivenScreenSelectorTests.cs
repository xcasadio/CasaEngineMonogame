using CasaEngine.Engine.Input;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.UserSettings;
using CasaEngine.Tests.UserSettings;
using MGUI.Core.UI;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;
using ButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Tests.UI;

/// <summary>
/// The <c>selectors</c> of data-driven screens (ADR-0407) through the frame <c>UIRoot</c> runs: the real
/// <see cref="UINavigationInput"/> reads the keyboard, then the real <see cref="ScreenStack"/> updates its screens.
/// </summary>
public sealed partial class DataDrivenScreenSelectorTests : IDisposable
{
    private const string Markup = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="640" Height="480">
          <StackPanel Orientation="Vertical">
            <Button Name="rowSound" Content="Sound" />
            <Button Name="rowPlayer" Content="Player" />
            <Button Name="rowBusy" Content="Busy" CommandName="Ping" />
            <Button Name="rowOff" Content="Off" IsEnabled="False" />
            <StackPanel Name="group" Orientation="Horizontal">
              <TextBlock Name="focusOn" Text="Focus" />
              <TextBlock Name="stereoOn" Visibility="Hidden" Text="Stereo" />
              <TextBlock Name="monoOn" Visibility="Hidden" Text="Mono" />
              <TextBlock Name="oneOn" Visibility="Hidden" Text="One" />
              <TextBlock Name="twoOn" Visibility="Hidden" Text="Two" />
              <Button Name="pickOne" Content="1" />
              <Button Name="pickTwo" Content="2" />
            </StackPanel>
          </StackPanel>
        </Window>
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("data-driven-selector-").FullName;
    private readonly List<string> _calls = new();
    private readonly Dictionary<IUIScreen, MGWindow> _windows = new();
    private readonly UserSettingsService _settings = new();
    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly ScreenStack _stack = new(null);
    private readonly UINavigationInput _navigation;
    private readonly HashSet<int> _gamePads = new();
    private readonly ScreenMemory _memory = new();
    private bool _isFadeRunning;
    private int _frame;

    public DataDrivenScreenSelectorTests()
    {
        File.WriteAllText(Path.Combine(_root, "screen.xaml"), Markup);
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        _navigation = new UINavigationInput(_desktop, Mapping()) { CancelNotHandled = () => (_stack.Top as DataDrivenScreen)?.ReportCancel() };
        _settings.Declare(UserSettingsAssetTests.Load("""
            [ { "name": "audio.output", "type": "choice", "values": [ "stereo", "mono" ], "default": "mono" },
              { "name": "game.hints", "type": "boolean", "default": true } ]
            """));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    // ---- Checks at load ----

    [Theory]
    [InlineData("""{ "setting": "audio.output" }""", "selectors[0] names no element")]
    [InlineData("""{ "element": "nobody", "setting": "audio.output" }""", "The selector of 'nobody' names element 'nobody', which the XAML does not declare")]
    [InlineData("""{ "element": "oneOn", "setting": "audio.output" }""", "cannot take the focus")]
    [InlineData("""{ "element": "rowSound", "options": [ { "value": "a" }, { "value": "b" } ] }""", "either a 'setting' or a 'state'")]
    [InlineData("""{ "element": "rowSound", "state": "s", "setting": "audio.output", "options": [ { "value": "a" }, { "value": "b" } ] }""", "either a 'setting' or a 'state'")]
    [InlineData("""{ "element": "rowSound", "state": "s" }""", "at least two options, but has 0")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a" } ] }""", "at least two options, but has 1")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a" }, { "marker": "oneOn" } ] }""", "option 1 has no value")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a" }, { "value": "a" } ] }""", "the option 'a' twice")]
    [InlineData("""{ "element": "rowSound", "setting": "video.mode", "options": [ { "value": "a" }, { "value": "b" } ] }""", "'video.mode', which the project does not declare")]
    [InlineData("""{ "element": "rowSound", "setting": "audio.output", "options": [ { "value": "stereo" }, { "value": "quad" } ] }""", "the option 'quad', which the setting 'audio.output' does not permit (permitted: stereo, mono)")]
    [InlineData("""{ "element": "rowSound", "setting": "game.hints", "options": [ { "value": "on" }, { "value": "true" } ] }""", "the option 'on', which the setting 'game.hints' does not permit")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a", "marker": "nobody" }, { "value": "b" } ] }""", "option 'a' names marker 'nobody', which the XAML does not declare")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a", "marker": "oneOn" }, { "value": "b", "marker": "oneOn" } ] }""", "option 'b' names marker 'oneOn', which another option or 'focus_markers' already shows and hides")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a", "marker": "focusOn" }, { "value": "b" } ] }""", "option 'a' names marker 'focusOn', which another option or 'focus_markers'")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a", "marker": "rowSound" }, { "value": "b" } ] }""", "which is 'rowSound' or contains it")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a", "marker": "group" }, { "value": "b", "button": "pickOne" } ] }""", "which is 'pickOne' or contains it")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a", "button": "nobody" }, { "value": "b" } ] }""", "names button 'nobody', which the XAML does not declare")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a", "button": "oneOn" }, { "value": "b" } ] }""", "names button 'oneOn', which is a MGTextBlock")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a", "button": "rowBusy" }, { "value": "b" } ] }""", "names button 'rowBusy', which already runs the command 'Ping'")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a", "button": "pickOne" }, { "value": "b", "button": "pickOne" } ] }""", "option 'b' names button 'pickOne', which is a selector or already chooses another option")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a", "button": "rowSound" }, { "value": "b" } ] }""", "names button 'rowSound', which is a selector")]
    [InlineData("""{ "element": "rowSound", "state": "s", "options": [ { "value": "a", "command": "Nothing" }, { "value": "b" } ] }""", "names command 'Nothing', which 'ui_commands' does not declare")]
    [InlineData("""{ "element": "rowBusy", "state": "s", "options": [ { "value": "a", "command": "Quit" }, { "value": "b" } ] }""", "the button of its selector already runs the command 'Ping'")]
    public void AWrongSelector_FailsTheLoad_NamingTheEnvelopeAndTheProblem(string selector, string expected)
    {
        string error = LoadFails(Envelope(selector));

        Assert.Contains("menu.uiscreen", error);
        Assert.Contains(expected, error);
    }

    [Theory]
    [InlineData("rowPlayer", "which is 'rowPlayer' of a selector or contains it")]
    [InlineData("group", "which is 'pickOne' of a selector or contains it")]
    public void AFocusMarkerThatWouldHideASelector_FailsTheLoad(string marker, string expected)
    {
        var envelope = Envelope(Player);
        envelope["focus_markers"]![0]!["marker"] = marker;

        Assert.Contains(expected, LoadFails(envelope));
    }

    [Fact]
    public void ASettingWithAValueNoOptionShows_FailsTheLoad()
    {
        _settings.Declare(UserSettingsAssetTests.Load("""[ { "name": "speed", "type": "choice", "values": [ "a", "b", "c" ], "default": "a" } ]"""));

        string error = LoadFails(Envelope("""{ "element": "rowSound", "setting": "speed", "options": [ { "value": "a" }, { "value": "b" } ] }"""));

        Assert.Contains("The selector of 'rowSound' has no option for the value 'c' of the setting 'speed'", error);
    }

    [Theory]
    [InlineData("rowSound", "other", "Two selectors are on the element 'rowSound'")]
    [InlineData("rowPlayer", "s", "Two selectors have the state 's'")]
    public void TwoSelectorsOnOneThing_FailTheLoad(string element, string state, string expected)
    {
        const string options = """ "options": [ { "value": "a" }, { "value": "b" } ] """;

        string error = LoadFails(Envelope($$"""{ "element": "rowSound", "state": "s", {{options}} }""", $$"""{ "element": "{{element}}", "state": "{{state}}", {{options}} }"""));

        Assert.Contains(expected, error);
    }

    [Fact]
    public void ASelector_NeedsAUIInputMapping_AndASettingNeedsAProjectWithSettings()
    {
        Assert.Contains("'selectors' needs a project with a UIInputMapping", LoadFails(Envelope(Sound), Context(hasMapping: false)));
        Assert.Contains("the project declares no player settings", LoadFails(Envelope(Sound), Context(hasSettings: false)));
        Open(Envelope(Player), Context(hasSettings: false));
    }

    // ---- The value shown ----

    [Fact]
    public void AScreen_OpensWithTheActiveValue_AndTheFirstOptionOfAState()
    {
        var screen = Open(Envelope(Sound, Player));

        Assert.Equal("mono one", Shown(screen));
        Assert.Equal(Visibility.Hidden, Element(screen, "stereoOn").Visibility);
    }

    [Fact]
    public void AValueChangedElsewhere_IsShownAtOnce_UntilTheScreenCloses()
    {
        var screen = Open(Envelope(Sound, Player));

        _settings.SetValue("audio.output", "stereo");
        Assert.Equal("stereo one", Shown(screen));

        _settings.Save();
        _settings.SetValue("audio.output", "mono");
        _settings.Reload();
        Assert.Equal("stereo one", Shown(screen));

        Close(screen);
        _settings.SetValue("audio.output", "mono");
        Assert.Equal("stereo one", Shown(screen));
    }

    // ---- Left, right and the mouse ----

    [Theory]
    [InlineData("all")]
    [InlineData("vertical")]
    public void LeftAndRight_ChangeTheFocusedSelector_AndLoop_WithoutMovingTheFocus(string directions)
    {
        var envelope = Envelope(Sound, Player);
        envelope["navigation_directions"] = directions;
        var screen = Open(envelope);
        Assert.Same(Element(screen, "rowSound"), _desktop.FocusedKeyboardHandler);

        Tap(Keys.Right);
        Assert.Equal("stereo one", Shown(screen));
        Assert.Equal("stereo", _settings.GetValue("audio.output"));
        Tap(Keys.Left);
        Assert.Equal("mono one", Shown(screen));
        Assert.Same(Element(screen, "rowSound"), _desktop.FocusedKeyboardHandler);

        Tap(Keys.Down);
        Tap(Keys.Left);
        Assert.Equal("mono two", Shown(screen));
        Assert.Same(Element(screen, "rowPlayer"), _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void ASelectorThatDoesNotWrap_StopsAtItsEnds()
    {
        var player = JObject.Parse(Player);
        player["element"] = "rowSound";
        player["wrap"] = false;
        var screen = Open(Envelope(player.ToString()));

        Tap(Keys.Left);
        Assert.Equal("one", Shown(screen));
        Tap(Keys.Right);
        Tap(Keys.Right);
        Assert.Equal("two", Shown(screen));
    }

    [Fact]
    public void AHeldDirection_RepeatsAsTheMappingSays()
    {
        int changes = 0;
        _settings.SettingChanged += _ => changes++;
        Open(Envelope(Sound));

        Frames(1, Keys.Right);
        Assert.Equal(1, changes);
        Frames(120, Keys.Right);

        Assert.InRange(changes, 3, 60);
    }

    [Fact]
    public void AnElementThatIsNoSelector_KeepsTheNavigationOfTheScreen()
    {
        var envelope = Envelope(Sound, Player);
        envelope["default_focus"] = "pickOne";
        var screen = Open(envelope);

        Tap(Keys.Right);

        Assert.Same(Element(screen, "pickTwo"), _desktop.FocusedKeyboardHandler);
        Assert.Equal("mono one", Shown(screen));
    }

    [Fact]
    public void LeftAndRight_ChangeNothing_WhileACommandWaits()
    {
        var envelope = Envelope(Sound);
        ((JArray)envelope["ui_commands"]).Add(JObject.Parse("""
            { "name": "Leave", "actions": [
              { "type": "fade_screen", "layer": "AboveUI", "blend_mode": "Subtractive", "from": [ 0, 0, 0 ], "to": [ 255, 255, 255 ], "duration_seconds": 0.5 },
              { "type": "wait_fade" } ] }
            """));
        envelope["cancel_command"] = "Leave";
        var screen = Open(envelope);
        Tap(Keys.X);
        Assert.True(screen.IsCommandSuspended);

        Tap(Keys.Right);
        Assert.Equal("mono", Shown(screen));

        _isFadeRunning = false;
        Frames(2);
        Tap(Keys.Right);
        Assert.Equal("stereo", Shown(screen));
    }

    [Fact]
    public void AScreenUnderAnotherOne_KeepsItsValues()
    {
        var below = Open(Envelope(Player));
        Element(below, "rowPlayer").Focus(KeyboardFocusSource.Programmatic);
        Frames(2);
        var above = Build(Envelope());
        _stack.PushBuilt(above);

        Tap(Keys.Right);

        Assert.Equal("one", Shown(below));
    }

    [Fact]
    public void AClickOnTheButtonOfAnOption_ChoosesIt_WhenTheScreenIsAtTheTop()
    {
        var screen = Open(Envelope(Player));

        Click(screen, "pickTwo");
        Assert.Equal("two", Shown(screen));

        _stack.PushBuilt(Build(Envelope()));
        Click(screen, "pickOne");
        Assert.Equal("two", Shown(screen));
    }

    // ---- Options with a command or a condition ----

    [Fact]
    public void AnUnavailableOption_IsSkipped_UntilItsGamepadIsConnected()
    {
        var screen = Open(Envelope(PlayerWithGamePads));

        Tap(Keys.Right);
        Assert.Equal("one", Shown(screen));
        Click(screen, "pickTwo");
        Assert.Equal("one", Shown(screen));

        _gamePads.Add(2);
        Tap(Keys.Right);
        Assert.Equal("two", Shown(screen));
    }

    [Fact]
    public void AnUnavailableOption_InTheMiddle_IsJumpedOver()
    {
        var screen = Open(Envelope("""
            { "element": "rowSound", "state": "s", "wrap": false, "options": [
              { "value": "a", "marker": "oneOn" },
              { "value": "b", "marker": "twoOn", "available_when": { "gamepad_connected": 4 } },
              { "value": "c", "marker": "monoOn" } ] }
            """));

        Tap(Keys.Right);
        Assert.Equal("mono", Shown(screen));
        Tap(Keys.Left);
        Assert.Equal("one", Shown(screen));
    }

    [Fact]
    public void Confirming_RunsTheCommandOfTheChosenOption_OnlyWhileItIsAvailable()
    {
        _gamePads.Add(2);
        var screen = Open(Envelope(PlayerWithGamePads));

        Tap(Keys.Z);
        Assert.Equal(new[] { "open:Other" }, _calls);

        Tap(Keys.Right);
        Tap(Keys.Z);
        Assert.Equal(new[] { "open:Other", "quit" }, _calls);

        _gamePads.Clear();
        Tap(Keys.Z);
        Assert.Equal(2, _calls.Count);
        Assert.Equal("two", Shown(screen));
    }

    [Fact]
    public void ASelectorWithNoOptionCommand_LeavesTheCommandOfItsButton()
    {
        var envelope = Envelope("""{ "element": "rowBusy", "state": "s", "options": [ { "value": "a" }, { "value": "b" } ] }""");
        envelope["default_focus"] = "rowBusy";
        Open(envelope);

        Tap(Keys.Z);

        Assert.Equal(new[] { "open:Other" }, _calls);
    }

    [Fact]
    public void AConditionOnAGamepad_NeedsAHostThatReadsThem()
        => Assert.Contains("option 'two' asks for a gamepad, but this host reads none", LoadFails(Envelope(PlayerWithGamePads), Context(readsGamePads: false)));

    [Fact]
    public void AClickLeftWhenAModalScreenFreezesThisOne_IsDropped()
    {
        var screen = Open(Envelope(Player));
        Assert.True(((MGButton)Element(screen, "pickTwo")).TryHandleNavigationAction(UINavigationAction.Submit));
        var modal = Envelope();
        modal["is_modal"] = true;
        var above = Open(modal);
        Close(above);

        Frames(3);

        Assert.Equal("one", Shown(screen));
    }

    [Fact]
    public void AScreenWithSelectorsAndMemory_AllocatesNothingInItsUpdate()
    {
        var screen = Open(Remembering(Sound, Player));
        var time = new GameTime();
        for (int i = 0; i < 10; i++)
        {
            screen.Update(time);
        }

        long allocated = AllocationWindow.Start();
        for (int i = 0; i < 120; i++)
        {
            screen.Update(time);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - allocated);
    }

    [Fact]
    public void ASelector_AllocatesNothingPerFrame()
    {
        Open(Envelope(Sound, Player));
        Assert.True(_stack.IsHorizontalCaptured);
        var time = TimeSpan.FromSeconds(60);
        Func<KeyButton, bool> isHeld = static _ => false;

        for (int i = 0; i < 10; i++)
        {
            Read(i);
        }

        long allocated = AllocationWindow.Start();
        for (int i = 10; i < 130; i++)
        {
            Read(i);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - allocated);

        void Read(int frame)
        {
            _navigation.IsHorizontalCaptured = _stack.IsHorizontalCaptured;
            _navigation.Update(time + TimeSpan.FromMilliseconds(16 * frame), isHeld);
        }
    }

    // ---- Memory ----

    [Fact]
    public void AScreenThatRemembers_FindsItsFocusAndItsStatesAgain()
    {
        var envelope = Remembering(Sound, Player);
        var screen = Open(envelope);
        Tap(Keys.Down);
        Tap(Keys.Right);
        Assert.Equal("mono two", Shown(screen));
        Close(screen);
        _settings.SetValue("audio.output", "stereo");

        screen = Open(envelope);

        Assert.Same(Element(screen, "rowPlayer"), _desktop.FocusedKeyboardHandler);
        Assert.Equal("stereo two", Shown(screen));

        // A second round, closed from another row and without a move command for the focus that comes back.
        Tap(Keys.Up);
        Close(screen);
        Assert.Same(Element(Open(envelope), "rowSound"), _desktop.FocusedKeyboardHandler);
        Assert.Empty(_calls);
    }

    [Fact]
    public void AScreenClosedBeforeItsFocusArrives_KeepsWhatItRemembered()
    {
        _memory.Keep(new Guid(ScreenId), new ScreenMemory.Entry("rowPlayer", null));
        var screen = Build(Remembering(Player));
        _desktop.Windows.Add(_windows[screen]);
        _stack.PushBuilt(screen);

        Close(screen);

        Assert.Equal("rowPlayer", _memory.Find(new Guid(ScreenId)).Focus);
    }

    [Fact]
    public void ARememberedFocus_IsNoMove()
    {
        var envelope = Remembering(Player);
        envelope["move_command"] = "Quit";
        var screen = Open(envelope);
        Tap(Keys.Down);
        Assert.Equal(new[] { "quit" }, _calls);
        Close(screen);

        Open(envelope);

        Assert.Single(_calls);
    }

    [Fact]
    public void AnotherSession_AndAScreenThatDoesNotRemember_OpenAsTheFirstTime()
    {
        var envelope = Remembering(Player);
        var screen = Open(envelope);
        LeaveChanged(screen);
        _memory.Clear();
        screen = Open(envelope);
        Assert.Same(Element(screen, "rowSound"), _desktop.FocusedKeyboardHandler);
        Assert.Equal("one", Shown(screen));
        LeaveChanged(screen);

        envelope.Remove("remember_state");
        screen = Open(envelope);
        Assert.Same(Element(screen, "rowSound"), _desktop.FocusedKeyboardHandler);
        Assert.Equal("one", Shown(screen));

        void LeaveChanged(DataDrivenScreen changed)
        {
            Tap(Keys.Down);
            Tap(Keys.Right);
            Assert.Equal("two", Shown(changed));
            Close(changed);
        }
    }

    [Fact]
    public void ARememberedElementThatCannotTakeTheFocus_LeavesItToTheDefaultOne()
    {
        _memory.Keep(new Guid(ScreenId), new ScreenMemory.Entry("rowOff", new Dictionary<string, string> { ["player"] = "gone" }));

        var screen = Open(Remembering(Player));

        Assert.Same(Element(screen, "rowSound"), _desktop.FocusedKeyboardHandler);
        Assert.Equal("one", Shown(screen));
    }

    [Fact]
    public void AScreenWithNoDefaultFocus_FindsItsFocusAgain_EvenWhenAnotherWindowTookItBeforeTheEnd()
    {
        var envelope = Remembering(Player);
        envelope.Remove("default_focus");
        var screen = Open(envelope);
        Element(screen, "rowPlayer").Focus(KeyboardFocusSource.Programmatic);
        Frames(2);
        var above = Open(Envelope());
        Assert.Same(Element(above, "rowSound"), _desktop.FocusedKeyboardHandler);
        Close(screen);
        Close(above);
        Frames(2);

        screen = Open(envelope);

        Assert.Same(Element(screen, "rowPlayer"), _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void AScreenThatRemembers_NeedsAHostThatKeepsIt()
        => Assert.Contains("'remember_state' needs a host", LoadFails(Remembering(), Context(hasMemory: false)));

    private static JObject Remembering(params string[] selectors)
    {
        var envelope = Envelope(selectors);
        envelope["remember_state"] = true;
        return envelope;
    }

    // ---- Helpers ----

    private const string ScreenId = "7a1c2f50-3a51-4a0e-9a53-0d6a0f0e7c11";

    /// <summary>What a mouse click ends as, once MGUI found the button under the pointer.</summary>
    private void Click(DataDrivenScreen screen, string name)
    {
        Assert.True(((MGButton)Element(screen, name)).TryHandleNavigationAction(UINavigationAction.Submit));
        Frames(1);
    }

    private const string Sound = """
        { "element": "rowSound", "setting": "audio.output",
          "options": [ { "value": "stereo", "marker": "stereoOn" }, { "value": "mono", "marker": "monoOn" } ] }
        """;

    private const string Player = """
        { "element": "rowPlayer", "state": "player",
          "options": [ { "value": "one", "marker": "oneOn", "button": "pickOne" }, { "value": "two", "marker": "twoOn", "button": "pickTwo" } ] }
        """;

    private const string PlayerWithGamePads = """
        { "element": "rowSound", "state": "player",
          "options": [ { "value": "one", "marker": "oneOn", "command": "Ping" },
                       { "value": "two", "marker": "twoOn", "button": "pickTwo", "command": "Quit", "available_when": { "gamepad_connected": 2 } } ] }
        """;

    private MGElement Element(DataDrivenScreen screen, string name)
        => _windows[screen].TryGetElementByName(name, out MGElement element) ? element : throw new InvalidOperationException(name);

    /// <summary>The names of the visible markers, without their "On".</summary>
    private string Shown(DataDrivenScreen screen)
        => string.Join(" ", new[] { "stereoOn", "monoOn", "oneOn", "twoOn" }
            .Where(name => Element(screen, name).Visibility == Visibility.Visible).Select(name => name[..^2]));

    private static JObject Envelope(params string[] selectors) => new()
    {
        ["id"] = ScreenId,
        ["name"] = "menu",
        ["default_focus"] = "rowSound",
        ["ui_commands"] = JArray.Parse("""
            [ { "name": "Ping", "actions": [ { "type": "open_screen", "target": "Other" } ] },
              { "name": "Quit", "actions": [ { "type": "quit" } ] } ]
            """),
        ["focus_markers"] = JArray.Parse("""[ { "element": "rowBusy", "marker": "focusOn" } ]"""),
        ["selectors"] = new JArray(selectors.Select(JObject.Parse)),
    };

    private UIScreenActionContext Context(bool hasMapping = true, bool hasSettings = true, bool readsGamePads = true, bool hasMemory = true) => new()
    {
        ScreenExists = _ => true,
        WorldExists = _ => true,
        AcquireSound = _ => throw new NotSupportedException(),
        IsTopScreen = screen => ReferenceEquals(_stack.Top, screen),
        OpenScreen = name => _calls.Add($"open:{name}"),
        CloseScreen = Close,
        ChangeWorld = name => _calls.Add($"world:{name}"),
        PlaySound = _ => { },
        Quit = () => _calls.Add("quit"),
        StartFade = _ => _isFadeRunning = true,
        IsFadeRunning = () => _isFadeRunning,
        HasUIInputMapping = hasMapping,
        UserSettings = hasSettings ? _settings : null,
        Memory = hasMemory ? _memory : null,
        IsGamePadConnected = readsGamePads ? _gamePads.Contains : null,
    };

    private DataDrivenScreen Build(JObject envelope, UIScreenActionContext context = null)
    {
        var asset = new UIScreenAsset();
        asset.Load(envelope);
        asset.SourceXamlFile = "screen.xaml";
        var screen = new DataDrivenScreen(asset, Path.Combine(_root, "menu.uiscreen"), context ?? Context());
        _windows[screen] = screen.BuildWindow(_desktop);
        return screen;
    }

    private DataDrivenScreen Open(JObject envelope, UIScreenActionContext context = null)
    {
        var screen = Build(envelope, context);
        _desktop.Windows.Add(_windows[screen]);
        _stack.PushBuilt(screen);
        Frames(4);
        return screen;
    }

    private void Close(IUIScreen screen)
    {
        _stack.RemoveBuilt(screen);
        screen.Hide();
        _desktop.Windows.Remove(_windows[screen]);
    }

    private string LoadFails(JObject envelope, UIScreenActionContext context = null)
        => Assert.Throws<InvalidOperationException>(() => Build(envelope, context)).Message;

    private void Tap(Keys key)
    {
        Frames(1, key);
        Frames(1);
    }

    private void Frames(int count, params Keys[] keys)
    {
        for (int i = 0; i < count; i++)
        {
            _frame++;
            _runtime.ApplyFrame(new UpdateBaseArgs(
                TimeSpan.FromMilliseconds(16 * _frame),
                TimeSpan.FromMilliseconds(16),
                new MouseState(-100, -100, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                new KeyboardState(keys)));
            UIRoot.RunFrame(_desktop, _navigation, _stack, new GameTime(TimeSpan.FromMilliseconds(16 * _frame), TimeSpan.FromMilliseconds(16)));
        }
    }

    private static ButtonsMapping Mapping()
    {
        var mapping = new ButtonsMapping { Name = "ui-mapping" };
        mapping.Buttons.Add(Entry("Submit", Keys.Z));
        mapping.Buttons.Add(Entry("Cancel", Keys.X));
        mapping.Buttons.Add(Entry("NavigateUp", Keys.Up));
        mapping.Buttons.Add(Entry("NavigateDown", Keys.Down));
        mapping.Buttons.Add(Entry("NavigateLeft", Keys.Left));
        mapping.Buttons.Add(Entry("NavigateRight", Keys.Right));
        return mapping;
    }

    private static InputMapping Entry(string name, Keys key)
        => new() { Name = name, KeyButton = new KeyButton(key), AlternativeKeyButton = new KeyButton() };
}
