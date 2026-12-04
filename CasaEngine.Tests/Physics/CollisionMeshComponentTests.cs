using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.WalkMeshes;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// The collision mesh component (ADR-0267, ADR-0282) and the segment triggers of a world: installation in the world, removal when
/// the entity leaves or the world is cleared, the refusals that replace nothing, the debug draw. Runs in
/// <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CollisionMeshComponentTests
{
    private const string MeshName = "unit-collision-mesh";

    private static readonly Guid MeshId = Guid.Parse("d7000000-0000-4000-8000-000000000001");

    //  Square of side 2 split along its diagonal (two triangles, indices 0 and 1). Segment 5 is active, segment 3 is inactive
    //  and does not slide, point 9 is a named position.
    private static CollisionTriangleMesh BuildMesh() => TriangleMeshTestData.Build(
        Vector3.UnitZ,
        [new(0, 0, 0), new(2, 0, 0), new(2, 2, 0), new(0, 2, 0)],
        TriangleMeshTestData.SquareTriangles,
        segments:
        [
            new CollisionMeshSegment(5, new Vector3(0, 1, 0), new Vector3(2, 1, 0), "door"),
            new CollisionMeshSegment(
                3, new Vector3(1, 0, 0), new Vector3(1, 2, 0), string.Empty, false, true,
                new Dictionary<string, string> { ["to"] = "north" }),
        ],
        points: [new CollisionMeshPoint(9, new Vector3(1, 1, 0), "spawn")]);

    private sealed class Rig : IDisposable
    {
        public Rig()
        {
            AssetCatalog.ClearInternal();
            AssetCatalog.AddInternal(new AssetInfo(MeshId) { Name = MeshName, FileName = "unit.collisionMesh", AssetType = "collisionmesh" });
            Harness = new WorldVideoHarness(null);
            Harness.Manager.RegisterAssetLoader(typeof(CollisionTriangleMesh), new MeshLoader());
        }

        public WorldVideoHarness Harness { get; }

        public World World => Harness.World;

        public void Dispose() => AssetCatalog.ClearInternal();

        public Entity AddMesh(string name = "Mesh", string collisionMesh = MeshName)
        {
            var entity = new Entity { Name = name };
            entity.AddComponent(new CollisionMeshComponent { CollisionMesh = collisionMesh });
            World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
            return entity;
        }

        private sealed class MeshLoader : IAssetLoader
        {
            public object LoadAsset(string fileName, AssetContentManager assetContentManager) => BuildMesh();

            public bool IsFileSupported(string fileName) => true;
        }
    }

    private sealed class CodeField : ICollisionField
    {
        public bool TrySampleGround(in Vector3 worldPosition, float maxDropDistance, out GroundSample sample)
        {
            sample = default;
            return false;
        }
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

    // ---- Installation ----

    [Fact]
    public void EnteringTheWorld_InstallsTheFieldAndLoadsTheSegmentsAndPoints()
    {
        using var rig = new Rig();

        var entity = rig.AddMesh();

        var component = entity.GetComponent<CollisionMeshComponent>()!;
        var field = Assert.IsType<TriangleMeshCollisionField>(rig.World.CollisionField);
        Assert.Same(field, component.Field);
        Assert.NotNull(component.Mesh);
        Assert.True(field.TrySampleGround(new Vector3(1.5f, 0.5f, 1f), 10f, out var sample));
        Assert.Equal(0, sample.TriangleId);

        var segments = rig.World.SegmentTriggers.Segments;
        Assert.Equal(2, segments.Count);
        Assert.Equal(3, segments[0].Id);
        Assert.False(segments[0].Active);
        Assert.True(segments[0].NoSlide);
        Assert.Equal("north", segments[0].Properties["to"]);
        Assert.Equal(5, segments[1].Id);
        Assert.True(segments[1].Active);
        Assert.Equal("door", segments[1].Kind);

        Assert.True(rig.World.SegmentTriggers.TryGetPoint(9, out var point));
        Assert.Equal(new Vector3(1f, 1f, 0f), point.Position);
        Assert.Equal("spawn", point.Kind);
    }

    [Fact]
    public void ClearEntities_RemovesTheFieldTheSegmentsAndThePoints()
    {
        using var rig = new Rig();
        rig.AddMesh();

        rig.World.ClearEntities();

        Assert.Null(rig.World.CollisionField);
        Assert.Empty(rig.World.SegmentTriggers.Segments);
        Assert.Empty(rig.World.SegmentTriggers.Points);
    }

    [Fact]
    public void Detach_RemovesWhatTheComponentInstalled_AndTheSameMeshCanEnterAgain()
    {
        using var rig = new Rig();
        var entity = rig.AddMesh();
        var component = entity.GetComponent<CollisionMeshComponent>()!;

        component.Detach();

        Assert.Null(rig.World.CollisionField);
        Assert.Null(component.Field);
        Assert.Empty(rig.World.SegmentTriggers.Segments);

        rig.AddMesh("Again");
        Assert.IsType<TriangleMeshCollisionField>(rig.World.CollisionField);
        Assert.Equal(2, rig.World.SegmentTriggers.Segments.Count);
    }

    [Fact]
    public void InitializingAgain_ReplacesItsOwnInstallation()
    {
        using var rig = new Rig();
        var entity = rig.AddMesh();
        var component = entity.GetComponent<CollisionMeshComponent>()!;
        var first = component.Field;

        component.InitializeWithWorld(rig.World);

        Assert.NotSame(first, component.Field);
        Assert.Same(component.Field, rig.World.CollisionField);
        Assert.Equal(2, rig.World.SegmentTriggers.Segments.Count);
    }

    [Fact]
    public void WorldClear_EmptiesTheSegmentTriggers_AndClearEntitiesLeavesThoseAddedByCode()
    {
        var world = new World();
        world.SegmentTriggers.Add(40, Vector3.Zero, Vector3.UnitX);
        world.SegmentTriggers.AddPoint(new CollisionMeshPoint(1, Vector3.Zero));

        world.ClearEntities();
        Assert.Single(world.SegmentTriggers.Segments);

        world.Clear();

        Assert.Empty(world.SegmentTriggers.Segments);
        Assert.Empty(world.SegmentTriggers.Points);
    }

    // ---- Life cycle (ADR-0257) ----

    [Fact]
    public void ADisabledEntity_NoLongerHasItsFieldSegmentsAndPoints_AndAReenabledOneHasThemAgain()
    {
        using var rig = new Rig();
        var entity = rig.AddMesh();
        var component = entity.GetComponent<CollisionMeshComponent>()!;

        entity.IsEnabled = false;

        Assert.Null(rig.World.CollisionField);
        Assert.Null(component.Field);
        Assert.Empty(rig.World.SegmentTriggers.Segments);
        Assert.Empty(rig.World.SegmentTriggers.Points);
        Assert.NotNull(component.Mesh);

        entity.IsEnabled = true;

        Assert.Same(component.Field, rig.World.CollisionField);
        Assert.NotNull(component.Field);
        Assert.Equal(2, rig.World.SegmentTriggers.Segments.Count);
        Assert.Single(rig.World.SegmentTriggers.Points);
    }

    [Fact]
    public void ASleepingEditWorld_NoLongerHasTheInstallation_AndWakingGivesItBack()
    {
        using var rig = new Rig();
        rig.AddMesh();

        EditorWorldSleepService.Sleep(rig.World);

        Assert.Null(rig.World.CollisionField);
        Assert.Empty(rig.World.SegmentTriggers.Segments);
        Assert.Empty(rig.World.SegmentTriggers.Points);

        EditorWorldSleepService.Wake(rig.World);

        Assert.IsType<TriangleMeshCollisionField>(rig.World.CollisionField);
        Assert.Equal(2, rig.World.SegmentTriggers.Segments.Count);
        Assert.Single(rig.World.SegmentTriggers.Points);
    }

    [Fact]
    public void ADisabledEntity_KeepsItsExtent_SoTheEditorStillFramesIt()
    {
        using var rig = new Rig();
        var entity = rig.AddMesh();
        var component = entity.GetComponent<CollisionMeshComponent>()!;

        entity.IsEnabled = false;

        Assert.True(component.TryGetRenderExtent(out _));
    }

    // ---- Refusals ----

    [Fact]
    public void ASecondComponent_IsRefused_AndTheFirstStaysInstalled()
    {
        using var rig = new Rig();
        var first = rig.AddMesh("First");
        var field = rig.World.CollisionField;

        var exception = Assert.Throws<InvalidOperationException>(() => rig.AddMesh("Second"));

        Assert.Contains("Second", exception.Message);
        Assert.Contains(MeshName, exception.Message);
        Assert.Same(field, rig.World.CollisionField);
        Assert.Equal(2, rig.World.SegmentTriggers.Segments.Count);

        first.GetComponent<CollisionMeshComponent>()!.Detach();
        Assert.Null(rig.World.CollisionField);
    }

    [Fact]
    public void AFieldSetByCodeBeforeTheEntry_IsRefused_AndStaysInPlaceAfterTheExit()
    {
        using var rig = new Rig();
        var codeField = new CodeField();
        rig.World.CollisionField = codeField;
        var entity = new Entity { Name = "Mesh" };
        var component = new CollisionMeshComponent { CollisionMesh = MeshName };
        entity.AddComponent(component);

        var exception = Assert.Throws<InvalidOperationException>(
            () => rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity));

        Assert.Contains("collision field", exception.Message);
        Assert.Same(codeField, rig.World.CollisionField);
        Assert.Empty(rig.World.SegmentTriggers.Segments);
        Assert.Null(component.Field);

        rig.World.ClearEntities();
        component.Detach();

        Assert.Same(codeField, rig.World.CollisionField);
    }

    [Fact]
    public void ASegmentIdAlreadyUsedInTheWorld_IsRefused_AndNothingIsInstalled()
    {
        using var rig = new Rig();
        rig.World.SegmentTriggers.Add(5, Vector3.Zero, Vector3.UnitX);

        var exception = Assert.Throws<InvalidOperationException>(() => rig.AddMesh());

        Assert.Contains("segment 5", exception.Message);
        Assert.Null(rig.World.CollisionField);
        Assert.Single(rig.World.SegmentTriggers.Segments);
        Assert.Empty(rig.World.SegmentTriggers.Points);
    }

    [Fact]
    public void AMissingOrWrongAsset_IsReportedWithItsContext()
    {
        using var rig = new Rig();
        AssetCatalog.AddInternal(new AssetInfo { Name = "a-video", FileName = "a.mdecvideo", AssetType = "mdecvideo" });

        var unknown = Assert.Throws<InvalidDataException>(() => rig.AddMesh("Lost", "nowhere"));
        var wrongType = Assert.Throws<InvalidDataException>(() => rig.AddMesh("Wrong", "a-video"));
        var unnamed = Assert.Throws<InvalidDataException>(() => rig.AddMesh("Unnamed", string.Empty));

        Assert.Contains("Lost", unknown.Message);
        Assert.Contains("nowhere", unknown.Message);
        Assert.Contains("not a collision mesh", wrongType.Message);
        Assert.Contains("no collision mesh is named", unnamed.Message);
        Assert.Null(rig.World.CollisionField);
    }

    [Fact]
    public void ASegmentThatCodeMovedStillLeavesWithTheMesh_AndOneThatCodeReplacedStays()
    {
        using var rig = new Rig();
        rig.AddMesh();
        rig.World.SegmentTriggers.Move(5, new Vector3(0, 0.5f, 0), new Vector3(2, 0.5f, 0));
        rig.World.SegmentTriggers.Remove(3);
        rig.World.SegmentTriggers.Add(3, Vector3.Zero, Vector3.UnitY, "replaced");

        rig.World.ClearEntities();

        Assert.Single(rig.World.SegmentTriggers.Segments);
        Assert.Equal("replaced", rig.World.SegmentTriggers.Segments[0].Kind);
    }

    // ---- Data ----

    [Fact]
    public void SaveThenLoad_RoundTripsTheCollisionMesh_AndCloneKeepsIt()
    {
        var entity = new Entity { Name = "Mesh" };
        entity.AddComponent(new CollisionMeshComponent { CollisionMesh = "field-collision-mesh" });
        var node = new JObject();
        CasaEngine.EditorServices.EditorEntityJsonSerializer.SaveEntity(entity, node);

        var loaded = new Entity();
        loaded.Load(node);

        Assert.Equal("CollisionMeshComponent", node["components"]![0]!["type"]!.Value<string>());
        Assert.Equal("field-collision-mesh", node["components"]![0]!["collision_mesh"]!.Value<string>());
        var component = Assert.IsType<CollisionMeshComponent>(loaded.GetComponent<CollisionMeshComponent>());
        Assert.Equal("field-collision-mesh", component.CollisionMesh);
        var clone = component.Clone();
        Assert.Equal("field-collision-mesh", clone.CollisionMesh);
        Assert.NotSame(component, clone);
    }

    // ---- Debug draw ----

    [Fact]
    public void DrawCollisionField_DrawsTheEdgesOnceTheWallsTheLocksAndTheSegments()
    {
        using var rig = new Rig();
        rig.AddMesh();
        var field = (TriangleMeshCollisionField)rig.World.CollisionField;
        var drawer = new RecordingDrawer();

        PhysicsDebugViewRendererComponent.DrawCollisionField(rig.World, drawer);

        //  The diagonal once, four walls, two segments.
        Assert.Equal(1 + 4 + 2, drawer.Lines.Count);
        Assert.Equal(1, drawer.Lines.Count(line => line.Color == TriangleMeshCollisionField.EnterableEdgeColor));
        Assert.Equal(4, drawer.Lines.Count(line => line.Color == TriangleMeshCollisionField.BlockingEdgeColor));

        field.Locator.SetEntryLocked(1, true);
        drawer.Lines.Clear();
        PhysicsDebugViewRendererComponent.DrawCollisionField(rig.World, drawer);

        Assert.Equal(1 + 4 + 2 + 3, drawer.Lines.Count);
        Assert.Equal(3, drawer.Lines.Count(line => line.Color == TriangleMeshCollisionField.LockedEntryColor));
    }

    [Fact]
    public void DrawCollisionField_DoesNothingWithoutAWorld_AndDrawsOnlyTheSegmentsWithoutATriangleField()
    {
        var drawer = new RecordingDrawer();
        PhysicsDebugViewRendererComponent.DrawCollisionField(null, drawer);
        Assert.Empty(drawer.Lines);

        var world = new World();
        world.SegmentTriggers.Add(1, Vector3.Zero, Vector3.UnitX);
        PhysicsDebugViewRendererComponent.DrawCollisionField(world, drawer);
        Assert.Single(drawer.Lines);
    }

    // ---- Segment trigger system ----

    [Fact]
    public void TheSystem_KeepsTheSegmentsOrderedById_AndEditsThem()
    {
        var system = new SegmentTriggerSystem();
        system.Add(7, Vector3.Zero, Vector3.UnitX);
        system.Add(2, Vector3.Zero, Vector3.UnitY, "b", active: false, noSlide: true);
        system.Add(5, Vector3.Zero, Vector3.UnitZ);

        Assert.Equal(new[] { 2, 5, 7 }, system.Segments.Select(segment => segment.Id).ToArray());
        Assert.True(system.TryGetSegment(2, out var segment));
        Assert.False(segment.Active);
        Assert.True(segment.NoSlide);

        system.SetActive(2, true);
        system.SetNoSlide(2, false);
        system.Move(2, Vector3.One, Vector3.One * 2f);

        Assert.True(segment.Active);
        Assert.False(segment.NoSlide);
        Assert.Equal(Vector3.One, segment.Start);
        Assert.Equal(Vector3.One * 2f, segment.End);

        Assert.True(system.Remove(5));
        Assert.False(system.Remove(5));
        Assert.Equal(new[] { 2, 7 }, system.Segments.Select(item => item.Id).ToArray());
    }

    [Fact]
    public void TheSystem_RefusesInvalidArguments()
    {
        var system = new SegmentTriggerSystem();
        system.Add(1, Vector3.Zero, Vector3.UnitX);

        Assert.Throws<ArgumentOutOfRangeException>(() => system.Add(-1, Vector3.Zero, Vector3.UnitX));
        Assert.Throws<ArgumentException>(() => system.Add(1, Vector3.Zero, Vector3.UnitY));
        Assert.Throws<ArgumentException>(() => system.Add(2, Vector3.One, Vector3.One));
        Assert.Throws<ArgumentException>(() => system.Move(1, Vector3.One, Vector3.One));
        Assert.Throws<ArgumentException>(() => system.Move(8, Vector3.Zero, Vector3.UnitX));
        Assert.Throws<ArgumentException>(() => system.SetActive(8, true));
        Assert.Throws<ArgumentException>(() => system.SetNoSlide(8, true));
    }
}
