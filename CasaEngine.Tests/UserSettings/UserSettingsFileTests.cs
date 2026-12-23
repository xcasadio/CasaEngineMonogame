using System.Text;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.SaveGames;
using CasaEngine.Framework.UserSettings;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.UserSettings;

/// <summary>Saving and reloading the player settings (ADR-0406): a damaged file is never applied in part, and never throws.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class UserSettingsFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "CasaEngine-UserSettingsFile-" + Guid.NewGuid().ToString("N"));
    private readonly CapturingLogger _logger = new();

    public UserSettingsFileTests() => Logs.AddLogger(_logger);

    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        Logs.Close();

        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private static UserSettingsAsset Declaration()
    {
        var asset = new UserSettingsAsset();
        asset.Add(UserSettingDefinition.Choice("audio.output", new[] { "stereo", "mono" }, "stereo"));
        asset.Add(UserSettingDefinition.Boolean("game.hints", true));
        asset.Add(UserSettingDefinition.Choice("game.speed", new[] { "slow", "normal", "fast" }, "normal"));
        return asset;
    }

    private UserSettingsService StartedService()
    {
        var service = new UserSettingsService();
        service.Start(Declaration(), new SaveGameFileStorage(_folder, UserFileKind.UserSettings));
        return service;
    }

    private void WriteFile(string text) => WriteFile(Encoding.UTF8.GetBytes(text));

    private void WriteFile(byte[] data)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(FilePath, data);
    }

    private static string Values(UserSettingsService service)
        => string.Join(" ", service.Settings.Select(setting => service.GetValue(setting.Name)));

    [Fact]
    public void TheFirstLaunch_UsesTheDefaults_AndLogsNoError()
    {
        var service = StartedService();

        Assert.Equal("stereo true normal", Values(service));
        Assert.Equal(UserSettingsLoadStatus.NotFound, service.Reload());
        Assert.Empty(_logger.Problems);
        Assert.False(Directory.Exists(_folder));
    }

    [Fact]
    public void ASavedValue_IsFoundAtTheNextLaunch_AndAnUnsavedOneIsNot()
    {
        var first = StartedService();
        first.SetValue("audio.output", "mono");
        first.SetBoolean("game.hints", false);
        Assert.Equal(UserSettingsSaveStatus.Saved, first.Save());
        first.SetValue("game.speed", "fast");

        Assert.Equal("mono false normal", Values(StartedService()));
        Assert.True(JToken.DeepEquals(
            JObject.Parse("""{ "settings": { "audio.output": "mono", "game.hints": false, "game.speed": "normal" } }"""),
            JObject.Parse(File.ReadAllText(FilePath))));
        Assert.Equal(new[] { FilePath }, Directory.GetFiles(_folder));
    }

    [Fact]
    public void Reload_GivesTheSavedValuesBack_AndRaisesTheEventOnlyForTheOnesThatChanged_OnceAllAreActive()
    {
        var service = StartedService();
        service.SetValue("audio.output", "mono");
        service.Save();
        service.SetValue("audio.output", "stereo");
        service.SetValue("game.speed", "slow");
        var seen = new List<string>();
        service.SettingChanged += name => seen.Add(name + ": " + Values(service));

        Assert.Equal(UserSettingsLoadStatus.Loaded, service.Reload());

        Assert.Equal(new[] { "audio.output: mono true normal", "game.speed: mono true normal" }, seen);
    }

    [Fact]
    public void AFileOfAnotherVersion_IsRead_MissingSettingAtItsDefault_UnknownNameIgnored()
    {
        WriteFile("""{ "settings": { "removed.setting": 12, "audio.output": "mono" }, "other": [] }""");
        var service = StartedService();
        Assert.Equal("mono true normal", Values(service));

        // Also when the active value is not the default.
        service.SetValue("game.speed", "fast");
        Assert.Equal(UserSettingsLoadStatus.Loaded, service.Reload());
        Assert.Equal("mono true normal", Values(service));
        Assert.Empty(_logger.Problems);
    }

    [Fact]
    public void AByteOrderMarkAndComments_LeftByATextEditor_AreAccepted()
    {
        WriteFile(Encoding.UTF8.Preamble.ToArray().Concat(Encoding.UTF8.GetBytes("// mine\n{ \"settings\": { \"game.hints\": false } } // end")).ToArray());

        Assert.Equal("stereo false normal", Values(StartedService()));
    }

    public static TheoryData<string> DamagedFiles => new()
    {
        "",
        "{",
        "not json",
        "null",
        "[]",
        "{}",
        """{ "settings": [] }""",
        """{ "settings": null }""",
        """{ "settings": { "audio.output": "mono", "game.speed": "warp" } }""",
        """{ "settings": { "audio.output": "mono", "game.speed": "Fast" } }""",
        """{ "settings": { "audio.output": "mono", "game.speed": 2 } }""",
        """{ "settings": { "audio.output": "mono", "game.speed": null } }""",
        """{ "settings": { "audio.output": "mono", "game.hints": "false" } }""",
        """{ "settings": { "audio.output": "mono", "game.hints": 0 } }""",
        """{ "settings": { "audio.output": "mono", "audio.output": "mono" } }""",
        """{ "settings": { "audio.output": "mono" } } { }""",
        """{ "settings": { "audio.output": "mono", "x": new () } }""",
        """{ "settings": { "audio.output": "mono", "x": new Date(1) } } new ()""",
        """{ "settings": { "audio.output": "mono", "game.speed": "fa""",
        """{ "settings": { "audio.output": "mono", "deep": [[[[[[[[[[[[1]]]]]]]]]]]] } }""",
    };

    [Theory]
    [MemberData(nameof(DamagedFiles))]
    public void ADamagedFile_ChangesNothing_AndIsNamedInTheLog(string text)
    {
        WriteFile(text);

        AssertRefused(UserSettingsLoadStatus.Invalid);
    }

    [Fact]
    public void AFileThatIsNotUtf8_ChangesNothing()
    {
        WriteFile(Encoding.UTF8.GetBytes("""{ "settings": { "audio.output": "mono", "x": "?" } }""").Select(b => b == '?' ? (byte)0xFF : b).ToArray());

        AssertRefused(UserSettingsLoadStatus.Invalid);
    }

    [Fact]
    public void AFileThatIsTooLarge_ChangesNothing()
    {
        WriteFile("""{ "settings": { "audio.output": "mono" } }""" + new string(' ', SaveGameFileStorage.MaxSlotSizeBytes));

        AssertRefused(UserSettingsLoadStatus.Invalid);
    }

    [Fact]
    public void AFileAnotherProgramHolds_ChangesNothing_OnAReadAndOnAWrite()
    {
        const string text = """{ "settings": { "audio.output": "mono" } }""";
        WriteFile(text);

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var service = AssertRefused(UserSettingsLoadStatus.IoError);
            Assert.Equal(UserSettingsSaveStatus.IoError, service.Save());
            Assert.Equal("stereo false fast", Values(service));
        }

        Assert.Equal(text, File.ReadAllText(FilePath));
        Assert.Equal(new[] { FilePath }, Directory.GetFiles(_folder));
    }

    // At startup the defaults stay, and later the active values stay, with no event.
    private UserSettingsService AssertRefused(UserSettingsLoadStatus expected)
    {
        var service = StartedService();
        Assert.Equal("stereo true normal", Values(service));
        Assert.Contains(_logger.Problems, message => message.Contains(FilePath));

        service.SetBoolean("game.hints", false);
        service.SetValue("game.speed", "fast");
        var changes = new List<string>();
        service.SettingChanged += changes.Add;

        Assert.Equal(expected, service.Reload());
        Assert.Equal("stereo false fast", Values(service));
        Assert.Empty(changes);
        return service;
    }

    [Fact]
    public void WithoutAFile_TheSavesStayInMemory_UntilTheNextStart()
    {
        var service = new UserSettingsService();
        service.Start(Declaration(), null);
        Assert.Equal(UserSettingsLoadStatus.NotFound, service.Reload());
        service.SetValue("game.speed", "fast");
        Assert.Equal(UserSettingsSaveStatus.Saved, service.Save());
        service.SetValue("game.speed", "slow");

        Assert.Equal(UserSettingsLoadStatus.Loaded, service.Reload());
        Assert.Equal("fast", service.GetValue("game.speed"));

        service.Start(Declaration(), null);
        Assert.Equal("normal", service.GetValue("game.speed"));
        Assert.Equal(UserSettingsLoadStatus.NotFound, service.Reload());
    }

    [Fact]
    public void AProjectWithoutSettings_TouchesNoFile()
    {
        var service = new UserSettingsService();
        service.Start(null, new SaveGameFileStorage(() => throw new Xunit.Sdk.XunitException("resolved"), () => null, UserFileKind.UserSettings));

        Assert.Equal(UserSettingsLoadStatus.NotFound, service.Reload());
        Assert.Equal(UserSettingsSaveStatus.Saved, service.Save());
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Problems { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Problems.Add(msg);
        public void WriteError(string msg) => Problems.Add(msg);
    }
}
