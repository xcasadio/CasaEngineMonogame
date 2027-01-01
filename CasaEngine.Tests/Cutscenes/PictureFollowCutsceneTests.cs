using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Scene;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using static CasaEngine.Tests.Scene.PictureFollowTestRig;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The picture follow during the cutscenes and the camera tracks (ADR-0609 D6): the picture is held, then given back with the pose of
/// before. Ten steps or updates a second; key f of a track is at (10 (f + 1), 0, 0). The hero stands half a height right of the axis
/// of the camera at its own pose. Runs in <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PictureFollowCutsceneTests
{
    private const int Rate = 10;
    private const float Frame = 1f / Rate;

    private static readonly Vector3 Base = new(0f, 1f, 2f);
    private static readonly Quaternion BaseOrientation = Quaternion.CreateFromYawPitchRoll(0.1f, -0.2f, 0f);

    public static TheoryData<bool> Clocks => new() { false, true };

    [Theory]
    [MemberData(nameof(Clocks))]
    public void TwoTracksWithAWaitBetween_HoldThePicture_UpToTheEndOfTheCutscene(bool manual)
    {
        using var scene = new Stage(manual);
        scene.Play(Sequence(Track(), new WaitCutsceneActionData { Seconds = 1f }, Track("second")));
        var states = new List<Vector3>();

        while (scene.IsPlaying)
        {
            scene.Step();
            if (scene.IsPlaying && scene.Track.HasPose)
            {
                states.Add(scene.Camera.LocalPosition);
                scene.AssertHeld();
            }
        }

        // The last key of the first track stays during the wait: about a second more than the keys.
        Assert.True(states.Count(position => position.X == 30f) >= Rate);
        // A track the world advances moves on in the update it is started in, after the coroutine.
        Assert.Equal(new Vector3(manual ? 10f : 20f, 0f, 0f), states[0]);
        Assert.Contains(new Vector3(manual ? 110f : 120f, 0f, 0f), states);
        Assert.Equal(CutsceneRuntimeState.Completed, scene.Director.GetDebugSnapshot().State);
        scene.AssertGivenBack();
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void AShot_FramesThePictureAlone_ThenThePoseAndTheBoundsAreGivenBack(bool manual)
    {
        using var scene = new Stage(manual);
        scene.Rig.Follow.HasBounds = true;
        scene.Rig.Follow.BoundsMax = new Vector2(1f, 0.5f);
        scene.Rig.Camera.SetKeptTarget(new Vector3(7f, 8f, 9f));
        Vector2 before = scene.Camera.ShownPictureOffset;

        scene.Play(Sequence(Shot(new Vector3(5f, 0f, 5f)), new WaitCutsceneActionData { Seconds = 0.3f }));
        scene.Step();
        scene.Step();

        Assert.Equal(new Vector3(5f, 0f, 5f), scene.Camera.LocalPosition);
        scene.AssertHeld();
        scene.StepToTheEnd();
        scene.AssertGivenBack();
        Assert.Equal(before, scene.Camera.ShownPictureOffset);
        Assert.Equal(new Vector3(7f, 8f, 9f), scene.Camera.KeptTarget);
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void AShotThatReplacesATrack_KeepsThePicture(bool manual)
    {
        using var scene = new Stage(manual);
        var together = new ParallelCutsceneActionData();
        together.Actions.Add(Track());
        together.Actions.Add(Sequence(
            new WaitCutsceneActionData { Seconds = 0.1f }, Shot(new Vector3(5f, 0f, 5f)), new WaitCutsceneActionData { Seconds = 0.3f }));
        scene.Play(together);

        int shown = 0;
        while (scene.IsPlaying)
        {
            scene.Step();
            if (scene.IsPlaying && scene.Camera.LocalPosition == new Vector3(5f, 0f, 5f))
            {
                shown++;
                scene.AssertHeld();
            }
        }

        Assert.True(shown >= 2, $"{shown} steps");
        scene.AssertGivenBack();
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void ACutsceneWithoutTheCamera_LeavesTheFollow(bool manual)
    {
        using var scene = new Stage(manual);
        scene.Play(new WaitCutsceneActionData { Seconds = 0.5f });

        for (int step = 0; step < 4; step++)
        {
            scene.Hero.RootComponent.LocalPosition += Vector3.Right;
            scene.Step();
            Assert.True(scene.IsPlaying);
            AssertNear(Vector2.Zero, scene.Rig.Place(scene.Hero), 1e-3f);
        }
    }

    [Theory]
    [InlineData(false, "stop")]
    [InlineData(true, "stop")]
    [InlineData(false, "fail")]
    [InlineData(true, "fail")]
    [InlineData(false, "replace")]
    [InlineData(true, "replace")]
    [InlineData(false, "event")]
    [InlineData(true, "event")]
    public void HoweverTheCutsceneEnds_ThePoseIsGivenBackBeforeEnded(bool manual, string how)
    {
        using var scene = new Stage(manual);
        var together = new ParallelCutsceneActionData();
        together.Actions.Add(Track("long"));
        together.Actions.Add(Sequence(
            new WaitCutsceneActionData { Seconds = 0.2f },
            how == "fail" ? Track("long", "nobody") : how == "event" ? new EventCutsceneActionData { Name = "now" } : new WaitCutsceneActionData { Seconds = 9f }));
        Vector3? atEnd = null;
        scene.Director.Ended += (_, _) => atEnd ??= scene.Camera.LocalPosition;
        scene.Director.EventRaised += (in CutsceneEventNotification _) => scene.Director.Stop();
        scene.Play(together);
        scene.Step();
        scene.Step();
        scene.AssertHeld();

        if (how == "stop")
        {
            scene.Director.Stop();
        }
        else if (how == "replace")
        {
            scene.Play(new WaitCutsceneActionData { Seconds = 9f });
        }
        else
        {
            // A failed play on the clock of the world ends once its running track has: 12 keys, a tenth of a second each.
            for (int step = 0; step < 20 && atEnd == null; step++)
            {
                scene.Step();
            }
        }

        Assert.Equal(Base, atEnd);
        Assert.False(scene.Track.IsPlaying);
        scene.AssertGivenBack();
        scene.Step();
        scene.AssertGivenBack();
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void AGameThatWritesAPoseInEnded_KeepsIt_AndMayBlendThePicture(bool manual)
    {
        using var scene = new Stage(manual);
        var chosen = new Vector3(0f, 0f, 1f);
        Vector2? shownAtStart = null;
        scene.Director.Ended += (_, _) =>
        {
            scene.Camera.LocalPosition = chosen;
            scene.Rig.Follow.Follow(null, Vector3.Zero, 1f, CameraShotCurve.Linear);
            shownAtStart = scene.Camera.ShownPictureOffset;
        };
        scene.Play(Track());
        scene.StepToTheEnd();

        // The blend leaves from the picture without the follow.
        Assert.Equal(chosen, scene.Camera.LocalPosition);
        Assert.Equal(Vector2.Zero, shownAtStart);
        float last = 0f;
        for (int update = 0; update < Rate + 1; update++)
        {
            scene.Rig.World.Update(Frame);
            Assert.True(scene.Rig.Centre.X >= last);
            last = scene.Rig.Centre.X;
        }

        Assert.Equal(chosen, scene.Camera.LocalPosition);
        AssertNear(Vector2.Zero, scene.Rig.Place(scene.Hero), 1e-3f);
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void ACameraWithoutTheComponent_KeepsItsLastPose(bool manual)
    {
        using var scene = new Stage(manual);
        scene.Rig.CameraEntity.RemoveComponent(scene.Rig.Follow);

        scene.Play(Track());
        scene.StepToTheEnd();

        Assert.Equal(new Vector3(30f, 0f, 0f), scene.Camera.LocalPosition);
    }

    [Fact]
    public void ATrackPlayedAlone_HoldsThePictureUpToItsEnd()
    {
        using var scene = new Stage(manual: false);
        scene.Track.Play();
        Assert.Equal(new Vector3(10f, 0f, 0f), scene.Camera.LocalPosition);
        scene.AssertHeld();

        scene.Rig.World.Update(Frame);
        Assert.Equal(new Vector3(20f, 0f, 0f), scene.Camera.LocalPosition);
        scene.AssertHeld();
        scene.Track.Play();
        scene.AssertHeld();
        scene.Rig.World.Update(Frame);
        scene.Rig.World.Update(Frame);
        Assert.Equal(new Vector3(30f, 0f, 0f), scene.Camera.LocalPosition);
        scene.AssertHeld();
        scene.Rig.World.Update(Frame);

        Assert.True(scene.Track.IsEnded);
        scene.AssertGivenBack();

        scene.Track.Play();
        scene.Track.Stop();
        scene.AssertGivenBack();
    }

    [Fact]
    public void AStartedTrackThatOutlivesItsCutscene_HoldsThePictureUpToItsOwnEnd()
    {
        using var scene = new Stage(manual: false);
        scene.Play(Sequence(new StartCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = "long" }, new WaitCutsceneActionData { Seconds = 0.2f }));
        scene.StepToTheEnd();

        Assert.True(scene.Track.IsPlaying);
        scene.AssertHeld();
        while (scene.Track.IsPlaying)
        {
            scene.AssertHeld();
            scene.Step();
        }

        scene.AssertGivenBack();
    }

    [Fact]
    public void AStartedTrackThatEndsBeforeItsCutscene_HoldsThePictureUpToTheEndOfTheCutscene()
    {
        using var scene = new Stage(manual: false);
        scene.Play(Sequence(new StartCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = TrackName }, new WaitCutsceneActionData { Seconds = 1f }));
        while (!scene.Track.IsEnded)
        {
            scene.Step();
        }

        scene.Step();
        Assert.Equal(new Vector3(30f, 0f, 0f), scene.Camera.LocalPosition);
        scene.AssertHeld();
        scene.StepToTheEnd();
        scene.AssertGivenBack();
    }

    [Fact]
    public void TwoReadingsOfOneCamera_GiveItBackAtTheEndOfTheLast()
    {
        using var scene = new Stage(manual: true);
        CutsceneDirector other = scene.Rig.World.RuntimeSystems.CreateCutsceneDirector(Rate);
        scene.Play(Sequence(Shot(new Vector3(5f, 0f, 5f)), new WaitCutsceneActionData { Seconds = 0.5f }));
        scene.Step();
        other.Play(new CutsceneAsset { Name = "Other", RootAction = Sequence(Shot(new Vector3(6f, 0f, 6f)), new WaitCutsceneActionData { Seconds = 0.5f }) });
        other.Step();

        scene.StepToTheEnd();
        scene.AssertHeld();
        other.Step();
        Assert.Equal(new Vector3(6f, 0f, 6f), scene.Camera.LocalPosition);
        scene.AssertHeld();

        other.Stop();
        scene.AssertGivenBack();
    }

    [Theory]
    [InlineData(false, 0.3f)]
    [InlineData(true, 0.3f)]
    [InlineData(false, 0.2f)]
    [InlineData(true, 0.2f)]
    public void TheLastInterval_IsDrawnUpToTheLastPose_ThenThePoseGivenBackIsACut(bool sampled, float duration)
    {
        // The track ends on its last key, or keeps it for a step more: its last pose is then committed before its end.
        using var scene = new Stage(manual: false, trackJson: FormattableString.Invariant(
            $"{{\"version\": 2, \"interpolation\": \"linear\", \"duration_seconds\": {duration}, \"keys\": [{Key(0f, 10)}, {Key(0.1f, 20)}, {Key(0.2f, 30)}]}}"));
        RenderInterpolationClock clock = scene.CreateClock();
        scene.Camera.SampleCameraTrackAtRenderTime = sampled;
        scene.Track.Play();

        // The first pose is a cut too.
        Assert.Equal(10f, Drawn(clock, () => scene.Camera.Position.X), 3);
        List<(float X, Vector2 Offset)> drawn = scene.Draw(clock, 4);

        // Two intervals from key 0 to key 2, with four pictures each; then the pose of before, at once.
        for (int picture = 0; picture < 8; picture++)
        {
            Assert.Equal(10f + picture * 2.5f, drawn[picture].X, 2);
            Assert.Equal(Vector2.Zero, drawn[picture].Offset);
        }

        for (int picture = 8; picture < drawn.Count; picture++)
        {
            Assert.Equal(Base.X, drawn[picture].X, 3);
            Assert.NotEqual(Vector2.Zero, drawn[picture].Offset);
        }

        scene.AssertGivenBack();
    }

    [Fact]
    public void ADrivenTrack_IsDrawnUpToItsLastPose_ThenThePoseGivenBackIsACut()
    {
        using var scene = new Stage(manual: true, interpolation: "linear");
        RenderInterpolationClock clock = scene.CreateClock();
        scene.Director.RenderInterpolationClock = clock;
        scene.Play(Track());

        List<(float X, Vector2 Offset)> drawn = scene.Draw(clock, 6);

        float[] expected = [10f, 10f, 10f, 10f, 10f, 12.5f, 15f, 17.5f, 20f, 22.5f, 25f, 27.5f];
        for (int picture = 0; picture < drawn.Count; picture++)
        {
            bool isHeld = picture < expected.Length;
            Assert.Equal(isHeld ? expected[picture] : Base.X, drawn[picture].X, 2);
            Assert.Equal(isHeld, drawn[picture].Offset == Vector2.Zero);
        }
    }

    [Fact]
    public void AStoppedCutscene_IsACutAtOnce()
    {
        using var scene = new Stage(manual: true, interpolation: "linear");
        RenderInterpolationClock clock = scene.CreateClock();
        scene.Director.RenderInterpolationClock = clock;
        scene.Play(Track("long"));
        scene.Draw(clock, 3);

        scene.Director.Stop();

        Assert.Equal(Base.X, Drawn(clock, () => scene.Camera.Position.X), 3);
        AssertNear(Vector2.Zero, Drawn(clock, () => scene.Rig.Place(scene.Hero)), 1e-3f);
        Assert.All(scene.Draw(clock, 2), picture => Assert.Equal(Base.X, picture.X, 3));
    }

    [Fact]
    public void AWorldShiftedDuringTheCutscene_ShiftsThePoseGivenBack()
    {
        using var scene = new Stage(manual: true);
        scene.Play(Sequence(Shot(new Vector3(5f, 0f, 5f)), new WaitCutsceneActionData { Seconds = 0.5f }));
        scene.Step();
        var offset = new Vector3(100f, 0f, 0f);

        scene.Rig.World.ShiftEntities([scene.Hero, scene.Rig.CameraEntity], offset);
        scene.Director.Stop();

        Assert.Equal(Base + offset, scene.Camera.LocalPosition);
        AssertNear(Vector2.Zero, scene.Rig.Place(scene.Hero), 1e-3f);
    }

    [Theory]
    [InlineData(false, "shot")]
    [InlineData(false, "wait, shot")]
    [InlineData(false, "track")]
    [InlineData(true, "shot")]
    [InlineData(true, "wait, shot")]
    [InlineData(true, "track")]
    public void ACutsceneThatFramesTheCamera_StartedInEnded_TakesItWithoutShowingTheGameView(bool manual, string next)
    {
        using var scene = new Stage(manual);
        var eye = new Vector3(5f, 6f, 7f);
        var chosen = new Vector3(0f, 0f, 1f);
        Vector3? found = null;
        int ended = 0;
        scene.Director.Ended += (_, _) =>
        {
            if (++ended == 1)
            {
                found = scene.Camera.LocalPosition;
                scene.Play(next switch
                {
                    "shot" => Sequence(Shot(eye), new WaitCutsceneActionData { Seconds = 0.3f }),
                    "wait, shot" => Sequence(new WaitCutsceneActionData { Seconds = 0.3f }, Shot(eye), new WaitCutsceneActionData { Seconds = 0.3f }),
                    _ => Sequence(Track("second"), new WaitCutsceneActionData { Seconds = 0.3f }),
                });

                // The place the game wants the camera at after the two cutscenes, whether it says so before or after Play.
                scene.Camera.LocalPosition = chosen;
            }
        };
        scene.Play(Track());

        var seen = new List<float>();
        for (int step = 0; step < 100 && ended < 2; step++)
        {
            scene.Step();
            if (ended < 2 && scene.Camera.LocalPosition != Base)
            {
                seen.Add(scene.Camera.LocalPosition.X);
                scene.AssertHeld();
            }
            else
            {
                Assert.True(seen.Count == 0 || ended == 2, $"The game view after {string.Join(", ", seen)}.");
            }
        }

        Assert.Equal(2, ended);
        Assert.Equal(Base, found);
        Assert.Equal(next == "track" ? 120f : 5f, seen[^1]);
        Assert.DoesNotContain(chosen.X, seen);
        Assert.Equal(chosen, scene.Camera.LocalPosition);
        AssertNear(Vector2.Zero, scene.Rig.Place(scene.Hero), 1e-3f);
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void ASoftShotOfTheNextCutscene_LeavesFromTheLastPoseOfTheOneBefore(bool manual)
    {
        using var scene = new Stage(manual);
        CameraShotCutsceneActionData soft = Shot(new Vector3(40f, 0f, 0f));
        soft.Eye.Transition.Curve = CameraShotCurve.Linear;
        soft.Eye.Transition.Seconds = 1f;
        bool isNext = false;
        scene.Director.Ended += (_, _) =>
        {
            if (!isNext)
            {
                isNext = true;
                scene.Play(Sequence(soft));
            }
        };
        scene.Play(Track());

        float last = 0f;
        while (scene.IsPlaying)
        {
            scene.Step();
            if (isNext && scene.IsPlaying)
            {
                Assert.InRange(scene.Camera.LocalPosition.X, MathF.Max(30f, last), 40f);
                last = scene.Camera.LocalPosition.X;
            }
        }

        Assert.True(last > 38f, $"{last}");
        scene.AssertGivenBack();
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void ACutsceneWithoutTheCamera_StartedInEnded_LeavesTheGameView(bool manual)
    {
        using var scene = new Stage(manual);
        int ended = 0;
        scene.Director.Ended += (_, _) =>
        {
            if (++ended == 1)
            {
                scene.Play(new WaitCutsceneActionData { Seconds = 0.3f });
            }
        };
        scene.Play(Track());
        while (ended == 0)
        {
            scene.Step();
        }

        while (ended == 1)
        {
            scene.AssertGivenBack();
            scene.Step();
        }

        scene.AssertGivenBack();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ACutsceneThatReplacesAnother_OrPlaysOnAnotherDirector_KeepsThePictureToo(bool manual, bool isOther)
    {
        using var scene = new Stage(manual);
        CutsceneDirector other = scene.Rig.World.RuntimeSystems.CreateCutsceneDirector();
        var next = new CutsceneAsset
        {
            Name = "Next",
            RootAction = Sequence(new WaitCutsceneActionData { Seconds = 0.3f }, Shot(new Vector3(5f, 6f, 7f)), new WaitCutsceneActionData { Seconds = 0.3f }),
        };
        CutsceneDirector player = isOther ? other : scene.Director;
        if (isOther)
        {
            scene.Director.Ended += (_, _) => other.Play(next);
        }

        scene.Play(Track("long"));
        scene.Step();
        scene.Step();
        Vector3 shown = scene.Camera.LocalPosition;
        Assert.NotEqual(Base, shown);
        int cuts = scene.Camera.CutCount;
        if (isOther)
        {
            scene.Director.Stop();
        }
        else
        {
            scene.Director.Play(next);
        }

        Assert.Equal(shown, scene.Camera.LocalPosition);
        Assert.Equal(cuts, scene.Camera.CutCount);
        scene.AssertHeld();
        while (player.GetDebugSnapshot().State == CutsceneRuntimeState.Playing)
        {
            Assert.True(scene.Camera.LocalPosition == shown || scene.Camera.LocalPosition == new Vector3(5f, 6f, 7f));
            scene.AssertHeld();
            scene.Step();
        }

        Assert.False(scene.Track.IsPlaying);
        scene.AssertGivenBack();
    }

    [Theory]
    [InlineData(false, "stop")]
    [InlineData(false, "invalid")]
    [InlineData(true, "stop")]
    [InlineData(true, "invalid")]
    public void ANextCutsceneThatDoesNotRun_LeavesTheGameView(bool manual, string how)
    {
        using var scene = new Stage(manual);
        bool isNext = false;
        scene.Director.Ended += (_, _) =>
        {
            if (!isNext)
            {
                isNext = true;
                scene.Director.Play(new CutsceneAsset { Name = "Next", RootAction = how == "stop" ? Sequence(Track("long")) : Sequence(Track(track: "")) });
                scene.Director.Stop();
            }
        };
        scene.Play(Track());
        while (!isNext)
        {
            scene.Step();
        }

        scene.AssertGivenBack();
        scene.Step();
        scene.AssertGivenBack();
    }

    [Theory]
    [MemberData(nameof(Clocks))]
    public void AWorldShiftedBetweenTwoCutscenes_ShiftsTheKeptPicture(bool manual)
    {
        using var scene = new Stage(manual);
        var offset = new Vector3(100f, 0f, 0f);
        bool isNext = false;
        scene.Director.Ended += (_, _) =>
        {
            if (!isNext)
            {
                isNext = true;
                scene.Play(Sequence(new WaitCutsceneActionData { Seconds = 0.3f }, Shot(new Vector3(105f, 6f, 7f))));
                scene.Rig.World.ShiftEntities([scene.Hero, scene.Rig.CameraEntity], offset);
            }
        };
        scene.Play(Track());
        while (!isNext)
        {
            scene.Step();
        }

        Assert.Equal(130f, scene.Camera.LocalPosition.X);
        scene.StepToTheEnd();
        Assert.Equal(Base + offset, scene.Camera.LocalPosition);
    }

    [Theory]
    [InlineData(true, "linear")]
    [InlineData(false, "linear")]
    [InlineData(false, "step")]
    public void TwoChainedCutscenes_AreDrawnWithoutTheGameViewBetween(bool sampled, string interpolation)
    {
        using var scene = new Stage(manual: false, interpolation);
        scene.Camera.SampleCameraTrackAtRenderTime = sampled;
        RenderInterpolationClock clock = scene.CreateClock();
        bool isNext = false;
        scene.Director.Ended += (_, _) =>
        {
            if (!isNext)
            {
                isNext = true;
                scene.Play(Sequence(new WaitCutsceneActionData { Seconds = 0.3f }, Shot(new Vector3(50f, 6f, 7f)), new WaitCutsceneActionData { Seconds = 0.3f }));
            }
        };
        scene.Play(Track());

        List<(float X, Vector2 Offset)> drawn = scene.Draw(clock, 14);

        int first = drawn.FindIndex(picture => picture.X >= 10f);
        int last = drawn.FindLastIndex(picture => picture.X >= 10f);
        Assert.Equal(50f, drawn[last].X);
        for (int index = first + 1; index <= last; index++)
        {
            // Up to the last key, then on it, then to the shot.
            Assert.True(drawn[index].X >= drawn[index - 1].X - 1e-3f, $"picture {index}: {string.Join(" ", drawn.Select(picture => picture.X))}");
            Assert.Equal(Vector2.Zero, drawn[index].Offset);
        }

        Assert.Contains(drawn, picture => MathF.Abs(picture.X - 30f) < 1e-3f);
        Assert.Equal(Base.X, drawn[^1].X);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoChainedCutscenesOfStepsOfTheGame_AreDrawnWithoutTheGameViewBetween(bool sampled)
    {
        using var scene = new Stage(manual: true, "linear");
        scene.Camera.SampleCameraTrackAtRenderTime = sampled;
        RenderInterpolationClock clock = scene.CreateClock();
        scene.Director.RenderInterpolationClock = clock;
        bool isNext = false;
        scene.Director.Ended += (_, _) =>
        {
            if (!isNext)
            {
                isNext = true;
                scene.Play(Sequence(Track("second"), new WaitCutsceneActionData { Seconds = 0.3f }));
            }
        };
        scene.Play(Track());

        List<(float X, Vector2 Offset)> drawn = scene.Draw(clock, 14);

        int first = drawn.FindIndex(picture => picture.X >= 10f);
        int last = drawn.FindLastIndex(picture => picture.X >= 10f);
        for (int index = first + 1; index <= last; index++)
        {
            Assert.True(drawn[index].X >= drawn[index - 1].X - 1e-3f, $"picture {index}: {string.Join(" ", drawn.Select(picture => picture.X))}");
            Assert.Equal(Vector2.Zero, drawn[index].Offset);
        }

        Assert.Equal(120f, drawn[last].X, 1e-2f);
        Assert.Equal(Base.X, drawn[^1].X);
    }

    private static string Key(float seconds, int x)
        => FormattableString.Invariant($"{{\"time_seconds\": {seconds}, \"position\": [{x}, 0, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": 0.5}}");

    private const string TrackName = CameraTrackTestRig.TrackName;

    private static PlayCameraTrackCutsceneActionData Track(string track = TrackName, string entity = "Camera")
        => new() { EntityName = entity, TrackName = track };

    private static CameraShotCutsceneActionData Shot(Vector3 eye)
        => new()
        {
            EntityName = "Camera",
            Eye = new CameraShotPointData { Position = eye },
            Focus = new CameraShotPointData { Position = new Vector3(0f, 0f, -20f) },
        };

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    /// <summary>A camera that follows the hero, and a director on the clock of the world or on one the test advances.</summary>
    private sealed class Stage : IDisposable
    {
        private readonly bool _manual;

        public Stage(bool manual, string interpolation = "step", string trackJson = null)
        {
            _manual = manual;
            Rig = new PictureFollowTestRig(trackJson ?? CameraTrackTestRig.TrackJson([0, 1, 2], interpolation), track: TrackName);
            Rig.Tracks.AddTrack("second", CameraTrackTestRig.TrackJson([10, 11], interpolation).Replace("\"frame\": 1", "\"frame\": "));
            Rig.Tracks.AddTrack("long", CameraTrackTestRig.TrackJson([.. Enumerable.Range(0, 12)], interpolation));
            Hero = Rig.AddEntity("hero", 0.5f);
            Camera.LocalPosition = Base;
            Camera.LocalOrientation = BaseOrientation;
            Camera.NearPlane = 0.5f;
            Camera.FarPlane = 300f;
            Director = manual ? Rig.World.RuntimeSystems.CreateCutsceneDirector(Rate) : Rig.World.RuntimeSystems.CutsceneDirector;
            Rig.World.Update(Frame);
        }

        public PictureFollowTestRig Rig { get; }

        public Entity Hero { get; }

        public PerspectiveCameraComponent Camera => Rig.Camera;

        public CameraTrackComponent Track => Rig.Track;

        public CutsceneDirector Director { get; }

        public bool IsPlaying => Director.GetDebugSnapshot().State == CutsceneRuntimeState.Playing;

        public void Dispose() => Rig.Dispose();

        public void Play(CutsceneActionData root)
        {
            Director.Play(new CutsceneAsset { Name = "Scene", RootAction = root });
            Assert.True(IsPlaying, string.Join(", ", Director.GetDebugSnapshot().ValidationMessages.Select(message => message.Message)));
        }

        public void Step()
        {
            if (_manual)
            {
                Director.Step();
            }

            Rig.World.Update(Frame);
        }

        public void StepToTheEnd()
        {
            for (int step = 0; step < 100 && IsPlaying; step++)
            {
                Step();
            }

            Assert.Equal(CutsceneRuntimeState.Completed, Director.GetDebugSnapshot().State);
        }

        public void AssertHeld() => Assert.Equal(Vector2.Zero, Camera.ShownPictureOffset);

        public void AssertGivenBack()
        {
            Assert.Equal(Base, Camera.LocalPosition);
            Assert.Equal(BaseOrientation, Camera.LocalOrientation);
            Assert.Equal(MathHelper.PiOver2, Camera.FieldOfView);
            Assert.Equal(0.5f, Camera.NearPlane);
            Assert.Equal(300f, Camera.FarPlane);
            if (!Rig.Follow.HasBounds)
            {
                AssertNear(Vector2.Zero, Rig.Place(Hero), 1e-3f);
            }
        }

        public RenderInterpolationClock CreateClock()
        {
            RenderInterpolationClock clock = Rig.World.RuntimeSystems.CreateRenderInterpolationClock(Frame);
            clock.AdvancesWithWorld = false;
            Camera.AttachRenderInterpolation(clock);
            clock.Commit();
            clock.Advance(Frame);
            return clock;
        }

        /// <summary>Where the camera is drawn and the offset of the picture, at four pictures for each step.</summary>
        public List<(float X, Vector2 Offset)> Draw(RenderInterpolationClock clock, int steps)
        {
            var drawn = new List<(float, Vector2)>();
            for (int step = 0; step < steps; step++)
            {
                Step();
                clock.Commit();
                for (int picture = 0; picture < 4; picture++)
                {
                    drawn.Add(Drawn(clock, () => (Camera.Position.X, Camera.ShownPictureOffset)));
                    clock.Advance(1d / Rate / 4d);
                }
            }

            return drawn;
        }
    }
}
