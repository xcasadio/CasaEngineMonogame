using CasaEngine.Engine;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Configuration;

/// <summary><see cref="ProjectSettings.UIGamePads"/> is optional (ADR-0404): a project file without it lets the first
/// gamepad drive the UI, and it is written only when set.</summary>
// Mutates the global project settings and engine environment: serialized collection.
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ProjectSettingsUIGamePadsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-settings-" + Guid.NewGuid().ToString("N"));
    private readonly string _fileName;
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _previousMapping = GameSettings.ProjectSettings.UIInputMapping;
    private readonly string _previousDll = GameSettings.ProjectSettings.GameplayDllName;
    private readonly UIGamePadSelection? _previousGamePads = GameSettings.ProjectSettings.UIGamePads;

    public ProjectSettingsUIGamePadsTests()
    {
        Directory.CreateDirectory(_directory);
        _fileName = Path.Combine(_directory, "Project.json");
        GameSettings.ProjectSettings.GameplayDllName = string.Empty;
        GameSettings.ProjectSettings.UIInputMapping = "ui-mapping";
        GameSettings.ProjectSettings.UIGamePads = null;
    }

    public void Dispose()
    {
        GameSettings.ProjectSettings.UIGamePads = _previousGamePads;
        GameSettings.ProjectSettings.UIInputMapping = _previousMapping;
        GameSettings.ProjectSettings.GameplayDllName = _previousDll;
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void AProjectWithoutTheKey_LoadsNone_AndSavesNone()
    {
        ProjectSettingsHelper.Save(_fileName);
        Assert.False(JObject.Parse(File.ReadAllText(_fileName)).ContainsKey("UIGamePads"));

        GameSettings.ProjectSettings.UIGamePads = UIGamePadSelection.All;
        ProjectSettingsHelper.Load(_fileName);

        Assert.Null(GameSettings.ProjectSettings.UIGamePads);
    }

    [Theory]
    [InlineData("\"All\"", true, new[] { PlayerIndex.One, PlayerIndex.Two, PlayerIndex.Three, PlayerIndex.Four })]
    [InlineData("[1,2]", false, new[] { PlayerIndex.One, PlayerIndex.Two })]
    [InlineData("[4,2]", false, new[] { PlayerIndex.Four, PlayerIndex.Two })]
    [InlineData("[1,2,3,4]", false, new[] { PlayerIndex.One, PlayerIndex.Two, PlayerIndex.Three, PlayerIndex.Four })]
    public void AValue_IsLoaded_AndSavedAsItWasWritten(string json, bool isAll, PlayerIndex[] expected)
    {
        Write(json);

        ProjectSettingsHelper.Load(_fileName);

        var selection = GameSettings.ProjectSettings.UIGamePads;
        Assert.Equal(isAll, selection.IsAll);
        Assert.Equal(expected, selection.PlayerIndices);

        ProjectSettingsHelper.Save(_fileName);
        Assert.True(JToken.DeepEquals(JToken.Parse(json), JObject.Parse(File.ReadAllText(_fileName))["UIGamePads"]));
    }

    [Theory]
    [InlineData("null", "null")]
    [InlineData("\"all\"", "\"all\"")]
    [InlineData("2", "2")]
    [InlineData("true", "true")]
    [InlineData("{}", "{}")]
    [InlineData("[]", "[]")]
    [InlineData("[1,5]", "holds 5")]
    [InlineData("[0]", "holds 0")]
    [InlineData("[99999999999999999999]", "holds 99999999999999999999")]
    [InlineData("[\"1\"]", "holds \"1\"")]
    [InlineData("[1.0]", "holds 1.0")]
    [InlineData("[2,1,2]", "gamepad 2 twice")]
    public void AnInvalidValue_StopsTheLoad_WithAMessageThatNamesTheKeyAndTheValue(string json, string expected)
    {
        Write(json);

        var error = Assert.Throws<InvalidDataException>(() => ProjectSettingsHelper.Load(_fileName));

        Assert.Contains("'UIGamePads'", error.Message);
        Assert.Contains(expected, error.Message);
    }

    [Fact]
    public void TheKeyWithoutAUIInputMapping_StopsTheLoad()
    {
        GameSettings.ProjectSettings.UIInputMapping = string.Empty;
        Write("\"All\"");

        var error = Assert.Throws<InvalidDataException>(() => ProjectSettingsHelper.Load(_fileName));

        Assert.Contains("'UIGamePads' needs a 'UIInputMapping'", error.Message);
    }

    [Fact]
    public void ASelectionBuiltInCode_FollowsTheSameRules()
    {
        Assert.Throws<ArgumentException>(() => UIGamePadSelection.Of());
        Assert.Throws<ArgumentException>(() => UIGamePadSelection.Of(PlayerIndex.One, PlayerIndex.One));
        Assert.Throws<ArgumentException>(() => UIGamePadSelection.Of((PlayerIndex)4));
        Assert.False(UIGamePadSelection.Of(PlayerIndex.Three).IsAll);
    }

    private void Write(string json)
    {
        ProjectSettingsHelper.Save(_fileName);
        var document = JObject.Parse(File.ReadAllText(_fileName));
        document["UIGamePads"] = JToken.Parse(json);
        File.WriteAllText(_fileName, document.ToString());
    }
}
