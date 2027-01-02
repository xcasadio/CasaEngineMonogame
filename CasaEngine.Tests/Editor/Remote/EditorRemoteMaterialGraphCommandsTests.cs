using System.Text.Json;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Materials.Serialization;
using CasaEngine.Remote;
using CasaEngine.Tests.EditorServices.MaterialGraphs;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>The commands of a material graph, on real headless documents (design D15 of the material graph).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class EditorRemoteMaterialGraphCommandsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("casa-remote-graph").FullName;
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly RemoteTestHost _host;
    private readonly EditorRemoteControl _control;
    private readonly Dictionary<string, MaterialGraphPanel> _panels = new(StringComparer.OrdinalIgnoreCase);

    public EditorRemoteMaterialGraphCommandsTests()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _folder;
        _host = new RemoteTestHost { ProjectDirectory = _folder, GraphOpener = Open };
        _control = new EditorRemoteControl(_host, Path.Combine(_folder, ".discovery"));
        EditorHistoryService.Current.IsSuspended = false;
    }

    public void Dispose()
    {
        _control.Dispose();
        foreach (var panel in _panels.Values)
        {
            panel.Dispose();
        }

        foreach (var context in _host.GraphContexts.Values)
        {
            EditorHistoryService.Current.Remove(context);
            EditorDirtyStateService.Current.Remove(context);
        }

        EditorHistoryService.Current.Deactivate();
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void TheShield_IsBuiltFromNothing_AppliedAndSaved_AsTheSameGraphGivesByHand()
    {
        Ok(Call("material_graph.create", new { name = "Shield", folder = "" }));
        var sample = MaterialGraphSamples.Shield();
        var ids = new Dictionary<string, string> { [sample.Nodes.Single(n => n.Type == MaterialGraphNodeTypes.Surface).Id] = MaterialGraphNodeTypes.Surface };

        foreach (var node in sample.Nodes.Where(node => node.Type != MaterialGraphNodeTypes.Surface))
        {
            ids[node.Id] = Ok(Call("material_graph.add_node",
                new { graph = "Shield.materialgraph", type = node.Type, position = new[] { node.Position.X, node.Position.Y } }))
                .GetProperty("node").GetString();
        }

        foreach (var node in sample.Nodes)
        {
            if (node.Name != null)
            {
                Set(ids[node.Id], "name", node.Name);
            }

            if (node.Default != null)
            {
                Set(ids[node.Id], "default", Json(node.Default));
            }

            if (node.Min != null)
            {
                Set(ids[node.Id], "min", node.Min);
                Set(ids[node.Id], "max", node.Max);
            }

            foreach (var (port, value) in node.Inputs)
            {
                Set(ids[node.Id], "input." + port, Json(value));
            }
        }

        if (sample.Surface != default)
        {
            Set(MaterialGraphNodeTypes.Surface, "surface", sample.Surface.ToString());
        }

        Set(MaterialGraphNodeTypes.Surface, "two_sided", sample.TwoSided);
        foreach (var link in sample.Links)
        {
            Ok(Call("material_graph.connect",
                new { graph = "Shield.materialgraph", from = ids[link.From], output = link.Output, to = ids[link.To], input = link.Input }));
        }

        var applied = Ok(Call("material_graph.apply", new { graph = "Shield.materialgraph" }));
        Assert.True(applied.GetProperty("applied").GetBoolean(), applied.ToString());
        Assert.True(applied.GetProperty("cost").GetProperty("added_instructions").GetInt32() > 0);
        var saved = Ok(Call("material_graph.save", new { graph = "Shield.materialgraph" }));

        Assert.Contains("Shield.fx", saved.GetProperty("written").EnumerateArray().Select(file => file.GetString()));
        Assert.Empty(saved.GetProperty("errors").EnumerateArray());
        var built = _panels.Values.Single().ToGraph();
        Assert.Equal(sample.Links.Count, built.Links.Count);
        Assert.Equal(sample.Nodes.Select(node => node.Type).Order(), built.Nodes.Select(node => node.Type).Order());
        var byHand = MaterialGraphBuild.Create(built, "Shield.materialgraph", Path.Combine(_folder, ".cache"));
        Assert.Equal(byHand.Effect, File.ReadAllText(Path.Combine(_folder, "Shield.fx")).Replace("\r\n", "\n"));
    }

    [Fact]
    public void Save_OfAGraphThatDoesNotCompile_AnswersWhyInErrors()
    {
        var builder = new MaterialGraphBuilder();
        var number = builder.Node("n", MaterialGraphNodeTypes.Number);
        number.Key = "strength";
        number.Default = MaterialValue.FromFloat(2f);
        number.Min = 0f;
        number.Max = 1f;
        builder.Link("n.value", "out.opacity");
        File.WriteAllText(Path.Combine(_folder, "Graph.materialgraph"), MaterialGraphJsonSerializer.Save(builder.Graph));

        var saved = Ok(Call("material_graph.save", new { graph = "Graph.materialgraph" }));

        Assert.True(saved.GetProperty("saved").GetBoolean());
        Assert.Contains(saved.GetProperty("errors").EnumerateArray(), error => error.GetString()!.Contains("outside the bounds"));
        Assert.False(File.Exists(Path.Combine(_folder, "Graph.fx")));
    }

    [Fact]
    public void Create_AddsTheGraphToTheAssetCatalog()
    {
        Ok(Call("material_graph.create", new { name = "Graph", folder = "" }));

        Assert.Equal("Graph", AssetCatalog.GetByFileName("Graph.materialgraph")?.Name);
        Assert.Contains("Graph.materialgraph", File.ReadAllText(Path.Combine(_folder, "AssetInfos.json")));
    }

    [Fact]
    public void EachChangeIsOneEntry_ThatRemoteUndoTakesBack()
    {
        Ok(Call("material_graph.create", new { name = "Graph", folder = "" }));
        string number = Add("number");
        string fresnel = Add("fresnel");
        string before = Graph();
        Set(number, "default", 0.5);
        Ok(Call("material_graph.connect", new { graph = "Graph.materialgraph", from = number, to = fresnel, input = "power" }));
        Ok(Call("material_graph.disconnect", new { graph = "Graph.materialgraph", to = fresnel, input = "power" }));
        Ok(Call("material_graph.remove_node", new { graph = "Graph.materialgraph", node = fresnel }));

        for (int i = 0; i < 4; i++)
        {
            Assert.True(Ok(Call("history.undo", new { context = "Graph.materialgraph" })).GetProperty("done").GetBoolean());
        }

        Assert.Equal(before, Graph());
        Assert.True(Ok(Call("history.redo", new { context = "Graph.materialgraph" })).GetProperty("done").GetBoolean());
        Assert.NotEqual(before, Graph());
    }

    [Fact]
    public void WhatCannotBeDone_IsRefusedAndChangesNothing()
    {
        Ok(Call("material_graph.create", new { name = "Graph", folder = "" }));
        string color = Add("color");
        string fresnel = Add("fresnel");
        string before = Graph();
        void Refused(string method, object parameters, string message)
        {
            var response = Call(method, parameters);
            Assert.NotNull(response.Error);
            Assert.Contains(message, response.Error.Message);
            Assert.Equal(before, Graph());
        }

        string graph = "Graph.materialgraph";
        Refused("material_graph.add_node", new { graph, type = "surface" }, "not a node type");
        Refused("material_graph.add_node", new { graph, type = "warp" }, "not a node type");
        Refused("material_graph.remove_node", new { graph, node = "surface" }, "cannot be deleted");
        Refused("material_graph.remove_node", new { graph, node = "nothing" }, "no node");
        Refused("material_graph.connect", new { graph, from = color, to = fresnel, input = "power" }, "refused");
        Refused("material_graph.connect", new { graph, from = color, to = fresnel, input = "nothing" }, "no input");
        Refused("material_graph.disconnect", new { graph, to = fresnel, input = "power" }, "No wire");
        Refused("material_graph.set_value", new { graph, node = color, property = "default", value = 1 }, "Color");
        Refused("material_graph.set_value", new { graph, node = color, property = "min", value = 1 }, "not a value");
        Refused("material_graph.set_value", new { graph, node = fresnel, property = "input.nothing", value = 1 }, "no input");
        Refused("material_graph.set_value", new { graph, node = "surface", property = "surface", value = "Glass" }, "Allowed values");
        Refused("material_graph.get", new { graph = "Missing.materialgraph" }, "does not exist");
        Refused("material_graph.get", new { graph = "../Out.materialgraph" }, "inside the project");
        Refused("material_graph.create", new { name = "Graph", folder = "" }, "already has an asset named");
        _host.IsPlaySessionActive = true;
        Refused("material_graph.add_node", new { graph, type = "uv" }, "play mode");
    }

    [Fact]
    public void Get_ReadsTheGraphWithItsErrors_AndApplyOfAnInvalidOneSaysWhy()
    {
        Ok(Call("material_graph.create", new { name = "Graph", folder = "" }));
        string number = Add("number");
        Set(number, "max", 1);
        Set(number, "default", 2);

        var read = Ok(Call("material_graph.get", new { graph = "Graph.materialgraph" }));
        var applied = Ok(Call("material_graph.apply", new { graph = "Graph.materialgraph" }));

        Assert.True(read.GetProperty("modified").GetBoolean());
        Assert.Contains("outside the bounds", read.GetProperty("messages").ToString());
        Assert.Equal(2, read.GetProperty("graph").GetProperty("nodes").GetArrayLength());
        Assert.False(applied.GetProperty("applied").GetBoolean());
        Assert.Contains("outside the bounds", applied.GetProperty("messages").ToString());
    }

    private MaterialGraphPanel Open(string fullPath)
    {
        if (_panels.TryGetValue(fullPath, out var open))
        {
            return open;
        }

        var context = new EditorHistoryContext(EditorHistoryContextKind.MaterialGraph, "remote-graph-" + _panels.Count);
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 900, 600);
        desktop.Windows.Add(window);
        var panel = new MaterialGraphPanel(window, EditorHistoryService.Current, context);
        Assert.True(panel.TryLoad(fullPath, out string error), error);
        _panels.Add(fullPath, panel);
        _host.GraphContexts.Add(fullPath, context);
        return panel;
    }

    private string Add(string type)
        => Ok(Call("material_graph.add_node", new { graph = "Graph.materialgraph", type })).GetProperty("node").GetString();

    private void Set(string node, string property, object value)
        => Ok(Call("material_graph.set_value", new { graph = _panels.Keys.Single().EndsWith("Shield.materialgraph", StringComparison.Ordinal) ? "Shield.materialgraph" : "Graph.materialgraph", node, property, value }));

    private string Graph() => MaterialGraphJsonSerializer.Save(_panels.Values.Single().ToGraph());

    private static JsonElement Json(MaterialValue value)
        => JsonDocument.Parse(MaterialValueJsonWriter.Save(value.Type, value).ToString(Newtonsoft.Json.Formatting.None)).RootElement.Clone();

    private RemoteResponse Call(string method, object parameters = null)
    {
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 1,
            Method = method,
            Params = parameters == null ? null : RemoteMessageCodec.ToElement(parameters),
        });
        _control.Dispatcher.Enqueue(call);
        _control.Pump();
        Assert.True(call.IsCompleted);
        return call.Completion.Result;
    }

    private static JsonElement Ok(RemoteResponse response)
    {
        Assert.True(response.Error == null, response.Error?.Message);
        return response.Result!.Value;
    }
}
