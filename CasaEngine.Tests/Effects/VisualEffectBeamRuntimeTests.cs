using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Particles;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>A beam in a world (ADR-0416): its two ends, its time, its tracks, its place in the spatial index and its packet.</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static VisualEffectBeamElement Beam(EffectAnchorData from, EffectAnchorData to) => new()
    {
        Anchor = from, EndAnchor = to, Segments = 8, Width = 0.2f, Jitter = 0.4f,
    };

    private static EffectAnchorData On(string target, string bone = null, bool follow = true) => new() { Target = target, Bone = bone, Follow = follow };

    private static VisualEffectPropertyTrack Constant(VisualEffectProperty property, float value)
        => new(property, Number(EffectTrackInterpolation.Linear, (0.0, value)));

    private static EffectBeamComponent PlayBeam(CutsceneDirector director, Fixture fixture, VisualEffectAsset effect)
        => (EffectBeamComponent)Play(director, fixture, effect);

    private static EffectBeamPose Pose(EffectBeamComponent beam) => beam.GetDrawnPose(out _);

    private static void AssertEnds(EffectBeamComponent beam, Vector3 start, Vector3 end)
    {
        AssertNear(start, Pose(beam).Start);
        AssertNear(end, Pose(beam).End);
    }

    [Fact]
    public void ABeam_HoldsOnTwoBonesOfOneEntityAtEveryStep()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(1f, 2f, 3f));
        var pose = actor.CurrentModelPose.Skeleton.CreateLocalBindPose();
        SetHandPose(actor, pose, new Vector3(2f, 0f, 0f), Vector3.UnitX);
        CutsceneDirector director = fixture.Director();
        EffectBeamComponent beam = PlayBeam(director, fixture, Effect(3.0, Beam(On("Actor", "Root"), On("Actor", "Hand"))));
        AssertEnds(beam, new Vector3(1f, 2f, 3f), new Vector3(3f, 2f, 3f));

        SetHandPose(actor, pose, new Vector3(0f, 6f, 0f), Vector3.UnitX);
        director.Step();
        AssertEnds(beam, new Vector3(1f, 2f, 3f), new Vector3(1f, 8f, 3f));
    }

    [Fact]
    public void EachEnd_FollowsItsTargetOrKeepsTheFirstPlaceItRead()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent hero = fixture.AddActor("Hero", new Vector3(1f, 0f, 0f));
        SkinnedMeshComponent foe = fixture.AddActor("Foe", new Vector3(5f, 0f, 0f));
        CutsceneDirector director = fixture.Director();
        EffectBeamComponent beam = PlayBeam(director, fixture, Effect(3.0, Beam(On("Hero", follow: false), On("Foe"))));

        hero.LocalPosition = new Vector3(0f, 9f, 0f);
        foe.LocalPosition = new Vector3(0f, 0f, 9f);
        director.Step();
        AssertEnds(beam, new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 9f));
    }

    [Fact]
    public void ATargetThatDies_LeavesItsEndInPlace_WithOneWarning()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent foe = fixture.AddActor("Foe", new Vector3(5f, 0f, 0f));
        CutsceneDirector director = fixture.Director();
        var logger = new AnchorWarningLogger();
        Logs.AddLogger(logger);
        try
        {
            EffectBeamComponent beam = PlayBeam(director, fixture, Effect(3.0, Beam(At(1f), On("Foe"))));
            fixture.World.Entities.Remove(foe.Owner!);
            Steps(director, 3);
            AssertEnds(beam, new Vector3(1f, 0f, 0f), new Vector3(5f, 0f, 0f));
            Assert.True(beam.Owner!.IsVisible);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Contains("keeps its last placement", Assert.Single(logger.Warnings), StringComparison.Ordinal);
    }

    [Fact]
    public void AnEndUnreadableAtTheStart_HidesTheBeam_AndItsAgeStillCountsFromItsStart()
    {
        var fixture = new Fixture();
        Entity foe = fixture.AddActor("Foe", new Vector3(5f, 0f, 0f)).Owner!;
        CutsceneDirector director = fixture.Director();
        VisualEffectBeamElement element = Beam(At(1f), On("Foe"));
        element.StartSeconds = 0.25;
        var logger = new AnchorWarningLogger();
        Logs.AddLogger(logger);
        try
        {
            EffectBeamComponent beam = PlayBeam(director, fixture, Effect(4.0, element));
            fixture.World.Entities.Remove(foe);
            Steps(director, 3);
            Assert.False(beam.Owner!.IsVisible);

            fixture.World.Entities.Add(foe);
            director.Step();
            Assert.True(beam.Owner.IsVisible);
            AssertEnds(beam, new Vector3(1f, 0f, 0f), new Vector3(5f, 0f, 0f));
            Assert.Equal(0.75, beam.Age, 6);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Contains("until both of its ends are read", Assert.Single(logger.Warnings), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnEndWithAnExtendedPlacementThatCannotBeReadAtTheLaunch_RefusesIt(bool first)
    {
        var fixture = new Fixture();
        fixture.EnterRoot("Flat", new TransformComponent { LocalScale = Vector3.Zero });
        var flat = new EffectAnchorData { Target = "Flat", OffsetInBoneSpace = true };
        CutsceneDirector director = fixture.Director();

        Assert.Equal(0, director.PlayEffect(Effect(3.0, first ? Beam(flat, At(1f)) : Beam(At(1f), flat))));
        Assert.Contains("beam", director.LastEffectFailure, StringComparison.Ordinal);
        Assert.Contains("cannot provide a valid rigid pose", director.LastEffectFailure, StringComparison.Ordinal);
        Assert.Equal(0, director.EffectCount);
        Assert.True(Assert.Single(fixture.World.Entities, entity => entity.RootComponent is EffectBeamComponent).ToBeRemoved);
    }

    [Fact]
    public void WithoutItsOwnAnchor_ABeamTakesTheOneOfTheAction_UnlessItIsACamera()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.Equal(0, director.PlayEffect(Effect(3.0, Beam(null, At(5f)))));
        Assert.Contains("no anchor", director.LastEffectFailure, StringComparison.Ordinal);
        Assert.Equal(0, director.PlayEffect(Effect(3.0, Beam(null, At(5f))), new EffectAnchorData { Camera = new EffectCameraAnchorData { Distance = 2f } }));
        Assert.Contains("no place in the world", director.LastEffectFailure, StringComparison.Ordinal);
        Assert.Equal(0, director.PlayEffect(Effect(3.0, Beam(At(1f), On("Nobody")))));
        Assert.Contains("end_anchor: the anchor entity 'Nobody'", director.LastEffectFailure, StringComparison.Ordinal);

        Assert.True(director.PlayEffect(Effect(3.0, Beam(null, At(5f))), At(2f)) > 0, director.LastEffectFailure);
        AssertEnds((EffectBeamComponent)Assert.Single(fixture.Elements()).RootComponent!, new Vector3(2f, 0f, 0f), new Vector3(5f, 0f, 0f));
    }

    // The first step that shows the element is late on its start, by a time that depends on the rate: the shape does not.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AStartBetweenTwoSteps_GivesTheSameShapeAtEveryRate(bool waits)
    {
        RibbonPoint[] expected = null;
        foreach (int rate in new[] { 15, 60, 0 })
        {
            var fixture = new Fixture();
            Entity foe = fixture.AddActor("Foe", new Vector3(5f, 0f, 0f)).Owner!;
            CutsceneDirector director = rate > 0 ? fixture.World.RuntimeSystems.CreateCutsceneDirector(rate) : fixture.World.CutsceneDirector;
            VisualEffectBeamElement element = Beam(At(1f), On("Foe"));
            element.StartSeconds = 0.1;
            element.JitterIntervalSeconds = 0.03;
            element.JitterSmooth = true;
            element.JitterScrollSpeed = 1f;
            EffectBeamComponent beam = PlayBeam(director, fixture, Effect(3.0, element));
            if (waits)
            {
                fixture.World.Entities.Remove(foe);
            }

            Advance(0, 2);
            if (waits)
            {
                Assert.False(beam.Owner!.IsVisible);
                fixture.World.Entities.Add(foe);
            }

            Advance(2, 3);
            Assert.Equal(0.1, beam.Age, 6);
            var points = new RibbonPoint[EffectBeamShape.GetMaxPoints(element.Segments)];
            EffectBeamPose pose = Pose(beam);
            points = points[..EffectBeamShape.BuildBeam(element, in pose, points).Count];
            expected ??= points;
            Assert.Equal(expected.Length, points.Length);
            for (int index = 0; index < points.Length; index++)
            {
                Assert.True(Vector3.Distance(expected[index].Position, points[index].Position) < 1e-4f, $"rate {rate}, point {index}");
            }

            // In fifteenths of a second.
            void Advance(int from, int to)
            {
                if (rate > 0)
                {
                    Steps(director, (to - from) * rate / 15);
                }
                else
                {
                    director.AdvanceEffects((to - from) / 15f);
                }
            }
        }
    }

    [Fact]
    public void TwoBeamsOfAnEffect_HaveTwoShapes_AndARestartGivesThemBack()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        VisualEffectAsset effect = Effect(3.0, Beam(At(1f), At(9f)), Beam(At(1f), At(9f)));
        Assert.True(director.PlayEffect(effect) > 0, director.LastEffectFailure);
        Assert.True(director.PlayEffect(effect) > 0, director.LastEffectFailure);
        uint[] seeds = fixture.Elements().Select(entity => Pose((EffectBeamComponent)entity.RootComponent!).Seed).ToArray();

        Assert.NotEqual(seeds[0], seeds[1]);
        Assert.Equal(seeds[..2], seeds[2..]);
    }

    [Fact]
    public void TheVisibleLength_StaysBetweenZeroAndOneAfterItsScale()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        VisualEffectBeamElement element = Beam(At(1f), At(9f));
        EffectTrack track = Number(EffectTrackInterpolation.Linear, (0.0, 0f), (1.0, 1f));
        track.ScaleByParameter = "reach";
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.VisibleLength, track));
        VisualEffectAsset effect = Effect(3.0, element);
        effect.Parameters.Add(new VisualEffectParameter("reach", 3f));
        EffectBeamComponent beam = PlayBeam(director, fixture, effect);

        Assert.Equal(0f, beam.VisibleLength);
        director.Step();
        Assert.Equal(0.75f, beam.VisibleLength, 5);
        director.Step();
        Assert.Equal(1f, beam.VisibleLength);
    }

    [Fact]
    public void AShiftOfTheOrigin_MovesTheTwoEndsAndTheBox()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        EffectBeamComponent beam = PlayBeam(director, fixture, Effect(3.0, Beam(At(1f), At(9f))));
        var offset = new Vector3(0f, 0f, 1000f);
        fixture.World.ShiftEntities([beam.Owner!], offset);

        AssertEnds(beam, new Vector3(1f, 0f, 1000f), new Vector3(9f, 0f, 1000f));
        Assert.True(IsFoundAt(fixture.World, beam.Owner!, new Vector3(5f, 0f, 1000f)));
        Assert.False(IsFoundAt(fixture.World, beam.Owner!, new Vector3(5f, 0f, 0f)));
    }

    [Fact]
    public void ABeam_IsDrawnByAViewThatSeesOneEndOrOnlyItsMiddle()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent foe = fixture.AddActor("Foe", Far + new Vector3(0f, 0f, 200f));
        CutsceneDirector director = fixture.Director();
        EffectBeamComponent beam = PlayBeam(director, fixture, Effect(10.0, Beam(new EffectAnchorData { Position = Far }, On("Foe"))));
        var probe = new DrawProbe();
        beam.AddChildComponent(probe);
        AssertSeen(new Vector3(0f, 0f, 200f));

        // The second end moves alone, after a step that takes the arrival of the probe into the index.
        director.Step();
        foe.LocalPosition = Far + new Vector3(0f, 200f, 0f);
        director.Step();
        AssertSeen(new Vector3(0f, 200f, 0f));
        Assert.False(IsFoundAt(fixture.World, beam.Owner!, Far + new Vector3(0f, 0f, 100f)));

        void AssertSeen(Vector3 span)
        {
            Assert.True(IsDrawn(fixture, probe, ViewOf(Far)));
            Assert.True(IsDrawn(fixture, probe, ViewOf(Far + span * 0.5f)));
            Assert.True(IsDrawn(fixture, probe, ViewOf(Far + span)));
            Assert.False(IsDrawn(fixture, probe, ViewOf(Far - span)));
        }
    }

    // ---- Drawing ------------------------------------------------------------------------------------------------

    private static (EffectBeamComponent Beam, ParticleRendererComponent Renderer, CutsceneDirector Director) DrawnBeam(Fixture fixture, VisualEffectBeamElement element)
    {
        var renderer = new ParticleRendererComponent(fixture.World.Game);
        CutsceneDirector director = fixture.Director();
        EffectBeamComponent beam = PlayBeam(director, fixture, Effect(10.0, element));
        fixture.World.SetCurrentRenderFrame(new RenderFrame(Matrix.Identity, Matrix.Identity, new Vector3(5f, 3f, 20f), new Rectangle(0, 0, 64, 64)));
        return (beam, renderer, director);
    }

    [Fact]
    public void ABeamAndItsBranches_AreOnePacketSortedAtItsMiddle_WithinTheReservedQuads()
    {
        var fixture = new Fixture();
        VisualEffectBeamElement element = Beam(At(1f), At(9f));
        element.Branches = new VisualEffectBeamBranches { Count = 3 };
        (EffectBeamComponent beam, ParticleRendererComponent renderer, CutsceneDirector director) = DrawnBeam(fixture, element);
        Assert.Equal(9 + 3 * 7, (int)RendererReservedExplicitQuads.GetValue(renderer)!);

        beam.Draw(0f);

        ParticleRenderPacket packet = Assert.Single(Packets(renderer));
        Assert.Equal(8 + 3 * 6, beam.LastSubmittedQuadCount);
        Assert.Equal((0, 26), (packet.ExplicitQuadIndex, packet.QuadCount));
        Assert.Equal(26, renderer.ExplicitQuads.Count);
        Assert.Equal(new Vector3(5f, 0f, 0f), packet.Position);
        Assert.Equal(409f, packet.DistanceToCameraSquared);
        Assert.Equal((3000, 0, ParticleSortMode.Distance), (packet.RenderQueue, packet.Layer, packet.SortMode));
        Assert.True(packet.DepthTest);
        Assert.False(packet.DepthWrite);
        Assert.False(packet.WrapsTextureAlong);
        Assert.Equal(ParticleBlendMode.Alpha, packet.BlendMode);
        Assert.Equal(Vector3.One, packet.ColorScale);
        Assert.Equal(Guid.Empty, packet.TextureAssetId);

        Entity entity = beam.Owner!;
        director.StopEffects();
        Assert.True(entity.ToBeRemoved);
        fixture.World.RemoveEntityImmediate(entity);
        Assert.Equal(0, (int)RendererReservedExplicitQuads.GetValue(renderer)!);
    }

    [Theory]
    [InlineData(RiggedMaterialBlendMode.Alpha, ParticleBlendMode.Alpha)]
    [InlineData(RiggedMaterialBlendMode.Additive, ParticleBlendMode.Additive)]
    [InlineData(RiggedMaterialBlendMode.Subtractive, ParticleBlendMode.Subtractive)]
    public void TheTracks_GiveTheColourTheOpacityTheBlendAndTheVisibility(RiggedMaterialBlendMode blend, ParticleBlendMode expected)
    {
        var fixture = new Fixture();
        VisualEffectBeamElement element = Beam(At(1f), At(9f));
        element.ColorOverLength = new ColorGradient();
        element.ColorOverLength.AddColorKey(0f, new Color(255, 0, 0), 4f);
        element.ColorOverLength.AddColorKey(1f, new Color(0, 255, 0), 2f);
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, Color(new Vector4(2f, 1f, 0.5f, 1f))));
        element.Tracks.Add(Constant(VisualEffectProperty.Opacity, 0.5f));
        var blends = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);
        blends.AddEnumKey(0.0, (int)blend);
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Blend, blends));
        var visible = new EffectTrack(EffectTrackKind.Boolean, EffectTrackInterpolation.Step);
        visible.AddBooleanKey(0.0, true);
        visible.AddBooleanKey(1.0 / Rate, false);
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, visible));
        (EffectBeamComponent beam, ParticleRendererComponent renderer, CutsceneDirector director) = DrawnBeam(fixture, element);

        beam.Draw(0f);
        ParticleRenderPacket packet = Assert.Single(Packets(renderer));
        Assert.Equal(expected, packet.BlendMode);
        Assert.Equal(new Vector3(8f, 4f, 2f), packet.ColorScale);
        Assert.Equal(new Color(255, 0, 0, 127), renderer.ExplicitQuads.Get(0)[0].Color);
        Assert.Equal(new Color(0, 127, 0, 127), renderer.ExplicitQuads.Get(7)[1].Color);
        Assert.True(beam.Owner!.IsVisible);
        director.Step();
        Assert.False(beam.Owner.IsVisible);
    }

    [Theory]
    [InlineData(VisualEffectBeamTextureMode.Stretch, false, false)]
    [InlineData(VisualEffectBeamTextureMode.RepeatPerSegment, false, false)]
    [InlineData(VisualEffectBeamTextureMode.Tile, false, true)]
    [InlineData(VisualEffectBeamTextureMode.Stretch, true, true)]
    public void ATextureThatGoesPastItsEdges_IsRepeated(VisualEffectBeamTextureMode mode, bool scrolls, bool wraps)
    {
        var fixture = new Fixture();
        VisualEffectBeamElement element = Beam(At(1f), At(9f));
        element.TextureAssetId = Guid.NewGuid();
        element.TextureMode = mode;
        element.TextureTileLength = mode == VisualEffectBeamTextureMode.Tile ? 2f : null;
        if (scrolls)
        {
            var offset = new EffectTrack(EffectTrackKind.Vector2, EffectTrackInterpolation.Linear);
            offset.AddVector2Key(0.0, new Vector2(-2.25f, 0.5f));
            element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.UvOffset, offset));
        }

        (EffectBeamComponent beam, ParticleRendererComponent renderer, _) = DrawnBeam(fixture, element);
        beam.Draw(0f);

        ParticleRenderPacket packet = Assert.Single(Packets(renderer));
        Assert.Equal(wraps, packet.WrapsTextureAlong);
        Assert.Equal(element.TextureAssetId, packet.TextureAssetId);
        Vector2 last = renderer.ExplicitQuads.Get(7)[2].TextureCoordinate;
        Assert.Equal(mode == VisualEffectBeamTextureMode.Tile ? 4f : scrolls ? 1.75f : 1f, last.X, 4);
        Assert.Equal(scrolls ? 1.5f : 1f, last.Y, 4);
    }

    [Fact]
    public void ABeamWithoutLength_DrawsNothing()
    {
        var fixture = new Fixture();
        (EffectBeamComponent beam, ParticleRendererComponent renderer, _) = DrawnBeam(fixture, Beam(At(1f), At(1f)));
        beam.Draw(0f);
        Assert.Empty(Packets(renderer));
        Assert.Equal(0, renderer.ExplicitQuads.Count);
    }

    [Fact]
    public void SteppingAndDrawingABeam_AllocatesNothing()
    {
        var fixture = new Fixture();
        VisualEffectBeamElement element = Beam(At(1f), At(9f));
        element.Branches = new VisualEffectBeamBranches { Count = 3 };
        element.JitterIntervalSeconds = 0.1;
        element.JitterSmooth = true;
        element.JitterScrollSpeed = 1f;
        element.WidthOverLength = FloatCurve.FadeOut();
        element.ColorOverLength = ColorGradient.Fire();
        element.Tracks.Add(Constant(VisualEffectProperty.VisibleLength, 0.9f));
        (EffectBeamComponent beam, ParticleRendererComponent renderer, CutsceneDirector director) = DrawnBeam(fixture, element);
        for (int warm = 0; warm < 3; warm++)
        {
            director.Step();
            beam.Draw(0f);
            ClearRenderer(renderer);
        }

        long before = AllocationWindow.Start();
        for (int draw = 0; draw < 5; draw++)
        {
            director.Step();
            beam.Draw(0f);
            ClearRenderer(renderer);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(beam.LastSubmittedQuadCount > 8);
    }
}

/// <summary>A beam drawn at the render time of a clock (ADR-0416, ADR-0378).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectBeamRenderClockTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const double StepSeconds = 1d / 15d;

    private static VisualEffectBeamElement Beam(params VisualEffectPropertyTrack[] tracks)
    {
        var beam = new VisualEffectBeamElement
        {
            Anchor = new EffectAnchorData { Position = new Vector3(0f, 10f, 0f) },
            EndAnchor = new EffectAnchorData { Target = "Body" },
            Width = 0.2f, Jitter = 0.4f, JitterIntervalSeconds = 0.15, JitterSmooth = true, JitterScrollSpeed = 1f,
        };
        beam.Tracks.AddRange(tracks);
        return beam;
    }

    private static VisualEffectPropertyTrack Growing(EffectTrackInterpolation interpolation = EffectTrackInterpolation.Linear, int steps = 10)
    {
        var track = new EffectTrack(EffectTrackKind.Number, interpolation);
        for (int step = 0; step <= steps; step++)
        {
            track.AddNumberKey(step * StepSeconds, step * 0.1f);
        }

        return new VisualEffectPropertyTrack(VisualEffectProperty.VisibleLength, track);
    }

    private static VisualEffectPropertyTrack Sliding(EffectTrackInterpolation interpolation = EffectTrackInterpolation.Linear, int steps = 10)
    {
        var track = new EffectTrack(EffectTrackKind.Vector2, interpolation);
        for (int step = 0; step <= steps; step++)
        {
            track.AddVector2Key(step * StepSeconds, new Vector2(-0.2f * step, 0f));
        }

        return new VisualEffectPropertyTrack(VisualEffectProperty.UvOffset, track);
    }

    private static void AssertDrawn(VisualEffectRenderClockTests.TrackedScene scene, EffectBeamComponent beam, double steps, double? held = null)
        => scene.Drawn(() =>
        {
            Assert.True(beam.EffectRenderState!.IsDrawnVisible);
            EffectBeamPose pose = beam.GetDrawnPose(out EffectBeamDrawnState drawn);
            Assert.Equal(steps * StepSeconds, pose.Age, 6);
            Assert.Equal((float)(held ?? steps) * 0.1f, pose.VisibleLength, 4);
            Assert.Equal((float)(held ?? steps) * -0.2f, drawn.UvOffset.X, 4);
            Assert.Equal(new Vector3(0f, 10f, 0f), pose.Start);
            Assert.True(Vector3.Distance(scene.Body.WorldMatrixWithScale.Translation, pose.End) < 1e-4f, $"{pose.End}");
        });

    [Fact]
    public void BetweenTwoSteps_TheEndsTheTimeTheLengthAndTheTextureAreInterpolated()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        var beam = (EffectBeamComponent)scene.PlayOne(Beam(Growing(), Sliding())).RootComponent!;
        scene.Frame();
        scene.Frame();
        AssertDrawn(scene, beam, 1.0);
        scene.Clock.Advance(StepSeconds / 2d);
        AssertDrawn(scene, beam, 1.5);

        // A step that comes early goes on from where the drawing is.
        scene.Frame(advance: StepSeconds / 4d);
        AssertDrawn(scene, beam, 1.75);
        scene.Clock.Advance(scene.Clock.IntervalSeconds);
        AssertDrawn(scene, beam, 3.0);

        // The clock stops: the shape too.
        scene.Clock.Advance(StepSeconds * 4d);
        AssertDrawn(scene, beam, 3.0);
    }

    [Fact]
    public void AStepTrack_IsDrawnByStep_WhileTheShapeGoesOn()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        var beam = (EffectBeamComponent)scene.PlayOne(Beam(Growing(EffectTrackInterpolation.Step), Sliding(EffectTrackInterpolation.Step))).RootComponent!;
        scene.Frame();
        scene.Frame();
        scene.Clock.Advance(StepSeconds / 2d);
        AssertDrawn(scene, beam, 1.5, held: 1.0);
        scene.Clock.Advance(StepSeconds);
        AssertDrawn(scene, beam, 2.0);
    }

    // The second step of an instant replaces the first one: the jump of the first one is still between what is drawn before and after.
    [Fact]
    public void AJumpInTheFirstOfTwoStepsOfOneInstant_IsNotSmoothed()
    {
        var lengths = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Step);
        lengths.AddNumberKey(0.0, 0.2f);
        lengths.AddNumberKey(2 * StepSeconds, 0.8f);
        var offsets = new EffectTrack(EffectTrackKind.Vector2, EffectTrackInterpolation.Step);
        offsets.AddVector2Key(0.0, Vector2.Zero);
        offsets.AddVector2Key(2 * StepSeconds, new Vector2(-1f, 0f));
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        var beam = (EffectBeamComponent)scene.PlayOne(Beam(
            new VisualEffectPropertyTrack(VisualEffectProperty.VisibleLength, lengths),
            new VisualEffectPropertyTrack(VisualEffectProperty.UvOffset, offsets))).RootComponent!;
        scene.Frame();
        scene.Frame();
        scene.Frame(advance: 0d);
        scene.Clock.Advance(StepSeconds / 2d);
        AssertValues(0.2f, 0f);
        scene.Clock.Advance(StepSeconds);
        AssertValues(0.8f, -1f);

        void AssertValues(float length, float offset) => scene.Drawn(() =>
        {
            EffectBeamPose pose = beam.GetDrawnPose(out EffectBeamDrawnState drawn);
            Assert.Equal(length, pose.VisibleLength, 4);
            Assert.Equal(offset, drawn.UvOffset.X, 4);
        });
    }

    [Fact]
    public void AtItsBirth_ABeamIsDrawnFromItsOwnPlace()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectBeamElement element = Beam(Growing(), Sliding());
        element.StartSeconds = 2 * StepSeconds;
        var beam = (EffectBeamComponent)scene.PlayOne(element).RootComponent!;
        scene.Frame();
        scene.Frame();
        Vector3 bornAt = scene.Body.WorldMatrixWithScale.Translation;
        scene.Drawn(() => Assert.False(beam.EffectRenderState!.IsDrawnVisible));

        // The step after comes early: what is drawn starts from the birth, not from a way between the state before it and the birth.
        scene.Frame(advance: StepSeconds / 2d);
        scene.Drawn(() =>
        {
            Assert.True(beam.EffectRenderState!.IsDrawnVisible);
            EffectBeamPose pose = beam.GetDrawnPose(out EffectBeamDrawnState drawn);
            Assert.Equal(new Vector3(0f, 10f, 0f), pose.Start);
            Assert.True(Vector3.Distance(bornAt, pose.End) < 1e-4f, $"expected {bornAt}, but was {pose.End}");
            Assert.Equal(0.0, pose.Age, 6);
            Assert.Equal(0.2f, pose.VisibleLength, 4);
            Assert.Equal(-0.4f, drawn.UvOffset.X, 4);
        });
    }

    // The end is exclusive: without a last state, the shape would freeze for the last interval.
    [Theory]
    [InlineData("element")]
    [InlineData("effect")]
    [InlineData("cutscene")]
    public void TheLastInterval_IsStillMoving(string ends)
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectBeamElement element = Beam(Growing(steps: 3), Sliding(steps: 3));
        VisualEffectAsset effect = scene.Effect(ends == "element" ? 100 : 3, element);
        int steps = 3;
        if (ends == "element")
        {
            element.EndSeconds = 3 * StepSeconds;
        }

        if (ends == "cutscene")
        {
            Guid effectId = scene.Fixture.Add(effect, "bolt");
            scene.Director.Play(new CutsceneAsset { Name = "owner", RootAction = new PlayEffectCutsceneActionData { EffectAssetId = effectId, Wait = true } });
            scene.Frame();
        }
        else
        {
            Assert.True(scene.Director.PlayEffect(effect) > 0, scene.Director.LastEffectFailure);
        }

        var beam = (EffectBeamComponent)scene.Element(0).RootComponent!;
        for (int frame = 0; frame < steps && scene.Director.DrawnEndedElementCount == 0; frame++)
        {
            scene.Frame();
        }

        Assert.Equal(1, scene.Director.DrawnEndedElementCount);
        AssertDrawn(scene, beam, 2.0);
        scene.Clock.Advance(StepSeconds / 2d);
        AssertDrawn(scene, beam, 2.5);
    }

    [Fact]
    public void BetweenTwoSteps_EveryDrawnPointIsInTheHeldBox()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectBeamElement element = Beam();
        element.Jitter = 0f;
        var beam = (EffectBeamComponent)scene.PlayOne(element).RootComponent!;
        scene.Frame();
        for (int frame = 0; frame < 4; frame++)
        {
            scene.Body.LocalPosition += new Vector3(30f, 0f, 0f);
            scene.Frame();
            for (int part = 0; part < 4; part++)
            {
                scene.Drawn(() =>
                {
                    EffectBeamPose pose = beam.GetDrawnPose(out _);
                    foreach (Vector3 point in new[] { pose.Start, pose.End, (pose.Start + pose.End) * 0.5f })
                    {
                        var found = new List<Entity>();
                        scene.Fixture.World.QueryEntities(new BoundingBox(point - new Vector3(0.01f), point + new Vector3(0.01f)), found);
                        Assert.Contains(beam.Owner!, found);
                    }
                });
                scene.Clock.Advance(StepSeconds / 4d);
            }
        }
    }

    // The measure of the plan: ten beams of sixteen segments with three branches.
    [Fact]
    public void TenBolts_FitInTheirReservedCapacity()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        var renderer = new ParticleRendererComponent(scene.Fixture.World.Game);
        VisualEffectElement[] elements = Enumerable.Range(0, 10).Select(_ =>
        {
            VisualEffectBeamElement beam = Beam(Growing(), Sliding());
            beam.Branches = new VisualEffectBeamBranches { Count = 3 };
            return (VisualEffectElement)beam;
        }).ToArray();
        scene.Play(elements);
        for (int step = 0; step < 11; step++)
        {
            scene.Frame();
        }

        EffectBeamComponent[] beams = scene.Fixture.Elements().Select(entity => (EffectBeamComponent)entity.RootComponent!).ToArray();
        scene.Fixture.World.SetCurrentRenderFrame(new RenderFrame(Matrix.Identity, Matrix.Identity, new Vector3(5f, 3f, 20f), new Rectangle(0, 0, 64, 64)));
        int capacity = renderer.ExplicitQuads.Capacity;
        const int Draws = 400;
        TimeSpan best = TimeSpan.MaxValue;
        scene.Drawn(() =>
        {
            for (int draw = 0; draw < Draws; draw++)
            {
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                foreach (EffectBeamComponent beam in beams)
                {
                    beam.Draw(0f);
                }

                TimeSpan elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(start);
                best = elapsed < best ? elapsed : best;
                Assert.Equal(10, renderer.PendingPacketCount);
                Assert.InRange(renderer.ExplicitQuads.Count, 10 * 34, capacity);
                if (draw + 1 < Draws)
                {
                    renderer.ExplicitQuads.Clear();
                    ((System.Collections.IList)typeof(ParticleRendererComponent).GetField("_packets",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(renderer)!).Clear();
                }
            }
        });

        Assert.Equal(capacity, renderer.ExplicitQuads.Capacity);
        output.WriteLine($"Ten beams, {renderer.ExplicitQuads.Count} quads of {capacity} reserved: {best.TotalMicroseconds:F0} microseconds per view.");
    }
}

/// <summary>The repeated texture of a beam on a real device (ADR-0416).</summary>
public sealed class VisualEffectBeamDrawTests
{
    [GpuFact]
    public void AWrappedPacket_RepeatsItsTextureAlongU_AndTheNextOneIsClampedAgain()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GpuDeviceHost host = GpuDeviceHost.Instance;
            using var renderer = new ParticleRendererComponent(host.Game);
            renderer.Initialize();
            renderer.ReserveExplicitQuads(2);

            // The fallback texture is a checker of 2 by 2: magenta then white on its first row. Two turns on the left of the view, from
            // the second one on; the same coordinates, clamped, on the right.
            Color[] pixels = VisualEffectTrailDrawTests.Render(renderer, host.GraphicsDevice, () =>
            {
                renderer.SubmitExplicitQuad(Packet(wraps: true, distance: 9f), Quad(-0.9f, -0.1f));
                renderer.SubmitExplicitQuad(Packet(wraps: false, distance: 4f), Quad(0.1f, 0.9f));
            });

            // Magenta has no green, white has all of it; the filter mixes a little of the next texel.
            Color[] left = Columns(pixels, -0.9f, -0.1f);
            Color[] right = Columns(pixels, 0.1f, 0.9f);
            Assert.Equal([false, true, false, true], left.Select(IsWhite));
            Assert.Equal([true, true, true, true], right.Select(IsWhite));
            Assert.All(left.Concat(right), color => Assert.Equal((255, 255), (color.R, color.B)));
            Assert.Equal(2, renderer.FrameDrawCallCount);
            renderer.ReleaseExplicitQuads(2);
        });
    }

    // A mesh takes the sampler for itself: a beam that repeats its texture sets it again, even right after another one that did.
    [GpuFact]
    public void AMeshBetweenTwoWrappedPackets_LeavesTheSecondOneRepeated()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GpuDeviceHost host = GpuDeviceHost.Instance;
            using var renderer = new ParticleRendererComponent(host.Game);
            renderer.Initialize();
            renderer.ReserveExplicitQuads(2);
            StaticModel model = ParticleHdrColorGpuTests.CreateModel();
            var assets = new AssetContentManager();
            assets.Initialize(host.GraphicsDevice);
            ParticleHdrColorGpuTests.ConfigureCatalog(assets, model);
            using var resources = new ParticleMeshResources(ParticleHdrColorGpuTests.CreateMeshAsset().Emitters[0], assets);
            try
            {
                ParticleRenderPacket mesh = Packet(wraps: false, distance: 6f);
                mesh.RenderMode = ParticleRenderMode.Mesh;
                mesh.MeshResources = resources;
                mesh.MeshOrientation = Quaternion.Identity;
                mesh.Position = new Vector3(0f, 0f, 0.8f);
                mesh.Size = new Vector2(0.2f);
                mesh.Color = Color.White;
                mesh.Alpha = 1f;
                Color[] pixels = VisualEffectTrailDrawTests.Render(renderer, host.GraphicsDevice, () =>
                {
                    renderer.SubmitExplicitQuad(Packet(wraps: true, distance: 9f), Quad(-0.9f, -0.1f));
                    renderer.Submit(in mesh);
                    renderer.SubmitExplicitQuad(Packet(wraps: true, distance: 4f), Quad(0.1f, 0.9f));
                });

                Assert.Equal([false, true, false, true], Columns(pixels, -0.9f, -0.1f).Select(IsWhite));
                Assert.Equal([false, true, false, true], Columns(pixels, 0.1f, 0.9f).Select(IsWhite));
                Assert.Equal(3, renderer.FrameDrawCallCount);
                renderer.ReleaseExplicitQuads(2);
            }
            finally
            {
                model.Meshes[0].VertexBuffer?.Dispose();
                model.Meshes[0].IndexBuffer?.Dispose();
            }
        });
    }

    private static bool IsWhite(Color color) => color.G > 200 || (color.G < 55 ? false : throw new InvalidOperationException($"{color} is between two texels."));

    // The middle of the four texels a quad shows from one side to the other.
    private static Color[] Columns(Color[] pixels, float from, float to)
        => Enumerable.Range(0, 4).Select(texel => pixels[16 * 32 + (int)((MathHelper.Lerp(from, to, (texel + 0.5f) / 4f) + 1f) * 16f)]).ToArray();

    private static ParticleRenderPacket Packet(bool wraps, float distance) => new()
    {
        KeepsFallbackTexture = true, WrapsTextureAlong = wraps, SortMode = ParticleSortMode.Distance, DepthTest = true,
        RenderQueue = EffectBeamComponent.BeamRenderQueue, DistanceToCameraSquared = distance,
    };

    private static ParticleExplicitQuad Quad(float from, float to) => new()
    {
        Position0 = new Vector3(from, 0f, -0.4f), Position1 = new Vector3(to, 0f, -0.4f), Position2 = new Vector3(to, 0f, 0.4f), Position3 = new Vector3(from, 0f, 0.4f),
        TextureCoordinate0 = new Vector2(1f, 0.25f), TextureCoordinate1 = new Vector2(3f, 0.25f), TextureCoordinate2 = new Vector2(3f, 0.25f), TextureCoordinate3 = new Vector2(1f, 0.25f),
        Color0 = Color.White, Color1 = Color.White, Color2 = Color.White, Color3 = Color.White,
    };
}
