using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>An effect mesh is indexed where it is, not where its entity entered the world: a view draws only what the index returns.</summary>
public sealed partial class VisualEffectRuntimeTests
{
    // Initialized while it is empty: the mesh added afterwards has vertices, so bounds, without asking for a graphics device.
    private static Guid AddTriangleModel(Fixture fixture)
    {
        var model = new StaticModel();
        model.Initialize(fixture.Manager);
        var mesh = new StaticModelMesh { Name = "Triangle" };
        mesh.SetData(
        [
            new VertexPositionNormalTexture(Vector3.Zero, Vector3.UnitZ, Vector2.Zero),
            new VertexPositionNormalTexture(Vector3.UnitX, Vector3.UnitZ, Vector2.Zero),
            new VertexPositionNormalTexture(Vector3.UnitY, Vector3.UnitZ, Vector2.Zero),
        ], [0u, 1u, 2u]);
        model.Meshes.Add(mesh);
        model.RootNode = new StaticModelNode { Name = "Root", MeshIndex = 0, Rotation = Quaternion.Identity, Scale = Vector3.One };
        return fixture.Add(model, "triangle");
    }

    private static VisualEffectMeshElement Triangle(Fixture fixture, EffectAnchorData anchor)
    {
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.ModelAssetId = AddTriangleModel(fixture);
        mesh.Anchor = anchor;
        return mesh;
    }

    private static bool IsIndexedAround(Fixture fixture, Entity entity, Vector3 center)
    {
        var found = new List<Entity>();
        fixture.World.SpatialServices.WorldIndex.Query(new BoundingBox(center - new Vector3(5f), center + new Vector3(5f)), found);
        return found.Contains(entity);
    }

    [Fact]
    public void AMeshThatFollowsAnEntity_IsIndexedWhereTheEntityGoes()
    {
        var fixture = new Fixture();
        var hero = new SceneComponentProbe();
        fixture.EnterRoot("Hero", hero);
        CutsceneDirector director = fixture.Director();
        VisualEffectMeshElement mesh = Triangle(fixture, new EffectAnchorData { Target = "Hero", Follow = true });
        Assert.True(director.PlayEffect(Effect(100.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        fixture.World.Update(StepSeconds);
        Assert.True(IsIndexedAround(fixture, element, Vector3.Zero));

        var far = new Vector3(1000f, 0f, -2000f);
        hero.LocalPosition = far;
        director.Step();
        fixture.World.Update(StepSeconds);

        AssertNear(far, element.RootComponent!.LocalPosition);
        Assert.True(IsIndexedAround(fixture, element, far));
        Assert.False(IsIndexedAround(fixture, element, Vector3.Zero));
    }

    [Fact]
    public void AMeshPlayedFarFromTheOrigin_IsIndexedAtItsPlace()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        var place = new Vector3(300f, 20f, 0f);
        Assert.True(director.PlayEffect(Effect(2.0, Triangle(fixture, new EffectAnchorData { Position = place }))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        fixture.World.Update(StepSeconds);

        Assert.True(IsIndexedAround(fixture, element, place));
        Assert.False(IsIndexedAround(fixture, element, Vector3.Zero));
    }

    [Fact]
    public void TheEntityOfAMesh_HasTheDynamicPolicies_WithoutASuspectCombination()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(2.0, Triangle(fixture, new EffectAnchorData { Position = Vector3.Zero }))) > 0, director.LastEffectFailure);

        Assert.Equal(EntityPolicySet.DynamicDefault, Assert.Single(fixture.Elements()).GetEffectivePolicySet());
        fixture.World.Update(StepSeconds);
        Assert.Equal(0, fixture.World.PolicyDiagnostics.SuspectCombinationCount);
    }

    [Fact]
    public void AMeshThatMoves_AllocatesNothingByUpdateOfTheWorld()
    {
        var fixture = new Fixture();
        var hero = new SceneComponentProbe();
        fixture.EnterRoot("Hero", hero);
        CutsceneDirector director = fixture.Director();
        VisualEffectMeshElement mesh = Triangle(fixture, new EffectAnchorData { Target = "Hero", Follow = true });
        Assert.True(director.PlayEffect(Effect(1000.0, mesh)) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        for (int step = 0; step < 50; step++)
        {
            Move();
        }

        long before = AllocationWindow.Start();
        for (int step = 0; step < 200; step++)
        {
            Move();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(IsIndexedAround(fixture, element, hero.LocalPosition));

        void Move()
        {
            hero.LocalPosition += new Vector3(0.5f, 0f, 0f);
            director.Step();
            fixture.World.Update(StepSeconds);
        }
    }

    private sealed class SceneComponentProbe : SceneComponent
    {
        public override SceneComponent Clone() => new SceneComponentProbe();
    }
}
