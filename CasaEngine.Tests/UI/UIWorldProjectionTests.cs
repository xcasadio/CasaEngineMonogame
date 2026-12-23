using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>The position on the desktop of a view of a world point seen by a camera (ADR-0392), on known matrices.</summary>
public class UIWorldProjectionTests
{
    private const float Tolerance = 1e-3f;
    private static readonly Rectangle Bounds = new(0, 0, 200, 100);

    [Fact]
    public void APointOnTheAxis_IsAtTheCentreOfTheDesktop()
    {
        PerspectiveCameraComponent camera = CreateCamera();

        Assert.True(UIWorldProjection.TryProject(camera, Bounds, new Vector3(0f, 0f, -10f), out Vector2 position));

        AssertNear(new Vector2(100f, 50f), position);
    }

    [Fact]
    public void TheDesktopOrigin_IsAdded()
    {
        PerspectiveCameraComponent camera = CreateCamera();

        Assert.True(UIWorldProjection.TryProject(camera, new Rectangle(10, 20, 200, 100), new Vector3(0f, 0f, -10f), out Vector2 position));

        AssertNear(new Vector2(110f, 70f), position);
    }

    [Fact]
    public void APictureOffset_MovesThePositionLikeThePicture()
    {
        PerspectiveCameraComponent camera = CreateCamera();
        camera.PictureOffset = new Vector2(0.25f, 0.1f);

        Assert.True(UIWorldProjection.TryProject(camera, Bounds, new Vector3(0f, 0f, -10f), out Vector2 position));

        // PictureOffset: a point drawn at p is drawn at p + (X * width, Y * height).
        AssertNear(new Vector2(100f + 0.25f * 200f, 50f + 0.1f * 100f), position);
    }

    [Fact]
    public void APointUpAndRight_IsAboveAndRightOfTheCentre()
    {
        PerspectiveCameraComponent camera = CreateCamera();

        // Field of view of 90 degrees and an aspect of 2: at a depth of 10, the half height is 10 and the half width 20.
        Assert.True(UIWorldProjection.TryProject(camera, Bounds, new Vector3(10f, 5f, -10f), out Vector2 position));

        AssertNear(new Vector2(150f, 25f), position);
    }

    [Fact]
    public void TheMatrices_GiveWhatViewportProjectGivesOnTheDesktop()
    {
        PerspectiveCameraComponent camera = CreateCamera();
        camera.PictureOffset = new Vector2(-0.1f, 0.2f);
        Matrix view = camera.ViewMatrix;
        Matrix projection = camera.ProjectionMatrix;
        var point = new Vector3(3f, -2f, -7f);
        var viewport = new Viewport(Bounds.X, Bounds.Y, Bounds.Width, Bounds.Height, 0f, 1f);

        Vector3 expected = viewport.Project(point, projection, view, Matrix.Identity);
        Assert.True(UIWorldProjection.TryProject(in view, in projection, Bounds, point, out Vector2 position));

        AssertNear(new Vector2(expected.X, expected.Y), position);
    }

    [Fact]
    public void APointBehindTheCamera_HasNoPosition()
    {
        PerspectiveCameraComponent camera = CreateCamera();

        Assert.False(UIWorldProjection.TryProject(camera, Bounds, new Vector3(0f, 0f, 10f), out Vector2 position));
        Assert.Equal(Vector2.Zero, position);
    }

    [Fact]
    public void APointOutsideTheNearAndFarPlanes_HasNoPosition()
    {
        PerspectiveCameraComponent camera = CreateCamera();

        Assert.False(UIWorldProjection.TryProject(camera, Bounds, new Vector3(0f, 0f, -0.5f), out _));
        Assert.False(UIWorldProjection.TryProject(camera, Bounds, new Vector3(0f, 0f, -200f), out _));
    }

    [Fact]
    public void AProjectionEveryFrame_AllocatesNothing()
    {
        PerspectiveCameraComponent camera = CreateCamera();
        _ = UIWorldProjection.TryProject(camera, Bounds, new Vector3(0f, 0f, -10f), out _);

        long before = GC.GetAllocatedBytesForCurrentThread();
        float sum = 0f;
        for (int i = 0; i < 100; i++)
        {
            if (UIWorldProjection.TryProject(camera, Bounds, new Vector3(i * 0.01f, 0f, -10f), out Vector2 position))
            {
                sum += position.X;
            }
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(sum > 0f);
        Assert.Equal(0, allocated);
    }

    private static PerspectiveCameraComponent CreateCamera()
    {
        var camera = new PerspectiveCameraComponent();
        camera.FieldOfView = MathHelper.PiOver2;
        camera.OnScreenResized(200, 100);
        camera.FarPlane = 100f;
        camera.NearPlane = 1f;
        return camera;
    }

    private static void AssertNear(Vector2 expected, Vector2 actual)
    {
        Assert.True(Vector2.Distance(expected, actual) <= Tolerance, $"expected {expected}, got {actual}");
    }
}
