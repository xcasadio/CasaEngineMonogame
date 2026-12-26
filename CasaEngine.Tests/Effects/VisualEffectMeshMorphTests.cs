using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The morph clip of a mesh element at each step of a game-driven clock and on the world time (ADR-0410).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static VisualEffectMeshElement MorphingMesh(Fixture fixture, VisualEffectMeshMorph morph, double start = 0.0, double? end = null)
    {
        VisualEffectMeshElement mesh = Mesh(fixture, start, end);
        mesh.ModelAssetId = fixture.Add(MorphModels.Create(), "slider");
        mesh.Morph = morph;
        return mesh;
    }

    private static StaticMorphMeshInstance Instance(Entity element) => Assert.Single(((StaticModelComponent)element.RootComponent!).MorphInstances);

    // Where the quad is along X once the element is drawn as it is now.
    private static float ShownX(Entity element)
    {
        StaticMorphMeshInstance instance = Instance(element);
        instance.Show(Draw(element).DrawnMorphTime);
        return (instance.Positions[0].X + instance.Positions[2].X) / 2f;
    }

    [Fact]
    public void AMorph_FollowsTheSteps_ThenHoldsItsLastShape()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(100.0, MorphingMesh(fixture, new VisualEffectMeshMorph { Clip = MorphModels.Slide }))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        for (int step = 0; step <= 5 * Rate; step++)
        {
            Assert.Equal(MathF.Min(10f * step / Rate, 30f), ShownX(element), 3);
            director.Step();
        }
    }

    [Theory]
    [InlineData(2.0, 0.0, false, 0.5, 10f)]
    [InlineData(1.0, 1.5, false, 0.5, 20f)]
    [InlineData(1.0, 2.5, true, 0.5, 0f)]
    [InlineData(2.0, 1.0, true, 1.5, 10f)]
    [InlineData(1.0, 9.0, false, 0.0, 30f)]
    public void AMorph_HasItsSpeedItsStartAndItsLoop(double speed, double start, bool loop, double age, float expected)
    {
        var fixture = new Fixture();
        var morph = new VisualEffectMeshMorph { Clip = MorphModels.Slide, Speed = speed, StartSeconds = start, Loop = loop };
        CutsceneDirector director = fixture.World.CutsceneDirector;

        // The age is counted from the activation of the element, a quarter of a second after the start of the effect.
        Assert.True(director.PlayEffect(Effect(100.0, MorphingMesh(fixture, morph, start: 0.25))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        director.AdvanceEffects(0.25f);
        if (age > 0.0)
        {
            director.AdvanceEffects((float)age);
        }

        Assert.Equal(expected, ShownX(element), 3);
    }

    [Fact]
    public void AClipTheModelDoesNotHave_KeepsTheEffectFromStarting()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = MorphingMesh(fixture, new VisualEffectMeshMorph { Clip = "burst" });
        mesh.Name = "Shard";
        CutsceneDirector director = fixture.Director();

        Assert.Equal(0, director.PlayEffect(Effect(10.0, mesh)));

        Assert.Contains("mesh 'Shard'", director.LastEffectFailure, StringComparison.Ordinal);
        Assert.Contains("'slider'", director.LastEffectFailure, StringComparison.Ordinal);
        Assert.Contains("no morph clip 'burst'", director.LastEffectFailure, StringComparison.Ordinal);
        Assert.All(fixture.Elements(), entity => Assert.True(entity.ToBeRemoved));
    }

    [Fact]
    public void TwoElementsOfOneModel_HaveEachTheShapeOfTheirAge()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement first = MorphingMesh(fixture, new VisualEffectMeshMorph { Clip = MorphModels.Slide });
        VisualEffectMeshElement second = Mesh(fixture, 0.5, null);
        second.ModelAssetId = first.ModelAssetId;
        second.Morph = new VisualEffectMeshMorph { Clip = MorphModels.Slide };
        CutsceneDirector director = fixture.World.CutsceneDirector;
        Assert.True(director.PlayEffect(Effect(10.0, first, second)) > 0, director.LastEffectFailure);

        director.AdvanceEffects(0.5f);
        director.AdvanceEffects(0.5f);

        List<Entity> elements = fixture.Elements();
        Assert.Equal(10f, ShownX(elements[0]), 3);
        Assert.Equal(5f, ShownX(elements[1]), 3);
        StaticModel shared = ((StaticModelComponent)elements[0].RootComponent!).StaticModel;
        Assert.Same(shared, ((StaticModelComponent)elements[1].RootComponent!).StaticModel);
        Assert.Equal(-1f, shared.Meshes[0].GetVertices()[0].Position.X);
    }

    [Fact]
    public void TheBoundsOfTheElement_HoldEveryShapeOfItsClip()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, MorphingMesh(fixture, new VisualEffectMeshMorph { Clip = MorphModels.Slide }))) > 0, director.LastEffectFailure);

        BoundingBox bounds = Assert.Single(fixture.Elements()).GetBoundingBox();

        Assert.Equal(new Vector3(32f, 2f, 0f), bounds.Max - bounds.Min);

        // What a view that only sees the last shape finds in the world.
        var seen = new List<Entity>();
        fixture.World.QueryEntities(new BoundingBox(bounds.Max - new Vector3(1f, 1f, 1f), bounds.Max + Vector3.One), seen);
        Assert.Contains(Assert.Single(fixture.Elements()), seen);
    }

    [Fact]
    public void AModelThatPlaysNoClip_HasNoShapeOfItsOwn()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, MorphingMesh(fixture, null!))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        Assert.Empty(((StaticModelComponent)element.RootComponent!).MorphInstances);
        BoundingBox bounds = element.GetBoundingBox();
        Assert.Equal(new Vector3(2f, 2f, 0f), bounds.Max - bounds.Min);
    }

    [Fact]
    public void AMorph_AllocatesNothingOver200Steps_AndIsBlendedOnceAStep()
    {
        var fixture = new Fixture();
        var morph = new VisualEffectMeshMorph { Clip = MorphModels.Slide, Loop = true, Speed = 0.9 };
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(1000.0, MorphingMesh(fixture, morph))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        StaticMorphMeshInstance instance = Instance(element);
        StaticModelEffectDraw draw = Draw(element);
        director.Step();
        instance.Show(draw.DrawnMorphTime);
        int blends = instance.BlendCount;
        long before = AllocationWindow.Start();
        for (int step = 0; step < 200; step++)
        {
            director.Step();
            instance.Show(draw.DrawnMorphTime);
            instance.Show(draw.DrawnMorphTime);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(blends + 200, instance.BlendCount);
    }
}

/// <summary>The morph clip of a mesh drawn at the render time of a clock: its time is between the two last steps (ADR-0410, ADR-0378).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectMeshMorphRenderClockTests
{
    private const double StepSeconds = 1d / 15d;

    private static (VisualEffectRenderClockTests.TrackedScene Scene, StaticModelComponent Model) Play(VisualEffectMeshMorph morph, int start = 0)
    {
        var scene = new VisualEffectRenderClockTests.TrackedScene();
        VisualEffectMeshElement mesh = scene.Mesh(start, end: null, new EffectAnchorData { Target = "Body" });
        mesh.ModelAssetId = scene.Fixture.Add(MorphModels.Create(), "slider");
        mesh.Morph = morph;
        return (scene, (StaticModelComponent)scene.PlayOne(mesh).RootComponent!);
    }

    // The quad is at 10 × the time of the clip along X.
    private static float ShownX(StaticModelComponent model)
    {
        StaticMorphMeshInstance instance = Assert.Single(model.MorphInstances);
        instance.Show(model.EffectDraw.DrawnMorphTime);
        return (instance.Positions[0].X + instance.Positions[2].X) / 2f;
    }

    private static void AssertDrawn(VisualEffectRenderClockTests.TrackedScene scene, StaticModelComponent model, double expected)
    {
        StaticMorphMeshInstance instance = Assert.Single(model.MorphInstances);
        scene.Drawn(() => Assert.Equal(expected, ShownX(model), 3));

        // Another view of the same image costs no blend.
        int blends = instance.BlendCount;
        scene.Drawn(() => Assert.Equal(expected, ShownX(model), 3));
        Assert.Equal(blends, instance.BlendCount);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(2.0)]
    [InlineData(20.0)]
    public void BetweenTwoSteps_TheTimeOfTheClipIsInterpolated_ShapesBetweenThemIncluded(double speed)
    {
        (VisualEffectRenderClockTests.TrackedScene scene, StaticModelComponent model) = Play(new VisualEffectMeshMorph { Clip = MorphModels.Slide, Speed = speed });
        scene.Frame();
        scene.Frame();
        double step = StepSeconds * speed * 10.0;

        AssertDrawn(scene, model, step);
        scene.Clock.Advance(StepSeconds / 4d);
        AssertDrawn(scene, model, step * 1.25);
        scene.Clock.Advance(StepSeconds / 4d);
        AssertDrawn(scene, model, step * 1.5);
        scene.Clock.Advance(StepSeconds);
        AssertDrawn(scene, model, step * 2.0);

        // The game stops its steps: the shape stays.
        scene.Clock.Advance(StepSeconds * 3d);
        AssertDrawn(scene, model, step * 2.0);
        Assert.Equal(step * 2.0, ShownX(model), 3);
    }

    [Fact]
    public void AStepThatLoops_PlaysTheEndThenTheStart()
    {
        // Step 1 is at 2.95 s of a clip of 3 s, step 2 at 3.05 s.
        var morph = new VisualEffectMeshMorph { Clip = MorphModels.Slide, Loop = true, Speed = 1.5, StartSeconds = 2.85 };
        (VisualEffectRenderClockTests.TrackedScene scene, StaticModelComponent model) = Play(morph);
        scene.Frame();
        scene.Frame();

        AssertDrawn(scene, model, 29.5);
        scene.Clock.Advance(StepSeconds / 4d);
        AssertDrawn(scene, model, 29.75);
        scene.Clock.Advance(StepSeconds / 4d);
        AssertDrawn(scene, model, 0.0);
        scene.Clock.Advance(StepSeconds / 4d);
        AssertDrawn(scene, model, 0.25);
    }

    [Theory]
    [InlineData(1.0)] // On step 2: the shape before it is drawn for the whole interval.
    [InlineData(0.5)] // Half way between step 1 and step 2.
    public void AStepKey_ChangesWhenTheDrawnTimeReachesIt(double keyAlpha)
    {
        const double speed = 3.0;
        double start = 1.0 - (1.0 + keyAlpha) * StepSeconds * speed;
        (VisualEffectRenderClockTests.TrackedScene scene, StaticModelComponent model) = Play(new VisualEffectMeshMorph { Clip = MorphModels.Jump, Speed = speed, StartSeconds = start });
        scene.Frame();
        scene.Frame();

        AssertDrawn(scene, model, 0.0);
        scene.Clock.Advance(StepSeconds * keyAlpha * 0.9);
        AssertDrawn(scene, model, 0.0);
        scene.Clock.Advance(StepSeconds * (keyAlpha * 0.1 + 0.01));
        AssertDrawn(scene, model, 10.0);
    }

    [Fact]
    public void AStepCommittedEarly_DrawsOnFromTheDrawnShape()
    {
        (VisualEffectRenderClockTests.TrackedScene scene, StaticModelComponent model) = Play(new VisualEffectMeshMorph { Clip = MorphModels.Slide, Speed = 1.5 });
        scene.Frame();
        scene.Frame();

        // One unit a step, half way from 1 to 2 when step 3 comes: from 1.5 to 3 in the new, shorter interval.
        scene.Frame(advance: StepSeconds / 2d);
        AssertDrawn(scene, model, 1.5);
        scene.Clock.Advance(StepSeconds / 4d);
        AssertDrawn(scene, model, 2.25);
    }

    [Theory]
    [InlineData(1d)]
    [InlineData(0.5d)]
    public void AtItsBirth_TheMeshIsDrawnFromItsFirstShape(double interval)
    {
        (VisualEffectRenderClockTests.TrackedScene scene, StaticModelComponent model) = Play(new VisualEffectMeshMorph { Clip = MorphModels.Slide, StartSeconds = 0.5 }, start: 3);
        scene.Frame();
        scene.Frame();
        scene.Frame();
        scene.Drawn(() => Assert.False(model.EffectDraw.IsDrawn));

        scene.Frame(advance: StepSeconds * interval);

        scene.Drawn(() => Assert.True(model.EffectDraw.IsDrawn));
        AssertDrawn(scene, model, 5.0);
    }
}
