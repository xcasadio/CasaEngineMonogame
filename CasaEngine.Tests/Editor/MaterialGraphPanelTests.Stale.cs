using CasaEngine.Editor;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Assets;
using CasaEngine.Tests.EditorServices.MaterialGraphs;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>A tab whose graph was deleted, and the editor code around the graph documents.</summary>
public sealed partial class MaterialGraphPanelTests
{
    [Fact]
    public void AGraphDeletedThenCreatedAgain_IsNotTheTabOfTheDeletedOne()
    {
        var (panel, path) = OpenThenDeleteAndCreateAgain();
        var panels = new Dictionary<string, CasaEngine.Editor.Controls.MaterialGraphPanel> { ["first"] = panel };

        Assert.Null(GameEditor.FindMaterialGraphPanelId(panels, path));
        Assert.False(GameEditor.MaterialGraphNeedsSave(dirty: false, active: true, panel));
    }

    [Fact]
    public void SavingTheTabOfADeletedGraph_SaysSoInABox_AndLeavesTheNewFile()
    {
        var (panel, path) = OpenThenDeleteAndCreateAgain();
        Add(panel, MaterialGraphNodeTypes.Time);
        string created = File.ReadAllText(path);
        var (editor, harness) = Editor();

        Assert.False((bool)Invoke(editor, "TrySaveMaterialGraphDocument", "graph-tests-1", panel));

        Assert.Contains("no longer in the project", Shown(harness));
        Assert.Equal(created, File.ReadAllText(path));
    }

    [Fact]
    public void ASaveThroughTheEditor_Generates_AndItsContextIsFoundByItsFile()
    {
        var panel = Load(Write(new MaterialGraphBuilder().Graph, "Graph.materialgraph"), build: (graph, file, folder, _) =>
            Task.FromResult(MaterialGraphBuild.Create(graph, file, folder, source => [1, 2, 3])));
        var (editor, _) = Editor();
        var panels = (Dictionary<string, CasaEngine.Editor.Controls.MaterialGraphPanel>)TestReflection.GetField(
            typeof(GameEditor), editor, "_materialGraphPanels")!;
        panels.Add("graph-tests-2", panel);

        var save = new object?[] { panel, null };
        Assert.True((bool)Invoke(editor, "SaveMaterialGraphQuietly", save!), (string?)save[1]);
        var context = new object?[] { panel.FullPath, null };
        Assert.True((bool)Invoke(editor, "TryGetMaterialGraphContext", context!));

        Assert.True(File.Exists(Path.ChangeExtension(panel.FullPath, ".fx")));
        Assert.Equal("graph-tests-2", ((CasaEngine.Editor.History.EditorHistoryContext)context[1]!).Id);
    }

    [Fact]
    public void Regenerate_IsRefusedDuringPlay_AndSaysWhenThereIsNothingToDo()
    {
        var (editor, harness) = Editor();
        var canRegenerate = typeof(GameEditor).GetProperty("CanRegenerateMaterialGraphs",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        Assert.True((bool)canRegenerate.GetValue(editor)!);

        Invoke(editor, "RegenerateMaterialGraphs");

        Assert.Contains("No material graph needs", Shown(harness));

        var play = new EditorPlayModeService(new PlayingSession());
        Assert.True(play.TryStartPlay());
        TestReflection.SetField(typeof(GameEditor), editor, "_playModeService", play);
        Assert.False((bool)canRegenerate.GetValue(editor)!);
    }

    [Fact]
    public void AfterNoToOverwritingAChangedFile_NoSecondBoxAsks()
    {
        var context = new CasaEngine.Editor.History.EditorHistoryContext(
            CasaEngine.Editor.History.EditorHistoryContextKind.MaterialGraph, "graph-tests-3");
        string path = Write(new MaterialGraphBuilder().Graph, "Graph.materialgraph");
        var panel = Load(path, context);
        Add(panel, MaterialGraphNodeTypes.Time);
        File.WriteAllText(path, File.ReadAllText(path) + "\n");
        var (editor, harness) = Editor();
        Invoke(editor, "AskToOverwriteMaterialGraph", panel, (Action<bool>)(_ => { }));
        Press(harness, "No");

        Assert.False((bool)Invoke(editor, "TrySaveMaterialGraphDocument", "graph-tests-3", panel));

        for (int frame = 0; frame < 3; frame++)
        {
            harness.AdvanceFrame(_clock += 16);
        }

        Assert.Null(harness.Desktop.OverlayHost.ActiveOverlay);
    }

    [Fact]
    public void TabsOfTheSameName_AreToldApartByTheirTitles()
    {
        var (deleted, _) = OpenThenDeleteAndCreateAgain();
        var created = Load(Path.Combine(_folder, "Graph.materialgraph"));
        Directory.CreateDirectory(Path.Combine(_folder, "Other"));
        var other = Load(Write(new MaterialGraphBuilder().Graph, Path.Combine("Other", "Graph.materialgraph")));
        var (editor, _) = Editor();
        var panels = (Dictionary<string, CasaEngine.Editor.Controls.MaterialGraphPanel>)TestReflection.GetField(
            typeof(GameEditor), editor, "_materialGraphPanels")!;
        panels.Add("deleted", deleted);
        panels.Add("created", created);

        Assert.Equal("Graph (deleted)", (string)Invoke(editor, "GetMaterialGraphDocumentTitle", "deleted"));
        Assert.Equal("Graph", (string)Invoke(editor, "GetMaterialGraphDocumentTitle", "created"));

        panels.Add("other", other);

        Assert.Equal("Graph (.)", (string)Invoke(editor, "GetMaterialGraphDocumentTitle", "created"));
        Assert.Equal("Graph (Other)", (string)Invoke(editor, "GetMaterialGraphDocumentTitle", "other"));
    }

    private sealed class PlayingSession : IEditorPlaySessionController
    {
        public bool StartSession() => true;

        public void StopSession()
        {
        }

        public void SetPaused(bool paused)
        {
        }
    }

    private string Shown(CasaEngine.Tests.ContentBrowser.ContentBrowserViewTestHarness harness)
        => string.Join("\n", Overlay(harness).TraverseVisualTree<MGTextBlock>().Select(block => block.Text));

    private (CasaEngine.Editor.Controls.MaterialGraphPanel Panel, string Path) OpenThenDeleteAndCreateAgain()
    {
        var id = Guid.NewGuid();
        string path = Write(new MaterialGraphBuilder().Graph, "Graph.materialgraph");
        AssetCatalog.AddInternal(id, "Graph", "Graph.materialgraph");
        var panel = Load(path);
        File.Delete(path);
        Assert.True(EditorAssetCatalogService.TryRemoveEntry(id, out _));
        Write(new MaterialGraphBuilder().Graph, "Graph.materialgraph");
        AssetCatalog.AddInternal(Guid.NewGuid(), "Graph", "Graph.materialgraph");
        return (panel, path);
    }
}
