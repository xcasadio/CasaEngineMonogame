using CasaEngine.Engine;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Gameplay;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Configuration;

/// <summary>A project or gameplay mode file without a required key says which file and which key.</summary>
// Mutates the global project settings and engine environment: serialized collection.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ProjectSettingsMissingKeyTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("casa-keys-").FullName;
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _previousDll = GameSettings.ProjectSettings.GameplayDllName;

    public void Dispose()
    {
        GameSettings.ProjectSettings.GameplayDllName = _previousDll;
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    private static JObject CompleteProject() => new()
    {
        ["WindowTitle"] = "Title",
        ["ProjectName"] = "Name",
        ["FirstScreenName"] = "",
        ["FirstWorldLoaded"] = "",
        ["GameplayDllName"] = "",
    };

    [Theory]
    [InlineData("WindowTitle")]
    [InlineData("ProjectName")]
    [InlineData("FirstScreenName")]
    [InlineData("FirstWorldLoaded")]
    [InlineData("GameplayDllName")]
    public void AProjectWithoutARequiredKey_NamesTheFileAndTheKey(string key)
    {
        JObject project = CompleteProject();
        project.Remove(key);
        string fileName = Path.Combine(_directory, "Game.json");
        File.WriteAllText(fileName, project.ToString());

        var exception = Assert.Throws<InvalidDataException>(() => ProjectSettingsHelper.Load(fileName));

        Assert.Contains("Game.json", exception.Message);
        Assert.Contains($"'{key}'", exception.Message);
    }

    [Theory]
    [InlineData("IsFixedTimeStep", "\"maybe\"")]
    [InlineData("IsAudioMuted", "{ }")]
    [InlineData("IsMasterLimiterEnabled", "\"maybe\"")]
    [InlineData("FixedStepsPerSecond", "\"fast\"")]
    [InlineData("DebugWidth", "\"wide\"")]
    [InlineData("AudioBackend", "[ ]")]
    [InlineData("WindowTitle", "{ }")]
    public void ASettingOfTheWrongType_NamesTheFileAndTheKey(string key, string value)
    {
        JObject project = CompleteProject();
        project[key] = JToken.Parse(value);
        string fileName = Path.Combine(_directory, "Game.json");
        File.WriteAllText(fileName, project.ToString());

        var exception = Assert.Throws<InvalidDataException>(() => ProjectSettingsHelper.Load(fileName));

        Assert.Contains("Game.json", exception.Message);
        Assert.Contains($"'{key}'", exception.Message);
    }

    [Theory]
    [InlineData("{ \"WindowTitle\": ")]
    [InlineData("{ \"WindowTitle\": \"a\", \"ProjectName\": \"b\", \"FirstScreenName\": \"\", \"IsFixedTimeStep\": \"maybe\" }")]
    public void AProjectThatCannotBeRead_NamesItsFile(string text)
    {
        string fileName = Path.Combine(_directory, "Game.json");
        File.WriteAllText(fileName, text);

        var exception = Assert.Throws<InvalidDataException>(() => ProjectSettingsHelper.Load(fileName));

        Assert.Contains("Game.json", exception.Message);
        Assert.NotNull(exception.InnerException);
    }

    [Fact]
    public void AProjectFileNamedWithoutAFolder_GivesTheFolderItIsIn()
    {
        string name = $"casa-keys-{Guid.NewGuid():N}.json";
        File.WriteAllText(name, CompleteProject().ToString());
        try
        {
            ProjectSettingsHelper.Load(name);

            Assert.Equal(Path.GetDirectoryName(Path.GetFullPath(name)), EngineEnvironment.ProjectPath);
        }
        finally
        {
            File.Delete(name);
        }
    }

    [Fact]
    public void AGameplayModeWithoutItsClass_NamesTheKey()
    {
        var mode = new GameplayModeAsset();
        var node = new JObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = "Race" };

        var exception = Assert.Throws<InvalidDataException>(() => mode.Load(node));

        Assert.Contains("'mode_class_name'", exception.Message);
        Assert.Contains("Race", exception.Message);
    }
}
