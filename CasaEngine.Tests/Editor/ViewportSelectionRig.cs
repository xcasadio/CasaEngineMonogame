#nullable enable
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.World;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The world viewport without a graphics device: the real panel, controller and gizmo component. Only the constructors that
/// need a device are skipped. The camera looks down -Z from (0, 0, 50), and the middle of the view is <see cref="Middle"/>.
/// </summary>
internal sealed class ViewportSelectionRig : IDisposable
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    public static readonly Vector2 Middle = new(400, 300);

    public ViewportSelectionRig(World world)
    {
        World = world;
        Set(Panel, "_gizmoController", Controller);
        Set(Panel, "_renderWorldOverride", world);
        Controller.SelectedEntityChanged += entity => Call(Panel, "OnGizmoSelectedEntityChanged", entity);
        Panel.SelectedEntityChanged += entity => Announced.Add(entity);
        Call(Panel, "AttachWorld", world);
        // Gives the controller the camera and the size of the view, without any input.
        Controller.ReadHover(default, receivesInput: false, Camera, Surface);
        // The clicks of the selection tests are on the objects at the middle, where the handles of a move would be. A turn in
        // a 2D view has one handle, a ring 100 pixels away from the place of the gizmo.
        Controller.ConstrainToXYPlane = true;
        Controller.ActiveMode = GizmoMode.Rotate;
        Controller.SetSelectedTransformable(null, world);
    }

    public World World { get; }
    public WorldViewportPanel Panel { get; } = Raw<WorldViewportPanel>();
    public EditorViewportGizmoController Controller { get; } = new(null!);

    /// <summary>A view of 800 by 600 pixels, seen from z = 50 towards -Z.</summary>
    public CameraComponent Camera { get; } = new FixedCamera();

    public RenderTargetSurface Surface { get; } = NewSurface(800, 600);

    /// <summary>What the panel told the editor, in order.</summary>
    public List<Entity?> Announced { get; } = [];

    /// <summary>The objects selected in the viewport, in order.</summary>
    public IReadOnlyList<ITransformableObject> Selection => Controller.Selection;


    /// <summary>A pixel on the ring of the gizmo, as the selection stands.</summary>
    public Vector2 OnGizmoHandle()
    {
        var view = ViewportClickRig.PickView;
        var camera = new GizmoCamera(view.View, view.Projection, view.Viewport);
        return GizmoHandlePoints.On(Controller.Gizmo, in camera, GizmoHandle.Z);
    }

    /// <summary>One more object in the selection, as a Ctrl+click adds it.</summary>
    public void AddToSelection(ITransformableObject item) => Controller.Gizmo.Add(item);

    /// <summary>The first object as the hierarchy gives it, then the others as Ctrl+click adds them.</summary>
    public void Select(Entity first, params Entity[] others)
    {
        Panel.SetSelectedEntity(first);
        foreach (var other in others)
        {
            AddToSelection(other.RootComponent!);
        }
    }

    public static Entity NewEntity(string name, Vector3 position = default)
    {
        var entity = new Entity { Name = name, RootComponent = new TransformComponent() };
        entity.RootComponent.LocalPosition = position;
        return entity;
    }

    public void Add(Entity entity) => EditorWorldEditingService.AddEntity(World, entity);

    public void Remove(Entity entity) => EditorWorldEditingService.RemoveEntity(World, entity);

    public void Dispose() => Call(Panel, "DetachWorld");

    public static void Set(object target, string field, object? value)
        => target.GetType().GetField(field, All)!.SetValue(target, value);

    public static object? Get(object target, string field)
        => target.GetType().GetField(field, All)!.GetValue(target);

    public static void Call(object target, string method, params object?[] arguments)
        => target.GetType().GetMethod(method, All)!.Invoke(target, arguments);

    private static T Raw<T>() where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    // The camera of the rig: at z = 50, looking down -Z.
    private sealed class FixedCamera : CameraComponent
    {
        public FixedCamera() => LocalPosition = new Vector3(0, 0, 50);

        public override EntityComponent Clone() => throw new NotSupportedException();

        public override void SetPositionAndTarget(Vector3 position, Vector3 target) => throw new NotSupportedException();

        protected override void ComputeViewMatrix()
            => _viewMatrix = Matrix.CreateLookAt(new Vector3(0, 0, 50), Vector3.Zero, Vector3.Up);

        protected override void ComputeProjectionMatrix()
            => _projectionMatrix = Matrix.CreatePerspectiveFieldOfView(1f, 800f / 600f, 0.1f, 10000f);
    }

    // A surface of that size without its render target on a device.
    private static RenderTargetSurface NewSurface(int width, int height)
    {
        var target = Raw<RenderTarget2D>();
        GC.SuppressFinalize(target);
        SetInherited(target, "width", width);
        SetInherited(target, "height", height);
        var surface = Raw<RenderTargetSurface>();
        GC.SuppressFinalize(surface);
        Set(surface, "_renderTarget", target);
        return surface;
    }

    private static void SetInherited(object target, string name, object value)
    {
        for (var type = target.GetType(); type != null; type = type.BaseType)
        {
            if (type.GetField(name, All) is { } field)
            {
                field.SetValue(target, value);
                return;
            }
        }

        throw new MissingFieldException(name);
    }
}
