using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The frustum of the selected camera in the editor viewport (docs/tasks/editor-camera-gizmo-tasks.md, P3).</summary>
public class EditorCameraFrustumTests
{
    private const float Tolerance = 1e-4f;

    [Fact]
    public void Frustum_OfACameraAtTheOriginLookingDownMinusZ_HasTheExpectedCorners()
    {
        PerspectiveCameraComponent camera = CreateCamera(MathHelper.PiOver2, 100, 100, 1.0f, 10.0f);
        var corners = new Vector3[EditorCameraFrustum.CornerCount];

        EditorCameraFrustumShape shape = EditorCameraFrustum.Compute(camera, corners);

        Assert.Equal(EditorCameraFrustumShape.Full, shape);
        for (int index = 0; index < 4; index++)
        {
            AssertNear(1.0f, MathF.Abs(corners[index].X));
            AssertNear(1.0f, MathF.Abs(corners[index].Y));
            AssertNear(-1.0f, corners[index].Z);
            AssertNear(10.0f, MathF.Abs(corners[index + 4].X));
            AssertNear(10.0f, MathF.Abs(corners[index + 4].Y));
            AssertNear(-10.0f, corners[index + 4].Z);
            // Corner i of the far plane lies on the edge that starts at corner i of the near plane.
            AssertNear(corners[index].X * 10.0f, corners[index + 4].X);
            AssertNear(corners[index].Y * 10.0f, corners[index + 4].Y);
        }

        AssertDistinctCorners(corners, 0, 4);
        AssertDistinctCorners(corners, 4, 4);
    }

    [Fact]
    public void Frustum_FollowsTheAspectRatioOfTheViewport()
    {
        PerspectiveCameraComponent camera = CreateCamera(MathHelper.PiOver2, 200, 100, 1.0f, 10.0f);
        var corners = new Vector3[EditorCameraFrustum.CornerCount];

        Assert.Equal(EditorCameraFrustumShape.Full, EditorCameraFrustum.Compute(camera, corners));

        AssertNear(2.0f, MathF.Abs(corners[0].X));
        AssertNear(1.0f, MathF.Abs(corners[0].Y));
        AssertNear(20.0f, MathF.Abs(corners[4].X));
        AssertNear(10.0f, MathF.Abs(corners[4].Y));
    }

    [Fact]
    public void Frustum_FollowsThePoseOfTheCamera()
    {
        PerspectiveCameraComponent camera = CreateCamera(MathHelper.PiOver2, 100, 100, 1.0f, 10.0f);
        camera.LocalPosition = new Vector3(5.0f, 0.0f, 0.0f);
        var corners = new Vector3[EditorCameraFrustum.CornerCount];

        Assert.Equal(EditorCameraFrustumShape.Full, EditorCameraFrustum.Compute(camera, corners));

        for (int index = 0; index < 4; index++)
        {
            AssertNear(-1.0f, corners[index].Z);
            AssertNear(-10.0f, corners[index + 4].Z);
        }

        float meanNearX = (corners[0].X + corners[1].X + corners[2].X + corners[3].X) * 0.25f;
        AssertNear(5.0f, meanNearX);
    }

    [Fact]
    public void Frustum_WithAPictureOffset_ShiftsTheCornersLikeTheProjection()
    {
        PerspectiveCameraComponent camera = CreateCamera(MathHelper.PiOver2, 100, 100, 1.0f, 10.0f);
        camera.PictureOffset = new Vector2(0.25f, -0.1f);
        var corners = new Vector3[EditorCameraFrustum.CornerCount];

        Assert.Equal(EditorCameraFrustumShape.Full, EditorCameraFrustum.Compute(camera, corners));

        // Each corner projects to the corner of the NDC cube it came from, through the projection of the camera itself.
        Matrix viewProjection = camera.ViewMatrix * camera.ProjectionMatrix;
        Vector2[] expected = [new(-1.0f, -1.0f), new(1.0f, -1.0f), new(1.0f, 1.0f), new(-1.0f, 1.0f)];
        for (int index = 0; index < 4; index++)
        {
            AssertProjectsTo(viewProjection, corners[index], expected[index], 0.0f);
            AssertProjectsTo(viewProjection, corners[index + 4], expected[index], 1.0f);
        }

        // The offset moves the window: the near plane is not centered on the axis any more.
        float meanNearX = (corners[0].X + corners[1].X + corners[2].X + corners[3].X) * 0.25f;
        Assert.True(MathF.Abs(meanNearX) > 0.1f);
    }

    [Fact]
    public void Frustum_WithAnInfiniteFarPlane_GivesFourEdgesOfOneThousandUnitsWithoutAFarPlane()
    {
        PerspectiveCameraComponent camera = CreateCamera(MathHelper.PiOver2, 100, 100, 1.0f, 10.0f);
        camera.FarPlane = float.PositiveInfinity;
        var corners = new Vector3[EditorCameraFrustum.CornerCount];

        EditorCameraFrustumShape shape = EditorCameraFrustum.Compute(camera, corners);

        Assert.Equal(EditorCameraFrustumShape.OpenEnded, shape);
        for (int index = 0; index < 4; index++)
        {
            AssertNear(1.0f, MathF.Abs(corners[index].X));
            AssertNear(1.0f, MathF.Abs(corners[index].Y));
            AssertNear(-1.0f, corners[index].Z);
            AssertNear(1000.0f, Vector3.Distance(corners[index], corners[index + 4]));
            Assert.True(float.IsFinite(corners[index + 4].X) && float.IsFinite(corners[index + 4].Y) && float.IsFinite(corners[index + 4].Z));
            // The edge goes along the ray from the eye through the corner of the near plane.
            Vector3 along = Vector3.Normalize(corners[index + 4] - corners[index]);
            Vector3 ray = Vector3.Normalize(corners[index]);
            AssertNear(1.0f, Vector3.Dot(along, ray));
        }
    }

    [Fact]
    public void Frustum_WithAnInfiniteFarPlaneAndAPictureOffset_KeepsTheNearPlaneOfAFiniteCamera()
    {
        PerspectiveCameraComponent finite = CreateCamera(MathHelper.PiOver2, 160, 90, 2.0f, 50.0f);
        finite.PictureOffset = new Vector2(0.1f, 0.2f);
        PerspectiveCameraComponent infinite = CreateCamera(MathHelper.PiOver2, 160, 90, 2.0f, 50.0f);
        infinite.PictureOffset = new Vector2(0.1f, 0.2f);
        infinite.FarPlane = float.PositiveInfinity;
        var finiteCorners = new Vector3[EditorCameraFrustum.CornerCount];
        var infiniteCorners = new Vector3[EditorCameraFrustum.CornerCount];

        Assert.Equal(EditorCameraFrustumShape.Full, EditorCameraFrustum.Compute(finite, finiteCorners));
        Assert.Equal(EditorCameraFrustumShape.OpenEnded, EditorCameraFrustum.Compute(infinite, infiniteCorners));

        for (int index = 0; index < 4; index++)
        {
            AssertNear(finiteCorners[index].X, infiniteCorners[index].X);
            AssertNear(finiteCorners[index].Y, infiniteCorners[index].Y);
            AssertNear(finiteCorners[index].Z, infiniteCorners[index].Z);
        }
    }

    [Fact]
    public void Frustum_WithAnInfiniteFarPlaneAndAComponentThatShiftsThePicture_ReadsTheShownOffset()
    {
        PerspectiveCameraComponent authored = CreateCamera(MathHelper.PiOver2, 160, 90, 2.0f, float.PositiveInfinity);
        authored.PictureOffset = new Vector2(0.35f, -0.1f);
        PerspectiveCameraComponent shifted = CreateCamera(MathHelper.PiOver2, 160, 90, 2.0f, float.PositiveInfinity);
        shifted.PictureOffset = new Vector2(0.1f, 0.0f);
        var entity = new Entity { RootComponent = shifted };
        entity.AddComponent(new PictureShift(new Vector2(0.25f, -0.1f)));
        var expected = new Vector3[EditorCameraFrustum.CornerCount];
        var corners = new Vector3[EditorCameraFrustum.CornerCount];

        Assert.Equal(EditorCameraFrustumShape.OpenEnded, EditorCameraFrustum.Compute(authored, expected));
        Assert.Equal(EditorCameraFrustumShape.OpenEnded, EditorCameraFrustum.Compute(shifted, corners));

        for (int index = 0; index < EditorCameraFrustum.CornerCount; index++)
        {
            AssertNear(expected[index].X, corners[index].X);
            AssertNear(expected[index].Y, corners[index].Y);
            AssertNear(expected[index].Z, corners[index].Z);
        }
    }

    [Fact]
    public void PictureBounds_AreAtTheDepthOfTheFollowedPoint_WhereTheWindowStops()
    {
        PerspectiveCameraComponent camera = CreateCamera(MathHelper.PiOver2, 160, 90, 1.0f, 50.0f);
        camera.LocalPosition = new Vector3(3.0f, 2.0f, 1.0f);
        camera.LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.3f, -0.4f, 0.0f);
        Matrix pose = Matrix.Invert(camera.ViewMatrix);
        var hero = new Entity { RootComponent = new TransformComponent { LocalPosition = Vector3.Transform(new Vector3(-90.0f, -1.0f, -10.0f), pose) } };
        var follow = new PictureFollowCameraComponent
        {
            Target = hero,
            TargetOffset = Vector3.Transform(Vector3.Up, camera.LocalOrientation),
            HasBounds = true,
            BoundsMin = new Vector2(-1.5f, -0.75f),
            BoundsMax = new Vector2(2.0f, 1.0f),
        };
        var entity = new Entity { RootComponent = camera };
        entity.AddComponent(follow);
        var corners = new Vector3[EditorCameraFrustum.CornerCount];

        Assert.True(EditorCameraFrustum.TryComputePictureBounds(camera, corners));

        // A height of the picture is twice the depth for a quarter turn.
        Vector3[] expected = [new(-30.0f, 15.0f, -10.0f), new(40.0f, 15.0f, -10.0f), new(40.0f, -20.0f, -10.0f), new(-30.0f, -20.0f, -10.0f)];
        for (int index = 0; index < 4; index++)
        {
            Assert.True(Vector3.Distance(expected[index], Vector3.Transform(corners[index], camera.ViewMatrix)) < 1e-3f);
        }

        // The target is far left of the bounds: the left edge of the window is on their left edge.
        Vector4 left = Vector4.Transform(new Vector4(corners[0], 1.0f), camera.ViewMatrix * camera.ProjectionMatrix);
        AssertNear(-1.0f, left.X / left.W);

        follow.HasBounds = false;
        Assert.False(EditorCameraFrustum.TryComputePictureBounds(camera, corners));
        Assert.False(EditorCameraFrustum.TryComputePictureBounds(CreateCamera(1.0f, 160, 90, 1.0f, 50.0f), corners));
    }

    [Fact]
    public void PictureBounds_WithoutATarget_AreOnTheFarPlane()
    {
        PerspectiveCameraComponent camera = CreateCamera(MathHelper.PiOver2, 160, 90, 1.0f, 50.0f);
        var entity = new Entity { RootComponent = camera };
        entity.AddComponent(new PictureFollowCameraComponent { HasBounds = true });
        var corners = new Vector3[EditorCameraFrustum.CornerCount];

        Assert.True(EditorCameraFrustum.TryComputePictureBounds(camera, corners));
        Assert.True(Vector3.Distance(new Vector3(-200.0f, 50.0f, -50.0f), corners[0]) < 1e-2f, $"{corners[0]}");

        camera.FarPlane = float.PositiveInfinity;
        Assert.True(EditorCameraFrustum.TryComputePictureBounds(camera, corners));
        AssertNear(-EditorCameraFrustum.OpenEdgeLength, corners[0].Z);
    }

    private sealed class PictureShift(Vector2 shift) : EntityComponent, IPictureShift
    {
        public override EntityComponent Clone() => new PictureShift(shift);

        Vector2 IPictureShift.ShiftPicture(PerspectiveCameraComponent camera, Vector2 pictureOffset) => pictureOffset + shift;
    }

    [Theory]
    [InlineData(1.0f, 0.5f, 0.0f, 0.0f)]
    [InlineData(2.0f, 1.0f, 0.0f, 0.0f)]
    [InlineData(1.25f, 0.8f, 0.1f, -0.2f)]
    public void Frustum_WithAnInfiniteFarPlaneAndAStretchedPicture_KeepsTheNearPlaneOfAFiniteCamera(
        float scaleX, float scaleY, float offsetX, float offsetY)
    {
        PerspectiveCameraComponent finite = CreateCamera(MathHelper.PiOver2, 160, 90, 2.0f, 50.0f);
        finite.PictureScale = new Vector2(scaleX, scaleY);
        finite.PictureOffset = new Vector2(offsetX, offsetY);
        PerspectiveCameraComponent infinite = CreateCamera(MathHelper.PiOver2, 160, 90, 2.0f, 50.0f);
        infinite.PictureScale = new Vector2(scaleX, scaleY);
        infinite.PictureOffset = new Vector2(offsetX, offsetY);
        infinite.FarPlane = float.PositiveInfinity;
        var finiteCorners = new Vector3[EditorCameraFrustum.CornerCount];
        var infiniteCorners = new Vector3[EditorCameraFrustum.CornerCount];

        Assert.Equal(EditorCameraFrustumShape.Full, EditorCameraFrustum.Compute(finite, finiteCorners));
        Assert.Equal(EditorCameraFrustumShape.OpenEnded, EditorCameraFrustum.Compute(infinite, infiniteCorners));

        //  The near projection of the open-ended shape is the projection of the camera itself at the same near plane.
        for (int index = 0; index < 4; index++)
        {
            AssertNear(finiteCorners[index].X, infiniteCorners[index].X);
            AssertNear(finiteCorners[index].Y, infiniteCorners[index].Y);
            AssertNear(finiteCorners[index].Z, infiniteCorners[index].Z);
        }
    }

    [Fact]
    public void Frustum_OfACameraWithAnEmptyViewport_TakesAnAspectRatioOfOne()
    {
        PerspectiveCameraComponent camera = CreateCamera(MathHelper.PiOver2, 0, 0, 1.0f, 10.0f);
        var corners = new Vector3[EditorCameraFrustum.CornerCount];

        EditorCameraFrustumShape shape = EditorCameraFrustum.Compute(camera, corners);

        Assert.Equal(EditorCameraFrustumShape.OpenEnded, shape);
        for (int index = 0; index < 4; index++)
        {
            AssertNear(1.0f, MathF.Abs(corners[index].X));
            AssertNear(1.0f, MathF.Abs(corners[index].Y));
            AssertNear(-1.0f, corners[index].Z);
            AssertNear(1000.0f, Vector3.Distance(corners[index], corners[index + 4]));
        }
    }

    [Fact]
    public void Frustum_OfACameraWithAWidthButNoHeight_AlsoTakesAnAspectRatioOfOne()
    {
        PerspectiveCameraComponent camera = CreateCamera(MathHelper.PiOver2, 100, 0, 1.0f, 10.0f);
        var corners = new Vector3[EditorCameraFrustum.CornerCount];

        Assert.Equal(EditorCameraFrustumShape.OpenEnded, EditorCameraFrustum.Compute(camera, corners));

        AssertNear(1.0f, MathF.Abs(corners[0].X));
        AssertNear(1.0f, MathF.Abs(corners[0].Y));
    }

    [Fact]
    public void Frustum_OfACameraWithoutADepthRange_IsNotDrawn()
    {
        var camera = new PerspectiveCameraComponent();
        camera.OnScreenResized(100, 100);
        var corners = new Vector3[EditorCameraFrustum.CornerCount];

        Assert.Equal(EditorCameraFrustumShape.None, EditorCameraFrustum.Compute(camera, corners));
    }

    [Fact]
    public void Compute_DoesNotModifyTheCamera()
    {
        PerspectiveCameraComponent camera = CreateCamera((MathHelper.Pi / 3.0f), 200, 100, 1.5f, 40.0f);
        camera.PictureOffset = new Vector2(0.2f, 0.1f);
        camera.LocalPosition = new Vector3(1.0f, 2.0f, 3.0f);
        camera.LocalOrientation = Quaternion.CreateFromYawPitchRoll(0.3f, 0.2f, 0.1f);
        var viewport = camera.Viewport;
        float fieldOfView = camera.FieldOfView;
        Matrix projection = camera.ProjectionMatrix;
        Matrix view = camera.ViewMatrix;
        var corners = new Vector3[EditorCameraFrustum.CornerCount];

        EditorCameraFrustum.Compute(camera, corners);

        Assert.Equal(viewport.Width, camera.Viewport.Width);
        Assert.Equal(viewport.Height, camera.Viewport.Height);
        Assert.Equal(viewport.MinDepth, camera.Viewport.MinDepth);
        Assert.Equal(viewport.MaxDepth, camera.Viewport.MaxDepth);
        Assert.Equal(fieldOfView, camera.FieldOfView);
        Assert.Equal(new Vector2(0.2f, 0.1f), camera.PictureOffset);
        Assert.Equal(new Vector3(1.0f, 2.0f, 3.0f), camera.LocalPosition);
        Assert.Equal(view, camera.ViewMatrix);
        Assert.Equal(projection, camera.ProjectionMatrix);
    }

    [Fact]
    public void Compute_DoesNotAllocate()
    {
        PerspectiveCameraComponent camera = CreateCamera(MathHelper.PiOver2, 100, 100, 1.0f, 10.0f);
        PerspectiveCameraComponent open = CreateCamera(MathHelper.PiOver2, 100, 100, 1.0f, 10.0f);
        open.FarPlane = float.PositiveInfinity;
        var corners = new Vector3[EditorCameraFrustum.CornerCount];
        EditorCameraFrustum.Compute(camera, corners);
        EditorCameraFrustum.Compute(open, corners);

        long before = AllocationWindow.Start();
        for (int index = 0; index < 1000; index++)
        {
            EditorCameraFrustum.Compute(camera, corners);
            EditorCameraFrustum.Compute(open, corners);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
    }

    [Fact]
    public void FrustumRule_FollowsTheIconRule()
    {
        Assert.True(EditorCameraOverlayRules.ShouldDrawSelectedCameraFrustum(true, false));
        Assert.False(EditorCameraOverlayRules.ShouldDrawSelectedCameraFrustum(true, true));
        Assert.False(EditorCameraOverlayRules.ShouldDrawSelectedCameraFrustum(false, false));
    }

    private static PerspectiveCameraComponent CreateCamera(float fieldOfView, int width, int height, float near, float far)
    {
        var camera = new PerspectiveCameraComponent();
        camera.FieldOfView = fieldOfView;
        camera.OnScreenResized(width, height);
        camera.FarPlane = far;
        camera.NearPlane = near;
        return camera;
    }

    private static void AssertNear(float expected, float actual)
    {
        Assert.True(MathF.Abs(expected - actual) <= Tolerance * MathF.Max(1.0f, MathF.Abs(expected)), $"expected {expected}, got {actual}");
    }

    private static void AssertDistinctCorners(Vector3[] corners, int start, int count)
    {
        for (int first = start; first < start + count; first++)
        {
            for (int second = first + 1; second < start + count; second++)
            {
                Assert.True(Vector3.DistanceSquared(corners[first], corners[second]) > 1e-6f);
            }
        }
    }

    private static void AssertProjectsTo(Matrix viewProjection, Vector3 point, Vector2 expectedXy, float expectedDepth)
    {
        Vector4 clip = Vector4.Transform(new Vector4(point, 1.0f), viewProjection);
        AssertNear(expectedXy.X, clip.X / clip.W);
        AssertNear(expectedXy.Y, clip.Y / clip.W);
        AssertNear(expectedDepth, clip.Z / clip.W);
    }
}
