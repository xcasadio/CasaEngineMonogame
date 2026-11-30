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
