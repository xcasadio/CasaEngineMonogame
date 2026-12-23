using CasaEngine.EditorServices;
using CasaEngine.Framework.UI.MGUI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>The parameters of a <c>.uiscreen</c> file and what depends on them (ADR-0413).</summary>
public class UIScreenParametersSerializationTests
{
    private const string Parameters = """
        "parameters": [
          { "name": "player", "default": "two",
            "options": [ { "value": "one", "markers": [ "title1", "picture1" ] }, { "value": "two" } ] } ]
        """;

    private const string Fields = Parameters + """
        , "default_focus": { "parameter": "player", "values": { "one": "rowA", "two": "rowB" } },
        "on_open_command": { "parameter": "player", "values": { "two": "EnterTwo", "one": "EnterOne" } },
        "selectors": [
          { "element": "rowSound", "setting": { "parameter": "player", "values": { "one": "sound.one", "two": "sound.two" } },
            "options": [ { "value": "a" }, { "value": "b" } ] } ],
        "input_binding_rows": {
          "setting": { "parameter": "player", "values": { "one": "input.player1", "two": "input.player2" } },
          "action_images": { "Attack": "label-attack" }, "rows": [] },
        "ui_commands": [
          { "name": "Reset", "actions": [ { "type": "reset_setting", "target": { "parameter": "player", "values": { "one": "input.player1", "two": "input.player2" } } } ] },
          { "name": "Other", "actions": [ { "type": "open_screen", "target": "Buttons", "parameters": { "player": "one", "arrival": "back" } } ] } ]
        """;

    private static UIScreenAsset Load(string fields)
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(Envelope(fields)));
        return asset;
    }

    private static string Envelope(string fields) => $$"""
        { "id": "3f2b9e5c-9a1d-4f0b-9c3a-6d7e8f901234", "name": "Buttons", "source_xaml_file": "buttons.xaml", "theme_name": "",
          "preview_resolution": { "x": 320, "y": 180 }, "resource_files": []{{(fields.Length == 0 ? "" : ",")}}{{fields}} }
        """;

    [Fact]
    public void TheFields_Load_AndAPlainTextHoldsTheOneOfTheDefaultValue()
    {
        var asset = Load(Fields);

        Assert.Empty(asset.CommandFormatErrors);
        var player = Assert.Single(asset.Parameters);
        Assert.Equal(("player", "two"), (player.Name, player.Default));
        Assert.Equal(new[] { "one", "two" }, player.Options.Select(option => option.Value));
        Assert.Equal(new[] { "title1", "picture1" }, player.Options[0].Markers);
        Assert.Empty(player.Options[1].Markers);

        AssertChoice(asset.DefaultFocusByParameter, asset.DefaultFocus, "rowA", "rowB");
        AssertChoice(asset.OnOpenCommandByParameter, asset.OnOpenCommand, "EnterOne", "EnterTwo");
        AssertChoice(asset.Selectors[0].SettingByParameter, asset.Selectors[0].Setting, "sound.one", "sound.two");
        AssertChoice(asset.InputBindingRows.SettingByParameter, asset.InputBindingRows.Setting, "input.player1", "input.player2");
        var reset = asset.UICommands[0].Actions[0];
        AssertChoice(reset.TargetByParameter, reset.Target, "input.player1", "input.player2");
        Assert.Equal(new[] { ("player", "one"), ("arrival", "back") }, asset.UICommands[1].Actions[0].Parameters.Select(pair => (pair.Key, pair.Value)));
    }

    private static void AssertChoice(UIScreenParameterChoiceData choice, string text, string one, string two)
        => Assert.Equal(("player", one, two, two), (choice.Parameter, choice.Values["one"], choice.Values["two"], text));

    [Theory]
    [InlineData(Fields)]
    [InlineData(Parameters)]
    [InlineData("")]
    [InlineData(""" "default_focus": "rowA", "on_open_command": "Enter" """)]
    public void TheEditor_WritesTheSameDocumentBack(string fields)
    {
        Assert.True(EditorAssetJsonSerializer.TrySerialize(Load(fields), out var saved));

        saved.Remove("version");
        Assert.Equal(Sorted(JObject.Parse(Envelope(fields))).ToString(), Sorted(saved).ToString());
    }

    // The order of the fields is not part of the format; the one of the values of a parameter is kept, see below.
    private static JToken Sorted(JToken token) => token switch
    {
        JObject node => new JObject(node.Properties().OrderBy(property => property.Name, StringComparer.Ordinal).Select(property => new JProperty(property.Name, Sorted(property.Value)))),
        JArray array => new JArray(array.Select(Sorted)),
        _ => token,
    };

    [Fact]
    public void TheEditor_KeepsTheOrderOfTheValues()
    {
        Assert.True(EditorAssetJsonSerializer.TrySerialize(Load(Fields), out var saved));

        Assert.Equal(new[] { "two", "one" }, ((JObject)saved["on_open_command"]!["values"]!).Properties().Select(property => property.Name));
    }

    [Fact]
    public void LoadingAgain_ForgetsThePreviousFields()
    {
        var asset = Load(Fields);
        asset.Load(JObject.Parse(Envelope("")));

        Assert.Empty(asset.Parameters);
        Assert.Null(asset.DefaultFocusByParameter);
        Assert.Null(asset.OnOpenCommandByParameter);
        Assert.Empty(asset.DefaultFocus);
        Assert.Empty(asset.CommandFormatErrors);
    }

    [Theory]
    [InlineData("\"parameters\": {}", "parameters must be an array")]
    [InlineData("\"parameters\": [ 1 ]", "parameters[0] must be an object")]
    [InlineData("\"parameters\": [ { \"name\": 1 } ]", "parameters[0].name must be a string")]
    [InlineData("\"parameters\": [ { \"default\": true } ]", "parameters[0].default must be a string")]
    [InlineData("\"parameters\": [ { \"options\": {} } ]", "parameters[0].options must be an array")]
    [InlineData("\"parameters\": [ { \"options\": [ \"one\" ] } ]", "parameters[0].options[0] must be an object")]
    [InlineData("\"parameters\": [ { \"options\": [ { \"value\": 1 } ] } ]", "parameters[0].options[0].value must be a string")]
    [InlineData("\"parameters\": [ { \"options\": [ { \"markers\": \"a\" } ] } ]", "parameters[0].options[0].markers must be an array")]
    [InlineData("\"parameters\": [ { \"options\": [ { \"markers\": [ \"a\", 1 ] } ] } ]", "parameters[0].options[0].markers[1] must be a string")]
    [InlineData("\"default_focus\": 1", "'default_focus' must be a string")]
    [InlineData("\"default_focus\": {}", "'default_focus' must be a string or {")]
    [InlineData("\"default_focus\": { \"parameter\": \"p\" }", "'default_focus' must be a string or {")]
    [InlineData("\"default_focus\": { \"parameter\": 1, \"values\": {} }", "'default_focus' must be a string or {")]
    [InlineData("\"default_focus\": { \"parameter\": \"p\", \"values\": [] }", "'default_focus' must be a string or {")]
    [InlineData("\"default_focus\": { \"parameter\": \"p\", \"values\": {}, \"other\": 1 }", "'default_focus' must be a string or {")]
    [InlineData("\"default_focus\": { \"parameter\": \"p\", \"values\": { \"one\": 1 } }", "'default_focus'.values.one must be a string")]
    [InlineData("\"cancel_command\": { \"parameter\": \"p\", \"values\": {} }", "'cancel_command' must be a string, but is a Object")]
    [InlineData("\"ui_commands\": [ { \"name\": \"a\", \"actions\": [ { \"type\": \"open_screen\", \"target\": { \"parameter\": \"p\", \"values\": {} } } ] } ]", "ui_commands[0].actions[0].target must be a string, but is a Object")]
    [InlineData("\"ui_commands\": [ { \"name\": \"a\", \"actions\": [ { \"type\": \"open_screen\", \"parameters\": [] } ] } ]", "ui_commands[0].actions[0].parameters must be an object")]
    [InlineData("\"ui_commands\": [ { \"name\": \"a\", \"actions\": [ { \"type\": \"open_screen\", \"parameters\": { \"player\": 2 } } ] } ]", "ui_commands[0].actions[0].parameters.player must be a string")]
    public void AMalformedField_IsReportedWithItsPlace_AndDoesNotThrow(string fields, string expected)
    {
        Assert.Contains(expected, Assert.Single(Load(fields).CommandFormatErrors));
    }
}
