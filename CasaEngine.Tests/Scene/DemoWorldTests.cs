using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The optional <c>demo_world</c> key of a <c>.world</c> (ADR-0313): written only when true, read back, and refused by
/// <see cref="GameManager"/> under the game's policy only. A load by name reads the key before the current world is cleared;
/// a refused world leaves the current world as it is, and with no current world the refusal throws and names the world.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class DemoWorldTests
{
    private static readonly Guid DemoWorldId = Guid.Parse("00000000-0000-0000-0000-00000000d310");
    private const string DemoWorldFile = "Worlds\\Demo-0313.world";

    // ---- the key ----

    private static JObject SavedWorld(World world)
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveWorld(world, node);
        return node;
    }

    [Fact]
    public void SaveThenLoad_RoundTripsTheFlag()
    {
        var node = SavedWorld(new World { Name = "W", IsDemoWorld = true });

        Assert.True(node[DemoWorldFlag.Key]!.Value<bool>());

        var loaded = new World();
        loaded.Load(node);
        Assert.True(loaded.IsDemoWorld);
    }

    [Fact]
    public void ANormalWorld_WritesNoKey_AndLoadsFalse()
    {
        var node = SavedWorld(new World { Name = "W" });

        Assert.False(node.ContainsKey(DemoWorldFlag.Key));

        var loaded = new World();
        loaded.Load(node);
        Assert.False(loaded.IsDemoWorld);
    }

    [Fact]
    public void AReload_WithoutTheKey_DropsTheFlag()
    {
        var world = new World();
        world.Load(SavedWorld(new World { Name = "W", IsDemoWorld = true }));
        Assert.True(world.IsDemoWorld);

        world.Load(SavedWorld(new World { Name = "W" }));
        Assert.False(world.IsDemoWorld);
    }

    [Fact]
    public void AValueThatIsNotABoolean_FailsAtLoad_AndNamesTheWorld()
    {
        var node = SavedWorld(new World { Name = "Lab" });
        node[DemoWorldFlag.Key] = "true";

        var world = new World { Name = "Lab" };
        var exception = Assert.Throws<InvalidOperationException>(() => world.Load(node));

        Assert.Contains(DemoWorldFlag.Key, exception.Message);
    }

    [Theory]
    [InlineData("{ \"name\": \"W\", \"demo_world\": true }", true)]
    [InlineData("{ \"name\": \"W\", \"demo_world\": false }", false)]
    [InlineData("{ \"name\": \"W\" }", false)]
    [InlineData("{ \"name\": \"W\", \"demo_world\": \"true\" }", false)]
    [InlineData("{ \"name\": \"W\", \"nested\": { \"demo_world\": true } }", false)]
    public void ReadFromFile_ReadsOnlyATopLevelTrue(string json, bool expected)
    {
        Assert.Equal(expected, DemoWorldFlag.ReadFromFile(new StringReader(json)));
    }

    // ---- the game refuses, the editor does not ----

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Errors { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors.Add(msg);
    }

    /// <summary>A game that never ran, with only its policy set: the manager reads nothing else of it here.</summary>
    private static CasaEngineGame GameWithPolicy(GameplayExecutionPolicy policy)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = policy;
        return game;
    }

    /// <summary>Installs <paramref name="world"/> as current without running the steps of a new world, which need a running game.</summary>
    private static void InstallCurrent(GameManager manager, World world)
    {
        manager.SetWorldToLoad(world);
        typeof(GameManager).GetField("_isNewWorld", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(manager, false);
    }

    [Fact]
    public void UnderTheGame_ADemoWorldGivenReadyMade_IsNotInstalled_AndTheCurrentWorldStays()
    {
        var manager = new GameManager(GameWithPolicy(GameplayExecutionPolicies.Runtime), null);
        var current = new World { Name = "Current" };
        InstallCurrent(manager, current);
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            manager.SetWorldToLoad(new World { Name = "Demo", IsDemoWorld = true });
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Same(current, manager.CurrentWorld);
        var error = Assert.Single(logger.Errors);
        Assert.Contains("Demo", error);
    }

    [Fact]
    public void UnderTheGame_ADemoWorldGivenReadyMade_WithNoCurrentWorld_ThrowsAndNamesIt()
    {
        var manager = new GameManager(GameWithPolicy(GameplayExecutionPolicies.Runtime), null);

        var exception = Assert.Throws<InvalidOperationException>(
            () => manager.SetWorldToLoad(new World { Name = "Demo", IsDemoWorld = true }));

        Assert.Contains("Demo", exception.Message);
        Assert.Null(manager.CurrentWorld);
    }

    [Fact]
    public void WithoutAGame_TheManagerRefusesLikeTheGame()
    {
        var manager = new GameManager(null);

        Assert.Throws<InvalidOperationException>(() => manager.SetWorldToLoad(new World { Name = "Demo", IsDemoWorld = true }));
    }

    [Fact]
    public void UnderTheGame_ANormalWorldGivenReadyMade_IsInstalled()
    {
        var manager = new GameManager(GameWithPolicy(GameplayExecutionPolicies.Runtime), null);
        var world = new World { Name = "Normal" };

        manager.SetWorldToLoad(world);

        Assert.Same(world, manager.CurrentWorld);
    }

    public static TheoryData<string> EditorPolicies => new() { nameof(GameplayExecutionPolicies.EditorPreview), nameof(GameplayExecutionPolicies.EditorSimulation) };

    private static GameplayExecutionPolicy PolicyNamed(string name) => name switch
    {
        nameof(GameplayExecutionPolicies.EditorPreview) => GameplayExecutionPolicies.EditorPreview,
        nameof(GameplayExecutionPolicies.EditorSimulation) => GameplayExecutionPolicies.EditorSimulation,
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [MemberData(nameof(EditorPolicies))]
    public void UnderAnEditorPolicy_ADemoWorldGivenReadyMade_IsInstalled(string policy)
    {
        var manager = new GameManager(GameWithPolicy(PolicyNamed(policy)), null);
        InstallCurrent(manager, new World { Name = "Current" });
        var demo = new World { Name = "Demo", IsDemoWorld = true };

        manager.SetWorldToLoad(demo);

        Assert.Same(demo, manager.CurrentWorld);
    }

    [Fact]
    public void OnlyTheGamePolicy_RefusesDemoWorlds()
    {
        Assert.True(GameplayExecutionPolicies.Runtime.RefusesDemoWorlds);
        Assert.False(GameplayExecutionPolicies.EditorPreview.RefusesDemoWorlds);
        Assert.False(GameplayExecutionPolicies.EditorLivePreview.RefusesDemoWorlds);
        Assert.False(GameplayExecutionPolicies.EditorSimulation.RefusesDemoWorlds);
    }

    // ---- a load by name ----

    /// <summary>A project folder with one catalogued demo world file, and the asset manager that resolves it.</summary>
    private sealed class DemoWorldProject : IDisposable
    {
        public DemoWorldProject()
        {
            Root = Path.Combine(Path.GetTempPath(), "casa-demo-world-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(Root, "Worlds"));
            File.WriteAllText(Path.Combine(Root, DemoWorldFile), "{ \"name\": \"Demo-0313\", \"demo_world\": true }");
            AssetCatalog.AddInternal(DemoWorldId, "Demo-0313", DemoWorldFile);
            Assets = new AssetContentManager
            {
                RuntimeContext = new EngineRuntimeContext(null, Root, id => id == DemoWorldId ? AssetCatalog.Get(id) : null),
            };
        }

        public string Root { get; }

        public AssetContentManager Assets { get; }

        public void Dispose()
        {
            AssetCatalog.RemoveInternal(DemoWorldId, out _);
            Directory.Delete(Root, recursive: true);
        }
    }

    [Fact]
    public void UnderTheGame_ADemoWorldByName_IsRefusedBeforeTheCurrentWorldIsCleared()
    {
        using var project = new DemoWorldProject();
        var manager = new GameManager(GameWithPolicy(GameplayExecutionPolicies.Runtime), project.Assets);
        var current = new World { Name = "Current" };
        InstallCurrent(manager, current);
        int clears = 0;
        current.EntitiesCleared += (_, _) => clears++;
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            manager.SetWorldToLoad(DemoWorldFile);
            manager.UpdateWorld(new GameTime());
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Same(current, manager.CurrentWorld);
        Assert.Equal(0, clears);
        Assert.False(manager.HasPendingWorldLoad);
        Assert.Contains(logger.Errors, error => error.Contains(DemoWorldFile, StringComparison.Ordinal));
    }

    [Fact]
    public void UnderTheGame_ADemoWorldByName_WithNoCurrentWorld_ThrowsAndNamesIt()
    {
        using var project = new DemoWorldProject();
        var manager = new GameManager(GameWithPolicy(GameplayExecutionPolicies.Runtime), project.Assets);
        manager.SetWorldToLoad(DemoWorldFile);

        var exception = Assert.Throws<InvalidOperationException>(() => manager.UpdateWorld(new GameTime()));

        Assert.Contains(DemoWorldFile, exception.Message);
        Assert.Null(manager.CurrentWorld);
    }

    [Theory]
    [MemberData(nameof(EditorPolicies))]
    public void UnderAnEditorPolicy_ADemoWorldByName_IsNotRefused_TheCurrentWorldIsClearedForIt(string policy)
    {
        // The editor's own load continues past the refusal: the current world is cleared for the new one. The load itself
        // then needs a running game (its asset manager), which this game never was, so only the clear is observed.
        using var project = new DemoWorldProject();
        var manager = new GameManager(GameWithPolicy(PolicyNamed(policy)), project.Assets);
        var current = new World { Name = "Current" };
        InstallCurrent(manager, current);
        int clears = 0;
        current.EntitiesCleared += (_, _) => clears++;
        manager.SetWorldToLoad(DemoWorldFile);

        Assert.ThrowsAny<Exception>(() => manager.UpdateWorld(new GameTime()));

        Assert.Equal(1, clears);
    }
}
