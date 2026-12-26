using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Application.Components.DebugTools;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;
using GizmoTools;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Delete pressed on the very update where a gizmo handle is released: the move is recorded first.</summary>
// The drag is an interactive edit of the shared history, which a suspension by a test that runs at the same time cancels.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GizmoDeleteOnReleaseTests
{
    [Fact]
    public void Update_DeletePressedOnTheReleaseFrame_RecordsTheMoveBeforeTheDeletion()
    {
        // The constructors of the controller, the gizmo component and the gizmo need a graphics device; this path does not.
        var controller = Uninitialized<EditorViewportGizmoController>();
        var component = Uninitialized<TransformGizmoComponent>();
        var gizmo = Uninitialized<Gizmo>();
        SetField(gizmo, "_selection", new List<ITransformable>());
        // Recording the move refreshes the presentation of the gizmo, which colours these.
        SetField(gizmo, "_axisColors", new Color[3]);
        SetField(gizmo, "_translationLineVertices", new VertexPositionColor[18]);
        // The start of the drag casts a ray from the pointer into the space of the axes.
        SetField(gizmo, "_rotationMatrix", Matrix.Identity);
        SetField(gizmo, "_view", Matrix.Identity);
        SetField(gizmo, "_projection", Matrix.Identity);
        gizmo.ActiveViewport = new Viewport(0, 0, 640, 480);
        SetField(component, "_selectionAdapters", new Dictionary<ITransformableObject, GizmoTransformableAdapter>());
        SetField(component, "<Gizmo>k__BackingField", gizmo);
        SetField(controller, "_gizmo", component);
        controller.AllowDeleteSelection = true;
        var context = new EditorHistoryContext(EditorHistoryContextKind.World, "delete-on-release");
        controller.HistoryContext = context;

        var entity = new Entity { Name = "moved" };
        var root = new Camera2dComponent();
        entity.RootComponent = root;

        var adapter = new GizmoTransformableAdapter(root);
        ((Dictionary<ITransformableObject, GizmoTransformableAdapter>)GetField(component, "_selectionAdapters")!).Add(root, adapter);
        ((List<ITransformable>)GetField(gizmo, "_selection")!).Add(adapter);
        gizmo.ActiveAxis = GizmoAxis.X;
        gizmo.DeleteSelectionEvent += (_, _) => Invoke(component, "OnGizmoDeleteSelectionEvent", gizmo, gizmo.Selection);
        component.DeleteSelectionEvent += (_, selection) => Invoke(controller, "OnGizmoDeleteSelectionChanged", component, selection);

        bool? moveRecordedAtDeletion = null;
        controller.DeleteEntitiesRequested += _ =>
        {
            moveRecordedAtDeletion = EditorHistoryService.Current.TryGet(context, out var stack) && stack.CanUndo;
            // The deletion empties the selection, as the editor does.
            ((List<ITransformable>)GetField(gizmo, "_selection")!).Clear();
        };

        // The press that starts the drag, then the move of the drag.
        Invoke(controller, "BeginManipulationIfNeeded", Vector2.Zero);
        root.Position = new Vector3(3.0f, 0.0f, 0.0f);

        // The release frame, with a new press of Delete. Keyboard focus without the pointer keeps Gizmo.Update out.
        SetField(controller, "_previousMouseState", Mouse(ButtonState.Pressed));
        controller.Update(
            new GameTime(),
            default(ViewInputContext) with { KeyboardState = new KeyboardState(Keys.Delete), MouseState = Mouse(ButtonState.Released) },
            receivesInput: false,
            isKeyboardFocused: true,
            new Camera2dComponent(),
            Uninitialized<RenderTargetSurface>(),
            world: null!);

        Assert.True(moveRecordedAtDeletion);
    }

    private static MouseState Mouse(ButtonState left)
        => new(0, 0, 0, left, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);

    private static T Uninitialized<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static FieldInfo Field(object target, string name)
    {
        FieldInfo? field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return field;
    }

    private static object? GetField(object target, string name) => Field(target, name).GetValue(target);

    private static void SetField(object target, string name, object value) => Field(target, name).SetValue(target, value);

    private static void Invoke(object target, string name, params object[] arguments)
    {
        MethodInfo? method = target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        method.Invoke(target, arguments);
    }
}
