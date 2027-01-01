using System.Reflection;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The steps of a trail element in mode line (ADR-0409): the points it leaves behind what it follows.</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static VisualEffectTrailElement Line(double lifetime = 100.0, float minDistance = 0.05f, int maxSamples = 16,
        string source = null, double? end = null) => new()
    {
        Mode = VisualEffectTrailMode.Line,
        SourceElement = source,
        Anchor = source == null ? new EffectAnchorData { Target = "Actor" } : null,
        SegmentLifetimeSeconds = lifetime,
        MinVertexDistance = minDistance,
        MaxSamples = maxSamples,
        EndSeconds = end,
    };

    private static EffectTrailComponent TrailComponentOf(Fixture fixture)
        => fixture.World.Entities.Select(entity => entity.RootComponent).OfType<EffectTrailComponent>().Single();

    // The points of the line, the most recent first.
    private static Vector3[] Points(EffectTrailSamples samples)
    {
        EffectTrailView view = samples.Logic;
        var points = new Vector3[view.Count];
        for (int age = 0; age < view.Count; age++)
        {
            samples.Get(view, age, out points[age], out _, out _);
        }

        return points;
    }

    [Fact]
    public void ALine_LeavesAPointEachTimeItsHeadWentFarEnough()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor");
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, Line(minDistance: 1f)));
        Assert.True(id > 0, director.LastEffectFailure);
        EffectTrailComponent component = TrailComponentOf(fixture);

        for (int step = 1; step <= 6; step++)
        {
            actor.LocalPosition = new Vector3(0.4f * step, 0f, 0f);
            director.Step();
            Assert.Equal(actor.LocalPosition, component.Head.Position);
        }

        // The birth (also the start of the move), then a point each time the head is more than a metre from the last one.
        Assert.Equal(new[] { new Vector3(2.4f, 0f, 0f), new Vector3(1.2f, 0f, 0f), Vector3.Zero }, Points(Samples(director, id)));
        Assert.True(component.Head.Live);
    }

    [Fact]
    public void ALine_ThatRests_KeepsNoNewPointAndRunsOut()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor");
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, Line(lifetime: 4.0 / Rate)));
        Assert.True(id > 0, director.LastEffectFailure);
        EffectTrailComponent component = TrailComponentOf(fixture);
        actor.LocalPosition = Vector3.UnitX;
        director.Step();
        director.Step();
        int count = Samples(director, id).Logic.Count;
        Assert.True(component.TryGetLivingBounds(out _));

        for (int step = 0; step < 8; step++)
        {
            director.Step();
        }

        Assert.Equal(count, Samples(director, id).Logic.Count);
        BoundingBox bounds = default;
        Assert.True(component.TryGetLivingBounds(out bounds));
        Assert.Equal(Vector3.UnitX.X, bounds.Min.X, 0.06f);
    }

    // T-7: the mesh takes the anchor of the action; a camera one gives it no place in the world.
    [Fact]
    public void ALine_ThatFollowsAnElementPlacedByACameraAnchorOfTheAction_IsRefused()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        VisualEffectMeshElement ball = Mesh(fixture, 0.0, null);
        ball.Name = "Ball";
        ball.Anchor = null;

        int id = director.PlayEffect(Effect(10.0, Line(source: "Ball"), ball),
            new EffectAnchorData { Camera = new EffectCameraAnchorData { Distance = 2f } });

        Assert.Equal(0, id);
        Assert.Contains("source_element", director.LastEffectFailure, StringComparison.Ordinal);
    }

    [Fact]
    public void ALine_ThatFollowsAMeshDeclaredAfterIt_GoesThroughEachPlaceOfThatStep()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        var position = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        position.AddVectorKey(0.0, Vector3.Zero);
        position.AddVectorKey(10.0, new Vector3(10f * Rate, 0f, 0f));
        VisualEffectMeshElement ball = Mesh(fixture, 0.0, 6.0 / Rate);
        ball.Name = "Ball";
        ball.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, position));
        int id = director.PlayEffect(Effect(10.0, Line(source: "Ball"), ball));
        Assert.True(id > 0, director.LastEffectFailure);
        EffectTrailComponent component = TrailComponentOf(fixture);
        Entity mesh = fixture.World.Entities.Single(entity => entity.RootComponent is StaticModelComponent);

        for (int step = 1; step <= 5; step++)
        {
            director.Step();
            // No lag of one step: the head is where the mesh is at this step.
            AssertNear(mesh.RootComponent!.LocalPosition, component.Head.Position);
        }

        Assert.Equal(6, Samples(director, id).Logic.Count);
        director.Step();
        director.Step();

        // The mesh ended: the line keeps its points and takes no other.
        Assert.False(component.Head.Live);
        Assert.Equal(6, Samples(director, id).Logic.Count);
    }

    [Fact]
    public void AHiddenElement_GivesItsLineNoPoint()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        VisualEffectMeshElement ball = Mesh(fixture, 0.0, null);
        ball.Name = "Ball";
        var visible = new EffectTrack(EffectTrackKind.Boolean, EffectTrackInterpolation.Step);
        visible.AddBooleanKey(0.0, true);
        visible.AddBooleanKey(2.0 / Rate, false);
        ball.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Visible, visible));
        int id = director.PlayEffect(Effect(10.0, ball, Line(source: "Ball")));
        Assert.True(id > 0, director.LastEffectFailure);
        EffectTrailComponent component = TrailComponentOf(fixture);
        director.Step();
        Assert.True(component.Head.Live);

        director.Step();
        director.Step();

        Assert.False(component.Head.Live);
    }

    [Fact]
    public void AnOriginShiftOfTheGroup_MovesALineWithItsHead()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor", Vector3.UnitX);
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, Line()));
        Assert.True(id > 0, director.LastEffectFailure);
        EffectTrailComponent component = TrailComponentOf(fixture);
        director.Step();

        var offset = new Vector3(100f, 0f, -50f);
        fixture.World.ShiftEntities(fixture.World.Entities.Where(entity => entity.IsEffectElement).ToList(), offset);
        actor.LocalPosition += offset;   // the fixture's actor is not attached to the world: it is moved by hand
        director.Step();

        AssertNear(Vector3.UnitX + offset, component.Head.Position);
        foreach (Vector3 point in Points(Samples(director, id)))
        {
            AssertNear(Vector3.UnitX + offset, point);
        }
    }

    // ADR-0409: a colour above 1 goes to the packet as a factor; up to 1, the packet is what it was before.
    [Theory]
    [InlineData(VisualEffectTrailMode.Band, 2f, false)]
    [InlineData(VisualEffectTrailMode.Line, 2f, false)]
    [InlineData(VisualEffectTrailMode.Band, 1f, false)]
    [InlineData(VisualEffectTrailMode.Line, 1f, false)]
    [InlineData(VisualEffectTrailMode.Band, 1f, true)]
    [InlineData(VisualEffectTrailMode.Line, 1f, true)]
    public void ThePacketOfATrail_CarriesTheColourAboveOne(VisualEffectTrailMode mode, float color, bool subtractive)
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor");
        CutsceneDirector director = fixture.Director();
        VisualEffectTrailElement trail = Line(minDistance: 0f);
        trail.Mode = mode;
        trail.Tip = Vector3.UnitY;
        trail.Blend = subtractive ? RiggedMaterialBlendMode.Subtractive : RiggedMaterialBlendMode.Additive;
        int id = director.PlayEffect(Effect(10.0, trail));
        Assert.True(id > 0, director.LastEffectFailure);
        EffectTrailComponent component = TrailComponentOf(fixture);
        var renderer = new ParticleRendererComponent(fixture.World.Game);
        for (int step = 1; step <= 3; step++)
        {
            actor.LocalPosition = new Vector3(step, 0f, 0f);
            director.Step();
        }

        component.ColorMultiplier = new Vector3(color);
        fixture.World.SetCurrentRenderFrame(new RenderFrame(Matrix.Identity, Matrix.Identity, new Vector3(0f, 10f, 0f), new Rectangle(0, 0, 64, 64)));
        component.Draw(0f);

        var packets = (List<ParticleRenderPacket>)typeof(ParticleRendererComponent)
            .GetField("_packets", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(renderer)!;
        Assert.NotEmpty(packets);
        Assert.All(packets, packet =>
        {
            Assert.Equal(color > 1f ? new Vector3(color) : Vector3.One, packet.ColorScale);
            Assert.Equal(subtractive ? ParticleBlendMode.Subtractive : ParticleBlendMode.Additive, packet.BlendMode);
        });
        Assert.Equal(Microsoft.Xna.Framework.Color.White, renderer.ExplicitQuads.Get(0)[0].Color);
    }

    // Played again, a line starts from where its target then is, linked to nothing of the instance before.
    [Fact]
    public void ALine_PlayedAgain_StartsAfresh()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor");
        CutsceneDirector director = fixture.Director();
        int id = director.PlayEffect(Effect(10.0, Line(minDistance: 0f)));
        Assert.True(id > 0, director.LastEffectFailure);
        actor.LocalPosition = Vector3.UnitX;
        director.Step();
        director.StopEffect(id);
        actor.LocalPosition = 5f * Vector3.UnitX;
        int again = director.PlayEffect(Effect(10.0, Line()));
        Assert.True(again > 0, director.LastEffectFailure);

        Assert.Equal(new[] { 5f * Vector3.UnitX }, Points(Samples(director, again)));
    }

    [Fact]
    public void ALine_StepsWithoutAllocating()
    {
        var fixture = new Fixture();
        SkinnedMeshComponent actor = fixture.AddActor("Actor");
        CutsceneDirector director = fixture.Director();
        VisualEffectTrailElement axis = Line(maxSamples: 8, minDistance: 0f);
        axis.Alignment = CasaEngine.Framework.Particles.RibbonAlignment.Axis;
        int id = director.PlayEffect(Effect(1000.0, axis));
        Assert.True(id > 0, director.LastEffectFailure);
        for (int step = 0; step < 12; step++)
        {
            actor.LocalPosition = new Vector3(step, 0f, 0f);
            director.AdvanceEffects(StepSeconds);
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 100; step++)
        {
            director.AdvanceEffects(StepSeconds);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        GC.KeepAlive(id);
    }
}
