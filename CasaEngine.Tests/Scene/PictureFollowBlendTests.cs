using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Scene.PictureFollowTestRig;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The changes of the picture follow in game and its blends (ADR-0609 D5).
/// Runs in <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PictureFollowBlendTests
{
    [Fact]
    public void ABlendWithoutADuration_FramesTheTargetAtOnce()
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        rig.World.Update(0.1f);

        rig.Follow.Follow(friend, new Vector3(0f, 2f, 0f), 0f);

        Assert.False(rig.Follow.IsBlending);
        Assert.Same(friend, rig.Follow.Target);
        Assert.Equal(new Vector3(0f, 2f, 0f), rig.Follow.TargetOffset);
        AssertNear(new Vector2(1f, -0.1f), rig.Centre);

        rig.Follow.Follow(null, Vector3.Zero, 1f, CameraShotCurve.Cut);
        Assert.False(rig.Follow.IsBlending);
        AssertNear(Vector2.Zero, rig.Centre);
    }

    [Theory]
    [InlineData(CameraShotCurve.Linear, 0.25f)]
    [InlineData(CameraShotCurve.Ease, 0.146447f)]
    public void ABlend_FollowsItsCurve_AndArrives(CameraShotCurve curve, float quarter)
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", -1f);
        Entity friend = rig.AddEntity("friend", 1f);
        rig.World.Update(0.25f);

        rig.Follow.Follow(friend, Vector3.Zero, 1f, curve);
        Assert.True(rig.Follow.IsBlending);
        AssertNear(-1f, rig.Centre.X);

        rig.World.Update(0.25f);
        AssertNear(-1f + 2f * quarter, rig.Centre.X);
        rig.World.Update(0.25f);
        AssertNear(0f, rig.Centre.X);
        rig.World.Update(0.5f);
        AssertNear(1f, rig.Centre.X);
        Assert.False(rig.Follow.IsBlending);
    }

    [Fact]
    public void AWrongRequest_IsRefused_AndChangesNothing()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);

        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Follow.Follow(friend, Vector3.Zero, 1f, CameraShotCurve.Damp));
        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Follow.Follow(friend, Vector3.Zero, -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Follow.Follow(friend, Vector3.Zero, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Follow.Follow(friend, new Vector3(float.NaN, 0f, 0f), 1f));

        Assert.Same(hero, rig.Follow.Target);
        Assert.False(rig.Follow.IsBlending);
    }

    [Fact]
    public void ATargetThatWalks_IsReachedWithoutAJump()
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", -1f);
        Entity friend = rig.AddEntity("friend", 1f);
        rig.World.Update(1f / 60f);
        rig.Follow.Follow(friend, Vector3.Zero, 1f);
        float last = rig.Centre.X;

        for (int frame = 1; frame <= 80; frame++)
        {
            friend.RootComponent.LocalPosition = At(1f + frame * 0.01f);
            rig.World.Update(1f / 60f);
            Assert.InRange(rig.Centre.X - last, 0f, 0.07f);
            last = rig.Centre.X;
            Assert.Equal(frame < 60, rig.Follow.IsBlending);
        }

        AssertNear(Vector2.Zero, rig.Place(friend));
    }

    [Fact]
    public void AnotherBlend_LeavesFromThePictureShown()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        rig.World.Update(0.25f);
        rig.Follow.Follow(friend, Vector3.Zero, 1f, CameraShotCurve.Linear);
        rig.World.Update(0.5f);
        AssertNear(0.5f, rig.Centre.X);

        rig.Follow.Follow(hero, Vector3.Zero, 1f, CameraShotCurve.Linear);

        AssertNear(0.5f, rig.Centre.X);
        rig.World.Update(0.5f);
        AssertNear(0.25f, rig.Centre.X);
        rig.World.Update(0.5f);
        AssertNear(0f, rig.Centre.X);
    }

    [Fact]
    public void AGivenTarget_OrAnotherName_CutsARunningBlend()
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        rig.World.Update(0.25f);
        rig.Follow.Follow(friend, Vector3.Zero, 1f);

        rig.Follow.Target = friend;
        Assert.False(rig.Follow.IsBlending);
        AssertNear(1f, rig.Centre.X);

        rig.Follow.Follow(null, Vector3.Zero, 1f);
        rig.Follow.TargetEntityName = "friend";
        Assert.False(rig.Follow.IsBlending);
        AssertNear(1f, rig.Centre.X);
    }

    [Fact]
    public void TheBoundsAndTheOffset_MoveTheArrival_AndNotTheTime()
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 4f);
        rig.World.Update(0.25f);
        rig.Follow.Follow(friend, Vector3.Zero, 1f, CameraShotCurve.Linear);
        rig.World.Update(0.5f);
        AssertNear(2f, rig.Centre.X);

        rig.Follow.HasBounds = true;
        float arrival = 2f - 160f / 90f / 2f;
        AssertNear(arrival / 2f, rig.Centre.X);
        rig.Follow.HasBounds = false;
        rig.Follow.TargetOffset = At(-2f) - At(0f);
        AssertNear(1f, rig.Centre.X);
        Assert.True(rig.Follow.IsBlending);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(12)]
    public void TheBlend_DoesNotDependOnTheRate(int updates)
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        rig.World.Update(0.25f);
        rig.Follow.Follow(friend, Vector3.Zero, 0.8f);

        for (int index = 0; index < updates; index++)
        {
            rig.World.Update(0.3f / updates);
        }

        AssertNear(CameraShotBlend.EaseWeight(0.375f), rig.Centre.X);
    }

    [Fact]
    public void TheBlend_RunsOnTheTimeOfTheWorld()
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        rig.World.Update(0.25f);
        rig.Follow.Follow(friend, Vector3.Zero, 1f, CameraShotCurve.Linear);

        // At half speed, then paused.
        rig.World.Update(new FrameTime(0.25f, 0.5f, 0f, 0f, 0.5f, 1));
        AssertNear(0.25f, rig.Centre.X);
        rig.World.Update(new FrameTime(0f, 0.5f, 0f, 0f, 0f, 2));
        AssertNear(0.25f, rig.Centre.X);
    }

    [Fact]
    public void AGameThatScrollsThePicture_GivesItBackWithoutAJump()
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", 1f);
        var author = new Vector2(0f, 0.25f);
        rig.Camera.PictureOffset = author;
        rig.World.Update(0.25f);
        Vector2 followed = rig.Camera.ShownPictureOffset;

        Vector2 scrolled = rig.Follow.CurrentOffset;
        rig.Follow.IsFollowing = false;
        rig.Camera.PictureOffset = scrolled;
        Assert.Equal(followed, rig.Camera.ShownPictureOffset);
        rig.World.Update(0.25f);
        rig.Camera.PictureOffset = scrolled += new Vector2(0.5f, 0.1f);
        rig.World.Update(0.25f);
        AssertNear(scrolled, rig.Camera.ShownPictureOffset);

        rig.Follow.IsFollowing = true;
        rig.Follow.Follow(null, Vector3.Zero, 1f, CameraShotCurve.Linear);
        rig.Camera.PictureOffset = author;
        AssertNear(scrolled, rig.Camera.ShownPictureOffset);
        rig.World.Update(0.5f);
        AssertNear((scrolled + followed) / 2f, rig.Camera.ShownPictureOffset);
        rig.World.Update(0.5f);
        AssertNear(followed, rig.Camera.ShownPictureOffset);
    }

    [Fact]
    public void ThePictureGivenBackWithoutABlend_FramesTheTargetAtOnce()
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", 1f);
        rig.World.Update(0.25f);
        rig.Follow.IsFollowing = false;
        AssertNear(0f, rig.Centre.X);

        rig.Follow.Follow(null, Vector3.Zero, 1f);
        Assert.False(rig.Follow.IsBlending);
        rig.Follow.IsFollowing = true;

        AssertNear(1f, rig.Centre.X);
    }

    [Fact]
    public void ABlend_MovesAtEachDrawnFrame_EvenWhenAnotherReplacesIt()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        var clock = CreateClock(rig, hero, friend);
        rig.World.Update(1f / 30f);
        clock.Commit();
        rig.Follow.Follow(friend, Vector3.Zero, 1f, CameraShotCurve.Linear);

        List<float> drawn = Draw(rig, clock, 15);
        rig.Follow.Follow(hero, Vector3.Zero, 1f, CameraShotCurve.Linear);
        int replaced = drawn.Count;
        drawn.AddRange(Draw(rig, clock, 32));

        // The first drawn interval is the one before the blend, and the step that replaces it is drawn up to its end.
        for (int index = 1; index < drawn.Count; index++)
        {
            float step = drawn[index] - drawn[index - 1];
            Assert.True(MathF.Abs(step) < 1f / 119f, $"frame {index}: {step}");
            if (index is > 5 and < 60)
            {
                Assert.True(step > 1e-3f, $"frame {index}: {step}");
            }
            else if (index > replaced + 5 && index < replaced + 115)
            {
                Assert.True(step < -1e-3f, $"frame {index}: {step}");
            }
        }

        AssertNear(0f, drawn[^1]);
        AssertNear(0.5f, drawn.Max(), 0.01f);
    }

    [Fact]
    public void ABlendToAWalkingTarget_IsDrawnWithoutAJump_UntilTheFollowTakesOver()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        var clock = CreateClock(rig, hero, friend);
        rig.World.Update(1f / 30f);
        clock.Commit();
        int attached = clock.AttachedCount;
        rig.Follow.Follow(friend, Vector3.Zero, 0.5f, CameraShotCurve.Linear);

        float x = 1f;
        List<float> drawn = Draw(rig, clock, 25, () => friend.RootComponent.LocalPosition = At(x += 0.03f));

        for (int index = 1; index < drawn.Count; index++)
        {
            Assert.InRange(drawn[index] - drawn[index - 1], -1e-4f, 0.04f);
        }

        AssertNear(Vector2.Zero, Drawn(clock, () => rig.Place(friend)));
        Assert.Equal(attached, clock.AttachedCount);
    }

    [Fact]
    public void ACut_IsNeverSpreadOverAnInterval()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        var clock = CreateClock(rig, hero, friend);
        rig.World.Update(1f / 30f);
        clock.Commit();
        rig.Follow.Follow(friend, Vector3.Zero, 1f);
        Draw(rig, clock, 5);

        rig.Follow.Follow(friend, Vector3.Zero, 0f);

        AssertNear(1f, Drawn(clock, () => rig.Centre.X));
        Assert.All(Draw(rig, clock, 3), x => AssertNear(1f, x));
    }

    [Fact]
    public void ABlend_AllocatesNothing_AndLeavesTheClockWithTheCamera()
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        var clock = CreateClock(rig, hero, friend);
        int attached = clock.AttachedCount;
        rig.World.Update(1f / 30f);
        clock.Commit();
        rig.Follow.Follow(friend, Vector3.Zero, 100f);
        Assert.Equal(attached + 1, clock.AttachedCount);
        Func<Matrix> read = () => rig.Camera.ProjectionMatrix;
        Drawn(clock, read);

        long before = AllocationWindow.Start();
        for (int index = 0; index < 200; index++)
        {
            rig.Follow.Follow((index & 1) == 0 ? hero : friend, Vector3.Zero, 1f);
            rig.Follow.Update(1f / 30f);
            clock.Advance(1d / 30d);
            clock.Commit();
            Drawn(clock, read);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);

        rig.CameraEntity.RemoveComponent(rig.Follow);
        Assert.Equal(attached, clock.AttachedCount);
    }

    private static RenderInterpolationClock CreateClock(PictureFollowTestRig rig, params Entity[] entities)
    {
        var clock = rig.World.RuntimeSystems.CreateRenderInterpolationClock(1d / 30d);
        rig.Camera.AttachRenderInterpolation(clock);
        foreach (Entity entity in entities)
        {
            entity.RootComponent.AttachRenderInterpolation(clock);
        }

        return clock;
    }

    /// <summary>The middle of the window at four drawn frames for each of the steps of a logic at thirty steps a second.</summary>
    private static List<float> Draw(PictureFollowTestRig rig, RenderInterpolationClock clock, int steps, Action move = null)
    {
        var drawn = new List<float>();
        for (int step = 0; step < steps; step++)
        {
            clock.AdvancesWithWorld = false;
            move?.Invoke();
            rig.World.Update(1f / 30f);
            clock.Commit();
            for (int frame = 0; frame < 4; frame++)
            {
                drawn.Add(Drawn(clock, () => rig.Centre.X));
                clock.Advance(1d / 120d);
            }
        }

        return drawn;
    }
}
