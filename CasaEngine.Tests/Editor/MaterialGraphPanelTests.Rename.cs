using CasaEngine.EditorServices;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials;
using CasaEngine.Tests.EditorServices.MaterialGraphs;
using Xunit;

namespace CasaEngine.Tests.Editor;

public sealed partial class MaterialGraphPanelTests
{
    [Fact]
    public void AGraphRenamedInTheContentBrowserWhileOpen_IsSavedInItsNewFile()
    {
        // A finished compilation: closing the panel waits for a pending one.
        var (panel, oldPath, newPath) = OpenThenRename((graph, file, folder, _) =>
            Task.FromResult(MaterialGraphBuild.Create(graph, file, folder, source => [1, 2, 3])));

        Add(panel, MaterialGraphNodeTypes.Time);
        Assert.True(panel.TrySave(out string error), error);

        Assert.False(File.Exists(oldPath));
        Assert.Contains("\"time\"", File.ReadAllText(newPath));
        Assert.Equal("New.materialgraph", panel.RelativePath);
        Assert.Equal(newPath, panel.FullPath);

        panel.Update();

        Assert.True(File.Exists(Path.ChangeExtension(newPath, ".fx")));
        Assert.False(File.Exists(Path.ChangeExtension(oldPath, ".fx")));
    }

    [Fact]
    public void ACompilationThatEndsAfterTheRename_WritesNothing()
    {
        var pending = new TaskCompletionSource<MaterialGraphBuild>();
        MaterialGraphBuild build = null;
        var (panel, oldPath, newPath) = OpenThenRename((graph, file, folder, _) =>
        {
            build = MaterialGraphBuild.Create(graph, file, folder, source => [1, 2, 3]);
            return pending.Task;
        }, rename: false);
        Add(panel, MaterialGraphNodeTypes.Time);
        Assert.True(panel.TrySave(out string error), error);

        Rename(oldPath, newPath);
        string renamed = File.ReadAllText(newPath);
        pending.SetResult(build);
        panel.Update();

        Assert.False(File.Exists(oldPath));
        Assert.Equal(renamed, File.ReadAllText(newPath));
        Assert.False(File.Exists(Path.ChangeExtension(newPath, ".fx")));
    }

    [Fact]
    public void ACompilationThatEndsAfterTheRename_SaysSoInABox()
    {
        var pending = new TaskCompletionSource<MaterialGraphBuild>();
        MaterialGraphBuild build = null;
        var (panel, oldPath, newPath) = OpenThenRename((graph, file, folder, _) =>
        {
            build = MaterialGraphBuild.Create(graph, file, folder, source => [1, 2, 3]);
            return pending.Task;
        }, rename: false);
        var (editor, harness) = Editor();
        panel.NotGenerated += (sender, reason) => Invoke(editor, "OnMaterialGraphNotGenerated", sender, reason);
        Assert.True(panel.TrySave(out string error), error);

        Rename(oldPath, newPath);
        pending.SetResult(build);
        panel.Update();

        Assert.Contains("its effect was not generated", Shown(harness));
    }

    [Fact]
    public void ARenamedGraphOpenedAgain_IsTheDocumentAlreadyOpen()
    {
        var (panel, oldPath, newPath) = OpenThenRename(null);
        var panels = new Dictionary<string, CasaEngine.Editor.Controls.MaterialGraphPanel> { ["first"] = panel };

        Assert.Equal("first", CasaEngine.Editor.GameEditor.FindMaterialGraphPanelId(panels, newPath));
        Assert.Null(CasaEngine.Editor.GameEditor.FindMaterialGraphPanelId(panels, oldPath));
    }

    private (CasaEngine.Editor.Controls.MaterialGraphPanel Panel, string OldPath, string NewPath) OpenThenRename(
        Func<MaterialGraph, string, string, CancellationToken, Task<MaterialGraphBuild>> build, bool rename = true)
    {
        string oldPath = Write(new MaterialGraphBuilder().Graph, "Old.materialgraph");
        string newPath = Path.Combine(_folder, "New.materialgraph");
        AssetCatalog.AddInternal(_renamedGraphId, "Old", "Old.materialgraph");
        var panel = Load(oldPath, build: build);
        if (rename)
        {
            Rename(oldPath, newPath);
        }

        return (panel, oldPath, newPath);
    }

    private readonly Guid _renamedGraphId = Guid.NewGuid();

    // What the content browser does: the file moves, the entry keeps its id and takes the new path and name.
    private void Rename(string oldPath, string newPath)
    {
        File.Move(oldPath, newPath);
        Assert.True(EditorAssetCatalogService.TryRemoveEntry(_renamedGraphId, out _));
        AssetCatalog.AddInternal(_renamedGraphId, "New", "New.materialgraph");
    }
}
