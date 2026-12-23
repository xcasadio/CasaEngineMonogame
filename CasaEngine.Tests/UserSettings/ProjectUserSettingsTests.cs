using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.PlayMode;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.UserSettings;
using CasaEngine.Tests.Audio;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.UserSettings;

/// <summary>The declaration a project names, from its catalogue to the service, for a game and for a play session (ADR-0406).</summary>
// The catalogue and GameSettings are global.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ProjectUserSettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "CasaEngine-ProjectUserSettings-" + Guid.NewGuid().ToString("N"));
    private readonly ProjectSettings _project = new() { UserSettings = "player-settings" };
    private readonly AssetContentManager _assets;

    public ProjectUserSettingsTests()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "AssetInfos.json"), """
            { "asset_infos": [
              { "id": "6b0bd3a1-6c0e-4b52-8f0e-0f8e4a4f9b11", "name": "player-settings", "file_name": "player.userSettings" },
              { "id": "6b0bd3a1-6c0e-4b52-8f0e-0f8e4a4f9b12", "name": "some-world", "file_name": "some.world" },
              { "id": "6b0bd3a1-6c0e-4b52-8f0e-0f8e4a4f9b13", "name": "game-input", "file_name": "game.buttonsMapping" } ] }
            """);
        WriteDeclaration("true");
        AssetCatalog.Load(Path.Combine(_folder, "AssetInfos.json"));
        _assets = new AssetContentManager { RuntimeContext = new EngineRuntimeContext(_project, _folder, AssetCatalog.Get) };
        AssetLoaderRegistry.RegisterLoaders(_assets);
    }

    public void Dispose()
    {
        GameSettings.UserSettings.Start(null, null);
        AssetCatalog.ClearInternal();
        Directory.Delete(_folder, recursive: true);
    }

    private void WriteDeclaration(string defaultValue)
        => File.WriteAllText(Path.Combine(_folder, "player.userSettings"), $$"""
            { "id": "6b0bd3a1-6c0e-4b52-8f0e-0f8e4a4f9b11", "name": "player-settings",
              "settings": [ { "name": "game.hints", "type": "boolean", "default": {{defaultValue}} },
                            { "name": "audio.output", "type": "choice", "values": [ "mono", "stereo" ], "default": "mono", "engine_target": "audio.output_mode" } ] }
            """);

    private CasaEngineGame Game(AudioService audio)
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        var manager = new GameManager(null);
        manager.SetWorldToLoad(new World { Name = "Edited" });
        Set(nameof(CasaEngineGame.GameManager), manager);
        Set(nameof(CasaEngineGame.AssetContentManager), _assets);
        Set(nameof(CasaEngineGame.RuntimeContext), _assets.RuntimeContext);
        var audioSystem = (AudioSystemComponent)RuntimeHelpers.GetUninitializedObject(typeof(AudioSystemComponent));
        typeof(AudioSystemComponent).GetField("<Service>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(audioSystem, audio);
        Set(nameof(CasaEngineGame.AudioSystemComponent), audioSystem);
        return game;

        void Set(string property, object value)
            => typeof(CasaEngineGame).GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, value);
    }

    [Fact]
    public void AGame_StartsWithTheDeclarationOfItsProject()
    {
        string previousName = GameSettings.ProjectSettings.ProjectName;
        try
        {
            // A name no project has: nothing is there to read, and nothing is written.
            GameSettings.ProjectSettings.ProjectName = "casa-test-" + Guid.NewGuid().ToString("N");
            var service = new UserSettingsService();

            ProjectUserSettings.StartGame(service, _project, _assets, null);
            Assert.True(service.GetBoolean("game.hints"));

            ProjectUserSettings.StartGame(service, new ProjectSettings(), _assets, null);
            Assert.Empty(service.Settings);
        }
        finally
        {
            GameSettings.ProjectSettings.ProjectName = previousName;
        }
    }

    [Theory]
    [InlineData("""{ "settings": { "game.hints": false } }""", false)]
    [InlineData("""{ "settings": { "game.hints": false, "x": new () } }""", true)]
    public void AGame_ReadsTheFileOfItsPlayer_AndKeepsItsDefaultsWhenItIsDamaged(string text, bool expected)
    {
        string previousName = GameSettings.ProjectSettings.ProjectName;
        string name = "casa-test-" + Guid.NewGuid().ToString("N");
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), name);
        try
        {
            GameSettings.ProjectSettings.ProjectName = name;
            Directory.CreateDirectory(Path.Combine(folder, "UserSettings"));
            File.WriteAllText(Path.Combine(folder, "UserSettings", "settings.json"), text);
            var service = new UserSettingsService();

            ProjectUserSettings.StartGame(service, _project, _assets, null);

            Assert.Equal(expected, service.GetBoolean("game.hints"));
        }
        finally
        {
            GameSettings.ProjectSettings.ProjectName = previousName;
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData("""{ "name": "player-settings", "settings": [] }""")]
    [InlineData("""{ "id": "not-an-id", "name": "player-settings", "settings": [] }""")]
    [InlineData("""{ "id": "6b0bd3a1-6c0e-4b52-8f0e-0f8e4a4f9b11", "settings": [] }""")]
    public void ADeclarationWithoutAUsableIdOrName_StopsTheGame_WithTheNameOfItsFile(string text)
    {
        File.WriteAllText(Path.Combine(_folder, "player.userSettings"), text);

        var exception = Assert.Throws<InvalidDataException>(() => ProjectUserSettings.StartGame(new UserSettingsService(), _project, _assets, null));

        Assert.Contains("player.userSettings", exception.Message);
    }

    [Theory]
    [InlineData("missing", "No user settings asset 'missing'")]
    [InlineData("some-world", "No user settings asset 'some-world'")]
    public void AWrongAssetName_StopsTheGame(string name, string expected)
    {
        _project.UserSettings = name;

        var exception = Assert.Throws<InvalidOperationException>(() => ProjectUserSettings.StartGame(new UserSettingsService(), _project, _assets, null));

        Assert.Contains(expected, exception.Message);
    }

    [Fact]
    public void ARefusedDeclaration_StopsTheGame_WithTheNameOfTheSetting()
    {
        WriteDeclaration("3");

        var exception = Assert.Throws<InvalidDataException>(() => ProjectUserSettings.StartGame(new UserSettingsService(), _project, _assets, null));

        Assert.Contains("player.userSettings", exception.Message);
        Assert.Contains("game.hints", exception.Message);
    }

    [Fact]
    public void APlaySession_StartsAtTheDefaults_KeepsItsSavesInMemory_AndForgetsThemWhenItStops()
    {
        using var audio = new AudioService(new FakeAudioBackend());
        var game = Game(audio);
        var controller = new EditorPlaySessionController(() => game);
        Assert.Empty(GameSettings.UserSettings.Settings);

        Assert.True(controller.StartSession());
        Assert.True(GameSettings.UserSettings.GetBoolean("game.hints"));
        GameSettings.UserSettings.SetBoolean("game.hints", false);
        Assert.Equal(UserSettingsSaveStatus.Saved, GameSettings.UserSettings.Save());
        Assert.Equal(AudioOutputMode.Mono, audio.OutputMode);

        controller.StopSession();
        Assert.Empty(GameSettings.UserSettings.Settings);
        Assert.Equal(AudioOutputMode.Stereo, audio.OutputMode);

        Assert.True(controller.StartSession());
        Assert.True(GameSettings.UserSettings.GetBoolean("game.hints"));
        controller.StopSession();
    }

    [Fact]
    public void APlaySessionThatCannotCopyItsWorld_LeavesNoSettingBehind()
    {
        using var audio = new AudioService(new FakeAudioBackend());
        var game = Game(audio);
        var controller = new EditorPlaySessionController(() => game);
        var reference = new EntityReference { Entity = new Entity { Name = "Referenced" } };
        EditorWorldEditingService.AddEntityReference(game.GameManager.CurrentWorld, reference);

        // The editor refuses to copy a world that references an entity asset it did not see loaded.
        reference.AssetId = Guid.NewGuid();

        Assert.Throws<InvalidOperationException>(() => controller.StartSession());

        Assert.Empty(GameSettings.UserSettings.Settings);
        Assert.Equal(AudioOutputMode.Stereo, audio.OutputMode);
    }

    [Fact]
    public void ARefusedDeclaration_RefusesThePlaySession_WithoutThrowing()
    {
        WriteDeclaration("3");
        using var audio = new AudioService(new FakeAudioBackend());
        var game = Game(audio);
        var controller = new EditorPlaySessionController(() => game);

        Assert.False(controller.StartSession());
        Assert.Null(controller.PlayWorld);
    }

    /// <summary>ADR-0408: the copies of the input mapping live as long as a session, and no longer when it cannot start.</summary>
    [Fact]
    public void APlaySession_LoadsTheCopiesOfThePlayers_AndForgetsThem_EvenWhenItCannotStart()
    {
        File.WriteAllText(Path.Combine(_folder, "game.buttonsMapping"), """
            { "id": "6b0bd3a1-6c0e-4b52-8f0e-0f8e4a4f9b13", "name": "game-input", "buttons": [] }
            """);
        _project.PlayerInputMapping = "game-input";
        using var audio = new AudioService(new FakeAudioBackend());
        var game = Game(audio);
        var copies = GiveInput(game).PlayerInputMappings;
        var controller = new EditorPlaySessionController(() => game);

        Assert.True(controller.StartSession());
        Assert.False(copies.IsEmpty);
        controller.StopSession();
        Assert.True(copies.IsEmpty);

        WriteDeclaration("3");
        Assert.False(controller.StartSession());
        Assert.True(copies.IsEmpty);

        WriteDeclaration("true");
        var reference = new EntityReference { Entity = new Entity { Name = "Referenced" } };
        EditorWorldEditingService.AddEntityReference(game.GameManager.CurrentWorld, reference);
        reference.AssetId = Guid.NewGuid();
        Assert.Throws<InvalidOperationException>(() => controller.StartSession());
        Assert.True(copies.IsEmpty);
    }

    private static InputComponent GiveInput(CasaEngineGame game)
    {
        typeof(Microsoft.Xna.Framework.Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(game, new Microsoft.Xna.Framework.GameComponentCollection());
        var input = new InputComponent(game);
        typeof(CasaEngineGame).GetField("<InputComponent>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, input);
        return input;
    }
}
