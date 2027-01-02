using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using Microsoft.Xna.Framework;

namespace CasaEngine.Tests.EditorServices.MaterialGraphs;

/// <summary>The graphs the tests translate: one per node type, the equivalent of <c>UnlitTexture</c> and the two examples.</summary>
internal static class MaterialGraphSamples
{
    private static MaterialValue F(float value) => MaterialValue.FromFloat(value);

    private static MaterialValue V2(float x, float y) => MaterialValue.FromVector2(new Vector2(x, y));

    /// <summary>
    /// A graph whose surface colour shows what a node of <paramref name="type"/> computes, and the colour at the centre of the
    /// quad of the drawing tests, with the time at 0.25 second.
    /// </summary>
    internal static (MaterialGraph Graph, Vector3 Expected) Node(string type)
    {
        var builder = new MaterialGraphBuilder();

        void Show(string from) => builder.Link(from, "out.color");

        // A number or a channel is spread over the colour by an addition of nothing.
        void ShowNumber(string from)
        {
            builder.Node("shown", "add");
            builder.Link(from, "shown.a").Link("shown.value", "out.color");
        }

        MaterialGraphNode N(string id, string nodeType, params (string Port, MaterialValue Value)[] inputs)
        {
            var node = builder.Node(id, nodeType);
            foreach (var (port, value) in inputs)
            {
                node.Inputs[port] = value;
            }

            return node;
        }

        void Split(string from)
        {
            N("split", "split");
            builder.Link(from, "split.value");
        }

        Vector3 Gray(float value) => new(value, value, value);
        Vector3 expected;
        switch (type)
        {
            case MaterialGraphNodeTypes.Surface:
                builder.Graph.Nodes[0].Inputs["color"] = MaterialValue.FromColor(new Color(51, 102, 153, 255));
                expected = new Vector3(0.2f, 0.4f, 0.6f);
                break;
            case MaterialGraphNodeTypes.Uv:
                N("a", type);
                Split("a.uv");
                ShowNumber("split.r");
                expected = Gray(0.506f);
                break;
            case MaterialGraphNodeTypes.Time:
                N("a", type);
                ShowNumber("a.time");
                expected = Gray(0.25f);
                break;
            case MaterialGraphNodeTypes.VertexColor:
                N("a", type);
                Show("a.color");
                expected = Gray(1f);
                break;
            case MaterialGraphNodeTypes.WorldPosition:
                // The quad is six units in front of the camera.
                N("a", type);
                Split("a.position");
                N("scale", "multiply", ("b", F(-0.1f)));
                builder.Link("split.b", "scale.a");
                ShowNumber("scale.value");
                expected = Gray(0.6f);
                break;
            case MaterialGraphNodeTypes.Fresnel:
                // Seen face on, there is no rim.
                N("a", type, ("power", F(1f)));
                N("not", "invert");
                builder.Link("a.value", "not.value");
                ShowNumber("not.value");
                expected = Gray(1f);
                break;
            case MaterialGraphNodeTypes.Number:
                N("a", type).Default = F(0.4f);
                ShowNumber("a.value");
                expected = Gray(0.4f);
                break;
            case MaterialGraphNodeTypes.Color:
                N("a", type).Default = MaterialValue.FromColor(new Color(10, 200, 90, 255));
                Show("a.color");
                expected = new Vector3(10f, 200f, 90f) / 255f;
                break;
            case MaterialGraphNodeTypes.Texture:
                N("a", type).EmptyTexture = ProjectMaterialEmptyTexture.White;
                Show("a.color");
                expected = Gray(1f);
                break;
            case MaterialGraphNodeTypes.Panner:
                N("a", type, ("speed", V2(1f, 0f)));
                Split("a.uv");
                ShowNumber("split.r");
                expected = Gray(0.756f);
                break;
            case MaterialGraphNodeTypes.Noise:
                // Half way between the cells (0, 0), which is 0, and (1, 0).
                N("a", type, ("uv", V2(0.5f, 0f)), ("scale", F(1f)));
                ShowNumber("a.value");
                float hash = MathF.Sin(12.9898f) * 43758.5453f;
                expected = Gray((hash - MathF.Floor(hash)) * 0.5f);
                break;
            case MaterialGraphNodeTypes.Add:
                N("a", type, ("a", F(0.2f)), ("b", F(0.3f)));
                ShowNumber("a.value");
                expected = Gray(0.5f);
                break;
            case MaterialGraphNodeTypes.Subtract:
                N("a", type, ("a", F(0.8f)), ("b", F(0.3f)));
                ShowNumber("a.value");
                expected = Gray(0.5f);
                break;
            case MaterialGraphNodeTypes.Multiply:
                N("a", type, ("a", MaterialValue.FromColor(new Color(200, 100, 50, 255))), ("b", F(0.5f)));
                Show("a.value");
                expected = new Vector3(100f, 50f, 25f) / 255f;
                break;
            case MaterialGraphNodeTypes.Lerp:
                N("a", type, ("a", F(0.2f)), ("b", F(0.8f)), ("t", F(0.25f)));
                ShowNumber("a.value");
                expected = Gray(0.35f);
                break;
            case MaterialGraphNodeTypes.Invert:
                N("a", type, ("value", F(0.3f)));
                ShowNumber("a.value");
                expected = Gray(0.7f);
                break;
            case MaterialGraphNodeTypes.Saturate:
                N("a", type, ("value", F(1.7f)));
                ShowNumber("a.value");
                expected = Gray(1f);
                break;
            case MaterialGraphNodeTypes.Step:
                N("a", type, ("edge", F(0.5f)), ("value", F(0.6f)));
                ShowNumber("a.value");
                expected = Gray(1f);
                break;
            case MaterialGraphNodeTypes.Smoothstep:
                N("a", type, ("value", F(0.25f)));
                ShowNumber("a.value");
                expected = Gray(0.15625f);
                break;
            case MaterialGraphNodeTypes.Split:
                N("a", "split", ("value", MaterialValue.FromVector3(new Vector3(0.1f, 0.7f, 0.9f))));
                ShowNumber("a.g");
                expected = Gray(0.7f);
                break;
            case MaterialGraphNodeTypes.Combine:
                N("a", type, ("r", F(0.2f)), ("g", F(0.4f)), ("b", F(0.6f)));
                Show("a.color");
                expected = new Vector3(0.2f, 0.4f, 0.6f);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, null);
        }

        return (builder.Graph, expected);
    }

    /// <summary>What <c>UnlitTexture.fx</c> shows: a texture times a tint, its alpha as the opacity.</summary>
    internal static MaterialGraph Unlit(MaterialSurfaceMode mode)
    {
        var builder = new MaterialGraphBuilder();
        builder.Graph.Surface = mode;
        builder.Node("texture", "texture");
        builder.Node("tint", "color");
        builder.Node("product", "multiply");
        builder.Node("channels", "split");
        builder.Link("texture.color", "product.a").Link("tint.color", "product.b").Link("product.value", "out.color")
            .Link("product.value", "channels.value").Link("channels.a", "out.opacity").Link("channels.a", "out.opacity_mask");
        return builder.Graph;
    }

    /// <summary>An energy shield: a bright rim and two drifting noises, its colour and its width as settings.</summary>
    internal static MaterialGraph Shield()
    {
        var builder = new MaterialGraphBuilder();
        builder.Graph.Surface = MaterialSurfaceMode.Transparent;

        var color = builder.Node("color", "color");
        color.Name = "Shield color";
        color.Default = MaterialValue.FromColor(new Color(64, 160, 255, 255));
        var power = builder.Node("power", "number");
        power.Name = "Edge width";
        (power.Default, power.Min, power.Max) = (F(3f), 0.5f, 8f);
        var speed = builder.Node("speed", "number");
        speed.Name = "Flow speed";
        (speed.Default, speed.Min, speed.Max) = (F(0.15f), 0f, 2f);

        builder.Node("rim", "fresnel");
        builder.Node("slow", "panner");
        builder.Node("fast", "panner");
        builder.Node("speed_fast", "multiply").Inputs["b"] = F(-1.7f);
        builder.Node("noise_slow", "noise").Inputs["scale"] = F(6f);
        builder.Node("noise_fast", "noise").Inputs["scale"] = F(11f);
        builder.Node("mixed", "lerp");
        var cells = builder.Node("cells", "smoothstep");
        cells.Inputs["min"] = F(0.45f);
        cells.Inputs["max"] = F(0.7f);
        builder.Node("energy", "add");
        builder.Node("clamped", "saturate");
        builder.Node("glow", "multiply");
        builder.Node("tone", "multiply");
        builder.Node("base", "lerp").Inputs["a"] = F(0.25f);

        builder.Link("power.value", "rim.power")
            .Link("speed.value", "slow.speed")
            .Link("speed.value", "speed_fast.a")
            .Link("speed_fast.value", "fast.speed")
            .Link("slow.uv", "noise_slow.uv")
            .Link("fast.uv", "noise_fast.uv")
            .Link("noise_slow.value", "mixed.a")
            .Link("noise_fast.value", "mixed.b")
            .Link("mixed.value", "cells.value")
            .Link("cells.value", "energy.a")
            .Link("rim.value", "energy.b")
            .Link("energy.value", "clamped.value")
            .Link("clamped.value", "base.t")
            .Link("base.value", "tone.a")
            .Link("color.color", "tone.b")
            .Link("tone.value", "out.color")
            .Link("rim.value", "glow.a")
            .Link("color.color", "glow.b")
            .Link("glow.value", "out.emissive")
            .Link("clamped.value", "out.opacity");
        LayOutShield(builder.Graph);
        return builder.Graph;
    }

    // The sample is read on screen: the noise on top, the composition under it, and a comment above each node whose title
    // does not tell its part. A comment is drawn over what it covers, so none covers a node.
    private static void LayOutShield(MaterialGraph graph)
    {
        void Place(string id, float x, float y, string comment = null)
        {
            graph.Nodes.Single(node => node.Id == id).Position = new Vector2(x, y);
            if (comment != null)
            {
                graph.Comments.Add(new MaterialGraphComment("about_" + id, comment, new Vector2(x, y - 48f), new Vector2(192f, 48f)));
            }
        }

        Place("power", 0f, 0f);
        Place("rim", 240f, 0f);
        Place("speed", 0f, 224f);
        Place("slow", 480f, 224f, "slow scroll");
        Place("speed_fast", 240f, 432f, "speed");
        Place("fast", 480f, 432f, "fast scroll");
        Place("noise_slow", 720f, 224f, "slow noise");
        Place("noise_fast", 720f, 432f, "fast noise");
        Place("mixed", 960f, 320f, "mix");
        Place("cells", 1200f, 320f, "cells");
        Place("energy", 480f, 688f, "energy");
        Place("clamped", 720f, 688f, "clamped");
        Place("base", 960f, 688f, "base");
        Place("color", 720f, 896f);
        Place("tone", 1200f, 688f, "tone");
        Place("glow", 1200f, 896f, "glow");
        Place("out", 1440f, 784f);
    }

    /// <summary>A dissolve: holes that open with a setting, with a glowing edge.</summary>
    internal static MaterialGraph Dissolve()
    {
        var builder = new MaterialGraphBuilder();
        builder.Graph.Surface = MaterialSurfaceMode.Masked;
        builder.Graph.TwoSided = true;

        var baseTexture = builder.Node("base", "texture");
        baseTexture.Name = "Base texture";
        var edge = builder.Node("edge", "color");
        edge.Name = "Edge color";
        edge.Default = MaterialValue.FromColor(new Color(255, 140, 40, 255));
        var amount = builder.Node("amount", "number");
        amount.Name = "Dissolved";
        (amount.Default, amount.Min, amount.Max) = (F(0.4f), 0f, 1f);

        builder.Node("grain", "noise").Inputs["scale"] = F(7f);
        builder.Node("kept", "step");
        builder.Node("inner_limit", "add").Inputs["b"] = F(0.08f);
        builder.Node("inner", "step");
        builder.Node("rim", "subtract");
        builder.Node("glow", "multiply");

        builder.Link("base.color", "out.color")
            .Link("amount.value", "kept.edge")
            .Link("grain.value", "kept.value")
            .Link("amount.value", "inner_limit.a")
            .Link("inner_limit.value", "inner.edge")
            .Link("grain.value", "inner.value")
            .Link("kept.value", "rim.a")
            .Link("inner.value", "rim.b")
            .Link("rim.value", "glow.a")
            .Link("edge.color", "glow.b")
            .Link("glow.value", "out.emissive")
            .Link("kept.value", "out.opacity_mask");
        return builder.Graph;
    }
}
