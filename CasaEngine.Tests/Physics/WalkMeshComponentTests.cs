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
/// The walk mesh component (ADR-0164) and the segment triggers of a world: installation in the world, removal when the entity
/// leaves or the world is cleared, the refusals that replace nothing, the debug draw. Runs in
/// <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class WalkMeshComponentTests
{
    private const string MeshName = "unit-walk-mesh";

    private static readonly Guid MeshId = Guid.Parse("d7000000-0000-4000-8000-000000000001");

    //  Square of side 2 split along its diagonal (two triangles, ids 10 and 11). Segment 5 is active, segment 3 is inactive
    //  and does not slide, point 9 is a named position.
    private const string MeshJson =
        "{\"up_axis\":\"z\",\"vertices\":[[0,0,0],[2,0,0],[2,2,0],[0,2,0]]," +
        "\"triangles\":[{\"indices\":[0,1,2],\"neighbors\":[-1,-1,1],\"id\":10},{\"indices\":[0,2,3],\"neighbors\":[0,-1,-1],\"id\":11}]," +
        "\"segments\":[" +
        "{\"id\":5,\"start\":[0,1,0],\"end\":[2,1,0],\"kind\":\"door\"}," +
        "{\"id\":3,\"start\":[1,0,0],\"end\":[1,2,0],\"active\":false,\"no_slide\":true,\"properties\":{\"to\":\"north\"}}]," +
        "\"points\":[{\"id\":9,\"position\":[1,1,0],\"kind\":\"spawn\"}]}";

    private sealed class Rig : IDisposable
    {
        public Rig(string meshJson = MeshJson)
        {
            AssetCatalog.ClearInternal();
            AssetCatalog.AddInternal(new AssetInfo(MeshId) { Name = MeshName, FileName = "unit.walkmesh", AssetType = "walkmesh" });
            Harness = new WorldVideoHarness(null);
            Harness.Manager.RegisterAssetLoader(typeof(WalkMeshAsset), new MeshLoader(meshJson));
        }

        public WorldVideoHarness Harness { get; }

        public World World => Harness.World;

        public void Dispose() => AssetCatalog.ClearInternal();

        public Entity AddMesh(string name = "Mesh", string walkMesh = MeshName)
        {
            var entity = new Entity { Name = name };
            entity.AddComponent(new WalkMeshComponent { WalkMesh = walkMesh });
            World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
            return entity;
        }

        private sealed class MeshLoader : IAssetLoader
        {
            private readonly string _json;

            public MeshLoader(string json) => _json = json;

            public object LoadAsset(string fileName, AssetContentManager assetContentManager) => WalkMeshAsset.Parse(_json, fileName);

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

        var component = entity.GetComponent<WalkMeshComponent>()!;
        var field = Assert.IsType<WalkMeshCollisionField>(rig.World.CollisionField);
        Assert.Same(field, component.Field);
        Assert.NotNull(component.Asset);
        Assert.True(field.TrySampleGround(new Vector3(1.5f, 0.5f, 1f), 10f, out var sample));
        Assert.Equal(10, sample.TriangleId);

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
        var component = entity.GetComponent<WalkMeshComponent>()!;

        component.Detach();

        Assert.Null(rig.World.CollisionField);
        Assert.Null(component.Field);
        Assert.Empty(rig.World.SegmentTriggers.Segments);

        rig.AddMesh("Again");
        Assert.IsType<WalkMeshCollisionField>(rig.World.CollisionField);
        Assert.Equal(2, rig.World.SegmentTriggers.Segments.Count);
    }

    [Fact]
    public void InitializingAgain_ReplacesItsOwnInstallation()
    {
        using var rig = new Rig();
        var entity = rig.AddMesh();
        var component = entity.GetComponent<WalkMeshComponent>()!;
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
        world.SegmentTriggers.AddPoint(new WalkMeshPoint(1, Vector3.Zero, string.Empty, new Dictionary<string, string>()));

        world.ClearEntities();
        Assert.Single(world.SegmentTriggers.Segments);

        world.Clear();

        Assert.Empty(world.SegmentTriggers.Segments);
        Assert.Empty(world.SegmentTriggers.Points);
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

        first.GetComponent<WalkMeshComponent>()!.Detach();
        Assert.Null(rig.World.CollisionField);
    }

    [Fact]
    public void AFieldSetByCodeBeforeTheEntry_IsRefused_AndStaysInPlaceAfterTheExit()
    {
        using var rig = new Rig();
        var codeField = new CodeField();
        rig.World.CollisionField = codeField;
        var entity = new Entity { Name = "Mesh" };
        var component = new WalkMeshComponent { WalkMesh = MeshName };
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
        Assert.Contains("not a walk mesh", wrongType.Message);
        Assert.Contains("no walk mesh is named", unnamed.Message);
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
    public void SaveThenLoad_RoundTripsTheWalkMesh_AndCloneKeepsIt()
    {
        var entity = new Entity { Name = "Mesh" };
        entity.AddComponent(new WalkMeshComponent { WalkMesh = "field-walk-mesh" });
        var node = new JObject();
        CasaEngine.EditorServices.EditorEntityJsonSerializer.SaveEntity(entity, node);

        var loaded = new Entity();
        loaded.Load(node);

        var component = Assert.IsType<WalkMeshComponent>(loaded.GetComponent<WalkMeshComponent>());
        Assert.Equal("field-walk-mesh", component.WalkMesh);
        var clone = component.Clone();
        Assert.Equal("field-walk-mesh", clone.WalkMesh);
        Assert.NotSame(component, clone);
    }

    // ---- Debug draw ----

    [Fact]
    public void DrawWalkMesh_DrawsTheEdgesOnceTheWallsTheLocksAndTheSegments()
    {
        using var rig = new Rig();
        rig.AddMesh();
        var field = (WalkMeshCollisionField)rig.World.CollisionField;
        var drawer = new RecordingDrawer();

        PhysicsDebugViewRendererComponent.DrawWalkMesh(rig.World, drawer);

        //  The diagonal once, four walls, two segments.
        Assert.Equal(1 + 4 + 2, drawer.Lines.Count);
        Assert.Equal(1, drawer.Lines.Count(line => line.Color == new Color(60, 170, 60)));
        Assert.Equal(4, drawer.Lines.Count(line => line.Color == new Color(230, 50, 50)));

        field.Locator.SetEntryLocked(11, true);
        drawer.Lines.Clear();
        PhysicsDebugViewRendererComponent.DrawWalkMesh(rig.World, drawer);

        Assert.Equal(1 + 4 + 2 + 3, drawer.Lines.Count);
        Assert.Equal(3, drawer.Lines.Count(line => line.Color == new Color(240, 220, 40)));
    }

    [Fact]
    public void DrawWalkMesh_DoesNothingWithoutAWorld_AndDrawsOnlyTheSegmentsWithoutAWalkMesh()
    {
        var drawer = new RecordingDrawer();
        PhysicsDebugViewRendererComponent.DrawWalkMesh(null, drawer);
        Assert.Empty(drawer.Lines);

        var world = new World();
        world.SegmentTriggers.Add(1, Vector3.Zero, Vector3.UnitX);
        PhysicsDebugViewRendererComponent.DrawWalkMesh(world, drawer);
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
