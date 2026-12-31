#nullable enable
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using FontStashSharp;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// A gizmo drag of several selected components, some placed under others, through the gizmo, the controller of the world viewport and
/// the history of the editor, with a simulated mouse. A real device is needed: the gizmo creates its meshes on it.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class GizmoParentChildGpuTests
{
    private const int Width = 800;
    private const int Height = 600;

    /// <summary>How the three components 0, 1 and 2 are placed under each other. 0 is always the top one.</summary>
    public enum Layout
    {
        /// <summary>An entity, its child entity and its grandchild entity.</summary>
        Chain,

        /// <summary>An entity and two child entities of it.</summary>
        Siblings,

        /// <summary>The root component of one entity, its child component and its grandchild component.</summary>
        Components,

        /// <summary>A bone attachment, the root of the entity it places and a component under that root.</summary>
        Attachment,
    }

    /// <summary>The entities selected, in the order of their selection: 0 is the top one, 1 its child, 2 its grandchild.</summary>
    public static TheoryData<GizmoMode, string> Cases()
    {
        var data = new TheoryData<GizmoMode, string>();
        foreach (var mode in new[] { GizmoMode.Translate, GizmoMode.Rotate, GizmoMode.NonUniformScale, GizmoMode.UniformScale })
        {
            foreach (var order in new[] { "01", "10", "012", "210", "20" })
            {
                data.Add(mode, order);
            }
        }

        return data;
    }

    public static TheoryData<GizmoMode, Layout, string, PivotType, bool> OtherCases()
    {
        var data = new TheoryData<GizmoMode, Layout, string, PivotType, bool>();
        foreach (var mode in new[] { GizmoMode.Translate, GizmoMode.Rotate, GizmoMode.NonUniformScale, GizmoMode.UniformScale })
        {
            data.Add(mode, Layout.Siblings, "12", PivotType.SelectionCenter, false);
            data.Add(mode, Layout.Siblings, "210", PivotType.SelectionCenter, false);
            data.Add(mode, Layout.Components, "01", PivotType.SelectionCenter, false);
            data.Add(mode, Layout.Components, "10", PivotType.SelectionCenter, false);
            data.Add(mode, Layout.Components, "20", PivotType.SelectionCenter, false);
            data.Add(mode, Layout.Attachment, "01", PivotType.SelectionCenter, false);
            data.Add(mode, Layout.Attachment, "10", PivotType.SelectionCenter, false);
            data.Add(mode, Layout.Attachment, "20", PivotType.SelectionCenter, false);
            data.Add(mode, Layout.Chain, "01", PivotType.ObjectCenter, false);
            data.Add(mode, Layout.Chain, "10", PivotType.ObjectCenter, false);
            data.Add(mode, Layout.Chain, "10", PivotType.WorldOrigin, false);
            data.Add(mode, Layout.Chain, "10", PivotType.SelectionCenter, true);
        }

        return data;
    }

    [GpuTheory]
    [MemberData(nameof(OtherCases))]
    public void ADrag_TransformsOnlyTheTopOfTheSelection_AndIsUndone(
        GizmoMode mode, Layout layout, string order, PivotType pivot, bool snap)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(mode, order, layout, pivot, snap);
            var initialLocals = scene.ReadLocals();
            var initial = scene.ReadWorlds();

            scene.Drag();

            var movedLocals = scene.ReadLocals();
            var moved = scene.ReadWorlds();
            for (int index = 0; index < movedLocals.Length; index++)
            {
                bool transformed = order.Contains((char)('0' + index)) && !HasSelectedAncestor(layout, order, index);
                Assert.True(
                    transformed != Near(initialLocals[index], movedLocals[index]),
                    $"Component {index}, transformed expected {transformed}: {initialLocals[index]} became {movedLocals[index]}.");
            }

            scene.Release();
            AssertWorlds(moved, scene.ReadWorlds(), "release");
            Assert.True(scene.History.Undo());
            AssertWorlds(initial, scene.ReadWorlds(), "undo");
            Assert.True(scene.History.Redo());
            AssertWorlds(moved, scene.ReadWorlds(), "redo");
        });

    private static int ParentOf(Layout layout, int index) => layout == Layout.Siblings && index > 0 ? 0 : index - 1;

    private static bool HasSelectedAncestor(Layout layout, string order, int index)
    {
        for (int ancestor = ParentOf(layout, index); ancestor >= 0; ancestor = ParentOf(layout, ancestor))
        {
            if (order.Contains((char)('0' + ancestor)))
            {
                return true;
            }
        }

        return false;
    }

    [GpuTheory]
    [MemberData(nameof(Cases))]
    public void ADrag_DoesNotTransformASelectedDescendantASecondTime(GizmoMode mode, string order)
        => Run(mode, order, scene =>
        {
            var initial = scene.ReadLocals();

            scene.Drag();

            var moved = scene.ReadLocals();
            Assert.False(Near(initial[0], moved[0]), "The top entity did not change.");
            Assert.True(Near(initial[1], moved[1]), $"Child moved against its parent: {initial[1]} became {moved[1]}.");
            Assert.True(Near(initial[2], moved[2]), $"Grandchild moved against its parent: {initial[2]} became {moved[2]}.");
        });

    [GpuTheory]
    [MemberData(nameof(Cases))]
    public void UndoAndRedo_RestoreEveryWorldPose(GizmoMode mode, string order)
        => Run(mode, order, scene =>
        {
            var initial = scene.ReadWorlds();
            scene.Drag();
            var moved = scene.ReadWorlds();

            scene.Release();
            AssertWorlds(moved, scene.ReadWorlds(), "release");

            Assert.True(scene.History.Undo());
            AssertWorlds(initial, scene.ReadWorlds(), "undo");

            Assert.True(scene.History.Redo());
            AssertWorlds(moved, scene.ReadWorlds(), "redo");

            Assert.True(scene.History.Undo());
            AssertWorlds(initial, scene.ReadWorlds(), "second undo");
        });

    private static void Run(GizmoMode mode, string order, Action<Scene> test)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene(mode, order);
            test(scene);
        });

    private static bool Near((Vector3 P, Quaternion O, Vector3 S) a, (Vector3 P, Quaternion O, Vector3 S) b)
        => Vector3.Distance(a.P, b.P) < 1e-3f && Vector3.Distance(a.S, b.S) < 1e-3f && MathF.Abs(Quaternion.Dot(a.O, b.O)) > 0.99999f;

    private static void AssertWorlds(Matrix[] expected, Matrix[] actual, string step)
    {
        for (int entity = 0; entity < expected.Length; entity++)
        {
            for (int element = 0; element < 16; element++)
            {
                Assert.True(
                    MathF.Abs(expected[entity][element] - actual[entity][element]) < 1e-3f,
                    $"After {step}, entity {entity}: expected {expected[entity]}, got {actual[entity]}.");
            }
        }
    }

    internal sealed class Scene : IDisposable
    {
        private readonly RenderTargetSurface _surface;
        private readonly EditorViewportCameraController _navigation = new();
        private readonly PerspectiveCameraComponent _camera;
        private readonly OrbitCameraComponent _orbit;
        private GameTime _frameTime = new(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / 30));
        private int _framesPerMove = 10;
        private readonly World _world;
        private readonly EditorViewportGizmoController _controller;
        private readonly SceneComponent[] _roots;
        private readonly GizmoMode _mode;
        private readonly PivotType _pivot;
        private readonly bool _snap;
        private Vector2 _pointer = new(20f, 20f);
        private bool _isLeftDown;

        public Scene(
            GizmoMode mode, string order, Layout layout = Layout.Chain, PivotType pivot = PivotType.SelectionCenter, bool snap = false)
        {
            _mode = mode;
            _pivot = pivot;
            _snap = snap;
            var host = GpuDeviceHost.Instance;
            _surface = new RenderTargetSurface(host.GraphicsDevice, Width, Height);

            // Parents moved, turned and scaled unevenly.
            _roots =
            [
                Root(new Vector3(1f, 0.5f, 0f), Quaternion.CreateFromYawPitchRoll(0.6f, 0.2f, 0.1f), new Vector3(2f, 1.5f, 0.75f)),
                Root(new Vector3(1f, 0f, 0.5f), Quaternion.CreateFromYawPitchRoll(-0.3f, 0.5f, 0.2f), new Vector3(1.25f, 0.8f, 1.5f)),
                Root(new Vector3(0f, 1f, -0.5f), Quaternion.CreateFromYawPitchRoll(0.2f, -0.4f, 0.3f), new Vector3(0.9f, 1.1f, 1.2f)),
            ];
            if (layout == Layout.Attachment)
            {
                _roots[0] = new BoneAttachmentComponent { Name = "Grip", BoneName = CasaEngine.Tests.Animation.BoneAttachmentTestRig.HandBone };
            }

            _world = layout == Layout.Attachment
                ? CasaEngine.Tests.Application.EntityLeavesWorldDetachTests.CreateWorld()
                : new World { Name = "Level" };
            var entities = new Entity[_roots.Length];
            if (layout == Layout.Attachment)
            {
                var mesh = new SkinnedMeshComponent { SkinnedMesh = CasaEngine.Tests.Animation.BoneAttachmentTestRig.CreateSkinnedMesh() };
                mesh.AddChildComponent(_roots[0]);
                _roots[1].AddChildComponent(_roots[2]);
                entities[0] = new Entity { Name = "Level0", RootComponent = mesh };
                entities[0].AddChild(new Entity { Name = "Level1", RootComponent = _roots[1], ParentAttachmentName = "Grip" });
            }

            for (int index = 0; layout != Layout.Attachment && index < _roots.Length; index++)
            {
                if (layout == Layout.Components && index > 0)
                {
                    _roots[ParentOf(layout, index)].AddChildComponent(_roots[index]);
                    continue;
                }

                entities[index] = new Entity { Name = $"Level{index}", RootComponent = _roots[index] };
                if (index > 0)
                {
                    entities[ParentOf(layout, index)].AddChild(entities[index]);
                }
            }

            _world.AddEntity(entities[0]);
            _world.Update(0f);

            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
            SetField(typeof(CasaEngineGame), game, "_screenSizeWidth", Width);
            SetField(typeof(CasaEngineGame), game, "_screenSizeHeight", Height);
            SetField(typeof(World), _world, "<Game>k__BackingField", game);
            _navigation.SetState(0.4f, -0.5f, 20f, _roots[0].Position);
            _navigation.CreateCameraEntity("EditorViewportCamera", _world, out _camera, out _orbit);
            _camera.OnScreenResized(Width, Height);
            _navigation.ApplyTo(_orbit);

            _controller = new EditorViewportGizmoController(CreateRuntime(host)) { HistoryContext = HistoryContext };
            _controller.EnsureInitialized(new RenderView(_world, null, null), _camera, _surface, _world);
            History.SetActiveContext(HistoryContext);
            _controller.ActiveMode = mode;

            // The selection a Ctrl+click on each entity gives, in this order.
            _controller.RestoreSelection(Array.ConvertAll(order.ToCharArray(), level => (ITransformableObject)_roots[level - '0']));

            // P goes from the centre of the selection to the world origin, then to the first object; I snaps.
            for (int press = pivot == PivotType.WorldOrigin ? 1 : pivot == PivotType.ObjectCenter ? 2 : 0; press > 0; press--)
            {
                PressKey(Microsoft.Xna.Framework.Input.Keys.P);
            }

            if (snap)
            {
                PressKey(Microsoft.Xna.Framework.Input.Keys.I);
            }

            Frame();
        }

        /// <summary>An editor runtime with what the gizmo takes from it, on the device of the tests.</summary>
        public static HostedEditorGameAdapter CreateRuntime(GpuDeviceHost host)
        {
            var runtime = (HostedEditorGameAdapter)RuntimeHelpers.GetUninitializedObject(typeof(HostedEditorGameAdapter));
            SetField(typeof(Game), runtime, "_components", new GameComponentCollection());
            SetField(typeof(Game), runtime, "_services", host.Game.Services);
            SetField(typeof(Game), runtime, "_content", host.Game.Content);
            SetField(typeof(CasaEngineGame), runtime, "<FontSystem>k__BackingField", new FontSystem());
            return runtime;
        }

        public EditorHistoryService History => EditorHistoryService.Current;

        /// <summary>The next frames last and are as many as at this rate: a move takes a third of a second.</summary>
        public void UseFrameRate(int framesPerSecond)
        {
            _frameTime = new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1.0 / framesPerSecond));
            _framesPerMove = framesPerSecond / 3;
        }

        /// <summary>Where the pointer is now.</summary>
        public Vector2 Pointer => _pointer;

        /// <summary>The pixel a point of the world is seen at.</summary>
        public Vector2 Seen(Vector3 world) => Project(world);

        /// <summary>Takes the pointer there, in the frames of a move, with the button as it is.</summary>
        public void Hover(Vector2 pointer) => MoveTo(pointer);

        /// <summary>One frame with the pointer there and the button down or up.</summary>
        public void Jump(Vector2 pointer, bool isLeftDown)
        {
            _pointer = pointer;
            _isLeftDown = isLeftDown;
            Frame();
        }

        public EditorViewportGizmoController Controller => _controller;

        public SceneComponent Top => _roots[0];

        public int SelectionCount => _controller.Selection.Count;

        /// <summary>The component 0, 1 or 2 of the placement.</summary>
        public SceneComponent Component(int index) => _roots[index];

        /// <summary>The keys and the routing of the next frames.</summary>
        public Keys[] Keys { get; set; } = [];

        public bool ReceivesInput { get; set; } = true;

        public bool IsKeyboardFocused { get; set; } = true;

        /// <summary>Moves the pointer on from where it is, in ten frames.</summary>
        public void MoveBy(float x, float y) => MoveTo(_pointer + new Vector2(x, y));

        public EditorHistoryContext HistoryContext { get; } = new(EditorHistoryContextKind.World, "gizmo-parent-child-gpu-tests");

        public (Vector3 P, Quaternion O, Vector3 S)[] ReadLocals()
            => Array.ConvertAll(_roots, root => (root.LocalPosition, root.LocalOrientation, root.LocalScale));

        public Matrix[] ReadWorlds() => Array.ConvertAll(_roots, root => root.WorldMatrixWithScale);

        /// <summary>Hovers the X handle of the gizmo, presses and moves the pointer, keeping the button down.</summary>
        public void Drag(GizmoHandle handle = GizmoHandle.X)
        {
            var camera = CameraOfView();
            Vector3 center = _controller.Gizmo.PivotPosition;
            // In world units, the size of the drags of these tests at this distance.
            float unit = Vector3.Distance(_camera.Position, center) / 25f;
            MoveTo(GizmoHandlePoints.On(_controller.Gizmo, in camera, handle));
            Assert.True(_controller.IsHoveringHandle);
            _isLeftDown = true;
            Frame();

            Vector2 step = _mode == GizmoMode.Rotate
                ? new Vector2(80f, 0f)
                : Project(center + Vector3.UnitX * unit * 2f) - Project(center);
            // Far enough to pass a step of the snap.
            MoveTo(_pointer + step * (_snap ? 6f : 1f));
        }

        public void Release()
        {
            _isLeftDown = false;
            Frame();
        }

        private void PressKey(Microsoft.Xna.Framework.Input.Keys key)
        {
            Keys = [key];
            Frame();
            Keys = [];
            Frame();
        }

        private GizmoCamera CameraOfView()
            => new(_camera.ViewMatrix, _camera.ProjectionMatrix, new Microsoft.Xna.Framework.Graphics.Viewport(0, 0, Width, Height));

        private Vector2 Project(Vector3 world)
        {
            var projected = new Microsoft.Xna.Framework.Graphics.Viewport(0, 0, Width, Height)
                .Project(world, _camera.ProjectionMatrix, _camera.ViewMatrix, Matrix.Identity);
            return new Vector2(projected.X, projected.Y);
        }

        private void MoveTo(Vector2 pointer)
        {
            Vector2 start = _pointer;
            for (int frame = 1; frame <= _framesPerMove; frame++)
            {
                _pointer = Vector2.Lerp(start, pointer, frame / (float)_framesPerMove);
                Frame();
            }
        }

        public void Frame()
        {
            var mouse = new MouseState(
                (int)MathF.Round(_pointer.X), (int)MathF.Round(_pointer.Y), 0,
                _isLeftDown ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released,
                ButtonState.Released, ButtonState.Released);
            var input = new ViewInputContext(
                ViewId.Empty, 0, new KeyboardState(Keys), mouse, new Rectangle(0, 0, Width, Height), mouse.Position, mouse.Position, 0, 0,
                InputRoutingState.Empty);

            _controller.ReadHover(mouse, ReceivesInput, _camera, _surface);
            var navigation = _navigation.Update(
                _frameTime, _orbit, _camera, input, ReceivesInput, IsKeyboardFocused, allowFreeCameraMovement: true,
                canHandleKeyboardInput: true, _ => { }, () => { }, _controller.IsHoveringHandle);
            _controller.Update(_frameTime, input, ReceivesInput, IsKeyboardFocused, _camera, _surface, _world, navigation);
            _controller.Synchronize(_camera, _surface, _world);
        }

        public void Dispose()
        {
            _controller.Dispose();
            History.Remove(HistoryContext);
            _surface.Dispose();
        }

        private static TransformComponent Root(Vector3 position, Quaternion orientation, Vector3 scale)
            => new() { LocalPosition = position, LocalOrientation = orientation, LocalScale = scale };

        private static void SetField(Type type, object target, string name, object value)
            => type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, value);
    }
}
