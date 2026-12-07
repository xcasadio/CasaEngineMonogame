using CasaEngine.Core.Time;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Solids;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// The solid cylinder component and the registry of a world (P9, ADR-0269): registration when the entity enters the world,
/// removal when it leaves or when the world is cleared, validation, data, debug draw.
/// </summary>
public sealed class SolidCylinderComponentTests
{
    private static Entity AddSolidEntity(World world, string name, float radius = 0.5f, float halfHeight = 1f)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        entity.AddComponent(new SolidCylinderComponent { Radius = radius, HalfHeight = halfHeight });
        world.AddEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));
        return entity;
    }

    [Fact]
    public void EnteringTheWorld_RegistersTheSolids_InTheOrderOfEntry()
    {
        var world = new World();

        var first = AddSolidEntity(world, "First");
        var second = AddSolidEntity(world, "Second");

        Assert.Equal(2, world.Solids.Count);
        Assert.Same(first.GetComponent<SolidCylinderComponent>(), world.Solids[0]);
        Assert.Same(second.GetComponent<SolidCylinderComponent>(), world.Solids[1]);
    }

    [Fact]
    public void Detach_RemovesTheSolid_AndTheOthersKeepTheirOrder()
    {
        var world = new World();
        AddSolidEntity(world, "First");
        var middle = AddSolidEntity(world, "Middle");
        var last = AddSolidEntity(world, "Last");

        middle.GetComponent<SolidCylinderComponent>()!.Detach();

        Assert.Equal(2, world.Solids.Count);
        Assert.Equal("First", world.Solids[0].Owner!.Name);
        Assert.Same(last.GetComponent<SolidCylinderComponent>(), world.Solids[1]);
    }

    [Fact]
    public void RemovingTheEntity_RemovesTheSolid()
    {
        var world = new World();
        var entity = AddSolidEntity(world, "Solid");
        Assert.Equal(1, world.Solids.Count);

        world.RemoveEntity(entity);
        world.Update(FrameTime.FromElapsedTime(0f));

        Assert.Equal(0, world.Solids.Count);
    }

    [Fact]
    public void ClearEntities_AndClear_EmptyTheRegistry()
    {
        var world = new World();
        AddSolidEntity(world, "A");
        AddSolidEntity(world, "B");
        world.ClearEntities();
        Assert.Equal(0, world.Solids.Count);

        AddSolidEntity(world, "C");
        Assert.Equal(1, world.Solids.Count);
        world.Clear();
        Assert.Equal(0, world.Solids.Count);
    }

    [Fact]
    public void ADisabledEntity_LeavesTheRegistry_AndAReenabledOneEntersItAgain()
    {
        var world = new World();
        var entity = AddSolidEntity(world, "Solid");
        var solid = entity.GetComponent<SolidCylinderComponent>()!;

        entity.IsEnabled = false;

        Assert.Equal(0, world.Solids.Count);

        entity.IsEnabled = true;

        Assert.Equal(1, world.Solids.Count);
        Assert.Same(solid, world.Solids[0]);
    }

    [Fact]
    public void ASleepingEditWorld_HasNoSolidInItsRegistry_AndWakingGivesThemBack()
    {
        var world = new World();
        AddSolidEntity(world, "First");
        AddSolidEntity(world, "Second");

        EditorWorldSleepService.Sleep(world);

        Assert.Equal(0, world.Solids.Count);

        EditorWorldSleepService.Wake(world);

        Assert.Equal(2, world.Solids.Count);
    }

    [Fact]
    public void ADisabledParent_TakesTheSolidOfItsChildOutOfTheRegistry()
    {
        var world = new World();
        var parent = AddSolidEntity(world, "Parent");
        var child = new Entity { Name = "Child", RootComponent = new TestSceneComponent() };
        child.AddComponent(new SolidCylinderComponent());
        parent.AddChild(child);
        Assert.Equal(2, world.Solids.Count);

        parent.IsEnabled = false;

        Assert.Equal(0, world.Solids.Count);
    }

    [Fact]
    public void Registry_AddsOnce_AndIgnoresWhatIsNotThere()
    {
        var registry = new SolidRegistry();
        var solid = new SolidCylinderComponent();

        registry.Add(solid);
        registry.Add(solid);

        Assert.Equal(1, registry.Count);
        Assert.False(registry.Remove(new SolidCylinderComponent()));
        Assert.True(registry.Remove(solid));
        Assert.False(registry.Remove(solid));
        Assert.False(registry.Remove(null!));
        Assert.Throws<ArgumentNullException>(() => registry.Add(null!));
    }

    [Theory]
    [InlineData(-1f, 1f)]
    [InlineData(1f, -1f)]
    [InlineData(float.NaN, 1f)]
    [InlineData(1f, float.PositiveInfinity)]
    public void ABadRadiusOrHalfHeight_IsRefusedWithItsContext(float radius, float halfHeight)
    {
        var world = new World();
        var entity = new Entity { Name = "Bad" };
        var component = new SolidCylinderComponent { Radius = radius, HalfHeight = halfHeight };
        entity.AddComponent(component);

        var exception = Assert.Throws<InvalidOperationException>(() => component.InitializeWithWorld(world));

        Assert.Contains("Bad", exception.Message);
        Assert.Contains("radius", exception.Message);
        Assert.Equal(0, world.Solids.Count);
    }

    [Fact]
    public void ASolidRefusedOnAnEnteredEntity_StaysOutOfTheRegistry_WhenItsEntityIsEnabledAgain()
    {
        var world = new World();
        var entity = AddSolidEntity(world, "Host");
        var bad = new SolidCylinderComponent { Radius = -1f, HalfHeight = 1f };

        Assert.Throws<InvalidOperationException>(() => entity.AddComponent(bad));

        entity.IsEnabled = false;
        entity.IsEnabled = true;

        Assert.Equal(1, world.Solids.Count);
        Assert.NotSame(bad, world.Solids[0]);
    }

    [Fact]
    public void ZeroRadiusAndHalfHeight_AreAccepted()
    {
        var world = new World();

        AddSolidEntity(world, "Point", radius: 0f, halfHeight: 0f);

        Assert.Equal(1, world.Solids.Count);
    }

    [Fact]
    public void SaveThenLoad_RoundTripsTheSettings_AndCloneKeepsThem()
    {
        var entity = new Entity { Name = "Solid" };
        entity.AddComponent(new SolidCylinderComponent { Radius = 0.75f, HalfHeight = 2.5f, IsSolid = false });
        var node = new JObject();
        CasaEngine.EditorServices.EditorEntityJsonSerializer.SaveEntity(entity, node);

        var loaded = new Entity();
        loaded.Load(node);

        var component = Assert.IsType<SolidCylinderComponent>(loaded.GetComponent<SolidCylinderComponent>());
        Assert.Equal(0.75f, component.Radius);
        Assert.Equal(2.5f, component.HalfHeight);
        Assert.False(component.IsSolid);
        var clone = component.Clone();
        Assert.Equal(0.75f, clone.Radius);
        Assert.Equal(2.5f, clone.HalfHeight);
        Assert.False(clone.IsSolid);
        Assert.NotSame(component, clone);
    }

    [Fact]
    public void DrawDebug_DrawsTwoRingsAndFourLinesPerSolid_InAColorThatTellsIsSolid()
    {
        var world = new World();
        var solid = AddSolidEntity(world, "Solid", radius: 2f, halfHeight: 1f);
        solid.RootComponent!.Position = new Vector3(3f, 4f, 5f);
        var ghost = AddSolidEntity(world, "Ghost");
        ghost.GetComponent<SolidCylinderComponent>()!.IsSolid = false;
        var drawer = new RecordingDrawer();

        world.Solids.DrawDebug(drawer, 2);

        //  Two rings of 24 segments and four lines for each of the two solids.
        Assert.Equal(2 * (2 * 24 + 4), drawer.Lines.Count);
        var solidLines = drawer.Lines.Take(2 * 24 + 4).ToList();
        Assert.All(solidLines, line => Assert.Equal(solidLines[0].Color, line.Color));
        Assert.NotEqual(solidLines[0].Color, drawer.Lines[^1].Color);
        //  The rings are 2 wide around (3, 4) at heights 4 and 6 (Z up); the first ring point is at angle 0, that is +X.
        Assert.Equal(new Vector3(5f, 4f, 4f), solidLines[0].From);
        Assert.All(solidLines, line =>
        {
            Assert.InRange(line.From.Z, 4f - 1e-4f, 6f + 1e-4f);
            Assert.Equal(2f, MathF.Sqrt(MathF.Pow(line.From.X - 3f, 2) + MathF.Pow(line.From.Y - 4f, 2)), 1e-3f);
        });
    }

    [Fact]
    public void DrawDebug_IsCalledByThePhysicsDebugView_ForATriangleFieldWorld()
    {
        var world = new World();
        AddSolidEntity(world, "Solid");
        var drawer = new RecordingDrawer();

        //  Without a triangle field the registry is inert, and nothing is drawn for it.
        PhysicsDebugViewRendererComponent.DrawCollisionField(world, drawer);
        Assert.Empty(drawer.Lines);

        world.CollisionField = new CasaEngine.Engine.Physics.TriangleMeshCollisionField(
            TriangleMeshTestData.BuildZUp([new(0, 0, 0), new(1, 0, 0), new(1, 1, 0)], [[0, 1, 2, -1, -1, -1]]));
        PhysicsDebugViewRendererComponent.DrawCollisionField(world, drawer);

        Assert.True(drawer.Lines.Count >= 2 * 24 + 4 + 3);
    }

    [Fact]
    public void DrawDebug_DoesNotAllocate()
    {
        var world = new World();
        AddSolidEntity(world, "Solid");
        var drawer = new CountingDrawer();
        world.Solids.DrawDebug(drawer, 1);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            world.Solids.DrawDebug(drawer, 1);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(drawer.Count > 0);
    }

    private sealed class RecordingDrawer : IPhysicsDebugDrawer
    {
        public List<(Vector3 From, Vector3 To, Color Color)> Lines { get; } = [];

        public PhysicsDebugDrawModes DebugMode { get; set; }

        public void Draw3dText(ref Vector3 location, string textString)
        {
        }

        public void DrawContactPoint(ref Vector3 pointOnB, ref Vector3 normalOnB, float distance, int lifeTime, Color color)
        {
        }

        public void DrawLine(ref Vector3 from, ref Vector3 to, Color color) => Lines.Add((from, to, color));

        public void ReportErrorWarning(string warningString)
        {
        }
    }

    private sealed class CountingDrawer : IPhysicsDebugDrawer
    {
        public int Count { get; private set; }

        public PhysicsDebugDrawModes DebugMode { get; set; }

        public void Draw3dText(ref Vector3 location, string textString)
        {
        }

        public void DrawContactPoint(ref Vector3 pointOnB, ref Vector3 normalOnB, float distance, int lifeTime, Color color)
        {
        }

        public void DrawLine(ref Vector3 from, ref Vector3 to, Color color) => Count++;

        public void ReportErrorWarning(string warningString)
        {
        }
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
