using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Cutscenes;
using CasaEngine.Tests.Effects;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.EditorServices.Effects;

/// <summary>The preview of a visual effect in the editor (ADR-0351): play, pause, one step, restart, loop and cadence.</summary>
public sealed class VisualEffectPreviewPlaybackTests
{
    private const int Rate = 4;

    [Fact]
    public void Sample_ContainsAValidEffectAndTheTargetedSoldierHierarchy()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "CasaEngine.MonoGame.sln")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        string sample = Path.Combine(root!.FullName, "Projects", "SkinnedAnimationSample");
        var entity = new Entity();
        entity.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, "Entities", "SoldierHierarchy.entity"))));
        var rig = Assert.Single(entity.Children);
        var soldier = Assert.Single(rig.Children);
        Assert.Equal("Rig", rig.Name);
        Assert.Equal("Soldier", soldier.Name);
        Assert.Equal(Guid.Parse("9c8d225a-99d2-4102-9fd2-b4e73ecba8cf"), Assert.IsType<SkinnedMeshComponent>(soldier.RootComponent).SkinnedMeshAssetId);

        var effect = new VisualEffectAsset();
        effect.Load(JObject.Parse(File.ReadAllText(Path.Combine(sample, "Effects", "SoldierFade.vfx"))));
        var validation = VisualEffectValidator.Validate(effect);
        Assert.True(validation.IsValid, string.Join("; ", validation.Errors));
        var bound = Assert.IsType<VisualEffectBoundMeshesElement>(Assert.Single(effect.Elements));
        Assert.Equal("Rig/Soldier", bound.ChildPath);
        Assert.Equal("$actor", bound.Target);
    }

    [Fact]
    public void SavedStandIn_SpawnsItsChildrenAndTargetsOnlyTheLoadedMesh()
    {
        using var fixture = new Fixture();
        Guid meshId = fixture.AddSkinnedMesh();
        var source = new Entity { Name = "Stand-in", RootComponent = new StaticModelComponent { LocalPosition = new Vector3(3, 0, 0) } };
        var rig = new Entity { Name = "Rig", RootComponent = new StaticModelComponent() };
        rig.AddChild(new Entity { Name = "Lamp", RootComponent = new SkinnedMeshComponent { SkinnedMeshAssetId = meshId, LocalPosition = new Vector3(2, 0, 0) } });
        source.AddChild(rig);
        Guid standInId = fixture.SaveEntity(source);
        var incomplete = new Entity { Name = "Incomplete", RootComponent = new StaticModelComponent() };
        incomplete.AddChild(new Entity { Name = "Rig", RootComponent = new StaticModelComponent() });
        Guid incompleteId = fixture.SaveEntity(incomplete);

        var standIn = fixture.World.SpawnEntity<Entity>(standInId);
        var other = fixture.World.SpawnEntity<Entity>(standInId);
        fixture.World.Update(0f);
        var lamp = Assert.IsType<SkinnedMeshComponent>(Assert.Single(Assert.Single(standIn.Children).Children).RootComponent);
        var otherLamp = Assert.IsType<SkinnedMeshComponent>(Assert.Single(Assert.Single(other.Children).Children).RootComponent);
        Assert.NotSame(lamp, otherLamp);
        Assert.Equal(meshId, lamp.SkinnedMeshAssetId);
        Assert.NotNull(lamp.SkinnedMesh?.RiggedModel);
        Assert.Same(lamp.SkinnedMesh, otherLamp.SkinnedMesh);

        var effect = fixture.Effect(1.0);
        Assert.IsType<VisualEffectMeshElement>(effect.Elements[0]).Anchor = new EffectAnchorData { Target = "$anchor", ChildPath = "Rig/Lamp" };
        var opacity = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Step);
        opacity.AddNumberKey(0, 0.25f);
        var bound = new VisualEffectBoundMeshesElement { Target = "$body", ChildPath = "Rig/Lamp" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, opacity));
        effect.Elements.Add(bound);
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Target = standIn };
        Assert.True(playback.Start(effect), playback.Failure);
        Assert.Equal(0.25f, lamp.Opacity);
        Assert.Equal(1f, otherLamp.Opacity);
        Assert.Equal(5f, Assert.Single(fixture.Elements()).RootComponent.Position.X);
        playback.Stop();
        Assert.Equal(1f, lamp.Opacity);

        fixture.World.RemoveEntity(standIn);
        fixture.World.RemoveEntity(other);
        fixture.World.Update(0f);
        var replacement = fixture.World.SpawnEntity<Entity>(incompleteId);
        fixture.World.Update(0f);
        playback.Target = replacement;
        Assert.False(playback.Start(effect));
        Assert.Contains("Rig/Lamp", playback.Failure);
        Assert.Empty(fixture.Elements());
        fixture.World.RemoveEntity(replacement);
        fixture.World.Update(0f);
        Assert.DoesNotContain(replacement, fixture.World.Entities);
    }

    [Fact]
    public void ABeam_GoesToTheEndTarget_AndGivesItsBoxToTheFraming()
    {
        using var fixture = new Fixture();
        var end = new Entity { Name = "End", RootComponent = new StaticModelComponent { LocalPosition = new Vector3(0f, 0f, -5f) } };
        fixture.World.AddEntity(end);
        fixture.World.Update(0f);
        var effect = new VisualEffectAsset { DurationSeconds = 1.0 };
        VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Beam);
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, EndTarget = end };
        Assert.True(playback.Start(effect), playback.Failure);

        Entity beam = Assert.Single(fixture.World.Entities, entity => entity.RootComponent is EffectBeamComponent);
        Assert.True(VisualEffectPreviewPlayback.TryGetBeamBounds(beam, out BoundingBox bounds));
        Assert.True(bounds.Min.Z <= -5f && bounds.Max.Z >= 0f, bounds.ToString());
        Assert.False(VisualEffectPreviewPlayback.TryGetBeamBounds(end, out _));
        Assert.False(VisualEffectPreviewPlayback.TryGetTrailBounds(beam, out _));
    }

    [Fact]
    public void TheRolesOfABeam_AreThoseOfItsTwoEnds()
    {
        var effect = new VisualEffectAsset();
        effect.Elements.Add(new VisualEffectBeamElement { Anchor = new EffectAnchorData { Target = "$actor" }, EndAnchor = new EffectAnchorData { Target = "$target" } });
        Assert.Equal(["actor", "target"], VisualEffectAssetEditing.CollectRoles(effect));
        Assert.Equal(["target"], VisualEffectAssetEditing.CollectEndRoles(effect));
    }

    // The preview opens on the first step with something to see: a bolt drawn end to end has nothing at its first one.
    [Theory]
    [InlineData(VisualEffectProperty.VisibleLength)]
    [InlineData(VisualEffectProperty.Opacity)]
    public void ABeamThatDrawsNothingYet_HasNoBoxToFrame(VisualEffectProperty property)
    {
        using var fixture = new Fixture();
        var end = new Entity { Name = "End", RootComponent = new StaticModelComponent { LocalPosition = new Vector3(0f, 0f, -5f) } };
        fixture.World.AddEntity(end);
        fixture.World.Update(0f);
        var effect = new VisualEffectAsset { DurationSeconds = 1.0 };
        VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Beam);
        var track = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        track.AddKey(0.0, Vector4.Zero);
        track.AddKey(0.5, Vector4.One);
        effect.Elements[0].Tracks.Add(new VisualEffectPropertyTrack(property, track));
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, EndTarget = end };
        Assert.True(playback.Start(effect), playback.Failure);

        Entity beam = Assert.Single(fixture.World.Entities, entity => entity.RootComponent is EffectBeamComponent);
        Assert.False(VisualEffectPreviewPlayback.TryGetBeamBounds(beam, out _));
        playback.StepOnce();
        Assert.True(VisualEffectPreviewPlayback.TryGetBeamBounds(beam, out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Rate)]
    public void AnEffectThatDrawsItsSeed_IsTheSameInThePreview_UntilTheSeedOfItsFileChanges(int stepsPerSecond)
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = stepsPerSecond, Loop = false };
        var effect = new VisualEffectAsset { DurationSeconds = 1.0, Seed = uint.MaxValue, RandomSeed = true };
        effect.Elements.Add(new VisualEffectBeamElement
        {
            Anchor = new EffectAnchorData { Position = Vector3.Zero }, EndAnchor = new EffectAnchorData { Position = Vector3.UnitY }, Width = 0.1f,
        });
        uint first = PlayedSeed();
        Assert.Equal(first, PlayedSeed());
        effect.Seed = 7u;
        Assert.NotEqual(first, PlayedSeed());
        effect.Seed = uint.MaxValue;
        Assert.Equal(first, PlayedSeed());

        // Without random_seed, the seed of the file is the one of the effect.
        effect.RandomSeed = false;
        Assert.Equal(EffectBeamShape.GetElementSeed(uint.MaxValue, 0), PlayedSeed());
        Assert.NotEqual(first, PlayedSeed());

        // Without a rate the preview borrows the director of the world: it gives it back as it was.
        playback.Dispose();
        Assert.Null(fixture.World.CutsceneDirector.RandomSeed);

        uint PlayedSeed()
        {
            Assert.True(playback.Start(effect), playback.Failure);
            var beam = Assert.IsType<EffectBeamComponent>(Assert.Single(fixture.Elements()).RootComponent);
            uint seed = beam.GetDrawnPose(out _).Seed;
            playback.Stop();
            return seed;
        }
    }

    [Fact]
    public void Update_ShowsOneWholeStepPerStepDuration_AndNothingWhilePaused()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Loop = false };
        Assert.True(playback.Start(fixture.Effect(1.0)));
        Assert.Equal(4, playback.TotalSteps);
        Assert.Equal(0, playback.StepIndex);

        playback.Update(0.1f);
        Assert.Equal(0, playback.StepIndex);
        playback.Update(0.2f);
        Assert.Equal(1, playback.StepIndex);

        playback.Pause();
        playback.Update(1f);
        Assert.Equal(1, playback.StepIndex);
        Assert.True(playback.IsPaused);

        playback.StepOnce();
        Assert.Equal(2, playback.StepIndex);
        Assert.Equal(0.5, playback.ElapsedSeconds, 9);
        playback.Dispose();
    }

    [Fact]
    public void SteppedPlayback_UpdatesTheStandInOncePerStepAcrossHostFramesAndReplay()
    {
        using var fixture = new Fixture();
        var standIn = new Entity { RootComponent = new StaticModelComponent() };
        standIn.PolicySourceMode = EntityPolicySourceMode.Explicit;
        standIn.TickPolicy = TickPolicy.EveryFrame;
        var observer = new UpdateObserver();
        standIn.AddComponent(observer);
        fixture.World.AddEntity(standIn);
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Target = standIn };
        observer.Playback = playback;
        Assert.True(playback.Start(fixture.Effect(4.0)));
        observer.Updates.Clear();

        playback.Update(0.125f);
        Assert.Empty(observer.Updates);
        playback.Update(0.625f);
        Assert.Equal(new[] { (1, 0.25f), (2, 0.25f), (3, 0.25f) }, observer.Updates);

        observer.Updates.Clear();
        playback.Pause();
        playback.StepOnce();
        Assert.Equal(new[] { (4, 0.25f) }, observer.Updates);

        observer.Updates.Clear();
        playback.ReplayTo(1.75);
        playback.Update(0f);
        Assert.Equal(new[] { (5, 0.25f), (6, 0.25f), (7, 0.25f) }, observer.Updates);
        Assert.Null(playback.ReplayTargetSeconds);
    }

    [Fact]
    public void TheEffectEndsAfterItsLastStep_AndALoopStartsItAgain()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Loop = true };
        Assert.True(playback.Start(fixture.Effect(1.0)));

        for (int step = 0; step < 4; step++)
        {
            playback.StepOnce();
        }

        Assert.False(playback.HasEffect);
        Assert.True(playback.HasEnded);
        Assert.Empty(fixture.Elements());

        playback.Update(0.01f);

        Assert.True(playback.HasEffect);
        Assert.False(playback.HasEnded);
        Assert.Equal(0, playback.StepIndex);
        Assert.Single(fixture.Elements());
        playback.Dispose();
    }

    [Fact]
    public void WithoutLoop_AnEndedEffectStaysEnded()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Loop = false };
        Assert.True(playback.Start(fixture.Effect(0.5)));

        playback.Update(1f);
        playback.Update(1f);

        Assert.True(playback.HasEnded);
        Assert.False(playback.HasEffect);
        playback.Dispose();
    }

    [Fact]
    public void Start_AtAStep_RunsTheStepsBeforeIt()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate };

        Assert.True(playback.Start(fixture.Effect(2.0), startStep: 3));

        Assert.Equal(3, playback.StepIndex);
        Assert.Equal(8, playback.TotalSteps);
        Assert.True(playback.HasEffect);
        playback.Dispose();
    }

    [Fact]
    public void ANewCadence_TakesEffectAtTheNextStart()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate };
        VisualEffectAsset effect = fixture.Effect(1.0);
        Assert.True(playback.Start(effect));
        Assert.Equal(4, playback.TotalSteps);

        playback.StepsPerSecond = 10;
        Assert.True(playback.Start(effect));

        Assert.Equal(10, playback.TotalSteps);
        Assert.Single(fixture.Elements());
        playback.Dispose();
    }

    [Fact]
    public void TheClockOfTheWorld_HasNoStepCount_AndFollowsTheTimeGiven()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = 0, Loop = false };
        Assert.True(playback.Start(fixture.Effect(1.0)));

        playback.Update(0.25f);

        Assert.Equal(0, playback.TotalSteps);
        Assert.Equal(0.25, playback.ElapsedSeconds, 5);
        Assert.True(playback.HasEffect);
        playback.Dispose();
    }

    [Theory]
    [InlineData(0, 1.03)]
    [InlineData(15, 16.0 / 15.0)]
    public void Replay_IsBoundedAndStopsAtTheEffectEndWithoutLooping(int rate, double end)
    {
        using var fixture = new Fixture();
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = rate, Loop = true };
        var effect = fixture.Effect(1.03);
        playback.Pause();
        Assert.True(playback.Start(effect));
        playback.ReplayTo(playback.GetReplayTarget(effect.DurationSeconds));

        playback.Update(60f);

        Assert.True(playback.ReplayTargetSeconds.HasValue);
        Assert.InRange(playback.ElapsedSeconds, 0.001, rate == 0 ? 8 * (double)(1f / 60f) : 8d / rate);
        for (int i = 0; i < 10 && playback.ReplayTargetSeconds.HasValue; i++)
        {
            playback.Update(0f);
        }

        Assert.Equal(end, playback.ElapsedSeconds);
        Assert.Null(playback.ReplayTargetSeconds);
        Assert.True(playback.HasEnded);
        Assert.Empty(fixture.Elements());
        playback.Update(1f);
        Assert.Equal(end, playback.ElapsedSeconds);
    }

    [Fact]
    public void WorldTimeReplay_IsRepeatableAtAFractionalTimeIndependentlyOfHostFrameTime()
    {
        using var fixture = new Fixture();
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = 0 };
        var effect = fixture.Effect(1.0);
        var opacity = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        opacity.AddNumberKey(0, 0);
        opacity.AddNumberKey(1, 1);
        effect.Elements[0].Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, opacity));
        const double target = 0.307;
        playback.Pause();

        float Replay(float hostFrame)
        {
            Assert.True(playback.Start(effect));
            playback.ReplayTo(playback.GetReplayTarget(target));
            for (int i = 0; i < 10 && playback.ReplayTargetSeconds.HasValue; i++)
            {
                playback.Update(hostFrame);
            }

            Assert.Null(playback.ReplayTargetSeconds);
            Assert.Equal(target, playback.ElapsedSeconds);
            return Assert.IsType<StaticModelComponent>(Assert.Single(fixture.Elements()).RootComponent).EffectDraw.Opacity;
        }

        float reached = Replay(1f);
        Assert.Equal((float)target, reached, 6);
        Assert.Equal(reached, Replay(0.001f));
    }

    [Fact]
    public void AnElementInTheFrameOfTheCamera_IsTheOnlyOneTheViewportDoesNotFrame()
    {
        using var fixture = new Fixture();
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate };
        VisualEffectAsset effect = fixture.Effect(10.0);
        effect.Elements.Add(new VisualEffectMeshElement
        {
            ModelAssetId = fixture.ModelId,
            Anchor = new EffectAnchorData { Camera = new EffectCameraAnchorData { Distance = 2f } },
        });

        Assert.True(playback.Start(effect), playback.Failure);

        Assert.Equal(new[] { false, true }, fixture.Elements().Select(VisualEffectPreviewPlayback.IsAnchoredToCamera));
    }

    [Fact]
    public void ARoleOnlyAnEndAnchorNames_IsTheEndTarget_AndAReplayPutsTheElementAtTheSamePlace()
    {
        using var fixture = new Fixture();
        var caster = new Entity { Name = "Caster", RootComponent = new StaticModelComponent() };
        var foe = new Entity { Name = "Foe", RootComponent = new StaticModelComponent { LocalPosition = new Vector3(8f, 0f, 0f) } };
        fixture.World.AddEntity(caster);
        fixture.World.AddEntity(foe);
        fixture.World.Update(0f);
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Target = caster, EndTarget = foe };
        VisualEffectAsset effect = fixture.Effect(2.0);
        var mesh = (VisualEffectMeshElement)effect.Elements[0];
        mesh.Anchor = new EffectAnchorData { Target = "$caster" };
        mesh.EndAnchor = new EffectAnchorData { Targets = { "$foe" } };
        mesh.Path = new EffectPathData { Arc = new EffectPathArcData { Up = 2f }, Wave = new EffectPathWaveData { Side = 1f, FrequencyHz = 0.7f } };

        Assert.True(playback.Start(effect, startStep: 3), playback.Failure);
        Vector3 first = Assert.Single(fixture.Elements()).RootComponent!.LocalPosition;
        Assert.Equal(3f, first.X, 4);
        playback.StepOnce();
        Assert.True(playback.Start(effect, startStep: 3), playback.Failure);
        Assert.Equal(first, fixture.Elements()[^1].RootComponent!.LocalPosition);

        // The path drawn: the line and the arc.
        Assert.True(playback.TryGetPathPoint(0, 0.5f, out Vector3 top));
        Assert.True(Vector3.Distance(new Vector3(4f, 2f, 0f), top) < 1e-4f, top.ToString());
        Assert.False(playback.TryGetPathPoint(1, 0.5f, out _));

        // A role an anchor names too stays the first entity.
        mesh.EndAnchor = new EffectAnchorData { Target = "$caster" };
        Assert.True(playback.Start(effect, startStep: 0), playback.Failure);
        Assert.True(playback.TryGetPathPoint(0, 1f, out Vector3 end));
        Assert.Equal(Vector3.Zero, end);
        playback.Stop();
        Assert.False(playback.TryGetPathPoint(0, 1f, out _));
    }

    [Fact]
    public void ARoleWithoutTarget_LeavesTheReasonInFailure_AndShowsNothing()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate };
        var effect = new VisualEffectAsset { Name = "bound", DurationSeconds = 1.0 };
        effect.Elements.Add(new VisualEffectBoundMeshesElement { Target = "$hero" });

        Assert.False(playback.Start(effect));

        Assert.NotEmpty(playback.Failure);
        Assert.False(playback.HasEffect);
        Assert.Empty(fixture.Elements());
        playback.Dispose();
    }

    [Fact]
    public void Child_Targets_Use_The_StandIns_Hierarchy_Or_Report_The_Missing_Child()
    {
        using var fixture = new Fixture();
        var standIn = new Entity { Name = "Stand-in", RootComponent = new StaticModelComponent { LocalPosition = new Vector3(3f, 0f, 0f) } };
        var rig = new Entity { Name = "Rig", RootComponent = new StaticModelComponent() };
        var lamp = new SkinnedMeshComponent
        {
            LocalPosition = new Vector3(2f, 0f, 0f),
            SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh(),
        };
        standIn.AddChild(rig);
        rig.AddChild(new Entity { Name = "Lamp", RootComponent = lamp });
        var incomplete = new Entity { Name = "Incomplete", RootComponent = new StaticModelComponent() };
        incomplete.AddChild(new Entity { Name = "Rig", RootComponent = new StaticModelComponent() });
        fixture.World.AddEntity(standIn);
        fixture.World.AddEntity(incomplete);
        fixture.World.Update(0f);

        VisualEffectAsset effect = fixture.Effect(1.0);
        var mesh = Assert.IsType<VisualEffectMeshElement>(effect.Elements[0]);
        mesh.Anchor = new EffectAnchorData { Target = "$anchor", ChildPath = "Rig/Lamp" };
        var opacity = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Step);
        opacity.AddNumberKey(0.0, 0.25f);
        var bound = new VisualEffectBoundMeshesElement { Target = "$body", ChildPath = "Rig/Lamp" };
        bound.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, opacity));
        effect.Elements.Add(bound);
        Assert.Equal(["anchor", "body"], VisualEffectAssetEditing.CollectRoles(effect));

        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Target = standIn };
        Assert.True(playback.Start(effect), playback.Failure);
        Assert.Equal(0.25f, lamp.Opacity);
        Assert.Equal(5f, Assert.Single(fixture.Elements()).RootComponent.Position.X);

        playback.Stop();
        Assert.Equal(1f, lamp.Opacity);
        playback.Target = incomplete;
        Assert.False(playback.Start(effect));
        Assert.Contains("$anchor", playback.Failure);
        Assert.Contains("Rig/Lamp", playback.Failure);
        Assert.Contains("segment 'Lamp' was not found", playback.Failure);
        Assert.Empty(fixture.Elements());
    }

    [Fact]
    public void PreflightKeepsIndependentElementsAndChangesOnlyTheFailedSpatialSource()
    {
        using var fixture = new Fixture();
        var source = fixture.Effect(1);
        var sourceMesh = Assert.IsType<VisualEffectMeshElement>(source.Elements[0]);
        sourceMesh.Anchor = new EffectAnchorData { Target = "$actor", ChildPath = "Rig/Hand", Bone = "joint", Offset = Vector3.One };
        source.Elements.Add(new VisualEffectMeshElement { ModelAssetId = fixture.ModelId });

        string? Probe(VisualEffectAsset effect)
        {
            using var playback = new VisualEffectPreviewPlayback(fixture.World);
            string? failure = playback.Start(effect) ? null : playback.Failure;
            playback.Stop();
            return failure;
        }

        var assessment = VisualEffectPreviewAssessment.Check(source, Probe, fixture.World.Game.AssetContentManager);

        Assert.Equal(VisualEffectPreviewState.Degraded, assessment.State);
        Assert.Contains(assessment.Problems, problem => problem.Contains("$actor") && problem.Contains("Rig/Hand") && problem.Contains("joint"));
        Assert.Contains(assessment.Problems, problem => problem.Contains("neutral position"));
        var preview = Assert.IsType<VisualEffectAsset>(assessment.PlayableAsset);
        Assert.Equal(2, preview.Elements.Count);
        var previewMesh = Assert.IsType<VisualEffectMeshElement>(preview.Elements[0]);
        Assert.Equal(Vector3.Zero, previewMesh.Anchor.Position);
        Assert.Equal(Vector3.One, previewMesh.Anchor.Offset);
        Assert.Equal("$actor", sourceMesh.Anchor.Target);
        Assert.Equal("joint", sourceMesh.Anchor.Bone);
        Assert.Empty(fixture.Elements());
        Assert.Null(Probe(preview));
    }

    [Fact]
    public void PreflightUsesTheProjectedBonePoseAndReportsAnInvalidPoseWithoutSubstitutingAnOrigin()
    {
        using var fixture = new Fixture();
        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(fixture.World.Game, new GameManager(null));
        var actor = new SkinnedMeshComponent
        {
            SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh(),
            LocalPosition = new Vector3(1, 2, 3),
            LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2),
        };
        var standIn = new Entity { Name = "Actor", RootComponent = actor };
        fixture.World.AddEntity(standIn);
        fixture.World.Update(0);
        var asset = fixture.Effect(1);
        var mesh = Assert.IsType<VisualEffectMeshElement>(asset.Elements[0]);
        mesh.Anchor = new EffectAnchorData
        {
            Target = "$actor", Bone = "Hand", InheritBoneRotation = true, OffsetInBoneSpace = true,
            Offset = Vector3.UnitY, GroundHeight = 4,
        };

        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Target = standIn };
        string? Probe(VisualEffectAsset candidate)
        {
            string? failure = playback.Start(candidate) ? null : playback.Failure;
            playback.Stop();
            return failure;
        }

        var assets = fixture.World.Game.AssetContentManager;
        var ready = VisualEffectPreviewAssessment.Check(asset, Probe, assets);
        Assert.Equal(VisualEffectPreviewState.Ready, ready.State);
        Assert.True(playback.Start(ready.PlayableAsset!), playback.Failure);
        var root = Assert.Single(fixture.Elements()).RootComponent;
        Assert.InRange(Vector3.Distance(new Vector3(0, 4, 3), root.LocalPosition), 0f, 1e-4f);
        Assert.InRange(Vector3.Distance(-Vector3.UnitX, Vector3.Transform(Vector3.UnitY, root.LocalOrientation)), 0f, 1e-4f);
        playback.Stop();

        actor.LocalScale = new Vector3(-1, 1, 1);
        var blocked = VisualEffectPreviewAssessment.Check(asset, Probe, assets);
        Assert.Equal(VisualEffectPreviewState.Blocked, blocked.State);
        Assert.Null(blocked.PlayableAsset);
        Assert.Contains(blocked.Problems, problem => problem.Contains("Hand") && problem.Contains("valid rigid pose"));
        Assert.DoesNotContain(blocked.Problems, problem => problem.Contains("neutral position"));
        Assert.Empty(fixture.Elements());
    }

    [Fact]
    public void PreflightKeepsATrailWithoutABone_OnAStandInWithoutASkinnedMesh()
    {
        using var fixture = new Fixture();
        typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(fixture.World.Game, new GameManager(null));
        var standIn = new Entity { Name = "Actor", RootComponent = new TransformComponent { LocalPosition = new Vector3(1, 2, 3) } };
        fixture.World.AddEntity(standIn);
        fixture.World.Update(0);
        var asset = new VisualEffectAsset { Name = "swing", DurationSeconds = 1 };
        VisualEffectAssetEditing.AddElement(asset, VisualEffectElementType.Trail);

        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Target = standIn };
        string? Probe(VisualEffectAsset candidate)
        {
            string? failure = playback.Start(candidate) ? null : playback.Failure;
            playback.Stop();
            return failure;
        }

        var assessment = VisualEffectPreviewAssessment.Check(asset, Probe, fixture.World.Game.AssetContentManager);

        Assert.Equal(VisualEffectPreviewState.Ready, assessment.State);
        Assert.Same(asset, assessment.PlayableAsset);
        Assert.Empty(assessment.Problems);
        Assert.Empty(fixture.Elements());
    }

    [Fact]
    public void PreflightBlocksATrailOnABoneTheStandInDoesNotHave_WithoutANeutralPlace()
    {
        using var fixture = new Fixture();
        fixture.AddSpawnStandIn();
        var asset = new VisualEffectAsset { Name = "swing", DurationSeconds = 1 };
        var trail = (VisualEffectTrailElement)VisualEffectAssetEditing.AddElement(asset, VisualEffectElementType.Trail);
        trail.Anchor!.Bone = "Blade";
        Entity standIn = fixture.World.Entities.First(entity => entity.Name == "Actor");

        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Target = standIn };
        string? Probe(VisualEffectAsset candidate)
        {
            string? failure = playback.Start(candidate) ? null : playback.Failure;
            playback.Stop();
            return failure;
        }

        var assessment = VisualEffectPreviewAssessment.Check(asset, Probe, fixture.World.Game.AssetContentManager);

        Assert.Equal(VisualEffectPreviewState.Blocked, assessment.State);
        Assert.Null(assessment.PlayableAsset);
        Assert.Contains(assessment.Problems, problem => problem.Contains("Element 1") && problem.Contains("bone Blade") && problem.Contains("Blade"));
        Assert.DoesNotContain(assessment.Problems, problem => problem.Contains("neutral"));
        Assert.Equal("Blade", trail.Anchor.Bone);
        Assert.Empty(fixture.Elements());
    }

    [Fact]
    public void PreflightReportsIndependentFailuresAndDoesNotMaskMissingModels()
    {
        using var fixture = new Fixture();
        var source = fixture.Effect(1);
        var sourceMesh = Assert.IsType<VisualEffectMeshElement>(source.Elements[0]);
        Guid missingModel = Guid.NewGuid();
        sourceMesh.ModelAssetId = missingModel;
        sourceMesh.Anchor = new EffectAnchorData { Target = "$actor" };
        source.Elements.Add(new VisualEffectBoundMeshesElement { Target = "$body" });
        source.Elements.Add(new VisualEffectMeshElement { ModelAssetId = fixture.ModelId });

        string? Probe(VisualEffectAsset effect)
        {
            using var playback = new VisualEffectPreviewPlayback(fixture.World);
            string? failure = playback.Start(effect) ? null : playback.Failure;
            playback.Stop();
            return failure;
        }

        var assessment = VisualEffectPreviewAssessment.Check(source, Probe, fixture.World.Game.AssetContentManager);

        Assert.Equal(VisualEffectPreviewState.Blocked, assessment.State);
        Assert.Null(assessment.PlayableAsset);
        Assert.Contains(assessment.Problems, problem => problem.Contains("neutral placement also failed") && problem.Contains(missingModel.ToString()));
        Assert.Contains(assessment.Problems, problem => problem.Contains("Element 2") && problem.Contains("$body"));
        Assert.DoesNotContain(assessment.Problems, problem => problem.Contains("drawing at the neutral position"));
        Assert.Empty(fixture.Elements());
    }

    [Fact]
    public void PreflightDoesNotCallAPlayableParticleWithAMissingTextureReady()
    {
        using var fixture = new Fixture();
        var assets = fixture.World.Game.AssetContentManager;
        var textureId = Guid.NewGuid();
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = "Spark" };
        emitter.FindModule<DrawModule>().TextureAssetId = textureId;
        var particles = new ParticleEffectAsset();
        particles.Emitters.Add(emitter);
        var particleId = Guid.NewGuid();
        using var registered = assets.Register(particleId, particles);
        var effect = fixture.Effect(1);
        effect.Elements.Add(new VisualEffectParticlesElement { ParticleAssetId = particleId });

        string? Probe(VisualEffectAsset candidate)
        {
            using var playback = new VisualEffectPreviewPlayback(fixture.World);
            string? failure = playback.Start(candidate) ? null : playback.Failure;
            playback.Stop();
            return failure;
        }

        Assert.Null(Probe(effect));
        var assessment = VisualEffectPreviewAssessment.Check(effect, Probe, assets);

        Assert.Equal(VisualEffectPreviewState.Degraded, assessment.State);
        Assert.Single(assessment.PlayableAsset!.Elements);
        Assert.Contains(assessment.Problems, problem => problem.Contains("Element 2") && problem.Contains("Spark") && problem.Contains(textureId.ToString()));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void APreviewStepAndRestartRespectIndependentSpawnFollowModes(bool anchorFollow, bool frameFollow)
    {
        using var fixture = new Fixture();
        var actor = fixture.AddSpawnStandIn();
        var pose = actor.CurrentModelPose.Skeleton.CreateLocalBindPose();
        var emitter = NewSpawnEmitter();
        var particles = new ParticleEffectAsset();
        particles.Emitters.Add(emitter);
        var asset = new VisualEffectAsset { Name = "Two sources", DurationSeconds = 2 };
        var element = new VisualEffectParticlesElement
        {
            ParticleAssetId = Guid.NewGuid(),
            Anchor = new EffectAnchorData { Target = "$actor", Bone = "Hand", Follow = anchorFollow },
            VelocityFrame = new EffectVelocityFrameData { Target = "$aim", Follow = frameFollow },
        };
        asset.Elements.Add(element);
        using var registered = fixture.World.Game.AssetContentManager.Register(element.ParticleAssetId, particles);
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Target = actor.Owner };
        playback.Pause();
        Assert.Equal(["actor", "aim"], VisualEffectAssetEditing.CollectRoles(asset));
        Assert.True(playback.Start(asset), playback.Failure);
        var runtime = EmitterInPreview();
        AssertNear(Vector3.Zero, runtime.Particles[runtime.AliveParticleIndices[0]].Position);
        AssertNear(Vector3.UnitY, runtime.Particles[runtime.AliveParticleIndices[0]].InitialVelocity);

        actor.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2);
        pose.SetTransform(1, new BoneTransform(Vector3.UnitX, Quaternion.Identity, Vector3.One));
        actor.CurrentModelPose.UpdateFromLocalPose(pose);
        playback.StepOnce();
        Assert.Equal(1, playback.StepIndex);
        Assert.Equal(2, runtime.AliveCount);
        Particle newest = runtime.Particles[runtime.AliveParticleIndices[1]];
        AssertNear(anchorFollow ? Vector3.UnitY : Vector3.Zero, newest.Position);
        AssertNear(frameFollow ? -Vector3.UnitX : Vector3.UnitY, newest.InitialVelocity);

        actor.LocalOrientation = Quaternion.Identity;
        pose.SetTransform(1, BoneTransform.Identity);
        actor.CurrentModelPose.UpdateFromLocalPose(pose);
        Assert.True(playback.Start(asset), playback.Failure);
        Assert.Equal(0, playback.StepIndex);
        var replay = EmitterInPreview();
        Assert.Equal(1, replay.AliveCount);
        AssertNear(Vector3.Zero, replay.Particles[replay.AliveParticleIndices[0]].Position);
        AssertNear(Vector3.UnitY, replay.Particles[replay.AliveParticleIndices[0]].InitialVelocity);
        playback.Resume();
        playback.Update(1f / Rate);
        Assert.Equal(1, playback.StepIndex);
        playback.Stop();
        Assert.Empty(fixture.Elements());

        ParticleEmitterRuntime EmitterInPreview() =>
            Assert.IsType<ParticleSystemComponent>(Assert.Single(fixture.Elements()).RootComponent).RuntimeInstance!.Emitters[0];
    }

    [Theory]
    [InlineData("none", null)]
    [InlineData("bone", "Missing")]
    [InlineData("anchor", "MissingActor")]
    [InlineData("local", "uses Local")]
    [InlineData("role", "$aim")]
    public void PreflightReportsTheStandInLimitAndDoesNotSubstituteAnInvalidSpawnSource(string fault, string? diagnostic)
    {
        using var fixture = new Fixture();
        var actor = fixture.AddSpawnStandIn();
        var emitter = NewSpawnEmitter();
        if (fault == "local")
        {
            emitter.SimulationSpace = ParticleSimulationSpace.Local;
        }

        var particles = new ParticleEffectAsset();
        particles.Emitters.Add(emitter);
        var asset = new VisualEffectAsset { Name = "Two sources", DurationSeconds = 2 };
        var element = new VisualEffectParticlesElement
        {
            ParticleAssetId = Guid.NewGuid(),
            Anchor = new EffectAnchorData { Target = fault == "anchor" ? "MissingActor" : "$actor" },
            VelocityFrame = new EffectVelocityFrameData { Target = "$aim", Bone = fault == "bone" ? "Missing" : null },
        };
        if (fault == "role")
        {
            element.Anchor = new EffectAnchorData { Position = Vector3.Zero };
        }

        asset.Elements.Add(element);
        var assets = fixture.World.Game.AssetContentManager;
        using var registered = assets.Register(element.ParticleAssetId, particles);
        using var playback = new VisualEffectPreviewPlayback(fixture.World)
        {
            StepsPerSecond = Rate,
            Target = fault == "role" ? null : actor.Owner,
        };
        var assessment = VisualEffectPreviewAssessment.Check(asset, candidate =>
        {
            string? failure = playback.Start(candidate) ? null : playback.Failure;
            playback.Stop();
            return failure;
        }, assets);

        Assert.Contains(assessment.Problems, message => message.Contains("one stand-in hierarchy"));
        Assert.DoesNotContain(assessment.Problems, message => message.Contains("neutral position"));
        if (diagnostic == null)
        {
            Assert.Equal(VisualEffectPreviewState.Degraded, assessment.State);
            Assert.Same(asset, assessment.PlayableAsset);
        }
        else
        {
            Assert.Equal(VisualEffectPreviewState.Blocked, assessment.State);
            Assert.Null(assessment.PlayableAsset);
            Assert.Contains(assessment.Problems, message => message.Contains(diagnostic));
        }
    }

    private static ParticleEmitterDefinition NewSpawnEmitter()
    {
        var emitter = new ParticleEmitterDefinition { Modules = { new RateModule() } };
        emitter.GetOrAddModule<ShapeModule>().ShapeType = ParticleShapeType.Point;
        emitter.GetOrAddModule<RateModule>().Rate = Rate;
        emitter.FindModule<ParticleModule>().Lifetime = FloatRange.Constant(2);
        emitter.FindModule<ParticleModule>().Speed = FloatRange.Constant(1);
        emitter.SimulationSpace = ParticleSimulationSpace.World;
        return emitter;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) <= 1e-4f, $"Expected {expected}, got {actual}.");

    [Fact]
    public void Stop_EmptiesTheWorldOfTheElements()
    {
        using var fixture = new Fixture();
        var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate };
        Assert.True(playback.Start(fixture.Effect(1.0)));
        Assert.Single(fixture.Elements());

        playback.Stop();

        Assert.Empty(fixture.Elements());
        Assert.False(playback.HasEffect);
        playback.Dispose();
    }

    // ---- Preview clip (ADR-0377) -------------------------------------------------------------------------------

    private const int ClipRate = 15;

    [Fact]
    public void WithoutAPreviewClip_NoClipDirectorIsCreated()
    {
        using var fixture = new Fixture();
        var actor = fixture.AddClipStandIn();
        int directors = ExtraDirectorCount(fixture.World);
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = ClipRate, Target = actor.Owner };
        playback.Pause();

        Assert.True(playback.Start(ClipMarkers(fixture)), playback.Failure);
        playback.StepOnce();

        Assert.Equal(directors + 1, ExtraDirectorCount(fixture.World));
        Assert.False(playback.HasDrivenClip);
        Assert.Equal(string.Empty, playback.ClipFailure);
        Assert.Equal(0f, actor.AnimationTimeSeconds);
    }

    [Fact]
    public void APreviewClip_IsPosedBeforeTheEffect_AsAHostThatStepsTheClipDirectorFirst()
    {
        using var preview = new Fixture();
        var previewActor = preview.AddClipStandIn();
        using var playback = new VisualEffectPreviewPlayback(preview.World)
        {
            StepsPerSecond = ClipRate, Target = previewActor.Owner, ClipName = "Reach", Loop = false,
        };
        playback.Pause();
        Assert.True(playback.Start(ClipMarkers(preview)), playback.Failure);
        Assert.True(playback.HasDrivenClip);
        Assert.Equal(string.Empty, playback.ClipFailure);

        using var host = new Fixture();
        var hostActor = host.AddClipStandIn();
        var producer = host.World.RuntimeSystems.CreateCutsceneDirector(ClipRate, sampleClipAnchorPoses: true);
        var clipPlay = new CutsceneAsset { Name = "Reach", RootAction = new PlayClipCutsceneActionData { EntityName = "Actor", Clip = "Reach" } };
        producer.Play(clipPlay);
        producer.Step();
        var effects = host.World.RuntimeSystems.CreateCutsceneDirector(ClipRate);
        Assert.True(effects.PlayEffect(ClipMarkers(host), roles: new Dictionary<string, Entity> { ["actor"] = hostActor.Owner }) > 0, effects.LastEffectFailure);
        host.World.Update(0f);

        var shown = preview.Elements();
        // At the birth, step_start reads the first pose of the clip and the logical pose the middle of step 0.
        Assert.Equal(0f, shown[0].RootComponent!.LocalPosition.X, 4);
        Assert.Equal(0f, shown[1].RootComponent!.LocalPosition.X, 4);
        Assert.Equal(0.22f, shown[2].RootComponent!.LocalPosition.X, 4);
        AssertSamePlacements(host.Elements(), shown);

        for (int step = 1; step <= 4; step++)
        {
            playback.StepOnce();
            producer.Step();
            effects.Step();
            host.World.Update(1f / ClipRate);
            AssertSamePlacements(host.Elements(), shown);
        }

        // Step 4 shows the start of the step (1.76 m) on the followed step_start marker; the fixed one stays at its birth.
        Assert.Equal(1.76f, shown[0].RootComponent!.LocalPosition.X, 4);
        Assert.Equal(0f, shown[1].RootComponent!.LocalPosition.X, 4);
        Assert.Equal(1.98f, shown[3].RootComponent!.LocalPosition.X, 4);
    }

    [Fact]
    public void APreviewClip_ShowsTheSameStepLiveOneStepAtATimeAndAfterAReplay()
    {
        float[] stepped = PlacementsAtStep3(fixture => { }, playback =>
        {
            for (int step = 0; step < 3; step++)
            {
                playback.StepOnce();
            }
        });
        float[] live = PlacementsAtStep3(fixture => { }, playback =>
        {
            playback.Resume();
            for (int step = 0; step < 3; step++)
            {
                playback.Update(1f / ClipRate);
            }

            playback.Pause();
        });
        float[] replayed = PlacementsAtStep3(fixture => { }, playback =>
        {
            playback.ReplayTo(3.0 / ClipRate);
            while (playback.ReplayTargetSeconds.HasValue)
            {
                playback.Update(0f);
            }
        });

        Assert.Equal(stepped, live);
        Assert.Equal(stepped, replayed);
        Assert.Equal(1.32f, stepped[0], 4);
    }

    [Theory]
    [InlineData(true, 6, 1.32f)]
    [InlineData(false, 7, 6.6f)]
    public void APreviewClip_LoopsOrHoldsItsEndAtItsSpeed(bool loop, int steps, float expectedX)
    {
        using var fixture = new Fixture();
        var actor = fixture.AddClipStandIn();
        using var playback = new VisualEffectPreviewPlayback(fixture.World)
        {
            StepsPerSecond = ClipRate, Target = actor.Owner, ClipName = "Reach", ClipSpeed = 3f, ClipLoop = loop, Loop = false,
        };
        playback.Pause();
        Assert.True(playback.Start(ClipMarkers(fixture)), playback.Failure);

        for (int step = 0; step < steps; step++)
        {
            playback.StepOnce();
        }

        // Speed 3 plays the one-second clip in five steps: a loop is back at 0.2 of it at step 6, a clip held at its end stays there.
        Assert.Equal(expectedX, fixture.Elements()[0].RootComponent!.LocalPosition.X, 3);
        Assert.Equal(string.Empty, playback.ClipFailure);
    }

    [Fact]
    public void ThePlaybacksOwnLoop_ReplaysTheClipOnTheSameStandIn()
    {
        using var fixture = new Fixture();
        var actor = fixture.AddClipStandIn();
        var effect = ClipMarkers(fixture, duration: 2.0 / ClipRate);
        using var playback = new VisualEffectPreviewPlayback(fixture.World)
        {
            StepsPerSecond = ClipRate, Target = actor.Owner, ClipName = "Reach", Loop = true,
        };
        Assert.True(playback.Start(effect), playback.Failure);
        float[] first = Placements(fixture.Elements());

        playback.Update(1f / ClipRate);
        playback.Update(1f / ClipRate);
        Assert.True(playback.HasEnded);
        Assert.Equal(1.1f, actor.CurrentModelPose.GetTransform(1).Translation.X, 4);

        // The stand-in is the one posed by the first round; the loop starts the clip again from its beginning.
        playback.Update(0f);
        Assert.False(playback.HasEnded);
        Assert.Equal(0, playback.StepIndex);
        Assert.Equal(first, Placements(fixture.Elements()));
        Assert.True(playback.HasDrivenClip);
    }

    [Fact]
    public void AMissingClip_LetsTheEffectPlayAndSaysWhy()
    {
        using var fixture = new Fixture();
        var actor = fixture.AddClipStandIn();
        using var playback = new VisualEffectPreviewPlayback(fixture.World)
        {
            StepsPerSecond = ClipRate, Target = actor.Owner, ClipName = "Missing",
        };
        playback.Pause();

        Assert.True(playback.Start(ClipMarkers(fixture)), playback.Failure);

        Assert.Equal(string.Empty, playback.Failure);
        Assert.Contains("'Missing'", playback.ClipFailure);
        Assert.Contains("'Actor'", playback.ClipFailure);
        Assert.False(playback.HasDrivenClip);
        Assert.Equal(4, fixture.Elements().Count);
        Assert.Equal(playback.ClipFailure, VisualEffectPreviewPlayback.CheckClip(actor.Owner, "Missing"));
        Assert.Null(VisualEffectPreviewPlayback.CheckClip(actor.Owner, "Reach"));
        Assert.Null(VisualEffectPreviewPlayback.CheckClip(null, null));
        Assert.Contains("Preview entity", VisualEffectPreviewPlayback.CheckClip(null, "Reach"));
    }

    [Fact]
    public void AClipCutsceneThatCannotPlay_IsAClipFailureNotAnEffectFailure()
    {
        using var fixture = new Fixture();
        var actor = fixture.AddClipStandIn();
        using var playback = new VisualEffectPreviewPlayback(fixture.World)
        {
            StepsPerSecond = ClipRate, Target = actor.Owner, ClipName = "Reach", ClipSpeed = 0f,
        };
        playback.Pause();

        Assert.True(playback.Start(ClipMarkers(fixture)), playback.Failure);

        Assert.Equal(string.Empty, playback.Failure);
        Assert.Contains("'Reach' cannot play", playback.ClipFailure);
        Assert.False(playback.HasDrivenClip);
        Assert.True(playback.HasEffect);
    }

    [Fact]
    public void TheAssessment_DropsTheStepStartNoticeForADrivenClip_AndDegradesForAMissingOne()
    {
        using var fixture = new Fixture();
        var effect = ClipMarkers(fixture);
        var assets = fixture.World.Game.AssetContentManager;

        var withoutClip = VisualEffectPreviewAssessment.Check(effect, _ => null, assets);
        var driven = VisualEffectPreviewAssessment.Check(effect, _ => null, assets, hasDrivenClip: true);
        var missing = VisualEffectPreviewAssessment.Check(effect, _ => null, assets, clipProblem: "Preview clip 'Missing' is not a clip.", hasDrivenClip: false);

        Assert.Equal(VisualEffectPreviewState.Degraded, withoutClip.State);
        Assert.Contains(withoutClip.Problems, problem => problem.Contains("no driven clip", StringComparison.Ordinal));
        Assert.Equal(VisualEffectPreviewState.Ready, driven.State);
        Assert.Empty(driven.Problems);
        Assert.Equal(VisualEffectPreviewState.Degraded, missing.State);
        Assert.NotNull(missing.PlayableAsset);
        Assert.Contains("Preview clip 'Missing' is not a clip.", missing.Problems);
    }

    [Fact]
    public void OnTheClockOfTheWorld_TheClipAdvancesWithTheWorldAndAFollowedAnchorReadsThePoseOfTheSameUpdate()
    {
        using var fixture = new Fixture();
        var actor = fixture.AddClipStandIn();
        using var playback = new VisualEffectPreviewPlayback(fixture.World)
        {
            StepsPerSecond = 0, Target = actor.Owner, ClipName = "Reach", Loop = false,
        };
        Assert.True(playback.Start(ClipMarkers(fixture)), playback.Failure);
        Assert.False(playback.HasDrivenClip);
        Assert.Equal(string.Empty, playback.ClipFailure);

        var followedLogical = fixture.Elements()[3].RootComponent!;
        for (int frame = 1; frame <= 3; frame++)
        {
            playback.Update(0.1f);
            float hand = actor.CurrentModelPose.GetTransform(1).Translation.X;
            Assert.True(hand > 0f);
            // The world advances its effects after its entities: no update of delay at cadence 0.
            Assert.Equal(hand, followedLogical.LocalPosition.X, 5);
        }
    }

    [Fact]
    public void APreviewTrail_HasTheSameSegmentCornersAtAStepPlayedOneStepAtATimeLiveOrReachedByASeek()
    {
        float[] stepped = TrailCornersAtStep(5, playback =>
        {
            for (int step = 0; step < 5; step++)
            {
                playback.StepOnce();
            }
        });
        float[] live = TrailCornersAtStep(5, playback =>
        {
            playback.Resume();
            for (int step = 0; step < 5; step++)
            {
                playback.Update(1f / ClipRate);
            }

            playback.Pause();
        });
        float[] replayed = TrailCornersAtStep(5, playback =>
        {
            playback.ReplayTo(5.0 / ClipRate);
            while (playback.ReplayTargetSeconds.HasValue)
            {
                playback.Update(0f);
            }
        });

        // Several living segments, along the hand that the clip moves.
        Assert.True(stepped.Length >= 3 * 6, $"{stepped.Length / 6} samples");
        Assert.NotEqual(stepped[0], stepped[^6]);
        Assert.Equal(stepped, live);
        Assert.Equal(stepped, replayed);
    }

    [Fact]
    public void ARestartAndThePlaybacksOwnLoop_StartATrailFromAnEmptyRing()
    {
        using var fixture = new Fixture();
        var actor = fixture.AddClipStandIn();
        var effect = HandTrail(duration: 4.0 / ClipRate);
        using var playback = new VisualEffectPreviewPlayback(fixture.World)
        {
            StepsPerSecond = ClipRate, Target = actor.Owner, ClipName = "Reach", Loop = true,
        };
        Assert.True(playback.Start(effect), playback.Failure);
        Assert.Equal(1L, TrailOf(fixture).Samples.Logic.Serial);
        Assert.Empty(TrailCorners(fixture));

        for (int step = 0; step < 3; step++)
        {
            playback.Update(1f / ClipRate);
        }

        float[] third = TrailCorners(fixture);
        Assert.NotEmpty(third);

        // A restart builds a new trail: the samples of the round before it are not drawn.
        Assert.True(playback.Start(effect), playback.Failure);
        Assert.Equal(1L, TrailOf(fixture).Samples.Logic.Serial);
        Assert.Empty(TrailCorners(fixture));
        for (int step = 0; step < 3; step++)
        {
            playback.Update(1f / ClipRate);
        }

        Assert.Equal(third, TrailCorners(fixture));

        // The playback's own loop: the effect ends after its last step and starts again from step 0.
        playback.Update(1f / ClipRate);
        Assert.True(playback.HasEnded);
        playback.Update(0f);
        Assert.False(playback.HasEnded);
        Assert.Equal(0, playback.StepIndex);
        Assert.Equal(1L, TrailOf(fixture).Samples.Logic.Serial);
        Assert.Empty(TrailCorners(fixture));
    }

    [Fact]
    public void TheBoundsOfAPreviewTrail_AreThoseOfItsLivingSegmentsAndNoneWithoutASegment()
    {
        using var fixture = new Fixture();
        var actor = fixture.AddClipStandIn();
        using var playback = new VisualEffectPreviewPlayback(fixture.World)
        {
            StepsPerSecond = ClipRate, Target = actor.Owner, ClipName = "Reach", Loop = false,
        };
        playback.Pause();
        Assert.True(playback.Start(HandTrail()), playback.Failure);
        Entity entity = TrailOf(fixture).Owner;
        Assert.False(VisualEffectPreviewPlayback.TryGetTrailBounds(entity, out _));
        Assert.False(VisualEffectPreviewPlayback.TryGetTrailBounds(actor.Owner, out _));

        for (int step = 0; step < 3; step++)
        {
            playback.StepOnce();
        }

        Assert.True(VisualEffectPreviewPlayback.TryGetTrailBounds(entity, out BoundingBox bounds));
        float[] corners = TrailCorners(fixture);
        for (int index = 0; index < corners.Length; index += 3)
        {
            var corner = new Vector3(corners[index], corners[index + 1], corners[index + 2]);
            Assert.NotEqual(ContainmentType.Disjoint, bounds.Contains(corner));
        }

        Assert.Equal(corners.Where((_, index) => index % 3 == 0).Min(), bounds.Min.X, 5);
        Assert.Equal(corners.Where((_, index) => index % 3 == 0).Max(), bounds.Max.X, 5);
    }

    private static float[] TrailCornersAtStep(int steps, Action<VisualEffectPreviewPlayback> advance)
    {
        using var fixture = new Fixture();
        var actor = fixture.AddClipStandIn();
        using var playback = new VisualEffectPreviewPlayback(fixture.World)
        {
            StepsPerSecond = ClipRate, Target = actor.Owner, ClipName = "Reach", Loop = false,
        };
        playback.Pause();
        Assert.True(playback.Start(HandTrail()), playback.Failure);
        advance(playback);
        Assert.Equal(steps, playback.StepIndex);
        return TrailCorners(fixture);
    }

    // A trail on the hand the Reach clip moves, alive for four steps.
    private static VisualEffectAsset HandTrail(double duration = 1.0)
    {
        var effect = new VisualEffectAsset { Name = "swing", DurationSeconds = duration };
        var trail = (VisualEffectTrailElement)VisualEffectAssetEditing.AddElement(effect, VisualEffectElementType.Trail);
        trail.Anchor!.Bone = "Hand";
        trail.SegmentLifetimeSeconds = 4.0 / ClipRate;
        return effect;
    }

    private static EffectTrailComponent TrailOf(Fixture fixture)
        => Assert.IsType<EffectTrailComponent>(Assert.Single(fixture.Elements()).RootComponent);

    // The base and the tip of each sample that bounds a living segment, newest first.
    private static float[] TrailCorners(Fixture fixture)
    {
        EffectTrailComponent trail = TrailOf(fixture);
        EffectTrailView view = trail.Samples.Logic;
        int segments = trail.Samples.CountLivingSegments(view, trail.LogicTime);
        var values = new List<float>();
        for (int age = 0; segments > 0 && age <= segments; age++)
        {
            trail.Samples.Get(view, age, out Vector3 basePosition, out Vector3 tipPosition, out _);
            values.AddRange([basePosition.X, basePosition.Y, basePosition.Z, tipPosition.X, tipPosition.Y, tipPosition.Z]);
        }

        return values.ToArray();
    }

    private static float[] PlacementsAtStep3(Action<Fixture> setUp, Action<VisualEffectPreviewPlayback> advance)
    {
        using var fixture = new Fixture();
        var actor = fixture.AddClipStandIn();
        setUp(fixture);
        using var playback = new VisualEffectPreviewPlayback(fixture.World)
        {
            StepsPerSecond = ClipRate, Target = actor.Owner, ClipName = "Reach", Loop = false,
        };
        playback.Pause();
        Assert.True(playback.Start(ClipMarkers(fixture)), playback.Failure);
        advance(playback);
        Assert.Equal(3, playback.StepIndex);
        return Placements(fixture.Elements());
    }

    private static float[] Placements(List<Entity> elements)
    {
        var values = new float[elements.Count * 3];
        for (int index = 0; index < elements.Count; index++)
        {
            Vector3 position = elements[index].RootComponent!.LocalPosition;
            values[index * 3] = position.X;
            values[index * 3 + 1] = position.Y;
            values[index * 3 + 2] = position.Z;
        }

        return values;
    }

    private static void AssertSamePlacements(List<Entity> expected, List<Entity> actual)
        => Assert.Equal(Placements(expected), Placements(actual));

    // Four markers on the hand: followed and fixed step_start, fixed and followed logical pose.
    [Fact]
    public void AnAnchorWithTheYawOfTheRoot_PlaysInThePreview_WithoutPreviewCode()
    {
        using var fixture = new Fixture();
        var actor = fixture.AddClipStandIn();
        Quaternion yaw = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
        Quaternion tilted = yaw * Quaternion.CreateFromAxisAngle(Vector3.Right, 0.5f);
        actor.LocalOrientation = tilted;
        fixture.World.Update(0f);

        var effect = new VisualEffectAsset { Name = "axes", DurationSeconds = 1.0 };
        effect.Elements.Add(Follower(EffectAnchorAxes.Bone));
        effect.Elements.Add(Follower(EffectAnchorAxes.RootYaw));
        using var playback = new VisualEffectPreviewPlayback(fixture.World)
        {
            StepsPerSecond = 0, Target = actor.Owner, ClipName = "Reach", Loop = false,
        };
        Assert.True(playback.Start(effect), playback.Failure);

        var bone = fixture.Elements()[0].RootComponent!;
        var heading = fixture.Elements()[1].RootComponent!;
        for (int frame = 1; frame <= 3; frame++)
        {
            playback.Update(0.1f);
            // The position follows the hand in both; only the axes differ: the yaw of the root, without its tilt.
            Assert.Equal(bone.LocalPosition, heading.LocalPosition);
            Assert.True(MathF.Abs(Quaternion.Dot(yaw, heading.LocalOrientation)) >= 1f - 1e-5f);
            Assert.True(MathF.Abs(Quaternion.Dot(yaw, bone.LocalOrientation)) < 0.99f);
        }

        VisualEffectMeshElement Follower(EffectAnchorAxes axes) => new()
        {
            ModelAssetId = fixture.ModelId,
            Anchor = new EffectAnchorData { Target = "$actor", Bone = "Hand", InheritBoneRotation = true, Axes = axes },
        };
    }

    private static VisualEffectAsset ClipMarkers(Fixture fixture, double duration = 1.0)
    {
        var effect = new VisualEffectAsset { Name = "markers", DurationSeconds = duration };
        effect.Elements.Add(Marker(EffectBonePoseSample.StepStart, follow: true));
        effect.Elements.Add(Marker(EffectBonePoseSample.StepStart, follow: false));
        effect.Elements.Add(Marker(EffectBonePoseSample.CurrentLogicalPose, follow: false));
        effect.Elements.Add(Marker(EffectBonePoseSample.CurrentLogicalPose, follow: true));
        return effect;

        VisualEffectMeshElement Marker(EffectBonePoseSample sample, bool follow) => new()
        {
            ModelAssetId = fixture.ModelId,
            Anchor = new EffectAnchorData { Target = "$actor", Bone = "Hand", BonePoseSample = sample, Follow = follow },
        };
    }

    private static int ExtraDirectorCount(World world)
        => ((System.Collections.ICollection)typeof(CasaEngine.Framework.Scene.World.WorldRuntimeSystems)
            .GetField("_extraCutsceneDirectors", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(world.RuntimeSystems)!).Count;

    private sealed class UpdateObserver : EntityComponent
    {
        public VisualEffectPreviewPlayback Playback { get; set; }
        public List<(int Step, float Seconds)> Updates { get; } = new();

        public override void Update(float elapsedTime) => Updates.Add((Playback.StepIndex, elapsedTime));

        public override EntityComponent Clone() => new UpdateObserver();
    }

    [Fact]
    public void ARotationTrackAndAMeshFlipbook_PlayInThePreview_WithoutPreviewCode()
    {
        using var fixture = new Fixture();
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate };
        VisualEffectAsset effect = fixture.Effect(4.0);
        var mesh = Assert.IsType<VisualEffectMeshElement>(effect.Elements[0]);
        var turn = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        turn.AddVectorKey(0.0, Vector3.Zero);
        turn.AddVectorKey(1.0, new Vector3(0f, 40f, 0f));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, turn));
        mesh.Flipbook = new VisualEffectMeshFlipbook { Columns = 4, Rows = 1, FramesPerSecond = Rate };

        Assert.True(playback.Start(effect, startStep: 3));

        // Step 3 at 4 steps per second: 30 degrees about Y, and image 3, the last cell of the row.
        var model = Assert.IsType<StaticModelComponent>(Assert.Single(fixture.Elements()).RootComponent);
        Assert.True(Quaternion.Dot(VisualEffectRuntime.ComposeRotation(new Vector3(0f, 30f, 0f)), model.LocalOrientation) >= 1f - 1e-6f);
        Assert.Equal(new Vector4(0.25f, 1f, 0.75f, 0f), model.EffectDraw!.UvTransform);
    }

    [Fact]
    public void APositionTrack_PlaysInThePreview_WithoutPreviewCode()
    {
        using var fixture = new Fixture();
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate };
        VisualEffectAsset effect = fixture.Effect(4.0);
        var mesh = Assert.IsType<VisualEffectMeshElement>(effect.Elements[0]);
        var pivot = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        pivot.AddVectorKey(0.0, Vector3.Zero);
        pivot.AddVectorKey(1.0, new Vector3(0f, 2f, 0f));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, pivot));

        Assert.True(playback.Start(effect, startStep: 2));

        // Step 2 at 4 steps per second: half of the way, 1 m above the anchor at the origin.
        var model = Assert.Single(fixture.Elements()).RootComponent!;
        Assert.Equal(new Vector3(0f, 1f, 0f), model.LocalPosition);
        playback.StepOnce();
        Assert.Equal(new Vector3(0f, 1.5f, 0f), model.LocalPosition);
    }

    /// <summary>ADR-0410: the preview plays the morph of an effect, and going back replays it from its start.</summary>
    [Fact]
    public void AMorph_IsPlayed_AndGoingBackGivesTheShapeItHadThen()
    {
        using var fixture = new Fixture();
        VisualEffectAsset effect = fixture.Effect(3.0);
        var mesh = Assert.IsType<VisualEffectMeshElement>(effect.Elements[0]);
        mesh.ModelAssetId = fixture.AddModel(MorphModels.Create());
        mesh.Morph = new VisualEffectMeshMorph { Clip = MorphModels.Slide, Speed = 2.0, Loop = true };
        using var playback = new VisualEffectPreviewPlayback(fixture.World) { StepsPerSecond = Rate, Loop = false };
        Assert.True(playback.Start(effect), playback.Failure);
        Assert.Equal(0f, ShownX());

        playback.ReplayTo(1.25);
        while (playback.ReplayTargetSeconds.HasValue)
        {
            playback.Update(0f);
        }

        Assert.Equal(25f, ShownX(), 3);

        Assert.True(playback.Start(effect), playback.Failure);
        playback.ReplayTo(0.5);
        while (playback.ReplayTargetSeconds.HasValue)
        {
            playback.Update(0f);
        }

        Assert.Equal(10f, ShownX(), 3);

        float ShownX()
        {
            var model = Assert.IsType<StaticModelComponent>(fixture.Elements().Single(entity => !entity.ToBeRemoved).RootComponent);
            StaticMorphMeshInstance instance = Assert.Single(model.MorphInstances);
            instance.Show(model.EffectDraw.DrawnMorphTime);
            return (instance.Positions[0].X + instance.Positions[2].X) / 2f;
        }
    }

    private sealed class Fixture : IDisposable
    {
        private readonly Dictionary<Guid, AssetInfo> _infos = new();
        private readonly Dictionary<string, object> _models = new();
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-vfx-entity-" + Guid.NewGuid().ToString("N"));

        public Fixture()
        {
            Directory.CreateDirectory(_directory);
            var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
            typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());
            var manager = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, _directory, id => _infos.GetValueOrDefault(id)),
            };
            manager.RegisterAssetLoader(typeof(StaticModel), new MapLoader(_models));
            manager.RegisterAssetLoader(typeof(SkinnedMesh), new MapLoader(_models));
            manager.RegisterAssetLoader(typeof(Entity), new AssetLoader<Entity>());
            typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.AssetContentManager)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(game, manager);
            World = new World();
            typeof(World).GetField($"<{nameof(World.Game)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(World, game);

            ModelId = Guid.NewGuid();
            string fileName = $"model-{ModelId:N}.asset";
            _infos[ModelId] = new AssetInfo(ModelId) { Name = "model", FileName = fileName };
            _models[fileName] = new StaticModel();
        }

        public World World { get; }

        public Guid ModelId { get; }

        public SkinnedMeshComponent AddSpawnStandIn()
        {
            typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(World.Game, new GameManager(null));
            var actor = PlaySoundAtEntityCutsceneActionTests.AddSkinnedActor(World, "Actor", Vector3.Zero);
            World.Update(0);
            return actor;
        }

        // A two-joint stand-in named "Actor" whose one-second "Reach" clip moves the hand linearly from 0 to 6.6 m along X.
        public SkinnedMeshComponent AddClipStandIn()
        {
            typeof(CasaEngineGame).GetField("<GameManager>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(World.Game, new GameManager(null));
            var actor = new SkinnedMeshComponent { SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh(reachX: 6.6f) };
            World.AddRuntimeEntityImmediate(new Entity { Name = "Actor", RootComponent = actor });
            World.Update(0f);
            return actor;
        }

        public Guid AddSkinnedMesh()
        {
            var id = Guid.NewGuid();
            string fileName = $"mesh-{id:N}.model";
            _infos[id] = new AssetInfo(id) { Name = "mesh", FileName = fileName };
            _models[fileName] = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh();
            return id;
        }

        public Guid AddModel(StaticModel model)
        {
            var id = Guid.NewGuid();
            string fileName = $"model-{id:N}.asset";
            _infos[id] = new AssetInfo(id) { Name = "model", FileName = fileName };
            _models[fileName] = model;
            return id;
        }

        public Guid SaveEntity(Entity entity)
        {
            var id = Guid.NewGuid();
            string fileName = $"entity-{id:N}.entity";
            var document = new JObject();
            EditorEntityJsonSerializer.SaveEntity(entity, document);
            File.WriteAllText(Path.Combine(_directory, fileName), document.ToString());
            _infos[id] = new AssetInfo(id) { Name = entity.Name, FileName = fileName };
            return id;
        }

        public VisualEffectAsset Effect(double duration)
        {
            var effect = new VisualEffectAsset { Name = "spark", DurationSeconds = duration };
            effect.Elements.Add(new VisualEffectMeshElement
            {
                ModelAssetId = ModelId,
                Anchor = new EffectAnchorData { Position = Vector3.Zero },
            });
            return effect;
        }

        public List<Entity> Elements()
            => World.Entities.Where(entity => entity.Name != null && entity.Name.StartsWith("Effect '", StringComparison.Ordinal)).ToList();

        public void Dispose()
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private sealed class MapLoader : IAssetLoader
    {
        private readonly Dictionary<string, object> _map;

        public MapLoader(Dictionary<string, object> map) => _map = map;

        public object LoadAsset(string fileName, AssetContentManager assetContentManager) => _map[Path.GetFileName(fileName)];

        public bool IsFileSupported(string fileName) => true;
    }
}
