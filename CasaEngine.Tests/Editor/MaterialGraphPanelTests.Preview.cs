using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Tests.EditorServices.MaterialGraphs;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The preview of a graph, Apply, and what is shown on the nodes (design D9, D10, D13).</summary>
public sealed partial class MaterialGraphPanelTests
{
    [Fact]
    public void Apply_CompilesWhatIsWired_AndWritesNoFileOfTheProject()
    {
        string path = Write(MaterialGraphSamples.Shield(), "Shield.materialgraph");
        var panel = Load(path);
        byte[] bytes = File.ReadAllBytes(path);

        Assert.True(panel.Apply());
        panel.CompleteApply();

        Assert.NotNull(panel.AppliedBuild);
        Assert.Empty(panel.AppliedBuild.Errors);
        Assert.NotEmpty(panel.AppliedBuild.ByteCode);
        Assert.Contains("Added instructions: " + panel.AppliedBuild.AddedInstructions, panel.CostText);
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.False(File.Exists(Path.Combine(_folder, "Shield.fx")));
        Assert.False(File.Exists(Path.Combine(_folder, "Shield.matdef")));
        Assert.False(File.Exists(Path.Combine(_folder, "AssetInfos.json")));
    }

    [Fact]
    public void AValueChangedShowsWithoutACompilation_AndAChangedWireDoesNot()
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("n", MaterialGraphNodeTypes.Number);
        builder.Node("fresnel", MaterialGraphNodeTypes.Fresnel);
        builder.Link("fresnel.value", "out.opacity");
        int compilations = 0;
        var panel = Load(Write(builder.Graph, "Graph.materialgraph"), build: (graph, file, folder, token) =>
        {
            compilations++;
            return MaterialGraphBuild.CreateAsync(graph, file, folder, token);
        });
        panel.AutoApply = true;
        panel.AutoApplyDelay = TimeSpan.Zero;
        void Settle()
        {
            panel.Update();
            panel.CompleteApply();
        }

        Settle();
        Assert.Equal(1, compilations);
        var number = panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Number);
        var fresnel = panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Fresnel);
        panel.View.SelectNode(number.Id);
        Assert.True(panel.View.MoveSelectedNodesBy(new Vector2(40, 0)));
        Assert.True(panel.View.Commands.Execute(panel.View.Document, new MGUI.Core.UI.Graph.SetNodePropertyCommand(
            number.Id, MaterialGraphDocumentMapper.NameProperty, "Edge")));
        Settle();
        Assert.Equal(1, compilations);

        Assert.True(panel.View.ConnectionController.TryCreateConnection(number.Ports.Single().Id,
            fresnel.Ports.Single(port => port.Name == "Power").Id));
        Settle();

        Assert.Equal(2, compilations);
    }

    [Fact]
    public void ThePreviewMaterial_TakesTheDefaultsOfTheGraph_ByTheirKeys()
    {
        var panel = Open(MaterialGraphSamples.Shield());
        Assert.True(panel.Apply());
        panel.CompleteApply();
        var type = panel.AppliedBuild.Type;
        var material = MaterialGraphPreviewMaterial.Create(type, Guid.NewGuid());
        var graph = panel.ToGraph();
        var number = graph.Nodes.First(node => node.Type == MaterialGraphNodeTypes.Number);
        number.Default = Framework.Materials.Runtime.MaterialValue.FromFloat(7f);

        MaterialGraphPreviewMaterial.SetValues(material, type, graph);

        int index = Enumerable.Range(0, type.Parameters.Count).Single(i => type.Parameters[i].Key == number.Key);
        Assert.Equal(7f, material.ValueAt(index).X);
    }

    [Fact]
    public void AGraphError_IsMarkedOnItsNode_WithoutACompilation()
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("c", MaterialGraphNodeTypes.Color);
        builder.Node("fresnel", MaterialGraphNodeTypes.Fresnel);
        builder.Link("c.color", "fresnel.power").Link("fresnel.value", "out.opacity");
        var panel = Open(builder.Graph);

        panel.Update();

        var fresnel = panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Fresnel);
        Assert.True(fresnel.EditorMetadata.ContainsKey("HasError"));
        Assert.Contains(panel.Messages, message => message.StartsWith("Error: Fresnel", StringComparison.Ordinal));
        Assert.False(panel.Apply());
        Assert.Null(panel.AppliedBuild);
        Assert.False(_history.CanUndo);

        panel.View.SelectNode(fresnel.Id);
        Assert.True(panel.View.DeleteSelection());
        panel.Update();

        Assert.DoesNotContain(panel.Messages, message => message.StartsWith("Error:", StringComparison.Ordinal));
    }

    [Fact]
    public void ACompilerError_IsMarkedOnTheNodeOfItsLine_AndThePreviewKeepsTheLastEffect()
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("m", MaterialGraphNodeTypes.Noise);
        builder.Link("m.value", "out.opacity_mask");
        bool fails = false;
        var panel = Load(Write(builder.Graph, "Graph.materialgraph"), build: (graph, file, folder, token) =>
        {
            if (!fails)
            {
                return MaterialGraphBuild.CreateAsync(graph, file, folder, token);
            }

            var translation = MaterialGraphTranslator.Translate(graph, "Graph", Guid.NewGuid());
            int line = Enumerable.Range(1, 5000).First(number => translation.NodeAtLine(number) == "m")
                       + MaterialGraphFileHeader.LineCount;
            return Task.FromResult(MaterialGraphBuild.Create(graph, file, folder,
                _ => throw new InvalidOperationException($"MaterialGraph.fx({line},3): error X3000: wrong noise")));
        });
        Assert.True(panel.Apply());
        panel.CompleteApply();
        var valid = panel.AppliedBuild;
        var noise = panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Noise);

        fails = true;
        Assert.True(panel.Apply());
        panel.CompleteApply();

        Assert.Same(valid, panel.AppliedBuild);
        Assert.True(noise.EditorMetadata.ContainsKey("HasError"));
        Assert.Contains(panel.Messages, message => message.Contains("wrong noise"));
    }

    [Fact]
    public void SeventeenTextures_AreNotCompiled_AndAMaskedCutWarnsAboutItsShadow()
    {
        var builder = new MaterialGraphBuilder();
        var last = "out.color";
        for (int i = 0; i < 17; i++)
        {
            builder.Node($"t{i:D2}", MaterialGraphNodeTypes.Texture);
            builder.Node($"a{i:D2}", MaterialGraphNodeTypes.Add);
            builder.Link($"t{i:D2}.color", $"a{i:D2}.a").Link($"a{i:D2}.value", last);
            last = $"a{i:D2}.b";
        }

        builder.Node("m", MaterialGraphNodeTypes.Noise);
        builder.Link("m.value", "out.opacity_mask");
        var panel = Open(builder.Graph);

        Assert.False(panel.Apply());

        var surface = panel.View.Document.Nodes.Single(node => node.NodeType == MaterialGraphNodeTypes.Surface);
        Assert.True(surface.EditorMetadata.ContainsKey("HasError"));
        Assert.True(surface.EditorMetadata.ContainsKey("HasWarning"));
        Assert.Contains(panel.Messages, message => message.Contains("17 textures") && message.Contains("16"));
        Assert.Contains(panel.Messages, message => message.Contains("cast_shadows"));
        Assert.Contains("Textures: 17/16", panel.CostText);
    }

    [Fact]
    public void TwoApplies_KeepTheLastOne_AndACompilationThatEndsAfterTheCloseIsIgnored()
    {
        var requests = new List<(TaskCompletionSource<MaterialGraphBuild> Result, CancellationToken Token)>();
        var panel = Load(Write(MaterialGraphSamples.Shield(), "Shield.materialgraph"), build: (_, _, _, token) =>
        {
            requests.Add((new TaskCompletionSource<MaterialGraphBuild>(), token));
            return requests[^1].Result.Task;
        });

        Assert.True(panel.Apply());
        Assert.True(panel.Apply());

        Assert.True(requests[0].Token.IsCancellationRequested);
        Assert.False(requests[1].Token.IsCancellationRequested);

        panel.Dispose();
        requests[1].Result.SetResult(null);
        panel.Update();

        Assert.True(requests[1].Token.IsCancellationRequested);
        Assert.Null(panel.AppliedBuild);
    }
}
