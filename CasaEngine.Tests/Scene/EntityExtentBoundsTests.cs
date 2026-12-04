using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using CasaEngine.Tests.Physics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The bounds of an entity count the extent of its collision mesh, in render space, and an entity that draws nothing takes that
/// extent alone (ADR-0274). An entity with nothing of the kind keeps a small box centered on its own position. Runs in
/// <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EntityExtentBoundsTests
{
    private const string MeshName = "extent-collision-mesh";

    private static readonly Guid MeshId = Guid.Parse("d7000000-0000-4000-8000-000000000171");

    //  Two triangles far from the origin: x from 100 to 104, y from 200 to 206, z from 5 to 9.
    private static CollisionTriangleMesh BuildMesh() => TriangleMeshTestData.BuildZUp(
        [new(100, 200, 5), new(104, 200, 5), new(104, 206, 5), new(100, 206, 9)],
        TriangleMeshTestData.SquareTriangles);

    private static readonly Vector3 ExtentMin = new(100f, 200f, 5f);
    private static readonly Vector3 ExtentMax = new(104f, 206f, 9f);

    private sealed class Rig : IDisposable
    {
        public Rig(string policyName = SimulationSpacePolicyNames.Identity3dZUp)
        {
            AssetCatalog.ClearInternal();
            AssetCatalog.AddInternal(new AssetInfo(MeshId) { Name = MeshName, FileName = "extent.collisionMesh", AssetType = "collisionmesh" });
            Harness = new WorldVideoHarness(null);
            Harness.Manager.RegisterAssetLoader(typeof(CollisionTriangleMesh), new MeshLoader());
            World.SpacePolicyName = policyName;
        }

        public WorldVideoHarness Harness { get; }

        public World World => Harness.World;

        public void Dispose() => AssetCatalog.ClearInternal();

        public Entity Add(SceneComponent root, bool withCollisionMesh = true)
        {
            var entity = new Entity { Name = "Entity", RootComponent = root };
            if (withCollisionMesh)
            {
                entity.AddComponent(new CollisionMeshComponent { CollisionMesh = MeshName });
            }

            World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
            return entity;
        }

        private sealed class MeshLoader : IAssetLoader
        {
            public object LoadAsset(string fileName, AssetContentManager assetContentManager) => BuildMesh();

            public bool IsFileSupported(string fileName) => true;
        }
    }

    private static void AssertBox(Vector3 expectedMin, Vector3 expectedMax, BoundingBox actual)
    {
        Assert.Equal(expectedMin, actual.Min);
        Assert.Equal(expectedMax, actual.Max);
    }

    // ---- The extent, by policy ----

    [Theory]
    [InlineData(SimulationSpacePolicyNames.Identity3dZUp)]
    [InlineData(SimulationSpacePolicyNames.Identity3d)]
    public void ACollisionMesh_GivesItsEntityTheBoxOfItsVertices_WhenTheRenderSpaceIsTheSimulationSpace(string policyName)
    {
        using var rig = new Rig(policyName);

        var entity = rig.Add(new TransformComponent());

        AssertBox(ExtentMin, ExtentMax, entity.GetBoundingBox());
    }

    [Fact]
    public void ACollisionMesh_GoesThroughTheRenderPositionOfTheSpacePolicy()
    {
        using var rig = new Rig(SimulationSpacePolicyNames.TopDownElevation);

        var entity = rig.Add(new TransformComponent());

        //  Render position of (x, y, z): (x, -(y - z), 0). y - z goes from 200 - 9 to 206 - 5.
        AssertBox(new Vector3(100f, -201f, 0f), new Vector3(104f, -191f, 0f), entity.GetBoundingBox());
    }

    [Fact]
    public void TheExtent_IsKeptByTheComponent_AndIsAbsentWhenItIsNotInstalled()
    {
        using var rig = new Rig();
        var component = new CollisionMeshComponent { CollisionMesh = MeshName };

        Assert.False(component.TryGetRenderExtent(out _));

        var entity = rig.Add(new TransformComponent(), withCollisionMesh: false);
        entity.AddComponent(component);
        component.InitializeWithWorld(rig.World);

        Assert.True(component.TryGetRenderExtent(out var extent));
        AssertBox(ExtentMin, ExtentMax, extent);

        component.Dispose();

        Assert.False(component.TryGetRenderExtent(out _));
    }

    // ---- Entities that draw nothing take the extent alone ----

    [Fact]
    public void AnEntityThatDrawsNothing_TakesTheExtentAlone_NotTheCubeOfItsRoot()
    {
        using var rig = new Rig();

        var entity = rig.Add(new TransformComponent { LocalPosition = new Vector3(10f, 20f, 30f) });

        AssertBox(ExtentMin, ExtentMax, entity.GetBoundingBox());
    }

    [Fact]
    public void AnEntityWithoutARoot_TakesTheExtentAlone()
    {
        using var rig = new Rig();

        var entity = rig.Add(null);

        AssertBox(ExtentMin, ExtentMax, entity.GetBoundingBox());
    }

    [Fact]
    public void AnEntityWhoseRootIsALight_TakesTheExtentAlone()
    {
        using var rig = new Rig();

        var entity = rig.Add(new LightComponent { LocalPosition = new Vector3(-50f, 0f, 0f) });

        AssertBox(ExtentMin, ExtentMax, entity.GetBoundingBox());
    }

    [Fact]
    public void AnEntityWhoseRootDraws_HasTheUnionOfItsBoxAndTheExtent()
    {
        using var rig = new Rig();
        var root = new DrawingComponent { LocalPosition = new Vector3(10f, 20f, 30f) };

        var entity = rig.Add(root);

        var expected = root.BoundingBox;
        expected.ExpandBy(new BoundingBox(ExtentMin, ExtentMax));
        AssertBox(expected.Min, expected.Max, entity.GetBoundingBox());
        Assert.True(entity.GetBoundingBox().Contains(new BoundingBox(ExtentMin, ExtentMax)) == ContainmentType.Contains);
    }

    [Fact]
    public void AnEntityWhoseChildDraws_HasTheUnionOfItsChildAndTheExtent()
    {
        using var rig = new Rig();
        var root = new TransformComponent();
        var child = new DrawingComponent { LocalPosition = new Vector3(-80f, 0f, 0f) };
        root.AddChildComponent(child);

        var entity = rig.Add(root);

        var bounds = entity.GetBoundingBox();
        Assert.Equal(ContainmentType.Contains, bounds.Contains(child.BoundingBox));
        Assert.Equal(ContainmentType.Contains, bounds.Contains(new BoundingBox(ExtentMin, ExtentMax)));
    }

    // ---- Removal, dirty mark, index ----

    [Fact]
    public void RemovingTheCollisionMesh_GivesBackTheCubeOfTheRoot()
    {
        using var rig = new Rig();
        var root = new TransformComponent { LocalPosition = new Vector3(10f, 20f, 30f) };
        var entity = rig.Add(root);
        entity.ClearBoundingBoxDirty();

        entity.GetComponent<CollisionMeshComponent>()!.Dispose();

        Assert.True(root.IsBoundingBoxDirty);
        AssertBox(new Vector3(9.5f, 19.5f, 29.5f), new Vector3(10.5f, 20.5f, 30.5f), entity.GetBoundingBox());
    }

    [Fact]
    public void InstallingTheCollisionMesh_MarksTheRootToBeComputedAgain()
    {
        using var rig = new Rig();
        var root = new TransformComponent();
        var entity = rig.Add(root, withCollisionMesh: false);
        entity.ClearBoundingBoxDirty();
        Assert.False(root.IsBoundingBoxDirty);

        var component = new CollisionMeshComponent { CollisionMesh = MeshName };
        entity.AddComponent(component);
        component.InitializeWithWorld(rig.World);

        Assert.True(root.IsBoundingBoxDirty);
    }

    [Fact]
    public void TheSpatialIndex_FindsTheEntityWhereItsCollisionMeshIs()
    {
        using var rig = new Rig();
        var entity = rig.Add(new TransformComponent());
        var found = new List<Entity>();

        rig.World.QueryEntities(new BoundingBox(new Vector3(101f, 201f, 5f), new Vector3(103f, 205f, 8f)), found);
        Assert.Contains(entity, found);

        found.Clear();
        rig.World.QueryEntities(new BoundingBox(new Vector3(-1f, -1f, -1f), new Vector3(1f, 1f, 1f)), found);
        Assert.DoesNotContain(entity, found);
    }

    // ---- Entities with no collision mesh: a small box centered on the position of the element ----

    [Fact]
    public void ALight_HasACubeOfOneCenteredOnItsPosition()
    {
        var position = new Vector3(10f, 20f, 30f);
        var entity = new Entity { RootComponent = new LightComponent { LocalPosition = position } };

        var bounds = entity.GetBoundingBox();

        AssertBox(position - new Vector3(0.5f), position + new Vector3(0.5f), bounds);
    }

    [Fact]
    public void ALightThatIsAnEntityComponent_HasACubeOfOneCenteredOnItsPosition_NotStretchedToTheOrigin()
    {
        var position = new Vector3(10f, 20f, 30f);
        var entity = new Entity();
        entity.AddComponent(new LightComponent { LocalPosition = position });

        var bounds = entity.GetBoundingBox();

        AssertBox(position - new Vector3(0.5f), position + new Vector3(0.5f), bounds);
    }

    [Fact]
    public void AnEntityWithNothingToDraw_HasACubeOfOneCenteredOnItsPosition()
    {
        var position = new Vector3(-7f, 3f, 12f);
        var entity = new Entity { RootComponent = new TransformComponent { LocalPosition = position } };

        AssertBox(position - new Vector3(0.5f), position + new Vector3(0.5f), entity.GetBoundingBox());
    }

    [Fact]
    public void AnEntityWithNoComponentAtAll_HasAnEmptyBoxAtTheOrigin()
    {
        var entity = new Entity();

        AssertBox(Vector3.Zero, Vector3.Zero, entity.GetBoundingBox());
    }

    // ---- Cost ----

    [Fact]
    public void TheBounds_AllocateNothing_OnceTheCollisionMeshIsInstalled()
    {
        using var rig = new Rig();
        var entity = rig.Add(new TransformComponent());
        entity.GetBoundingBox();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            entity.GetBoundingBox();
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0L, allocated);
    }

    //  A scene component that draws: like every other component of its kind, it does not say it draws nothing.
    private sealed class DrawingComponent : SceneComponent
    {
        public DrawingComponent()
        {
        }

        private DrawingComponent(DrawingComponent other) : base(other)
        {
        }

        public override DrawingComponent Clone() => new(this);
    }
}
