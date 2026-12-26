using CasaEngine.Engine.Input;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;
using ButtonState = Microsoft.Xna.Framework.Input.ButtonState;

namespace CasaEngine.Tests.DebugTools;

/// <summary>
/// A modal screen of the game makes its view the target of the router, which then gives the game no keyboard and no mouse.
/// The tools are not the game: the menu and the free camera read the window.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class DebugToolsModalInputTests
{
    private sealed class Window : IWindowInputSource
    {
        public Keys[] Down { get; set; } = [];
        public MouseState Mouse { get; set; }

        public WindowInputSnapshot GetSnapshot() => new(new KeyboardState(Down), Mouse);
    }

    /// <summary>A game run alone, its whole input update, with a modal screen on its only view.</summary>
    private sealed class Scene
    {
        public Scene(bool modal = true)
        {
            Rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
            Input = new InputComponent(Game);
            Input.InputRouter = new InputRouter(Rig.Manager.ViewManager);
            Rig.Set(typeof(CasaEngineGame), "<InputComponent>k__BackingField", Input);
            Rig.Context.WindowInputSource = Window;
            Input.SetFallbackInputSource(Window);

            Rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
            Rig.UpdateWorld();
            Frame();

            Game.DebugTools.IsEnabled = true;
            Game.CreateDebugMenuHost = () => Host = new DebugToolsMenuTests.Host();

            View.UIView = new FirstScreenTests.StubUIViewRuntime { IsModal = modal };
        }

        public HeadlessGameRig Rig { get; }
        public CasaEngineGame Game => Rig.Game;
        public InputComponent Input { get; }
        public Window Window { get; } = new();
        public DebugToolsMenuTests.Host? Host { get; private set; }
        public RenderView View => Rig.Manager.ViewManager.ActiveView;

        public void Frame()
        {
            Rig.Update();
            Input.Update(HeadlessGameRig.Time());
            Game.UpdateDebugMenu(HeadlessGameRig.Time());
        }

        public void Press(Keys key)
        {
            Window.Down = [key];
            Frame();
            Window.Down = [];
            Frame();
        }
    }

    private static MouseState Mouse(int x, int y, bool left = false, bool right = false)
        => new(x, y, 0, left ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released,
            right ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released);

    [Fact]
    public void TheMenuKey_OpensAndClosesTheMenu()
    {
        var scene = new Scene();

        scene.Press(Keys.F10);
        Assert.True(scene.Game.IsDebugMenuOpen);

        scene.Press(Keys.F10);
        Assert.False(scene.Game.IsDebugMenuOpen);
    }

    [Fact]
    public void TheGame_StillReadsNoKey()
    {
        var scene = new Scene();
        scene.Window.Down = [Keys.Space];

        scene.Frame();

        Assert.False(scene.Input.KeyboardManager.IsKeyPressed(Keys.Space));
    }

    [Fact]
    public void AClickOnTheMenu_DoesNotReachTheInterfaceOfTheGame()
    {
        var scene = new Scene();
        var surface = new BackBufferSurface(new Rectangle(0, 0, 640, 360));
        scene.Game.SetWindowUI(new FirstScreenTests.StubUIViewRuntime(), surface);
        var gameInterface = new ViewRenderHost(scene.Game, surface, scene.Window);
        var modalScreen = new ViewRenderHost(scene.Game, scene.View.Surface, scene.Window);
        scene.Press(Keys.F10);
        var menu = scene.Host!.Desktop.Windows[0];

        scene.Window.Mouse = Mouse(menu.Left + 30, menu.Top + 30);
        scene.Frame();
        scene.Window.Mouse = Mouse(menu.Left + 30, menu.Top + 30, left: true);
        scene.Frame();

        Assert.NotEqual(DebugInputCapture.None, scene.Game.DebugInputCapture & DebugInputCapture.Mouse);
        Assert.Equal(ButtonState.Released, gameInterface.GetMouseState().LeftButton);
        Assert.Equal(ButtonState.Released, modalScreen.GetMouseState().LeftButton);
    }

    [Fact]
    public void TheFreeCamera_Answers()
    {
        var scene = new Scene();
        var result = scene.Game.DebugTools.TrySet(Tool(scene, "camera.free"), DebugToolValue.Toggle(true));
        Assert.True(result.Succeeded, result.Error);
        scene.Frame();
        var start = scene.Game.DebugTools.Read(Tool(scene, "camera.position")).AsVector();

        scene.Window.Mouse = Mouse(0, 0, right: true);
        scene.Window.Down = [Keys.PageUp];
        scene.Frame();
        scene.Frame();

        Assert.True(Vector3.Distance(start, scene.Game.DebugTools.Read(Tool(scene, "camera.position")).AsVector()) > 0f);
    }

    [Theory]
    [InlineData("key")]
    [InlineData("tools")]
    [InlineData("window")]
    public void AKeyHeldWhenTheMenuCloses_StaysTakenUntilReleased(string closedBy)
    {
        var scene = new Scene(modal: false);
        var surface = new BackBufferSurface(new Rectangle(0, 0, 640, 360));
        scene.Game.SetWindowUI(new FirstScreenTests.StubUIViewRuntime(), surface);
        var gameInterface = new ViewRenderHost(scene.Game, surface, scene.Window);
        scene.Press(Keys.F10);
        scene.Window.Down = [Keys.Space];
        scene.Frame();

        if (closedBy == "key")
        {
            scene.Window.Down = [Keys.Space, Keys.F10];
        }
        else if (closedBy == "tools")
        {
            scene.Game.DebugTools.IsEnabled = false;
        }
        else
        {
            scene.Host!.Desktop.Windows[0].TryCloseWindow();
        }

        scene.Frame();
        scene.Frame();
        Assert.False(scene.Game.IsDebugMenuOpen);
        Assert.False(scene.Input.Keyboard.IsKeyDown(Keys.Space));
        Assert.False(gameInterface.GetKeyboardState().IsKeyDown(Keys.Space));

        // A key pressed after the closing is the game's, the menu key among them.
        Keys other = closedBy == "key" ? Keys.F10 : Keys.A;
        scene.Window.Down = [Keys.Space, other];
        scene.Frame();
        Assert.True(scene.Input.Keyboard.IsKeyDown(other));
        Assert.True(gameInterface.GetKeyboardState().IsKeyDown(other));
        Assert.False(scene.Input.Keyboard.IsKeyDown(Keys.Space));

        scene.Window.Down = [];
        scene.Frame();
        scene.Window.Down = [Keys.Space];
        scene.Frame();
        Assert.True(scene.Input.Keyboard.IsKeyDown(Keys.Space));
    }

    /// <summary>A game run alone, no modal screen: its player reads its actions from the input component.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheActionsOfThePlayer_DoNotFire_WhileTheMenuOrTheFreeCameraHoldsTheDevices(bool freeCamera)
    {
        var scene = new Scene(modal: false);
        scene.Input.InputMappingManager.AddInputMapping(Action("Jump", new KeyButton(Keys.Space)));
        scene.Input.InputMappingManager.AddInputMapping(Action("Fire", new KeyButton(MouseButtons.LeftButton)));
        var player = new PlayerInput(new PlayerController(), scene.Input);

        var at = new Point(5, 5);
        Devices(scene, at, held: true);
        Assert.True(player.GetButtonState("Jump").IsKeyPressed);
        Assert.True(player.GetButtonState("Fire").IsKeyPressed);
        Devices(scene, at, held: false);

        if (freeCamera)
        {
            Assert.True(scene.Game.DebugTools.TrySet(Tool(scene, "camera.free"), DebugToolValue.Toggle(true)).Succeeded);
            scene.Frame();
        }
        else
        {
            scene.Press(Keys.F10);
            Assert.True(scene.Game.IsDebugMenuOpen);

            // Beside the menu the mouse stays with the game; the keyboard is the menu's.
            Devices(scene, at, held: true);
            Assert.False(player.GetButtonState("Jump").IsKeyPressed);
            Assert.True(player.GetButtonState("Fire").IsKeyPressed);
            Devices(scene, at, held: false);

            var menu = scene.Host!.Desktop.Windows[0];
            at = new Point(menu.Left + 30, menu.Top + 30);
            Devices(scene, at, held: false);
        }

        Devices(scene, at, held: true);

        Assert.False(player.GetButtonState("Jump").IsKeyPressed);
        Assert.False(player.GetButtonState("Fire").IsKeyPressed);
    }

    private static void Devices(Scene scene, Point at, bool held)
    {
        scene.Window.Down = held ? [Keys.Space] : [];
        scene.Window.Mouse = Mouse(at.X, at.Y, left: held);
        scene.Frame();
    }

    private static InputMapping Action(string name, KeyButton button) => new()
    {
        Name = name,
        ButtonBehavior = ButtonBehaviors.DigitalInput,
        KeyButton = button,
        AlternativeKeyButton = new KeyButton(),
    };

    private static DebugTool Tool(Scene scene, string id)
    {
        Assert.True(scene.Game.DebugTools.TryFind(id, out var tool), id);
        return tool;
    }
}
