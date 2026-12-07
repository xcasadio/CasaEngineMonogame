using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Physics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// Looking through the selected camera of the world viewport (docs/tasks/editor-camera-gizmo-tasks.md, P5 and P6): the
/// eligibility, the fit of the surface, and the session that runs the navigation, the writes and the history. Everything but
/// the render through the camera, the bands and the button, which need a graphics device.
/// </summary>
public sealed class EditorCameraPilotTests : IDisposable
{
    private static readonly GameTime FrameTime = new(TimeSpan.FromSeconds(1.0 / 60.0), TimeSpan.FromSeconds(1.0 / 60.0));

    private readonly List<EditorHistoryContext> _contexts = [];

    public void Dispose()
    {
        foreach (EditorHistoryContext context in _contexts)
        {
            EditorHistoryService.Current.Remove(context);
        }
    }

    // A world over a game built without its constructor: the screen size comes from two fields, so that a camera can join
    // the world with no graphics device.
    private static World CreateWorld(int width, int height)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        typeof(CasaEngineGame).GetField("_screenSizeWidth", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, width);
        typeof(CasaEngineGame).GetField("_screenSizeHeight", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, height);
        var world = new World { Name = "EditorCameraPilotTests" };
        typeof(World).GetProperty(nameof(World.Game), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(world, game);
        return world;
    }

    private sealed class PlainSceneComponent : SceneComponent
    {
        public PlainSceneComponent()
        {
        }

        private PlainSceneComponent(PlainSceneComponent other) : base(other)
        {
        }

        public override PlainSceneComponent Clone() => new(this);
    }

    private sealed class PilotScene
    {
        private MouseState _mouse;
        private KeyboardState _keyboard;

        public PilotScene(EditorCameraPilotTests owner, ViewportUpAxis upAxis = ViewportUpAxis.Y)
        {
            World = CreateWorld(1280, 720);
            Controller = new EditorViewportCameraController { UpAxis = upAxis };
            EditorEntity = Controller.CreateCameraEntity("EditorViewportCamera", World, out PerspectiveCameraComponent editorCamera, out OrbitCameraComponent orbit);
            EditorCamera = editorCamera;
            EditorOrbit = orbit;
            Controller.ApplyTo(orbit);

            CameraEntity = new Entity { Name = "Gameplay camera", RootComponent = new PerspectiveCameraComponent() };
            Camera = (PerspectiveCameraComponent)CameraEntity.RootComponent;
            ManualEntityEntry.Enter(CameraEntity, World);
            Camera.OnScreenResized(1280, 720);
            Camera.LocalPosition = new Vector3(0.0f, 0.0f, 10.0f);

            Context = new EditorHistoryContext(EditorHistoryContextKind.World, "camera-pilot-" + Guid.NewGuid().ToString("N"));
            owner._contexts.Add(Context);
            Session = new EditorCameraPilotSession(Controller, orbit, editorCamera) { HistoryContext = Context };
        }

        public World World { get; }

        public EditorViewportCameraController Controller { get; }

        public Entity EditorEntity { get; }

        public PerspectiveCameraComponent EditorCamera { get; }

        public OrbitCameraComponent EditorOrbit { get; }

        public Entity CameraEntity { get; }

        public PerspectiveCameraComponent Camera { get; }

        public EditorHistoryContext Context { get; }

        public EditorCameraPilotSession Session { get; }

        public EditorHistoryStack Stack => EditorHistoryService.Current.GetOrCreate(Context);

        public bool Begin() => Session.TryBegin(CameraEntity, null, World, true, out _);

        /// <summary>One frame as the panel runs it: prepare, navigate, complete.</summary>
        public ViewportNavigationResult? Frame(
            int x = 100,
            int y = 100,
            ButtonState left = ButtonState.Released,
            ButtonState right = ButtonState.Released,
            int wheelDelta = 0,
            params Keys[] keys)
        {
            bool piloting = Session.PrepareFrame(World, true);

            _mouse = new MouseState(x, y, 0, left, ButtonState.Released, right, ButtonState.Released, ButtonState.Released, 0);
            _keyboard = new KeyboardState(keys);
            var context = new ViewInputContext(
                ViewId.Next(),
                1,
                _keyboard,
                _mouse,
                new Rectangle(0, 0, 640, 480),
                _mouse.Position,
                _mouse.Position,
                wheelDelta,
                0,
                InputRoutingState.Empty);

            ViewportNavigationResult? result = Controller.Update(
                FrameTime,
                EditorOrbit,
                EditorCamera,
                context,
                receivesInput: true,
                isKeyboardFocused: true,
                allowFreeCameraMovement: true,
                canHandleKeyboardInput: true,
                activateView: _ => { },
                releaseInput: () => { });

            if (piloting)
            {
                Session.CompleteFrame(result);
            }

            return result;
        }

        /// <summary>A look gesture with the right button: press, one move per entry of <paramref name="deltas"/>, release.</summary>
        public void LookGesture(params int[] deltas)
        {
            int x = 100;
            Frame(x, 100, right: ButtonState.Pressed);
            foreach (int delta in deltas)
            {
                x += delta;
                Frame(x, 100, right: ButtonState.Pressed);
            }

            Frame(x, 100);
        }

        public int UndoCount()
        {
            int count = 0;
            while (Stack.CanUndo)
            {
                Stack.Undo();
                count++;
            }

            return count;
        }
    }

    private static Vector3 ForwardOf(PerspectiveCameraComponent camera)
        => Vector3.Transform(Vector3.Forward, camera.LocalOrientation);

    private static void AssertNear(Vector3 expected, Vector3 actual, float tolerance)
    {
        Assert.True(
            Math.Abs(expected.X - actual.X) <= tolerance
            && Math.Abs(expected.Y - actual.Y) <= tolerance
            && Math.Abs(expected.Z - actual.Z) <= tolerance,
            $"Expected {expected}, got {actual} (tolerance {tolerance}).");
    }

    // ---- The eligibility ----

    [Fact]
    public void APerspectiveCameraThatIsTheRootOfAnEntityWithoutParentOrOrbit_CanBePiloted()
    {
        var scene = new PilotScene(this);

        EditorCameraPilotEligibility byEntity = EditorCameraPilotSession.Evaluate(scene.CameraEntity, null, scene.World, true);
        EditorCameraPilotEligibility byComponent = EditorCameraPilotSession.Evaluate(null, scene.Camera, scene.World, true);

        Assert.True(byEntity.IsEligible);
        Assert.Same(scene.Camera, byEntity.Camera);
        Assert.True(byComponent.IsEligible);
        Assert.Same(scene.Camera, byComponent.Camera);
        Assert.Equal("Look through the selected camera", byEntity.Reason);
    }

    [Fact]
    public void ACameraWithAParent_CannotBePiloted()
    {
        var scene = new PilotScene(this);
        var parent = new Entity { Name = "parent", RootComponent = new PlainSceneComponent() };
        ManualEntityEntry.Enter(parent, scene.World);
        parent.AddChild(scene.CameraEntity);

        EditorCameraPilotEligibility eligibility = EditorCameraPilotSession.Evaluate(scene.CameraEntity, null, scene.World, true);

        Assert.False(eligibility.IsEligible);
        Assert.Equal(EditorCameraPilotBlock.HasParent, eligibility.Block);
        Assert.Equal("The entity of the camera has a parent", eligibility.Reason);
    }

    [Fact]
    public void ACameraPosedByAnOrbitComponent_CannotBePiloted()
    {
        var scene = new PilotScene(this);
        scene.CameraEntity.AddComponent(new OrbitCameraComponent());

        EditorCameraPilotEligibility eligibility = EditorCameraPilotSession.Evaluate(scene.CameraEntity, null, scene.World, true);

        Assert.False(eligibility.IsEligible);
        Assert.Equal(EditorCameraPilotBlock.HasOrbit, eligibility.Block);
        Assert.False(string.IsNullOrEmpty(eligibility.Reason));
    }

    [Fact]
    public void A2dCamera_CannotBePiloted_WhetherTheEntityOrTheComponentIsSelected()
    {
        var scene = new PilotScene(this);
        var entity2d = new Entity { Name = "2d", RootComponent = new Camera2dComponent() };
        ManualEntityEntry.Enter(entity2d, scene.World);

        EditorCameraPilotEligibility byEntity = EditorCameraPilotSession.Evaluate(entity2d, null, scene.World, true);
        EditorCameraPilotEligibility byComponent = EditorCameraPilotSession.Evaluate(entity2d, entity2d.RootComponent, scene.World, true);

        Assert.Equal(EditorCameraPilotBlock.NotPerspective, byEntity.Block);
        Assert.Equal(EditorCameraPilotBlock.NotPerspective, byComponent.Block);
        Assert.Null(byEntity.Camera);
    }

    [Fact]
    public void WithNothingSelected_OrNoCamera_ThereIsNothingToPilot_WithTheReason()
    {
        var scene = new PilotScene(this);
        var plain = new Entity { Name = "plain", RootComponent = new PlainSceneComponent() };
        ManualEntityEntry.Enter(plain, scene.World);

        EditorCameraPilotEligibility nothing = EditorCameraPilotSession.Evaluate(null, null, scene.World, true);
        EditorCameraPilotEligibility noCamera = EditorCameraPilotSession.Evaluate(plain, null, scene.World, true);
        EditorCameraPilotEligibility otherComponent = EditorCameraPilotSession.Evaluate(scene.CameraEntity, plain.RootComponent, scene.World, true);

        Assert.Equal(EditorCameraPilotBlock.NoSelection, nothing.Block);
        Assert.Equal(EditorCameraPilotBlock.NoCamera, noCamera.Block);
        Assert.Equal(EditorCameraPilotBlock.NoCamera, otherComponent.Block);
        Assert.False(nothing.IsEligible);
        Assert.Contains("Select a perspective camera", nothing.Reason);
    }

    [Fact]
    public void TheOtherBlocks_AreEachNamedWithTheirOwnReason()
    {
        var scene = new PilotScene(this);

        // The 2D view.
        Assert.Equal(EditorCameraPilotBlock.Not3dView, EditorCameraPilotSession.Evaluate(scene.CameraEntity, null, scene.World, false).Block);

        // Another world, and no world.
        Assert.Equal(EditorCameraPilotBlock.NotInWorld, EditorCameraPilotSession.Evaluate(scene.CameraEntity, null, CreateWorld(800, 600), true).Block);
        Assert.Equal(EditorCameraPilotBlock.NotInWorld, EditorCameraPilotSession.Evaluate(scene.CameraEntity, null, null, true).Block);

        // A camera that is not the root component of its entity.
        var holder = new Entity { Name = "holder", RootComponent = new PlainSceneComponent() };
        var child = new PerspectiveCameraComponent();
        holder.RootComponent.AddChildComponent(child);
        ManualEntityEntry.Enter(holder, scene.World);
        Assert.Equal(EditorCameraPilotBlock.NotRoot, EditorCameraPilotSession.Evaluate(holder, null, scene.World, true).Block);

        // A disabled entity.
        scene.CameraEntity.IsEnabled = false;
        Assert.Equal(EditorCameraPilotBlock.Disabled, EditorCameraPilotSession.Evaluate(scene.CameraEntity, null, scene.World, true).Block);
        scene.CameraEntity.IsEnabled = true;

        // A camera without a viewport size.
        scene.Camera.OnScreenResized(0, 0);
        Assert.Equal(EditorCameraPilotBlock.NoViewport, EditorCameraPilotSession.Evaluate(scene.CameraEntity, null, scene.World, true).Block);
        scene.Camera.OnScreenResized(1280, 720);

        // A removed entity.
        scene.CameraEntity.Destroy();
        Assert.Equal(EditorCameraPilotBlock.NotInWorld, EditorCameraPilotSession.Evaluate(scene.CameraEntity, null, scene.World, true).Block);

        foreach (EditorCameraPilotBlock block in Enum.GetValues<EditorCameraPilotBlock>())
        {
            Assert.False(string.IsNullOrEmpty(EditorCameraPilotSession.Describe(block)));
        }
    }

    [Fact]
    public void ARefusedBegin_ChangesNothing()
    {
        var scene = new PilotScene(this);
        scene.CameraEntity.AddComponent(new OrbitCameraComponent());
        EditorViewportCameraState before = scene.Controller.CaptureState();

        bool started = scene.Session.TryBegin(scene.CameraEntity, null, scene.World, true, out EditorCameraPilotBlock block);

        Assert.False(started);
        Assert.Equal(EditorCameraPilotBlock.HasOrbit, block);
        Assert.False(scene.Session.IsActive);
        Assert.False(scene.Controller.IsFramingLocked);
        Assert.Equal(before.Target, scene.Controller.Target);
        Assert.Equal(before.Yaw, scene.Controller.Yaw);
    }

    // ---- The aspect of the surface ----

    [Theory]
    [InlineData(1000, 500, 4.0f / 3.0f, 667, 500)]
    [InlineData(800, 800, 16.0f / 9.0f, 800, 450)]
    [InlineData(800, 600, 4.0f / 3.0f, 800, 600)]
    [InlineData(500, 1000, 1.0f, 500, 500)]
    public void FitToAspect_IsTheLargestRectangleOfTheAspectThatFitsTheView(int viewWidth, int viewHeight, float aspect, int width, int height)
    {
        Assert.Equal(new Point(width, height), EditorCameraPilotSession.FitToAspect(viewWidth, viewHeight, aspect));
    }

    [Theory]
    [InlineData(0.0f)]
    [InlineData(-1.0f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void FitToAspect_KeepsTheView_WhenTheAspectIsNotDefined(float aspect)
    {
        Assert.Equal(new Point(640, 480), EditorCameraPilotSession.FitToAspect(640, 480, aspect));
    }

    [Fact]
    public void TheSurface_FollowsTheAspectOfTheCameraWhilePiloted_AndTheCurrentPanelAfterwards()
    {
        var scene = new PilotScene(this);
        scene.Camera.OnScreenResized(1024, 768);
        Viewport viewport = scene.Camera.Viewport;
        Assert.Equal(new Point(1000, 500), scene.Session.GetSurfaceSize(1000, 500));

        Assert.True(scene.Begin());
        Assert.Equal(new Point(667, 500), scene.Session.GetSurfaceSize(1000, 500));

        // The panel is resized while piloting: the target comes from the new size.
        Assert.Equal(new Point(800, 600), scene.Session.GetSurfaceSize(800, 800));

        scene.Session.End();

        // The size to restore is the current size of the panel, not the one at the entry.
        Assert.Equal(new Point(800, 800), scene.Session.GetSurfaceSize(800, 800));
        Assert.Equal(viewport.Width, scene.Camera.Viewport.Width);
        Assert.Equal(viewport.Height, scene.Camera.Viewport.Height);
        Assert.Equal(viewport.MinDepth, scene.Camera.Viewport.MinDepth);
        Assert.Equal(viewport.MaxDepth, scene.Camera.Viewport.MaxDepth);
    }

    // ---- The session ----

    [Fact]
    public void Begin_TakesThePoseOfTheCameraWithoutWritingAnythingToIt()
    {
        var scene = new PilotScene(this);
        scene.Camera.LocalPosition = new Vector3(2.0f, 3.0f, 14.0f);
        scene.Camera.LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.4f, -0.2f, 0.0f);
        Vector3 position = scene.Camera.LocalPosition;
        Quaternion orientation = scene.Camera.LocalOrientation;
        float fieldOfView = scene.Camera.FieldOfView;

        Assert.True(scene.Begin());

        Assert.True(scene.Session.IsActive);
        Assert.True(scene.Controller.IsFramingLocked);
        Assert.Equal(position, scene.Camera.LocalPosition);
        Assert.Equal(orientation, scene.Camera.LocalOrientation);
        Assert.Equal(fieldOfView, scene.Camera.FieldOfView);

        // The controller looks where the camera looks, from its position, at its own distance.
        var state = new ViewportCameraState(scene.Controller.Target, scene.Controller.Distance, scene.Controller.Yaw, scene.Controller.Pitch, scene.Controller.UpAxis);
        AssertNear(position, state.Eye, 1e-3f);
        AssertNear(ForwardOf(scene.Camera), state.Forward, 1e-4f);
        Assert.False(scene.Begin());
    }

    [Fact]
    public void ALookGesture_MovesThePilotedCamera_AndRecordsOneEntryOfTheHistory()
    {
        var scene = new PilotScene(this);
        Assert.True(scene.Begin());
        Vector3 position = scene.Camera.LocalPosition;
        Quaternion orientation = scene.Camera.LocalOrientation;
        Vector3 forward = ForwardOf(scene.Camera);

        scene.LookGesture(10, 10, 10);

        // The eye stays, the camera turns: 30 pixels at 0.005 radian each.
        AssertNear(position, scene.Camera.LocalPosition, 1e-4f);
        Assert.NotEqual(orientation, scene.Camera.LocalOrientation);
        Assert.Equal(MathF.Cos(0.15f), Vector3.Dot(forward, ForwardOf(scene.Camera)), 1e-4f);
        Assert.True(scene.Stack.CanUndo);
        Assert.Equal("Pilot Camera", scene.Stack.UndoDescription);
        Assert.Equal(1, scene.UndoCount());
        Assert.Equal(position, scene.Camera.LocalPosition);
        Assert.Equal(orientation, scene.Camera.LocalOrientation);
    }

    [Fact]
    public void NothingIsWrittenToTheCamera_WithoutAGesture()
    {
        var scene = new PilotScene(this);
        scene.Camera.LocalPosition = new Vector3(1.0f, 2.0f, 3.0f);
        Assert.True(scene.Begin());
        Vector3 position = scene.Camera.LocalPosition;
        Quaternion orientation = scene.Camera.LocalOrientation;

        // The mouse moves with no button: no gesture. The editor camera keys without the right button do nothing either.
        for (int i = 0; i < 5; i++)
        {
            scene.Frame(100 + i * 7, 100 + i * 3);
        }

        scene.Frame(100, 100, keys: [Keys.W, Keys.Up]);

        Assert.Equal(position, scene.Camera.LocalPosition);
        Assert.Equal(orientation, scene.Camera.LocalOrientation);
        Assert.False(scene.Stack.CanUndo);
    }

    [Fact]
    public void ARollAndAPitchOfMinusHalfAPi_AreKeptBitForBit_UntilAGestureWrites()
    {
        foreach (Quaternion orientation in new[]
        {
            Quaternion.CreateFromYawPitchRoll(0.3f, 0.2f, 0.5f),
            Quaternion.CreateFromAxisAngle(Vector3.Right, -MathHelper.PiOver2),
        })
        {
            var scene = new PilotScene(this);
            scene.Camera.LocalPosition = new Vector3(4.0f, 5.0f, 6.0f);
            scene.Camera.LocalOrientation = orientation;
            Vector3 position = scene.Camera.LocalPosition;
            Quaternion before = scene.Camera.LocalOrientation;

            Assert.True(scene.Begin());
            for (int i = 0; i < 6; i++)
            {
                scene.Frame();
            }

            Assert.Equal(position, scene.Camera.LocalPosition);
            Assert.Equal(before, scene.Camera.LocalOrientation);
            Assert.False(scene.Stack.CanUndo);
            Assert.True(float.IsFinite(scene.Controller.Pitch));
            Assert.True(float.IsFinite(scene.Controller.Yaw));
        }
    }

    [Fact]
    public void TheFirstGesture_LosesTheRoll_AndItsUndoGivesItBack()
    {
        var scene = new PilotScene(this);
        scene.Camera.LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.3f, 0.2f, 0.5f);
        Quaternion rolled = scene.Camera.LocalOrientation;
        Assert.True(scene.Begin());

        scene.LookGesture(8);

        Assert.NotEqual(rolled, scene.Camera.LocalOrientation);
        Assert.Equal(1, scene.UndoCount());
        Assert.Equal(rolled, scene.Camera.LocalOrientation);
    }

    [Theory]
    [InlineData(ViewportUpAxis.Y)]
    [InlineData(ViewportUpAxis.Z)]
    public void TheEntryAndAGestureThatComesBack_KeepThePositionAndTheForward(ViewportUpAxis upAxis)
    {
        var scene = new PilotScene(this, upAxis);
        scene.Camera.LocalPosition = new Vector3(3.0f, -4.0f, 5.0f);
        scene.Camera.LocalOrientation = upAxis == ViewportUpAxis.Z
            ? Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2) * Quaternion.CreateFromAxisAngle(Vector3.Up, -0.7f)
            : Quaternion.CreateFromAxisAngle(Vector3.Up, -0.7f) * Quaternion.CreateFromAxisAngle(Vector3.Right, -0.3f);
        Vector3 position = scene.Camera.LocalPosition;
        Vector3 forward = ForwardOf(scene.Camera);
        Assert.True(scene.Begin());

        scene.LookGesture(10, -10);

        AssertNear(position, scene.Camera.LocalPosition, 1e-4f);
        AssertNear(forward, ForwardOf(scene.Camera), 1e-4f);
    }

    [Fact]
    public void Undo_ThenFrames_KeepsThePoseOfBeforeTheGesture_AndRedoKeepsTheRedonePose()
    {
        var scene = new PilotScene(this);
        Assert.True(scene.Begin());
        Quaternion before = scene.Camera.LocalOrientation;
        scene.LookGesture(10, 10);
        Quaternion after = scene.Camera.LocalOrientation;
        Assert.NotEqual(before, after);

        scene.Stack.Undo();
        for (int i = 0; i < 5; i++)
        {
            scene.Frame();
        }

        Assert.Equal(before, scene.Camera.LocalOrientation);

        scene.Stack.Redo();
        for (int i = 0; i < 5; i++)
        {
            scene.Frame();
        }

        Assert.Equal(after, scene.Camera.LocalOrientation);
        Assert.Equal(1, scene.UndoCount());
    }

    [Fact]
    public void AGestureAfterAnUndo_StartsFromThePoseOfTheCamera()
    {
        var scene = new PilotScene(this);
        Assert.True(scene.Begin());
        Vector3 forward = ForwardOf(scene.Camera);
        scene.LookGesture(10, 10);
        scene.Stack.Undo();
        scene.Frame();

        scene.LookGesture(10);

        // 10 pixels from the undone pose, not from the pose before the undo.
        Assert.Equal(MathF.Cos(0.05f), Vector3.Dot(forward, ForwardOf(scene.Camera)), 1e-4f);
    }

    [Fact]
    public void TheCameraMovedByTheInspector_IsFollowedByTheController_WithoutAnyWrite()
    {
        var scene = new PilotScene(this);
        Assert.True(scene.Begin());
        scene.Frame();

        scene.Camera.LocalPosition = new Vector3(20.0f, 1.0f, -7.0f);
        scene.Camera.LocalOrientation = Quaternion.CreateFromYawPitchRoll(1.1f, 0.2f, 0.0f);
        Vector3 position = scene.Camera.LocalPosition;
        Quaternion orientation = scene.Camera.LocalOrientation;

        scene.Frame();

        Assert.Equal(position, scene.Camera.LocalPosition);
        Assert.Equal(orientation, scene.Camera.LocalOrientation);
        var state = new ViewportCameraState(scene.Controller.Target, scene.Controller.Distance, scene.Controller.Yaw, scene.Controller.Pitch, scene.Controller.UpAxis);
        AssertNear(position, state.Eye, 1e-3f);
        AssertNear(ForwardOf(scene.Camera), state.Forward, 1e-4f);
        Assert.False(scene.Stack.CanUndo);
    }

    [Fact]
    public void AWheelNotchWithoutTheRightButton_AndTheFocusKey_MoveNothing()
    {
        var scene = new PilotScene(this);
        scene.Camera.LocalPosition = new Vector3(1.0f, 2.0f, 12.0f);
        Assert.True(scene.Begin());
        scene.Frame();
        Vector3 position = scene.Camera.LocalPosition;
        Quaternion orientation = scene.Camera.LocalOrientation;
        EditorViewportCameraState state = scene.Controller.CaptureState();

        ViewportNavigationResult? wheel = scene.Frame(wheelDelta: 120);
        scene.Frame();
        ViewportNavigationResult? focus = scene.Frame(keys: [Keys.F]);
        scene.Frame();

        Assert.False(wheel!.Value.CameraChanged);
        Assert.False(focus!.Value.FocusRequested);
        Assert.Equal(position, scene.Camera.LocalPosition);
        Assert.Equal(orientation, scene.Camera.LocalOrientation);
        Assert.Equal(state.Distance, scene.Controller.Distance, 1e-3f);
        Assert.False(scene.Stack.CanUndo);
    }

    [Fact]
    public void TheWheelWithTheRightButton_StillSetsTheFlySpeed_AndMovesNoCamera()
    {
        var scene = new PilotScene(this);
        Assert.True(scene.Begin());
        scene.Frame(right: ButtonState.Pressed);
        float flySpeed = scene.Controller.FlySpeed;
        Vector3 position = scene.Camera.LocalPosition;

        scene.Frame(right: ButtonState.Pressed, wheelDelta: 120);

        Assert.True(scene.Controller.FlySpeed > flySpeed);
        Assert.Equal(position, scene.Camera.LocalPosition);
    }

    [Fact]
    public void Focus_DuringThePilot_ThenAMinimalGesture_MovesTheCameraByTheGestureOnly()
    {
        var scene = new PilotScene(this);
        Assert.True(scene.Begin());
        scene.Frame();
        Vector3 position = scene.Camera.LocalPosition;
        Vector3 forward = ForwardOf(scene.Camera);
        Vector3 target = scene.Controller.Target;

        // What FocusEntity and FocusBounds end in: the controller keeps its state.
        scene.Controller.Focus(new Vector3(500.0f, 80.0f, -300.0f), 60.0f);
        Assert.Equal(target, scene.Controller.Target);
        scene.Frame();
        scene.LookGesture(2);

        AssertNear(position, scene.Camera.LocalPosition, 1e-4f);
        Assert.Equal(MathF.Cos(0.01f), Vector3.Dot(forward, ForwardOf(scene.Camera)), 1e-5f);
        Assert.Equal(1, scene.UndoCount());
    }

    [Fact]
    public void Focus_WorksAgain_OnceTheSessionIsOver()
    {
        var scene = new PilotScene(this);
        Assert.True(scene.Begin());
        scene.Session.End();

        scene.Controller.Focus(new Vector3(5.0f, 0.0f, 0.0f), 30.0f);

        Assert.False(scene.Controller.IsFramingLocked);
        Assert.Equal(new Vector3(5.0f, 0.0f, 0.0f), scene.Controller.Target);
        Assert.Equal(30.0f, scene.Controller.Distance);
    }

    [Fact]
    public void End_DuringAGestureThatMovedTheCamera_RecordsASingleUndoableEntry()
    {
        var scene = new PilotScene(this);
        Assert.True(scene.Begin());
        Quaternion before = scene.Camera.LocalOrientation;
        scene.Frame(100, 100, right: ButtonState.Pressed);
        scene.Frame(130, 100, right: ButtonState.Pressed);
        Assert.NotEqual(before, scene.Camera.LocalOrientation);
        Assert.False(scene.Stack.CanUndo);

        // Escape: the gesture is closed first, with its only entry.
        scene.Session.End();
        scene.Session.End();

        Assert.False(scene.Session.IsActive);
        Assert.True(scene.Stack.CanUndo);
        Assert.Equal(1, scene.UndoCount());
        Assert.Equal(before, scene.Camera.LocalOrientation);
    }

    [Fact]
    public void PlayStartedDuringAGesture_StopsThePilotBeforeTheHistoryIsSuspended_AndTheEntryIsKept()
    {
        var scene = new PilotScene(this);
        Assert.True(scene.Begin());
        Quaternion before = scene.Camera.LocalOrientation;
        scene.Frame(100, 100, right: ButtonState.Pressed);
        scene.Frame(130, 100, right: ButtonState.Pressed);
        Quaternion moved = scene.Camera.LocalOrientation;

        // The real order of the editor: the pilot stops, then the history is suspended for the session.
        scene.Session.End();
        EditorHistoryService.Current.IsSuspended = true;
        try
        {
            Assert.True(scene.Stack.CanUndo);
        }
        finally
        {
            EditorHistoryService.Current.IsSuspended = false;
        }

        Assert.Equal(moved, scene.Camera.LocalOrientation);
        Assert.Equal(1, scene.UndoCount());
        Assert.Equal(before, scene.Camera.LocalOrientation);
    }

    [Fact]
    public void ASuspendedHistory_RefusesTheEntry_Which_IsWhyThePilotStopsFirst()
    {
        var scene = new PilotScene(this);
        Assert.True(scene.Begin());
        scene.Frame(100, 100, right: ButtonState.Pressed);
        scene.Frame(130, 100, right: ButtonState.Pressed);

        EditorHistoryService.Current.IsSuspended = true;
        try
        {
            scene.Session.End();
        }
        finally
        {
            EditorHistoryService.Current.IsSuspended = false;
        }

        Assert.False(scene.Stack.CanUndo);
    }

    [Fact]
    public void LeavingThe3dView_EndsThePilot_AndGivesBackTheStateOfTheEditorCamera()
    {
        var scene = new PilotScene(this);
        scene.Controller.SetState(0.5f, -0.4f, 25.0f, new Vector3(1.0f, 2.0f, 3.0f));
        scene.Camera.LocalOrientation = Quaternion.CreateFromYawPitchRoll(2.0f, 0.3f, 0.0f);
        EditorViewportCameraState editorState = scene.Controller.CaptureState();
        Vector3 position = scene.Camera.LocalPosition;
        Quaternion orientation = scene.Camera.LocalOrientation;
        Assert.True(scene.Begin());
        Assert.NotEqual(editorState.Yaw, scene.Controller.Yaw);

        bool piloting = scene.Session.PrepareFrame(scene.World, is3dView: false);

        Assert.False(piloting);
        Assert.False(scene.Session.IsActive);
        Assert.Equal(EditorCameraPilotBlock.Not3dView, scene.Session.LastEndBlock);
        Assert.False(scene.Controller.IsFramingLocked);
        Assert.Equal(editorState.Yaw, scene.Controller.Yaw);
        Assert.Equal(editorState.Pitch, scene.Controller.Pitch);
        Assert.Equal(editorState.Distance, scene.Controller.Distance);
        Assert.Equal(editorState.Target, scene.Controller.Target);
        Assert.Equal(new Point(900, 700), scene.Session.GetSurfaceSize(900, 700));
        Assert.Equal(position, scene.Camera.LocalPosition);
        Assert.Equal(orientation, scene.Camera.LocalOrientation);
        Assert.False(scene.Stack.CanUndo);
    }

    [Fact]
    public void TheEditorCamera_GetsItsPoseBackWithItsState_WhenThePilotEnds()
    {
        var scene = new PilotScene(this);
        scene.Controller.SetState(0.5f, -0.4f, 25.0f, new Vector3(1.0f, 2.0f, 3.0f));
        scene.Controller.ApplyTo(scene.EditorOrbit);
        Vector3 editorPosition = scene.EditorCamera.LocalPosition;
        Quaternion editorOrientation = scene.EditorCamera.LocalOrientation;
        Assert.True(scene.Begin());
        scene.LookGesture(20, 20);
        Assert.NotEqual(editorOrientation, scene.EditorCamera.LocalOrientation);

        scene.Session.End();

        AssertNear(editorPosition, scene.EditorCamera.LocalPosition, 1e-4f);
        Assert.Equal(editorOrientation, scene.EditorCamera.LocalOrientation);
    }

    [Fact]
    public void AParentOrAnOrbitAddedDuringThePilot_EndsIt_AndNothingIsWrittenAfterwards()
    {
        foreach (bool addParent in new[] { true, false })
        {
            var scene = new PilotScene(this);
            Assert.True(scene.Begin());
            scene.Frame();
            Vector3 position = scene.Camera.LocalPosition;
            Quaternion orientation = scene.Camera.LocalOrientation;

            if (addParent)
            {
                var parent = new Entity { Name = "parent", RootComponent = new PlainSceneComponent() };
                ManualEntityEntry.Enter(parent, scene.World);
                parent.AddChild(scene.CameraEntity);
            }
            else
            {
                scene.CameraEntity.AddComponent(new OrbitCameraComponent());
            }

            // A gesture that would move the camera: the frame ends the pilot first, nothing is written.
            scene.LookGesture(10, 10);

            Assert.False(scene.Session.IsActive);
            Assert.Equal(addParent ? EditorCameraPilotBlock.HasParent : EditorCameraPilotBlock.HasOrbit, scene.Session.LastEndBlock);
            Assert.Equal(position, scene.Camera.LocalPosition);
            Assert.Equal(orientation, scene.Camera.LocalOrientation);
            Assert.False(scene.Stack.CanUndo);
        }
    }

    [Fact]
    public void ADisabledCamera_AComponentTakenOffTheEntity_AndARemovedEntity_EndThePilot()
    {
        var disabled = new PilotScene(this);
        Assert.True(disabled.Begin());
        disabled.CameraEntity.IsEnabled = false;
        Assert.False(disabled.Session.PrepareFrame(disabled.World, true));
        Assert.Equal(EditorCameraPilotBlock.Disabled, disabled.Session.LastEndBlock);

        var notRoot = new PilotScene(this);
        Assert.True(notRoot.Begin());
        notRoot.CameraEntity.RootComponent = new PlainSceneComponent();
        Assert.False(notRoot.Session.PrepareFrame(notRoot.World, true));
        // The camera was detached from its entity: it no longer belongs to the world of the view.
        Assert.Equal(EditorCameraPilotBlock.NotInWorld, notRoot.Session.LastEndBlock);

        var removed = new PilotScene(this);
        Assert.True(removed.Begin());
        removed.CameraEntity.Destroy();
        Assert.False(removed.Session.PrepareFrame(removed.World, true));
        Assert.Equal(EditorCameraPilotBlock.NotInWorld, removed.Session.LastEndBlock);

        var otherWorld = new PilotScene(this);
        Assert.True(otherWorld.Begin());
        Assert.False(otherWorld.Session.PrepareFrame(CreateWorld(800, 600), true));
        Assert.Equal(EditorCameraPilotBlock.NotInWorld, otherWorld.Session.LastEndBlock);
    }

    [Fact]
    public void AChangeOfSelection_DoesNotStopThePilot_WhichKeepsTheCapturedCamera()
    {
        var scene = new PilotScene(this);
        var other = new Entity { Name = "other", RootComponent = new PerspectiveCameraComponent() };
        ManualEntityEntry.Enter(other, scene.World);
        Assert.True(scene.Begin());

        // The session has no selection to follow: it is asked again each frame about the camera it captured.
        Assert.True(scene.Session.PrepareFrame(scene.World, true));
        Assert.True(scene.Session.PrepareFrame(scene.World, true));
        Assert.Same(scene.Camera, scene.Session.Camera);
        Assert.False(scene.Session.TryBegin(other, null, scene.World, true, out _));
        Assert.Same(scene.Camera, scene.Session.Camera);
    }

    [Fact]
    public void TheGesturesOfASecondSession_AreEntriesOfTheirOwn()
    {
        var scene = new PilotScene(this);
        Assert.True(scene.Begin());
        scene.LookGesture(10);
        scene.Session.End();

        // The end of a session makes the navigation forget the buttons held: one idle frame, as in the editor.
        scene.Frame();
        Assert.True(scene.Begin());
        scene.LookGesture(10);
        scene.LookGesture(-10);

        Assert.Equal(3, scene.UndoCount());
    }

    [Fact]
    public void TheFrames_AllocateNothing_OnceTheSessionRuns()
    {
        var scene = new PilotScene(this);
        Assert.True(scene.Begin());
        ViewportNavigationResult? changed = new ViewportNavigationResult { CameraChanged = true };
        for (int i = 0; i < 50; i++)
        {
            scene.Session.PrepareFrame(scene.World, true);
            scene.Session.CompleteFrame(changed);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            scene.Session.PrepareFrame(scene.World, true);
            scene.Session.CompleteFrame(null);
            scene.Session.GetSurfaceSize(800, 600);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }

    // The render pipeline resizes the surface of a hosted view to the size of its host at each render
    // (RenderPipeline.ApplyResolutionScale), and the panel asks the surface for the size of the pilot at each input frame.
    // When the host gave the size of the whole panel, the surface went from one size to the other at every frame, and the
    // image of the view jumped. The host now gives the size of the pilot, on every frame of the session.
    [Fact]
    public void TheHostOfTheView_GivesTheRenderPipelineTheSizeOfThePilot_AtEveryFrame()
    {
        var scene = new PilotScene(this);
        scene.Camera.OnScreenResized(800, 600);
        var bounds = new Rectangle(40, 30, 1000, 500);
        var host = new WorldViewportPanel.MguiViewportViewHost(ViewId.Next(), () => bounds, scene.Session.GetSurfaceSize);

        Assert.Equal(1000, host.Width);
        Assert.Equal(500, host.Height);

        Assert.True(scene.Begin());
        for (int i = 0; i < 4; i++)
        {
            scene.Frame();
            Point requested = scene.Session.GetSurfaceSize(bounds.Width, bounds.Height);
            Assert.Equal(new Point(667, 500), requested);
            Assert.Equal(requested.X, host.Width);
            Assert.Equal(requested.Y, host.Height);
        }

        // The panel is resized while piloting: the host follows it at the aspect of the camera.
        bounds = new Rectangle(40, 30, 800, 800);
        Assert.Equal(800, host.Width);
        Assert.Equal(600, host.Height);

        scene.Session.End();
        Assert.Equal(800, host.Width);
        Assert.Equal(800, host.Height);
        Assert.Equal(new Rectangle(40, 30, 800, 800), host.ScreenBounds);

        // A panel that is not shown has no size, as before.
        bounds = Rectangle.Empty;
        Assert.Equal(0, host.Width);
        Assert.Equal(0, host.Height);
        Assert.False(host.IsVisible);
    }

    // ---- What the view leaves out ----

    [Fact]
    public void TheCollector_LeavesOutTheCameraTheViewLooksThrough()
    {
        var scene = new PilotScene(this);
        var other = new Entity { Name = "other", RootComponent = new PerspectiveCameraComponent() };
        ManualEntityEntry.Enter(other, scene.World);
        scene.World.Entities.Add(scene.CameraEntity);
        scene.World.Entities.Add(other);
        var collector = new EditorCameraOverlayCollector();

        Assert.Equal(2, collector.Collect(scene.World, null, null).Count);

        collector.ExcludedCamera = scene.Camera;
        IReadOnlyList<EditorCameraOverlayItem> items = collector.Collect(scene.World, null, null);

        Assert.Single(items);
        Assert.Same(other.RootComponent, items[0].Camera);

        collector.ExcludedCamera = null;
        Assert.Equal(2, collector.Collect(scene.World, null, null).Count);
    }
}
