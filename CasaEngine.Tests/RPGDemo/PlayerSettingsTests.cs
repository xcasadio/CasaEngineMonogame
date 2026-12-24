using CasaEngine.Engine.Plugins;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Data;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.RPGDemo.Controllers;
using CasaEngine.RPGDemo.Data;
using Xunit;

namespace CasaEngine.Tests.RPGDemo;

/// <summary>
/// The player of RPGDemo reads its settings from a typed data document of the project, whose schema the real plugin of the
/// sample declares (ADR-0406). The catalogue is global state, so this class runs in <see cref="ProjectEnvironmentCollection"/>.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PlayerSettingsTests : IDisposable
{
    private static readonly string ProjectDirectory = Path.Combine(GetRepositoryRoot(), "Projects", "RPGDemo");

    public PlayerSettingsTests() => AssetCatalog.Load(Path.Combine(ProjectDirectory, "AssetInfos.json"));

    public void Dispose() => AssetCatalog.ClearInternal();

    [Fact]
    public void The_document_of_the_project_loads_with_the_schema_of_the_plugin_and_keeps_the_values_of_the_game()
    {
        var context = new EngineRuntimeContext(null, ProjectDirectory, AssetCatalog.Get);
        var plugin = new PluginContext(Array.Empty<string>(), ProjectDirectory);
        using var registrations = plugin.Registrations;
        new global::CasaEngine.RPGDemo.Plugin().Initialize(plugin);
        var assets = new AssetContentManager { RuntimeContext = context };
        AssetLoaderRegistry.RegisterLoaders(assets);
        GameSettings.PluginAssets.Attach(assets);
        try
        {
            using var document = assets.Acquire<TypedDataAsset>(AssetCatalog.Get("player_settings").Id);
            var settings = document.Asset.ReadData<CharacterSettings>();

            Assert.Equal(120f, settings.MaxSpeed);
            Assert.Equal(1f, settings.AttackCooldownSeconds);
        }
        finally
        {
            GameSettings.PluginAssets.Detach(assets);
        }
    }

    [Fact]
    public void A_character_without_a_document_keeps_the_same_values()
    {
        var settings = new Character(new Entity()).Settings;

        Assert.Equal(120f, settings.MaxSpeed);
        Assert.Equal(1f, settings.AttackCooldownSeconds);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void The_attack_cooldown_ends_at_the_same_time_at_every_rate(int updatesPerSecond)
    {
        var character = new Character(new Entity()) { Settings = new CharacterSettings { AttackCooldownSeconds = 0.75f } };
        float step = 1f / updatesPerSecond;
        character.DoANewAttack();

        int updates = 0;
        while (!character.CanAttack)
        {
            character.Update(step);
            updates++;
            Assert.True(updates < 1000);
        }

        Assert.InRange(updates * step, 0.75f - 0.0001f, 0.75f + step + 0.0001f);
    }

    private static string GetRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
