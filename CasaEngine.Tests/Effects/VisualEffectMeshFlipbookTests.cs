using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The flipbook of a mesh element: its image, page and cell at each step of a game-driven clock (ADR-0384).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    /// <summary>
    /// The law of the format, written out again without the engine: image f, cell in the page f mod C, page floor(f / N) mod
    /// (columns × rows / C), cell of the atlas page × C + cell, row by row from the top.
    /// </summary>
    private static Vector4 ExpectedCell(long frame, int columns, int rows, int cellsPerPage, int framesPerPage)
    {
        long pages = columns * rows / cellsPerPage;
        long cell = frame / framesPerPage % pages * cellsPerPage + frame % cellsPerPage;
        return new Vector4(1f / columns, 1f / rows, cell % columns / (float)columns, cell / columns / (float)rows);
    }

    [Fact]
    public void MeshFlipbook_ShowsOneCellAnImage_AndTurnsThePageEveryNImages()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Flipbook = new VisualEffectMeshFlipbook { Columns = 2, Rows = 4, CellsPerPage = 4, FramesPerPage = 8, FramesPerSecond = Rate };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        // Steps 0 to 2N + 1: two whole pages, then the first again.
        var cells = new List<Vector4>();
        for (int step = 0; step <= 17; step++)
        {
            Assert.Equal(ExpectedCell(step, 2, 4, 4, 8), Draw(element).UvTransform);
            cells.Add(Draw(element).UvTransform);
            director.Step();
        }

        // Page 0 holds cells 0 to 3 (the two top rows), page 1 cells 4 to 7.
        Assert.Equal(new Vector4(0.5f, 0.25f, 0f, 0f), cells[0]);
        Assert.Equal(new Vector4(0.5f, 0.25f, 0.5f, 0.25f), cells[3]);
        Assert.Equal(cells[0], cells[4]);
        Assert.Equal(new Vector4(0.5f, 0.25f, 0f, 0.5f), cells[8]);
        Assert.Equal(new Vector4(0.5f, 0.25f, 0.5f, 0.75f), cells[11]);
        Assert.Equal(cells[0], cells[16]);
    }

    [Fact]
    public void MeshFlipbook_ReadsTheImageAtTheStep_FromTheActivationOfTheElement_AfterItsStartFrame()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = Mesh(fixture, 0.5, null);
        mesh.Flipbook = new VisualEffectMeshFlipbook { Columns = 4, Rows = 2, FramesPerSecond = 6.0, StartFrame = 3 };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        director.Step();
        director.Step();

        // Activated at step 2: at its step k the image is 3 + floor(k × 6 / 4).
        for (int k = 0; k < 12; k++)
        {
            long frame = 3 + (long)Math.Floor(k * 6.0 / Rate);
            Assert.Equal(ExpectedCell(frame, 4, 2, 8, 8), Draw(element).UvTransform);
            director.Step();
        }
    }

    /// <summary>
    /// 180 steps at 1.4 images a second on 4 steps a second is 63 images, but 180 × 1.4 / 4 is 62.99999999999999 in doubles: the
    /// image is the whole number it is within 1e-9 of, as for the particles.
    /// </summary>
    [Fact]
    public void MeshFlipbook_CountsAValueWithin1e9OfAWholeNumber_AsThatNumber()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Flipbook = new VisualEffectMeshFlipbook { Columns = 64, Rows = 1, FramesPerSecond = 1.4 };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(100.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        for (int step = 0; step < 180; step++)
        {
            director.Step();
        }

        Assert.Equal(ExpectedCell(63, 64, 1, 64, 64), Draw(element).UvTransform);
    }

    [Fact]
    public void MeshFlipbook_OnTheWorldTime_FollowsTheAgeOfTheElement()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Flipbook = new VisualEffectMeshFlipbook { Columns = 4, Rows = 1, FramesPerSecond = 10.0 };
        CutsceneDirector director = fixture.World.CutsceneDirector;
        Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        Assert.Equal(ExpectedCell(0, 4, 1, 4, 4), Draw(element).UvTransform);

        director.AdvanceEffects(0.25f);
        Assert.Equal(ExpectedCell(2, 4, 1, 4, 4), Draw(element).UvTransform);
        director.AdvanceEffects(0.25f);
        Assert.Equal(ExpectedCell(5, 4, 1, 4, 4), Draw(element).UvTransform);
    }

    [Fact]
    public void MeshWithoutFlipbook_DrawsTheWholeTexture()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(1.0, Mesh(fixture, 0.0, null))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        director.Step();
        Assert.Equal(StaticModelEffectDraw.IdentityUvTransform, Draw(element).UvTransform);
        Assert.Equal(new Vector4(1f, 1f, 0f, 0f), Draw(element).Resolve(new LitDiffuseMaterial()).UvTransform);
    }

    [Fact]
    public void MeshFlipbook_AllocatesNothingOver200Steps()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Flipbook = new VisualEffectMeshFlipbook { Columns = 2, Rows = 4, CellsPerPage = 4, FramesPerPage = 8, FramesPerSecond = 15.0 };
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, Turn(EffectTrackInterpolation.Linear)));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(100.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        director.Step();

        // The first resolve creates the effect material of the source; the next ones reuse it.
        _ = Draw(element).Resolve(Source);
        long before = AllocationWindow.Start();
        for (int step = 0; step < 200; step++)
        {
            director.Step();
            _ = Draw(element).Resolve(Source);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static readonly LitDiffuseMaterial Source = new();
}

/// <summary>The cell of a mesh flipbook drawn at the render time of a clock, by step with the pose (ADR-0378, ADR-0384).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectMeshFlipbookRenderClockTests
{
    [Fact]
    public void TheCell_IsDrawnByStep_TheStepBeforeUntilAlphaOne()
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectMeshElement mesh = scene.Mesh(start: 0, end: null, new EffectAnchorData { Target = "Body" });
        mesh.Flipbook = new VisualEffectMeshFlipbook { Columns = 4, Rows = 1, FramesPerSecond = 15.0 };
        Entity element = scene.PlayOne(mesh);
        StaticModelEffectDraw draw = ((Framework.Scene.Entities.Components.StaticModelComponent)element.RootComponent!).EffectDraw!;
        var source = new LitDiffuseMaterial();

        scene.Frame();
        scene.Frame();
        Assert.Equal(new Vector4(0.25f, 1f, 0.5f, 0f), draw.UvTransform);

        // After the commit of step 2: cell 1 until alpha reaches 1, then cell 2; outside the scope, the logic value.
        scene.Drawn(() => Assert.Equal(new Vector4(0.25f, 1f, 0.25f, 0f), draw.Resolve(source).UvTransform));
        scene.Clock.Advance(scene.Clock.IntervalSeconds);
        scene.Drawn(() => Assert.Equal(new Vector4(0.25f, 1f, 0.5f, 0f), draw.Resolve(source).UvTransform));
        Assert.Equal(new Vector4(0.25f, 1f, 0.5f, 0f), draw.Resolve(source).UvTransform);
    }
}
