using CasaEngine.Framework.SaveGames;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UserSettings;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UI;

/// <summary>The actions <c>save_settings</c>, <c>reload_settings</c> and <c>reset_setting</c> (ADR-0407).</summary>
public sealed partial class DataDrivenScreenSelectorTests
{
    private const string AllResults = """ "succeeded_command": "Succeeded", "failed_command": "Failed" """;

    private string SettingsFile => Path.Combine(_root, "settings", "settings.json");

    [Theory]
    [InlineData("""{ "type": "save_settings" }, { "type": "quit" }""", "Command 'Run' has an action after 'save_settings', which must be the last one")]
    [InlineData("""{ "type": "reload_settings" }, { "type": "wait_fade" }""", "Command 'Run' has an action after 'reload_settings', which must be the last one")]
    [InlineData("""{ "type": "save_settings", "not_found_command": "Failed" }""", "gives a 'not_found_command' to 'save_settings'")]
    [InlineData("""{ "type": "save_settings", "succeeded_command": "Nothing" }""", "names 'Nothing' as its 'succeeded_command', which 'ui_commands' does not declare")]
    [InlineData("""{ "type": "save_settings", "failed_command": "Nothing" }""", "names 'Nothing' as its 'failed_command'")]
    [InlineData("""{ "type": "reload_settings", "not_found_command": "Nothing" }""", "names 'Nothing' as its 'not_found_command'")]
    [InlineData("""{ "type": "close_screen" }, { "type": "save_settings", "succeeded_command": "Succeeded" }""", "has a 'save_settings' with a result command after 'close_screen'")]
    [InlineData("""{ "type": "open_screen", "target": "Other" }, { "type": "reload_settings", "failed_command": "Failed" }""", "has a 'reload_settings' with a result command after 'open_screen'")]
    [InlineData("""{ "type": "save_settings", "target": "audio.output" }""", "gives the target 'audio.output' to 'save_settings'")]
    [InlineData("""{ "type": "reset_setting" }""", "has a 'reset_setting' action with no target")]
    [InlineData("""{ "type": "reset_setting", "target": "video.mode" }""", "resets setting 'video.mode', which the project does not declare")]
    public void AWrongSettingsAction_FailsTheLoad_NamingTheCommand(string actions, string expected)
    {
        string error = LoadFails(Running(actions));

        Assert.Contains("menu.uiscreen", error);
        Assert.Contains(expected, error);
    }

    [Theory]
    [InlineData("""{ "type": "save_settings" }""", "'save_settings'")]
    [InlineData("""{ "type": "reload_settings" }""", "'reload_settings'")]
    [InlineData("""{ "type": "reset_setting", "target": "audio.output" }""", "'reset_setting'")]
    public void ASettingsAction_NeedsAProjectWithSettings_AndCannotRunWhenAScreenOpens(string action, string type)
    {
        string error = LoadFails(Running(action), Context(hasSettings: false));
        Assert.Contains(type, error);
        Assert.Contains("the project declares no player settings", error);

        var envelope = Running(action);
        envelope["on_open_command"] = "Run";
        Assert.Contains($"has a {type} action: only", LoadFails(envelope));
    }

    [Fact]
    public void ASave_WritesTheFile_AndRunsOnlyTheCommandOfItsResult()
    {
        UseAFile();
        var screen = Open(Running($$"""{ "type": "save_settings", {{AllResults}} }"""));
        _settings.SetValue("audio.output", "stereo");
        Assert.False(File.Exists(SettingsFile));

        Tap(Keys.X);

        Assert.Equal(new[] { "world:succeeded" }, _calls);
        Assert.Contains("\"audio.output\": \"stereo\"", File.ReadAllText(SettingsFile));
        Assert.False(screen.IsCommandSuspended);

        using (new FileStream(SettingsFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Tap(Keys.X);
        }

        Assert.Equal(new[] { "world:succeeded", "world:failed" }, _calls);
    }

    [Fact]
    public void AReloadOfAFileAnotherProgramHolds_RunsTheCommandOfAFailure()
    {
        UseAFile();
        _settings.Save();
        Open(Running($$"""{ "type": "reload_settings", "not_found_command": "NotFound", {{AllResults}} }"""));

        using (new FileStream(SettingsFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Tap(Keys.X);
        }

        Assert.Equal(new[] { "world:failed" }, _calls);
    }

    [Theory]
    [InlineData(null, "world:not_found", "mono")]
    [InlineData("""{ "settings": { "audio.output": "stereo" } }""", "world:succeeded", "stereo")]
    [InlineData("""{ "settings": { "audio.output": "quad" } }""", "world:failed", "mono")]
    [InlineData("""{ "settings": { "audio.out""", "world:failed", "mono")]
    public void AReload_RunsTheCommandOfItsResult_AndTheSelectorsFollow(string text, string expectedCall, string expectedShown)
    {
        UseAFile();
        var envelope = Running($$"""{ "type": "reload_settings", "not_found_command": "NotFound", {{AllResults}} }""");
        envelope["selectors"] = new JArray(JObject.Parse(Sound));
        var screen = Open(envelope);
        if (text != null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
            File.WriteAllText(SettingsFile, text);
        }

        Tap(Keys.X);

        Assert.Equal(new[] { expectedCall }, _calls);
        Assert.Equal(expectedShown, Shown(screen));
    }

    [Fact]
    public void AResultWithNoCommand_RunsNothing()
    {
        var screen = Open(Running("""{ "type": "reload_settings", "succeeded_command": "Succeeded", "failed_command": "Failed" }"""));

        Tap(Keys.X);

        Assert.Empty(_calls);
        Assert.False(screen.IsCommandSuspended);
    }

    [Fact]
    public void AReset_GivesTheDefaultBack_AndMayComeBeforeAWait()
    {
        var screen = Open(Running("""{ "type": "reset_setting", "target": "audio.output" }, { "type": "wait_fade" }, { "type": "quit" }""", Sound));
        _settings.SetValue("audio.output", "stereo");
        _settings.SetBoolean("game.hints", false);

        Tap(Keys.X);

        Assert.Equal("mono", Shown(screen));
        Assert.False(_settings.GetBoolean("game.hints"));
        Assert.Equal(new[] { "quit" }, _calls);
    }

    [Fact]
    public void ACommandThatSavesAgainByItsOwnResult_DoesNotFreezeTheFrame_AndDropsTheInput()
    {
        var envelope = Running("""{ "type": "save_settings", "succeeded_command": "Run" }""", Sound);
        var screen = Open(envelope);

        Tap(Keys.X);

        Assert.True(screen.IsCommandSuspended);
        Tap(Keys.Right);
        Assert.Equal("mono", Shown(screen));
        Close(screen);
        Assert.False(screen.IsCommandSuspended);
    }

    /// <summary>A screen whose Cancel runs these actions, with one command per result.</summary>
    private static JObject Running(string actions, params string[] selectors)
    {
        var envelope = Envelope(selectors);
        var commands = (JArray)envelope["ui_commands"];
        commands.Add(JObject.Parse($$"""{ "name": "Run", "actions": [ {{actions}} ] }"""));
        commands.Add(JObject.Parse("""{ "name": "Succeeded", "actions": [ { "type": "change_world", "target": "succeeded" } ] }"""));
        commands.Add(JObject.Parse("""{ "name": "Failed", "actions": [ { "type": "change_world", "target": "failed" } ] }"""));
        commands.Add(JObject.Parse("""{ "name": "NotFound", "actions": [ { "type": "change_world", "target": "not_found" } ] }"""));
        envelope["cancel_command"] = "Run";
        return envelope;
    }

    private void UseAFile()
        => _settings.Start(
            UserSettingsAssetTests.Load("""
                [ { "name": "audio.output", "type": "choice", "values": [ "stereo", "mono" ], "default": "mono" },
                  { "name": "game.hints", "type": "boolean", "default": true } ]
                """),
            new SaveGameFileStorage(Path.GetDirectoryName(SettingsFile), UserFileKind.UserSettings));
}
