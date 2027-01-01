using CasaEngine.Core.Time;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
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

    /// <summary>Where the code that starts a blend runs in an update of the world.</summary>
    public enum Caller
    {
        /// <summary>A step of the character motion, before every entity.</summary>
        Step,

        /// <summary>An entity updated before the camera.</summary>
        EntityBefore,

        /// <summary>An entity updated after the camera.</summary>
        EntityAfter,
    }

    [Theory]
    [InlineData(Caller.Step)]
    [InlineData(Caller.EntityBefore)]
    [InlineData(Caller.EntityAfter)]
    public void ABlendStartedDuringAnUpdate_MovesWithTheEntitiesOfThatUpdate(Caller caller)
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        Entity walker = rig.AddEntity("walker", 0f);
        float x = 0f;
        bool isStarted = false;
        CallDuringUpdates(rig, caller, elapsed =>
        {
            if (!isStarted)
            {
                isStarted = true;
                rig.Follow.Follow(friend, Vector3.Zero, 1f, CameraShotCurve.Linear);
            }

            walker.RootComponent.LocalPosition = At(x = MathF.Min(1f, x + elapsed));
        });

        for (int update = 1; update <= 11; update++)
        {
            rig.World.Update(0.1f);
            AssertNear(MathF.Min(1f, update * 0.1f), rig.Centre.X);
            AssertNear(Vector2.Zero, rig.Place(walker));
        }

        Assert.False(rig.Follow.IsBlending);
    }

    [Theory]
    [InlineData(Caller.Step)]
    [InlineData(Caller.EntityBefore)]
    [InlineData(Caller.EntityAfter)]
    public void ABlendReplacedDuringAnUpdate_NeitherWaitsNorMovesTwice(Caller caller)
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        int update = 0;
        CallDuringUpdates(rig, caller, _ =>
        {
            if (update == 5)
            {
                // The last of two requests counts.
                rig.Follow.Follow(friend, Vector3.Zero, 2f, CameraShotCurve.Linear);
                rig.Follow.Follow(hero, Vector3.Zero, 1f, CameraShotCurve.Linear);
            }
        });
        rig.World.Update(0.1f);
        rig.Follow.Follow(friend, Vector3.Zero, 1f, CameraShotCurve.Linear);

        for (update = 1; update < 5; update++)
        {
            rig.World.Update(0.1f);
            AssertNear(update * 0.1f, rig.Centre.X);
        }

        for (; update <= 15; update++)
        {
            rig.World.Update(0.1f);
            AssertNear(0.4f * MathF.Max(0f, 1f - (update - 4) * 0.1f), rig.Centre.X);
        }
    }

    [Fact]
    public void AStepThatReadsThePicture_FindsTheTimeOfTheUpdatesSinceTheBlendStarted()
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        var read = new List<float>();
        CharacterMotionSystem motion = MotionOf(rig);
        motion.FixedTimeStep = 0.125f;
        motion.BeforeStep += _ =>
        {
            if (read.Count == 0)
            {
                rig.Follow.Follow(friend, Vector3.Zero, 1f, CameraShotCurve.Linear);
            }

            read.Add(rig.Centre.X);
        };

        // A logic at eight steps a second in a world at sixteen updates.
        for (int update = 0; update < 20; update++)
        {
            rig.World.Update(0.0625f);
        }

        Assert.Equal(10, read.Count);
        for (int step = 0; step < read.Count; step++)
        {
            AssertNear(MathF.Min(1f, step * 0.125f), read[step]);
        }
    }

    [Fact]
    public void APausedUpdate_StartsTheBlendWithoutMovingIt()
    {
        using var rig = new PictureFollowTestRig();
        rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        bool isAsked = false;
        CallDuringUpdates(rig, Caller.EntityAfter, _ =>
        {
            if (isAsked)
            {
                isAsked = false;
                rig.Follow.Follow(friend, Vector3.Zero, 1f, CameraShotCurve.Linear);
            }
        });
        rig.World.Update(0.25f);

        isAsked = true;
        rig.World.Update(new FrameTime(0f, 0.25f, 0f, 0f, 0f, 2));
        AssertNear(0f, rig.Centre.X);
        Assert.True(rig.Follow.IsBlending);
        rig.World.Update(0.25f);
        AssertNear(0.25f, rig.Centre.X);
    }

    [Theory]
    [InlineData(60)]
    [InlineData(144)]
    public void ABlendStartedInAStep_IsDrawnAtASteadySpeed_WhateverTheRateOfThePictures(int rate)
    {
        using var rig = new PictureFollowTestRig();
        Entity hero = rig.AddEntity("hero", 0f);
        Entity friend = rig.AddEntity("friend", 1f);
        Entity walker = rig.AddEntity("walker", 0f);
        var clock = CreateClock(rig, hero, friend, walker);
        CharacterMotionSystem motion = MotionOf(rig);
        motion.FixedTimeStep = 1f / 30f;
        int steps = 0;
        motion.AfterStep += _ =>
        {
            steps++;
            if (steps == 3)
            {
                rig.Follow.Follow(friend, Vector3.Zero, 1f, CameraShotCurve.Linear);
            }

            if (steps >= 3)
            {
                walker.RootComponent.LocalPosition = At((steps - 2) / 30f);
            }

            clock.Commit(motion.CurrentStepLateSeconds);
        };

        float last = 0f;
        for (int picture = 0; picture < rate; picture++)
        {
            rig.World.Update(1f / rate);
            float centre = Drawn(clock, () => rig.Centre.X);
            if (steps is > 6 and < 28)
            {
                // Like the walker that left in the same step, one step of the logic late at most.
                AssertNear(1f / rate, centre - last, 0.02f / rate);
                Assert.InRange(Drawn(clock, () => rig.Place(walker).X), -1e-3f, 1f / 30f + 1e-3f);
            }

            last = centre;
        }

        Assert.InRange(steps, 29, 30);
    }

    [Fact]
    public void AWindowThatChangesDuringABlend_NeverShowsTheOutsideOfTheBounds()
    {
        using var rig = new PictureFollowTestRig(width: 120, height: 90);
        rig.AddEntity("hero", -9f);
        Entity friend = rig.AddEntity("friend", 0f);
        rig.Follow.HasBounds = true;
        rig.Follow.BoundsMin = new Vector2(-2f, -0.5f);
        rig.Follow.BoundsMax = new Vector2(2f, 0.5f);
        rig.World.Update(0.1f);
        rig.Follow.Follow(friend, Vector3.Zero, 1f, CameraShotCurve.Linear);
        rig.World.Update(0.1f);
        AssertNear((-2f + 4f / 6f) * 0.9f, rig.Centre.X);

        // From 4:3 to 21:9: half a window is 7/6 of a height.
        rig.Camera.OnScreenResized(210, 90);

        AssertNear((-2f + 7f / 6f) * 0.9f, rig.Centre.X);
        for (int update = 0; update < 10; update++)
        {
            Assert.True(rig.Centre.X - 7f / 6f >= -2f - 1e-4f, $"{rig.Centre.X}");
            rig.World.Update(0.1f);
        }

        AssertNear(0f, rig.Centre.X);
    }

    [Fact]
    public void BoundsTightenedDuringABlend_HoldAtOnce()
    {
        using var rig = new PictureFollowTestRig(width: 90, height: 90);
        rig.AddEntity("hero", -1.5f);
        Entity friend = rig.AddEntity("friend", 0f);
        rig.Follow.HasBounds = true;
        rig.World.Update(0.1f);
        rig.Follow.Follow(friend, Vector3.Zero, 1f);
        rig.World.Update(0.1f);

        rig.Follow.BoundsMin = new Vector2(-1f, -0.5f);

        Assert.True(rig.Centre.X >= -0.5f - 1e-4f, $"{rig.Centre.X}");
    }

    [Fact]
    public void AWindowThatChangesBetweenTwoBlends_NeverDrawsTheOutsideOfTheBounds()
    {
        using var rig = new PictureFollowTestRig(width: 120, height: 90);
        Entity hero = rig.AddEntity("hero", -9f);
        Entity friend = rig.AddEntity("friend", 9f);
        rig.Follow.HasBounds = true;
        var clock = CreateClock(rig, hero, friend);
        clock.AdvancesWithWorld = false;
        rig.World.Update(1f / 30f);
        clock.Commit();
        clock.Advance(1d / 30d);
        rig.Follow.Follow(friend, Vector3.Zero, 1f);
        Draw(rig, clock, 3);
        rig.Follow.Follow(hero, Vector3.Zero, 1f);
        rig.World.Update(1f / 30f);
        clock.Commit();

        // A step committed in the middle of the interval: the drawing is between two blends.
        clock.Advance(1d / 60d);
        rig.Follow.Follow(friend, Vector3.Zero, 1f);
        rig.World.Update(1f / 30f);
        clock.Commit();
        rig.Camera.OnScreenResized(210, 90);

        for (int picture = 0; picture < 5; picture++)
        {
            float centre = Drawn(clock, () => rig.Centre.X);
            Assert.True(centre - 7f / 6f >= -2f - 1e-4f, $"picture {picture}: {centre}");
            clock.Advance(1d / 240d);
        }
    }

    [Fact]
    public void AGameThatScrolledOutOfTheBounds_ComesBackWithoutAJump()
    {
        using var rig = new PictureFollowTestRig(width: 90, height: 90);
        rig.AddEntity("hero", 0f);
        rig.Follow.HasBounds = true;
        rig.World.Update(0.1f);
        rig.Follow.IsFollowing = false;
        rig.Camera.PictureOffset = new Vector2(3f, 0f);
        AssertNear(-3f, rig.Centre.X);

        rig.Follow.IsFollowing = true;
        rig.Follow.Follow(null, Vector3.Zero, 1f, CameraShotCurve.Linear);
        rig.Camera.PictureOffset = Vector2.Zero;

        AssertNear(-3f, rig.Centre.X);
        rig.World.Update(0.5f);
        AssertNear(-1.5f, rig.Centre.X);
        rig.World.Update(0.5f);
        AssertNear(0f, rig.Centre.X);
    }

    [Theory]
    [InlineData("", 1f)]
    [InlineData("hero", -1f)]
    public void ATargetThatDiesDuringABlend_LeavesItsLastPoint_OrTheNamedEntity(string name, float arrival)
    {
        using var rig = new PictureFollowTestRig(targetName: name);
        Entity hero = rig.AddEntity("hero", -1f);
        Entity friend = rig.AddEntity("friend", 1f);
        rig.Follow.Target = hero;
        rig.World.Update(0.25f);
        rig.Follow.Follow(friend, Vector3.Zero, 1f, CameraShotCurve.Linear);
        rig.World.Update(0.25f);
        AssertNear(-0.5f, rig.Centre.X);

        friend.Destroy();
        for (int update = 2; update <= 5; update++)
        {
            rig.World.Update(0.25f);
            AssertNear(MathHelper.Lerp(-1f, arrival, MathF.Min(1f, update * 0.25f)), rig.Centre.X);
        }

        Assert.False(rig.Follow.IsBlending);
    }

    // The policy of the rig is the one of the editor, which moves no character.
    private static CharacterMotionSystem MotionOf(PictureFollowTestRig rig)
    {
        rig.World.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorLivePreview;
        return rig.World.RuntimeSystems.CharacterMotion;
    }

    private static void CallDuringUpdates(PictureFollowTestRig rig, Caller caller, Action<float> call)
    {
        if (caller == Caller.Step)
        {
            MotionOf(rig).BeforeStep += call;
            return;
        }

        rig.AddEntity("caller", 0f).AddComponent(new CallingComponent { Call = call });
        if (caller == Caller.EntityBefore)
        {
            // The camera entered first: it goes to the end of the order of the updates.
            rig.World.Entities.Remove(rig.CameraEntity);
            rig.World.Entities.Add(rig.CameraEntity);
        }
    }

    private sealed class CallingComponent : EntityComponent
    {
        public Action<float> Call { get; init; }

        public override EntityComponent Clone() => new CallingComponent { Call = Call };

        public override void Update(float elapsedTime) => Call(elapsedTime);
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
