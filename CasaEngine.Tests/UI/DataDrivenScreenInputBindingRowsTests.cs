using CasaEngine.Engine.Input;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.UserSettings;
using CasaEngine.Tests.UserSettings;
using MGUI.Core.UI;
using MGUI.Shared.Assets;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;
using ButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Tests.UI;

/// <summary>
/// The <c>input_binding_rows</c> of data-driven screens (ADR-0464) through the frame <c>UIRoot</c> runs, with the real
/// settings of a player: Attack on A, Guard on B, Jump on X.
/// </summary>
public sealed partial class DataDrivenScreenInputBindingRowsTests : IDisposable
{
    private const string Markup = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="640" Height="480">
          <StackPanel Orientation="Vertical">
            <Button Name="rowA" Content="A" />
            <Button Name="rowB" Content="B" />
            <Button Name="rowX" Content="X" />
            <Button Name="back" Content="Back" CommandName="Back" />
            <StackPanel Name="group" Orientation="Horizontal">
              <Image Name="imgA" /><Image Name="imgB" /><Image Name="imgX" />
              <TextBlock Name="heldA" Text="A taken" /><TextBlock Name="heldB" Text="B taken" /><TextBlock Name="focusOn" Text="Focus" />
              <TextBlock Name="optionOn" Text="Option" />
            </StackPanel>
          </StackPanel>
        </Window>
        """;

    private const string Images = """ "action_images": { "Attack": "label-attack", "Guard": "label-guard", "Jump": "label-jump" } """;
    private const string RowA = """{ "element": "rowA", "button": "A", "image": "imgA", "held_marker": "heldA" }""";
    private const string RowB = """{ "element": "rowB", "button": "B", "image": "imgB", "held_marker": "heldB" }""";
    private const string RowX = """{ "element": "rowX", "button": "X", "image": "imgX" }""";

    private readonly string _root = Directory.CreateTempSubdirectory("data-driven-bindings-").FullName;
    private readonly List<string> _calls = new();
    private readonly Dictionary<IUIScreen, MGWindow> _windows = new();
    private readonly InputBindingSettingTests.Rig _player = new();
    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly ScreenStack _stack = new(null);
    private readonly UINavigationInput _navigation;
    private TimeSpan _now;
    private TimeSpan _step = TimeSpan.FromMilliseconds(16);

    public DataDrivenScreenInputBindingRowsTests()
    {
        File.WriteAllText(Path.Combine(_root, "screen.xaml"), Markup);
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        foreach (string name in new[] { "label-attack", "label-guard", "label-jump" })
        {
            _desktop.Resources.AddTexture(name, new MGTextureData(new Label()));
        }

        _navigation = new UINavigationInput(_desktop, UIMapping()) { CancelNotHandled = () => (_stack.Top as DataDrivenScreen)?.ReportCancel() };
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    // ---- Checks at load ----

    public static TheoryData<string, string> WrongRows => new()
    {
        { $$"""{ {{Images}}, "rows": [ {{RowA}} ] }""", "names no setting" },
        { Rows(setting: "video.mode"), "'video.mode', which the project does not declare" },
        { Rows(setting: "game.hints"), "'game.hints', which is not of the type 'input_bindings'" },
        { Rows(rows: $"{RowA}, {RowB}"), "has no row for the button 'X' of the setting 'input.player1'" },
        { Rows(rows: $"{RowA}, {RowB}, {RowX}, {{ \"button\": \"X\" }}"), "rows[3], that names no element" },
        { Changed("button", ""), "'rowX', which names no button" },
        { Changed("button", "Y"), "names button 'Y', which the setting 'input.player1' does not exchange (it has: A, B, X)" },
        { Changed("button", "B"), "names button 'B', which another row already has" },
        { Changed("element", "nobody"), "names element 'nobody', which the XAML does not declare" },
        { Changed("element", "heldB"), "which is a MGTextBlock: only a button is confirmed" },
        { Changed("element", "back"), "which already runs the command 'Back'" },
        { Changed("element", "rowA"), "the row 'rowA', which another row or a selector already uses" },
        { Changed("image", ""), "names no image" },
        { Changed("image", "nobody"), "names image 'nobody', which the XAML does not declare" },
        { Changed("image", "rowB"), "names image 'rowB', which is a MGButton" },
        { Changed("image", "imgA"), "two rows with the image 'imgA'" },
        { Changed("held_marker", "nobody"), "names held marker 'nobody', which the XAML does not declare" },
        { Changed("held_marker", "heldA"), "names held marker 'heldA', which another row, 'focus_markers' or a selector" },
        { Changed("held_marker", "focusOn"), "names held marker 'focusOn', which another row, 'focus_markers' or a selector" },
        { Changed("held_marker", "optionOn"), "names held marker 'optionOn', which another row, 'focus_markers' or a selector" },
        { Changed("held_marker", "rowX"), "the button or the image of the row 'rowX'" },
        { Changed("held_marker", "group"), "the button or the image of the row 'rowA'" },
        { Rows(images: """ "action_images": { "Attack": "label-attack", "Guard": "label-guard" } """), "gives no image to the action 'Jump'" },
        { Rows(images: """ "action_images": { "Attack": "label-attack", "Guard": "label-guard", "Jump": "" } """), "gives an empty image to the action 'Jump'" },
        { Rows(images: """ "action_images": { "Attack": "label-attack", "Fly": "label-jump" } """), "gives an image to the action 'Fly', which the setting" },
        { Rows(images: """ "action_images": { "Attack": "label-attack", "Guard": "label-guard", "Jump": "label-none" } """), "the image 'label-none', which cannot be found" },
    };

    [Theory]
    [MemberData(nameof(WrongRows))]
    public void WrongRows_FailTheLoad_NamingTheEnvelopeAndTheProblem(string rows, string expected)
    {
        var envelope = Envelope(rows);
        envelope["selectors"] = JArray.Parse("""[ { "element": "back", "state": "s", "options": [ { "value": "a", "marker": "optionOn" }, { "value": "b" } ] } ]""");

        string error = LoadFails(envelope);

        Assert.Contains("menu.uiscreen", error);
        Assert.Contains("'input_binding_rows'", error);
        Assert.Contains(expected, error);
    }

    [Fact]
    public void ARowOnASelector_FailsTheLoad()
    {
        var envelope = Envelope(Rows());
        envelope["selectors"] = JArray.Parse("""[ { "element": "rowA", "state": "s", "options": [ { "value": "a" }, { "value": "b" } ] } ]""");

        Assert.Contains("the row 'rowA', which another row or a selector already uses", LoadFails(envelope));
    }

    [Theory]
    [InlineData("group", "optionOn", "the row 'rowA', whose button or image is, or is inside, the marker 'group' of 'focus_markers'")]
    [InlineData("rowB", "optionOn", "the row 'rowB', whose button or image is, or is inside, the marker 'rowB' of 'focus_markers'")]
    [InlineData("focusOn", "imgX", "the row 'rowX', whose button or image is, or is inside, the marker 'imgX' of the selector of 'back'")]
    public void AMarkerOfTheFocusOrOfASelector_ThatWouldHideARow_FailsTheLoad(string focusMarker, string optionMarker, string expected)
    {
        var envelope = Envelope(Rows());
        envelope["focus_markers"]![0]!["marker"] = focusMarker;
        envelope["selectors"] = JArray.Parse($$"""[ { "element": "back", "state": "s", "options": [ { "value": "a", "marker": "{{optionMarker}}" }, { "value": "b" } ] } ]""");

        Assert.Contains(expected, LoadFails(envelope));
    }

    [Fact]
    public void Rows_NeedAUIInputMapping_AndAProjectWithSettings()
    {
        Assert.Contains("needs a project with a UIInputMapping", LoadFails(Envelope(Rows()), Context(hasMapping: false)));
        Assert.Contains("the project declares no player settings", LoadFails(Envelope(Rows()), Context(hasSettings: false)));
    }

    // ---- The images ----

    [Fact]
    public void ARow_ShowsTheActionOfItsButton_WhoeverChangesIt_UntilTheScreenCloses()
    {
        _player.Service.SwapButtons(InputBindingSettingTests.Player1, "Attack", "Jump");
        var screen = Open(Envelope(Rows()));
        Assert.Equal("jump guard attack", Shown(screen));
        Assert.Equal("", Held(screen));

        _player.Service.Reset(InputBindingSettingTests.Player1);
        Assert.Equal("attack guard jump", Shown(screen));

        _player.Service.SwapButtons(InputBindingSettingTests.Player2, "Attack", "Jump");
        Assert.Equal("attack guard jump", Shown(screen));

        Close(screen);
        _player.Service.SwapButtons(InputBindingSettingTests.Player1, "Attack", "Jump");
        Assert.Equal("attack guard jump", Shown(screen));
    }

    // ---- Take, exchange, release ----

    [Fact]
    public void AConfirm_TakesTheRow_AndTheNavigationSkipsIt()
    {
        var screen = Open(Envelope(Rows()));

        Tap(Keys.Z);

        Assert.Equal("heldA", Held(screen));
        Assert.Equal("rowB", Focused());
        Tap(Keys.Up);
        Assert.Equal("rowB", Focused());
        Tap(Keys.Down);
        Assert.Equal("rowX", Focused());
        Assert.Equal("attack guard jump", Shown(screen));
    }

    [Theory]
    [InlineData("rowA", Keys.Down, "back", "rowB")]
    [InlineData("rowB", Keys.Up, "rowA", "back")]
    public void TheFocusWrap_SkipsTheTakenRow_AndFindsItAgainOnceReleased(string taken, Keys key, string from, string expected)
    {
        var envelope = Envelope(Rows());
        envelope["focus_wrap"] = "vertical";
        envelope["default_focus"] = taken;
        Open(envelope);
        Tap(Keys.Z);

        Focus(from);
        Tap(key);
        Assert.Equal(expected, Focused());

        Tap(Keys.X);
        Focus("back");
        Tap(Keys.Down);
        Assert.Equal("rowA", Focused());
        Tap(Keys.Up);
        Assert.Equal("back", Focused());
    }

    [Fact]
    public void TakingTheLastRow_GivesTheFocusToTheFirstOne()
    {
        var envelope = Envelope(Rows());
        envelope["default_focus"] = "rowX";
        Open(envelope);

        Tap(Keys.Z);

        Assert.Equal("rowA", Focused());
    }

    [Fact]
    public void AConfirmOnAnotherRow_ExchangesTheirActions_AndLeavesTheFocusThere()
    {
        var screen = Open(Envelope(Rows()));
        Tap(Keys.Z);

        Tap(Keys.Z);

        Assert.Equal("guard attack jump", Shown(screen));
        Assert.Equal("", Held(screen));
        Assert.Equal("rowB", Focused());
        Assert.Equal("Guard", _player.PressedByOne(Buttons.A));
        Assert.Equal("Attack", _player.PressedByOne(Buttons.B));

        // Every row is a target again.
        Tap(Keys.Up);
        Assert.Equal("rowA", Focused());
    }

    [Fact]
    public void ACancel_ReleasesTheRow_GivesItTheFocusBack_AndOnlyThenRunsTheCommandOfTheScreen()
    {
        var envelope = Envelope(Rows());
        envelope["cancel_command"] = "Back";
        var screen = Open(envelope);
        Tap(Keys.Z);
        Tap(Keys.Down);

        Tap(Keys.X);

        Assert.Equal("", Held(screen));
        Assert.Equal("rowA", Focused());
        Assert.Equal("attack guard jump", Shown(screen));
        Assert.Empty(_player.Changes);
        Assert.Empty(_calls);

        Tap(Keys.X);
        Assert.Equal(new[] { "world:back" }, _calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AResetOfTheSettingByTheScreen_ReleasesTheRow_WithoutAnExchange(bool isChanged)
    {
        if (isChanged)
        {
            _player.Service.SwapButtons(InputBindingSettingTests.Player1, "Attack", "Jump");
        }

        var envelope = Resetting(InputBindingSettingTests.Player1);
        envelope["focus_wrap"] = "vertical";
        var screen = Open(envelope);
        Tap(Keys.Z);
        Assert.Equal("heldA", Held(screen));
        Focus("back");
        _player.Changes.Clear();

        Tap(Keys.Z);

        Assert.Equal("", Held(screen));
        Assert.Equal("attack guard jump", Shown(screen));
        Assert.Equal(isChanged ? 1 : 0, _player.Changes.Count);

        // The focus did not move, and the wrap reaches the released row again.
        Assert.Equal("back", Focused());
        Tap(Keys.Down);
        Assert.Equal("rowA", Focused());

        // The next confirm takes a row: it does not end the exchange the reset dropped.
        Tap(Keys.Down);
        Tap(Keys.Z);
        Assert.Equal("heldB", Held(screen));
        Assert.Equal("attack guard jump", Shown(screen));
    }

    [Fact]
    public void AResetOfAnotherSetting_LeavesTheRowTaken()
    {
        var screen = Open(Resetting("game.hints"));
        _player.Service.SetValue("game.hints", "false");
        Tap(Keys.Z);
        Focus("back");

        Tap(Keys.Z);

        Assert.True(_player.Service.GetBoolean("game.hints"));
        Assert.Equal("heldA", Held(screen));
        Tap(Keys.Up);
        Tap(Keys.Z);
        Assert.Equal("jump guard attack", Shown(screen));
    }

    /// <summary>The setting of the reset comes from a parameter of the screen (ADR-0474): only the one of the rows releases.</summary>
    [Theory]
    [InlineData("rows", "", "false", "attack guard jump")]
    [InlineData("hints", "heldA", "true", "jump guard attack")]
    [InlineData(null, "heldA", "true", "jump guard attack")]
    public void AResetOfTheSettingAParameterChooses_ReleasesOnlyTheRowsOfThatSetting(string what, string held, string hints, string shown)
    {
        _player.Service.SwapButtons(InputBindingSettingTests.Player1, "Attack", "Jump");
        _player.Service.SetValue("game.hints", "false");
        var envelope = Resetting("");
        envelope["parameters"] = JArray.Parse("""[ { "name": "what", "default": "hints", "options": [ { "value": "rows" }, { "value": "hints" } ] } ]""");
        envelope["ui_commands"]![0]!["actions"]![0]!["target"] = JObject.Parse($$"""
            { "parameter": "what", "values": { "rows": "{{InputBindingSettingTests.Player1}}", "hints": "game.hints" } }
            """);
        var screen = Open(envelope, what == null ? null : new Dictionary<string, string> { ["what"] = what });
        Assert.Equal("jump guard attack", Shown(screen));
        Tap(Keys.Z);
        Assert.Equal("heldA", Held(screen));
        Focus("back");

        Tap(Keys.Z);

        Assert.Equal(held, Held(screen));
        Assert.Equal(shown, Shown(screen));
        Assert.Equal(hints, _player.Service.GetBoolean("game.hints") ? "true" : "false");
    }

    [Fact]
    public void AResetAfterTheActionThatClosedTheScreen_StillResets()
    {
        _player.Service.SwapButtons(InputBindingSettingTests.Player1, "Attack", "Jump");
        var envelope = Resetting(InputBindingSettingTests.Player1);
        envelope["focus_wrap"] = "vertical";
        ((JArray)envelope["ui_commands"]![0]!["actions"]!).Insert(0, JObject.Parse("""{ "type": "close_screen" }"""));
        Open(envelope);
        Tap(Keys.Z);
        Focus("back");

        Tap(Keys.Z);

        Assert.Null(_stack.Top);
        Assert.Equal(Buttons.A, _player.Service.GetButton(InputBindingSettingTests.Player1, "Attack"));
    }

    [Fact]
    public void AClickOnTheTakenRow_ChangesNothing()
    {
        var screen = Open(Envelope(Rows()));
        Click(screen, "rowA");

        Click(screen, "rowA");

        Assert.Equal("heldA", Held(screen));
        Assert.Empty(_player.Changes);
        Click(screen, "rowX");
        Assert.Equal("jump guard attack", Shown(screen));
    }

    [Fact]
    public void ARow_IsNotTaken_WhenNoOtherOneCanTakeTheFocus()
    {
        var screen = Open(Envelope(Rows()));
        Element(screen, "rowB").IsEnabled = false;
        Element(screen, "rowX").IsEnabled = false;
        Frames(1);

        Tap(Keys.Z);

        Assert.Equal("", Held(screen));
        Assert.Equal("rowA", Focused());
    }

    [Fact]
    public void TheFocusTheRowsGive_IsNoMove_AndTheNextOneOfThePlayerIs()
    {
        var envelope = Envelope(Rows());
        envelope["move_command"] = "Back";
        Open(envelope);

        Tap(Keys.Z);
        Tap(Keys.X);
        Assert.Empty(_calls);

        Tap(Keys.Down);
        Assert.Equal(new[] { "world:back" }, _calls);
    }

    [Fact]
    public void AScreenUnderAnotherOne_KeepsItsRows()
    {
        var below = Open(Envelope(Rows()));
        Open(Envelope(Rows()));

        Click(below, "rowA");

        Assert.Equal("", Held(below));
    }

    [Fact]
    public void AConfirmLeftWhenAModalScreenFreezesThisOne_IsDropped()
    {
        var screen = Open(Envelope(Rows()));
        Assert.True(((MGButton)Element(screen, "rowA")).TryHandleNavigationAction(UINavigationAction.Submit));

        FreezeUnderAModalScreen();

        Assert.Equal("", Held(screen));
    }

    [Fact]
    public void ACancelLeftWhenAModalScreenFreezesThisOne_IsDropped_AndTheRowStaysTaken()
    {
        var screen = Open(Envelope(Rows()));
        Click(screen, "rowA");
        screen.ReportCancel();

        FreezeUnderAModalScreen();

        Assert.Equal("heldA", Held(screen));
    }

    // ---- Helpers ----

    private void FreezeUnderAModalScreen()
    {
        var modal = Envelope(Rows());
        modal["is_modal"] = true;
        Close(Open(modal));
        Frames(3);
    }

    private sealed class Label : IUIImageResource
    {
        public int Width => 8;
        public int Height => 8;
        public bool IsDisposed => false;
    }

    private static string Rows(string setting = InputBindingSettingTests.Player1, string images = Images, string rows = $"{RowA}, {RowB}, {RowX}")
        => $$"""{ "setting": "{{setting}}", {{images}}, "rows": [ {{rows}} ] }""";

    /// <summary>The good rows, with one field of the last one changed.</summary>
    private static string Changed(string field, string value)
    {
        var row = JObject.Parse(RowX);
        row[field] = value;
        return Rows(rows: $"{RowA}, {RowB}, {row}");
    }

    private void Focus(string name)
    {
        Element((DataDrivenScreen)_stack.Top, name).Focus(KeyboardFocusSource.Programmatic);
        Frames(2);
    }

    private string Focused() => ((MGElement)_desktop.FocusedKeyboardHandler).Name;

    /// <summary>The images of the rows A, B and X, without their "label-".</summary>
    private string Shown(DataDrivenScreen screen)
        => string.Join(" ", new[] { "imgA", "imgB", "imgX" }.Select(name => ((MGImage)Element(screen, name)).SourceName["label-".Length..]));

    private string Held(DataDrivenScreen screen)
        => string.Join(" ", new[] { "heldA", "heldB" }.Where(name => Element(screen, name).Visibility == Visibility.Visible));

    /// <summary>What a mouse click ends as, once MGUI found the button under the pointer.</summary>
    private void Click(DataDrivenScreen screen, string name)
    {
        Assert.True(((MGButton)Element(screen, name)).TryHandleNavigationAction(UINavigationAction.Submit));
        Frames(1);
    }

    private MGElement Element(DataDrivenScreen screen, string name)
        => _windows[screen].TryGetElementByName(name, out MGElement element) ? element : throw new InvalidOperationException(name);

    private static JObject Envelope(string rows) => new()
    {
        ["id"] = "7a1c2f50-3a51-4a0e-9a53-0d6a0f0e7c11",
        ["name"] = "menu",
        ["default_focus"] = "rowA",
        ["ui_commands"] = JArray.Parse("""[ { "name": "Back", "actions": [ { "type": "change_world", "target": "back" } ] } ]"""),
        ["focus_markers"] = JArray.Parse("""[ { "element": "back", "marker": "focusOn" } ]"""),
        ["input_binding_rows"] = JObject.Parse(rows),
    };

    /// <summary>The good rows, on a screen whose button "back" gives <paramref name="setting"/> its default back.</summary>
    private static JObject Resetting(string setting)
    {
        var envelope = Envelope(Rows());
        envelope["ui_commands"]![0]!["actions"] = JArray.Parse($$"""[ { "type": "reset_setting", "target": "{{setting}}" } ]""");
        return envelope;
    }

    private UIScreenActionContext Context(bool hasMapping = true, bool hasSettings = true) => new()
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
        StartFade = _ => { },
        IsFadeRunning = () => false,
        HasUIInputMapping = hasMapping,
        UserSettings = hasSettings ? _player.Service : null,
    };

    private DataDrivenScreen Build(JObject envelope, UIScreenActionContext context = null, IReadOnlyDictionary<string, string> parameters = null)
    {
        var asset = new UIScreenAsset();
        asset.Load(envelope);
        asset.SourceXamlFile = "screen.xaml";
        var screen = new DataDrivenScreen(asset, Path.Combine(_root, "menu.uiscreen"), context ?? Context(), parameters);
        _windows[screen] = screen.BuildWindow(_desktop);
        return screen;
    }

    private DataDrivenScreen Open(JObject envelope, IReadOnlyDictionary<string, string> parameters = null)
    {
        var screen = Build(envelope, parameters: parameters);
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
            _now += _step;
            _runtime.ApplyFrame(new UpdateBaseArgs(
                _now,
                _step,
                new MouseState(-100, -100, 0, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released),
                new KeyboardState(keys)));
            UIRoot.RunFrame(_desktop, _navigation, _stack, new GameTime(_now, _step));
        }
    }

    private static ButtonsMapping UIMapping()
    {
        var mapping = new ButtonsMapping { Name = "ui-mapping" };
        foreach (var (name, key) in new[]
                 {
                     ("Submit", Keys.Z), ("Cancel", Keys.X), ("NavigateUp", Keys.Up), ("NavigateDown", Keys.Down),
                     ("NavigateLeft", Keys.Left), ("NavigateRight", Keys.Right),
                 })
        {
            mapping.Buttons.Add(new InputMapping { Name = name, KeyButton = new KeyButton(key), AlternativeKeyButton = new KeyButton() });
        }

        return mapping;
    }
}
