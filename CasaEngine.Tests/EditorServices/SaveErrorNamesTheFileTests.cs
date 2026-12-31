using CasaEngine.Editor;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Configuration;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Scene.World;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// A save that fails names the file of the author, never only the temporary one beside it (ADR-0528): that message is what
/// "Save Project" shows.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SaveErrorNamesTheFileTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("casa-save-error-");
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;

    public SaveErrorNamesTheFileTests() => EngineEnvironment.ProjectPath = _root.FullName;

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        foreach (var file in _root.GetFiles())
        {
            file.IsReadOnly = false;
        }

        _root.Delete(recursive: true);
    }

    [Theory]
    [InlineData("level.world")]
    [InlineData("project.json")]
    [InlineData("AssetInfos.json")]
    public void SaveProject_NamesTheReadOnlyFile(string fileName)
    {
        string path = Path.Combine(_root.FullName, fileName);
        File.WriteAllText(path, "old");
        File.SetAttributes(path, FileAttributes.ReadOnly);
        Action save = fileName switch
        {
            "level.world" => () => EditorWorldWriter.SaveWorld(new World { FileName = fileName }),
            "project.json" => () => ProjectSettingsJsonWriter.Save(path),
            _ => EditorAssetCatalogService.Save,
        };
        var shown = new List<string>();
        Exception? thrown = null;

        Assert.False(GameEditor.TryPersistWorld(() =>
        {
            try
            {
                save();
            }
            catch (Exception exception)
            {
                thrown = exception;
                throw;
            }

            return true;
        }, shown.Add));

        AssertNames(path, Assert.Single(shown));
        Assert.IsType<UnauthorizedAccessException>(thrown);
        Assert.IsType<UnauthorizedAccessException>(thrown!.InnerException);
    }

    [Fact]
    public void AMissingFolder_NamesTheFile()
    {
        string path = Path.Combine(_root.FullName, "missing", "a.material");

        var thrown = Assert.Throws<DirectoryNotFoundException>(() => SafeFileWrite.Write(path, [1]));

        AssertNames(path, thrown.Message);
        Assert.IsType<DirectoryNotFoundException>(thrown.InnerException);
    }

    [Fact]
    public void AFullDisk_NamesTheFile_AndKeepsItsCode()
    {
        string path = Path.Combine(_root.FullName, "a.material");
        var full = new IOException("There is not enough space on the disk.", unchecked((int)0x80070070));

        var thrown = Assert.Throws<IOException>(() => SafeFileWrite.Write(path, _ => throw full));

        AssertNames(path, thrown.Message);
        Assert.Contains(full.Message, thrown.Message);
        Assert.Equal(full.HResult, thrown.HResult);
        Assert.Same(full, thrown.InnerException);
    }

    [Fact]
    public void AMessageThatNamesTheFileAlready_IsNotChanged()
    {
        string path = Path.Combine(_root.FullName, "a.material");
        var named = new IOException($"'{path}' cannot be written.");

        var thrown = Assert.Throws<IOException>(() => SafeFileWrite.Write(path, _ => throw named));

        Assert.Same(named, thrown);
    }

    /// <summary>Whatever a save raises is shown to the author, and the world stays modified.</summary>
    [Theory]
    [InlineData(typeof(ArgumentException))]
    [InlineData(typeof(NullReferenceException))]
    [InlineData(typeof(NotSupportedException))]
    public void SaveProject_ShowsAnErrorOfAnUnexpectedType(Type exceptionType)
    {
        var failure = (Exception)Activator.CreateInstance(exceptionType, "boom")!;
        var shown = new List<string>();

        Assert.False(GameEditor.TryPersistWorld(() => throw failure, shown.Add));

        Assert.Contains("boom", Assert.Single(shown));
    }

    private static void AssertNames(string path, string message)
    {
        Assert.Equal(2, message.Split(path).Length);
        Assert.DoesNotContain(".tmp", message);
    }
}
