using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The shared law of the models that face the camera, and the size of a view at a distance (ADR-0412).</summary>
public class CameraFacingTests
{
    private const float Tolerance = 1e-5f;

    public static TheoryData<Vector3, Vector3, Vector3> Cameras => new()
    {
        { new Vector3(0f, 2f, 10f), Vector3.Zero, Vector3.Up },
        { new Vector3(-7f, 5f, -3f), new Vector3(1f, 0f, 2f), Vector3.Up },
        { new Vector3(4f, -6f, 1f), new Vector3(0f, 0f, 3f), Vector3.Up },
        { new Vector3(5000f, 40f, -3000f), new Vector3(5010f, 35f, -3020f), Vector3.Up },
        { new Vector3(3f, -8f, 4f), Vector3.Zero, Vector3.UnitZ },
        { new Vector3(0f, 10f, 0f), Vector3.Zero, Vector3.Forward },
    };

    [Theory]
    [MemberData(nameof(Cameras))]
    public void Plane_HasTheAxesOfABillboardParticle(Vector3 eye, Vector3 target, Vector3 up)
    {
        Matrix view = Matrix.CreateLookAt(eye, target, up);

        Quaternion orientation = CameraFacing.PlaneOrientation(view);

        // ParticleRendererComponent draws a quad with these two columns of the view.
        AssertNear(new Vector3(view.M11, view.M21, view.M31), Vector3.Transform(Vector3.UnitX, orientation));
        AssertNear(new Vector3(view.M12, view.M22, view.M32), Vector3.Transform(Vector3.UnitY, orientation));
        AssertNear(Vector3.Normalize(target - eye), Vector3.Transform(Vector3.Forward, orientation));
    }

    [Fact]
    public void Plane_IsTheOrientationTheViewWasBuiltFrom()
    {
        Quaternion camera = Quaternion.CreateFromYawPitchRoll(0.7f, -0.4f, 0.3f);
        Matrix view = Matrix.Invert(Matrix.CreateFromQuaternion(camera) * Matrix.CreateTranslation(3f, 4f, 5f));

        Quaternion orientation = CameraFacing.PlaneOrientation(view);

        Assert.Equal(1f, MathF.Abs(Quaternion.Dot(camera, orientation)), 5);
    }

    [Fact]
    public void Position_TurnsThePlusZSideTowardsTheEye()
    {
        var eye = new Vector3(2f, 3f, 9f);
        var position = new Vector3(-4f, 1f, 0f);
        Matrix view = Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up);

        Quaternion orientation = CameraFacing.PositionOrientation(view, eye, position);

        AssertNear(Vector3.Normalize(eye - position), Vector3.Transform(Vector3.UnitZ, orientation));
        AssertProper(orientation);
        // The up stays in the plane of the direction to the eye and the up of the camera.
        Vector3 cameraUp = new(view.M12, view.M22, view.M32);
        Assert.True(Vector3.Dot(cameraUp, Vector3.Transform(Vector3.UnitY, orientation)) > 0.8f);
        Assert.Equal(0f, Vector3.Dot(cameraUp, Vector3.Transform(Vector3.UnitX, orientation)), 5);
    }

    [Fact]
    public void Position_IsThePlaneWhenTheEyeIsOnTheElement()
    {
        var eye = new Vector3(2f, 3f, 9f);
        Matrix view = Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up);

        Assert.Equal(CameraFacing.PlaneOrientation(view), CameraFacing.PositionOrientation(view, eye, eye));
    }

    [Fact]
    public void Position_IsFiniteWhenTheEyeIsAlongTheUpOfTheCamera()
    {
        Matrix view = Matrix.CreateLookAt(Vector3.Zero, Vector3.Forward, Vector3.Up);

        Quaternion orientation = CameraFacing.PositionOrientation(view, Vector3.Zero, new Vector3(0f, -5f, 0f));

        AssertProper(orientation);
        AssertNear(Vector3.UnitY, Vector3.Transform(Vector3.UnitZ, orientation));
    }

    [Fact]
    public void Yaw_KeepsTheUpOfTheWorld()
    {
        var eye = new Vector3(6f, 12f, 8f);
        Matrix view = Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up);

        Quaternion orientation = CameraFacing.YawOrientation(view, eye, Vector3.Zero, Vector3.Up);

        AssertNear(Vector3.Up, Vector3.Transform(Vector3.UnitY, orientation));
        AssertNear(new Vector3(0.6f, 0f, 0.8f), Vector3.Transform(Vector3.UnitZ, orientation));
    }

    [Fact]
    public void Yaw_TurnsAboutZInAWorldWhoseUpIsZ()
    {
        var eye = new Vector3(6f, 8f, 12f);
        Matrix view = Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.UnitZ);

        Quaternion orientation = CameraFacing.YawOrientation(view, eye, Vector3.Zero, Vector3.UnitZ);

        AssertNear(Vector3.UnitZ, Vector3.Transform(Vector3.UnitY, orientation));
        AssertNear(new Vector3(0.6f, 0.8f, 0f), Vector3.Transform(Vector3.UnitZ, orientation));
    }

    [Theory]
    [InlineData(5f)]
    [InlineData(-5f)]
    public void Yaw_TakesTheHeadingOfTheCameraWhenTheEyeIsRightAbove(float height)
    {
        var eye = new Vector3(0f, height, 0f);

        // Straight down or up, the top of the image towards -Z for the first and +Z for the second: a heading of -Z for both.
        Matrix view = Matrix.CreateLookAt(eye, Vector3.Zero, height > 0f ? Vector3.Forward : Vector3.Backward);
        Quaternion vertical = CameraFacing.YawOrientation(view, eye, Vector3.Zero, Vector3.Up);
        AssertNear(Vector3.UnitZ, Vector3.Transform(Vector3.UnitZ, vertical));
        AssertNear(Vector3.Up, Vector3.Transform(Vector3.UnitY, vertical));

        // Still above the element, but looking along +X.
        view = Matrix.CreateLookAt(eye, eye + new Vector3(1f, 0f, 0f), Vector3.Up);
        Quaternion level = CameraFacing.YawOrientation(view, eye, Vector3.Zero, Vector3.Up);
        AssertNear(-Vector3.UnitX, Vector3.Transform(Vector3.UnitZ, level));
    }

    [Theory]
    [InlineData(4f / 3f, 60f, 5f)]
    [InlineData(21f / 9f, 25f, 0.5f)]
    [InlineData(1f, 100f, 80f)]
    public void ViewSize_CoversTheImageInPerspective(float aspect, float fieldOfView, float distance)
    {
        Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.ToRadians(fieldOfView), aspect, 0.1f, 1000f);

        AssertCorner(projection, distance, CameraFacing.ViewSize(projection, distance));
    }

    [Fact]
    public void ViewSize_CoversTheImageInOrthographic()
    {
        Matrix projection = Matrix.CreateOrthographic(16f, 9f, 0.1f, 1000f);

        Vector2 size = CameraFacing.ViewSize(projection, 30f);

        Assert.Equal(16f, size.X, 4);
        Assert.Equal(9f, size.Y, 4);
        AssertCorner(projection, 30f, size);
    }

    [Fact]
    public void Orientations_AllocateNothing()
    {
        Matrix view = Matrix.CreateLookAt(new Vector3(1f, 2f, 3f), Vector3.Zero, Vector3.Up);
        Matrix projection = Matrix.CreatePerspectiveFieldOfView(1f, 1.5f, 0.1f, 100f);
        Measure(view, projection);

        long before = GC.GetAllocatedBytesForCurrentThread();
        Measure(view, projection);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static float Measure(in Matrix view, in Matrix projection)
    {
        float sum = 0f;
        for (int index = 0; index < 100; index++)
        {
            var position = new Vector3(index, 0f, 1f);
            sum += CameraFacing.PlaneOrientation(view).W
                + CameraFacing.PositionOrientation(view, Vector3.One, position).W
                + CameraFacing.YawOrientation(view, Vector3.One, position, Vector3.Up).W
                + CameraFacing.ViewSize(projection, index).X;
        }

        return sum;
    }

    // The top right corner of a panel of that size, at that distance, is the corner of the image.
    private static void AssertCorner(Matrix projection, float distance, Vector2 size)
    {
        Vector4 clip = Vector4.Transform(new Vector4(size.X * 0.5f, size.Y * 0.5f, -distance, 1f), projection);
        Assert.Equal(1f, clip.X / clip.W, 4);
        Assert.Equal(1f, clip.Y / clip.W, 4);
    }

    private static void AssertProper(Quaternion orientation)
    {
        Assert.Equal(1f, orientation.Length(), 5);
        AssertNear(
            Vector3.Transform(Vector3.UnitZ, orientation),
            Vector3.Cross(Vector3.Transform(Vector3.UnitX, orientation), Vector3.Transform(Vector3.UnitY, orientation)));
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"expected {expected}, got {actual}");
}
