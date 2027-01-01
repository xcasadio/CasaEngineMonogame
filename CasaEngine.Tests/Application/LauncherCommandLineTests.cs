using Xunit;

namespace CasaEngine.Tests.Application;

public sealed class LauncherCommandLineTests : IDisposable
{
    private readonly string _baseDirectory = Path.Combine(Path.GetTempPath(), "casaengine-command-" + Guid.NewGuid().ToString("N"));

    public LauncherCommandLineTests()
    {
        Directory.CreateDirectory(_baseDirectory);
    }

    public void Dispose()
    {
        Directory.Delete(_baseDirectory, recursive: true);
    }

    [Fact]
    public void AGameBesideTheExecutableStartsWithoutAnArgument()
    {
        var project = PublishGame();

        var commandLine = Resolve();

        Assert.Equal(project, commandLine.ProjectFile);
        Assert.Empty(commandLine.GameArguments);
    }

    [Fact]
    public void AGameBesideTheExecutableReceivesEveryArgumentInOrder()
    {
        var project = PublishGame();

        var commandLine = Resolve("other.json", "--level", "3");

        Assert.Equal(project, commandLine.ProjectFile);
        Assert.Equal(new[] { "other.json", "--level", "3" }, commandLine.GameArguments);
    }

    [Fact]
    public void WithoutAGameFolderTheFirstArgumentIsTheProject()
    {
        var commandLine = Resolve("Sample/Sample.json", "--test");

        Assert.Equal(Path.GetFullPath("Sample/Sample.json"), commandLine.ProjectFile);
        Assert.Equal(new[] { "--test" }, commandLine.GameArguments);
    }

    [Fact]
    public void WithoutAGameFolderNorAnArgumentThereIsNoProject()
    {
        Assert.Null(Resolve().ProjectFile);
    }

    [Fact]
    public void AGameFolderWithoutAProjectFileIsIgnored()
    {
        Directory.CreateDirectory(Path.Combine(_baseDirectory, "Game"));

        Assert.Equal(Path.GetFullPath("a.json"), Resolve("a.json").ProjectFile);
    }

    // A name without a folder gave an empty project folder, and the launcher stopped.
    [Fact]
    public void AProjectNameWithoutAFolderHasOne()
    {
        var projectFile = Resolve("project.json").ProjectFile;

        Assert.NotEmpty(Path.GetDirectoryName(projectFile)!);
    }

    // The current folder is not asked: the project is found under the folder of the executable, as a full path.
    [Fact]
    public void TheProjectIsFoundBesideTheExecutableWhateverTheCurrentFolder()
    {
        PublishGame();

        var commandLine = Resolve();

        Assert.True(Path.IsPathFullyQualified(commandLine.ProjectFile));
        Assert.StartsWith(_baseDirectory, commandLine.ProjectFile);
        Assert.NotEqual(_baseDirectory, Environment.CurrentDirectory);
    }

    private string PublishGame()
    {
        var folder = Directory.CreateDirectory(Path.Combine(_baseDirectory, "Game")).FullName;
        var project = Path.Combine(folder, "project.json");
        File.WriteAllText(project, "{ }");
        return project;
    }

    private LauncherCommandLine Resolve(params string[] arguments)
        => LauncherCommandLine.Resolve(_baseDirectory, arguments, File.Exists);
}
