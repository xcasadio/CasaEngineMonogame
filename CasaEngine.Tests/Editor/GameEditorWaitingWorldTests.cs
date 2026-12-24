#nullable enable

using CasaEngine.Editor;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Workspaces;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Scene.Entities;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// The empty world shown for one that does not open (ADR-0406): once the waiting world replaces it, neither Undo nor the selection
/// reaches it any more; while the retry fails, the author keeps it as it is.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameEditorWaitingWorldTests : IDisposable
{
    private static readonly EditorHistoryContext WorldContext = new(EditorHistoryContextKind.World, EditorPanelIds.WorldViewport);

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("casa-waiting-world-");
    private readonly UninitializedGameEditor _editor = new();
    private readonly World _placeholder;
    private readonly Entity _added = new() { Name = "Added" };

    public GameEditorWaitingWorldTests()
    {
        EngineEnvironment.ProjectPath = _folder.FullName;
        EditorHistoryService.Current.Remove(WorldContext);

        // The first world of the project is missing: an empty one is shown, in which the author adds and selects an entity.
        _editor.Manager.SetWorldToLoad("missing.world");
        _editor.Set("_firstWorldToOpen", "missing.world");
        _editor.Call("OpenFirstWorld", (Action)(() => _editor.Manager.UpdateWorld(new Microsoft.Xna.Framework.GameTime())));
        _placeholder = _editor.Manager.CurrentWorld;
        Assert.True(_editor.Keeper.IsWaiting(_placeholder));

        _placeholder.AddEntity(_added);
        EditorHistoryService.Current.Execute(WorldContext, new NoCommand());
        EditorSelection.Current.SetSelectedEntity(_added);
    }

    public void Dispose()
    {
        EditorSelection.Current.Clear();
        EditorHistoryService.Current.Remove(WorldContext);
        _editor.Dispose();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        _folder.Delete(recursive: true);
    }

    [Fact]
    public void ARetryThatFails_KeepsTheEmptyWorld_ItsHistoryAndItsSelection()
    {
        Assert.Equal(false, _editor.Call("RebuildScriptsNow"));

        Assert.Same(_placeholder, _editor.Manager.CurrentWorld);
        Assert.True(_editor.Keeper.IsWaiting(_placeholder));
        Assert.False(_placeholder.IsCleared);
        Assert.True(CanUndo);
        Assert.Same(_added, EditorSelection.Current.SelectedEntity);
    }

    [Fact]
    public void AWorldThatFailsWhileItLoads_GivesTheEmptyWorldBack()
    {
        var failed = new World { Name = "Failed" };
        _editor.Manager.SetWorldToLoad(failed);

        Assert.Same(_placeholder, _editor.Call("ShowWorldAgain", _placeholder));

        Assert.Same(_placeholder, _editor.Manager.CurrentWorld);
        Assert.False(_editor.Manager.HasPendingWorldLoad);
        Assert.True(failed.IsCleared);
        Assert.False(_placeholder.IsCleared);
    }

    [Fact]
    public void ARetryThatOpensTheWorld_LeavesNothingOfTheEmptyOne()
    {
        var repaired = new World { Name = "Repaired", FileName = "missing.world" };
        File.WriteAllText(Path.Combine(_folder.FullName, "missing.world"), EditorWorldPlaySnapshot.Capture(repaired).ToString());

        Assert.Equal(true, _editor.Call("RebuildScriptsNow"));

        Assert.Equal("Repaired", _editor.Manager.CurrentWorld.Name);
        Assert.False(_editor.Manager.CurrentWorld.IsCleared);
        AssertNothingIsLeftOfTheEmptyWorld();
    }

    [Fact]
    public void ANewBuildOfTheScripts_DropsTheObjectsOfTheOldCode_ButTheWorldStillWaits()
    {
        _editor.Call("PrepareWorldsForScriptReload");

        AssertNothingIsLeftOfTheEmptyWorld();
        Assert.True(_editor.Keeper.IsWaiting(_editor.Manager.CurrentWorld));
    }

    private static bool CanUndo => EditorHistoryService.Current.TryGet(WorldContext, out var stack) && stack.CanUndo;

    private void AssertNothingIsLeftOfTheEmptyWorld()
    {
        Assert.False(CanUndo);
        Assert.Null(EditorSelection.Current.SelectedEntity);
        Assert.Null(EditorSelection.Current.SelectedWorld);
        Assert.True(_placeholder.IsCleared);
    }

    private sealed class NoCommand : IEditorCommand
    {
        public string Description => "Add entity";

        public void Execute()
        {
        }

        public void Undo()
        {
        }
    }
}
