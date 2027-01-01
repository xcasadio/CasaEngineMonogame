using CasaEngine.Framework.Configuration.Project;
using Xunit;

namespace CasaEngine.Tests.Application;

public sealed class LauncherLogFileTests : IDisposable
{
    private const string UserFolder = @"C:\Users\player\AppData\Local";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "casaengine-launcher-" + Guid.NewGuid().ToString("N"));

    public LauncherLogFileTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void TheLogGoesBesideTheSaveGamesOfTheProject()
    {
        var file = LauncherLogFile.Resolve(null, UserFolder, "My Game");

        Assert.Equal(Path.Combine(UserFolder, "My Game", "Logs", "log.txt"), file);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Project name undefined")]
    [InlineData("CON")]
    [InlineData("a<b")]
    [InlineData(@"..\elsewhere")]
    public void AProjectWithoutAUsableNameUsesTheCommonLog(string? projectName)
    {
        var file = LauncherLogFile.Resolve(null, UserFolder, projectName!);

        Assert.Equal(Path.Combine(UserFolder, "CasaEngine", "Logs", "log.txt"), file);
    }

    [Fact]
    public void TheEnvironmentVariableChoosesTheFile()
    {
        Assert.Equal(@"E:\trial\log.txt", LauncherLogFile.Resolve(@"E:\trial\log.txt", UserFolder, "My Game"));
    }

    [Fact]
    public void AnEmptyVariableIsIgnored()
    {
        var file = LauncherLogFile.Resolve("", UserFolder, "My Game");

        Assert.Equal(Path.Combine(UserFolder, "My Game", "Logs", "log.txt"), file);
    }

    [Fact]
    public void WithoutAUserFolderThereIsNoLog()
    {
        Assert.Null(LauncherLogFile.Resolve(null, "", "My Game"));
    }

    [Fact]
    public void TheProjectNameIsReadFromTheProjectFile()
    {
        var file = WriteProject("{ \"ProjectName\": \"My Game\" }");

        Assert.Equal("My Game", ProjectSettingsHelper.ReadProjectName(file));
    }

    [Theory]
    [InlineData("{ }")]
    [InlineData("{ \"ProjectName\": 12 }")]
    [InlineData("not json")]
    [InlineData("[ ]")]
    public void AnInvalidProjectFileGivesNoName(string content)
    {
        Assert.Null(ProjectSettingsHelper.ReadProjectName(WriteProject(content)));
    }

    [Fact]
    public void AMissingProjectFileGivesNoName()
    {
        Assert.Null(ProjectSettingsHelper.ReadProjectName(Path.Combine(_folder, "missing.json")));
    }

    [Fact]
    public void TheLogOfThePreviousStartIsKeptOnce()
    {
        var log = Path.Combine(_folder, "log.txt");
        var previous = Path.Combine(_folder, "log.previous.txt");
        File.WriteAllText(log, "crash");
        File.WriteAllText(previous, "older");

        LauncherLogFile.KeepPrevious(log);

        Assert.False(File.Exists(log));
        Assert.Equal("crash", File.ReadAllText(previous));
    }

    [Fact]
    public void WithoutAPreviousLogNothingChanges()
    {
        var previous = Path.Combine(_folder, "log.previous.txt");
        File.WriteAllText(previous, "older");

        LauncherLogFile.KeepPrevious(Path.Combine(_folder, "log.txt"));

        Assert.Equal("older", File.ReadAllText(previous));
    }

    // A second copy of the game: the first holds the log.
    [Fact]
    public void ALogHeldByARunningGameStaysWhereItIs()
    {
        var log = Path.Combine(_folder, "log.txt");
        var previous = Path.Combine(_folder, "log.previous.txt");
        File.WriteAllText(previous, "older");
        using var holder = new FileStream(log, FileMode.Create, FileAccess.Write, FileShare.Read);

        LauncherLogFile.KeepPrevious(log);

        Assert.True(File.Exists(log));
        Assert.Equal("older", File.ReadAllText(previous));
    }

    [Theory]
    [InlineData("Épopée")]
    [InlineData("Game: next")]
    public void ARefusedNameIsReported(string projectName)
    {
        var warning = LauncherLogFile.NameWarning(projectName);

        Assert.NotNull(warning);
        Assert.Contains(projectName, warning);
    }

    [Theory]
    [InlineData("My Game")]
    [InlineData(null)]
    public void AUsableOrUnreadNameSaysNothing(string? projectName)
    {
        Assert.Null(LauncherLogFile.NameWarning(projectName!));
    }

    private string WriteProject(string content)
    {
        var file = Path.Combine(_folder, "project.json");
        File.WriteAllText(file, content);
        return file;
    }
}
