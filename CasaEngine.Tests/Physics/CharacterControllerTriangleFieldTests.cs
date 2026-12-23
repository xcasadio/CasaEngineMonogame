using System.Reflection;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// ADR-0168: the <see cref="CharacterFieldMoveMode.TriangleMover"/> mode of the character
/// controller on a <see cref="TriangleMeshCollisionField"/>, up axis Z, radius 8.
/// </summary>
public class CharacterControllerTriangleFieldTests
{
    private const float Tick = 1f / 50f;

    [Fact]
    public void A_free_move_walks_and_remembers_its_triangle()
    {
        var (entity, component) = CreatePawn(new TriangleMeshCollisionField(CreateTwoQuads()));
        entity.RootComponent!.Position = new Vector3(24f, 24f, 0f);

        component.Move(new Vector3(8f, 0f, 0f));

        AssertPosition(new Vector3(32f, 24f, 0f), entity.RootComponent!.Position);
        Assert.False(component.LastContact.H1Curtailed);
        Assert.True(component.FieldTriangle >= 0);
    }

    [Fact]
    public void A_move_into_the_border_stops_one_radius_inside_it_and_slides_along_it()
    {
        var (entity, component) = CreatePawn(new TriangleMeshCollisionField(CreateTwoQuads()));
        entity.RootComponent!.Position = new Vector3(48f, 24f, 0f);

        component.Move(new Vector3(20f, 5f, 0f));

        AssertPosition(new Vector3(56f, 29f, 0f), entity.RootComponent!.Position);
        Assert.True(component.LastContact.H1Curtailed);
        Assert.False(component.LastContact.H2Curtailed);
        Assert.Equal(8f, component.LastContact.ActualH1Amount, precision: 3);
    }

    [Fact]
    public void An_inactive_group_blocks_the_move()
    {
        var field = new TriangleMeshCollisionField(CreateTwoQuads(rightGroup: 1));
        var (entity, component) = CreatePawn(field);
        entity.RootComponent!.Position = new Vector3(16f, 24f, 0f);
        field.SetGroupActive(1, false);

        component.Move(new Vector3(20f, 0f, 0f));

        AssertPosition(new Vector3(24f, 24f, 0f), entity.RootComponent!.Position);

        field.SetGroupActive(1, true);
        component.Move(new Vector3(20f, 0f, 0f));

        AssertPosition(new Vector3(44f, 24f, 0f), entity.RootComponent!.Position);
    }

    [Fact]
    public void The_ground_follows_the_plane_of_a_ramp()
    {
        var (entity, component) = CreatePawn(new TriangleMeshCollisionField(CreateTwoQuads(rampSlope: 1f / 8f)));
        entity.RootComponent!.Position = new Vector3(24f, 24f, 3f);

        component.Move(new Vector3(8f, 0f, 0f));
        component.Update(Tick);

        AssertPosition(new Vector3(32f, 24f, 4f), entity.RootComponent!.Position);
        Assert.True(component.IsGrounded);
    }

    [Fact]
    public void A_teleport_forgets_the_triangle_and_the_footprint_mode_never_uses_it()
    {
        var field = new TriangleMeshCollisionField(CreateTwoQuads());
        var (entity, component) = CreatePawn(field);
        entity.RootComponent!.Position = new Vector3(24f, 24f, 0f);
        component.Move(new Vector3(8f, 0f, 0f));

        component.Teleport(new Vector3(40f, 40f, 0f));

        Assert.Equal(-1, component.FieldTriangle);

        component.Settings.FieldMoveMode = CharacterFieldMoveMode.Footprint;
        component.Move(new Vector3(4f, 0f, 0f));

        Assert.Equal(-1, component.FieldTriangle);
        AssertPosition(new Vector3(44f, 40f, 0f), entity.RootComponent!.Position);
    }

    [Theory]
    [InlineData(CharacterFieldMoveMode.Footprint)]
    [InlineData(CharacterFieldMoveMode.TriangleMover)]
    public void A_character_no_longer_rests_on_a_balcony_whose_collision_is_disabled(CharacterFieldMoveMode mode)
    {
        //  A floor at z = 0 (group 0) under a balcony at z = 10 (group 1), both over [0, 64] x [0, 64].
        var field = new TriangleMeshCollisionField(CreateStackedQuads(0f, 10f));
        var (entity, component) = CreatePawn(field);
        component.Settings.FieldMoveMode = mode;
        entity.RootComponent!.Position = new Vector3(32f, 32f, 10f);

        for (var i = 0; i < 10; i++)
        {
            component.Update(Tick);
        }

        Assert.Equal(10f, entity.RootComponent!.Position.Z, precision: 3);

        field.SetGroupCollisionEnabled(1, false);

        for (var i = 0; i < 100; i++)
        {
            component.Update(Tick);
        }

        Assert.Equal(0f, entity.RootComponent!.Position.Z, precision: 3);
        Assert.True(component.IsGrounded);
    }

    /// <summary>Two 64 x 64 floors over the same area, at <paramref name="lowerHeight"/> (group 0) and <paramref name="upperHeight"/> (group 1).</summary>
    private static CollisionTriangleMesh CreateStackedQuads(float lowerHeight, float upperHeight)
    {
        var vertices = new[]
        {
            new Vector3(0f, 0f, lowerHeight), new Vector3(64f, 0f, lowerHeight), new Vector3(64f, 64f, lowerHeight), new Vector3(0f, 64f, lowerHeight),
            new Vector3(0f, 0f, upperHeight), new Vector3(64f, 0f, upperHeight), new Vector3(64f, 64f, upperHeight), new Vector3(0f, 64f, upperHeight),
        };
        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 2, -1, -1, 1),
            new CollisionMeshTriangle(0, 2, 3, 0, -1, -1),
            new CollisionMeshTriangle(4, 5, 6, -1, -1, 3, group: 1),
            new CollisionMeshTriangle(4, 6, 7, 2, -1, -1, group: 1),
        };
        return new CollisionTriangleMesh(vertices, triangles, Vector3.UnitZ);
    }

    /// <summary>Two 32 x 64 quads side by side over x in [0, 64], y in [0, 64]; height = <paramref name="rampSlope"/> * x.</summary>
    private static CollisionTriangleMesh CreateTwoQuads(int rightGroup = 0, float rampSlope = 0f)
    {
        var vertices = new List<Vector3>();

        for (var j = 0; j < 2; j++)
        {
            for (var i = 0; i < 3; i++)
            {
                vertices.Add(new Vector3(i * 32f, j * 64f, i * 32f * rampSlope));
            }
        }

        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 4),
            new CollisionMeshTriangle(0, 4, 3),
            new CollisionMeshTriangle(1, 2, 5, group: rightGroup),
            new CollisionMeshTriangle(1, 5, 4, group: rightGroup),
        };

        var up = Vector3.UnitZ;
        return new CollisionTriangleMesh(vertices, CollisionTriangleMeshNeighbours.Compute(vertices, triangles, up), up);
    }

    private static (Entity Entity, CharacterControllerComponent Component) CreatePawn(ICollisionField field)
    {
        var entity = new Entity { RootComponent = new TestSceneComponent() };
        var world = new World();
        typeof(World)
            .GetProperty(nameof(World.PhysicsWorld), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(world, new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new TopDownElevationSimulationSpacePolicy()));
        world.CollisionField = field;
        typeof(Entity)
            .GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(entity, world);

        var collisionComponent = new CollisionComponent();
        collisionComponent.Fixtures.Add(new ColliderFixture(new Box { Size = new Vector3(16f, 16f, 32f) })
        {
            LocalPosition = new Vector3(0f, 0f, 16f),
        });
        entity.AddComponent(collisionComponent);
        collisionComponent.Parent = entity.RootComponent;
        entity.RootComponent!.Children.Add(collisionComponent);

        var component = new CharacterControllerComponent();
        var settings = component.Settings;
        settings.StepHeight = 3f;
        settings.GroundSnapDistance = 4f;
        settings.Gravity = 1250f;
        settings.MaxFallSpeed = 800f;
        settings.SkinWidth = 0.5f;
        settings.Radius = 8f;
        settings.Height = 32f;
        settings.FieldMoveMode = CharacterFieldMoveMode.TriangleMover;
        entity.AddComponent(component);
        return (entity, component);
    }

    private static void AssertPosition(Vector3 expected, Vector3 actual)
    {
        Assert.Equal(expected.X, actual.X, precision: 3);
        Assert.Equal(expected.Y, actual.Y, precision: 3);
        Assert.Equal(expected.Z, actual.Z, precision: 3);
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
