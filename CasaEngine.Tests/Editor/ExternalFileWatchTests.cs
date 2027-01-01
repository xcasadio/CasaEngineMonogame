using CasaEngine.Editor.Controls;
using CasaEngine.Engine.Environment;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Following a file must not hold the folders above it. The project path is global state.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ExternalFileWatchTests : IDisposable
{
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _project = Directory.CreateTempSubdirectory("casa-file-watch-").FullName;
    private readonly ExternalFileWatch _watch = new();

    public ExternalFileWatchTests() => EngineEnvironment.ProjectPath = _project;

    public void Dispose()
    {
        _watch.Dispose();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_project, recursive: true);
    }

    [Fact]
    public void AFolderAboveAFollowedFile_CanStillBeMoved()
    {
        string folder = Path.Combine(_project, "Chars", "Hero");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "hero.entity"), "first");
        _watch.Follow(Path.Combine(folder, "hero.entity"));

        Directory.Move(Path.Combine(_project, "Chars"), Path.Combine(_project, "Cast"));
    }

    [Fact]
    public void AWriteInASubfolderOfTheProject_IsSignalled()
    {
        string folder = Path.Combine(_project, "Chars");
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, "hero.entity");
        File.WriteAllText(file, "first");
        _watch.Follow(file);

        File.WriteAllText(file, "second");

        Assert.True(SpinWait.SpinUntil(_watch.TakeSignal, TimeSpan.FromSeconds(5)));
        Assert.NotNull(_watch.ReadChange());
    }
}
