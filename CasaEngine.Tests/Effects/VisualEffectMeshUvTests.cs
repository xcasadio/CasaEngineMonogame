using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The texture offset and scale tracks of an effect mesh, alone and inside the cell of a flipbook (ADR-0421).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static EffectTrack UvTrack(EffectTrackInterpolation interpolation, params (double Time, Vector2 Value)[] keys)
    {
        var track = new EffectTrack(EffectTrackKind.Vector2, interpolation);
        foreach ((double time, Vector2 value) in keys)
        {
            track.AddVector2Key(time, value);
        }

        return track;
    }

    private static VisualEffectMeshElement WithUv(VisualEffectMeshElement mesh, EffectTrack offset = null, EffectTrack scale = null)
    {
        if (offset != null)
        {
            mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.UvOffset, offset));
        }

        if (scale != null)
        {
            mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.UvScale, scale));
        }

        return mesh;
    }

    private static Entity PlayUv(Fixture fixture, CutsceneDirector director, VisualEffectMeshElement mesh)
    {
        Assert.True(director.PlayEffect(Effect(100.0, mesh)) > 0, director.LastEffectFailure);
        return Assert.Single(fixture.Elements());
    }

    private static void AssertUv(Vector4 expected, Vector4 actual, float tolerance = 1e-6f)
        => Assert.True(Vector4.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");

    [Fact]
    public void ALinearUvOffset_Scrolls_AndTheScaleStaysOne()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Entity element = PlayUv(fixture, director, WithUv(Mesh(fixture, 0.0, null),
            offset: UvTrack(EffectTrackInterpolation.Linear, (0.0, Vector2.Zero), (2.0, new Vector2(1f, -2f)))));

        AssertUv(new Vector4(1f, 1f, 0f, 0f), Draw(element).UvTransform);
        director.Step();
        director.Step();
        AssertUv(new Vector4(1f, 1f, 0.25f, -0.5f), Draw(element).UvTransform);
        for (int step = 0; step < 20; step++)
        {
            director.Step();
        }

        AssertUv(new Vector4(1f, 1f, 1f, -2f), Draw(element).UvTransform);
    }

    [Fact]
    public void AUvScaleAlone_KeepsTheOffsetAtZero()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Entity element = PlayUv(fixture, director, WithUv(Mesh(fixture, 0.0, null),
            scale: UvTrack(EffectTrackInterpolation.Linear, (0.0, new Vector2(0.25f, 0.5f)))));

        AssertUv(new Vector4(0.25f, 0.5f, 0f, 0f), Draw(element).UvTransform);
        Assert.Equal(Draw(element).UvTransform, Draw(element).Resolve(new LitDiffuseMaterial()).UvTransform);
    }

    [Fact]
    public void AStepUvOffset_JumpsAtItsOwnTimes_WithoutAnIntermediateValue()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.World.CutsceneDirector;
        Entity element = PlayUv(fixture, director, WithUv(Mesh(fixture, 0.0, null),
            offset: UvTrack(EffectTrackInterpolation.Step, (0.0, Vector2.Zero), (0.1, new Vector2(0.25f, 0f)), (0.5, new Vector2(0f, 0.5f))),
            scale: UvTrack(EffectTrackInterpolation.Linear, (0.0, new Vector2(0.25f, 0.5f)))));

        AssertUv(new Vector4(0.25f, 0.5f, 0f, 0f), Draw(element).UvTransform);
        director.AdvanceEffects(0.09f);
        AssertUv(new Vector4(0.25f, 0.5f, 0f, 0f), Draw(element).UvTransform);
        director.AdvanceEffects(0.02f);
        AssertUv(new Vector4(0.25f, 0.5f, 0.25f, 0f), Draw(element).UvTransform);
        director.AdvanceEffects(0.38f);
        AssertUv(new Vector4(0.25f, 0.5f, 0.25f, 0f), Draw(element).UvTransform);
        director.AdvanceEffects(0.02f);
        AssertUv(new Vector4(0.25f, 0.5f, 0f, 0.5f), Draw(element).UvTransform);
    }

    /// <summary>
    /// A linear track that slides, jumps and slides again: two keys 0.1 ms apart hold the value before and the value after the
    /// jump. No frame at 30, 60 or 144 images per second falls between them, so every frame shows the slide without a blend.
    /// </summary>
    [Theory]
    [InlineData(30, false)]
    [InlineData(60, false)]
    [InlineData(144, false)]
    [InlineData(30, true)]
    [InlineData(60, true)]
    [InlineData(144, true)]
    public void ALinearTrackWithTwoCloseKeys_SlidesThenJumps_TheSameAtEveryFrameRate(int framesPerSecond, bool stepClock)
    {
        const double jump = 0.41;
        var fixture = new Fixture();
        CutsceneDirector director = stepClock ? fixture.World.RuntimeSystems.CreateCutsceneDirector(framesPerSecond) : fixture.World.CutsceneDirector;
        Entity element = PlayUv(fixture, director, WithUv(Mesh(fixture, 0.0, null),
            offset: UvTrack(EffectTrackInterpolation.Linear,
                (0.0, Vector2.Zero),
                (jump - 0.0001, new Vector2(0.8f, 0f)),
                (jump, new Vector2(0f, 0.5f)),
                (1.0, new Vector2(0.6f, 0.5f)))));

        for (int frame = 1; frame <= framesPerSecond; frame++)
        {
            if (stepClock)
            {
                director.Step();
            }
            else
            {
                director.AdvanceEffects(1f / framesPerSecond);
            }

            double time = frame / (double)framesPerSecond;
            Vector4 expected = time < jump
                ? new Vector4(1f, 1f, (float)(0.8 * time / (jump - 0.0001)), 0f)
                : new Vector4(1f, 1f, (float)(0.6 * (time - jump) / (1.0 - jump)), 0.5f);
            AssertUv(expected, Draw(element).UvTransform, 1e-5f);
        }
    }

    [Fact]
    public void TheParameterAndTheBounds_ApplyToEachAxis()
    {
        var fixture = new Fixture();
        EffectTrack track = UvTrack(EffectTrackInterpolation.Linear, (0.0, new Vector2(0.25f, 1f)));
        track.ScaleByParameter = "reach";
        track.Max = 1.5f;
        VisualEffectAsset effect = Effect(2.0, WithUv(Mesh(fixture, 0.0, null), offset: track));
        effect.Parameters.Add(new VisualEffectParameter("reach", 1f));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(effect, parameters: new Dictionary<string, float> { ["reach"] = 2f }) > 0, director.LastEffectFailure);

        AssertUv(new Vector4(1f, 1f, 0.5f, 1.5f), Draw(Assert.Single(fixture.Elements())).UvTransform);
    }

    [Fact]
    public void WithAFlipbook_TheTracksActInsideTheCell()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = WithUv(Mesh(fixture, 0.0, null),
            offset: UvTrack(EffectTrackInterpolation.Linear, (0.0, new Vector2(0.25f, 0.25f))),
            scale: UvTrack(EffectTrackInterpolation.Linear, (0.0, new Vector2(0.5f, 0.5f))));
        mesh.Flipbook = new VisualEffectMeshFlipbook { Columns = 4, Rows = 2, FramesPerSecond = Rate, StartFrame = 5 };
        CutsceneDirector director = fixture.Director();
        Entity element = PlayUv(fixture, director, mesh);

        // The sixth cell is the second of the second row: the centre half of it is drawn, then that of the seventh.
        AssertUv(new Vector4(0.125f, 0.25f, 0.3125f, 0.625f), Draw(element).UvTransform);
        director.Step();
        AssertUv(new Vector4(0.125f, 0.25f, 0.5625f, 0.625f), Draw(element).UvTransform);
    }

    [Fact]
    public void TheTracksCountFromTheEffect_AndTheFlipbookFromTheElement()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = WithUv(Mesh(fixture, 0.5, null),
            offset: UvTrack(EffectTrackInterpolation.Linear, (0.0, Vector2.Zero), (1.0, new Vector2(1f, 0f))));
        mesh.Flipbook = new VisualEffectMeshFlipbook { Columns = 4, Rows = 1, FramesPerSecond = Rate };
        CutsceneDirector director = fixture.Director();
        Entity element = PlayUv(fixture, director, mesh);
        director.Step();
        director.Step();

        // Activated at step 2, 0.5 s: the first cell, moved by half a cell.
        AssertUv(new Vector4(0.25f, 1f, 0.125f, 0f), Draw(element).UvTransform);
    }

    [Fact]
    public void TheUvTracks_AllocateNothingOver200Steps()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = WithUv(Mesh(fixture, 0.0, null),
            offset: UvTrack(EffectTrackInterpolation.Linear, (0.0, Vector2.Zero), (100.0, Vector2.One)),
            scale: UvTrack(EffectTrackInterpolation.Step, (0.0, Vector2.One), (10.0, new Vector2(2f, 2f))));
        mesh.Flipbook = new VisualEffectMeshFlipbook { Columns = 2, Rows = 4, FramesPerSecond = 15.0 };
        CutsceneDirector director = fixture.Director();
        Entity element = PlayUv(fixture, director, mesh);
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

/// <summary>The texture tracks drawn at the render time of a clock, by step with the pose (ADR-0378, ADR-0421).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectMeshUvRenderClockTests
{
    [Fact]
    public void TheOffset_IsDrawnByStep_TheStepBeforeUntilAlphaOne()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectMeshElement mesh = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" });
        var track = new EffectTrack(EffectTrackKind.Vector2, EffectTrackInterpolation.Linear);
        track.AddVector2Key(0.0, Vector2.Zero);
        track.AddVector2Key(1.0, new Vector2(VisualEffectRenderClockBaselineTests.Rate, 0f));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.UvOffset, track));
        Entity element = scene.PlayOne(mesh);
        StaticModelEffectDraw draw = ((Framework.Scene.Entities.Components.StaticModelComponent)element.RootComponent!).EffectDraw!;
        var source = new LitDiffuseMaterial();

        scene.Frame();
        scene.Frame();
        Assert.Equal(2f, draw.UvTransform.Z, 4);
        scene.Drawn(() => Assert.Equal(1f, draw.Resolve(source).UvTransform.Z, 4));
        scene.Clock.Advance(scene.Clock.IntervalSeconds);
        scene.Drawn(() => Assert.Equal(2f, draw.Resolve(source).UvTransform.Z, 4));
    }
}
