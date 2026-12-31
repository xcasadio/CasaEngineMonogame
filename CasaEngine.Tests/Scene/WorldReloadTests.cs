using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>A world reloaded in the same object keeps no asset id of the previous file.</summary>
public class WorldReloadTests
{
    [Fact]
    public void AFileWithoutGameModes_LeavesNoneOfThePreviousOne()
    {
        var world = new World();
        world.Load(Node(new JObject
        {
            ["player_startup_settings_asset_id"] = Guid.NewGuid(),
            ["gameplay_mode_asset_id"] = Guid.NewGuid(),
        }));

        world.Load(Node(new JObject()));

        Assert.Equal(Guid.Empty, world.PlayerStartupSettingsAssetId);
        Assert.Equal(Guid.Empty, world.GameplayModeAssetId);
    }

    [Fact]
    public void TheOldPlayerStartupKey_IsNotKeptEither()
    {
        var world = new World();
        world.Load(Node(new JObject { ["game_mode_asset_id"] = Guid.NewGuid() }));

        world.Load(Node(new JObject()));

        Assert.Equal(Guid.Empty, world.PlayerStartupSettingsAssetId);
    }

    private static JObject Node(JObject settings)
    {
        var node = new JObject
        {
            ["id"] = Guid.NewGuid(),
            ["name"] = "world",
            ["entity_references"] = new JArray(),
        };
        node.Merge(settings);
        return node;
    }
}
