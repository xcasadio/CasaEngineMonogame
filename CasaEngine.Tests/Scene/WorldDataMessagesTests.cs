using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Scene;
using World = CasaEngine.Framework.Scene.World.World;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>A world file at fault: each missing key is named with its object, and refused only when nothing can stand for it (ADR-0500).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class WorldDataMessagesTests : IDisposable
{
    private readonly WarningCapture _warnings = WarningCapture.Start();

    public void Dispose() => _warnings.Dispose();

    private static string UniqueName() => "data " + Guid.NewGuid().ToString("N");

    private static JObject Named(string name) => new()
    {
        ["id"] = Guid.NewGuid().ToString(),
        ["name"] = name
    };

    private static JObject Transform() => new()
    {
        ["position"] = new JObject { ["x"] = 0, ["y"] = 0, ["z"] = 0 },
        ["scale"] = new JObject { ["x"] = 1, ["y"] = 1, ["z"] = 1 },
        ["rotation"] = new JObject { ["x"] = 0, ["y"] = 0, ["z"] = 0, ["w"] = 1 }
    };

    private static JObject ValidEntity(string name)
    {
        var entity = Named(name);
        entity["script_class_name"] = null;
        entity["root_component"] = "null";
        entity["components"] = new JArray();
        return entity;
    }

    private static JObject WorldWith(string name, params JObject[] references)
    {
        var world = Named(name);
        world["entity_references"] = new JArray(references);
        world["script_class_name"] = null;
        return world;
    }

    [Fact]
    public void ValidWorld_WarnsNothing()
    {
        string name = UniqueName();
        var reference = new JObject { ["asset_id"] = Guid.Empty.ToString(), ["entity"] = ValidEntity(name) };

        var world = new World();
        world.Load(WorldWith(name, reference));
        var entity = new Entity();
        entity.Load(ValidEntity(name));

        Assert.Empty(_warnings.Containing(name));
    }

    [Theory]
    [InlineData("script_class_name")]
    [InlineData("entity_references")]
    public void World_AMissingKey_WarnsAndLoads(string key)
    {
        string name = UniqueName();
        var data = WorldWith(name);
        data.Remove(key);

        new World().Load(data);

        string warning = Assert.Single(_warnings.Containing(name));
        Assert.Contains($"'{key}'", warning);
    }

    [Fact]
    public void World_AListOfAnotherShape_IsRefused()
    {
        var data = WorldWith(UniqueName());
        data["entity_references"] = new JObject();

        var exception = Assert.Throws<InvalidDataException>(() => new World().Load(data));

        Assert.Contains("'entity_references'", exception.Message);
    }

    [Theory]
    [InlineData("script_class_name")]
    [InlineData("root_component")]
    [InlineData("components")]
    public void Entity_AMissingKey_WarnsWithTheEntityAndTheKey(string key)
    {
        string name = UniqueName();
        var data = ValidEntity(name);
        data.Remove(key);

        new Entity().Load(data);

        string warning = Assert.Single(_warnings.Containing(name));
        Assert.Contains($"'{key}'", warning);
    }

    [Theory]
    [InlineData("local_transform")]
    [InlineData("children_component")]
    public void Component_AMissingKey_WarnsWithTheEntityAndTheKey(string key)
    {
        string name = UniqueName();
        var component = Named("Root");
        component["type"] = nameof(TransformComponent);
        component["local_transform"] = Transform();
        component["children_component"] = new JArray();
        component.Remove(key);
        var data = ValidEntity(name);
        data["root_component"] = component;

        var entity = new Entity();
        entity.Load(data);

        Assert.NotNull(entity.RootComponent);
        string warning = Assert.Single(_warnings.Containing(name));
        Assert.Contains($"'{key}'", warning);
    }

    [Theory]
    [InlineData("asset_id", null)]
    [InlineData("asset_id", "not an id")]
    public void EntityReference_WithoutAssetId_IsRefusedWithTheKey(string key, string value)
    {
        var data = new JObject { ["name"] = UniqueName() };
        if (value != null)
        {
            data[key] = value;
        }

        var exception = Assert.Throws<InvalidDataException>(() => new EntityReference().Load(data));

        Assert.Contains($"'{key}'", exception.Message);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("initial_local_transform")]
    public void EntityReference_AMissingKey_WarnsWithTheAssetAndTheKey(string key)
    {
        Guid assetId = Guid.NewGuid();
        var data = new JObject
        {
            ["asset_id"] = assetId.ToString(),
            ["name"] = "guard",
            ["initial_local_transform"] = Transform()
        };
        data.Remove(key);

        new EntityReference().Load(data);

        string warning = Assert.Single(_warnings.Containing(assetId.ToString()));
        Assert.Contains($"'{key}'", warning);
    }

    [Theory]
    [InlineData("default_pawn_asset_id")]
    [InlineData("player_controller_class")]
    [InlineData("hud_class")]
    public void PlayerStartupSettings_AMissingKey_WarnsWithTheSettingsAndTheKey(string key)
    {
        string name = UniqueName();
        var data = Named(name);
        data["default_pawn_asset_id"] = Guid.Empty.ToString();
        data["player_controller_class"] = string.Empty;
        data["hud_class"] = null;
        data.Remove(key);

        new PlayerStartupSettings().Load(data);

        string warning = Assert.Single(_warnings.Containing(name));
        Assert.Contains($"'{key}'", warning);
    }

    [Fact]
    public void TheDefaultWorldOfTheDemos_Loads()
    {
        string path = Path.Combine(FindRepositoryRoot(), "CasaEngine.Demos", "Content", "DefaultWorld.world");

        var world = new World();
        world.Load(JObject.Parse(File.ReadAllText(path)));

        Assert.Equal("DefaultWorld", world.Name);
    }

    [Fact]
    public void AWorldWithoutId_IsRefusedWithTheFileAndTheKey()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "noid.world");
        File.WriteAllText(path, """{ "entity_references": [] }""");
        var errors = new ErrorCapture();
        Logs.AddLogger(errors);
        try
        {
            Assert.Null(new AssetLoader<World>().LoadAsset(path, null!));

            string error = errors.Messages.First(message => message.Contains(path, StringComparison.Ordinal));
            Assert.Contains("'id'", error);
        }
        finally
        {
            errors.Stopped = true;
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("CasaEngine repository root was not found.");
    }

    private sealed class ErrorCapture : ILogger
    {
        public List<string> Messages { get; } = new();
        public bool Stopped { get; set; }

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }

        public void WriteError(string msg)
        {
            if (!Stopped)
            {
                Messages.Add(msg);
            }
        }
    }
}
