using CasaEngine.Core.Logging;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.SaveGames;
using CasaEngine.Framework.UserSettings;
using Microsoft.Xna.Framework.Input;
using Newtonsoft.Json.Linq;
using Xunit;
using static CasaEngine.Tests.UserSettings.InputBindingSettingTests;

namespace CasaEngine.Tests.UserSettings;

/// <summary>The buttons of a player in the settings file (ADR-0398): the changed actions only, and only a real exchange.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class InputBindingFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "CasaEngine-InputBindingFile-" + Guid.NewGuid().ToString("N"));
    private readonly CapturingLogger _logger = new();

    public InputBindingFileTests()
    {
        Logs.AddLogger(_logger);
        Directory.CreateDirectory(_folder);
    }

    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        Logs.Close();
        Directory.Delete(_folder, recursive: true);
    }

    /// <summary>A launch of the game: new copies of the asset, then the settings and their file.</summary>
    private UserSettingsService Launch(Func<ButtonsMapping>? mapping = null, UserSettingsAsset? declaration = null)
    {
        var mappings = new PlayerInputMappings(new InputMappingManager());
        mappings.Load(mapping ?? Mapping);
        var service = new UserSettingsService();
        service.Start(declaration ?? Declaration(), new SaveGameFileStorage(_folder, UserFileKind.UserSettings), null, mappings);
        return service;
    }

    private static string ButtonsOf(UserSettingsService service, string setting = Player1)
        => string.Join(" ", service.GetDefinition(setting).Actions.Select(action => service.GetButton(setting, action)));

    private void WriteFile(string player1)
        => File.WriteAllText(FilePath, $$"""{ "settings": { "game.hints": false, "input.player1": {{player1}} } }""");

    private const string Defaults = """ "defaults": { "Attack": "A", "Guard": "B", "Jump": "X" } """;

    [Fact]
    public void AnExchange_IsActiveAtTheNextLaunch_AndTheFileHoldsTheChangedActionsOnly()
    {
        var first = Launch();
        first.SwapButtons(Player1, "Attack", "Guard");
        Assert.Equal(UserSettingsSaveStatus.Saved, first.Save());

        var next = Launch();

        Assert.Equal("B A X", ButtonsOf(next));
        Assert.Equal("A B X", ButtonsOf(next, Player2));
        Assert.Empty(_logger.Problems);
        Assert.Contains(_logger.Infos, message => message.Contains("file Loaded, input.player1=(Attack B, Guard A, Jump X), input.player2=(Attack A, Guard B, Jump X), game.hints=true"));
        Assert.True(JToken.DeepEquals(
            JObject.Parse($$"""{ "settings": { "input.player1": { "buttons": { "Attack": "B", "Guard": "A" }, {{Defaults}} }, "game.hints": true } }"""),
            JObject.Parse(File.ReadAllText(FilePath))));
    }

    [Fact]
    public void Reload_GivesTheSavedButtonsBack_AndRaisesTheEventForTheSettingsThatChanged()
    {
        var service = Launch();
        service.SwapButtons(Player1, "Attack", "Guard");
        service.Save();
        service.SwapButtons(Player1, "Attack", "Jump");
        service.SwapButtons(Player2, "Attack", "Jump");
        var seen = new List<string>();
        service.SettingChanged += name => seen.Add($"{name}: {ButtonsOf(service)}, {ButtonsOf(service, Player2)}");

        Assert.Equal(UserSettingsLoadStatus.Loaded, service.Reload());
        Assert.Equal(new[] { "input.player1: B A X, A B X", "input.player2: B A X, A B X" }, seen);

        Assert.Equal(UserSettingsLoadStatus.Loaded, service.Reload());
        Assert.Equal(2, seen.Count);
    }

    public static TheoryData<string> RefusedChoices => new()
    {
        $$"""{ "buttons": { "Attack": "B" }, {{Defaults}} }""",
        $$"""{ "buttons": { "Attack": "Y" }, {{Defaults}} }""",
        $$"""{ "buttons": { "Attack": "B", "Guard": "A", "Nope": "X" }, {{Defaults}} }""",
        $$"""{ "buttons": { "Attack": "b", "Guard": "A" }, {{Defaults}} }""",
        $$"""{ "buttons": { "Attack": "8192", "Guard": "A" }, {{Defaults}} }""",
        $$"""{ "buttons": { "Attack": 8192, "Guard": "A" }, {{Defaults}} }""",
        $$"""{ "buttons": { "Attack": "None" }, {{Defaults}} }""",
        $$"""{ "buttons": [], {{Defaults}} }""",
        $$"""{ {{Defaults}} }""",
        """{ "buttons": { "Attack": "B", "Guard": "A" } }""",
        """{ "buttons": {}, "defaults": { "Attack": "A", "Guard": "A" } }""",
        "\"A\"",
        "null",
    };

    [Theory]
    [MemberData(nameof(RefusedChoices))]
    public void AChoiceThatIsNotAnExchange_RefusesTheWholeFile(string player1)
    {
        WriteFile(player1);

        var service = Launch();

        Assert.Equal("A B X", ButtonsOf(service));
        Assert.True(service.GetBoolean("game.hints"));
        Assert.Contains(_logger.Problems, message => message.Contains(FilePath) && message.Contains(Player1));

        service.SwapButtons(Player1, "Guard", "Jump");
        Assert.Equal(UserSettingsLoadStatus.Invalid, service.Reload());
        Assert.Equal("A X B", ButtonsOf(service));
    }

    [Fact]
    public void ADefaultChangedByANewVersion_ReachesTheActionsThePlayerDidNotChange()
    {
        WriteFile($$"""{ "buttons": { "Attack": "B", "Guard": "A" }, {{Defaults}} }""");

        var service = Launch(() => Mapping(Buttons.A, Buttons.B, Buttons.Y));

        Assert.Equal("B A Y", ButtonsOf(service));
        Assert.Empty(_logger.Problems);
    }

    [Fact]
    public void AChoiceTheNewDefaultsNoLongerPermit_TakesThem_AndTheRestOfTheFileIsApplied()
    {
        WriteFile($$"""{ "buttons": { "Attack": "X", "Jump": "A" }, {{Defaults}} }""");

        var service = Launch(() => Mapping(Buttons.A, Buttons.B, Buttons.Y));

        Assert.Equal("A B Y", ButtonsOf(service));
        Assert.False(service.GetBoolean("game.hints"));
        Assert.Contains($"'{Player1}'", Assert.Single(_logger.Problems));
    }

    [Theory]
    [InlineData("""{ "Attack": "B", "Guard": "A" }""", "B A", 0)]
    [InlineData("""{ "Attack": "X", "Jump": "A" }""", "A B", 1)]
    public void AnActionANewVersionRemoved_IsIgnored_UnlessItHoldsAButtonOfAnother(string buttons, string expected, int warnings)
    {
        WriteFile($$"""{ "buttons": {{buttons}}, {{Defaults}} }""");
        var declaration = new UserSettingsAsset();
        declaration.Add(UserSettingDefinition.InputBindings(Player1, 1, new[] { "Attack", "Guard" }));

        Assert.Equal(expected, ButtonsOf(Launch(null, declaration)));
        Assert.Equal(warnings, _logger.Problems.Count);
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Problems { get; } = new();
        public List<string> Infos { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) => Infos.Add(msg);
        public void WriteWarning(string msg) => Problems.Add(msg);
        public void WriteError(string msg) => Problems.Add(msg);
    }
}
