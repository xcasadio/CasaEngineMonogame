using CasaEngine.Engine.Input;
using CasaEngine.Framework.Application;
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
/// The <c>parameters</c> of data-driven screens (ADR-0413) through the frame <c>UIRoot</c> runs, with the real settings of two
/// players.
/// </summary>
public sealed partial class DataDrivenScreenParametersTests : IDisposable
{
    private const string Markup = """
        <Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="640" Height="480">
          <StackPanel Orientation="Vertical">
            <TextBlock Name="title1" Text="Player 1" /><TextBlock Name="picture1" Text="1" /><TextBlock Name="title2" Text="Player 2" />
            <StackPanel Name="groupTwo" Orientation="Horizontal"><Button Name="onlyTwo" Content="Two" /></StackPanel>
            <Button Name="rowA" Content="A" /><Button Name="rowB" Content="B" /><Button Name="rowX" Content="X" />
            <Button Name="rowSound" Content="Sound" />
            <Button Name="btnReset" Content="Reset" CommandName="Reset" />
            <Image Name="imgA" /><Image Name="imgB" /><Image Name="imgX" />
            <TextBlock Name="heldA" Text="taken" /><TextBlock Name="focusOn" Text="Focus" /><TextBlock Name="lowOn" Text="Low" />
          </StackPanel>
        </Window>
        """;

    private const string PlayerParameter = """
        { "name": "player", "default": "one",
          "options": [ { "value": "one", "markers": [ "title1", "picture1" ] }, { "value": "two", "markers": [ "title2", "groupTwo" ] } ] }
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("data-driven-parameters-").FullName;
    private readonly List<string> _calls = new();
    private readonly Dictionary<IUIScreen, MGWindow> _windows = new();
    private readonly InputBindingSettingTests.Rig _players = new();
    private readonly UserSettingsService _volumes = new();
    private readonly ScreenMemory _memory = new();
    private readonly Dictionary<string, UIScreenAsset> _targets = new();
    private readonly MGDesktop _desktop;
    private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
    private readonly ScreenStack _stack = new(null);
    private readonly UINavigationInput _navigation;
    private bool _opensWithParameters = true;
    private TimeSpan _now;
    private TimeSpan _step = TimeSpan.FromMilliseconds(16);

    public DataDrivenScreenParametersTests()
    {
        File.WriteAllText(Path.Combine(_root, "screen.xaml"), Markup);
        (_desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(1024, 768);
        foreach (string name in new[] { "label-attack", "label-guard", "label-jump" })
        {
            _desktop.Resources.AddTexture(name, new MGTextureData(new Label()));
        }

        _navigation = new UINavigationInput(_desktop, UIMapping());
        _volumes.Declare(UserSettingsAssetTests.Load("""
            [ { "name": "volume.one", "type": "choice", "values": [ "low", "high" ], "default": "low" },
              { "name": "volume.two", "type": "choice", "values": [ "low", "high" ], "default": "high" },
              { "name": "speed", "type": "choice", "values": [ "slow", "fast" ], "default": "fast" } ]
            """));
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    // ---- The declaration ----

    [Theory]
    [InlineData("""{ "default": "a", "options": [ { "value": "a" }, { "value": "b" } ] }""", "parameters[0] has no name")]
    [InlineData("""{ "name": "p", "default": "a" }""", "The parameter 'p' needs at least two options, but has 0")]
    [InlineData("""{ "name": "p", "default": "a", "options": [ { "value": "a" } ] }""", "at least two options, but has 1")]
    [InlineData("""{ "name": "p", "default": "a", "options": [ { "value": "a" }, {} ] }""", "The parameter 'p': option 1 has no value")]
    [InlineData("""{ "name": "p", "default": "a", "options": [ { "value": "a" }, { "value": "a" } ] }""", "has the value 'a' twice")]
    [InlineData("""{ "name": "p", "options": [ { "value": "a" }, { "value": "b" } ] }""", "has the default '', which it does not take (it takes: a, b)")]
    [InlineData("""{ "name": "p", "default": "c", "options": [ { "value": "a" }, { "value": "b" } ] }""", "The parameter 'p' has the default 'c', which it does not take (it takes: a, b)")]
    [InlineData("""{ "name": "p", "default": "a", "options": [ { "value": "a" }, { "value": "b" } ] }, { "name": "p" }""", "The parameter 'p' is declared twice")]
    [InlineData("""{ "name": "p", "default": "a", "options": [ { "value": "a", "markers": [ "nobody" ] }, { "value": "b" } ] }""", "value 'a' names marker 'nobody', which the XAML does not declare")]
    [InlineData("""{ "name": "p", "default": "a", "options": [ { "value": "a", "markers": [ "title1" ] }, { "value": "b", "markers": [ "title1" ] } ] }""", "value 'b' names marker 'title1', which another value")]
    [InlineData("""{ "name": "p", "default": "a", "options": [ { "value": "a", "markers": [ "focusOn" ] }, { "value": "b" } ] }""", "names marker 'focusOn', which another value, 'focus_markers', a selector or a row")]
    [InlineData("""{ "name": "p", "default": "a", "options": [ { "value": "a", "markers": [ "lowOn" ] }, { "value": "b" } ] }""", "names marker 'lowOn', which another value")]
    [InlineData("""{ "name": "p", "default": "a", "options": [ { "value": "a", "markers": [ "heldA" ] }, { "value": "b" } ] }""", "names marker 'heldA', which another value")]
    [InlineData("""{ "name": "p", "default": "a", "options": [ { "value": "a", "markers": [ "rowB" ] }, { "value": "b" } ] }""", "the row 'rowB', whose button or image is, or is inside, the marker 'rowB' of the parameter 'p'")]
    public void AWrongDeclaration_FailsTheLoad_NamingTheEnvelopeAndTheProblem(string parameters, string expected)
    {
        var envelope = Envelope(parameters);
        envelope["focus_markers"] = JArray.Parse("""[ { "element": "rowA", "marker": "focusOn" } ]""");
        envelope["selectors"] = JArray.Parse("""[ { "element": "rowSound", "state": "s", "options": [ { "value": "a", "marker": "lowOn" }, { "value": "b" } ] } ]""");
        envelope["input_binding_rows"] = Rows("\"input.player1\"");

        string error = LoadFails(envelope);

        Assert.Contains("menu.uiscreen", error);
        Assert.Contains(expected, error);
    }

    [Theory]
    [InlineData("player", "three", "opened with the value 'three' for the parameter 'player', which does not take it (it takes: one, two)")]
    [InlineData("side", "one", "opened with the value 'one' for the parameter 'side', which it does not declare (it declares: player)")]
    public void AWrongGivenValue_FailsTheLoad(string name, string value, string expected)
        => Assert.Contains(expected, LoadFails(Envelope(PlayerParameter), (name, value)));

    [Fact]
    public void AValueGivenToAScreenWithoutParameters_FailsTheLoad()
        => Assert.Contains("the value 'one' for the parameter 'player', but it declares none", LoadFails(Envelope(""), ("player", "one")));

    // ---- What is shown ----

    [Fact]
    public void TheMarkersOfTheValue_AreShown_AndTheOthersKeepTheirPlace()
    {
        Assert.Equal("title1 picture1", Shown(Open(Envelope(PlayerParameter))));
        Assert.Equal("title1 picture1", Shown(Open(Envelope(PlayerParameter), ("player", "one"))));

        var screen = Open(Envelope(PlayerParameter), ("player", "two"));

        Assert.Equal("title2 groupTwo", Shown(screen));
        Assert.Equal(Visibility.Hidden, Element(screen, "title1").Visibility);
    }

    [Fact]
    public void TwoScreensOfOneEnvelope_KeepTheirOwnValues()
    {
        var asset = Load(Envelope(PlayerParameter));

        var one = Open(asset, ("player", "one"));
        var two = Open(asset, ("player", "two"));

        Assert.Equal(("title1 picture1", "title2 groupTwo"), (Shown(one), Shown(two)));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void TheFirstFrame_ShowsTheSameAtAnyRate(int framesPerSecond)
    {
        _step = TimeSpan.FromSeconds(1.0 / framesPerSecond);
        var envelope = Envelope(PlayerParameter);
        envelope["on_open_command"] = Choice("EnterOne", "EnterTwo");

        var screen = Build(Load(envelope), ("player", "two"));

        // Before any frame: the values are there, and the command of the value has set its first state.
        Assert.Equal("title2 groupTwo", Shown(screen));
        Assert.Equal((1f, 0.25f), (Element(screen, "rowA").Opacity, Element(screen, "rowB").Opacity));
        Show(screen);
        Frames(1);
        Assert.Equal("title2 groupTwo", Shown(screen));
        Assert.Equal((1f, 0.25f), (Element(screen, "rowA").Opacity, Element(screen, "rowB").Opacity));
    }

    // ---- The fields that depend on a value ----

    [Theory]
    [InlineData("one", "rowA", 0.5f, 1f)]
    [InlineData("two", "rowB", 1f, 0.25f)]
    public void TheFocusAndTheOpenCommand_FollowTheValue(string player, string focus, float opacityA, float opacityB)
    {
        var envelope = Envelope(PlayerParameter);
        envelope["default_focus"] = Choice("rowA", "rowB");
        envelope["on_open_command"] = Choice("EnterOne", "EnterTwo");

        var screen = Open(envelope, ("player", player));

        Assert.Same(Element(screen, focus), _desktop.FocusedKeyboardHandler);
        Assert.Equal((opacityA, opacityB), (Element(screen, "rowA").Opacity, Element(screen, "rowB").Opacity));
    }

    [Fact]
    public void TheRowsAndTheReset_AreOnTheSettingOfTheValue()
    {
        var settings = _players.Service;
        settings.SwapButtons("input.player1", "Attack", "Guard");
        var envelope = Envelope(PlayerParameter);
        envelope["input_binding_rows"] = Rows(Choice("input.player1", "input.player2").ToString());
        envelope["ui_commands"]![0]!["actions"]![0]!["target"] = Choice("input.player1", "input.player2");
        var screen = Open(envelope, ("player", "two"));
        Assert.Equal("attack guard jump", Images(screen));

        Click(screen, "rowA");
        Click(screen, "rowX");
        Assert.Equal("jump guard attack", Images(screen));
        Assert.Equal((Buttons.X, Buttons.B), (settings.GetButton("input.player2", "Attack"), settings.GetButton("input.player1", "Attack")));

        Click(screen, "btnReset");
        Assert.Equal((Buttons.A, Buttons.B), (settings.GetButton("input.player2", "Attack"), settings.GetButton("input.player1", "Attack")));
        Assert.Equal("attack guard jump", Images(screen));
    }

    [Theory]
    [InlineData("one", "high", "high")]
    [InlineData("two", "low", "low")]
    public void ASelector_IsOnTheSettingOfTheValue(string player, string one, string two)
    {
        var envelope = Opener("""{ "type": "quit" }""", PlayerParameter);
        envelope["default_focus"] = "rowSound";
        envelope["selectors"] = Selector(Choice("volume.one", "volume.two"));
        Open(envelope, _volumes, ("player", player));

        Tap(Keys.Right);

        Assert.Equal((one, two), (_volumes.GetValue("volume.one"), _volumes.GetValue("volume.two")));
    }

    // ---- Every value is checked, whatever the screen was opened with ----

    public static TheoryData<string, string, string> WrongChoices => new()
    {
        { "default_focus", """{ "parameter": "side", "values": {} }""", "'default_focus' depends on the parameter 'side', which 'parameters' does not declare" },
        { "default_focus", """{ "parameter": "player", "values": { "one": "rowA" } }""", "'default_focus' has no text for the value 'two' of the parameter 'player'" },
        { "default_focus", """{ "parameter": "player", "values": { "one": "rowA", "two": "" } }""", "'default_focus' has no text for the value 'two'" },
        { "default_focus", """{ "parameter": "player", "values": { "one": "rowA", "two": "rowB", "three": "rowX" } }""", "'default_focus' has a text for the value 'three', which the parameter 'player' does not take" },
        { "default_focus", """{ "parameter": "player", "values": { "one": "rowA", "two": "nobody" } }""", "'default_focus' names 'nobody', which the XAML does not declare" },
        { "default_focus", """{ "parameter": "player", "values": { "one": "rowA", "two": "title2" } }""", "'default_focus' names 'title2', a MGTextBlock that cannot take the focus" },
        { "on_open_command", """{ "parameter": "player", "values": { "one": "EnterOne", "two": "Nothing" } }""", "'on_open_command' names command 'Nothing'" },
        { "on_open_command", """{ "parameter": "player", "values": { "one": "EnterOne", "two": "Leave" } }""", "'on_open_command' names 'Leave', which has a 'quit' action" },
    };

    [Theory]
    [MemberData(nameof(WrongChoices))]
    public void AWrongTextOfAnotherValue_FailsTheLoad(string field, string choice, string expected)
    {
        var envelope = Envelope(PlayerParameter);
        envelope[field] = JObject.Parse(choice);

        string error = LoadFails(envelope, ("player", "one"));

        Assert.Contains("menu.uiscreen", error);
        Assert.Contains(expected, error);
    }

    [Fact]
    public void ASettingOfAnotherValue_IsCheckedToo()
    {
        var rows = Envelope(PlayerParameter);
        rows["input_binding_rows"] = Rows(Choice("input.player1", "game.hints").ToString());
        Assert.Contains("'game.hints', which is not of the type 'input_bindings'", LoadFails(rows));

        var reset = Envelope(PlayerParameter);
        reset["ui_commands"]![0]!["actions"]![0]!["target"] = Choice("input.player1", "nothing");
        Assert.Contains("Command 'Reset' resets setting 'nothing', which the project does not declare", LoadFails(reset));

        var selector = Opener("""{ "type": "quit" }""", PlayerParameter);
        selector["selectors"] = Selector(Choice("volume.one", "speed"));
        string error = Assert.Throws<InvalidOperationException>(() => Build(Load(selector), _volumes)).Message;
        Assert.Contains("the option 'low', which the setting 'speed' does not permit", error);
    }

    [Theory]
    [InlineData("\"onlyTwo\"", "'default_focus' names 'onlyTwo' for every value of the parameters, but the marker 'groupTwo'")]
    [InlineData("""{ "parameter": "player", "values": { "one": "onlyTwo", "two": "rowA" } }""", "'default_focus' names 'onlyTwo' for the value 'one', but the marker 'groupTwo'")]
    public void AFocusTheParametersHide_FailsTheLoad(string focus, string expected)
    {
        var envelope = Envelope(PlayerParameter);
        envelope["default_focus"] = JToken.Parse(focus);

        Assert.Contains(expected, LoadFails(envelope, ("player", "two")));
    }

    [Fact]
    public void AFocusShownWithItsValue_Loads()
    {
        var envelope = Envelope(PlayerParameter);
        envelope["default_focus"] = Choice("rowA", "onlyTwo");

        var screen = Open(envelope, ("player", "two"));

        Assert.Same(Element(screen, "onlyTwo"), _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void ReadingTheTextOfAValue_AllocatesNothing()
    {
        var choice = new UIScreenParameterChoiceData { Parameter = "player" };
        choice.Values.Add("one", "a");
        choice.Values.Add("two", "b");
        var parameters = ScreenParameters.Read(Load(Envelope(PlayerParameter)), null);
        parameters.TextOf("", choice);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++)
        {
            parameters.TextOf("", choice);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    // ---- Given by open_screen ----

    [Fact]
    public void AnAction_OpensTheScreenWithItsValues_AndWithoutThemAsBefore()
    {
        _targets["Buttons"] = Load(Envelope(PlayerParameter));
        var screen = Open(Opener("""{ "type": "open_screen", "target": "Buttons", "parameters": { "player": "two" } }"""));
        Click(screen, "btnReset");
        Assert.Equal("open:Buttons player=two", Assert.Single(_calls));

        screen = Open(Opener("""{ "type": "open_screen", "target": "Buttons" }"""));
        _calls.Clear();
        Click(screen, "btnReset");
        Assert.Equal("open:Buttons", Assert.Single(_calls));
    }

    [Theory]
    [InlineData("""{ "type": "open_screen", "target": "Buttons", "parameters": { "player": "three" } }""",
        "Command 'Reset' opens screen 'Buttons' with the value 'three' for the parameter 'player', which does not take it (it takes: one, two)")]
    [InlineData("""{ "type": "open_screen", "target": "Buttons", "parameters": { "side": "one" } }""",
        "Command 'Reset' opens screen 'Buttons' with the value 'one' for the parameter 'side', which it does not declare (it declares: player)")]
    [InlineData("""{ "type": "open_screen", "target": "Plain", "parameters": { "player": "one" } }""",
        "Command 'Reset' opens screen 'Plain' with the value 'one' for the parameter 'player', but it declares none")]
    [InlineData("""{ "type": "change_world", "target": "a.world", "parameters": { "player": "one" } }""",
        "Command 'Reset' gives 'parameters' to 'change_world': only 'open_screen' takes them")]
    public void AWrongValueInAnAction_FailsTheLoadOfTheCaller(string action, string expected)
    {
        _targets["Buttons"] = Load(Envelope(PlayerParameter));
        _targets["Plain"] = Load(Envelope(""));

        string error = LoadFails(Opener(action));

        Assert.Contains("menu.uiscreen", error);
        Assert.Contains(expected, error);
    }

    [Fact]
    public void TwoScreensThatOpenEachOther_Load()
    {
        var envelope = Opener("""{ "type": "open_screen", "target": "Buttons", "parameters": { "player": "two" } }""", PlayerParameter);
        _targets["Buttons"] = Load(envelope);

        Assert.Equal("title2 groupTwo", Shown(Open(envelope, ("player", "two"))));
    }

    [Fact]
    public void AHostWithoutParameters_RefusesOnlyTheActionsThatGiveSome()
    {
        _opensWithParameters = false;

        Open(Opener("""{ "type": "open_screen", "target": "Buttons" }"""));
        Assert.Contains(
            "Command 'Reset' opens screen 'Buttons' with parameters, which needs a host that opens screens with parameters",
            LoadFails(Opener("""{ "type": "open_screen", "target": "Buttons", "parameters": { "player": "two" } }""")));
    }

    // ---- What the screen remembers ----

    [Fact]
    public void TwoPlayers_EachFindTheirOwnFocus()
    {
        var envelope = Envelope(PlayerParameter);
        envelope["remember_state"] = true;
        envelope["default_focus"] = "rowA";
        var one = Open(envelope, ("player", "one"));
        Tap(Keys.Down);
        Assert.Same(Element(one, "rowB"), _desktop.FocusedKeyboardHandler);
        Close(one);

        var two = Open(envelope, ("player", "two"));
        Assert.Same(Element(two, "rowA"), _desktop.FocusedKeyboardHandler);
        Tap(Keys.Down);
        Tap(Keys.Down);
        Assert.Same(Element(two, "rowX"), _desktop.FocusedKeyboardHandler);
        Close(two);

        // The default is "one": left out or given, it is the same screen.
        one = Open(envelope);
        Assert.Same(Element(one, "rowB"), _desktop.FocusedKeyboardHandler);
        Close(one);
        two = Open(envelope, ("player", "two"));
        Assert.Same(Element(two, "rowX"), _desktop.FocusedKeyboardHandler);
    }

    // ---- Helpers ----

    /// <summary>A screen whose button "btnReset" runs one action.</summary>
    private static JObject Opener(string action, string parameters = "")
    {
        var envelope = Envelope(parameters);
        envelope["ui_commands"]![0]!["actions"] = new JArray(JObject.Parse(action));
        return envelope;
    }

    private sealed class Label : IUIImageResource
    {
        public int Width => 8;
        public int Height => 8;
        public bool IsDisposed => false;
    }

    private static JObject Choice(string one, string two)
        => new() { ["parameter"] = "player", ["values"] = new JObject { ["one"] = one, ["two"] = two } };

    private static JArray Selector(JToken setting) => new(new JObject
    {
        ["element"] = "rowSound",
        ["setting"] = setting,
        ["options"] = JArray.Parse("""[ { "value": "low", "marker": "lowOn" }, { "value": "high" } ]"""),
    });

    private static JObject Rows(string setting) => JObject.Parse($$"""
        { "setting": {{setting}}, "action_images": { "Attack": "label-attack", "Guard": "label-guard", "Jump": "label-jump" },
          "rows": [ { "element": "rowA", "button": "A", "image": "imgA", "held_marker": "heldA" }, { "element": "rowB", "button": "B", "image": "imgB" },
                    { "element": "rowX", "button": "X", "image": "imgX" } ] }
        """);

    private static JObject Envelope(string parameters) => JObject.Parse($$"""
        { "id": "7a1c2f50-3a51-4a0e-9a53-0d6a0f0e7c12", "name": "menu", "parameters": [ {{parameters}} ],
          "ui_commands": [
            { "name": "Reset", "actions": [ { "type": "reset_setting", "target": "input.player1" } ] },
            { "name": "EnterOne", "actions": [ { "type": "animate", "target": "rowA", "property": "Opacity", "from": 0.5, "to": 0.5, "duration_seconds": 0 } ] },
            { "name": "EnterTwo", "actions": [ { "type": "animate", "target": "rowB", "property": "Opacity", "from": 0.25, "to": 0.25, "duration_seconds": 0 } ] },
            { "name": "Leave", "actions": [ { "type": "quit" } ] } ] }
        """);

    private static UIScreenAsset Load(JObject envelope)
    {
        var asset = new UIScreenAsset();
        asset.Load(envelope);
        asset.SourceXamlFile = "screen.xaml";
        return asset;
    }

    private MGElement Element(DataDrivenScreen screen, string name)
        => _windows[screen].TryGetElementByName(name, out MGElement element) ? element : throw new InvalidOperationException(name);

    private string Shown(DataDrivenScreen screen)
        => string.Join(" ", new[] { "title1", "picture1", "title2", "groupTwo" }.Where(name => Element(screen, name).Visibility == Visibility.Visible));

    /// <summary>The images of the rows A, B and X, without their "label-".</summary>
    private string Images(DataDrivenScreen screen)
        => string.Join(" ", new[] { "imgA", "imgB", "imgX" }.Select(name => ((MGImage)Element(screen, name)).SourceName["label-".Length..]));

    private UIScreenActionContext Context(UserSettingsService settings, CasaEngineGame? game = null) => new()
    {
        Game = game,
        ScreenExists = _ => true,
        WorldExists = _ => true,
        AcquireSound = _ => throw new NotSupportedException(),
        AcquireFont = _ => new MemoryStream(),
        IsTopScreen = screen => ReferenceEquals(_stack.Top, screen),
        OpenScreen = name => _calls.Add($"open:{name}"),
        OpenScreenWithParameters = _opensWithParameters
            ? (name, parameters) => _calls.Add($"open:{name} {string.Join(" ", parameters.Select(pair => $"{pair.Key}={pair.Value}"))}")
            : null,
        ReadScreenParameters = _opensWithParameters ? name => _targets[name].Parameters : null,
        CloseScreen = Close,
        ChangeWorld = name => _calls.Add($"world:{name}"),
        PlaySound = _ => { },
        Quit = () => _calls.Add("quit"),
        StartFade = _ => { },
        IsFadeRunning = () => false,
        HasUIInputMapping = true,
        UserSettings = settings,
        Memory = _memory,
    };

    private DataDrivenScreen Build(UIScreenAsset asset, params (string Name, string Value)[] parameters) => Build(asset, _players.Service, parameters);

    private DataDrivenScreen Build(UIScreenAsset asset, UserSettingsService settings, params (string Name, string Value)[] parameters)
    {
        var given = parameters.Length == 0 ? null : parameters.ToDictionary(pair => pair.Name, pair => pair.Value);
        var screen = new DataDrivenScreen(asset, Path.Combine(_root, "menu.uiscreen"), Context(settings), given);
        _windows[screen] = screen.BuildWindow(_desktop);
        return screen;
    }

    private DataDrivenScreen Open(JObject envelope, params (string Name, string Value)[] parameters) => Open(Load(envelope), parameters);

    private DataDrivenScreen Open(JObject envelope, UserSettingsService settings, params (string Name, string Value)[] parameters)
        => Show(Build(Load(envelope), settings, parameters));

    private DataDrivenScreen Open(UIScreenAsset asset, params (string Name, string Value)[] parameters) => Show(Build(asset, parameters));

    private DataDrivenScreen Show(DataDrivenScreen screen)
    {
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

    private string LoadFails(JObject envelope, params (string Name, string Value)[] parameters)
        => Assert.Throws<InvalidOperationException>(() => Build(Load(envelope), parameters)).Message;

    /// <summary>What a mouse click ends as, once MGUI found the button under the pointer.</summary>
    private void Click(DataDrivenScreen screen, string name)
    {
        Assert.True(((MGButton)Element(screen, name)).TryHandleNavigationAction(UINavigationAction.Submit));
        Frames(2);
    }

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
