using System;
using CasaEngine.Framework.Scene.Cameras;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>The damping in seconds and the blend of poses of a camera that frames a group.</summary>
public sealed class TargetGroupMotionTests
{
    private const float HalfLife = 0.05f;

    [Fact]
    public void HalfOfTheGapRemains_AfterEachHalfLife()
    {
        float once = TargetGroupMotion.Damp(100f, 0f, 0f, HalfLife, HalfLife);
        float twice = TargetGroupMotion.Damp(once, 0f, 0f, HalfLife, HalfLife);

        Assert.Equal(50f, once, 1e-3f);
        Assert.Equal(25f, twice, 1e-3f);
        Assert.Equal(25f, TargetGroupMotion.Damp(100f, 0f, 0f, 2f * HalfLife, HalfLife), 1e-3f);
        Assert.Equal(new Vector3(50f, -50f, 0f), Round(TargetGroupMotion.Damp(new Vector3(100f, -100f, 0f), Vector3.Zero, Vector3.Zero, HalfLife, HalfLife)));
    }

    [Fact]
    public void AZeroHalfLife_LandsOnTheGoal_AndAStepOfNoTimeChangesNothing()
    {
        Assert.Equal(7f, TargetGroupMotion.Damp(100f, 3f, 7f, 1f / 60f, 0f));
        Assert.Equal(100f, TargetGroupMotion.Damp(100f, 3f, 7f, 0f, HalfLife));
        Assert.Equal(100f, TargetGroupMotion.Damp(100f, 3f, 7f, 0f, 0f));
        Assert.Equal(Vector3.One, TargetGroupMotion.Damp(Vector3.One, Vector3.Zero, Vector3.UnitX, 0f, HalfLife));
    }

    [Theory]
    [InlineData(1e6f)]
    [InlineData(1e-6f)]
    public void AnExtremeHalfLife_StaysFinite(float halfLife)
    {
        float value = TargetGroupMotion.Damp(100f, 0f, 10f, 1f / 144f, halfLife);

        Assert.InRange(value, 10f - 1e-2f, 100f);
    }

    [Theory]
    [InlineData(0.05f)]
    [InlineData(0.5f)]
    public void AGoalAtAConstantSpeed_GivesTheSameValue_At30_60And144FramesPerSecond(float halfLife)
    {
        static float Goal(double time) => (float)(200d * time);

        for (int sixth = 1; sixth <= 12; sixth++)
        {
            float at30 = Run(Goal, 30, sixth, halfLife);
            Assert.Equal(at30, Run(Goal, 60, sixth, halfLife), 1e-2f);
            Assert.Equal(at30, Run(Goal, 144, sixth, halfLife), 1e-2f);
        }
    }

    [Fact]
    public void ASuddenStartAndStop_StayCloseToTheExactMotion()
    {
        //  1650 units per second between 0.35 s and 0.95 s. At 30 frames per second both ends fall in the middle of a frame:
        //  the path inside that frame is unknown, which leaves at most (ln 2 / half-life) * speed * dt^2 / 8, about 3 units.
        //  The usual damping is about speed * dt / 2 = 27 units late there.
        static float Goal(double time) => (float)(1650d * Math.Clamp(time - 0.35d, 0d, 0.6d));

        for (int sixth = 1; sixth <= 12; sixth++)
        {
            float exact = Run(Goal, 6000, sixth, HalfLife);
            Assert.InRange(MathF.Abs(Run(Goal, 30, sixth, HalfLife) - exact), 0f, 3.2f);
            Assert.InRange(MathF.Abs(Run(Goal, 60, sixth, HalfLife) - exact), 0f, 0.8f);
            Assert.InRange(MathF.Abs(Run(Goal, 144, sixth, HalfLife) - exact), 0f, 0.2f);
        }
    }

    [Fact]
    public void ABlend_StartsAndEndsExactlyOnItsPoses_AndTurnsTheShortestWay()
    {
        var from = new OrbitPose(new Vector3(1f, 2f, 3f), 10f, MathHelper.ToRadians(170f), -0.2f, 0.8f);
        var to = new OrbitPose(new Vector3(5f, 2f, 3f), 30f, MathHelper.ToRadians(-170f), -0.6f, 0.4f);

        float turn = TargetGroupMotion.FollowTurn(0f, from.Yaw, to.Yaw);
        OrbitPose middle = TargetGroupMotion.Blend(from, to, turn, 0.5d, 1f);

        Assert.Equal(from, TargetGroupMotion.Blend(from, to, turn, 0d, 1f));
        Assert.Equal(to, TargetGroupMotion.Blend(from, to, turn, 1d, 1f));
        Assert.Equal(to, TargetGroupMotion.Blend(from, to, turn, 0d, 0f));
        Assert.Equal(3f, middle.Target.X, 1e-4f);
        Assert.Equal(20f, middle.Distance, 1e-4f);
        Assert.Equal(180f, MathHelper.ToDegrees(middle.Yaw), 1e-2f);
        Assert.Equal(-0.4f, middle.Pitch, 1e-4f);
        Assert.Equal(0.6f, middle.FieldOfView, 1e-4f);
    }

    /// <summary>The damped value after <paramref name="sixths"/> sixths of a second, a time all the tested rates share.</summary>
    private static float Run(Func<double, float> goal, int framesPerSecond, int sixths, float halfLife)
    {
        float previous = goal(0d);
        float value = previous;
        int frames = framesPerSecond * sixths / 6;
        for (int frame = 1; frame <= frames; frame++)
        {
            float current = goal((double)frame / framesPerSecond);
            value = TargetGroupMotion.Damp(value, previous, current, 1f / framesPerSecond, halfLife);
            previous = current;
        }

        return value;
    }

    private static Vector3 Round(Vector3 value) => new(MathF.Round(value.X, 3), MathF.Round(value.Y, 3), MathF.Round(value.Z, 3));
}
