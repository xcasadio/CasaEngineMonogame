#nullable enable
using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application.Components.DebugTools;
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
        Set(Gizmo, "_selection", new List<ITransformable>());
        Set(Gizmo, "_axisColors", new Color[3]);
        Set(Gizmo, "_translationLineVertices", new VertexPositionColor[18]);
        Set(Gizmo, "_selectionBoxVertices", new List<VertexPositionColor>());
        Set(Gizmo, "_modelLocalSpace", new[] { Matrix.Identity, Matrix.Identity, Matrix.Identity });
        Gizmo.Enabled = true;
        Gizmo.SceneWorld = Matrix.Identity;
        Gizmo.ActiveViewport = new Viewport(0, 0, 800, 600);
        Gizmo.UpdateCameraProperties(
            Matrix.CreateLookAt(new Vector3(0, 0, 50), Vector3.Zero, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(1f, 800f / 600f, 0.1f, 10000f),
            new Vector3(0, 0, 50));

        Set(Component, "<Gizmo>k__BackingField", Gizmo);
        SetNew(Component, "_selectionAdapters");
        Wire(nameof(Gizmo.SelectionChanged), "OnGizmoSelectionChanged");

        Set(Controller, "_gizmo", Component);
        Component.SelectionChanged += (EventHandler<List<ITransformableObject>>)Delegate.CreateDelegate(
            typeof(EventHandler<List<ITransformableObject>>),
            Controller,
            typeof(EditorViewportGizmoController).GetMethod("OnGizmoSelectionChanged", All)!);
        Component.SelectionWorld = world;

        Set(Panel, "_gizmoController", Controller);
        Set(Panel, "_renderWorldOverride", world);
        Controller.SelectedEntityChanged += entity => Call(Panel, "OnGizmoSelectedEntityChanged", entity);
        Panel.SelectedEntityChanged += entity => Announced.Add(entity);
        Call(Panel, "AttachWorld", world);
        Controller.SetSelectedTransformable(null, world);
    }

    public World World { get; }
    public WorldViewportPanel Panel { get; } = Raw<WorldViewportPanel>();
    public EditorViewportGizmoController Controller { get; } = new(null!);
    private TransformGizmoComponent Component { get; } = Raw<TransformGizmoComponent>();
    private Gizmo Gizmo { get; } = Raw<Gizmo>();

    /// <summary>What the panel told the editor, in order.</summary>
    public List<Entity?> Announced { get; } = [];

    /// <summary>The objects selected in the viewport, in order.</summary>
    public IReadOnlyList<ITransformableObject> Selection => Controller.Selection;

    /// <summary>Puts the pointer on a handle of the gizmo, or off every handle, without a graphics device to draw them.</summary>
    public void HoverGizmoHandle(bool hovered) => Gizmo.ActiveAxis = hovered ? GizmoAxis.X : GizmoAxis.None;

    /// <summary>What the gizmo holds of each object it works on.</summary>
    public IDictionary GizmoAdapters => (IDictionary)Get(Component, "_selectionAdapters")!;

    /// <summary>One more object in the selection, as a Ctrl+click adds it.</summary>
    public void AddToSelection(ITransformableObject item) => Component.AddToSelection(item);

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

    private static void SetNew(object target, string field)
    {
        var info = target.GetType().GetField(field, All)!;
        info.SetValue(target, Activator.CreateInstance(info.FieldType));
    }

    private static T Raw<T>() where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private void Wire(string eventName, string method)
    {
        var gizmoEvent = typeof(Gizmo).GetEvent(eventName)!;
        gizmoEvent.AddEventHandler(Gizmo, Delegate.CreateDelegate(
            gizmoEvent.EventHandlerType!, Component, typeof(TransformGizmoComponent).GetMethod(method, All)!));
    }
}
