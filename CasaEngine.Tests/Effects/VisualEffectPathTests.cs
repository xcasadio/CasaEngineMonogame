using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>An effect element that goes from one anchor to another (ADR-0411).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static VisualEffectMeshElement Travelling(Fixture fixture, EffectAnchorData from, EffectAnchorData to, EffectPathData way = null, double? end = null)
    {
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, end);
        mesh.Anchor = from;
        mesh.EndAnchor = to;
        mesh.Path = way;
        return mesh;
    }

    private static EffectAnchorData At(float x, float y = 0f, float z = 0f) => new() { Position = new Vector3(x, y, z) };

    private static SceneComponent Play(CutsceneDirector director, Fixture fixture, VisualEffectAsset effect)
    {
        Assert.True(director.PlayEffect(effect) > 0, director.LastEffectFailure);
        return Assert.Single(fixture.Elements()).RootComponent!;
    }

    private static void Steps(CutsceneDirector director, int count)
    {
        for (int step = 0; step < count; step++)
        {
            director.Step();
        }
    }

    [Fact]
    public void WithoutTrackOrSpeed_TheElementTravelsOverItsLife()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        VisualEffectMeshElement mesh = Travelling(fixture, At(1f), At(9f, 8f));
        mesh.StartSeconds = 0.5;
        mesh.EndSeconds = 2.5;
        SceneComponent root = Play(director, fixture, Effect(4.0, mesh));

        Steps(director, 2);
        for (int step = 0; step < 8; step++)
        {
            AssertNear(new Vector3(1f + step, step, 0f), root.LocalPosition);
            director.Step();
        }

        Assert.Empty(fixture.Elements().Where(entity => !entity.ToBeRemoved));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMovingTarget_IsReachedWhereItIs_OrWhereItWasAtTheStart(bool follow)
    {
        var fixture = new Fixture();
        SkinnedMeshComponent foe = fixture.AddActor("Foe", new Vector3(4f, 0f, 0f));
        CutsceneDirector director = fixture.Director();
        VisualEffectMeshElement mesh = Travelling(fixture, At(0f), new EffectAnchorData { Target = "Foe", Follow = follow });
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.PathProgress, Number(EffectTrackInterpolation.Linear, (0.0, 0f), (1.0, 1f))));
        SceneComponent root = Play(director, fixture, Effect(3.0, mesh));

        foe.LocalPosition = new Vector3(4f, 6f, 0f);
        Steps(director, 2);
        AssertNear(new Vector3(2f, follow ? 3f : 0f, 0f), root.LocalPosition);

        foe.LocalPosition = new Vector3(4f, 8f, 0f);
        Steps(director, 2);
        AssertNear(new Vector3(4f, follow ? 8f : 0f, 0f), root.LocalPosition);
    }

    [Fact]
    public void AGroup_IsReachedAtTheCentreOfItsRoots()
    {
        var fixture = new Fixture();
        fixture.AddActor("A", new Vector3(3f, 0f, 0f));
        fixture.AddActor("B", new Vector3(6f, 3f, 0f));
        fixture.AddActor("C", new Vector3(0f, 0f, 9f));
        CutsceneDirector director = fixture.Director();
        VisualEffectMeshElement mesh = Travelling(fixture, At(0f), new EffectAnchorData { Targets = { "A", "B", "C" } }, new EffectPathData { Speed = 1000f });
        SceneComponent root = Play(director, fixture, Effect(3.0, mesh));

        director.Step();
        AssertNear(new Vector3(3f, 1f, 3f), root.LocalPosition);
    }

    [Theory]
    [InlineData(EffectBonePoseSample.CurrentLogicalPose)]
    [InlineData(EffectBonePoseSample.StepStart)]
    public void OneProgressKeyOfAHalf_StaysMidwayBetweenTwoBonesOfOneEntity(EffectBonePoseSample sample)
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(1f, 2f, 3f));
        SkeletonPoseLocal pose = actor.CurrentModelPose.Skeleton.CreateLocalBindPose();
        SetHandPose(actor, pose, new Vector3(2f, 0f, 0f), Vector3.UnitX);
        CutsceneDirector director = fixture.Director();
        VisualEffectMeshElement mesh = Travelling(fixture,
            new EffectAnchorData { Target = "Actor", Bone = "Root", BonePoseSample = sample },
            new EffectAnchorData { Target = "Actor", Bone = "Hand", BonePoseSample = sample });
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.PathProgress, Number(EffectTrackInterpolation.Linear, (0.0, 0.5f))));
        SceneComponent root = Play(director, fixture, Effect(3.0, mesh));
        AssertNear(new Vector3(2f, 2f, 3f), root.LocalPosition);

        SetHandPose(actor, pose, new Vector3(0f, 6f, 0f), Vector3.UnitX);
        director.Step();
        AssertNear(new Vector3(1f, 5f, 3f), root.LocalPosition);
    }

    [Fact]
    public void AtASpeed_TheArrivalIsAtTheTimeSetAtTheStart_EvenWhenTheTargetFlees()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent foe = fixture.AddActor("Foe", new Vector3(6f, 0f, 0f));
        CutsceneDirector director = fixture.Director();
        SceneComponent root = Play(director, fixture,
            Effect(3.0, Travelling(fixture, At(0f), new EffectAnchorData { Target = "Foe" }, new EffectPathData { Speed = 12f })));
        AssertNear(Vector3.Zero, root.LocalPosition);

        // 6 m at 12 m/s are half a second, two steps at this rate.
        foe.LocalPosition = new Vector3(60f, 0f, 0f);
        director.Step();
        AssertNear(new Vector3(30f, 0f, 0f), root.LocalPosition);
        director.Step();
        AssertNear(new Vector3(60f, 0f, 0f), root.LocalPosition);

        // Held at the arrival, which it keeps following.
        foe.LocalPosition = new Vector3(7f, 0f, 0f);
        director.Step();
        AssertNear(new Vector3(7f, 0f, 0f), root.LocalPosition);
    }

    [Fact]
    public void AtArrivalEnd_EndsTheElementOnTheFirstStepItIsThere()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        SceneComponent root = Play(director, fixture,
            Effect(3.0, Travelling(fixture, At(0f), At(6f), new EffectPathData { Speed = 12f, AtArrival = EffectPathArrival.End })));

        director.Step();
        Assert.False(root.Owner!.ToBeRemoved);
        director.Step();
        Assert.True(root.Owner.ToBeRemoved);
    }

    [Fact]
    public void TwoAnchorsAtTheSamePlace_AreAnArrivalAtOnce_WithoutAnyNonFiniteValue()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        var way = new EffectPathData
        {
            Speed = 12f,
            Orient = EffectPathOrientation.Along,
            Arc = new EffectPathArcData { Up = 2f },
            Wave = new EffectPathWaveData { Side = 1f, FrequencyHz = 1f, Taper = true },
        };
        SceneComponent root = Play(director, fixture, Effect(3.0, Travelling(fixture, At(1f, 2f, 3f), At(1f, 2f, 3f), way)));
        for (int step = 0; step < 4; step++)
        {
            AssertNear(new Vector3(1f, 2f, 3f), root.LocalPosition);
            Assert.True(float.IsFinite(root.LocalOrientation.LengthSquared()));
            director.Step();
        }
    }

    [Theory]
    [InlineData(4)]
    [InlineData(15)]
    [InlineData(60)]
    public void AtEveryRate_ThePlaceDependsOnTheTimeOnly(int rate)
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.World.RuntimeSystems.CreateCutsceneDirector(rate);
        var way = new EffectPathData { Speed = 4f, Arc = new EffectPathArcData { Up = 2f }, Wave = new EffectPathWaveData { Side = 0.5f, FrequencyHz = 0.25f } };
        SceneComponent root = Play(director, fixture, Effect(4.0, Travelling(fixture, At(0f), At(8f), way)));

        // After one second: half way, the top of the arc, and the top of the wave, to the right (+Z) of an arrival along +X.
        Steps(director, rate);
        AssertNear(new Vector3(4f, 2f, 0.5f), root.LocalPosition);
        Steps(director, rate);
        AssertNear(new Vector3(8f, 0f, 0f), root.LocalPosition);
    }

    [Fact]
    public void OnElapsedTime_ThePathIsTheSame()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.World.CutsceneDirector;
        SceneComponent root = Play(director, fixture, Effect(2.0, Travelling(fixture, At(0f), At(8f))));

        director.AdvanceEffects(0.5f);
        AssertNear(new Vector3(2f, 0f, 0f), root.LocalPosition);
        director.AdvanceEffects(0.75f);
        AssertNear(new Vector3(5f, 0f, 0f), root.LocalPosition);
    }

    [Fact]
    public void AParameter_ScalesTheArcAndTheWave()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        var way = new EffectPathData
        {
            Arc = new EffectPathArcData { Up = 2f, ScaleByParameter = "curve" },
            Wave = new EffectPathWaveData { Up = 1f, FrequencyHz = 1f, PhaseDegrees = 90f, ScaleByParameter = "swing" },
        };
        VisualEffectMeshElement mesh = Travelling(fixture, At(0f), At(8f), way);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.PathProgress, Number(EffectTrackInterpolation.Linear, (0.0, 0.5f))));
        VisualEffectAsset effect = Effect(2.0, mesh);
        effect.Parameters.Add(new VisualEffectParameter { Name = "curve", DefaultValue = 1f });
        effect.Parameters.Add(new VisualEffectParameter { Name = "swing", DefaultValue = 0f });
        Assert.True(director.PlayEffect(effect, parameters: new Dictionary<string, float> { ["curve"] = -1.5f, ["swing"] = 0.25f }) > 0, director.LastEffectFailure);

        AssertNear(new Vector3(4f, -2.75f, 0f), Assert.Single(fixture.Elements()).RootComponent!.LocalPosition);
    }

    [Fact]
    public void ThePositionTrack_IsAddedInTheAxesOfTheFirstAnchor()
    {
        var fixture = new Fixture();
        fixture.EnterRoot("Hero", new StaticModelComponent { LocalOrientation = QuarterYaw });
        CutsceneDirector director = fixture.Director();
        VisualEffectMeshElement mesh = Travelling(fixture, new EffectAnchorData { Target = "Hero", OffsetInBoneSpace = true }, At(8f), end: 2.0);
        WithPosition(mesh, PositionTrack((0.0, new Vector3(0f, 0f, 0.5f))));
        SceneComponent root = Play(director, fixture, Effect(2.0, mesh));

        director.Step();
        AssertNear(new Vector3(1.5f, 0f, 0f), root.LocalPosition);
    }

    [Fact]
    public void Along_PointsTheModelUpTheArcThenDown_AfterItsOwnRotation()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        VisualEffectMeshElement mesh = Travelling(fixture, At(0f), At(8f),
            new EffectPathData { Orient = EffectPathOrientation.Along, Arc = new EffectPathArcData { Up = 2f } });
        mesh.RotationDegrees = new Vector3(0f, 0f, 90f);
        var turn = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        turn.AddVectorKey(0.0, Vector3.Zero);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, turn));
        SceneComponent root = Play(director, fixture, Effect(2.0, mesh));

        Assert.True(Forward().Y > 0.5f);
        Steps(director, 4);
        AssertNear(Vector3.UnitX, Forward());
        // The own quarter turn about the axis of the model laid its top on its left side.
        AssertNear(-Vector3.UnitZ, Vector3.Transform(Vector3.Up, root.LocalOrientation));
        Steps(director, 3);
        Assert.True(Forward().Y < -0.5f);

        Vector3 Forward() => Vector3.Transform(Vector3.Forward, root.LocalOrientation);
    }

    [Fact]
    public void Particles_TravelWithTheirEmission_AndThoseOfTheWorldStayBehind()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        ParticleEmitterDefinition emitter = Emitter(Rate);
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Point;
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        VisualEffectParticlesElement particles = fixture.Particles(emitter);
        particles.EndAnchor = At(8f);
        particles.Path = new EffectPathData { Orient = EffectPathOrientation.Along };
        Play(director, fixture, Effect(2.0, particles));
        Steps(director, 4);

        ParticleEmitterRuntime runtime = Assert.Single(GetEmitters(fixture));
        AssertNear(new Vector3(4f, 0f, 0f), runtime.WorldMatrix.Translation);
        AssertNear(Vector3.UnitX, Vector3.Transform(Vector3.Forward, runtime.WorldEmissionRotation!.Value));
        float[] places = runtime.AliveParticleIndices.ToArray().Select(index => runtime.Particles[index].Position.X).Order().ToArray();
        Assert.True(places.Length >= 3, string.Join(", ", places));
        Assert.Equal(places, places.Distinct());
        Assert.All(places, place => Assert.InRange(place, 0f, 4f));
    }

    [Fact]
    public void AnArrivalUnreadableAtTheStart_HoldsTheElementBack_ThenThePathStartsFromThere()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent foe = fixture.AddActor("Foe", new Vector3(6f, 0f, 0f));
        Entity foeEntity = foe.Owner!;
        CutsceneDirector director = fixture.Director();
        VisualEffectMeshElement mesh = Travelling(fixture, At(0f), new EffectAnchorData { Target = "Foe", Follow = false }, new EffectPathData { Speed = 12f });
        mesh.StartSeconds = 0.25;
        var logger = new AnchorWarningLogger();
        Logs.AddLogger(logger);
        try
        {
            SceneComponent root = Play(director, fixture, Effect(4.0, mesh));
            fixture.World.Entities.Remove(foeEntity);
            Steps(director, 3);
            Assert.False(root.Owner!.IsVisible);
            Assert.False(root.Owner.IsEnabled);

            fixture.World.Entities.Add(foeEntity);
            director.Step();
            Assert.True(root.Owner.IsVisible);
            AssertNear(Vector3.Zero, root.LocalPosition);
            director.Step();
            AssertNear(new Vector3(3f, 0f, 0f), root.LocalPosition);

            // Read once: a target that leaves later does not stop it.
            fixture.World.Entities.Remove(foeEntity);
            director.Step();
            AssertNear(new Vector3(6f, 0f, 0f), root.LocalPosition);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        string warning = Assert.Single(logger.Warnings);
        Assert.Contains("end_anchor, the anchor entity 'Foe' cannot be read", warning, StringComparison.Ordinal);
        Assert.Contains("until both ends of its path are read", warning, StringComparison.Ordinal);
    }

    [Fact]
    public void ALostArrival_KeepsItsLastPlace()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent foe = fixture.AddActor("Foe", new Vector3(8f, 0f, 0f));
        CutsceneDirector director = fixture.Director();
        SceneComponent root = Play(director, fixture, Effect(2.0, Travelling(fixture, At(0f), new EffectAnchorData { Target = "Foe" })));
        fixture.World.Entities.Remove(foe.Owner!);
        Steps(director, 5);
        AssertNear(new Vector3(5f, 0f, 0f), root.LocalPosition);
    }

    [Fact]
    public void WhatAPathRefusesOfTheAnchorOfTheAction_IsRefusedAtTheLaunch_WithTheNameOfTheElement()
    {
        var fixture = new Fixture();
        fixture.AddActor("Hero");
        CutsceneDirector director = fixture.Director();
        VisualEffectMeshElement mesh = Travelling(fixture, null, At(8f), new EffectPathData { Orient = EffectPathOrientation.Along });
        mesh.Name = "Bolt";

        Assert.Equal(0, director.PlayEffect(Effect(2.0, mesh), new EffectAnchorData { Camera = new EffectCameraAnchorData { Distance = 1f } }));
        Assert.Contains("mesh 'Bolt'", director.LastEffectFailure, StringComparison.Ordinal);
        Assert.Contains("the frame of a camera has no place in the world", director.LastEffectFailure, StringComparison.Ordinal);

        Assert.Equal(0, director.PlayEffect(Effect(2.0, mesh), new EffectAnchorData { Target = "Hero", InheritBoneRotation = true }));
        Assert.Contains("mesh 'Bolt'", director.LastEffectFailure, StringComparison.Ordinal);
        Assert.Contains("path.orient along is exclusive with inherit_bone_rotation", director.LastEffectFailure, StringComparison.Ordinal);

        Assert.Equal(0, director.PlayEffect(Effect(2.0, Travelling(fixture, At(0f), new EffectAnchorData { Target = "Nobody" }))));
        Assert.Contains("end_anchor: ", director.LastEffectFailure, StringComparison.Ordinal);
        Assert.Empty(fixture.Elements().Where(entity => !entity.ToBeRemoved));
    }

    [Fact]
    public void AStepOnAPath_AllocatesNothing()
    {
        var fixture = new Fixture();
        fixture.AddActor("Actor");
        fixture.AddActor("Foe", new Vector3(8f, 0f, 0f));
        CutsceneDirector director = fixture.Director();
        var way = new EffectPathData
        {
            Orient = EffectPathOrientation.Along,
            Arc = new EffectPathArcData { Up = 2f },
            Wave = new EffectPathWaveData { Side = 1f, FrequencyHz = 1f },
        };
        VisualEffectMeshElement mesh = Travelling(fixture, new EffectAnchorData { Target = "Actor", Bone = "Hand" }, new EffectAnchorData { Targets = { "Foe", "Actor" } }, way);
        WithPosition(mesh, PositionTrack((0.0, Vector3.Zero), (100.0, Vector3.UnitY)));
        Play(director, fixture, Effect(100.0, mesh));
        Steps(director, 4);

        long before = AllocationWindow.Start();
        Steps(director, 200);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}

/// <summary>A path drawn at the render time of a clock (ADR-0378, ADR-0411).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectPathRenderClockTests
{
    private const int Rate = VisualEffectRenderClockBaselineTests.Rate;

    private static EffectAnchorData At(float x) => new() { Position = new Vector3(x, 0f, 0f) };

    private static float DrawnX(VisualEffectRenderClockTests.TrackedScene scene, SceneComponent root)
    {
        float drawn = float.NaN;
        scene.Drawn(() =>
        {
            Assert.True(((StaticModelComponent)root).EffectDraw.IsDrawn);
            drawn = root.WorldMatrixWithScale.Translation.X;
        });
        return drawn;
    }

    private static void AssertGlidesToTheArrival(VisualEffectRenderClockTests.TrackedScene scene, SceneComponent root)
    {
        double interval = scene.Clock.IntervalSeconds;
        Assert.Equal(5.25f, DrawnX(scene, root), 4);
        scene.Clock.Advance(interval / 2d);
        Assert.Equal(5.625f, DrawnX(scene, root), 4);
        scene.Clock.Advance(interval * 0.49d);
        Assert.InRange(DrawnX(scene, root), 5.98f, 6f);
        scene.Clock.Advance(interval * 0.01d);
        scene.Drawn(() => Assert.False(((StaticModelComponent)root).EffectDraw.IsDrawn));
        Assert.Equal(6f, root.LocalPosition.X, 5);
    }

    [Theory]
    [InlineData("element")]
    [InlineData("effect")]
    [InlineData("arrival")]
    public void InTheLastInterval_TheElementIsDrawnUpToTheArrival(string ending)
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene(directorHasClock: true);
        VisualEffectMeshElement mesh = scene.Mesh(start: 0, end: ending == "element" ? 8 : null, At(0f));
        mesh.EndAnchor = At(6f);
        if (ending == "arrival")
        {
            // Six metres in eight steps.
            mesh.Path = new EffectPathData { Speed = 6f * Rate / 8f, AtArrival = EffectPathArrival.End };
        }

        Assert.True(scene.Director.PlayEffect(scene.Effect(ending == "effect" ? 8 : 100, mesh)) > 0, scene.Director.LastEffectFailure);
        SceneComponent root = scene.Element(0).RootComponent!;
        for (int step = 0; step < 8; step++)
        {
            scene.Frame();
        }

        AssertGlidesToTheArrival(scene, root);
    }

    [Fact]
    public void APlayThatWaitsForTheEffect_LetsItArriveToo()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene(directorHasClock: true);
        VisualEffectMeshElement mesh = scene.Mesh(start: 0, end: null, At(0f));
        mesh.EndAnchor = At(6f);
        Guid effectId = scene.Fixture.Add(scene.Effect(8, mesh), "bolt");
        CutsceneRuntimeState? ended = null;
        scene.Director.Ended += (_, args) => ended = args.State;
        scene.Director.Play(new CutsceneAsset { Name = "waits", RootAction = new PlayEffectCutsceneActionData { EffectAssetId = effectId, Wait = true } });
        scene.Frame();
        SceneComponent root = scene.Element(0).RootComponent!;
        for (int step = 0; step < 20 && ended == null; step++)
        {
            scene.Frame();
        }

        Assert.Equal(CutsceneRuntimeState.Completed, ended);
        AssertGlidesToTheArrival(scene, root);
    }

    [Fact]
    public void AnEffectStoppedOnTheWay_DoesNotJumpToTheArrival()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene(directorHasClock: true);
        VisualEffectMeshElement mesh = scene.Mesh(start: 0, end: null, At(0f));
        mesh.EndAnchor = At(6f);
        Guid effectId = scene.Fixture.Add(scene.Effect(8, mesh), "bolt");
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new PlayEffectCutsceneActionData { EffectAssetId = effectId, Wait = false });
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 4f / Rate });
        CutsceneRuntimeState? ended = null;
        scene.Director.Ended += (_, args) => ended = args.State;
        scene.Director.Play(new CutsceneAsset { Name = "cuts", RootAction = sequence });
        scene.Frame();
        SceneComponent root = scene.Element(0).RootComponent!;
        for (int step = 0; step < 20 && ended == null; step++)
        {
            scene.Frame();
        }

        Assert.Equal(CutsceneRuntimeState.Completed, ended);
        Assert.InRange(root.LocalPosition.X, 1.5f, 3.75f);
    }

    [Fact]
    public void TheClock_IsTheOneTheTwoAnchorsShare_AFixedOneHavingNone()
    {
        var common = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectMeshElement fromPoint = common.Mesh(start: 0, end: null, At(0f));
        fromPoint.EndAnchor = new EffectAnchorData { Target = "Body" };
        Assert.Same(common.Clock, common.PlayOne(fromPoint).RootComponent!.RenderInterpolationClock);

        var mixed = new VisualEffectRenderClockTests.TrackedScene();
        var directorClock = mixed.Fixture.World.RuntimeSystems.CreateRenderInterpolationClock(1f / Rate);
        mixed.Director.RenderInterpolationClock = directorClock;
        mixed.Fixture.AddBody("Second", Vector3.Zero);
        VisualEffectMeshElement between = mixed.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" });
        between.EndAnchor = new EffectAnchorData { Target = "Second" };
        Assert.Same(directorClock, mixed.PlayOne(between).RootComponent!.RenderInterpolationClock);
    }
}
