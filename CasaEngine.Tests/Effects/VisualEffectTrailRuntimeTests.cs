using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>
/// The samples of a trail element (ADR-0380), on a director whose clock the game advances at <see cref="Rate"/> steps per second:
/// one pair of world points per active step, read from the rigid axes of a bone, kept in a ring allocated once.
/// </summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static VisualEffectTrailElement Trail(string bone = "Hand", double lifetime = 100.0, int maxSamples = 16, double? end = null,
        EffectBonePoseSample sample = EffectBonePoseSample.CurrentLogicalPose, string name = "")
    {
        return new VisualEffectTrailElement
        {
            Name = name,
            EndSeconds = end,
            Anchor = new EffectAnchorData { Target = "Actor", Bone = bone, BonePoseSample = sample },
            Base = Vector3.Zero,
            Tip = new Vector3(0f, 0f, -1f),
            SegmentLifetimeSeconds = lifetime,
            MaxSamples = maxSamples,
        };
    }

    private static EffectTrailSamples Samples(CutsceneDirector director, int effectId, int element = 0)
        => director.FindEffect(effectId)!.GetTrailSamples(element)!;

    // One local pose per actor: the model pose skips a local pose whose version it has already read.
    private static void SetHand(SkinnedMeshComponent actor, SkeletonPoseLocal pose, Vector3 position, float yawRadians)
    {
        pose.SetTransform(1, new BoneTransform(position, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yawRadians), new Vector3(2f, 3f, 4f)));
        actor.CurrentModelPose.UpdateFromLocalPose(pose);
    }

    [Fact]
    public void ATrailSamplesTheRigidAxesOfItsBoneAtEveryStep()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(10f, 0f, 0f));
        SkeletonPoseLocal pose = actor.CurrentModelPose.Skeleton.CreateLocalBindPose();
        SetHand(actor, pose, Vector3.UnitX, 0f);
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, Trail()));
        Assert.True(id > 0, director.LastEffectFailure);

        for (int step = 0; step < 4; step++)
        {
            if (step > 0)
            {
                SetHand(actor, pose, Vector3.UnitX, step * MathHelper.PiOver2);
                director.Step();
            }

            EffectTrailSamples samples = Samples(director, id);
            Assert.Equal(step + 1, samples.Logic.Count);
            samples.Get(samples.Logic, 0, out Vector3 basePosition, out Vector3 tipPosition, out double time);
            Vector3 expectedTip = new Vector3(11f, 0f, 0f)
                + Vector3.Transform(new Vector3(0f, 0f, -1f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, step * MathHelper.PiOver2));
            Assert.True(Vector3.Distance(new Vector3(11f, 0f, 0f), basePosition) <= 1e-5f, $"base {basePosition}");
            Assert.True(Vector3.Distance(expectedTip, tipPosition) <= 1e-5f, $"tip {tipPosition}, expected {expectedTip}");
            Assert.Equal(step / (double)Rate, time);
        }

        // The first step has one sample and no segment.
        Assert.Equal(3, Samples(director, id).CountLivingSegments(Samples(director, id).Logic, 3.0 / Rate));
    }

    [Fact]
    public void AnOriginShiftOfTheGroup_MovesTheSamplesOfATrail()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(1f, 0f, 0f));
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, Trail(bone: null)));
        Assert.True(id > 0, director.LastEffectFailure);
        director.Step();
        director.Step();

        var offset = new Vector3(100f, 0f, -50f);
        fixture.World.ShiftEntities(fixture.World.Entities.Where(entity => entity.IsEffectElement).ToList(), offset);
        actor.LocalPosition += offset;   // the fixture's actor is not attached to the world: it is moved by hand
        director.Step();

        Assert.Equal(new Vector3(101f, 0f, -50f), actor.Position);
        EffectTrailSamples samples = Samples(director, id);
        Assert.Equal(4, samples.Logic.Count);
        for (int age = 0; age < samples.Logic.Count; age++)
        {
            samples.Get(samples.Logic, age, out Vector3 basePosition, out Vector3 tipPosition, out _);
            Assert.True(Vector3.Distance(new Vector3(101f, 0f, -50f), basePosition) <= 1e-4f, $"base {age}: {basePosition}");
            Assert.True(Vector3.Distance(new Vector3(101f, 0f, -51f), tipPosition) <= 1e-4f, $"tip {age}: {tipPosition}");
        }
    }

    [Fact]
    public void ATrailWithoutABone_SamplesTheRootOfItsEntity()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(1f, 2f, 3f));
        actor.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2);
        actor.LocalScale = new Vector3(5f, 5f, 5f);
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, Trail(bone: null)));
        Assert.True(id > 0, director.LastEffectFailure);

        EffectTrailSamples samples = Samples(director, id);
        samples.Get(samples.Logic, 0, out Vector3 basePosition, out Vector3 tipPosition, out _);
        Assert.True(Vector3.Distance(new Vector3(1f, 2f, 3f), basePosition) <= 1e-5f, $"base {basePosition}");
        Assert.True(Vector3.Distance(new Vector3(0f, 2f, 3f), tipPosition) <= 1e-5f, $"tip {tipPosition}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void ASegmentLivesForItsLifetimeInSteps(int lifetimeSteps)
    {
        var fixture = new Fixture();
        fixture.AddActor("Actor");
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, Trail(lifetime: lifetimeSteps / (double)Rate)));
        Assert.True(id > 0, director.LastEffectFailure);

        for (int step = 0; step < 8; step++)
        {
            if (step > 0)
            {
                director.Step();
            }

            EffectTrailSamples samples = Samples(director, id);
            Assert.Equal(Math.Min(step, lifetimeSteps), samples.CountLivingSegments(samples.Logic, step / (double)Rate));
        }
    }

    [Fact]
    public void AFullRingOverwritesItsOldestSample()
    {
        var fixture = new Fixture();
        fixture.AddActor("Actor");
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, Trail(maxSamples: 3)));
        Assert.True(id > 0, director.LastEffectFailure);
        for (int step = 0; step < 5; step++)
        {
            director.Step();
        }

        EffectTrailSamples samples = Samples(director, id);
        Assert.Equal(3, samples.Logic.Count);
        Assert.Equal(5.0 / Rate, samples.GetTime(samples.Logic, 0));
        Assert.Equal(4.0 / Rate, samples.GetTime(samples.Logic, 1));
        Assert.Equal(3.0 / Rate, samples.GetTime(samples.Logic, 2));
        Assert.Equal(2, samples.CountLivingSegments(samples.Logic, 5.0 / Rate));
    }

    [Fact]
    public void AStepStartTrail_ReadsThePoseOfTheStartOfTheStep_AsAStepStartAnchor()
    {
        var fixture = new Fixture();
        AddStepPoseActor(fixture);
        CutsceneDirector producer = StartStepPoseClip(fixture);
        CutsceneDirector effects = fixture.World.RuntimeSystems.CreateCutsceneDirector(15);
        VisualEffectMeshElement witness = Mesh(fixture, 0, null);
        witness.Anchor = new EffectAnchorData { Target = "Actor", Bone = "Hand", BonePoseSample = EffectBonePoseSample.StepStart };
        int id = effects.PlayEffect(Effect(1, Trail(sample: EffectBonePoseSample.StepStart), witness));
        Assert.True(id > 0, effects.LastEffectFailure);
        SceneComponent witnessRoot = Assert.Single(fixture.Elements(), entity => entity.Name.EndsWith(" element 1", StringComparison.Ordinal)).RootComponent!;

        for (int step = 0; step < 3; step++)
        {
            producer.Step();
            effects.Step();
            EffectTrailSamples samples = Samples(effects, id);
            samples.Get(samples.Logic, 0, out Vector3 basePosition, out _, out _);
            AssertNear(witnessRoot.LocalPosition, basePosition);
        }

        AssertNear(1.32f, witnessRoot.LocalPosition.X);
    }

    [Fact]
    public void AStepStartTrailWithoutASample_UsesTheLogicalPoseAndWarnsOnce()
    {
        var fixture = new Fixture();
        AddStepPoseActor(fixture);
        StartStepPoseClip(fixture, sample: false);
        CutsceneDirector effects = fixture.Director();
        var logger = new AnchorWarningLogger();
        Logs.AddLogger(logger);
        int id;
        try
        {
            id = effects.PlayEffect(Effect(10, Trail(sample: EffectBonePoseSample.StepStart, name: "Ribbon")));
            Assert.True(id > 0, effects.LastEffectFailure);
            effects.Step();
            effects.Step();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Equal(3, Samples(effects, id).Logic.Count);
        string warning = Assert.Single(logger.Warnings);
        Assert.Contains("trail 'Ribbon'", warning);
        Assert.Contains("using the current logical pose", warning);
    }

    [Fact]
    public void ALostAnchorAddsNoSample_WarnsOnce_AndTheSegmentsKeepAgeing()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor");
        CutsceneDirector director = fixture.Director();
        var logger = new AnchorWarningLogger();
        Logs.AddLogger(logger);
        int id;
        try
        {
            id = director.PlayEffect(Effect(10.0, Trail(lifetime: 3.0 / Rate)));
            Assert.True(id > 0, director.LastEffectFailure);
            director.Step();
            director.Step();
            actor.Owner.Destroy();
            for (int step = 3; step < 6; step++)
            {
                director.Step();
            }
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        EffectTrailSamples samples = Samples(director, id);
        Assert.Equal(3, samples.Logic.Count);
        Assert.Equal(2.0 / Rate, samples.GetTime(samples.Logic, 0));
        Assert.Equal(2, samples.CountLivingSegments(samples.Logic, 2.0 / Rate));
        Assert.Equal(1, samples.CountLivingSegments(samples.Logic, 4.0 / Rate));
        Assert.Equal(0, samples.CountLivingSegments(samples.Logic, 5.0 / Rate));
        Assert.Contains("cannot be read", Assert.Single(logger.Warnings));
    }

    [Fact]
    public void AfterItsEnd_ATrailAddsNoSample_AndWithoutAClockItIsReleasedAtOnce()
    {
        var fixture = new Fixture();
        fixture.AddActor("Actor");
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, Trail(end: 2.0 / Rate)));
        Assert.True(id > 0, director.LastEffectFailure);
        EffectTrailSamples samples = Samples(director, id);
        director.Step();
        Assert.Equal(2, samples.Logic.Count);

        // The element ends at step 2: no sample of that step. Without a render clock it is released at once, which empties the ring;
        // under a clock the ring is kept until the release (ADR-0378, VisualEffectRenderClockTests).
        director.Step();
        director.Step();
        Assert.Equal(0, samples.Logic.Count);

        int again = director.PlayEffect(Effect(10.0, Trail(end: 2.0 / Rate)));
        Assert.Equal(1, Samples(director, again).Logic.Count);
    }

    /// <summary>
    /// ADR-0380, known limit (a): a step-start pose is composed with the current matrix of the mesh. At the step where the root of the
    /// mesh is moved by d, the sample is moved by all of d, and the segment that touches it links the old and the new place. A host
    /// that moves the root while the clip pose compensates the move therefore sees one long segment.
    /// </summary>
    [Fact]
    public void AStepStartSampleTakesTheWholeJumpOfTheRoot_IsAKnownLimit()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = AddStepPoseActor(fixture);
        CutsceneDirector producer = StartStepPoseClip(fixture);
        CutsceneDirector effects = fixture.World.RuntimeSystems.CreateCutsceneDirector(15);
        int id = effects.PlayEffect(Effect(1, Trail(sample: EffectBonePoseSample.StepStart)));
        Assert.True(id > 0, effects.LastEffectFailure);
        producer.Step();
        effects.Step();

        var jump = new Vector3(0f, 0f, 5f);
        producer.Step();
        actor.LocalPosition += jump;
        effects.Step();

        EffectTrailSamples samples = Samples(effects, id);
        samples.Get(samples.Logic, 0, out Vector3 after, out _, out _);
        samples.Get(samples.Logic, 1, out Vector3 before, out _, out _);
        AssertNear(new Vector3(0.44f, 0f, 0f) + jump, after - before);
    }

    /// <summary>ADR-0380, known limit (b): a teleported anchor draws a segment from its old place to its new one.</summary>
    [Fact]
    public void ATeleportedAnchorGivesASegmentBetweenItsTwoPlaces_IsAKnownLimit()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor");
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, Trail(bone: null)));
        Assert.True(id > 0, director.LastEffectFailure);
        actor.LocalPosition = new Vector3(100f, 0f, 0f);
        director.Step();

        EffectTrailSamples samples = Samples(director, id);
        samples.Get(samples.Logic, 0, out Vector3 after, out _, out _);
        samples.Get(samples.Logic, 1, out Vector3 before, out _, out _);
        AssertNear(new Vector3(100f, 0f, 0f), after - before);
        Assert.Equal(1, samples.CountLivingSegments(samples.Logic, 1.0 / Rate));
    }

    [Fact]
    public void SamplingATrailAllocatesNothing()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor");
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(1000.0, Trail(), Trail(bone: null)));
        Assert.True(id > 0, director.LastEffectFailure);
        for (int step = 0; step < 4; step++)
        {
            director.AdvanceEffects(StepSeconds);
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 100; step++)
        {
            director.AdvanceEffects(StepSeconds);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.Equal(16, Samples(director, id).Logic.Count);
        GC.KeepAlive(actor);
    }

    // ---- Drawing (T2.2) ---------------------------------------------------------------------------------------

    private static readonly FieldInfo RendererPackets
        = typeof(ParticleRendererComponent).GetField("_packets", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static readonly FieldInfo RendererReservedExplicitQuads
        = typeof(ParticleRendererComponent).GetField("_reservedExplicitQuads", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private static List<ParticleRenderPacket> Packets(ParticleRendererComponent renderer)
        => (List<ParticleRenderPacket>)RendererPackets.GetValue(renderer)!;

    private static void ClearRenderer(ParticleRendererComponent renderer)
    {
        Packets(renderer).Clear();
        renderer.ExplicitQuads.Clear();
    }

    // A trail on the root of an actor moved one metre along x at each step: four samples, three segments.
    private static (EffectTrailComponent Component, ParticleRendererComponent Renderer, CutsceneDirector Director, Entity Element)
        DrawnTrail(Fixture fixture, VisualEffectTrailElement trail, Vector3 camera)
    {
        var renderer = new ParticleRendererComponent(fixture.World.Game);
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(10f, 0f, 0f));
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, trail));
        Assert.True(id > 0, director.LastEffectFailure);
        for (int step = 1; step <= 3; step++)
        {
            actor.LocalPosition = new Vector3(10f + step, 0f, 0f);
            director.Step();
        }

        Entity element = Assert.Single(fixture.Elements());
        fixture.World.SetCurrentRenderFrame(new RenderFrame(Matrix.Identity, Matrix.Identity, camera, new Rectangle(0, 0, 64, 64)));
        return ((EffectTrailComponent)element.RootComponent!, renderer, director, element);
    }

    [Fact]
    public void ATrailSubmitsOneExplicitQuadPerLivingSegment_WithTheFixedValuesOfItsPackets()
    {
        var fixture = new Fixture();
        var camera = new Vector3(0f, 5f, 0f);
        (EffectTrailComponent component, ParticleRendererComponent renderer, CutsceneDirector director, Entity element)
            = DrawnTrail(fixture, Trail(bone: null), camera);
        Assert.True(element.IsVisible);
        Assert.Equal(16, (int)RendererReservedExplicitQuads.GetValue(renderer)!);

        component.Draw(0f);

        List<ParticleRenderPacket> packets = Packets(renderer);
        Assert.Equal(3, packets.Count);
        Assert.Equal(3, component.LastSubmittedSegmentCount);
        for (int segment = 0; segment < 3; segment++)
        {
            ParticleRenderPacket packet = packets[segment];
            var quad = new ParticleExplicitQuad();
            EffectTrailComponent.BuildQuad(Trail(bone: null), component.Samples,
                component.Samples.Logic, segment, 3.0 / Rate, Vector3.One, 1f, ref quad);
            Vector3 center = (quad.Position0 + quad.Position1 + quad.Position2 + quad.Position3) * 0.25f;
            Assert.Equal(segment, packet.ExplicitQuadIndex);
            Assert.Equal(new Vector3(12.5f - segment, 0f, -0.5f), center);
            Assert.Equal(center, packet.Position);
            Assert.Equal(Vector3.DistanceSquared(center, camera), packet.DistanceToCameraSquared);
            Assert.Equal(3000, packet.RenderQueue);
            Assert.Equal(0, packet.Layer);
            Assert.Equal(ParticleSortMode.Distance, packet.SortMode);
            Assert.True(packet.DepthTest);
            Assert.False(packet.DepthWrite);
            Assert.Equal(ParticleBlendMode.Alpha, packet.BlendMode);
            Assert.Equal(ParticleRenderMode.Billboard, packet.RenderMode);
            Assert.Equal(Guid.Empty, packet.TextureAssetId);
        }

        // The capacity reserved for the trail goes back to the renderer with its element.
        director.StopEffects();
        Assert.True(element.ToBeRemoved);
        fixture.World.RemoveEntityImmediate(element);
        Assert.Equal(0, (int)RendererReservedExplicitQuads.GetValue(renderer)!);
    }

    [Fact]
    public void TheTracksOfATrail_GiveTheColourOpacityBlendAndVisibilityOfItsQuads()
    {
        var fixture = new Fixture();
        VisualEffectTrailElement trail = Trail(bone: null);
        trail.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, Color(new Vector4(0.5f, 0.25f, 1f, 1f))));
        trail.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, Number(EffectTrackInterpolation.Step, (0.0, 0.5f))));
        var blend = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);
        blend.AddEnumKey(0.0, (int)RiggedMaterialBlendMode.Additive);
        trail.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Blend, blend));
        var visible = new EffectTrack(EffectTrackKind.Boolean, EffectTrackInterpolation.Step);
        visible.AddBooleanKey(0.0, true);
        visible.AddBooleanKey(3.0 / Rate, false);
        trail.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, visible));
        (EffectTrailComponent component, ParticleRendererComponent renderer, _, Entity element)
            = DrawnTrail(fixture, trail, Vector3.Zero);

        Assert.Equal(new Vector3(0.5f, 0.25f, 1f), component.ColorMultiplier);
        Assert.Equal(0.5f, component.Opacity);
        Assert.Equal(RiggedMaterialBlendMode.Additive, component.Blend);
        Assert.False(element.IsVisible);
        component.Draw(0f);
        Assert.All(Packets(renderer), packet => Assert.Equal(ParticleBlendMode.Additive, packet.BlendMode));
    }

    [Fact]
    public void DrawingATrailAllocatesNothing()
    {
        var fixture = new Fixture();
        (EffectTrailComponent component, ParticleRendererComponent renderer, _, _) = DrawnTrail(fixture, Trail(bone: null), Vector3.Zero);
        component.Draw(0f);
        ClearRenderer(renderer);

        // Five draws of three segments stay within the sixteen packets and quads the trail reserved.
        long before = AllocationWindow.Start();
        for (int draw = 0; draw < 5; draw++)
        {
            component.Draw(0f);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(15, Packets(renderer).Count);
        Assert.Equal(0, allocated);
    }
}
