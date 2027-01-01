#nullable enable
using CasaEngine.Core.Math.Geometry;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor.ViewportHandles;

/// <summary>
/// ADR-0398: whole drags of a handle, through the camera navigation, the gizmo and the edit session of the world viewport, with a
/// simulated mouse and keyboard. A real device is needed: the gizmo creates its meshes on it.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class HandleDragGpuTests
{
    private const int Width = 800;
    private const int Height = 600;

    /// <summary>Runs the frames of the main viewport, in the order of <c>WorldViewportPanel.UpdateInput</c>.</summary>
    private sealed class DragScene : IDisposable
    {
        private readonly HostedEditorGameAdapter _runtime;
        private readonly RenderTargetSurface _surface;
        private readonly EditorViewportCameraController _navigation = new();
        private readonly PerspectiveCameraComponent _camera;
        private readonly OrbitCameraComponent _orbit;
        private readonly GameTime _frameTime;
        private readonly World _world = new() { Name = "Level" };
        private readonly EditorHistoryContext _context = new(EditorHistoryContextKind.World, "handle-drag-gpu-tests");
        private readonly FakeHandleComponent _component = new() { Asset = new FakeHandleAsset() };
        private readonly Entity _entity;
        private readonly int _framesPerStep;
        private Entity? _selectedEntity;
        private EntityComponent? _selectedComponent;
        private Vector2 _pointer = new(20f, 20f);

        private readonly EditorViewport2dCameraController _navigation2d = new();
        private readonly Camera2dComponent? _camera2d;

        public DragScene(int framesPerSecond, bool is2d = false)
        {
            var host = GpuDeviceHost.Instance;
            _frameTime = new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / framesPerSecond));
            // The same movement of the hand, in the same time: twice as many steps at 60 frames per second.
            _framesPerStep = framesPerSecond / 30;
            _runtime = CreateRuntime(host);
            _surface = new RenderTargetSurface(host.GraphicsDevice, Width, Height);

            _component.Asset!.Points.AddRange([Vector3.Zero, new Vector3(2f, 0f, 0f), new Vector3(4f, 0f, 1f)]);
            _entity = new Entity { Name = "Curve", RootComponent = _component };
            _world.AddEntity(_entity);
            _world.Update(0f);

            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
            SetField(typeof(CasaEngineGame), game, "_screenSizeWidth", Width);
            SetField(typeof(CasaEngineGame), game, "_screenSizeHeight", Height);
            SetField(typeof(World), _world, "<Game>k__BackingField", game);
            _navigation.SetState(0.4f, -0.5f, 12f, new Vector3(2f, 0f, 0f));
            _navigation.CreateCameraEntity("EditorViewportCamera", _world, out _camera, out _orbit);
            _camera.OnScreenResized(Width, Height);
            _navigation.ApplyTo(_orbit);
            if (is2d)
            {
                _camera2d = _navigation2d.CreateCameraComponent();
                var cameraEntity = new Entity { Name = "EditorViewport2dCamera", IsVisible = false };
                cameraEntity.AddComponent(_camera2d);
                cameraEntity.Initialize();
                cameraEntity.InitializeWithWorld(_world);
                _camera2d.OnScreenResized(Width, Height);
                _navigation2d.ApplyTo(_camera2d);
            }


            var registry = new ViewportHandleProviderRegistry();
            registry.Register(typeof(FakeHandleComponent), new FakeHandleProvider());
            var selection = new ViewportHandleSelection(() => _selectedEntity, component => Select(component.Owner, component));
            Handles = new ViewportHandleController(
                registry, History, _context, new PendingSharedAssetEdits(), selection, (Vector3 _, out Vector2 screen) =>
                {
                    screen = default;
                    return false;
                }, TimeProvider.System);

            Gizmo = new EditorViewportGizmoController(_runtime) { HistoryContext = _context, Handles = Handles, ConstrainToXYPlane = is2d };
            Gizmo.EnsureInitialized(new RenderView(_world, null, null), Camera, _surface, _world);
            Gizmo.SelectedEntityChanged += entity => Select(entity, null);
            Gizmo.DeleteEntitiesRequested += entities => DeletedEntities.AddRange(entities);
            History.SetActiveContext(_context);
            Select(_entity, null);
            Frame();
        }

        public EditorHistoryService History { get; } = new();

        public ViewportHandleController Handles { get; }

        public EditorViewportGizmoController Gizmo { get; }

        public List<Entity> DeletedEntities { get; } = [];

        public FakeHandleAsset Asset => _component.Asset!;

        public Entity? SelectedEntity => _selectedEntity;

        public EditorHistoryContext HistoryContext => _context;

        public SceneComponent EntityRoot => _component;

        public Vector3 CameraPosition => Camera.Position;

        private CameraComponent Camera => _camera2d != null ? _camera2d : _camera;

        public bool IsLeftDown { get; set; }

        /// <summary>Called after each frame of <see cref="MoveTo(Vector2, bool, Keys[])"/>, with the pointer of this frame.</summary>
        public Action<Vector2>? Moved { get; set; }

        public void Zoom2d(int zoomStep)
        {
            _navigation2d.SetState(_navigation2d.Target, zoomStep);
            _navigation2d.ApplyTo(_camera2d!);
        }

        public Vector2 Project(Vector3 world)
        {
            var projected = new Viewport(0, 0, Width, Height).Project(world, Camera.ProjectionMatrix, Camera.ViewMatrix, Matrix.Identity);
            return new Vector2(projected.X, projected.Y);
        }

        /// <summary>The position under the pointer, at a whole pixel as the mouse gives it, on the plane the X axis is dragged on.</summary>
        public Vector3 OnPlaneOfAxisX(Vector2 pointer, Vector3 center)
        {
            var pixel = new Vector2(MathF.Round(pointer.X), MathF.Round(pointer.Y));
            Ray ray = RayHelper.CalculateRayFromScreenCoordinate(pixel, Camera.ProjectionMatrix, Camera.ViewMatrix, new Viewport(0, 0, Width, Height));
            return ray.Position + ray.Direction * ((center.Z - ray.Position.Z) / ray.Direction.Z);
        }

        /// <summary>A position on the X axis of the gizmo when it is at <paramref name="center"/>: 2.5 units of its own size along it.</summary>
        public Vector2 OnAxisX(Vector3 center)
        {
            var view = new GizmoCamera(
                Camera.ViewMatrix, Camera.ProjectionMatrix, new Microsoft.Xna.Framework.Graphics.Viewport(0, 0, Width, Height));
            var gizmo = Gizmo.Gizmo;
            // A 2D view has one ring, around Z.
            var handle = gizmo.Is2d && gizmo.EffectiveMode == GizmoMode.Rotate ? GizmoHandle.Z : GizmoHandle.X;
            return GizmoHandlePoints.On(in view, center, gizmo.Axes, gizmo.EffectiveMode, gizmo.Is2d, handle);
        }

        /// <summary>The length of an axis of the gizmo placed there, in the world.</summary>
        public float GizmoAxisLength(Vector3 center)
        {
            var view = GizmoView();
            var layout = new GizmoLayout();
            layout.Build(in view, center, Gizmo.Gizmo.Axes, GizmoMode.NonUniformScale, Gizmo.Gizmo.Is2d);
            return layout.AxisLength;
        }

        public GizmoHandle MostFacingRing(Vector3 center)
        {
            Vector3 sight = GizmoView().SightTo(center);
            float x = Gizmo.Gizmo.Is2d ? 0f : MathF.Abs(sight.X);
            float y = Gizmo.Gizmo.Is2d ? 0f : MathF.Abs(sight.Y);
            float z = MathF.Abs(sight.Z);
            return z >= x && z >= y ? GizmoHandle.Z : x >= y ? GizmoHandle.X : GizmoHandle.Y;
        }

        public Vector2 OnHandle(Vector3 center, GizmoHandle handle)
        {
            var view = GizmoView();
            return GizmoHandlePoints.On(in view, center, Gizmo.Gizmo.Axes, Gizmo.Gizmo.EffectiveMode, Gizmo.Gizmo.Is2d, handle);
        }

        public void Press(Vector2 pointer)
        {
            MoveTo(pointer);
            Assert.True(Gizmo.IsHoveringHandle);
            IsLeftDown = true;
            Frame();
        }

        /// <summary>The pixel of the point of the ring under <paramref name="pointer"/>, turned by that angle.</summary>
        public Vector2 TurnedAroundTheGizmo(Vector2 pointer, Vector3 center, GizmoHandle ring, float degrees)
        {
            Matrix axes = Matrix.CreateFromQuaternion(Gizmo.Gizmo.Axes);
            Vector3 axis = ring == GizmoHandle.X ? axes.Right : ring == GizmoHandle.Y ? axes.Up : axes.Backward;
            Ray line = GizmoView().PixelLine(pointer);
            Vector3 arm = line.Position + line.Direction * (Vector3.Dot(center - line.Position, axis) / Vector3.Dot(line.Direction, axis)) - center;
            return Project(center + Vector3.Transform(arm, Quaternion.CreateFromAxisAngle(axis, MathHelper.ToRadians(degrees))));
        }

        private GizmoCamera GizmoView() => new(
            Camera.ViewMatrix, Camera.ProjectionMatrix, new Microsoft.Xna.Framework.Graphics.Viewport(0, 0, Width, Height));

        public void Frame(params Keys[] keys)
        {
            var left = IsLeftDown ? ButtonState.Pressed : ButtonState.Released;
            var mouse = new MouseState(
                (int)MathF.Round(_pointer.X), (int)MathF.Round(_pointer.Y), 0, left, ButtonState.Released, ButtonState.Released,
                ButtonState.Released, ButtonState.Released);
            var input = new ViewInputContext(
                ViewId.Empty, 0, new KeyboardState(keys), mouse, new Rectangle(0, 0, Width, Height), mouse.Position, mouse.Position, 0, 0,
                InputRoutingState.Empty);

            Handles.Refresh(isAvailable: true);
            Gizmo.ReadHover(mouse, receivesInput: true, Camera, _surface);
            // The 2D views have no navigation result: they pick on the press.
            ViewportNavigationResult? navigation = _camera2d != null ? null : _navigation.Update(
                _frameTime, _orbit, _camera, input, receivesInput: true, isKeyboardFocused: true, allowFreeCameraMovement: true,
                canHandleKeyboardInput: true, _ => { }, () => { }, Gizmo.IsHoveringHandle);
            Gizmo.Update(_frameTime, input, receivesInput: true, isKeyboardFocused: true, Camera, _surface, _world, navigation);

            // As before the drawing of the view.
            Handles.Refresh(isAvailable: true);
            Gizmo.Synchronize(Camera, _surface, _world);
        }

        public void MoveTo(Vector2 pointer, params Keys[] keys) => MoveTo(pointer, isReleased: false, keys);

        /// <summary>
        /// Moves the pointer in a straight line, in ten steps of a thirtieth of a second. With <paramref name="isReleased"/>, the
        /// button is released in the frame of the last move.
        /// </summary>
        public void MoveTo(Vector2 pointer, bool isReleased, params Keys[] keys)
        {
            Vector2 start = _pointer;
            int frames = 10 * _framesPerStep;
            for (int frame = 1; frame <= frames; frame++)
            {
                _pointer = Vector2.Lerp(start, pointer, frame / (float)frames);
                IsLeftDown &= !isReleased || frame < frames;
                Frame(keys);
                Moved?.Invoke(_pointer);
            }
        }

        public void ClickPoint(int index)
        {
            MoveTo(Project(Asset.Points[index]));
            IsLeftDown = true;
            Frame();
            IsLeftDown = false;
            Frame();
            Frame();
        }

        /// <summary>Hovers the X axis of the selected handle and presses.</summary>
        public void PressAxisX(int index) => PressAxisX(Asset.Points[index]);

        /// <summary>Hovers the X axis of the gizmo placed at <paramref name="center"/> and presses.</summary>
        public void PressAxisX(Vector3 center)
        {
            MoveTo(OnAxisX(center));
            Assert.True(Gizmo.IsHoveringHandle);
            IsLeftDown = true;
            Frame();
        }

        public void Dispose()
        {
            Gizmo.Dispose();
            Handles.Dispose();
            // The drags of an entity go to the history of the editor.
            EditorHistoryService.Current.Remove(_context);
            _surface.Dispose();
        }

        private void Select(Entity? entity, EntityComponent? component)
        {
            _selectedEntity = entity;
            _selectedComponent = component;
            Handles.SetSelection(entity, component);
            Gizmo.SetSelectedTransformable(entity?.RootComponent, _world);
        }

        private static HostedEditorGameAdapter CreateRuntime(GpuDeviceHost host)
        {
            var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
            SetField(typeof(Game), runtime, "_components", new GameComponentCollection());
            SetField(typeof(Game), runtime, "_services", host.Game.Services);
            SetField(typeof(Game), runtime, "_content", host.Game.Content);
            SetField(typeof(CasaEngineGame), runtime, "<FontSystem>k__BackingField", new FontSystem());
            return runtime;
        }

        private static void SetField(Type type, object target, string name, object value)
            => type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);
    }

    private static void Run(int framesPerSecond, Action<DragScene> test) => Run(framesPerSecond, is2d: false, test);

    private static void Run(int framesPerSecond, bool is2d, Action<DragScene> test)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new DragScene(framesPerSecond, is2d);
            test(scene);
        });

    private static Vector3 DragPointAlongX(int framesPerSecond)
    {
        Vector3 result = default;
        Run(framesPerSecond, scene =>
        {
            Vector3 camera = scene.CameraPosition;
            scene.ClickPoint(1);
            Assert.Equal(FakeHandleTarget.Point(1), scene.Handles.Selection.Handle);

            Vector3 start = scene.Asset.Points[1];
            scene.PressAxisX(1);
            Assert.True(scene.Handles.Session.IsActive);
            Vector2 axis = scene.OnAxisX(start + Vector3.UnitX) - scene.OnAxisX(start);
            scene.MoveTo(scene.OnAxisX(start) + axis * 2f);
            Assert.False(scene.History.CanUndo);
            scene.IsLeftDown = false;
            scene.Frame();

            Vector3 moved = scene.Asset.Points[1];
            Assert.InRange(moved.X, start.X + 1.5f, start.X + 2.5f);
            Assert.Equal(start.Y, moved.Y);
            Assert.Equal(start.Z, moved.Z);
            Assert.Equal(camera, scene.CameraPosition);
            Assert.Equal(1, scene.Asset.CommittedCount);
            Assert.Equal(FakeHandleTarget.Point(1), scene.Handles.Selection.Handle);
            result = moved;

            Assert.True(scene.History.Undo());
            Assert.Equal(start, scene.Asset.Points[1]);
            Assert.False(scene.History.CanUndo);
        });
        return result;
    }

    [GpuFact]
    public void PickDragReleaseUndo_GivesTheSameResultAtThirtyAndSixtyFramesPerSecond()
    {
        Vector3 at30 = DragPointAlongX(30);
        Vector3 at60 = DragPointAlongX(60);

        Assert.Equal(at30.X, at60.X, 3);
    }

    public enum DragSubject
    {
        Handle,
        EntityMove,
        EntityScale,
    }

    [GpuTheory]
    [InlineData(DragSubject.Handle, false)]
    [InlineData(DragSubject.EntityMove, false)]
    [InlineData(DragSubject.EntityScale, false)]
    [InlineData(DragSubject.Handle, true)]
    [InlineData(DragSubject.EntityMove, true)]
    [InlineData(DragSubject.EntityScale, true)]
    public void ADrag_GivesTheSameResultAtThirtyAndSixtyFramesPerSecond(DragSubject subject, bool is2d)
    {
        float at30 = DragAlongX(subject, is2d, 30, isReleasedWhileMoving: false);
        float at60 = DragAlongX(subject, is2d, 60, isReleasedWhileMoving: false);

        Assert.True(at30 > 0.5f, $"The drag changed {at30} only.");
        Assert.Equal(at30, at60, 3);
    }

    [GpuTheory]
    [InlineData(DragSubject.Handle, false)]
    [InlineData(DragSubject.EntityMove, false)]
    [InlineData(DragSubject.EntityScale, false)]
    [InlineData(DragSubject.Handle, true)]
    [InlineData(DragSubject.EntityMove, true)]
    [InlineData(DragSubject.EntityScale, true)]
    public void ReleasingWhileMoving_KeepsTheLastMove(DragSubject subject, bool is2d)
    {
        float atRest = DragAlongX(subject, is2d, 60, isReleasedWhileMoving: false);

        Assert.Equal(atRest, DragAlongX(subject, is2d, 30, isReleasedWhileMoving: true), 3);
        Assert.Equal(atRest, DragAlongX(subject, is2d, 60, isReleasedWhileMoving: true), 3);
    }

    // The change on X after a drag of sixty pixels.
    private static float DragAlongX(DragSubject subject, bool is2d, int framesPerSecond, bool isReleasedWhileMoving)
    {
        float result = 0f;
        Run(framesPerSecond, is2d, scene =>
        {
            if (subject == DragSubject.Handle)
            {
                scene.Handles.Selection.Select(scene.EntityRoot, FakeHandleTarget.Point(1));
            }

            scene.Gizmo.ActiveMode = subject == DragSubject.EntityScale ? GizmoMode.NonUniformScale : GizmoMode.Translate;
            scene.Frame();
            float start = Read();
            Vector3 center = subject == DragSubject.Handle ? scene.Asset.Points[1] : scene.EntityRoot.Position;
            scene.PressAxisX(center);
            Assert.Equal(subject == DragSubject.Handle, scene.Handles.Session.IsActive);

            Vector2 pressed = scene.OnAxisX(center);
            Vector2 axis = Vector2.Normalize(scene.Project(center + Vector3.UnitX) - scene.Project(center));
            scene.MoveTo(pressed + axis * 60f, isReleased: isReleasedWhileMoving);
            scene.IsLeftDown = false;
            scene.Frame();
            result = Read() - start;

            float Read() => subject switch
            {
                DragSubject.Handle => scene.Asset.Points[1].X,
                DragSubject.EntityMove => scene.EntityRoot.Position.X,
                _ => scene.EntityRoot.Scale.X,
            };
        });
        return result;
    }

    private readonly record struct Pose(Vector3 Position, Quaternion Orientation, Vector3 Scale)
    {
        public static Pose Of(SceneComponent component) => new(component.Position, component.Orientation, component.Scale);

        // 0 and -0 are equal for ==: the bits are compared.
        public int[] Bits => new[]
        {
            Position.X, Position.Y, Position.Z, Orientation.X, Orientation.Y, Orientation.Z, Orientation.W, Scale.X, Scale.Y, Scale.Z,
        }.Select(BitConverter.SingleToInt32Bits).ToArray();
    }

    private static void PoseEntity(DragScene scene)
    {
        // Values that a sum or a normalisation would not give back.
        scene.EntityRoot.Position = new Vector3(0.1f, -0f, 0.3f);
        scene.EntityRoot.Orientation = Quaternion.CreateFromYawPitchRoll(0.7f, 0.2f, -0.4f);
        scene.EntityRoot.Scale = new Vector3(1.1f, 0.7f, 1.3f);
    }

    [GpuTheory]
    [InlineData(GizmoMode.Translate, false)]
    [InlineData(GizmoMode.NonUniformScale, false)]
    [InlineData(GizmoMode.UniformScale, false)]
    [InlineData(GizmoMode.Rotate, false)]
    [InlineData(GizmoMode.Translate, true)]
    [InlineData(GizmoMode.NonUniformScale, true)]
    [InlineData(GizmoMode.UniformScale, true)]
    [InlineData(GizmoMode.Rotate, true)]
    public void AClickOnAnAxisOfAnEntity_ChangesNothing(GizmoMode mode, bool is2d)
        => Run(60, is2d, scene =>
        {
            PoseEntity(scene);
            scene.Gizmo.ActiveMode = mode;
            scene.Frame();
            var stack = EditorHistoryService.Current.GetOrCreate(scene.HistoryContext);
            stack.Execute(new EditorDelegateCommand("Undone before", () => { }, () => { }));
            stack.Undo();
            var dirtyState = EditorDirtyStateService.Current;
            dirtyState.MarkSaved(scene.HistoryContext);
            long revision = stack.CurrentRevision;
            Pose start = Pose.Of(scene.EntityRoot);

            scene.PressAxisX(scene.EntityRoot.Position);
            scene.Frame();
            scene.IsLeftDown = false;
            scene.Frame();
            scene.Frame();

            Assert.Equal(start.Bits, Pose.Of(scene.EntityRoot).Bits);
            Assert.Equal(revision, stack.CurrentRevision);
            Assert.False(stack.CanUndo);
            Assert.True(stack.CanRedo);
            Assert.False(dirtyState.IsDirty(scene.HistoryContext));
        });

    [GpuTheory]
    [InlineData(DragSubject.Handle, false, 30)]
    [InlineData(DragSubject.Handle, false, 60)]
    [InlineData(DragSubject.EntityMove, false, 30)]
    [InlineData(DragSubject.EntityMove, false, 60)]
    [InlineData(DragSubject.EntityScale, false, 30)]
    [InlineData(DragSubject.EntityScale, false, 60)]
    [InlineData(DragSubject.Handle, true, 30)]
    [InlineData(DragSubject.Handle, true, 60)]
    [InlineData(DragSubject.EntityMove, true, 30)]
    [InlineData(DragSubject.EntityMove, true, 60)]
    [InlineData(DragSubject.EntityScale, true, 30)]
    [InlineData(DragSubject.EntityScale, true, 60)]
    public void ReleasingWhileMovingWithSnapping_ReachesTheStepOfTheReleasePosition(DragSubject subject, bool is2d, int framesPerSecond)
        => Run(framesPerSecond, is2d, scene =>
        {
            bool isHandle = subject == DragSubject.Handle;
            if (isHandle)
            {
                scene.Handles.Selection.Select(scene.EntityRoot, FakeHandleTarget.Point(1));
            }

            scene.Gizmo.ActiveMode = subject == DragSubject.EntityScale ? GizmoMode.NonUniformScale : GizmoMode.Translate;
            scene.Frame(Keys.I);
            scene.Frame();
            float snap = subject == DragSubject.EntityScale ? 0.5f : 5f;
            Pose startPose = Pose.Of(scene.EntityRoot);
            Vector3[] startPoints = scene.Asset.Points.ToArray();
            float start = Read();
            Vector3 center = isHandle ? startPoints[1] : scene.EntityRoot.Position;

            // The pointer passes a step during the last frame only: without the move of the release, the step before would stay.
            bool isScale = subject == DragSubject.EntityScale;
            // A scale reads the pointer in lengths of the axis of the gizmo, a move in world units.
            float unit = isScale ? scene.GizmoAxisLength(center) : 1f;
            // A step is reached from half of it: these distances end just past a half step, and one frame earlier short of it.
            float distance = isScale ? 0.775f * unit : is2d ? 48.5f : 7.75f;
            Vector2 pressed = scene.OnAxisX(center);
            Vector3 pressedOnPlane = scene.OnPlaneOfAxisX(pressed, center);
            Vector2 released = scene.Project(pressedOnPlane + Vector3.UnitX * distance);
            float expected = Snap((scene.OnPlaneOfAxisX(released, center).X - pressedOnPlane.X) / unit);
            Vector2 before = Vector2.Lerp(pressed, released, 1f - 30f / (10f * framesPerSecond));
            Assert.True(Snap((scene.OnPlaneOfAxisX(before, center).X - pressedOnPlane.X) / unit) < expected);

            // Each frame is on the step of its pointer: the last one alone could be on a step of another size too.
            var expectedSteps = new List<float>();
            var steps = new List<float>();
            scene.PressAxisX(center);
            scene.Moved = pointer =>
            {
                expectedSteps.Add(Snap((scene.OnPlaneOfAxisX(pointer, center).X - pressedOnPlane.X) / unit));
                steps.Add(MathF.Round(Read() - start, 3));
            };
            scene.MoveTo(released, isReleased: true);
            scene.Moved = null;
            scene.Frame();

            Assert.Equal(expectedSteps, steps);
            Assert.Equal(expected, Read() - start, 3);

            // One undo puts the start back.
            var stack = isHandle ? scene.History.GetOrCreate(scene.HistoryContext) : EditorHistoryService.Current.GetOrCreate(scene.HistoryContext);
            Assert.True(stack.CanUndo);
            stack.Undo();
            Assert.False(stack.CanUndo);
            Assert.Equal(startPoints, scene.Asset.Points);
            Assert.Equal(startPose.Bits, Pose.Of(scene.EntityRoot).Bits);

            // The nearest step, and away from zero from half a step, as for the gizmo.
            float Snap(float value) => MathF.Round(value / snap, MidpointRounding.AwayFromZero) * snap;

            float Read() => subject switch
            {
                DragSubject.Handle => scene.Asset.Points[1].X,
                DragSubject.EntityMove => scene.EntityRoot.Position.X,
                _ => scene.EntityRoot.Scale.X,
            };
        });

    [GpuTheory]
    [InlineData(false, 30, false)]
    [InlineData(false, 60, false)]
    [InlineData(true, 30, false)]
    [InlineData(true, 60, false)]
    [InlineData(false, 30, true)]
    [InlineData(false, 60, true)]
    [InlineData(true, 30, true)]
    [InlineData(true, 60, true)]
    public void ReleasingARotationWhileMoving_KeepsTheLastMove(bool is2d, int framesPerSecond, bool isSnapped)
    {
        float atRest = Rotate(isReleasedWhileMoving: false);
        float moving = Rotate(isReleasedWhileMoving: true);

        Assert.Equal(atRest, moving, 2);
        if (isSnapped)
        {
            Assert.Equal(60f, moving, 2);
        }
        else
        {
            Assert.InRange(moving, 30f, 35f);
        }

        float Rotate(bool isReleasedWhileMoving)
        {
            float angle = 0f;
            Run(framesPerSecond, is2d, scene =>
            {
                PoseEntity(scene);
                scene.Gizmo.ActiveMode = GizmoMode.Rotate;
                scene.Frame();
                if (isSnapped)
                {
                    scene.Frame(Keys.I);
                    scene.Frame();
                }

                Pose start = Pose.Of(scene.EntityRoot);
                Vector3 center = scene.EntityRoot.Position;
                // The ring seen the most from the front: the pointer then turns around the centre, on the plane of the ring.
                GizmoHandle ring = scene.MostFacingRing(center);
                scene.Press(scene.OnHandle(center, ring));

                // From a whole pixel, so that the rounding of the pointer does not depend on the view.
                Vector2 pressed = scene.OnHandle(center, ring);
                pressed = new Vector2(MathF.Round(pressed.X), MathF.Round(pressed.Y));
                scene.MoveTo(pressed);
                var angles = new List<float>();
                scene.Moved = _ => angles.Add(Angle());
                // Along the ring, a little more than thirty degrees. With the snapping, a step of thirty degrees is reached from half
                // of it: forty-six degrees pass the half step of sixty during the last frame only.
                scene.MoveTo(scene.TurnedAroundTheGizmo(pressed, center, ring, isSnapped ? 46f : 31f), isReleasedWhileMoving);
                scene.Moved = null;
                if (isSnapped)
                {
                    // A smaller step would give other angles on the way, and the frame before the last is still on the step before.
                    Assert.All(angles.SkipLast(1), value => Assert.True(value < 0.01f || MathF.Abs(value - 30f) < 0.01f, $"{value}"));
                    Assert.Equal(30f, angles[^2], 2);
                }

                scene.IsLeftDown = false;
                scene.Frame();

                angle = Angle();

                var stack = EditorHistoryService.Current.GetOrCreate(scene.HistoryContext);
                Assert.True(stack.CanUndo);
                stack.Undo();
                Assert.False(stack.CanUndo);
                Assert.Equal(start.Bits, Pose.Of(scene.EntityRoot).Bits);

                float Angle()
                {
                    Quaternion turn = scene.EntityRoot.Orientation * Quaternion.Inverse(start.Orientation);
                    return MathHelper.ToDegrees(2f * MathF.Atan2(new Vector3(turn.X, turn.Y, turn.Z).Length(), MathF.Abs(turn.W)));
                }
            });
            return angle;
        }
    }

    [GpuFact]
    public void EscapeInTheMiddle_PutsTheStartBack_AndTheHeldButtonMovesNothingMore()
        => Run(60, scene =>
        {
            scene.ClickPoint(1);
            Vector3 start = scene.Asset.Points[1];
            Vector3 camera = scene.CameraPosition;
            scene.PressAxisX(1);
            Vector2 pressed = scene.OnAxisX(start);
            scene.MoveTo(pressed + new Vector2(60f, 0f));
            Assert.NotEqual(start, scene.Asset.Points[1]);

            scene.Frame(Keys.Escape);
            Assert.Equal(start, scene.Asset.Points[1]);
            Assert.False(scene.Handles.Session.IsActive);
            Assert.Equal(FakeHandleTarget.Point(1), scene.Handles.Selection.Handle);

            // The button is still down and the pointer goes on, along the axis then away from it. The gizmo must have let the axis go:
            // without the wait for the release it keeps it, and drags its own marker away from the point.
            scene.MoveTo(pressed);
            scene.MoveTo(pressed + new Vector2(0f, 150f));
            Assert.False(scene.Gizmo.IsHoveringHandle);
            Assert.Equal(start, scene.Asset.Points[1]);
            scene.IsLeftDown = false;
            scene.Frame();
            scene.Frame();

            Assert.Equal(start, scene.Asset.Points[1]);
            Assert.Equal(camera, scene.CameraPosition);
            Assert.False(scene.History.CanUndo);
            Assert.Equal(FakeHandleTarget.Point(1), scene.Handles.Selection.Handle);

            // The next press works again.
            scene.PressAxisX(1);
            scene.MoveTo(pressed + new Vector2(60f, 0f));
            scene.IsLeftDown = false;
            scene.Frame();
            Assert.NotEqual(start, scene.Asset.Points[1]);
            Assert.True(scene.History.CanUndo);
        });

    [GpuFact]
    public void Delete_RemovesTheSelectedPoint_AndNeverItsEntity()
        => Run(60, scene =>
        {
            scene.ClickPoint(1);

            // Held for several frames: one point, and the entity stays although no handle is selected any more.
            for (int frame = 0; frame < 5; frame++)
            {
                scene.Frame(Keys.Delete);
            }

            Assert.Equal(2, scene.Asset.Points.Count);
            Assert.False(scene.Handles.Selection.HasHandle);
            Assert.Empty(scene.DeletedEntities);

            // During a drag the key does nothing at all.
            scene.Frame();
            scene.ClickPoint(1);
            scene.PressAxisX(1);
            scene.Frame(Keys.Delete);
            scene.IsLeftDown = false;
            scene.Frame(Keys.Delete);
            scene.Frame();
            Assert.Equal(2, scene.Asset.Points.Count);
            Assert.Empty(scene.DeletedEntities);

            // Without a handle, the key belongs to the entity again.
            scene.Frame(Keys.Escape);
            Assert.False(scene.Handles.Selection.HasHandle);
            scene.Frame();
            scene.Frame(Keys.Delete);
            Assert.Equal(scene.SelectedEntity, Assert.Single(scene.DeletedEntities));
        });

    [GpuFact]
    public void AnUndoDuringTheDrag_OnlyCancelsIt()
        => Run(60, scene =>
        {
            scene.ClickPoint(1);
            Vector3 start = scene.Asset.Points[1];
            scene.PressAxisX(1);
            Vector2 pressed = scene.OnAxisX(start);
            scene.MoveTo(pressed + new Vector2(60f, 0f));

            Assert.True(scene.History.Undo());
            scene.MoveTo(pressed + new Vector2(120f, 0f));

            Assert.Equal(start, scene.Asset.Points[1]);
            Assert.False(scene.History.CanUndo);
        });
}
