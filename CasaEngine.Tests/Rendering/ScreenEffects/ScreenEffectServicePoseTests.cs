using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering.ScreenEffects;

/// <summary>
/// <c>ScreenEffectService.PoseFade</c> (ADR-0398 D1): the value of a ramp at a progress, with no ramp, rounded as
/// <see cref="ScreenEffectService.Update"/> rounds it.
/// </summary>
public class ScreenEffectServicePoseTests
{
    private static readonly ScreenTransitionMask Mask = new(null, new Rectangle(0, 0, 4, 4));

    public enum Shape
    {
        WholeView,
        Wipe,
        Mask,
    }

    [Theory]
    [InlineData(Shape.WholeView)]
    [InlineData(Shape.Wipe)]
    [InlineData(Shape.Mask)]
    public void ThePoseAtKOverF_IsTheKthUpdateOfTheSameRamp(Shape shape)
    {
        // Steps of an eighth of a second: the elapsed time and the progress are exact in binary for every count.
        for (int steps = 1; steps <= 8; steps++)
        {
            var ramp = new ScreenEffectService();
            Start(ramp, steps * 0.125f, shape);

            for (int k = 1; k <= steps; k++)
            {
                ramp.Update(0.125f);
                var pose = new ScreenEffectService();
                Pose(pose, k / (float)steps, shape);

                Assert.Equal((ramp.R, ramp.G, ramp.B, ramp.A, ramp.Coverage), (pose.R, pose.G, pose.B, pose.A, pose.Coverage));
                Assert.Equal((ramp.WipeEdge, ramp.Blend, ramp.Mask, ramp.MaskSoftness, ramp.MaskInvert), (pose.WipeEdge, pose.Blend, pose.Mask, pose.MaskSoftness, pose.MaskInvert));
                Assert.True(pose.Active);
                Assert.False(pose.IsFading);
            }
        }
    }

    [Fact]
    public void ZeroPosesTheStart_AndOnePosesTheExactTarget()
    {
        var service = new ScreenEffectService();

        Pose(service, 0f, Shape.Wipe);
        Assert.Equal((10, 20, 30, 40, 0.25f), (service.R, service.G, service.B, service.A, service.Coverage));

        Pose(service, 1f, Shape.Wipe);
        Assert.Equal((250, 7, 129, 255, 0.75f), (service.R, service.G, service.B, service.A, service.Coverage));
    }

    [Fact]
    public void AMask_IsHeldDuringTheFade_AndRemovedByTheArrivalAtAFullCoverage()
    {
        var service = new ScreenEffectService();

        // From a full to an empty coverage, the start covers everything without removing the mask.
        service.PoseFade(0, 0, 0, 255, 0, 0, 0, 255, 0f, SpriteBlendMode.AlphaBlend, Mask, 1f, 0f, 0.1f, false);
        Assert.Same(Mask, service.Mask);
        service.PoseFade(0, 0, 0, 255, 0, 0, 0, 255, 0.5f, SpriteBlendMode.AlphaBlend, Mask, 0f, 1f, 0.1f, true);
        Assert.Same(Mask, service.Mask);
        Assert.Equal((0.5f, 0.1f, true), (service.Coverage, service.MaskSoftness, service.MaskInvert));

        service.PoseFade(0, 0, 0, 255, 0, 0, 0, 255, 1f, SpriteBlendMode.AlphaBlend, Mask, 0f, 1f, 0.1f, true);
        Assert.Null(service.Mask);
        Assert.Equal(1f, service.Coverage);
    }

    [Fact]
    public void APoseOfAnotherShape_LeavesNothingOfTheOneBefore()
    {
        var service = new ScreenEffectService();
        Pose(service, 0.5f, Shape.Mask);
        Pose(service, 0.5f, Shape.Wipe);
        Assert.Null(service.Mask);
        Assert.Equal(0.5f, service.Coverage);

        Pose(service, 0.5f, Shape.WholeView);
        Assert.Equal(1f, service.Coverage);
    }

    [Fact]
    public void APose_CancelsARampInProgress_ChangesTheSerial_AndUpdateThenChangesNothing()
    {
        var service = new ScreenEffectService();
        Start(service, 0.5f, Shape.WholeView);
        service.Update(0.1f);
        Assert.True(service.IsFading);
        int serial = service.RampSerial;

        Pose(service, 0.5f, Shape.WholeView);
        Assert.NotEqual(serial, service.RampSerial);
        var posed = (service.R, service.G, service.B, service.A, service.Coverage);
        for (int update = 0; update < 10; update++)
        {
            service.Update(update * 0.3f);
        }

        Assert.False(service.IsFading);
        Assert.Equal(posed, (service.R, service.G, service.B, service.A, service.Coverage));
    }

    [Fact]
    public void ThePoseSetsTheBlend_AndLeavesTheLayerAndTheOrderAlone()
    {
        var service = new ScreenEffectService { Layer = ScreenEffectLayer.AboveUI, SortOrder = 7 };
        service.PoseFade(0, 0, 0, 255, 255, 255, 255, 255, 0.5f, SpriteBlendMode.Subtractive);

        Assert.Equal(SpriteBlendMode.Subtractive, service.Blend);
        Assert.Equal((ScreenEffectLayer.AboveUI, 7), (service.Layer, service.SortOrder));
    }

    [Theory]
    [InlineData(-0.01f)]
    [InlineData(1.01f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void AProgressOutsideZeroToOne_IsRefused(float progress)
    {
        var service = new ScreenEffectService();

        Assert.Throws<ArgumentOutOfRangeException>(() => Pose(service, progress, Shape.WholeView));
        Assert.Throws<ArgumentOutOfRangeException>(() => Pose(service, progress, Shape.Wipe));
        Assert.Throws<ArgumentOutOfRangeException>(() => Pose(service, progress, Shape.Mask));
        Assert.False(service.Active);
        Assert.Null(service.Mask);
    }

    [Fact]
    public void AnInvalidWipeOrMask_IsRefused()
    {
        var service = new ScreenEffectService();

        Assert.Throws<ArgumentOutOfRangeException>(() => service.PoseFade(0, 0, 0, 0, 1, 1, 1, 1, 0.5f, SpriteBlendMode.Opaque, (ScreenWipeEdge)9, 0f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => service.PoseFade(0, 0, 0, 0, 1, 1, 1, 1, 0.5f, SpriteBlendMode.Opaque, ScreenWipeEdge.Top, -0.1f, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => service.PoseFade(0, 0, 0, 0, 1, 1, 1, 1, 0.5f, SpriteBlendMode.Opaque, ScreenWipeEdge.Top, 0f, float.NaN));
        Assert.Throws<ArgumentNullException>(() => service.PoseFade(0, 0, 0, 0, 1, 1, 1, 1, 0.5f, SpriteBlendMode.Opaque, null, 0f, 1f, 0f, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => service.PoseFade(0, 0, 0, 0, 1, 1, 1, 1, 0.5f, SpriteBlendMode.Opaque, Mask, 0f, 1f, 2f, false));
        Assert.False(service.Active);
    }

    [Fact]
    public void APose_DoesNotAllocate()
    {
        var service = new ScreenEffectService();
        Pose(service, 0.25f, Shape.Wipe);
        Pose(service, 0.25f, Shape.Mask);

        long before = AllocationWindow.Start();
        for (int k = 0; k <= 100; k++)
        {
            Pose(service, k / 100f, (Shape)(k % 3));
            service.Update(0.016f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static void Start(ScreenEffectService service, float seconds, Shape shape)
    {
        switch (shape)
        {
            case Shape.Wipe:
                service.StartFade(10, 20, 30, 40, 250, 7, 129, 255, seconds, SpriteBlendMode.Additive, ScreenWipeEdge.Bottom, 0.25f, 0.75f);
                break;
            case Shape.Mask:
                service.StartFade(10, 20, 30, 40, 250, 7, 129, 255, seconds, SpriteBlendMode.Additive, Mask, 0.25f, 1f, 0.5f, true);
                break;
            default:
                service.StartFade(10, 20, 30, 40, 250, 7, 129, 255, seconds, SpriteBlendMode.Additive);
                break;
        }
    }

    private static void Pose(ScreenEffectService service, float progress, Shape shape)
    {
        switch (shape)
        {
            case Shape.Wipe:
                service.PoseFade(10, 20, 30, 40, 250, 7, 129, 255, progress, SpriteBlendMode.Additive, ScreenWipeEdge.Bottom, 0.25f, 0.75f);
                break;
            case Shape.Mask:
                service.PoseFade(10, 20, 30, 40, 250, 7, 129, 255, progress, SpriteBlendMode.Additive, Mask, 0.25f, 1f, 0.5f, true);
                break;
            default:
                service.PoseFade(10, 20, 30, 40, 250, 7, 129, 255, progress, SpriteBlendMode.Additive);
                break;
        }
    }
}
