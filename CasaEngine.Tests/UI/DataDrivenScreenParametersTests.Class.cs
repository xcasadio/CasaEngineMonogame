using CasaEngine.EditorServices;
using CasaEngine.Engine.Input;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.RPGDemo;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>The class a screen names in <c>screen_class_name</c> (ADR-0426). The test assembly stands for the one of the game.</summary>
public sealed partial class DataDrivenScreenParametersTests
{
    [Fact]
    public void AScreenThatNamesItsClass_IsAnInstanceOfIt_AndHoldsItsEnvelopeUntilItCloses()
    {
        var (assets, screen) = Create(Classed(typeof(RuledScreen).FullName));

        Assert.IsType<RuledScreen>(screen);
        _windows[screen] = screen.BuildWindow(_desktop);
        Show(screen);
        Click(screen, "btnReset");
        Assert.Equal("quit", Assert.Single(_calls));
        Assert.Equal(0, assets.CollectUnreferenced());

        Close(screen);
        Assert.Equal(1, assets.CollectUnreferenced());
    }

    [Fact]
    public void AScreenWithoutClass_IsADataDrivenScreen()
        => Assert.Equal(typeof(DataDrivenScreen), Create(Classed(null)).Screen.GetType());

    [Theory]
    [InlineData("Game.Missing", "no public top-level type has this full name")]
    [InlineData("CasaEngine.Tests.Scripting.StatefulEntityScriptStub", "is not a CasaEngine.Framework.UI.DataDrivenScreen")]
    public void AWrongClass_FailsTheOpening_AndGivesTheEnvelopeBack(string className, string expected)
    {
        var assets = Assets(Classed(className), out var id);

        string error = Assert.Throws<ScriptTypeResolutionException>(() => DataDrivenScreen.Create(assets, id, Context(_players.Service), null)).Message;

        Assert.Contains("screen_class_name", error);
        Assert.Contains(className, error);
        Assert.Contains("menu.uiscreen", error);
        Assert.Contains(expected, error);
        Assert.Equal(1, assets.CollectUnreferenced());
    }

    [Fact]
    public void AClassThatIsNoText_FailsTheLoad()
    {
        var envelope = Envelope("");
        envelope["screen_class_name"] = 3;

        Assert.Contains("'screen_class_name' must be a string", LoadFails(envelope));
    }

    [Fact]
    public void AClassBuiltByCode_SaysItHasNoEnvelope()
        => Assert.Contains("has no envelope", Assert.Throws<InvalidOperationException>(() => new RuledScreen().BuildWindow(_desktop)).Message);

    [Theory]
    [InlineData(null)]
    [InlineData("Game.ModeSelectScreen")]
    public void TheClass_IsWrittenOnlyWhenTheScreenNamesOne(string? className)
    {
        Assert.True(EditorAssetJsonSerializer.TrySerialize(Load(Classed(className)), out var document));

        Assert.Equal(className, (string?)document["screen_class_name"]);
        Assert.Equal(className != null, document.ContainsKey("screen_class_name"));
        Assert.Equal(className ?? "", Load(document).ScreenClassName);
    }

    // ---- What the class can do ----

    [Theory]
    [InlineData("one", "rowA")]
    [InlineData("two", "rowX")]
    public void TheClass_ReadsItsParametersAndChoosesTheFocus_BeforeTheOpenCommand(string player, string focus)
    {
        var envelope = Ruled();
        envelope["default_focus"] = "rowA";
        envelope["on_open_command"] = "EnterOne";
        var screen = BuildRuled(envelope, null, ("player", player));

        // No frame has run.
        Assert.Equal(new[] { $"loaded {player}", "command EnterOne" }, screen.Log);

        Show(screen);
        Assert.Same(Element(screen, focus), _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void TheFocusOfTheClass_ComesBeforeTheOneTheScreenRemembers()
    {
        var envelope = Ruled();
        envelope["remember_state"] = true;
        envelope["default_focus"] = "rowA";
        var screen = Show(BuildRuled(envelope, null, ("player", "two")));
        Tap(Keys.Up);
        Assert.Same(Element(screen, "rowB"), _desktop.FocusedKeyboardHandler);
        Close(screen);

        screen = Show(BuildRuled(envelope, null, ("player", "two")));

        Assert.Same(Element(screen, "rowX"), _desktop.FocusedKeyboardHandler);
    }

    [Fact]
    public void ACommandWithoutActions_IsASignalToTheClass()
    {
        var screen = OpenRuled();

        Click(screen, "btnReset");

        Assert.Equal(new[] { "loaded one", "command Reset" }, screen.Log);
        Assert.Empty(_calls);
    }

    [Fact]
    public void TheClass_RunsACommandUnderTheRuleOfAClick()
    {
        var screen = OpenRuled();

        Assert.True(screen.Run("Leave"));
        Assert.False(screen.Run("Reset"));
        Frames(1);
        Assert.Equal("quit", Assert.Single(_calls));
        Assert.Equal("command Leave", screen.Log[^1]);

        // The list waits for an animation of a second: the class is told once, and refused until the end.
        Assert.True(screen.Run("Wait"));
        Frames(1);
        Assert.False(screen.Run("Leave"));
        Frames(80);
        Assert.Single(screen.Log, "command Wait");
        Assert.True(screen.Run("Leave"));
    }

    [Fact]
    public void WrongNames_FailWithTheFileAndTheName()
    {
        var screen = OpenRuled();

        foreach (var (call, expected) in new (Action, string)[]
                 {
                     (() => screen.Parameter("side"), "'side', which it does not declare (it declares: player)"),
                     (() => screen.Run("Nothing"), "'Nothing', which 'ui_commands' does not declare"),
                     (() => screen.Play("nothing"), "'nothing', which 'ui_animations' does not declare"),
                     (() => screen.StopPlaying("nothing"), "'nothing', which 'ui_animations' does not declare"),
                 })
        {
            string error = Assert.Throws<InvalidOperationException>(call).Message;
            Assert.Contains("menu.uiscreen", error);
            Assert.Contains(expected, error);
        }

        Assert.Contains("only in OnLoaded", Assert.Throws<InvalidOperationException>(() => screen.Focus("rowA")).Message);
    }

    [Fact]
    public void TheClass_PlaysTwoAnimationsTogether_AndTheScreenStillTakesACommand()
    {
        var screen = OpenRuled();

        screen.Play("first");
        Frames(10);
        screen.Play("second");
        Frames(10);

        Assert.InRange(Element(screen, "title1").Opacity, 0.25f, 0.4f);
        Assert.InRange(Element(screen, "picture1").Opacity, 0.1f, 0.2f);
        Assert.True(screen.Run("Leave"));
        Frames(1);
        Assert.Equal("quit", Assert.Single(_calls));
        Assert.InRange(Element(screen, "title1").Opacity, 0.25f, 0.45f);
    }

    [Fact]
    public void AnAnimationPlayedAgain_StartsOver_AndRunsItsCompletedCommandOnce()
    {
        var screen = OpenRuled();
        screen.Play("first");
        Frames(40);

        screen.Play("first");
        Frames(40);
        Assert.InRange(Element(screen, "title1").Opacity, 0.55f, 0.7f);
        Assert.DoesNotContain("command Reset", screen.Log);

        Frames(60);
        Assert.Single(screen.Log, "command Reset");
    }

    [Fact]
    public void AStoppedAnimation_GivesTheValueBack_RunsNoCommand_AndCanPlayAgain()
    {
        var screen = OpenRuled();
        screen.StopPlaying("first");
        screen.Play("first");
        Frames(20);

        screen.StopPlaying("first");
        Assert.Equal(1f, Element(screen, "title1").Opacity);
        Frames(80);
        Assert.DoesNotContain("command Reset", screen.Log);

        screen.Play("first");
        Frames(80);
        Assert.Single(screen.Log, "command Reset");
    }

    [Fact]
    public void ClosingTheScreen_StopsItsAnimations_AndTheLaterCallsDoNothing()
    {
        var screen = OpenRuled();
        screen.Play("first");
        Frames(10);

        Close(screen);
        screen.Play("first");
        screen.StopPlaying("first");
        Frames(80);

        Assert.DoesNotContain("command Reset", screen.Log);
    }

    [Fact]
    public void AClassThatExtendsUpdate_ReadsTwoPlayers_AndChangesTwoControlsOnTheSameFrame()
    {
        var game = RpgDemoLifecycleRig.CreateWorld(out var input).Game;
        var pads = new TwoPads();
        input.SetProviders(new NoKeyboard(), new NoMouse(), pads);
        input.PlayerInputMappings.Load(() =>
        {
            var mapping = new ButtonsMapping { Name = "game" };
            mapping.Buttons.Add(new InputMapping { Name = "Attack", KeyButton = new KeyButton(Buttons.A), AlternativeKeyButton = new KeyButton() });
            return mapping;
        });
        var screen = (RuledScreen)Show(BuildRuled(Ruled(), game));
        string Texts() => $"{((MGTextBlock)Element(screen, "title1")).Text} {((MGTextBlock)Element(screen, "picture1")).Text}";

        Assert.Equal("free free", Texts());
        pads.IsHeld = true;
        input.Update(new GameTime(_now, _step));
        Frames(1);

        Assert.Equal("held held", Texts());
    }

    private static JObject Ruled()
    {
        var envelope = Classed(typeof(RuledScreen).FullName, PlayerParameter);
        var commands = (JArray)envelope["ui_commands"]!;
        commands[0]["actions"] = new JArray();
        commands.Add(JObject.Parse("""
            { "name": "Wait", "actions": [
              { "type": "animate", "target": "rowB", "property": "Opacity", "from": 0, "to": 1, "duration_seconds": 1 }, { "type": "wait_animations" } ] }
            """));
        envelope["ui_animations"] = new JArray(FadeIn("first", "title1", "Reset"), FadeIn("second", "picture1", null));
        return envelope;
    }

    /// <summary>An opacity from 0 to 1 in one second.</summary>
    private static JObject FadeIn(string name, string element, string? completedCommand)
    {
        var animation = JObject.Parse($$"""
            { "name": "{{name}}", "animation": { "version": 1, "root": {
              "kind": "Property", "element": "{{element}}", "path": "Opacity", "valueType": "Single", "from": "0", "to": "1", "duration": "00:00:01" } } }
            """);
        if (completedCommand != null)
        {
            animation["completed_command"] = completedCommand;
        }

        return animation;
    }

    private RuledScreen OpenRuled() => (RuledScreen)Show(BuildRuled(Ruled(), null));

    private RuledScreen BuildRuled(JObject envelope, CasaEngineGame? game, params (string Name, string Value)[] parameters)
    {
        var screen = (RuledScreen)Create(envelope, game, parameters).Screen;
        _windows[screen] = screen.BuildWindow(_desktop);
        return screen;
    }

    private sealed class TwoPads : IGamePadStateProvider
    {
        public bool IsHeld { get; set; }

        public GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone gamePadDeadZone)
            => new(Vector2.Zero, Vector2.Zero, 0f, 0f, IsHeld && playerIndex <= PlayerIndex.Two ? Buttons.A : 0);
    }

    private sealed class NoKeyboard : IKeyboardStateProvider
    {
        public KeyboardState GetState() => default;
    }

    private sealed class NoMouse : IMouseStateProvider
    {
        public MouseState GetState() => default;
    }

    private static JObject Classed(string? className, string parameters = "")
    {
        var envelope = Opener("""{ "type": "quit" }""", parameters);
        if (className != null)
        {
            envelope["screen_class_name"] = className;
        }

        return envelope;
    }

    private AssetContentManager Assets(JObject envelope, out string id)
    {
        var asset = Load(envelope);
        asset.FileName = "menu.uiscreen";
        var assets = new AssetContentManager { RuntimeContext = new EngineRuntimeContext(new ProjectSettings(), _root, _ => null) };
        assets.Register(asset.Id, asset).Dispose();
        id = asset.Id.ToString();
        return assets;
    }

    private (AssetContentManager Assets, DataDrivenScreen Screen) Create(JObject envelope, CasaEngineGame? game = null, params (string Name, string Value)[] parameters)
    {
        var assets = Assets(envelope, out string id);
        return (assets, DataDrivenScreen.Create(assets, id, Context(_players.Service, game), parameters.ToDictionary(pair => pair.Name, pair => pair.Value)));
    }
}

/// <summary>A class of a game, found by its full name like the ones of a gameplay assembly.</summary>
public class RuledScreen : DataDrivenScreen
{
    private MGTextBlock _first = null!;
    private MGTextBlock _second = null!;

    public List<string> Log { get; } = new();

    public bool Run(string command) => TryRunCommand(command);
    public string Parameter(string name) => GetParameter(name);
    public void Focus(string element) => SetDefaultFocus(element);
    public void Play(string animation) => PlayAnimation(animation);
    public void StopPlaying(string animation) => StopAnimation(animation);

    public override void Update(GameTime gameTime)
    {
        if (Game != null)
        {
            Show(_first, PlayerIndex.One);
            Show(_second, PlayerIndex.Two);
        }

        base.Update(gameTime);
    }

    protected override void OnLoaded()
    {
        _first = FindControl<MGTextBlock>("title1");
        _second = FindControl<MGTextBlock>("picture1");

        // The envelopes of a few tests declare no parameter.
        if (Asset.Parameters.Count > 0)
        {
            Log.Add($"loaded {GetParameter("player")}");
            if (GetParameter("player") == "two")
            {
                SetDefaultFocus("rowX");
            }
        }
    }

    protected override void OnCommand(string name) => Log.Add($"command {name}");

    private void Show(MGTextBlock text, PlayerIndex player)
        => text.Text = Game.InputComponent.PlayerInputMappings.TryGet(player, "Attack", out var attack) && attack.Pressed ? "held" : "free";
}
