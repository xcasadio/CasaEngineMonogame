using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Materials;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Tests.Scene;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.MaterialGraphs;

/// <summary>
/// What a graph writes, compared with the files of <c>Golden/</c>. Set <c>CASAENGINE_UPDATE_GOLDEN=1</c> to write them again,
/// then read the difference before keeping it.
/// </summary>
public sealed partial class MaterialGraphTranslatorTests
{
    private static readonly Guid ShaderId = new("5d0c1b2a-9f4e-4f3a-8b7c-6d5e4f3a2b10");

    public static TheoryData<string> Samples()
    {
        var data = new TheoryData<string>();
        foreach (var type in MaterialGraphNodeTypes.All)
        {
            data.Add(type);
        }

        data.Add("shield");
        data.Add("dissolve");
        return data;
    }

    private static MaterialGraph Graph(string name) => name switch
    {
        "shield" => MaterialGraphSamples.Shield(),
        "dissolve" => MaterialGraphSamples.Dissolve(),
        _ => MaterialGraphSamples.Node(name).Graph,
    };

    // The lines the nodes wrote, then the type.
    private static string Generated(MaterialGraphTranslation translation)
    {
        var text = new StringBuilder();
        var lines = translation.Effect.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (translation.NodeAtLine(i + 1) != null)
            {
                text.Append(lines[i]).Append('\n');
            }
        }

        var definition = new JObject();
        ProjectMaterialDefinitionJsonWriter.Save(translation.Definition, definition);
        return text.Append("---\n").Append(definition.ToString().Replace("\r\n", "\n")).Append('\n').ToString();
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void AGraph_WritesTheExpectedCodeAndType_InAnyCulture(string name)
    {
        var translation = MaterialGraphTranslator.Translate(Graph(name), name, ShaderId);
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        try
        {
            var french = MaterialGraphTranslator.Translate(Graph(name), name, ShaderId);
            Assert.Equal(translation.Effect, french.Effect);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }

        var file = Path.Combine(LegacyCameraEntityDataTests.FindRepositoryRoot(),
            "CasaEngine.Tests", "EditorServices", "MaterialGraphs", "Golden", name + ".txt");
        if (System.Environment.GetEnvironmentVariable("CASAENGINE_UPDATE_GOLDEN") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, Generated(translation));
        }

        Assert.Equal(File.ReadAllText(file).Replace("\r\n", "\n"), Generated(translation));
        Assert.DoesNotContain("#include", translation.Effect);
    }

    [Theory]
    [MemberData(nameof(Samples))]
    public void TheCodeOfTheNodes_ReadsNothingOfTheHost(string name)
    {
        var translation = MaterialGraphTranslator.Translate(Graph(name), name, ShaderId);
        var lines = translation.Effect.Split('\n');
        var allowed = new HashSet<string>
        {
            "input", "output", "Uv", "VertexColor", "PositionWS", "NormalWS", "ViewDirectionWS", "Time",
            "Color", "Emissive", "Opacity", "OpacityMask", "rgb", "x", "y", "z", "w", "xy", "xyz",
            "float", "float2", "float3", "float4", "Texture2D", "sampler2D", "sampler_state", "Texture", "Linear", "Point",
            "Wrap", "Clamp", "MinFilter", "MagFilter", "MipFilter", "AddressU", "AddressV",
            "pow", "max", "saturate", "dot", "tex2D", "lerp", "step", "smoothstep", "SurfaceNoise",
        };

        for (int i = 0; i < lines.Length; i++)
        {
            if (translation.NodeAtLine(i + 1) == null)
            {
                continue;
            }

            var code = lines[i].Split("//")[0];
            foreach (Match word in Identifier().Matches(code))
            {
                Assert.True(allowed.Contains(word.Value) || Own().IsMatch(word.Value), $"{name}: '{word.Value}' in '{lines[i]}'");
            }
        }
    }

    [Fact]
    public void MovingABoxOrWritingANote_ChangesNothing_AndAUnwiredNodeIsNotWritten()
    {
        var graph = MaterialGraphSamples.Shield();
        var first = MaterialGraphTranslator.Translate(graph, "shield", ShaderId);

        graph.Nodes[3].Position = new Microsoft.Xna.Framework.Vector2(900f, 12f);
        graph.Comments.Add(new MaterialGraphComment("c", "note", default, default));
        graph.Nodes.Add(new MaterialGraphNode("zz", "texture") { Key = "unused" });
        graph.Nodes.Reverse();
        graph.Links.Reverse();
        var second = MaterialGraphTranslator.Translate(graph, "shield", ShaderId);

        Assert.Equal(first.Effect, second.Effect);
        Assert.Equal(first.Definition.Parameters, second.Definition.Parameters);
    }

    [Fact]
    public void ATitle_CannotLeaveItsComment()
    {
        var graph = MaterialGraphSamples.Shield();
        graph.Nodes.Single(node => node.Id == "power").Name = "Width\r\nfloat broken;\u2028broken2\\";

        var effect = MaterialGraphTranslator.Translate(graph, "shield", ShaderId).Effect;

        Assert.All(effect.Split('\n').Where(line => line.Contains("broken")), line => Assert.StartsWith("//", line.TrimStart()));
        Assert.DoesNotContain(effect.Split('\n').Where(line => line.Contains("broken")), line => line.EndsWith('\\'));
    }

    [Fact]
    public void AGraphThatCannotBeGenerated_SaysWhich()
    {
        var builder = new MaterialGraphBuilder();
        builder.Node("c", "color");
        builder.Link("c.color", "out.opacity");

        var error = Assert.Throws<InvalidOperationException>(() => MaterialGraphTranslator.Translate(builder.Graph, "x", ShaderId));

        Assert.Contains("'out'", error.Message);
    }

    [GeneratedRegex(@"(?<![\w.])[A-Za-z_]\w*|(?<=\.)[A-Za-z_]\w*")]
    private static partial Regex Identifier();

    [GeneratedRegex(@"^(n\d+|[PS]_\w+|f)$")]
    private static partial Regex Own();
}
