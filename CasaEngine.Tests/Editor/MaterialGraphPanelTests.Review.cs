using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Tests.ContentBrowser;
using CasaEngine.Tests.Editor.Inspector;
using CasaEngine.Tests.EditorServices.MaterialGraphs;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Graph;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>What the review of the preview found.</summary>
public sealed partial class MaterialGraphPanelTests
{
    [Fact]
    public void AutoApply_LeavesTheTextBeingTypedAlone()
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("n", MaterialGraphNodeTypes.Number);
        builder.Node("fresnel", MaterialGraphNodeTypes.Fresnel);
        builder.Link("fresnel.value", "out.opacity");
        var panel = Open(builder.Graph);
        panel.AutoApply = true;
        panel.AutoApplyDelay = TimeSpan.FromDays(3650);
        var number = panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Number);
        var fresnel = panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Fresnel);
        string title = number.Title;
        panel.Inspector.CreateContent();
        panel.View.SelectNode(number.Id);
        panel.Update();
        panel.CompleteApply();
        // A change that asks for a compilation, then some typing before it starts.
        Assert.True(panel.View.ConnectionController.TryCreateConnection(number.Ports.Single().Id,
            fresnel.Ports.Single(port => port.Direction == GraphPortDirection.Input).Id));
        panel.Update();
        Assert.False(panel.IsApplying);
        InspectorAdoptionAssert.TypeWithoutEnter(RowEditor(panel, "setting/name"), "Glo");

        panel.AutoApplyDelay = TimeSpan.Zero;
        panel.Update();

        Assert.True(panel.IsApplying);
        Assert.Equal(title, number.Title);
        Assert.True(_history.Undo());
        Assert.False(_history.CanUndo);
    }

    [Fact]
    public void AGraphOpenedOutOfItsBounds_IsShownOnceFixed()
    {
        var panel = Open(OutOfBounds());
        panel.AutoApply = true;
        panel.AutoApplyDelay = TimeSpan.Zero;
        panel.Update();
        Assert.False(panel.IsApplying);

        FixTheDefault(panel);
        panel.Update();
        panel.CompleteApply();

        Assert.NotNull(panel.AppliedBuild);
    }

    [Fact]
    public void AnErrorFixedAfterASave_IsNoLongerShown()
    {
        var panel = Open(OutOfBounds());
        panel.Update();
        var number = panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Number);
        Assert.True(Add(panel, MaterialGraphNodeTypes.Time) != null);
        Assert.True(panel.TrySave(out string error), error);
        panel.CompleteGeneration();
        panel.Update();
        Assert.Single(panel.Messages, message => message.StartsWith("Error:", StringComparison.Ordinal));

        FixTheDefault(panel);
        panel.Update();

        Assert.DoesNotContain(panel.Messages, message => message.StartsWith("Error:", StringComparison.Ordinal));
        Assert.False(number.EditorMetadata.ContainsKey("HasError"));
    }

    [Fact]
    public void ACopyOfTheSameNameInAnotherFolder_IsOfferedItsOwnFiles_AndTheOriginalIsNot()
    {
        var original = Generated("Shield.materialgraph");
        Directory.CreateDirectory(Path.Combine(_folder, "Other"));
        string copyPath = Path.Combine(_folder, "Other", "Shield.materialgraph");
        File.Copy(original.FullPath, copyPath);
        var copy = Load(copyPath);

        Assert.False(original.CanGenerateOwnFiles);
        Assert.True(copy.CanGenerateOwnFiles);
        Assert.True(copy.TrySaveWithOwnFiles(out string error), error);
        copy.CompleteGeneration();
        Assert.True(File.Exists(Path.Combine(_folder, "Other", "Shield.fx")));
    }

    [Fact]
    public void ACopyWhoseOriginalWasRenamed_IsStillOfferedItsOwnFiles()
    {
        var original = Generated("Shield.materialgraph");
        Directory.CreateDirectory(Path.Combine(_folder, "Other"));
        string copyPath = Path.Combine(_folder, "Other", "Shield.materialgraph");
        File.Copy(original.FullPath, copyPath);
        File.Move(original.FullPath, Path.Combine(_folder, "Renamed.materialgraph"));

        Assert.True(Load(copyPath).CanGenerateOwnFiles);
    }

    [Fact]
    public void AnOriginalWhoseGeneratedFilesWereMoved_IsNotOfferedOthers()
    {
        var original = Generated("Shield.materialgraph");
        Directory.CreateDirectory(Path.Combine(_folder, "Effects"));
        foreach (var id in new[] { original.ToGraph().ShaderAssetId, original.ToGraph().DefinitionAssetId })
        {
            var info = AssetCatalog.Get(id);
            string moved = Path.Combine("Effects", Path.GetFileName(info.FileName));
            File.Move(Path.Combine(_folder, info.FileName), Path.Combine(_folder, moved));
            info.FileName = moved;
        }

        Assert.False(original.CanGenerateOwnFiles);
    }

    [Fact]
    public void AGraphRenamedWhileItsEffectCompiles_DoesNotComeBack()
    {
        string path = Write(MaterialGraphSamples.Shield(), "Old.materialgraph");
        var panel = Load(path);
        Assert.True(panel.TrySave(out string error), error);
        File.Move(path, Path.Combine(_folder, "New.materialgraph"));

        panel.CompleteGeneration();

        Assert.False(File.Exists(path));
        Assert.False(File.Exists(Path.Combine(_folder, "Old.fx")));
    }

    [Fact]
    public void ASaveThatEndsAfterALaterApply_DoesNotBringItsEffectBack()
    {
        var requests = new List<(TaskCompletionSource<MaterialGraphBuild> Result, Task<MaterialGraphBuild> Real)>();
        var panel = Load(Write(MaterialGraphSamples.Shield(), "Shield.materialgraph"), build: (graph, file, folder, token) =>
        {
            requests.Add((new TaskCompletionSource<MaterialGraphBuild>(), MaterialGraphBuild.CreateAsync(graph, file, folder, token)));
            return requests[^1].Result.Task;
        });
        Assert.True(panel.TrySave(out string error), error);
        Assert.True(panel.Apply());
        var applied = requests[1].Real.GetAwaiter().GetResult();
        requests[1].Result.SetResult(applied);
        panel.CompleteApply();

        requests[0].Result.SetResult(requests[0].Real.GetAwaiter().GetResult());
        panel.CompleteGeneration();

        Assert.Same(applied, panel.AppliedBuild);
    }

    // The save asked when a tab closes: the question comes once the document is gone.
    [Fact]
    public void TheQuestionAskedAfterTheClose_StillReplacesTheFiles()
    {
        string path = Write(MaterialGraphSamples.Shield(), "Shield.materialgraph");
        var panel = Load(path);
        Assert.True(panel.TrySave(out string error), error);
        panel.CompleteGeneration();
        string effect = Path.Combine(_folder, "Shield.fx");
        string generated = File.ReadAllText(effect);
        File.AppendAllText(effect, "// by hand");
        var (editor, harness) = Editor();
        panel.Generated += (source, generation) => Invoke(editor, "OnMaterialGraphGenerated", source, generation);
        Assert.True(panel.TrySave(out error), error);

        panel.Dispose();
        Press(harness, "Yes");

        Assert.Equal(generated, File.ReadAllText(effect));
    }

    [Fact]
    public void SavingARenamedGraph_SaysTheWayOutInABox()
    {
        var context = new EditorHistoryContext(EditorHistoryContextKind.MaterialGraph, "graph-tests-1");
        string path = Write(new MaterialGraphBuilder().Graph, "Old.materialgraph");
        var panel = Load(path, context);
        Add(panel, MaterialGraphNodeTypes.Time);
        File.Move(path, Path.Combine(_folder, "New.materialgraph"));
        var (editor, harness) = Editor();

        Assert.False((bool)Invoke(editor, "TrySaveMaterialGraphDocument", "graph-tests-1", panel));

        string shown = string.Join("\n", Overlay(harness).TraverseVisualTree<MGTextBlock>().Select(block => block.Text));
        Assert.Contains("old name", shown);
    }

    [Fact]
    public void OpeningAProjectWithGraphsOfAnOlderTemplate_SaysHowMany_AndWritesNothing()
    {
        Generated("Shield.materialgraph");
        string effect = Path.Combine(_folder, "Shield.fx");
        File.WriteAllText(effect, System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(effect), "// template: \\d+", "// template: 0"));
        string older = File.ReadAllText(effect);
        var (editor, harness) = Editor();

        Invoke(editor, "ReportOutdatedMaterialGraphs");

        string shown = string.Join("\n", Overlay(harness).TraverseVisualTree<MGTextBlock>().Select(block => block.Text));
        Assert.Contains("1 material graph(s)", shown);
        Assert.Contains("Regenerate material graphs", shown);
        Assert.Equal(older, File.ReadAllText(effect));
    }

    // The editor itself needs a game: only the fields its graph documents use are set.
    private (GameEditor Editor, ContentBrowserViewTestHarness Harness) Editor()
    {
        var harness = ContentBrowserViewTestHarness.Create(640, 480);
        var desktop = harness.Desktop;
        var editor = (GameEditor)RuntimeHelpers.GetUninitializedObject(typeof(GameEditor));
        TestReflection.SetField(typeof(GameEditor), editor, "_messageBoxes", new EditorMessageBoxes(desktop));
        TestReflection.SetField(typeof(GameEditor), editor, "_materialGraphPanels",
            new Dictionary<string, MaterialGraphPanel>(StringComparer.Ordinal));
        TestReflection.SetField(typeof(GameEditor), editor, "_editorDirtyState", EditorDirtyStateService.Current);
        TestReflection.SetField(typeof(GameEditor), editor, "_automationOptions", new EditorAutomationOptions());
        return (editor, harness);
    }

    private static object Invoke(GameEditor editor, string method, params object[] arguments)
        => typeof(GameEditor).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(editor, arguments);

    private int _clock;

    private MGElement Overlay(ContentBrowserViewTestHarness harness)
    {
        for (int frame = 0; frame < 3; frame++)
        {
            harness.AdvanceFrame(_clock += 16);
        }

        return Assert.IsType<MGOverlay>(harness.Desktop.OverlayHost.ActiveOverlay);
    }

    private void Press(ContentBrowserViewTestHarness harness, string label)
    {
        var button = Overlay(harness).TraverseVisualTree<MGButton>()
            .Single(candidate => candidate.TraverseVisualTree<MGTextBlock>().Any(block => block.Text == label));
        _clock = harness.Click(_clock + 16, button.ActualLayoutBounds.Center);
        harness.AdvanceFrame(_clock += 16);
    }

    private static MaterialGraph OutOfBounds()
    {
        var builder = new MaterialGraphBuilder();
        var number = builder.Node("n", MaterialGraphNodeTypes.Number);
        number.Key = "strength";
        number.Name = "Strength";
        number.Default = MaterialValue.FromFloat(2f);
        number.Min = 0f;
        number.Max = 1f;
        builder.Link("n.value", "out.opacity");
        return builder.Graph;
    }

    private static void FixTheDefault(MaterialGraphPanel panel)
    {
        panel.Inspector.CreateContent();
        panel.View.SelectNode(panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Number).Id);
        panel.Update();
        Assert.True(Property<float>(panel, "default").TrySetValue(0.5f));
    }

    private static IInspectorValueEditor RowEditor(MaterialGraphPanel panel, string name)
        => panel.Inspector.Control.Tree.TryFind(name, out var node) && panel.Inspector.Control.TryGetRow(node, out var row)
            ? row.Editor
            : throw new InvalidOperationException(name);
}
