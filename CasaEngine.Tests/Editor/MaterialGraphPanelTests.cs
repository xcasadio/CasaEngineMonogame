using System.ComponentModel;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials;
using CasaEngine.Tests.Editor.Inspector;
using CasaEngine.Tests.EditorServices.MaterialGraphs;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Graph;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The document of a material graph, on a headless view: its history is the one of the editor (design D11).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed partial class MaterialGraphPanelTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.MaterialGraph, "graph-tests-1");
    private static readonly EditorHistoryContext OtherContext = new(EditorHistoryContextKind.MaterialGraph, "graph-tests-2");

    private readonly string _folder = Directory.CreateTempSubdirectory("casa-graph-panel").FullName;
    private readonly string _previousProjectPath;
    private readonly List<MaterialGraphPanel> _panels = [];
    private readonly EditorHistoryService _history = EditorHistoryService.Current;

    public MaterialGraphPanelTests()
    {
        _previousProjectPath = EngineEnvironment.ProjectPath;
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _folder;
    }

    public void Dispose()
    {
        foreach (var panel in _panels)
        {
            panel.Dispose();
        }

        foreach (var context in new[] { Context, OtherContext })
        {
            _history.Remove(context);
            EditorDirtyStateService.Current.Remove(context);
        }

        _history.Deactivate();
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void ControlZ_InTheGraph_UndoesOneStepOnly()
    {
        var panel = Open(new MaterialGraphBuilder().Graph);
        Add(panel, MaterialGraphNodeTypes.Time);
        Add(panel, MaterialGraphNodeTypes.Uv);
        Assert.Equal(3, panel.View.Document.Nodes.Count);

        PressControlZ(panel);

        Assert.Equal(2, panel.View.Document.Nodes.Count);
    }

    [Fact]
    public void DeletingAWiredNode_ThenUndoing_BringsTheNodeItsValuesAndItsWiresBack()
    {
        var panel = Open(MaterialGraphSamples.Shield());
        string before = Text(panel);
        var wired = panel.View.Document.Nodes.First(node => node.NodeType != MaterialGraphNodeTypes.Surface
            && panel.View.Document.GetEdgesForNode(node.Id).Count > 1);
        panel.View.SelectNode(wired.Id);

        Assert.True(panel.View.DeleteSelection());
        Assert.NotEqual(before, Text(panel));
        Assert.True(_history.Undo());

        Assert.Equal(before, Text(panel));
    }

    [Fact]
    public void EachGesture_IsOneEntryOfTheEditorHistory()
    {
        var panel = Open(MaterialGraphSamples.Shield());
        var view = panel.View;
        string clipboard = string.Empty;
        view.ClipboardTextWriter = text => clipboard = text;
        view.ClipboardTextReader = () => clipboard;
        var number = view.Document.Nodes.First(node => node.NodeType == MaterialGraphNodeTypes.Number);
        var surface = view.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Surface);
        var states = new List<string> { Text(panel) };

        void Gesture(bool done)
        {
            Assert.True(done);
            states.Add(Text(panel));
        }

        view.SelectNode(number.Id);
        Gesture(view.MoveSelectedNodesBy(new Vector2(40, 0)));
        Gesture(view.CopySelectionToClipboard() && view.PasteFromClipboard(new Vector2(600, 400)));
        Gesture(view.CreateCommentAt(new Vector2(0, 500), "Note", "Note") != null);
        Gesture(view.Commands.Execute(view.Document,
            new SetNodePropertyCommand(surface.Id, MaterialGraphDocumentMapper.SurfaceProperty, "Additive")));

        for (int i = states.Count - 2; i >= 0; i--)
        {
            Assert.True(_history.Undo());
            Assert.Equal(states[i], Text(panel));
        }

        Assert.False(_history.CanUndo);
        for (int i = 1; i < states.Count; i++)
        {
            Assert.True(_history.Redo());
            Assert.Equal(states[i], Text(panel));
        }
    }

    [Fact]
    public void ANewOrPastedSetting_GetsAKeyOfItsOwn()
    {
        var panel = Open(new MaterialGraphBuilder().Graph);
        string clipboard = string.Empty;
        panel.View.ClipboardTextWriter = text => clipboard = text;
        panel.View.ClipboardTextReader = () => clipboard;

        var first = Add(panel, MaterialGraphNodeTypes.Number);
        Add(panel, MaterialGraphNodeTypes.Number);
        panel.View.SelectNode(first.Id);
        Assert.True(panel.View.CopySelectionToClipboard());
        Assert.True(panel.View.PasteFromClipboard(new Vector2(300, 300)));

        var keys = panel.ToGraph().Nodes.Where(node => node.Type == MaterialGraphNodeTypes.Number).Select(node => node.Key).ToArray();
        Assert.Equal(3, keys.Distinct().Count());
        Assert.Empty(MaterialGraphValidation.Validate(panel.ToGraph()).Problems);
    }

    [Fact]
    public void AWire_IsAcceptedAsTheValidationOfTheGraphWouldAcceptIt()
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("c", MaterialGraphNodeTypes.Color);
        builder.Node("add", MaterialGraphNodeTypes.Add);
        builder.Node("fresnel", MaterialGraphNodeTypes.Fresnel);
        builder.Node("n", MaterialGraphNodeTypes.Number);
        var panel = Open(builder.Graph);
        var controller = panel.View.ConnectionController;
        Guid Port(string node, string name, GraphPortDirection direction)
        {
            var model = panel.View.Document.Nodes.Single(item => panel.ToGraphId(item.Id) == node);
            return model.Ports.Single(port => port.Direction == direction && MaterialGraphDocumentMapper.PortName(model, port.Id) == name).Id;
        }

        var color = Port("c", "color", GraphPortDirection.Output);
        var number = Port("n", "value", GraphPortDirection.Output);

        Assert.False(controller.TryCreateConnection(color, Port("fresnel", "power", GraphPortDirection.Input)));
        Assert.True(controller.TryCreateConnection(color, Port("add", "a", GraphPortDirection.Input)));
        // The addition now gives a colour: it cannot feed a number.
        Assert.False(controller.TryCreateConnection(Port("add", "value", GraphPortDirection.Output), Port("fresnel", "power", GraphPortDirection.Input)));
        Assert.True(controller.TryCreateConnection(number, Port("fresnel", "power", GraphPortDirection.Input)));
        // Another wire on the same input takes the place of the first, and an undo gives it back.
        Assert.True(controller.TryCreateConnection(number, Port("add", "a", GraphPortDirection.Input)));
        Assert.Equal(2, panel.ToGraph().Links.Count);
        Assert.True(_history.Undo());
        Assert.Contains(panel.ToGraph().Links, link => link is { From: "c", To: "add" });
    }

    [Fact]
    public void OpeningAGraph_WritesNothing_AndGivesTheSameBytesBack()
    {
        var samples = new[] { MaterialGraphSamples.Shield(), MaterialGraphSamples.Dissolve() };
        foreach (var sample in samples)
        {
            string path = Write(sample, "Sample.materialgraph");
            byte[] bytes = File.ReadAllBytes(path);
            var time = File.GetLastWriteTimeUtc(path);

            var panel = Load(path);

            Assert.Equal(MaterialGraphJsonSerializer.Save(sample), MaterialGraphJsonSerializer.Save(panel.ToGraph()));
            Assert.Equal(bytes, File.ReadAllBytes(path));
            Assert.Equal(time, File.GetLastWriteTimeUtc(path));
            Assert.False(_history.CanUndo);
        }
    }

    [Fact]
    public void Saving_WritesTheGraphAtOnce_ThenItsEffectAndType()
    {
        string path = Write(MaterialGraphSamples.Shield(), "Shield.materialgraph");
        var panel = Load(path);
        MaterialGraphGeneration generation = null;
        panel.Generated += (_, done) => generation = done;
        var surface = panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Surface);
        Assert.True(panel.View.Commands.Execute(panel.View.Document,
            new SetNodePropertyCommand(surface.Id, MaterialGraphDocumentMapper.TwoSidedProperty, "true")));

        Assert.True(panel.TrySave(out string error), error);

        Assert.Contains("\"two_sided\": true", File.ReadAllText(path));
        panel.CompleteGeneration();
        Assert.NotNull(generation);
        Assert.True(generation.Build.Succeeded, string.Join('\n', generation.Build.Errors));
        Assert.True(File.Exists(Path.Combine(_folder, "Shield.fx")));
        Assert.True(File.Exists(Path.Combine(_folder, "Shield.matdef")));
        Assert.True(panel.NamesGeneratedFiles);
        Assert.Contains("shader_asset_id", File.ReadAllText(path));
    }

    [Fact]
    public void AGraphOnlyShown_TakesNoGesture_AndIsNotWritten()
    {
        string path = Path.Combine(_folder, "Newer.materialgraph");
        File.WriteAllText(path, "{\"version\":99,\"nodes\":[{\"id\":\"out\",\"type\":\"surface\",\"position\":[0,0]}],\"links\":[]}");
        var panel = Load(path);
        byte[] bytes = File.ReadAllBytes(path);
        var surface = panel.View.Document.Nodes.Single();

        Assert.False(panel.View.Commands.Execute(panel.View.Document,
            new SetNodePropertyCommand(surface.Id, MaterialGraphDocumentMapper.TwoSidedProperty, "true")));
        Assert.False(panel.TrySave(out string error));
        Assert.Contains("version 99", error);
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.False(_history.CanUndo);
    }

    [Fact]
    public void TwoOpenGraphs_HaveTheirOwnHistory()
    {
        var first = Open(new MaterialGraphBuilder().Graph);
        var second = Open(new MaterialGraphBuilder().Graph, OtherContext, "Other.materialgraph");
        _history.SetActiveContext(Context);
        Add(first, MaterialGraphNodeTypes.Time);
        _history.SetActiveContext(OtherContext);
        Add(second, MaterialGraphNodeTypes.Time);

        Assert.True(_history.Undo());

        Assert.Equal(2, first.View.Document.Nodes.Count);
        Assert.Single(second.View.Document.Nodes);
        Assert.False(_history.Undo());
    }

    [Fact]
    public void AGraphRenamedWhileOpen_IsNotWrittenAgainUnderItsOldName()
    {
        string path = Write(new MaterialGraphBuilder().Graph, "Old.materialgraph");
        var panel = Load(path);
        File.Move(path, Path.Combine(_folder, "New.materialgraph"));

        Assert.False(panel.TrySave(out string error));

        Assert.Contains("renamed", error);
        Assert.Contains("old name", error);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void EachValueChangedInTheInspector_IsOneEntry_AndUndoingPutsItBack()
    {
        var panel = Open(MaterialGraphSamples.Shield());
        var number = panel.View.Document.Nodes.First(node => node.NodeType == MaterialGraphNodeTypes.Number);
        panel.Inspector.CreateContent();
        var states = new List<string> { Text(panel) };
        void Change<T>(string name, T value)
        {
            Assert.True(Property<T>(panel, name).TrySetValue(value));
            panel.Update();
            states.Add(Text(panel));
            Assert.NotEqual(states[^2], states[^1]);
        }

        // The surface, while nothing is selected.
        Change("surface", MaterialSurfaceMode.Additive);
        panel.View.SelectNode(number.Id);
        panel.Update();
        Change("name", "Glow strength");
        Change("default", 2.5f);
        Change<float?>("min", -1f);
        Assert.True(Property<float>(panel, "default").TrySetValue(2.5f));
        Assert.False(Property<float>(panel, "default").TrySetValue(float.NaN));

        for (int i = states.Count - 2; i >= 0; i--)
        {
            Assert.True(_history.Undo());
            panel.Update();
            Assert.Equal(states[i], Text(panel));
        }

        Assert.False(_history.CanUndo);
    }

    [Fact]
    public void RenamingASetting_ChangesItsTitle_AndKeepsTheKeyMaterialsUse()
    {
        var panel = Open(MaterialGraphSamples.Shield());
        var number = panel.View.Document.Nodes.First(node => node.NodeType == MaterialGraphNodeTypes.Number);
        string key = number.Properties[MaterialGraphDocumentMapper.KeyProperty];
        string title = number.Title;
        panel.Inspector.CreateContent();
        panel.View.SelectNode(number.Id);
        panel.Update();

        Assert.True(Property<string>(panel, "name").TrySetValue("Glow strength"));

        Assert.Equal("Glow strength", number.Title);
        Assert.Equal(key, panel.ToGraph().Nodes.Single(node => node.Id == panel.ToGraphId(number.Id)).Key);
        Assert.True(Property<string>(panel, "key").IsReadOnly);
        Assert.True(_history.Undo());
        Assert.Equal(title, number.Title);
    }

    [Fact]
    public void AWiredInput_HasNoRowInTheInspector()
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("n", MaterialGraphNodeTypes.Number);
        builder.Node("fresnel", MaterialGraphNodeTypes.Fresnel);
        var panel = Open(builder.Graph);
        var fresnel = panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Fresnel);
        var number = panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Number);
        panel.Inspector.CreateContent();
        panel.View.SelectNode(fresnel.Id);
        panel.Update();
        Assert.True(panel.Inspector.Control.Tree.TryFind("inputs/power", out _));

        Assert.True(panel.View.ConnectionController.TryCreateConnection(
            number.Ports.Single().Id, fresnel.Ports.Single(port => port.Direction == GraphPortDirection.Input).Id));
        panel.Update();

        Assert.False(panel.Inspector.Control.Tree.TryFind("inputs/power", out _));
    }

    [Fact]
    public void ANameStillBeingTyped_IsSaved()
    {
        string path = Write(MaterialGraphSamples.Shield(), "Shield.materialgraph");
        var panel = Load(path);
        var number = panel.View.Document.Nodes.First(node => node.NodeType == MaterialGraphNodeTypes.Number);
        panel.Inspector.CreateContent();
        panel.View.SelectNode(number.Id);
        panel.Update();
        var editor = panel.Inspector.Control.Tree.TryFind("setting/name", out var node)
                     && panel.Inspector.Control.TryGetRow(node, out var row) ? row.Editor : null;
        Assert.NotNull(editor);
        InspectorAdoptionAssert.TypeWithoutEnter(editor, "Glow strength");

        Assert.True(panel.TrySave(out string error), error);

        Assert.Contains("Glow strength", File.ReadAllText(path));
    }

    [Fact]
    public void AFileChangedByHandWhileOpen_IsNotOverwritten_UntilTheAuthorAgrees()
    {
        string path = Write(MaterialGraphSamples.Shield(), "Shield.materialgraph");
        var panel = Load(path);
        Assert.False(panel.HasExternalConflict());
        string byHand = File.ReadAllText(path) + "\n";
        File.WriteAllText(path, byHand);

        Assert.True(panel.HasExternalConflict());
        Assert.False(panel.TrySave(out string error));
        Assert.Contains("changed on disk", error);
        Assert.Equal(byHand, File.ReadAllText(path));

        panel.AcceptExternalVersion(panel.ReadExternalVersion());
        Assert.True(panel.TrySave(out error), error);
        panel.CompleteGeneration();
        // What the editor wrote itself, with the ids of the generated files, is not another program's change.
        Assert.False(panel.HasExternalConflict());
    }

    [Fact]
    public void AFileChangedWhileTheEffectCompiles_IsKept()
    {
        string path = Write(MaterialGraphSamples.Shield(), "Shield.materialgraph");
        var panel = Load(path);
        Assert.True(panel.TrySave(out string error), error);
        string byHand = File.ReadAllText(path) + "\n";
        File.WriteAllText(path, byHand);

        panel.CompleteGeneration();

        Assert.Equal(byHand, File.ReadAllText(path));
        Assert.True(panel.HasExternalConflict());
    }

    [Fact]
    public void OwnFiles_AreOfferedToTheCopyOnly()
    {
        var original = Generated("Shield.materialgraph");
        string copyPath = Path.Combine(_folder, "Copy.materialgraph");
        File.Copy(original.FullPath, copyPath);
        var copy = Load(copyPath);
        byte[] effect = File.ReadAllBytes(Path.Combine(_folder, "Shield.fx"));

        Assert.False(original.CanGenerateOwnFiles);
        Assert.True(copy.CanGenerateOwnFiles);
        Assert.True(copy.TrySaveWithOwnFiles(out string error), error);
        copy.CompleteGeneration();

        Assert.True(File.Exists(Path.Combine(_folder, "Copy.fx")));
        Assert.Equal(effect, File.ReadAllBytes(Path.Combine(_folder, "Shield.fx")));
    }

    [Fact]
    public void OwnFiles_ThatAreStillRefused_LeaveTheGraphItsIds()
    {
        var original = Generated("Shield.materialgraph");
        // Files named as the copy would name its own, and generated by a third graph.
        var third = Generated("Copy.materialgraph");
        File.Move(third.FullPath, Path.Combine(_folder, "Third.materialgraph"));
        string copyPath = Path.Combine(_folder, "Copy.materialgraph");
        File.Copy(original.FullPath, copyPath);
        var copy = Load(copyPath);
        var ids = (copy.ToGraph().ShaderAssetId, copy.ToGraph().DefinitionAssetId);

        Assert.True(copy.TrySaveWithOwnFiles(out string error), error);
        copy.CompleteGeneration();

        var written = MaterialGraphJsonSerializer.Load(File.ReadAllText(copyPath), "Copy.materialgraph");
        Assert.Equal(ids, (written.ShaderAssetId, written.DefinitionAssetId));
        Assert.Equal(ids, (copy.ToGraph().ShaderAssetId, copy.ToGraph().DefinitionAssetId));
        Assert.False(copy.HasExternalConflict());
    }

    [Fact]
    public void ALinkToAPortThatDoesNotExist_IsNeverLostBySaving()
    {
        var shield = MaterialGraphSamples.Shield();
        string text = MaterialGraphJsonSerializer.Save(shield).Replace("\"input\": \"power\"", "\"input\": \"powerx\"");
        Assert.Contains("powerx", text);
        string path = Path.Combine(_folder, "Typo.materialgraph");
        File.WriteAllText(path, text);

        var panel = Load(path);

        Assert.Contains("powerx", panel.ReadOnlyReason);
        Assert.False(panel.TrySave(out _));
        Assert.Equal(text, File.ReadAllText(path));
    }

    [Fact]
    public void AFileWithTwoCommentsOfOneId_IsRefused_NotThrown()
    {
        var graph = new MaterialGraphBuilder().Graph;
        graph.Comments.Add(new MaterialGraphComment("note", "a", Vector2.Zero, new Vector2(100, 100)));
        graph.Comments.Add(new MaterialGraphComment("note", "b", Vector2.Zero, new Vector2(100, 100)));
        string path = Write(graph, "Twice.materialgraph");
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        using var panel = new MaterialGraphPanel(new MGWindow(desktop, 0, 0, 900, 600), _history, Context);

        Assert.False(panel.TryLoad(path, out string error));
        Assert.Contains("Twice.materialgraph", error);
    }

    [Theory]
    [InlineData(typeof(Win32Exception))]
    [InlineData(typeof(ArgumentException))]
    public void ACompilationThatThrows_DoesNotReachTheEditor(Type exception)
    {
        string path = Write(MaterialGraphSamples.Shield(), "Shield.materialgraph");
        var panel = Load(path, build: (_, _, _, _) =>
            Task.FromException<MaterialGraphBuild>((Exception)Activator.CreateInstance(exception)));
        Assert.True(panel.TrySave(out string error), error);

        panel.Update();

        Assert.False(panel.IsGenerating);
    }

    [Fact]
    public void ANodeCreatedFromAWire_IsOneEntryWithIt()
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("n", MaterialGraphNodeTypes.Number);
        var panel = Open(builder.Graph);
        string before = Text(panel);
        var number = panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Number);
        var definition = panel.View.NodePalette.Definitions.Single(item => item.NodeType == MaterialGraphNodeTypes.Fresnel);

        Assert.NotNull(panel.View.CreateNodeFromDefinition(definition, new Vector2(300, 100), number.Ports.Single().Id));
        Assert.Single(panel.ToGraph().Links);
        Assert.True(_history.Undo());

        Assert.Equal(before, Text(panel));
        Assert.True(_history.Redo());
        Assert.Single(panel.ToGraph().Links);
    }

    [Fact]
    public void APortAlreadyChecked_IsAnsweredWithoutReadingTheGraphAgain()
    {
        var panel = Open(MaterialGraphSamples.Shield());
        var document = panel.View.Document;
        var number = document.Nodes.First(node => node.NodeType == MaterialGraphNodeTypes.Number);
        var surface = document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Surface);
        var output = number.Ports.Single();
        var input = surface.Ports.First(port => port.Direction == GraphPortDirection.Input);
        bool first = document.Compatibility.AreTypesCompatible(document, output, input);

        long before = GC.GetAllocatedBytesForCurrentThread();
        bool second = document.Compatibility.AreTypesCompatible(document, output, input);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(first, second);
        Assert.True(allocated < 1024, $"{allocated} bytes");
    }

    private MaterialGraphPanel Generated(string file)
    {
        var panel = Load(Write(MaterialGraphSamples.Shield(), file));
        Assert.True(panel.TrySave(out string error), error);
        panel.CompleteGeneration();
        Assert.True(panel.NamesGeneratedFiles);
        return panel;
    }

    private static IInspectorProperty<T> Property<T>(MaterialGraphPanel panel, string name)
    {
        var row = panel.Inspector.Control.VisibleNodes.Single(node => node.Kind == InspectorNodeKind.Property && node.Name == name);
        return Assert.IsAssignableFrom<IInspectorProperty<T>>(row.Property);
    }

    // The two readers of one key press: the view has the keyboard, and the editor reads it at each update.
    private void PressControlZ(MaterialGraphPanel panel)
    {
        panel.View.HandleGraphShortcut(Keys.Z, controlDown: true);
        _history.Undo();
    }

    private static string Text(MaterialGraphPanel panel) => MaterialGraphJsonSerializer.Save(panel.ToGraph());

    private static GraphNodeModel Add(MaterialGraphPanel panel, string type)
    {
        var definition = panel.View.NodePalette.Definitions.Single(item => item.NodeType == type);
        return panel.View.CreateNodeFromDefinition(definition, new Vector2(100, 100));
    }

    private string Write(MaterialGraph graph, string file)
    {
        string path = Path.Combine(_folder, file);
        File.WriteAllText(path, MaterialGraphJsonSerializer.Save(graph));
        return path;
    }

    private MaterialGraphPanel Open(MaterialGraph graph, EditorHistoryContext? context = null, string file = "Graph.materialgraph")
    {
        var panel = Load(Write(graph, file), context);
        _history.SetActiveContext(context ?? Context);
        return panel;
    }

    private MaterialGraphPanel Load(string path, EditorHistoryContext? context = null,
        Func<MaterialGraph, string, string, CancellationToken, Task<MaterialGraphBuild>> build = null)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 900, 600);
        desktop.Windows.Add(window);
        var panel = new MaterialGraphPanel(window, _history, context ?? Context, build);
        _panels.Add(panel);
        Assert.True(panel.TryLoad(path, out string error), error);
        _history.SetActiveContext(context ?? Context);
        return panel;
    }
}
