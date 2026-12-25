using CasaEngine.Engine.Input.Providers;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The free camera of the debug tools: it changes what is drawn, never what the game reads (design D4 and D5).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class FreeCameraTests
{
    private const float Tolerance = 1e-3f;

    private sealed class Devices : IKeyboardStateProvider, IMouseStateProvider, IGamePadStateProvider
    {
        public Keys[] Down { get; set; } = [];
        public MouseState Mouse { get; set; }

        KeyboardState IKeyboardStateProvider.GetState() => new(Down);

        MouseState IMouseStateProvider.GetState() => Mouse;

        public GamePadState GetState(PlayerIndex playerIndex, GamePadDeadZone gamePadDeadZone) => default;
    }

    private sealed class Scene
    {
        private readonly RenderView _hostView = HeadlessGameRig.NewView("Host");
        private readonly bool _isGameAlone;
        private TimeSpan _total;

        public Scene(bool isGameAlone = false)
        {
            // The loop of the editor policy updates the components of the list itself; for a game run alone, Frame does it.
            _isGameAlone = isGameAlone;
            Rig = new HeadlessGameRig(isGameAlone ? GameplayExecutionPolicies.Runtime : GameplayExecutionPolicies.EditorFullGame);
            Input = new InputComponent(Rig.Game);
            Input.SetProviders(Devices, Devices, Devices);
            Rig.Set(typeof(CasaEngineGame), "<InputComponent>k__BackingField", Input);
        }

        public HeadlessGameRig Rig { get; }
        public InputComponent Input { get; }
        public Devices Devices { get; } = new();
        public DebugToolRegistry Tools => Rig.Game.DebugTools;
        public RenderView View => Rig.Manager.ViewManager.ActiveView;
        public CameraComponent Camera => View.Camera;

        public static CasaEngine.Framework.Scene.World.World NewWorld(string name, string spacePolicy)
        {
            var world = HeadlessGameRig.NewWorld(name, "Camera");
            world.SpacePolicyName = spacePolicy;
            return world;
        }

        public void Load(CasaEngine.Framework.Scene.World.World world)
        {
            Rig.Manager.SetWorldToLoad(world);
            // The view of the host has no world to update before the first load.
            UpdateWorld();
            Frame();
        }

        private void UpdateWorld() => Rig.UpdateWorld();

        public void Frame(double milliseconds = 20)
        {
            var elapsed = TimeSpan.FromMilliseconds(milliseconds);
            _total += elapsed;
            var time = new GameTime(_total, elapsed);
            Rig.Update(time);
            if (_isGameAlone)
            {
                Input.Update(time);
            }
        }

        public void StartSession()
        {
            if (!Rig.Manager.ViewManager.TryGetView(_hostView.Id, out _))
            {
                Rig.Manager.ViewManager.Add(_hostView);
            }

            Rig.Game.BeginGameSession(new HeadlessGameRig.StandInHost(_hostView));
        }

        public DebugTool Tool(string id)
        {
            Assert.True(Tools.TryFind(id, out var tool), id);
            return tool;
        }

        public void Set(string id, DebugToolValue value)
        {
            var result = Tools.TrySet(Tool(id), value);
            Assert.True(result.Succeeded, result.Error);
        }

        public void TurnOn()
        {
            Set("camera.free", DebugToolValue.Toggle(true));
            Frame();
        }

        public Vector3 Position => Tools.Read(Tool("camera.position")).AsVector();

        public float Number(string id) => Tools.Read(Tool(id)).AsNumber();
    }

    private static Scene InSession(string spacePolicy = "")
    {
        var scene = new Scene();
        scene.StartSession();
        scene.Load(Scene.NewWorld("First", spacePolicy));
        return scene;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"{expected} expected, {actual} read.");

    private static void AssertNear(Matrix expected, Matrix actual)
    {
        AssertNear(expected.Right, actual.Right);
        AssertNear(expected.Up, actual.Up);
        AssertNear(expected.Backward, actual.Backward);
        AssertNear(expected.Translation, actual.Translation);
    }

    [Fact]
    public void Off_NothingIsOverridden()
    {
        var scene = InSession();

        Assert.False(scene.Tools.Read(scene.Tool("camera.free")).AsBool());
        Assert.Null(scene.View.ViewpointOverride);
    }

    [Fact]
    public void TurnedOn_StartsFromTheViewpointOfTheGame()
    {
        var scene = InSession();

        scene.TurnOn();

        var viewpoint = scene.View.ViewpointOverride!.Value;
        AssertNear(scene.Camera.EyePosition, viewpoint.Eye);
        AssertNear(scene.Camera.UnshakenViewMatrix, viewpoint.View);
        AssertNear(scene.Camera.EyePosition, scene.Position);
    }

    [Fact]
    public void Flying_LeavesTheCameraOfTheGameAndItsConversionsAlone()
    {
        var scene = InSession();
        scene.TurnOn();
        var camera = scene.Camera;
        var view = camera.ViewMatrix;
        var projection = camera.ProjectionMatrix;
        var position = camera.Position;

        Fly(scene, 5);

        Assert.Same(camera, scene.View.Camera);
        Assert.Equal(view, camera.ViewMatrix);
        Assert.Equal(projection, camera.ProjectionMatrix);
        Assert.Equal(position, camera.Position);
        Assert.True(Vector3.Distance(camera.EyePosition, scene.Position) > 0.5f);
    }

    [Fact]
    public void TurnedOff_TheNextPictureIsTheOneOfTheGame_AndTheNextTimeTheCameraIsWhereItWasLeft()
    {
        var scene = InSession();
        scene.TurnOn();
        Fly(scene, 5);
        var left = scene.Position;

        scene.Set("camera.free", DebugToolValue.Toggle(false));

        Assert.Null(scene.View.ViewpointOverride);
        scene.Frame();
        Assert.Null(scene.View.ViewpointOverride);
        Assert.Equal(DebugInputCapture.None, scene.Rig.Game.DebugInputCapture);

        scene.TurnOn();

        AssertNear(left, scene.View.ViewpointOverride!.Value.Eye);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ItFlies_PausedAndSlowedToo(bool isPaused, bool isSlowed)
    {
        var scene = InSession();
        if (isPaused)
        {
            scene.Rig.Game.SimulationClock.Pause();
        }

        if (isSlowed)
        {
            scene.Rig.Game.SimulationClock.Speed = 0.05f;
        }

        scene.TurnOn();
        var start = scene.Position;

        Fly(scene, 10);

        // Ten frames of 20 ms at 10 units a second, in real time.
        Assert.Equal(2f, Vector3.Distance(start, scene.Position), 2);
    }

    [Fact]
    public void TheDistanceFlown_DoesNotDependOnTheFrameRate()
    {
        var fast = InSession();
        var slow = InSession();
        fast.TurnOn();
        slow.TurnOn();
        var fastStart = fast.Position;
        var slowStart = slow.Position;

        Fly(fast, 50, 10);
        Fly(slow, 10, 50);

        Assert.Equal(Vector3.Distance(fastStart, fast.Position), Vector3.Distance(slowStart, slow.Position), 2);
    }

    [Fact]
    public void TheSpeedTool_SetsHowFastItFlies()
    {
        var scene = InSession();
        scene.TurnOn();
        scene.Set("camera.speed", DebugToolValue.Number(100f));
        var start = scene.Position;

        Fly(scene, 5);

        Assert.Equal(10f, Vector3.Distance(start, scene.Position), 1);
    }

    [Theory]
    [InlineData("", 0f, 1f, 0f)]
    [InlineData(SimulationSpacePolicyNames.Identity3dZUp, 0f, 0f, 1f)]
    public void TheUpKey_GoesAlongTheVerticalOfTheWorld(string spacePolicy, float x, float y, float z)
    {
        var scene = InSession(spacePolicy);
        scene.TurnOn();
        var start = scene.Position;

        scene.Devices.Mouse = Mouse(right: true);
        scene.Devices.Down = [Keys.PageUp];
        scene.Frame();
        scene.Frame();

        AssertNear(new Vector3(x, y, z), Vector3.Normalize(scene.Position - start));
    }

    [Fact]
    public void LookingWithTheMouse_TurnsAroundTheEye()
    {
        var scene = InSession();
        scene.TurnOn();
        var start = scene.Position;
        var yaw = scene.Number("camera.yaw");

        scene.Devices.Mouse = Mouse(right: true);
        scene.Frame();
        scene.Devices.Mouse = Mouse(x: 100, right: true);
        scene.Frame();

        AssertNear(start, scene.Position);
        Assert.NotEqual(yaw, scene.Number("camera.yaw"));
    }

    [Fact]
    public void APositionAndAnOrientationSetFromOutside_AreDrawnAndReadBack()
    {
        var scene = InSession();
        scene.TurnOn();

        scene.Set("camera.position", DebugToolValue.Vector(new Vector3(3f, 4f, 5f)));
        scene.Set("camera.yaw", DebugToolValue.Number(90f));
        scene.Set("camera.pitch", DebugToolValue.Number(-30f));

        AssertNear(new Vector3(3f, 4f, 5f), scene.Position);
        Assert.Equal(90f, scene.Number("camera.yaw"), 2);
        Assert.Equal(-30f, scene.Number("camera.pitch"), 2);
        var viewpoint = scene.View.ViewpointOverride!.Value;
        AssertNear(new Vector3(3f, 4f, 5f), viewpoint.Eye);
        AssertNear(new Vector3(MathF.Cos(MathHelper.ToRadians(30f)), -0.5f, 0f), Matrix.Invert(viewpoint.View).Forward);
    }

    [Fact]
    public void Off_ThePoseCannotBeSet()
    {
        var scene = InSession();

        var result = scene.Tools.TrySet(scene.Tool("camera.position"), DebugToolValue.Vector(Vector3.One));

        Assert.False(result.Succeeded);
        AssertNear(scene.Camera.EyePosition, scene.Position);
    }

    [Fact]
    public void TheGame_SeesTheKeyboardAndTheMouseAtRest()
    {
        var scene = InSession();
        scene.Devices.Down = [Keys.W];
        scene.Devices.Mouse = Mouse(x: 10);
        scene.Frame();
        Assert.True(scene.Input.KeyboardManager.IsKeyPressed(Keys.W));

        scene.Set("camera.free", DebugToolValue.Toggle(true));
        scene.Devices.Mouse = Mouse(x: 300, right: true);
        scene.Frame();

        Assert.True(scene.Input.KeyboardManager.IsKeyReleased(Keys.W));
        scene.Frame();
        Assert.False(scene.Input.KeyboardManager.IsKeyPressed(Keys.W));
        Assert.Equal(ButtonState.Released, scene.Input.MouseState.RightButton);
        Assert.Equal(10, scene.Input.MouseState.X);

        scene.Devices.Down = [];
        scene.Set("camera.free", DebugToolValue.Toggle(false));
        scene.Frame();

        Assert.Equal(300, scene.Input.MouseState.X);
        Assert.Equal(0f, scene.Input.MouseManager.DeltaX);
        Assert.Equal(ButtonState.Pressed, scene.Input.MouseState.RightButton);
    }

    [Fact]
    public void WithTheMenuOpen_TheCameraGetsNoKey_AndTheMouseOnlyOutsideIt()
    {
        var scene = new Scene(isGameAlone: true);
        scene.Tools.IsEnabled = true;
        scene.Rig.Game.CreateDebugMenuHost = () => new DebugToolsMenuTests.Host();
        scene.Load(Scene.NewWorld("First", string.Empty));
        scene.TurnOn();
        scene.Devices.Down = [Keys.F10];
        scene.Frame();
        scene.Devices.Down = [];
        scene.Devices.Mouse = Mouse(x: 600, y: 340);
        scene.Frame();
        Assert.True(scene.Rig.Game.IsDebugMenuOpen);
        var position = scene.Position;
        float yaw = scene.Number("camera.yaw");

        Fly(scene, 3);
        AssertNear(position, scene.Position);

        // Beside the menu, the mouse still looks around.
        scene.Devices.Mouse = Mouse(x: 600, y: 340, right: true);
        scene.Frame();
        scene.Devices.Mouse = Mouse(x: 620, y: 340, right: true);
        scene.Frame();
        Assert.NotEqual(yaw, scene.Number("camera.yaw"));
        scene.Devices.Mouse = Mouse(x: 620, y: 340);
        scene.Frame();
        position = scene.Position;

        // Over it, the wheel is the menu's.
        scene.Devices.Mouse = Mouse(x: 40, y: 40);
        scene.Frame();
        scene.Devices.Mouse = Mouse(x: 40, y: 40, wheel: 120);
        scene.Frame();
        scene.Frame();
        AssertNear(position, scene.Position);
    }

    [Fact]
    public void TheMenu_TurnsTheCameraOnByItsRow()
    {
        var scene = InSession();
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(800, 600);
        var panel = new DebugToolsPanel(new MGWindow(desktop, 0, 0, 500, 560), scene.Tools);
        panel.Update();
        var row = (IInspectorProperty<bool>)panel.Inspector.VisibleNodes.Single(node => node.DisplayName == "Free camera").Property;

        Assert.True(row.TrySetValue(true));
        scene.Frame();

        Assert.NotNull(scene.View.ViewpointOverride);
    }

    [Fact]
    public void TheNextWorld_IsSeenFromTheSamePlace()
    {
        var scene = InSession();
        scene.TurnOn();
        scene.Set("camera.position", DebugToolValue.Vector(new Vector3(3f, 4f, 5f)));

        scene.Load(Scene.NewWorld("Second", ""));
        scene.Frame();

        Assert.True(scene.Tools.Read(scene.Tool("camera.free")).AsBool());
        AssertNear(new Vector3(3f, 4f, 5f), scene.View.ViewpointOverride!.Value.Eye);
    }

    [Fact]
    public void AnotherActiveViewOfTheGame_TakesTheViewpoint_AndTheFirstGetsItsOwnBack()
    {
        var scene = InSession();
        scene.TurnOn();
        var first = scene.View;
        var second = scene.Rig.Manager.CreateGameView(new ViewDefinition
        {
            Name = "Second",
            World = first.World,
            Camera = first.Camera,
            Surface = HeadlessGameRig.NewView("Second").Surface,
        });

        scene.Rig.Manager.ViewManager.SetActive(second);
        scene.Frame();

        Assert.Null(first.ViewpointOverride);
        Assert.NotNull(second.ViewpointOverride);
    }

    [Fact]
    public void AViewDrawnOnDemand_IsDrawnAgainWhenTheCameraMoves_AndOnlyThen()
    {
        var scene = InSession();
        scene.View.UpdateMode = ViewUpdateMode.OnDemand;
        scene.View.IsDirty = false;

        scene.TurnOn();
        Assert.True(scene.View.IsDirty);

        scene.View.IsDirty = false;
        scene.Frame();
        Assert.False(scene.View.IsDirty);

        Fly(scene, 1);
        Assert.True(scene.View.IsDirty);

        scene.View.IsDirty = false;
        scene.Set("camera.free", DebugToolValue.Toggle(false));
        Assert.True(scene.View.IsDirty);
    }

    [Fact]
    public void TheEndOfTheSession_TurnsItOffAndForgetsWhereItWas()
    {
        var scene = InSession();
        scene.TurnOn();
        scene.Set("camera.position", DebugToolValue.Vector(new Vector3(30f, 40f, 50f)));
        scene.Set("camera.speed", DebugToolValue.Number(100f));

        scene.Rig.Game.EndGameSession();
        scene.StartSession();
        scene.Load(Scene.NewWorld("Second", ""));

        Assert.False(scene.Tools.Read(scene.Tool("camera.free")).AsBool());
        Assert.Equal(10f, scene.Number("camera.speed"));
        scene.TurnOn();
        AssertNear(scene.Camera.EyePosition, scene.Position);
    }

    [Fact]
    public void UnderTheEditorWithoutASession_TheCameraIsUnavailable()
    {
        var scene = new Scene();

        var result = scene.Tools.TrySet(scene.Tool("camera.free"), DebugToolValue.Toggle(true));

        Assert.False(result.Succeeded);
        Assert.Contains("play session", result.Error);
    }

    [Fact]
    public void AFrameOfFlight_AllocatesNothing()
    {
        var scene = InSession();
        scene.TurnOn();
        var game = scene.Rig.Game;
        var time = new GameTime(TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(20));
        var keys = new KeyboardState(Keys.PageUp);
        var mouse = Mouse(right: true);

        for (int i = 0; i < 100; i++)
        {
            Frame();
        }

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            Frame();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Frame()
        {
            game.SimulationClock.BeginFrame(time, 1f / 60f);
            game.UpdateDebugInputCapture();
            game.UpdateDebugTools(keys, mouse);
        }
    }

    // Right button held, so the keys fly the camera.
    private static void Fly(Scene scene, int frames, double milliseconds = 20)
    {
        scene.Devices.Mouse = Mouse(right: true);
        scene.Devices.Down = [Keys.PageUp];
        for (int i = 0; i < frames; i++)
        {
            scene.Frame(milliseconds);
        }

        scene.Devices.Down = [];
        scene.Devices.Mouse = Mouse();
    }

    private static MouseState Mouse(int x = 0, int y = 0, bool right = false, int wheel = 0)
        => new(x, y, wheel, ButtonState.Released, ButtonState.Released, right ? ButtonState.Pressed : ButtonState.Released,
            ButtonState.Released, ButtonState.Released);
}
