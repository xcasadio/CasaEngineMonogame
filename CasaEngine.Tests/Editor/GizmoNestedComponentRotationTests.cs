using CasaEngine.Framework.Application.Components.DebugTools;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using TestSceneComponent = CasaEngine.Tests.Animation.BoneAttachmentTestRig.TestSceneComponent;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// ADR-0358 seen from the editor gizmo: the gizmo reads <c>Forward</c> and <c>Up</c> and writes <c>Orientation</c> through
/// <see cref="GizmoTransformableAdapter"/>, and its undo writes back the world values it captured
/// (<c>EditorViewportGizmoController.ApplySnapshots</c>). Under a turned parent, a gizmo rotation turns the component by
/// the gizmo delta in world space, and undoing it gives back the local orientation.
/// </summary>
public class GizmoNestedComponentRotationTests
{
    private const float Tolerance = 1e-5f;

    private static readonly Quaternion ParentTurn =
        Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2) * Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.6f));

    private static readonly Quaternion ChildTilt = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.35f);

    public static TheoryData<string> Placements => new() { "NestedComponent", "ChildEntityRoot" };

    [Theory]
    [MemberData(nameof(Placements))]
    public void AGizmoRotation_TurnsTheComponentByTheDeltaInWorldSpace(string placement)
    {
        var component = Create(placement);
        var adapter = new GizmoTransformableAdapter(component);
        var before = component.WorldMatrixNoScale;
        var delta = Matrix.CreateFromAxisAngle(Vector3.Normalize(new Vector3(0.3f, 1f, -0.2f)), 0.8f);

        RotateAboutObjectCenter(adapter, delta);

        var expected = before * delta;
        var after = component.WorldMatrixNoScale;
        foreach (var axis in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            AssertNear(Vector3.TransformNormal(axis, expected), Vector3.TransformNormal(axis, after));
        }

        // Rotating about the object centre keeps it in place.
        AssertNear(before.Translation, after.Translation);
    }

    [Theory]
    [MemberData(nameof(Placements))]
    public void UndoingAGizmoRotation_GivesBackTheLocalOrientation(string placement)
    {
        var component = Create(placement);
        var adapter = new GizmoTransformableAdapter(component);
        var localBefore = component.LocalOrientation;
        var position = adapter.Position;
        var orientation = adapter.Orientation;
        var scale = adapter.Scale;

        RotateAboutObjectCenter(adapter, Matrix.CreateFromAxisAngle(Vector3.Up, 1.1f));
        // Same order as EditorViewportGizmoController.ApplySnapshots.
        adapter.Position = position;
        adapter.Orientation = orientation;
        adapter.Scale = scale;

        var restored = component.LocalOrientation;
        if (Quaternion.Dot(localBefore, restored) < 0f)
        {
            restored = -restored;
        }

        Assert.True((localBefore - restored).Length() <= Tolerance, $"expected {localBefore}, got {component.LocalOrientation}");
    }

    /// <summary>The rotation step of <c>Gizmo.RotationHelper</c> (GizmoTool/Gizmo.cs) with the object centre as pivot.</summary>
    private static void RotateAboutObjectCenter(GizmoTransformableAdapter entity, Matrix delta)
    {
        var pivot = entity.Position;
        var localRot = Matrix.Identity;
        localRot.Forward = entity.Forward;
        localRot.Up = entity.Up;
        localRot.Right = Vector3.Cross(entity.Forward, entity.Up);
        localRot.Right.Normalize();
        localRot.Translation = entity.Position - pivot;

        var newRot = localRot * delta;

        entity.Orientation = Quaternion.CreateFromRotationMatrix(newRot);
        entity.Position = newRot.Translation + pivot;
    }

    private static SceneComponent Create(string placement)
    {
        if (placement == "NestedComponent")
        {
            var parent = new TestSceneComponent { LocalOrientation = ParentTurn, LocalPosition = new Vector3(2f, 0f, -1f) };
            var child = new TestSceneComponent { LocalOrientation = ChildTilt, LocalPosition = new Vector3(0f, 1f, 0f) };
            parent.AddChildComponent(child);
            _ = new Entity { Name = "Holder", RootComponent = parent };
            return child;
        }

        var parentEntity = new Entity { Name = "Parent", RootComponent = new TestSceneComponent { LocalOrientation = ParentTurn } };
        var childRoot = new TestSceneComponent { LocalOrientation = ChildTilt };
        var childEntity = new Entity { Name = "Child", RootComponent = childRoot };
        parentEntity.AddChild(childEntity);
        return childRoot;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) <= Tolerance, $"expected {expected}, got {actual}");
}
