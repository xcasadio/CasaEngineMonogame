#nullable enable
using System;
using CasaEngine.Editor.Runtime.TransformGizmos;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Gizmo = CasaEngine.Editor.Runtime.TransformGizmos.TransformGizmo;

namespace CasaEngine.Tests.Editor.TransformGizmo;

/// <summary>A turn under a mirrored parent follows the hand on the object as drawn (D2, G14). No graphics device.</summary>
public sealed class GizmoMirroredParentTests
{
    private const float Turn = MathHelper.PiOver4 / 2f;

    private sealed class Node : SceneComponent
    {
        public override EntityComponent Clone() => new Node();
    }

    private static (SceneComponent Parent, SceneComponent Child) Family(Vector3 parentScale, Quaternion parentTurn)
    {
        var parent = new Node { LocalScale = parentScale, LocalOrientation = parentTurn };
        var child = new Node
        {
            LocalPosition = new Vector3(0.5f, 0f, 0f),
            LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.4f, 0.3f, 0.2f),
        };
        parent.AddChildComponent(child);
        _ = new Entity { Name = "Family", RootComponent = parent };
        return (parent, child);
    }

    private static Matrix Linear(SceneComponent component)
    {
        Matrix world = component.WorldMatrixWithScale;
        world.Translation = Vector3.Zero;
        return world;
    }

    // Turns the component with the ring of Z seen from the front, and gives the gesture.
    private static (Gizmo Gizmo, GizmoCamera Camera, Vector2 Press) Press(SceneComponent component)
    {
        var gizmo = new Gizmo { Mode = GizmoMode.Rotate, Pivot = PivotType.ObjectCenter };
        gizmo.Add(component);
        var camera = new GizmoCamera(
            Matrix.CreateLookAt(component.Position + new Vector3(0f, 0f, 20f), component.Position, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 16f / 9f, 0.1f, 1000f),
            new Viewport(0, 0, 1920, 1080));
        var layout = new GizmoLayout();
        gizmo.Build(layout, in camera);
        Vector2 press = Ring(camera, component.Position, layout.AxisLength, MathHelper.PiOver4);
        Assert.True(gizmo.TryBeginGesture(in camera, press));
        Assert.Equal(GizmoHandle.Z, gizmo.Gesture!.Handle);
        gizmo.UpdateGesture(in camera, Ring(camera, component.Position, layout.AxisLength, MathHelper.PiOver4 + Turn), false);
        return (gizmo, camera, press);
    }

    private static Vector2 Ring(GizmoCamera camera, Vector3 centre, float radius, float angle)
    {
        Assert.True(camera.TryProject(centre + new Vector3(MathF.Cos(angle), MathF.Sin(angle), 0f) * radius, out Vector2 pixel));
        return pixel;
    }

    private static void AssertDrawnTurned(SceneComponent component, Matrix before)
        => AssertClose(before * Matrix.CreateFromAxisAngle(Vector3.UnitZ, Turn), Linear(component));

    private static void AssertClose(Matrix expected, Matrix actual)
    {
        for (int element = 0; element < 16; element++)
        {
            Assert.Equal(expected[element], actual[element], 3);
        }
    }

    [Theory]
    [InlineData(-1f, 1f, 1f)]
    [InlineData(1f, -1f, 1f)]
    [InlineData(-2f, -2f, -2f)]
    public void UnderAMirror_TheDrawnObjectTurnsTheWayOfTheHand_AndComesBackExactly(float x, float y, float z)
    {
        var (_, child) = Family(new Vector3(x, y, z), Quaternion.CreateFromYawPitchRoll(0.7f, 0.2f, -0.3f));
        Quaternion local = child.LocalOrientation;
        Matrix before = Linear(child);

        var (gizmo, camera, press) = Press(child);

        AssertDrawnTurned(child, before);
        gizmo.UpdateGesture(in camera, press, false);
        Assert.Equal(local, child.LocalOrientation);
    }

    [Theory]
    [InlineData(-1f, 1f, 1f, GizmoMode.Translate)]
    [InlineData(1f, -1f, 1f, GizmoMode.Rotate)]
    [InlineData(1f, 1f, -1f, GizmoMode.NonUniformScale)]
    [InlineData(-2f, -2f, -2f, GizmoMode.NonUniformScale)]
    public void UnderAMirror_TheAxesOfTheGizmoLieAlongThoseOfTheDrawnObject(float x, float y, float z, GizmoMode mode)
    {
        var (_, child) = Family(new Vector3(x, y, z), Quaternion.CreateFromYawPitchRoll(0.7f, 0.2f, -0.3f));
        var gizmo = new Gizmo { Mode = mode, Space = TransformSpace.Local };
        gizmo.Add(child);

        Matrix axes = Matrix.CreateFromQuaternion(gizmo.Axes);

        // An axis and its opposite are the same line: three mirrored axes make no rotation, one of them is turned over.
        Matrix drawn = Linear(child);
        Assert.Equal(1f, MathF.Abs(Vector3.Dot(axes.Right, Vector3.Normalize(drawn.Right))), 3);
        Assert.Equal(1f, MathF.Abs(Vector3.Dot(axes.Up, Vector3.Normalize(drawn.Up))), 3);
        Assert.Equal(1f, MathF.Abs(Vector3.Dot(axes.Backward, Vector3.Normalize(drawn.Backward))), 3);
    }

    [Fact]
    public void UnderAMirror_AnUnturnedObjectKeepsTheAxesOfTheWorld()
    {
        var parent = new Node { LocalScale = new Vector3(1f, -1f, 1f) };
        var child = new Node();
        parent.AddChildComponent(child);
        _ = new Entity { Name = "Family", RootComponent = parent };
        var gizmo = new Gizmo { Mode = GizmoMode.Translate, Space = TransformSpace.Local };
        gizmo.Add(child);

        Assert.True(MathF.Abs(gizmo.Axes.W) > 1f - 1e-5f);
    }

    [Fact]
    public void UnderTwoMirrorsThatCancel_TheOrientationIsWrittenAsBefore()
    {
        var (parent, child) = Family(new Vector3(-1f, -1f, 1f), Quaternion.Identity);
        Matrix before = Linear(child);

        Press(child);

        AssertDrawnTurned(child, before);
        Assert.Equal(new Vector3(-1f, -1f, 1f), parent.LocalScale);
    }

    [Fact]
    public void UnderAPlainParent_TheObjectTurnsAsBefore()
    {
        var (_, child) = Family(Vector3.One * 2f, Quaternion.CreateFromYawPitchRoll(0.7f, 0.2f, -0.3f));
        var (_, twin) = Family(Vector3.One * 2f, Quaternion.CreateFromYawPitchRoll(0.7f, 0.2f, -0.3f));
        Quaternion expected = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, Turn) * twin.Orientation;
        twin.Orientation = expected;
        Matrix before = Linear(child);

        Press(child);

        AssertDrawnTurned(child, before);
        Assert.True(MathF.Abs(Quaternion.Dot(twin.LocalOrientation, child.LocalOrientation)) > 1f - 1e-5f);
    }

    [Fact]
    public void AnAttachmentToABoneUnderAMirror_TurnsTheWayOfTheHand()
    {
        var mesh = new SkinnedMeshComponent
        {
            SkinnedMesh = BoneAttachmentTestRig.CreateSkinnedMesh(),
            LocalPosition = new Vector3(0f, 0f, -4f),
            LocalScale = new Vector3(-1f, 1f, 1f),
        };
        var attachment = new BoneAttachmentComponent { BoneName = BoneAttachmentTestRig.HandBone };
        mesh.AddChildComponent(attachment);
        _ = new Entity { Name = "Actor", RootComponent = mesh };
        Assert.True(mesh.PlayAnimation(BoneAttachmentTestRig.ClipName, false));
        mesh.Update(0.5f);
        Matrix before = Linear(attachment);

        Press(attachment);

        AssertDrawnTurned(attachment, before);
    }
}
