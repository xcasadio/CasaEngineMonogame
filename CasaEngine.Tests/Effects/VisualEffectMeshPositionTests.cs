using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The position track of an effect mesh: the pivot its model grows and turns about (ADR-0396).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static EffectTrack PositionTrack(params (double Time, Vector3 Value)[] keys)
    {
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        foreach ((double time, Vector3 value) in keys)
        {
            track.AddVectorKey(time, value);
        }

        return track;
    }

    private static VisualEffectMeshElement WithPosition(VisualEffectMeshElement mesh, EffectTrack track)
    {
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, track));
        return mesh;
    }

    private static Vector3 WorldOf(Entity element, Vector3 vertex) => Vector3.Transform(vertex, element.RootComponent!.WorldMatrixWithScale);

    [Fact]
    public void APositionTrack_PlacesThePivot_AndTheModelGrowsAboutIt()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = WithPosition(Mesh(fixture, 0.0, null), PositionTrack((0.0, Vector3.UnitY)));
        var scale = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        scale.AddNumberKey(0.0, 0f);
        scale.AddNumberKey(1.0, 2f);
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Scale, scale));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        // At scale 0 the vertex (0, 1, 0) of the model is on the pivot, 1 m up; at scale 2 it is 2 m above it.
        AssertNear(Vector3.UnitY, WorldOf(element, Vector3.Zero));
        AssertNear(Vector3.UnitY, WorldOf(element, Vector3.UnitY));
        for (int step = 0; step < Rate; step++)
        {
            director.Step();
        }

        AssertNear(Vector3.UnitY, WorldOf(element, Vector3.Zero));
        AssertNear(new Vector3(0f, 3f, 0f), WorldOf(element, Vector3.UnitY));
    }

    [Fact]
    public void TheScaleByOfThePositionTrack_ScalesTheOffsetOnly()
    {
        var fixture = new Fixture();
        EffectTrack track = PositionTrack((0.0, new Vector3(0.5f, 1f, 0f)));
        track.ScaleByParameter = "reach";
        VisualEffectMeshElement mesh = WithPosition(Mesh(fixture, 0.0, null), track);
        VisualEffectAsset effect = Effect(2.0, mesh);
        effect.Parameters.Add(new VisualEffectParameter { Name = "reach", DefaultValue = 1f });
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(effect, parameters: new Dictionary<string, float> { ["reach"] = 2f }) > 0, director.LastEffectFailure);
        SceneComponent root = Assert.Single(fixture.Elements()).RootComponent!;

        AssertNear(new Vector3(1f, 2f, 0f), root.LocalPosition);
        AssertNear(Vector3.One, root.LocalScale);
    }

    [Fact]
    public void WithAnOffsetInTheAxesOfTheRoot_ThePivotTurnsWithTheRoot()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", new Vector3(1f, 2f, 3f));
        actor.LocalOrientation = QuarterYaw;
        SetHandPose(actor, actor.CurrentModelPose.Skeleton.CreateLocalBindPose(), Vector3.UnitX, Vector3.UnitX);
        VisualEffectMeshElement plain = OnHand(fixture, EffectAnchorAxes.Root, offsetInAxes: true);
        VisualEffectMeshElement moved = WithPosition(OnHand(fixture, EffectAnchorAxes.Root, offsetInAxes: true), PositionTrack((0.0, new Vector3(0f, 0f, 0.5f))));
        VisualEffectMeshElement world = OnHand(fixture, EffectAnchorAxes.Root);
        WithPosition(world, PositionTrack((0.0, new Vector3(0f, 0f, 0.5f))));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, plain, moved, world)) > 0, director.LastEffectFailure);
        List<Entity> elements = fixture.Elements();

        // A quarter turn about +Y takes +Z to +X; without the option the track stays in world axes.
        AssertNear(elements[0].RootComponent!.LocalPosition + new Vector3(0.5f, 0f, 0f), elements[1].RootComponent!.LocalPosition);
        AssertNear(elements[0].RootComponent!.LocalPosition + new Vector3(0f, 0f, 0.5f), elements[2].RootComponent!.LocalPosition);
    }

    [Fact]
    public void ThePositionTrack_IsAddedAfterTheGroundHeight()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Anchor = new EffectAnchorData { Position = new Vector3(2f, 5f, 0f), GroundHeight = 0f };
        WithPosition(mesh, PositionTrack((0.0, Vector3.UnitY)));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, mesh)) > 0, director.LastEffectFailure);

        AssertNear(new Vector3(2f, 1f, 0f), Assert.Single(fixture.Elements()).RootComponent!.LocalPosition);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ThePositionTrack_IsAppliedAtEveryStep_EvenWhenTheAnchorDoesNotFollow(bool follow)
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor");
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.Anchor = new EffectAnchorData { Target = "Actor", Follow = follow };
        WithPosition(mesh, PositionTrack((0.0, Vector3.Zero), (1.0, new Vector3(0f, 4f, 0f))));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, mesh)) > 0, director.LastEffectFailure);
        SceneComponent root = Assert.Single(fixture.Elements()).RootComponent!;
        Vector3 start = root.LocalPosition;

        actor.LocalPosition += new Vector3(10f, 0f, 0f);
        director.Step();
        Vector3 moved = follow ? new Vector3(10f, 0f, 0f) : Vector3.Zero;
        AssertNear(start + moved + new Vector3(0f, 4f / Rate, 0f), root.LocalPosition);
    }

    [Fact]
    public void ARotationTrack_DoesNotMoveThePivot()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = WithPosition(Mesh(fixture, 0.0, null), PositionTrack((0.0, new Vector3(1f, 0f, 0f))));
        var turn = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        turn.AddVectorKey(0.0, Vector3.Zero);
        turn.AddVectorKey(1.0, new Vector3(0f, 90f, 0f));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, turn));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, mesh)) > 0, director.LastEffectFailure);
        SceneComponent root = Assert.Single(fixture.Elements()).RootComponent!;
        for (int step = 0; step < Rate; step++)
        {
            director.Step();
            AssertNear(Vector3.UnitX, root.LocalPosition);
        }
    }

    [Fact]
    public void AMeshWithoutAnyAnchor_IsStillRefused_AndTheAnchorOfThePlayIsTheBase()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = WithPosition(Mesh(fixture, 0.0, null), PositionTrack((0.0, Vector3.UnitY)));
        mesh.Anchor = null;
        CutsceneDirector director = fixture.Director();
        Assert.Equal(0, director.PlayEffect(Effect(2.0, mesh)));
        Assert.Contains("the element has no anchor and the play gives none", director.LastEffectFailure);

        Assert.True(director.PlayEffect(Effect(2.0, mesh), new EffectAnchorData { Position = new Vector3(3f, 0f, 0f) }) > 0, director.LastEffectFailure);
        AssertNear(new Vector3(3f, 1f, 0f), fixture.Elements()[^1].RootComponent!.LocalPosition);
    }

    [Fact]
    public void ThePositionTrack_AllocatesNothingByStep()
    {
        var fixture = new Fixture();
        fixture.AddActor("Actor");
        VisualEffectMeshElement onRoot = WithPosition(OnHand(fixture, EffectAnchorAxes.Root, offsetInAxes: true),
            PositionTrack((0.0, Vector3.Zero), (100.0, new Vector3(0f, 0f, 10f))));
        VisualEffectMeshElement fixedPlace = WithPosition(Mesh(fixture, 0.0, null), PositionTrack((0.0, Vector3.Zero), (100.0, Vector3.UnitY)));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(100.0, onRoot, fixedPlace)) > 0, director.LastEffectFailure);
        for (int step = 0; step < 4; step++)
        {
            director.Step();
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 200; step++)
        {
            director.Step();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}

/// <summary>A position track drawn at the render time of a clock (ADR-0378, ADR-0396).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectMeshPositionRenderClockTests
{
    [Fact]
    public void ThePivot_IsDrawnBetweenTwoSteps()
    {
        const int rate = VisualEffectRenderClockBaselineTests.Rate;
        var scene = new VisualEffectRenderClockTests.TrackedScene(directorHasClock: true);
        VisualEffectMeshElement mesh = scene.Mesh(start: 0, end: null, new EffectAnchorData { Position = Vector3.Zero });
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0.0, Vector3.Zero);
        track.AddVectorKey(1.0, new Vector3(rate, 0f, 0f));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, track));
        Entity element = scene.PlayOne(mesh);

        scene.Frame();
        scene.Frame();
        Assert.Equal(2f, element.RootComponent!.LocalPosition.X, 4);

        scene.Clock.Advance(scene.Clock.IntervalSeconds / 2d);
        scene.Drawn(() =>
        {
            float drawn = element.RootComponent.WorldMatrixWithScale.Translation.X;
            Assert.Equal(1f + (float)scene.Clock.Alpha, drawn, 4);
        });
    }
}
