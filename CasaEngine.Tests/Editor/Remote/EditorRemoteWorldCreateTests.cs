using System.Reflection;
using CasaEngine.Editor;
using CasaEngine.Editor.Remote;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Xunit;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>A world created by <c>world.create</c> is in the catalog file without a save of the project.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorRemoteWorldCreateTests : IDisposable
{
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-remote-world-" + Guid.NewGuid().ToString("N"));

    public EditorRemoteWorldCreateTests()
    {
        Directory.CreateDirectory(_directory);
        EngineEnvironment.ProjectPath = _directory;
        AssetCatalog.ClearInternal();
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void CreateWorld_WritesTheCatalogFile()
    {
        var hostType = typeof(GameEditor).GetNestedType("GameEditorRemoteHost", BindingFlags.NonPublic)!;
        var host = (IEditorRemoteHost)Activator.CreateInstance(hostType, new object?[] { null })!;

        Assert.True(host.CreateWorld("Level", "Level.world", out var error), error);

        AssetCatalog.ClearInternal();
        AssetCatalog.Load(Path.Combine(_directory, "AssetInfos.json"));
        Assert.NotNull(AssetCatalog.GetByFileName("Level.world"));
    }
}
