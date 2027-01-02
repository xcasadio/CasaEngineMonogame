using System.Globalization;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.MaterialGraphs;

public sealed class MaterialGraphSerializationTests
{
    private static MaterialGraph EveryNodeType()
    {
        var graph = new MaterialGraph
        {
            ShaderAssetId = new Guid("11111111-1111-1111-1111-111111111111"),
            DefinitionAssetId = new Guid("22222222-2222-2222-2222-222222222222"),
            Surface = MaterialSurfaceMode.Masked,
            TwoSided = true,
        };
        int index = 0;
        foreach (var type in MaterialGraphNodeTypes.All)
        {
            graph.Nodes.Add(new MaterialGraphNode($"n{index:D2}", type) { Position = new Vector2(index * 10.5f, -index) });
            index++;
        }

        var number = graph.Nodes.Single(node => node.Type == MaterialGraphNodeTypes.Number);
        number.Key = "power";
        number.Name = "Edge width";
        number.Default = MaterialValue.FromFloat(0.35f);
        number.Min = 0.1f;
        number.Max = 8f;

        var color = graph.Nodes.Single(node => node.Type == MaterialGraphNodeTypes.Color);
        color.Key = "tint";
        color.Default = MaterialValue.FromColor(new Color(64, 160, 255, 128));

        var texture = graph.Nodes.Single(node => node.Type == MaterialGraphNodeTypes.Texture);
        texture.Key = "pattern";
        texture.EmptyTexture = ProjectMaterialEmptyTexture.Black;
        texture.Filter = MaterialGraphTextureFilter.Point;
        texture.Wrap = MaterialGraphTextureWrap.Clamp;

        var step = graph.Nodes.Single(node => node.Type == MaterialGraphNodeTypes.Step);
        step.Inputs["value"] = MaterialValue.FromVector3(new Vector3(0.25f, 0.5f, 0.75f));
        step.Inputs["edge"] = MaterialValue.FromFloat(0.5f);

        graph.Links.Add(new MaterialGraphLink(color.Id, "color", "n00", "color"));
        graph.Links.Add(new MaterialGraphLink(number.Id, "value", step.Id, "edge2"));
        graph.Comments.Add(new MaterialGraphComment("c1", "A note,\nover two lines", new Vector2(1.5f, 2f), new Vector2(200f, 80f)));
        return graph;
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("fr-FR")]
    public void AGraphOfEveryNodeType_ReadAndWrittenAgain_GivesTheSameBytes(string culture)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            var written = MaterialGraphJsonSerializer.Save(EveryNodeType());

            var loaded = MaterialGraphJsonSerializer.Load(written, "all.materialgraph");

            Assert.Null(loaded.ReadOnlyReason);
            Assert.Equal(written, MaterialGraphJsonSerializer.Save(loaded));
            Assert.DoesNotContain("\r", written);
            Assert.Contains("0.35", written);
            Assert.Equal(MaterialGraphNodeTypes.All.Count, loaded.Nodes.Count);
            var number = loaded.Nodes.Single(node => node.Type == MaterialGraphNodeTypes.Number);
            Assert.Equal(MaterialValue.FromFloat(0.35f), number.Default);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void TheOrderInMemory_DoesNotChangeTheBytes()
    {
        var graph = EveryNodeType();
        var written = MaterialGraphJsonSerializer.Save(graph);

        graph.Nodes.Reverse();
        graph.Links.Reverse();

        Assert.Equal(written, MaterialGraphJsonSerializer.Save(graph));
    }

    private const string Minimal = """
        { "version": 1, "surface": "Opaque", "two_sided": false,
          "nodes": [ { "id": "out", "type": "surface", "position": [0, 0] },
                     { "id": "t", "type": "time", "position": [1, 2] } ],
          "links": [ { "from": "t", "output": "time", "to": "out", "input": "opacity" } ] }
        """;

    [Theory]
    [InlineData("\"type\": \"time\"", "\"type\": \"sine\"", "'sine'")]
    [InlineData("\"version\": 1", "\"version\": 2", "version 2")]
    public void AnUnknownNodeOrANewerVersion_IsShownAndNeverWritten(string search, string replacement, string named)
    {
        var graph = MaterialGraphJsonSerializer.Load(Minimal.Replace(search, replacement), "new.materialgraph");

        Assert.Equal(2, graph.Nodes.Count);
        Assert.Contains("new.materialgraph", graph.ReadOnlyReason);
        Assert.Contains(named, graph.ReadOnlyReason);
        var refusal = Assert.Throws<InvalidOperationException>(() => MaterialGraphJsonSerializer.Save(graph));
        Assert.Equal(graph.ReadOnlyReason, refusal.Message);
    }

    // A newer engine may write what this one cannot read: the file still opens, and says its version.
    [Theory]
    [InlineData("\"surface\": \"Opaque\"", "\"surface\": \"Glass\"")]
    [InlineData("\"two_sided\": false", "\"two_sided\": \"back\", \"lighting\": 1")]
    [InlineData("\"links\":", "\"comments\": [ { \"id\": \"c\", \"text\": \"n\" } ], \"links\":")]
    [InlineData("\"position\": [1, 2]", "\"position\": [1, 2], \"inputs\": { \"a\": \"time\" }")]
    public void ANewerFile_OpensReadOnly_WhateverItHolds(string search, string replacement)
    {
        var graph = MaterialGraphJsonSerializer.Load(
            Minimal.Replace("\"version\": 1", "\"version\": 2").Replace(search, replacement), "new.materialgraph");

        Assert.Contains("version 2", graph.ReadOnlyReason);
    }

    [Theory]
    [InlineData("{ \"version\": 1,", "{ \"version\": ", "(the whole file)")]
    [InlineData("\"version\": 1", "\"version\": \"1\"", "version")]
    [InlineData("\"surface\": \"Opaque\"", "\"surface\": \"Glass\"", "surface")]
    [InlineData("\"two_sided\": false", "\"two_sided\": 0", "two_sided")]
    [InlineData("\"id\": \"t\"", "\"id\": \"out\"", "nodes[1].id")]
    [InlineData("\"position\": [1, 2]", "\"position\": [1]", "nodes[1].position")]
    [InlineData("\"position\": [1, 2]", "\"position\": [1, 99999999999999999999]", "nodes[1].position")]
    [InlineData("\"position\": [1, 2]", "\"position\": [1, 2], \"inputs\": { \"a\": \"x\" }", "nodes[1].inputs.a")]
    [InlineData("\"position\": [1, 2]", "\"position\": [1, 2], \"default\": 1", "nodes[1].default")]
    [InlineData("\"type\": \"time\"", "\"type\": \"surface\"", "nodes")]
    [InlineData("\"from\": \"t\"", "\"from\": \"gone\"", "links[0].from")]
    [InlineData(", \"input\": \"opacity\"", "", "links[0].input")]
    [InlineData("\"input\": \"opacity\"", "\"port\": \"opacity\"", "links[0].port")]
    [InlineData("\"two_sided\": false", "\"two_sidded\": false", "two_sidded")]
    [InlineData("\"position\": [1, 2]", "\"position\": [1, 2], \"colour\": 1", "nodes[1].colour")]
    [InlineData("\"input\": \"opacity\"", "\"input\": \"opacity\", \"width\": 2", "links[0].width")]
    [InlineData("\"links\":", "\"comments\": [ { \"id\": \"c\", \"text\": \"n\", \"position\": [0, 0], \"size\": [1, 1], \"tint\": 0 } ], \"links\":", "comments[0].tint")]
    [InlineData("\"position\": [1, 2]", "\"position\": [1, 2], \"inputs\": { \"a\": NaN }", "nodes[1].inputs.a")]
    [InlineData("\"position\": [1, 2]", "\"position\": [1, 2], \"inputs\": { \"a\": 1e300 }", "nodes[1].inputs.a")]
    [InlineData("\"position\": [1, 2]", "\"position\": [1, 2], \"inputs\": { \"a\": { \"x\": 0, \"y\": Infinity } }", "nodes[1].inputs.a")]
    [InlineData("\"type\": \"time\"", "\"type\": \"number\", \"default\": NaN", "nodes[1].default")]
    public void AFileWithAMistake_IsRefusedAndTheMessageNamesTheFileAndTheField(string search, string replacement, string field)
    {
        var exception = Assert.Throws<InvalidDataException>(
            () => MaterialGraphJsonSerializer.Load(Minimal.Replace(search, replacement), "broken.materialgraph"));

        Assert.Contains("broken.materialgraph", exception.Message);
        Assert.Contains($"'{field}'", exception.Message);
    }
}
