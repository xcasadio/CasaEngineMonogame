using CasaEngine.Framework.Application;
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
        public Scene()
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

            View.UIView = new FirstScreenTests.StubUIViewRuntime { IsModal = true };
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

    private static DebugTool Tool(Scene scene, string id)
    {
        Assert.True(scene.Game.DebugTools.TryFind(id, out var tool), id);
        return tool;
    }
}
