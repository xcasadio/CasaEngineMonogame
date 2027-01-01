using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>A component of the entity of a perspective camera shifts its picture (ADR-0609 D2), without writing anything on the camera.</summary>
public sealed class PerspectiveCameraPictureShiftTests
{
    private sealed class Shift : EntityComponent, IPictureShift
    {
        public Vector2 Value { get; set; }

        public RenderInterpolationClock Clock { get; set; }

        public Vector2 DrawnValue { get; set; }

        public override EntityComponent Clone() => new Shift { Value = Value };

        Vector2 IPictureShift.ShiftPicture(PerspectiveCameraComponent camera, Vector2 pictureOffset)
            => pictureOffset + (Clock is { IsRenderScopeOpen: true } ? DrawnValue : Value);
    }

    private static PerspectiveCameraComponent CreateCamera(Shift shift = null)
    {
        var camera = new PerspectiveCameraComponent { FarPlane = 1000f };
        camera.NearPlane = 1f;
        camera.OnScreenResized(320, 180);
        var entity = new Entity { Name = "camera", RootComponent = camera };
        if (shift != null)
        {
            entity.AddComponent(shift);
        }

        return camera;
    }

    private static Matrix ProjectionWithOffset(Vector2 offset)
    {
        var camera = CreateCamera();
        camera.PictureOffset = offset;
        return camera.ProjectionMatrix;
    }

    [Fact]
    public void WithoutAComponent_TheProjectionIsBitIdentical()
    {
        var camera = CreateCamera();

        Assert.Equal(Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, camera.Viewport.AspectRatio, 1f, 1000f), camera.ProjectionMatrix);
        Assert.Equal(Vector2.Zero, camera.ShownPictureOffset);
    }

    [Fact]
    public void TheShift_IsAddedToTheProjection_AndNeverWritten()
    {
        var shift = new Shift { Value = new Vector2(0.25f, -0.5f) };
        var camera = CreateCamera(shift);
        camera.PictureOffset = new Vector2(0.125f, 0.25f);

        Assert.Equal(ProjectionWithOffset(new Vector2(0.375f, -0.25f)), camera.ProjectionMatrix);
        Assert.Equal(new Vector2(0.375f, -0.25f), camera.ShownPictureOffset);
        Assert.Equal(new Vector2(0.125f, 0.25f), camera.PictureOffset);
    }

    [Fact]
    public void AShiftThatChanges_IsSeenAtTheNextRead()
    {
        var shift = new Shift();
        var camera = CreateCamera(shift);
        Matrix before = camera.ProjectionMatrix;

        shift.Value = new Vector2(0.25f, 0f);
        Assert.Equal(ProjectionWithOffset(shift.Value), camera.ProjectionMatrix);

        shift.Value = Vector2.Zero;
        Assert.Equal(before, camera.ProjectionMatrix);

        camera.Owner.RemoveComponent(shift);
        shift.Value = Vector2.One;
        Assert.Equal(before, camera.ProjectionMatrix);
    }

    [Fact]
    public void InARenderScope_TheDrawnShiftIsRead_ThenTheOneOfTheLogicAgain()
    {
        var clock = new RenderInterpolationClock(1d / 30d);
        var shift = new Shift { Value = new Vector2(0.5f, 0f), DrawnValue = new Vector2(0.25f, 0f), Clock = clock };
        var camera = CreateCamera(shift);
        Assert.Equal(ProjectionWithOffset(shift.Value), camera.ProjectionMatrix);

        clock.OpenRenderScope();
        Matrix drawn = camera.ProjectionMatrix;
        clock.CloseRenderScope();

        Assert.Equal(ProjectionWithOffset(shift.DrawnValue), drawn);
        Assert.Equal(ProjectionWithOffset(shift.Value), camera.ProjectionMatrix);
    }

    [Fact]
    public void ReadingTheProjection_AllocatesNothing()
    {
        var shift = new Shift { Value = new Vector2(0.5f, 0f) };
        var camera = CreateCamera(shift);
        _ = camera.ProjectionMatrix;

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int index = 0; index < 100; index++)
        {
            shift.Value = new Vector2(index * 0.01f, 0f);
            _ = camera.ProjectionMatrix;
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
