using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.UserSettings;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UserSettings;

/// <summary>The declaration of the player settings, <c>.userSettings</c> (ADR-0396).</summary>
public class UserSettingsAssetTests
{
    internal static UserSettingsAsset Load(string settings)
    {
        var asset = new UserSettingsAsset();
        asset.Load(Document(settings));
        return asset;
    }

    private static JObject Document(string settings)
        => JObject.Parse($$"""{ "id": "6b0bd3a1-6c0e-4b52-8f0e-0f8e4a4f9b11", "name": "player-settings", "settings": {{settings}} }""");

    [Fact]
    public void ADeclaration_GivesItsSettingsInOrder()
    {
        var asset = Load("""
            [ { "name": "audio.output", "type": "choice", "values": [ "stereo", "mono" ], "default": "mono" },
              { "name": "game.hints", "type": "boolean", "default": true } ]
            """);

        Assert.Equal(2, asset.Settings.Count);
        Assert.Equal(("audio.output", UserSettingType.Choice, "mono"), (asset.Settings[0].Name, asset.Settings[0].Type, asset.Settings[0].Default));
        Assert.Equal(new[] { "stereo", "mono" }, asset.Settings[0].Values);
        Assert.Equal(("game.hints", UserSettingType.Boolean, "true"), (asset.Settings[1].Name, asset.Settings[1].Type, asset.Settings[1].Default));
        Assert.Equal(new[] { "false", "true" }, asset.Settings[1].Values);
    }

    [Fact]
    public void TheEditor_WritesTheSameDocumentBack()
    {
        var document = Document("""
            [ { "name": "audio.output", "type": "choice", "values": [ "stereo", "mono" ], "default": "mono", "engine_target": "audio.output_mode" },
              { "name": "game.hints", "type": "boolean", "default": false } ]
            """);
        var asset = new UserSettingsAsset();
        asset.Load(document);

        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var saved));
        Assert.True(JToken.DeepEquals(document, saved), saved.ToString());
    }

    [Fact]
    public void InputBindings_AreReadAndWrittenBack_WithTheSameActionsForTwoPlayers()
    {
        var document = Document("""
            [ { "name": "input.player1", "type": "input_bindings", "player": 1, "actions": [ "Attack", "Guard" ] },
              { "name": "input.player4", "type": "input_bindings", "player": 4, "actions": [ "Guard", "Attack" ] } ]
            """);
        var asset = new UserSettingsAsset();
        asset.Load(document);

        Assert.Equal((UserSettingType.InputBindings, 4), (asset.Settings[1].Type, asset.Settings[1].Player));
        Assert.Equal(new[] { "Guard", "Attack" }, asset.Settings[1].Actions);
        Assert.Null(asset.Settings[1].Default);
        Assert.True(EditorAssetJsonSerializer.TrySerialize(asset, out var saved));
        Assert.True(JToken.DeepEquals(document, saved), saved.ToString());
    }

    [Theory]
    [InlineData("""{ "type": "boolean", "default": true }""", "settings[0]", "'name' must be a text")]
    [InlineData("""{ "name": " ", "type": "boolean", "default": true }""", "settings[0]", "needs a name")]
    [InlineData("""{ "name": "s", "default": true }""", "setting 's'", "'type' must be a text")]
    [InlineData("""{ "name": "s", "type": "number", "default": 1 }""", "setting 's'", "unknown type 'number'")]
    [InlineData("""{ "name": "s", "type": "boolean", "default": "true" }""", "setting 's'", "'default' must be true or false")]
    [InlineData("""{ "name": "s", "type": "boolean" }""", "setting 's'", "'default' must be true or false")]
    [InlineData("""{ "name": "s", "type": "choice", "values": [ "a", "b" ], "default": "c" }""", "setting 's'", "the default 'c' is not one of its values")]
    [InlineData("""{ "name": "s", "type": "choice", "values": [ "a", "b" ] }""", "setting 's'", "'default' must be a text")]
    [InlineData("""{ "name": "s", "type": "choice", "values": [ "a" ], "default": "a" }""", "setting 's'", "at least two values")]
    [InlineData("""{ "name": "s", "type": "choice", "values": [ "a", "a" ], "default": "a" }""", "setting 's'", "'a' is declared twice")]
    [InlineData("""{ "name": "s", "type": "choice", "values": [ "a", "" ], "default": "a" }""", "setting 's'", "value 1 is empty")]
    [InlineData("""{ "name": "s", "type": "choice", "values": [ "a", 1 ], "default": "a" }""", "setting 's'", "must be an array of texts")]
    [InlineData("""{ "name": "s", "type": "choice", "default": "a" }""", "setting 's'", "must be an array of texts")]
    [InlineData("""{ "name": "s", "type": "boolean", "default": true, "defualt": false }""", "setting 's'", "unknown key 'defualt'")]
    [InlineData("""{ "name": "s", "type": "boolean", "default": true, "values": [] }""", "setting 's'", "unknown key 'values'")]
    [InlineData("""{ "name": "s", "type": "input_bindings", "player": 0, "actions": [ "a", "b" ] }""", "setting 's'", "'player' must be a whole number from 1 to 4")]
    [InlineData("""{ "name": "s", "type": "input_bindings", "player": 5, "actions": [ "a", "b" ] }""", "setting 's'", "'player' must be a whole number from 1 to 4")]
    [InlineData("""{ "name": "s", "type": "input_bindings", "player": "1", "actions": [ "a", "b" ] }""", "setting 's'", "'player' must be a whole number from 1 to 4")]
    [InlineData("""{ "name": "s", "type": "input_bindings", "actions": [ "a", "b" ] }""", "setting 's'", "'player' must be a whole number from 1 to 4")]
    [InlineData("""{ "name": "s", "type": "input_bindings", "player": 1 }""", "setting 's'", "'actions' must be an array of texts")]
    [InlineData("""{ "name": "s", "type": "input_bindings", "player": 1, "actions": [ "a" ] }""", "setting 's'", "at least two actions")]
    [InlineData("""{ "name": "s", "type": "input_bindings", "player": 1, "actions": [ "a", "a" ] }""", "setting 's'", "the action 'a' is declared twice")]
    [InlineData("""{ "name": "s", "type": "input_bindings", "player": 1, "actions": [ "a", " " ] }""", "setting 's'", "action 1 is empty")]
    [InlineData("""{ "name": "s", "type": "input_bindings", "player": 1, "actions": [ "a", "b" ], "default": "a" }""", "setting 's'", "unknown key 'default'")]
    [InlineData("""{ "name": "r", "type": "input_bindings", "player": 1, "actions": [ "a", "b" ] }, { "name": "s", "type": "input_bindings", "player": 1, "actions": [ "c", "b" ] }""", "setting 's'", "the action 'b' of the player 1 already belongs to the setting 'r'")]
    [InlineData("3", "settings[0]", "must be an object")]
    [InlineData("""{ "name": "s", "type": "boolean", "default": true, "engine_target": "audio.volume" }""", "setting 's'", "unknown engine target 'audio.volume'")]
    [InlineData("""{ "name": "s", "type": "boolean", "default": true, "engine_target": null }""", "setting 's'", "'engine_target' must be a text")]
    [InlineData("""{ "name": "s", "type": "boolean", "default": true, "engine_target": "audio.output_mode" }""", "setting 's'", "'audio.output_mode' does not accept the value 'false'")]
    [InlineData("""{ "name": "s", "type": "choice", "values": [ "stereo", "quad" ], "default": "stereo", "engine_target": "audio.output_mode" }""", "setting 's'", "'audio.output_mode' does not accept the value 'quad'")]
    [InlineData("""{ "name": "r", "type": "choice", "values": [ "stereo", "mono" ], "default": "stereo", "engine_target": "audio.output_mode" }, { "name": "s", "type": "choice", "values": [ "stereo", "mono" ], "default": "stereo", "engine_target": "audio.output_mode" }""", "setting 's'", "already follows the setting 'r'")]
    [InlineData("""{ "name": "s", "type": "boolean", "default": true }, { "name": "s", "type": "boolean", "default": true }""", "setting 's'", "declared twice")]
    public void ARefusedDeclaration_NamesTheAssetTheSettingAndTheReason(string setting, string where, string reason)
    {
        var error = Assert.Throws<InvalidDataException>(() => Load($"[ {setting} ]"));

        Assert.Contains("'player-settings'", error.Message);
        Assert.Contains(where, error.Message);
        Assert.Contains(reason, error.Message);
    }

    [Fact]
    public void SettingsThatAreNotAnArray_AreRefused()
    {
        Assert.Contains("'settings' must be an array", Assert.Throws<InvalidDataException>(() => Load("{}")).Message);
    }

    [Theory]
    [InlineData("""{ "id": "6b0bd3a1-6c0e-4b52-8f0e-0f8e4a4f9b11", "name": "player-settings", "settings": [ 1 ] }""", "settings[0]")]
    [InlineData("{ not json", "")]
    public void TheLoader_ThrowsWithTheFile_AndDoesNotReturnNull(string content, string where)
    {
        string fileName = Path.Combine(Path.GetTempPath(), $"casa-{Guid.NewGuid():N}.userSettings");
        try
        {
            File.WriteAllText(fileName, content);
            var error = Assert.Throws<InvalidDataException>(() => new UserSettingsAssetLoader().LoadAsset(fileName, new AssetContentManager()));
            Assert.Contains(fileName, error.Message);
            Assert.Contains(where, error.Message);
        }
        finally
        {
            File.Delete(fileName);
        }
    }

    [Fact]
    public void TheLoader_IsRegistered()
    {
        var content = new AssetContentManager();
        AssetLoaderRegistry.RegisterLoaders(content);

        // An id the catalog does not know: the error is about the asset, not about a missing loader.
        Assert.Contains("Asset not found", Assert.Throws<InvalidOperationException>(() => content.LoadCopy<UserSettingsAsset>(Guid.NewGuid())).Message);
    }
}
