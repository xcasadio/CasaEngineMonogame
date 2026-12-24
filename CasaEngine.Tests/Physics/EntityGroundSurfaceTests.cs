using CasaEngine.Engine.Physics;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// The surface tag of the ground under an entity (<see cref="EntityGroundSurface"/>): the ground of its character controller
/// when it has one, else a sample of the collision field of its world under its root. The field is a Z-up rectangle from
/// (0, 0) to (20, 10) split along its diagonal y = x / 2: triangle 0, below the diagonal, is tagged "wood", triangle 1, above
/// it, "grass".
/// </summary>
public sealed class EntityGroundSurfaceTests
{
    private const string Wood = "wood";
    private const string Grass = "grass";

    private static TriangleMeshCollisionField TaggedField()
    {
        var vertices = new[] { new Vector3(0f, 0f, 0f), new Vector3(20f, 0f, 0f), new Vector3(20f, 10f, 0f), new Vector3(0f, 10f, 0f) };
        var triangles = new[]
        {
            new CollisionMeshTriangle(0, 1, 2, -1, -1, 1, surfaceTag: Wood),
            new CollisionMeshTriangle(0, 2, 3, 0, -1, -1, surfaceTag: Grass),
        };

        return new TriangleMeshCollisionField(new CollisionTriangleMesh(vertices, triangles, Vector3.UnitZ));
    }

    private static CharacterControllerComponent CreateController()
    {
        var controller = new CharacterControllerComponent();
        var settings = controller.Settings;
        settings.Radius = 0.25f;
        settings.Height = 2f;
        settings.MaxHorizontalSpeed = 2f;
        settings.Acceleration = float.PositiveInfinity;
        settings.FieldMoveMode = CharacterFieldMoveMode.HeadingDeflect;
        return controller;
    }

    private static Entity CreateEntity(World world, Vector3 position, params EntityComponent[] components)
    {
        var entity = new Entity { Name = "Walker", RootComponent = new TestSceneComponent() };
        for (var index = 0; index < components.Length; index++)
        {
            entity.AddComponent(components[index]);
        }

        entity.RootComponent!.Position = position;
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        return entity;
    }

    [Fact]
    public void TheGroundOfTheController_IsTheOneOfTheSameWorldUpdate_WhenTheOtherComponentsOfItsEntityUpdate()
    {
        var world = new World { CollisionField = TaggedField() };
        var controller = CreateController();
        var recorder = new GroundRecorder(controller);
        var entity = CreateEntity(world, new Vector3(2f, 4f, 0f), recorder, controller);

        // East at 2 units per second: the diagonal y = x / 2 is crossed when x passes 8, at the fourth update of 0.5 s.
        controller.SetMoveIntent(new Vector2(1f, 0f));
        var updatesAtStart = recorder.UpdateCount;
        var sawWood = false;
        for (var frameIndex = 1; frameIndex <= 8; frameIndex++)
        {
            world.Update(FrameTime.FromElapsedTime(0.5f, frameIndex));

            Assert.Equal(updatesAtStart + frameIndex, recorder.UpdateCount);
            Assert.Equal(controller.LastContact.GroundSurfaceTag, recorder.LastTag);
            Assert.Equal(controller.CurrentTriangleId, recorder.LastTriangle);
            sawWood |= recorder.LastTag == Wood;
        }

        Assert.True(sawWood);
        Assert.True(entity.RootComponent!.Position.X > 8f);
    }

    [Fact]
    public void AGroundedController_GivesTheTagOfItsGround()
    {
        var world = new World { CollisionField = TaggedField() };
        var controller = CreateController();
        var entity = CreateEntity(world, new Vector3(10f, 1f, 0f), controller);
        world.Update(FrameTime.FromElapsedTime(0.1f, 1));

        Assert.True(controller.LastContact.IsGrounded);
        Assert.Equal(Wood, EntityGroundSurface.GetSurfaceTag(entity));
    }

    [Fact]
    public void AControllerThatIsNotGrounded_GivesNoTag_EvenAboveATaggedTriangle()
    {
        var world = new World { CollisionField = TaggedField() };
        // The footprint mode falls from above the field; the heading mode would put the root on the plane of its triangle.
        var controller = CreateController();
        controller.Settings.FieldMoveMode = CharacterFieldMoveMode.Footprint;
        var entity = CreateEntity(world, new Vector3(10f, 1f, 3f), controller);
        world.Update(FrameTime.FromElapsedTime(0.1f, 1));
        Assert.False(controller.LastContact.IsGrounded);

        Assert.Null(EntityGroundSurface.GetSurfaceTag(entity));
    }

    [Fact]
    public void AnEntityWithoutController_GivesTheTagOfTheFieldUnderItsRoot()
    {
        var world = new World { CollisionField = TaggedField() };
        var entity = CreateEntity(world, new Vector3(2f, 4f, 0.2f));

        Assert.Equal(Grass, EntityGroundSurface.GetSurfaceTag(entity));

        entity.RootComponent!.Position = new Vector3(10f, 1f, 0f);
        Assert.Equal(Wood, EntityGroundSurface.GetSurfaceTag(entity));
    }

    [Fact]
    public void AnEntityWithoutController_OnAZUpHeightGrid_IsSampledAlongTheUpAxisOfTheGrid()
    {
        // A Z-up grid of two cells, "wood" then "grass" along X, in a world whose up axis is the default one, not Z. The root
        // is just under the surface of the grid (by less than the probe margin): only a probe raised along Z finds the ground.
        var grid = new HeightGridCollisionField(Vector3.Zero, 4f, 2, 1, new[] { 0f, 0f }, surfaceTags: new[] { Wood, Grass }, up: Vector3.UnitZ);
        var world = new World { CollisionField = grid };
        var entity = CreateEntity(world, new Vector3(1f, 2f, -EntityGroundSurface.ProbeMargin / 2f));

        Assert.Equal(Wood, EntityGroundSurface.GetSurfaceTag(entity));

        entity.RootComponent!.Position = new Vector3(5f, 2f, -EntityGroundSurface.ProbeMargin / 2f);
        Assert.Equal(Grass, EntityGroundSurface.GetSurfaceTag(entity));
    }

    [Fact]
    public void AnEntityWithoutController_FarAboveTheField_GivesNoTag()
    {
        var world = new World { CollisionField = TaggedField() };
        var entity = CreateEntity(world, new Vector3(2f, 4f, EntityGroundSurface.MaxDropDistance + 0.1f));

        Assert.Null(EntityGroundSurface.GetSurfaceTag(entity));
    }

    [Fact]
    public void AnEntityWithoutControllerNorField_GivesNoTag()
    {
        var world = new World();
        var entity = CreateEntity(world, new Vector3(2f, 4f, 0f));

        Assert.Null(EntityGroundSurface.GetSurfaceTag(entity));
    }

    [Fact]
    public void AnEntityOutOfAWorld_GivesNoTag()
    {
        var entity = new Entity { Name = "Alone", RootComponent = new TestSceneComponent() };

        Assert.Null(EntityGroundSurface.GetSurfaceTag(entity));
    }

    [Fact]
    public void ReadingTheTag_AllocatesNothing()
    {
        var world = new World { CollisionField = TaggedField() };
        var controller = CreateController();
        var withController = CreateEntity(world, new Vector3(10f, 1f, 0f), controller);
        world.Update(FrameTime.FromElapsedTime(0.1f, 1));
        var withoutController = CreateEntity(world, new Vector3(2f, 4f, 0f));
        EntityGroundSurface.GetSurfaceTag(withController);
        EntityGroundSurface.GetSurfaceTag(withoutController);

        var before = AllocationWindow.Start();
        for (var index = 0; index < 100; index++)
        {
            EntityGroundSurface.GetSurfaceTag(withController);
            EntityGroundSurface.GetSurfaceTag(withoutController);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
    }

    /// <summary>Records, at its own update, the ground the controller of its entity reports.</summary>
    private sealed class GroundRecorder : EntityComponent
    {
        private readonly CharacterControllerComponent _controller;

        public GroundRecorder(CharacterControllerComponent controller)
        {
            _controller = controller;
        }

        public int UpdateCount { get; private set; }

        public string LastTag { get; private set; }

        public int LastTriangle { get; private set; } = GroundSample.NoTriangle;

        public override void Update(float elapsedTime)
        {
            UpdateCount++;
            LastTag = _controller.LastContact.GroundSurfaceTag;
            LastTriangle = _controller.CurrentTriangleId;
        }

        public override EntityComponent Clone() => new GroundRecorder(_controller);
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
