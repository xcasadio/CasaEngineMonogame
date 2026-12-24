using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The texture offset of a mesh element at each step of a game-driven clock and on the world time (ADR-0414).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static EffectTrack Offset(EffectTrackInterpolation interpolation, params (double Time, Vector2 Value)[] keys)
    {
        var track = new EffectTrack(EffectTrackKind.Vector2, interpolation);
        foreach ((double time, Vector2 value) in keys)
        {
            track.AddVector2Key(time, value);
        }

        return track;
    }

    private static VisualEffectMeshElement ScrollingMesh(Fixture fixture, EffectTrack track)
    {
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.UvOffset, track));
        return mesh;
    }

    [Fact]
    public void ATextureOffset_FollowsTheSteps_PastOneAndNotWrapped()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = ScrollingMesh(fixture, Offset(EffectTrackInterpolation.Linear, (0.0, Vector2.Zero), (1.0, new Vector2(2f, -4f))));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        for (int step = 0; step <= Rate; step++)
        {
            Assert.Equal(new Vector4(1f, 1f, 0.5f * step, -step), Draw(element).UvTransform);
            Assert.Equal(new Vector4(1f, 1f, 0.5f * step, -step), Draw(element).Resolve(Source).UvTransform);
            director.Step();
        }
    }

    [Fact]
    public void ATextureOffset_OnTheWorldTime_FollowsIt_WithItsParameter()
    {
        var fixture = new Fixture();
        EffectTrack track = Offset(EffectTrackInterpolation.Linear, (0.0, Vector2.Zero), (1.0, new Vector2(2f, 0f)));
        track.ScaleByParameter = "flow";
        VisualEffectAsset effect = Effect(10.0, ScrollingMesh(fixture, track));
        effect.Parameters.Add(new VisualEffectParameter("flow", 3f));
        CutsceneDirector director = fixture.World.CutsceneDirector;
        Assert.True(director.PlayEffect(effect) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        director.AdvanceEffects(0.5f);

        Assert.Equal(new Vector4(1f, 1f, 3f, 0f), Draw(element).UvTransform);
    }

    [Fact]
    public void ATextureOffset_AllocatesNothingOver200Steps()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = ScrollingMesh(fixture, Offset(EffectTrackInterpolation.Ease, (0.0, Vector2.Zero), (90.0, new Vector2(50f, 1f))));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(100.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        director.Step();
        _ = Draw(element).Resolve(Source);
        long before = AllocationWindow.Start();
        for (int step = 0; step < 200; step++)
        {
            director.Step();
            _ = Draw(element).Resolve(Source);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}

/// <summary>The texture offset of a mesh drawn at the render time of a clock: between the two last steps, unless its track is a step (ADR-0414).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectMeshUvOffsetRenderClockTests
{
    private const double StepSeconds = 1d / 15d;
    private static readonly LitDiffuseMaterial Source = new();

    // The offset at step k is 0.2 × k.
    private static (VisualEffectRenderClockTests.TrackedScene Scene, StaticModelEffectDraw Draw) Play(EffectTrackInterpolation interpolation, int start = 0)
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectMeshElement mesh = scene.Mesh(start, end: null, new EffectAnchorData { Target = "Body" });
        var track = new EffectTrack(EffectTrackKind.Vector2, interpolation);
        for (int step = 0; step <= 30; step += interpolation == EffectTrackInterpolation.Step ? 1 : 30)
        {
            track.AddVector2Key(step * StepSeconds, new Vector2(0.2f * step, 0f));
        }

        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.UvOffset, track));
        Entity element = scene.PlayOne(mesh);
        return (scene, ((StaticModelComponent)element.RootComponent!).EffectDraw!);
    }

    private static void AssertDrawn(VisualEffectRenderClockTests.TrackedScene scene, StaticModelEffectDraw draw, float expected)
    {
        // Every view of the image reads the same offset.
        for (int view = 0; view < 2; view++)
        {
            scene.Drawn(() => Assert.Equal(expected, draw.Resolve(Source).UvTransform.Z, 4));
        }
    }

    [Fact]
    public void BetweenTwoSteps_TheOffsetIsInterpolated()
    {
        (VisualEffectRenderClockTests.TrackedScene scene, StaticModelEffectDraw draw) = Play(EffectTrackInterpolation.Linear);
        scene.Frame();
        scene.Frame();

        // After the commit of step 2: 0.2 then 0.4.
        AssertDrawn(scene, draw, 0.2f);
        scene.Clock.Advance(StepSeconds / 2d);
        AssertDrawn(scene, draw, 0.3f);
        scene.Clock.Advance(StepSeconds / 2d);
        AssertDrawn(scene, draw, 0.4f);

        // The clock stops: the texture stays on the last step.
        scene.Clock.Advance(StepSeconds * 3d);
        AssertDrawn(scene, draw, 0.4f);
        Assert.Equal(0.4f, draw.Resolve(Source).UvTransform.Z, 4);
    }

    [Fact]
    public void AStepTrack_IsDrawnByStep()
    {
        (VisualEffectRenderClockTests.TrackedScene scene, StaticModelEffectDraw draw) = Play(EffectTrackInterpolation.Step);
        scene.Frame();
        scene.Frame();
        scene.Clock.Advance(StepSeconds / 2d);
        AssertDrawn(scene, draw, 0.2f);
        scene.Clock.Advance(scene.Clock.IntervalSeconds);
        AssertDrawn(scene, draw, 0.4f);
    }

    // The curve of a key decides for its own segment, whatever the curve of the track is (ADR-0437).
    [Theory]
    [InlineData(EffectTrackInterpolation.Linear)]
    [InlineData(EffectTrackInterpolation.Step)]
    public void AKeyWithACurveOfItsOwn_IsDrawnByThisCurve(EffectTrackInterpolation interpolation)
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectMeshElement mesh = scene.Mesh(0, end: null, new EffectAnchorData { Target = "Body" });
        var track = new EffectTrack(EffectTrackKind.Vector2, interpolation);
        track.AddKey(0d, Vector4.Zero, EffectTrackInterpolation.Linear);
        track.AddKey(2 * StepSeconds, new Vector4(0.4f, 0f, 0f, 0f), EffectTrackInterpolation.Step);
        track.AddKey(4 * StepSeconds, new Vector4(5f, 0f, 0f, 0f));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.UvOffset, track));
        StaticModelEffectDraw draw = ((StaticModelComponent)scene.PlayOne(mesh).RootComponent!).EffectDraw!;

        // The middle of the interval after each step: the slide, the slide, the hold, then the jump, which is not a slide.
        // The clock is at the end of its interval when the next step comes.
        scene.Clock.Advance(StepSeconds);
        foreach ((float half, float whole) in new[] { (0.1f, 0.2f), (0.3f, 0.4f), (0.4f, 0.4f), (0.4f, 5f) })
        {
            scene.Frame(advance: 0d);
            scene.Clock.Advance(StepSeconds / 2d);
            AssertDrawn(scene, draw, half);
            scene.Clock.Advance(StepSeconds / 2d);
            AssertDrawn(scene, draw, whole);
        }
    }

    [Fact]
    public void AStepCommittedEarly_DrawsOnFromTheDrawnOffset()
    {
        (VisualEffectRenderClockTests.TrackedScene scene, StaticModelEffectDraw draw) = Play(EffectTrackInterpolation.Linear);
        scene.Frame();
        scene.Frame();

        // Half way from 0.2 to 0.4 when step 3 comes: from 0.3 to 0.6, in the new shorter interval.
        scene.Frame(advance: StepSeconds / 2d);
        AssertDrawn(scene, draw, 0.3f);
        scene.Clock.Advance(StepSeconds / 4d);
        AssertDrawn(scene, draw, 0.45f);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(0.5d)]
    public void AtItsBirth_TheMeshIsDrawnFromItsFirstOffset(double interval)
    {
        (VisualEffectRenderClockTests.TrackedScene scene, StaticModelEffectDraw draw) = Play(EffectTrackInterpolation.Linear, start: 3);
        scene.Frame();
        scene.Frame();
        scene.Frame();
        scene.Drawn(() => Assert.False(draw.IsDrawn));

        // The first image that shows the element: its offset at step 3, not a slide from the offset it waited with.
        scene.Frame(advance: StepSeconds * interval);
        scene.Drawn(() => Assert.True(draw.IsDrawn));
        AssertDrawn(scene, draw, 0.6f);
    }
}
