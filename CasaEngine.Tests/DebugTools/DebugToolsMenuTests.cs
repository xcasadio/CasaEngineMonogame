using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The in-game menu: its key, what it takes from the game, and its closing.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class DebugToolsMenuTests
{
    internal sealed class Host : IDebugMenuHost
    {
        private readonly HeadlessUiTestHarness.HeadlessRuntime _runtime;
        private int _time;

        public Host()
        {
            (Desktop, _runtime) = HeadlessUiTestHarness.NewDesktop(800, 600);
        }

        public MGDesktop Desktop { get; }
        public bool IsMouseVisible { get; set; }
        public int Draws { get; private set; }
        public bool IsDisposed { get; private set; }

        public void Update(GameTime gameTime) => HeadlessUiTestHarness.AdvanceFrame(_runtime, Desktop, _time += 16);

        public void Draw() => Draws++;

        public void Dispose() => IsDisposed = true;
    }

    private sealed class Scene
    {
        public Scene(GameplayExecutionPolicy? policy = null, bool enabled = true)
        {
            Rig = new HeadlessGameRig(policy);
            Game.DebugTools.IsEnabled = enabled;
            Game.CreateDebugMenuHost = () =>
            {
                Hosts++;
                return Host = new Host { IsMouseVisible = IsMouseVisible };
            };
        }

        public HeadlessGameRig Rig { get; }
        public CasaEngineGame Game => Rig.Game;
        public Host? Host { get; private set; }
        public bool IsMouseVisible { get; set; }
        public int Hosts { get; private set; }

        public DebugInputCapture Input(Keys[]? keys = null, int x = 700, int y = 500, bool pressed = false)
        {
            Game.ReadDebugMenuInput(new KeyboardState(keys ?? []), Mouse(x, y, pressed));
            Game.UpdateDebugMenu(HeadlessGameRig.Time());
            return Game.DebugInputCapture;
        }

        public void PressMenuKey()
        {
            Input([Keys.F10]);
            Input();
        }

        private static MouseState Mouse(int x, int y, bool pressed)
            => new(x, y, 0, pressed ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released,
                ButtonState.Released, ButtonState.Released);
    }

    [Fact]
    public void WithTheToolsOff_TheKeyDoesNothing()
    {
        var scene = new Scene(enabled: false);

        scene.PressMenuKey();

        Assert.Equal(0, scene.Hosts);
        Assert.False(scene.Game.IsDebugMenuOpen);
        Assert.Equal(DebugInputCapture.None, scene.Game.DebugInputCapture);
    }

    [Fact]
    public void UnderTheEditor_TheKeyDoesNothing()
    {
        var scene = new Scene(GameplayExecutionPolicies.EditorFullGame);

        scene.PressMenuKey();

        Assert.False(scene.Game.IsDebugMenuOpen);
    }

    [Fact]
    public void TheKey_OpensTheMenuAndClosesIt()
    {
        var scene = new Scene();

        // The frame that opens the menu still belongs to the game.
        Assert.Equal(DebugInputCapture.None, scene.Input([Keys.F10]));
        Assert.True(scene.Game.IsDebugMenuOpen);
        Assert.Single(scene.Host!.Desktop.Windows);
        Assert.Equal(DebugInputCapture.Keyboard, scene.Input());

        // Held, it does not toggle again.
        scene.Input([Keys.F10]);
        Assert.False(scene.Game.IsDebugMenuOpen);
        scene.Input([Keys.F10]);
        Assert.False(scene.Game.IsDebugMenuOpen);
        Assert.Equal(DebugInputCapture.None, scene.Input());
        Assert.Empty(scene.Host.Desktop.Windows);

        scene.PressMenuKey();
        Assert.Equal(1, scene.Hosts);
        Assert.Single(scene.Host.Desktop.Windows);
    }

    [Fact]
    public void TheWindowInterfaceOfTheGame_IsNotReplaced()
    {
        var scene = new Scene();
        var gameInterface = new FirstScreenTests.StubUIViewRuntime();
        scene.Game.SetWindowUI(gameInterface, new BackBufferSurface(new Rectangle(0, 0, 640, 360)));

        scene.PressMenuKey();

        Assert.True(scene.Game.IsDebugMenuOpen);
        Assert.Same(gameInterface, scene.Game.WindowUI);
    }

    [Fact]
    public void TheMouse_IsTakenOverTheMenuOnly()
    {
        var scene = new Scene();
        scene.PressMenuKey();
        var window = scene.Host!.Desktop.Windows[0];
        int inside = window.Left + 30;
        int top = window.Top + 30;

        Assert.Equal(DebugInputCapture.Keyboard, scene.Input(x: 700, y: 500));
        Assert.Equal(DebugInputCapture.Keyboard | DebugInputCapture.Mouse, scene.Input(x: inside, y: top));

        // A gesture keeps the side it started on.
        Assert.Equal(DebugInputCapture.Keyboard | DebugInputCapture.Mouse, scene.Input(x: inside, y: top, pressed: true));
        Assert.Equal(DebugInputCapture.Keyboard | DebugInputCapture.Mouse, scene.Input(x: 700, y: 500, pressed: true));
        Assert.Equal(DebugInputCapture.Keyboard, scene.Input(x: 700, y: 500));
        Assert.Equal(DebugInputCapture.Keyboard, scene.Input(x: 700, y: 500, pressed: true));
        Assert.Equal(DebugInputCapture.Keyboard, scene.Input(x: inside, y: top, pressed: true));
    }

    [Fact]
    public void ClosingItsWindow_ClosesTheMenu()
    {
        var scene = new Scene();
        scene.PressMenuKey();

        scene.Host!.Desktop.Windows[0].TryCloseWindow();
        scene.Input();

        Assert.False(scene.Game.IsDebugMenuOpen);
        Assert.Equal(DebugInputCapture.None, scene.Game.DebugInputCapture);
    }

    [Fact]
    public void TurningTheToolsOff_ClosesTheMenu()
    {
        var scene = new Scene();
        scene.PressMenuKey();

        scene.Game.DebugTools.IsEnabled = false;
        scene.Input();

        Assert.False(scene.Game.IsDebugMenuOpen);
        Assert.Equal(DebugInputCapture.None, scene.Game.DebugInputCapture);
    }

    [Theory]
    [InlineData("key")]
    [InlineData("tools")]
    [InlineData("window")]
    public void AGestureHeldWhenTheMenuCloses_StaysTakenUntilReleased(string closedBy)
    {
        var scene = new Scene();
        scene.PressMenuKey();
        var window = scene.Host!.Desktop.Windows[0];
        int inside = window.Left + 30;
        int top = window.Top + 30;
        scene.Input(x: inside, y: top);
        scene.Input(x: inside, y: top, pressed: true);

        if (closedBy == "key")
        {
            scene.Input([Keys.F10], inside, top, pressed: true);
        }
        else if (closedBy == "tools")
        {
            scene.Game.DebugTools.IsEnabled = false;
        }
        else
        {
            window.TryCloseWindow();
        }

        Assert.Equal(DebugInputCapture.Mouse, scene.Input(x: 700, y: 500, pressed: true));
        Assert.False(scene.Game.IsDebugMenuOpen);
        Assert.Equal(DebugInputCapture.Mouse, scene.Input(x: 700, y: 500, pressed: true));
        Assert.Equal(DebugInputCapture.None, scene.Input(x: 700, y: 500));
        Assert.Equal(DebugInputCapture.None, scene.Input(x: 700, y: 500, pressed: true));
    }

    [Fact]
    public void AGestureOfTheGame_IsNotTakenWhenTheMenuCloses()
    {
        var scene = new Scene();
        scene.PressMenuKey();
        scene.Input(pressed: true);
        scene.Input([Keys.F10], pressed: true);

        Assert.Equal(DebugInputCapture.None, scene.Input(pressed: true));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheEntityChosen_IsLetGoWhenItsWorldIsLeft_WhileNothingShowsIt(bool menuClosed)
    {
        var scene = new Scene(GameplayExecutionPolicies.Runtime);
        var panel = ChooseAnEntity(scene);
        if (menuClosed)
        {
            scene.PressMenuKey();
        }
        else
        {
            // Open on its other tab, the entities are not read either.
            scene.Game.DebugMenuTabs.ShowTools();
        }

        scene.Rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("Second", "Camera"));
        scene.Rig.UpdateWorld();
        scene.Input();

        Assert.Equal(Guid.Empty, panel.SelectedId);
    }

    [Fact]
    public void AClosedMenu_DoesNotReadTheEntities()
    {
        var scene = new Scene(GameplayExecutionPolicies.Runtime);
        var panel = ChooseAnEntity(scene);
        scene.PressMenuKey();
        int listed = panel.Tree.Items.Count;
        var world = scene.Rig.Manager.CurrentWorld;
        world.AddEntity(new Entity { Name = "Added" });
        world.EnterPendingEntities();
        panel.SearchText = "no entity has this name";

        scene.Input();
        scene.Input();

        Assert.Equal(listed, panel.Tree.Items.Count);
    }

    [Fact]
    public void AClickOnTheMenu_DoesNotChooseWhatIsBehindIt()
    {
        var scene = new Scene(GameplayExecutionPolicies.Runtime);
        var panel = ChooseAnEntity(scene);
        var chosen = panel.SelectedId;
        var window = scene.Host!.Desktop.Windows[0];

        // Behind the title bar there is nothing: a click that went through would choose none.
        scene.Input(x: window.Left + 100, y: window.Top + 5, pressed: true);
        scene.Input(x: window.Left + 100, y: window.Top + 5);

        Assert.Equal(chosen, panel.SelectedId);
    }

    [Fact]
    public void TurningTheToolsOff_TurnsOffTheStateAboveTheEntity()
    {
        var scene = new Scene();
        var tools = scene.Game.DebugTools;
        Assert.True(tools.TryFind("inspect.overlay", out var overlay));
        Assert.True(tools.TrySet(overlay, DebugToolValue.Toggle(true)).Succeeded);

        tools.IsEnabled = false;
        tools.IsEnabled = true;

        Assert.False(tools.Read(overlay).AsBool());
    }

    private static EntityInspectorPanel ChooseAnEntity(Scene scene)
    {
        scene.Rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        scene.Rig.UpdateWorld();
        scene.PressMenuKey();
        scene.Game.DebugMenuTabs.ShowEntities();
        scene.Input();
        var panel = scene.Game.DebugMenuTabs.Entities;
        var entity = scene.Rig.Manager.CurrentWorld.Entities.First();
        panel.Select(entity.Id);
        Assert.Equal(entity.Id, panel.SelectedId);
        return panel;
    }

    [Fact]
    public void AToolOfTheGameWhoseAvailabilityThrows_DoesNotBreakTheMenu()
    {
        var scene = new Scene();
        scene.Game.DebugTools.Register(new DebugToggle("game.broken", "Broken", "Game", "Throws.", () => false, _ => { })
        {
            Unavailable = () => throw new InvalidOperationException("boom"),
        });

        scene.PressMenuKey();
        scene.Input();

        Assert.True(scene.Game.IsDebugMenuOpen);
        scene.PressMenuKey();
        Assert.False(scene.Game.IsDebugMenuOpen);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void TheMouse_IsShownWhileTheMenuIsOpen_AndGivenBack(bool wasVisible, bool closedByItsButton)
    {
        var scene = new Scene();
        scene.IsMouseVisible = wasVisible;

        scene.PressMenuKey();
        Assert.True(scene.Host!.IsMouseVisible);

        if (closedByItsButton)
        {
            scene.Host!.Desktop.Windows[0].TryCloseWindow();
            scene.Input();
        }
        else
        {
            scene.PressMenuKey();
        }

        Assert.False(scene.Game.IsDebugMenuOpen);
        Assert.Equal(wasVisible, scene.Host!.IsMouseVisible);
    }

    [Fact]
    public void ClosingTheGame_DisposesTheMenu()
    {
        var scene = new Scene();
        scene.PressMenuKey();

        scene.Game.DisposeDebugMenu();

        Assert.True(scene.Host!.IsDisposed);
    }
}
