using CasaEngine.EditorServices;
using CasaEngine.Framework.UI.MGUI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>The selectors, the memory and the settings actions of a <c>.uiscreen</c> file (ADR-0407), and its rows of buttons
/// to exchange (ADR-0408).</summary>
public class UIScreenSettingsSerializationTests
{
    private const string Fields = """
        "remember_state": true,
        "selectors": [
          { "element": "rowSound", "setting": "audio.output",
            "options": [
              { "value": "stereo", "marker": "stereoOn", "button": "btnStereo" },
              { "value": "mono", "marker": "monoOn" } ] },
          { "element": "rowPlayer", "state": "player", "wrap": false,
            "options": [
              { "value": "one", "command": "ConfigureOne" },
              { "value": "two", "command": "ConfigureTwo", "available_when": { "gamepad_connected": 2 } } ] } ],
        "input_binding_rows": {
          "setting": "input.player1",
          "action_images": { "Attack": "label-attack", "Guard": "label-guard" },
          "rows": [
            { "element": "rowA", "button": "A", "image": "imgA", "held_marker": "heldA", "leave_animation": "leaveA", "enter_animation": "enterA" },
            { "element": "rowB", "button": "B", "image": "imgB" } ] },
        "ui_commands": [
          { "name": "Save", "actions": [ { "type": "save_settings", "succeeded_command": "Saved", "failed_command": "Failed" } ] },
          { "name": "Reload", "actions": [
            { "type": "reset_setting", "target": "audio.output" },
            { "type": "reload_settings", "succeeded_command": "Loaded", "failed_command": "Failed", "not_found_command": "Nothing" } ] } ]
        """;

    private static UIScreenAsset Load(string fields)
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(Envelope(fields)));
        return asset;
    }

    private static string Envelope(string fields) => $$"""
        { "id": "3f2b9e5c-9a1d-4f0b-9c3a-6d7e8f901234", "name": "Options", "source_xaml_file": "options.xaml", "theme_name": "",
          "preview_resolution": { "x": 320, "y": 180 }, "resource_files": []{{(fields.Length == 0 ? "" : ",")}}{{fields}} }
        """;

    [Fact]
    public void TheFields_Load()
    {
        var asset = Load(Fields);

        Assert.Empty(asset.CommandFormatErrors);
        Assert.True(asset.RemembersState);
        var sound = asset.Selectors[0];
        Assert.Equal(("rowSound", "audio.output", "", true), (sound.Element, sound.Setting, sound.State, sound.Wrap));
        Assert.Equal(("stereo", "stereoOn", "btnStereo", "", null), (sound.Options[0].Value, sound.Options[0].Marker, sound.Options[0].Button, sound.Options[0].Command, sound.Options[0].RequiredGamePad));
        var player = asset.Selectors[1];
        Assert.Equal(("rowPlayer", "", "player", false), (player.Element, player.Setting, player.State, player.Wrap));
        Assert.Equal(("two", "ConfigureTwo", 2), (player.Options[1].Value, player.Options[1].Command, player.Options[1].RequiredGamePad));

        var rows = asset.InputBindingRows;
        Assert.Equal("input.player1", rows.Setting);
        Assert.Equal(new[] { ("Attack", "label-attack"), ("Guard", "label-guard") }, rows.ActionImages.Select(image => (image.Action, image.Image)));
        Assert.Equal(("rowA", "A", "imgA", "heldA"), (rows.Rows[0].Element, rows.Rows[0].Button, rows.Rows[0].Image, rows.Rows[0].HeldMarker));
        Assert.Equal(("leaveA", "enterA"), (rows.Rows[0].LeaveAnimation, rows.Rows[0].EnterAnimation));
        Assert.Equal(("rowB", "B", "imgB", ""), (rows.Rows[1].Element, rows.Rows[1].Button, rows.Rows[1].Image, rows.Rows[1].HeldMarker));
        Assert.Equal(("", ""), (rows.Rows[1].LeaveAnimation, rows.Rows[1].EnterAnimation));

        var save = asset.UICommands[0].Actions[0];
        Assert.Equal((UIScreenActionType.SaveSettings, "Saved", "Failed", ""), (save.Type, save.SucceededCommand, save.FailedCommand, save.NotFoundCommand));
        Assert.Equal((UIScreenActionType.ResetSetting, "audio.output"), (asset.UICommands[1].Actions[0].Type, asset.UICommands[1].Actions[0].Target));
        var reload = asset.UICommands[1].Actions[1];
        Assert.Equal((UIScreenActionType.ReloadSettings, "Loaded", "Failed", "Nothing"), (reload.Type, reload.SucceededCommand, reload.FailedCommand, reload.NotFoundCommand));
    }

    [Theory]
    [InlineData(Fields)]
    [InlineData("")]
    public void TheEditor_WritesTheSameDocumentBack(string fields)
    {
        Assert.True(EditorAssetJsonSerializer.TrySerialize(Load(fields), out var saved));

        var expected = JObject.Parse(Envelope(fields));
        saved.Remove("version");
        Assert.True(JToken.DeepEquals(Sorted(expected), Sorted(saved)), saved.ToString());
    }

    // The order of the keys is not part of the format.
    private static JToken Sorted(JToken token) => token switch
    {
        JObject node => new JObject(node.Properties().OrderBy(property => property.Name, StringComparer.Ordinal).Select(property => new JProperty(property.Name, Sorted(property.Value)))),
        JArray array => new JArray(array.Select(Sorted)),
        _ => token,
    };

    [Fact]
    public void AnEnvelopeWithoutTheFields_LoadsTheDefaults_AndLoadingAgainForgetsThePreviousOnes()
    {
        var asset = Load(Fields);
        asset.Load(JObject.Parse(Envelope("")));

        Assert.False(asset.RemembersState);
        Assert.Empty(asset.Selectors);
        Assert.Null(asset.InputBindingRows);
        Assert.Empty(asset.CommandFormatErrors);
    }

    [Theory]
    [InlineData("\"remember_state\": 1", "'remember_state' must be a boolean")]
    [InlineData("\"selectors\": {}", "selectors must be an array")]
    [InlineData("\"selectors\": [ 1 ]", "selectors[0] must be an object")]
    [InlineData("\"selectors\": [ { \"element\": 1 } ]", "selectors[0].element must be a string")]
    [InlineData("\"selectors\": [ { \"setting\": 1 } ]", "selectors[0].setting must be a string")]
    [InlineData("\"selectors\": [ { \"state\": 1 } ]", "selectors[0].state must be a string")]
    [InlineData("\"selectors\": [ { \"wrap\": \"no\" } ]", "selectors[0].wrap must be a boolean")]
    [InlineData("\"selectors\": [ { \"options\": 1 } ]", "selectors[0].options must be an array")]
    [InlineData("\"selectors\": [ { \"options\": [ {}, 1 ] } ]", "selectors[0].options[1] must be an object")]
    [InlineData("\"selectors\": [ { \"options\": [ { \"value\": true } ] } ]", "selectors[0].options[0].value must be a string")]
    [InlineData("\"selectors\": [ { \"options\": [ { \"marker\": 1 } ] } ]", "selectors[0].options[0].marker must be a string")]
    [InlineData("\"selectors\": [ { \"options\": [ { \"button\": 1 } ] } ]", "selectors[0].options[0].button must be a string")]
    [InlineData("\"selectors\": [ { \"options\": [ { \"command\": 1 } ] } ]", "selectors[0].options[0].command must be a string")]
    [InlineData("\"selectors\": [ { \"options\": [ { \"available_when\": true } ] } ]", "selectors[0].options[0].available_when must be")]
    [InlineData("\"selectors\": [ { \"options\": [ { \"available_when\": {} } ] } ]", "selectors[0].options[0].available_when must be")]
    [InlineData("\"selectors\": [ { \"options\": [ { \"available_when\": { \"gamepad_connected\": 0 } } ] } ]", "from 1 to 4, but is {\"gamepad_connected\":0}")]
    [InlineData("\"selectors\": [ { \"options\": [ { \"available_when\": { \"gamepad_connected\": 5 } } ] } ]", "from 1 to 4")]
    [InlineData("\"selectors\": [ { \"options\": [ { \"available_when\": { \"gamepad_connected\": 1, \"other\": 1 } } ] } ]", "available_when must be")]
    [InlineData("\"ui_commands\": [ { \"name\": \"a\", \"actions\": [ { \"type\": \"save_settings\", \"succeeded_command\": 1 } ] } ]", "ui_commands[0].actions[0].succeeded_command must be a string")]
    [InlineData("\"ui_commands\": [ { \"name\": \"a\", \"actions\": [ { \"type\": \"save_settings\", \"failed_command\": 1 } ] } ]", "ui_commands[0].actions[0].failed_command must be a string")]
    [InlineData("\"ui_commands\": [ { \"name\": \"a\", \"actions\": [ { \"type\": \"reload_settings\", \"not_found_command\": 1 } ] } ]", "ui_commands[0].actions[0].not_found_command must be a string")]
    [InlineData("\"input_binding_rows\": []", "input_binding_rows must be an object")]
    [InlineData("\"input_binding_rows\": { \"setting\": 1 }", "input_binding_rows.setting must be a string")]
    [InlineData("\"input_binding_rows\": { \"action_images\": [] }", "input_binding_rows.action_images must be an object")]
    [InlineData("\"input_binding_rows\": { \"action_images\": { \"Attack\": 1 } }", "input_binding_rows.action_images.Attack must be a string")]
    [InlineData("\"input_binding_rows\": { \"rows\": {} }", "input_binding_rows.rows must be an array")]
    [InlineData("\"input_binding_rows\": { \"rows\": [ 1 ] }", "input_binding_rows.rows[0] must be an object")]
    [InlineData("\"input_binding_rows\": { \"rows\": [ { \"element\": 1 } ] }", "input_binding_rows.rows[0].element must be a string")]
    [InlineData("\"input_binding_rows\": { \"rows\": [ { \"button\": 1 } ] }", "input_binding_rows.rows[0].button must be a string")]
    [InlineData("\"input_binding_rows\": { \"rows\": [ { \"image\": 1 } ] }", "input_binding_rows.rows[0].image must be a string")]
    [InlineData("\"input_binding_rows\": { \"rows\": [ { \"held_marker\": 1 } ] }", "input_binding_rows.rows[0].held_marker must be a string")]
    [InlineData("\"input_binding_rows\": { \"rows\": [ { \"leave_animation\": 1 } ] }", "input_binding_rows.rows[0].leave_animation must be a string")]
    [InlineData("\"input_binding_rows\": { \"rows\": [ { \"enter_animation\": 1 } ] }", "input_binding_rows.rows[0].enter_animation must be a string")]
    public void AMalformedField_IsReportedWithItsPlace_AndDoesNotThrow(string fields, string expected)
    {
        Assert.Contains(expected, Assert.Single(Load(fields).CommandFormatErrors));
    }
}
