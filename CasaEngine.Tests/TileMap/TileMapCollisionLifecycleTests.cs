using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Tests.Physics;
using Xunit;

namespace CasaEngine.Tests.TileMap;

/// <summary>
/// ADR-0257 for the tile map: its collision objects are built by <c>OnEnable</c> from the map data as it is then and removed
/// by <c>OnDisable</c>, so a disabled map, or a map under a disabled parent, has none, and the count comes back when it is
/// enabled again (task B5, group G2). The map is the one of RPGDemo (<see cref="TileMapBreakableTileTests"/>), in a real
/// physics world and without a GPU; its graphic chunks are not concerned.
/// </summary>
public class TileMapCollisionLifecycleTests
{
    private static Entity OwnerOf(TileMapBreakableTileTests.TileMapFixture fixture) => fixture.Component.Owner!;

    // ADR-0448: no body while the scale of the map is zero on an axis.
    [Theory]
    [InlineData(0f, 1f, 1f)]
    [InlineData(1f, 0f, 1f)]
    [InlineData(1f, 1f, 0f)]
    public void AMapOfNoSize_HasNoCollisionObjectUntilItHasASize(float x, float y, float z)
    {
        var reference = TileMapBreakableTileTests.BuildTileMapFixture().PhysicsWorld.CollisionObjectCount;
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture(
            place: map => map.LocalScale = new Microsoft.Xna.Framework.Vector3(x, y, z));

        fixture.Component.Update(0f);

        Assert.Equal(0, fixture.PhysicsWorld.CollisionObjectCount);
        Assert.True(fixture.Component.ShouldUpdateWhenConditional(OwnerOf(fixture)));

        fixture.Component.LocalScale = Microsoft.Xna.Framework.Vector3.One;
        fixture.Component.Update(0f);
        fixture.Component.Update(0f);

        Assert.Equal(reference, fixture.PhysicsWorld.CollisionObjectCount);
    }

    [Fact]
    public void AnEnabledMap_HasCollisionObjects()
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture();

        Assert.True(fixture.PhysicsWorld.CollisionObjectCount > 0);
    }

    [Fact]
    public void AMapThatEntersDisabled_HasNoCollisionObject_AndEnablingItBuildsTheSameCount()
    {
        var reference = TileMapBreakableTileTests.BuildTileMapFixture().PhysicsWorld.CollisionObjectCount;
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture(enabled: false);

        Assert.Equal(0, fixture.PhysicsWorld.CollisionObjectCount);

        OwnerOf(fixture).IsEnabled = true;

        Assert.Equal(reference, fixture.PhysicsWorld.CollisionObjectCount);
    }

    [Fact]
    public void DisablingTheMap_RemovesEveryCollisionObject_AndEnablingItBringsTheCountBack()
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture();
        var count = fixture.PhysicsWorld.CollisionObjectCount;

        for (var round = 0; round < 2; round++)
        {
            OwnerOf(fixture).IsEnabled = false;
            Assert.Equal(0, fixture.PhysicsWorld.CollisionObjectCount);

            OwnerOf(fixture).IsEnabled = true;
            Assert.Equal(count, fixture.PhysicsWorld.CollisionObjectCount);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void DisablingAnAncestor_RemovesEveryCollisionObject_AndEnablingItBringsTheCountBack(int levels)
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture();
        var count = fixture.PhysicsWorld.CollisionObjectCount;
        var top = OwnerOf(fixture);
        for (var level = 0; level < levels; level++)
        {
            var parent = new Entity { Name = $"ancestor{level}" };
            parent.AddChild(top);
            top = parent;
        }

        top.IsEnabled = false;

        Assert.True(OwnerOf(fixture).IsEnabled);
        Assert.Equal(0, fixture.PhysicsWorld.CollisionObjectCount);

        top.IsEnabled = true;

        Assert.Equal(count, fixture.PhysicsWorld.CollisionObjectCount);
    }

    [Fact]
    public void ReEnablingAMapWhoseParentIsStillDisabled_BuildsNothing()
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture();
        var count = fixture.PhysicsWorld.CollisionObjectCount;
        var parent = new Entity { Name = "parent" };
        parent.AddChild(OwnerOf(fixture));

        OwnerOf(fixture).IsEnabled = false;
        parent.IsEnabled = false;
        OwnerOf(fixture).IsEnabled = true;

        Assert.Equal(0, fixture.PhysicsWorld.CollisionObjectCount);

        parent.IsEnabled = true;

        Assert.Equal(count, fixture.PhysicsWorld.CollisionObjectCount);
    }

    [Fact]
    public void TheExitOfTheEntity_RemovesEveryCollisionObject()
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture();
        var entity = OwnerOf(fixture);
        Assert.True(fixture.PhysicsWorld.CollisionObjectCount > 0);

        ManualEntityEntry.Leave(entity);

        Assert.Equal(0, fixture.PhysicsWorld.CollisionObjectCount);
    }

    [Fact]
    public void TheDestructionOfTheEntity_RemovesEveryCollisionObject()
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture();
        Assert.True(fixture.PhysicsWorld.CollisionObjectCount > 0);

        OwnerOf(fixture).Destroy();

        Assert.Equal(0, fixture.PhysicsWorld.CollisionObjectCount);
    }

    [Fact]
    public void ADetachWithoutAnExit_RemovesEveryCollisionObject()
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture();
        Assert.True(fixture.PhysicsWorld.CollisionObjectCount > 0);

        fixture.Component.Detach();

        Assert.Equal(0, fixture.PhysicsWorld.CollisionObjectCount);
    }

    [Fact]
    public void ATileRemovedWhileTheMapIsDisabled_IsFinalWhenTheMapIsEnabled()
    {
        // The collision objects are built from the data as it is when the map becomes active (Alundra's world proxy edits a
        // map after its entry, RPGDemo's breakable grass edits it while it plays): the same edit gives the same count whether
        // it is made before or after the activation.
        var edited = TileMapBreakableTileTests.BuildTileMapFixture();
        var firstGrass = TileMapBreakableTileTests.FirstGrassTileIndex(edited);
        var x = firstGrass % edited.Width;
        var y = firstGrass / edited.Width;
        edited.Component.RemoveTile(TileMapBreakableTileTests.GrassLayerIndex, x, y);
        var countWhenEditedActive = edited.PhysicsWorld.CollisionObjectCount;

        var disabled = TileMapBreakableTileTests.BuildTileMapFixture(enabled: false);
        disabled.Component.RemoveTile(TileMapBreakableTileTests.GrassLayerIndex, x, y);
        Assert.Equal(0, disabled.PhysicsWorld.CollisionObjectCount);

        OwnerOf(disabled).IsEnabled = true;

        Assert.True(countWhenEditedActive > 0);
        Assert.Equal(countWhenEditedActive, disabled.PhysicsWorld.CollisionObjectCount);
    }

    [Fact]
    public void ARemovedTileOfAnActiveMap_StillRebuildsItsCollisionChunk()
    {
        var fixture = TileMapBreakableTileTests.BuildTileMapFixture();
        var firstGrass = TileMapBreakableTileTests.FirstGrassTileIndex(fixture);

        fixture.Component.RemoveTile(TileMapBreakableTileTests.GrassLayerIndex, firstGrass % fixture.Width, firstGrass / fixture.Width);

        // An enabled map behaves as before: the edit is applied at once to the simulation (no stale body of the removed tile).
        Assert.NotEqual(0, fixture.PhysicsWorld.CollisionObjectCount);
    }
}
