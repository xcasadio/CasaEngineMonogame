using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Application.Components.DebugTools;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using GizmoTools;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The camera position given to the gizmo with a view matrix is the eye of that matrix: under a scaled parent it is not where
/// the camera component is (ADR-0432).
/// </summary>
public sealed class GizmoCameraPositionTests
{
    private static readonly Vector3 Eye = new(10f, 0f, 0f);

    private static Camera2dComponent CreateCamera()
    {
        var camera = new Camera2dComponent { LocalPosition = Eye };
        var parent = new TransformComponent { LocalScale = new Vector3(3f) };
        _ = new Entity { RootComponent = parent };
        parent.AddChildComponent(camera);
        return camera;
    }

    private static (EditorViewportGizmoController Controller, TransformGizmoComponent Component, Gizmo Gizmo) CreateGizmo()
    {
        // The constructors need a graphics device; handing the camera over does not.
        var controller = Uninitialized<EditorViewportGizmoController>();
        var component = Uninitialized<TransformGizmoComponent>();
        var gizmo = Uninitialized<Gizmo>();
        SetField(gizmo, "_selection", new List<ITransformable>());
        SetField(gizmo, "_axisColors", new Color[3]);
        SetField(gizmo, "_translationLineVertices", new Microsoft.Xna.Framework.Graphics.VertexPositionColor[18]);
        SetField(component, "<Gizmo>k__BackingField", gizmo);
        SetField(controller, "_gizmo", component);
        return (controller, component, gizmo);
    }

    [Fact]
    public void TheControllerOfAViewport_GivesTheEyeOfTheViewMatrix()
    {
        var (controller, _, gizmo) = CreateGizmo();

        controller.Update(
            new GameTime(),
            default(ViewInputContext),
            receivesInput: false,
            isKeyboardFocused: false,
            CreateCamera(),
            Uninitialized<RenderTargetSurface>(),
            world: null!);

        AssertEye(gizmo);
    }

    [Fact]
    public void ARefreshedPresentation_GivesTheEyeOfTheViewMatrix()
    {
        var (controller, component, gizmo) = CreateGizmo();
        component.ActiveCamera = CreateCamera();

        typeof(EditorViewportGizmoController).GetMethod("RefreshPresentation", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(controller, null);

        AssertEye(gizmo);
    }

    [Fact]
    public void TheGizmoComponent_GivesTheEyeOfTheViewMatrix()
    {
        var (_, component, gizmo) = CreateGizmo();
        SetField(gizmo, "_selectionPool", new List<ITransformable>());
        component.ActiveCamera = CreateCamera();
        component.IsActiveViewport = true;

        component.Update(new GameTime());

        AssertEye(gizmo);
    }

    private static void AssertEye(Gizmo gizmo)
    {
        var position = (Vector3)Field(gizmo, "_cameraPosition").GetValue(gizmo)!;
        Assert.True(Vector3.Distance(Eye, position) < 1e-3f, $"Expected {Eye}, got {position}.");
    }

    private static T Uninitialized<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static FieldInfo Field(object target, string name)
    {
        FieldInfo? field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        return field;
    }

    private static void SetField(object target, string name, object value) => Field(target, name).SetValue(target, value);
}
