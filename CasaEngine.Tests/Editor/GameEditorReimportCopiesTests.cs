#nullable enable

using CasaEngine.Editor;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Microsoft.Xna.Framework;
using System.Reflection;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>When the editor deletes the copies its reimports kept (ADR-0525).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameEditorReimportCopiesTests : IDisposable
{
    private readonly string _project = Path.Combine(Path.GetTempPath(), "CasaEngineReimportCopies", Guid.NewGuid().ToString("N"));
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly UninitializedGameEditor _editor = new();

    public GameEditorReimportCopiesTests()
    {
        Directory.CreateDirectory(_project);
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
        File.WriteAllText(Path.Combine(_project, "a.material"), "old");
        Assert.True(FileReplacement.TryApply(_project,
            [new FileContent(Path.Combine(_project, "a.material"), "new"u8.ToArray())], Array.Empty<AssetInfo>(), null, out _,
            out string? error), error);
    }

    public void Dispose()
    {
        _editor.Dispose();
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_project, true);
    }

    [Fact]
    public void LoadingAProject_DeletesTheCopies()
    {
        // What follows the deletion needs a window and fails here; only what comes before is looked at.
        Record.Exception(() => _editor.Call("OnProjectLoaded", this, EventArgs.Empty));

        Assert.Empty(Copies());
    }

    [Fact]
    public void AnExitThatWaitsForTheSaveQuestion_KeepsTheCopies()
    {
        _editor.Set("_modifiedScreensExitCoordinator", new ModifiedScreensExitCoordinator(
            () => ["World: Level"], () => false, _ => { }, (_, _) => { }, () => true, () => { }));
        var args = ExitArguments();

        _editor.Call("OnExiting", this, args);

        Assert.True(args.Cancel);
        Assert.Single(Copies());
    }

    [Fact]
    public void AnExitThatGoesOn_DeletesTheCopies()
    {
        _editor.Call("OnExiting", this, ExitArguments());

        Assert.Empty(Copies());
    }

    private static ExitingEventArgs ExitArguments()
        => (ExitingEventArgs)Activator.CreateInstance(typeof(ExitingEventArgs), BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            null, null, null)!;

    private string[] Copies() => Directory.GetDirectories(Path.Combine(_project, ".editor-trash", "reimport"));
}
