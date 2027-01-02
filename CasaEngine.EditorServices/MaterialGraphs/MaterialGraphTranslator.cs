using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>The effect and the material type a graph gives, and which node wrote which line of the effect.</summary>
public sealed class MaterialGraphTranslation
{
    internal MaterialGraphTranslation(string effect, ProjectMaterialDefinition definition, string[] lineNodes)
    {
        Effect = effect;
        Definition = definition;
        _lineNodes = lineNodes;
    }

    private readonly string[] _lineNodes;

    public string Effect { get; }

    public ProjectMaterialDefinition Definition { get; }

    /// <summary>The node that wrote the line <paramref name="line"/> of the effect (from 1), or null for the template.</summary>
    public string NodeAtLine(int line) => line >= 1 && line <= _lineNodes.Length ? _lineNodes[line - 1] : null;
}

/// <summary>
/// Turns a graph into a complete effect and a <c>.matdef</c> type (ADR-0659). Only the nodes that reach the surface are
/// written, each after the nodes that feed it, so the same graph gives the same bytes whatever the order of its file and the
/// places of its boxes. Nothing typed in the graph is copied into the code except numbers, keys (checked to be names of
/// code) and titles inside comments, stripped of what could end them.
/// </summary>
public static partial class MaterialGraphTranslator
{
    private const string EndMarker = "// [end]";

    public static MaterialGraphTranslation Translate(MaterialGraph graph, string name, Guid shaderAssetId)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var validation = MaterialGraphValidation.Validate(graph);
        if (!validation.CanGenerate)
        {
            var first = validation.Problems.First(problem => problem.Blocks);
            throw new InvalidOperationException($"The graph cannot be generated: node '{first.NodeId}': {first.Message}");
        }

        var writer = new Writer(validation);
        foreach (var node in validation.Reached)
        {
            writer.Write(node);
        }

        var code = new MaterialSurfaceCode(
            graph.Surface,
            writer.Declarations.Length == 0 ? string.Empty : writer.Declarations.Append(EndMarker).Append('\n').ToString(),
            writer.Body.Append("    ").Append(EndMarker).Append('\n').ToString(),
            writer.UsesVertexColor,
            writer.UsesEmissive);
        var effect = MaterialSurfaceTemplate.Build(code);
        var definition = new ProjectMaterialDefinition(name, shaderAssetId, writer.Parameters, graph.Surface, graph.TwoSided);
        return new MaterialGraphTranslation(effect, definition, MapLines(effect, writer.NodeOfVariable));
    }

    private static string[] MapLines(string effect, IReadOnlyDictionary<string, string> nodeOfVariable)
    {
        var lines = effect.Split('\n');
        var nodes = new string[lines.Length];
        string current = null;
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].Trim() == EndMarker)
            {
                current = null;
            }
            else if (Marker().Match(lines[i]) is { Success: true } match)
            {
                current = nodeOfVariable.GetValueOrDefault(match.Groups[1].Value, current);
            }

            nodes[i] = current;
        }

        return nodes;
    }

    private sealed class Writer
    {
        private readonly MaterialGraphValidation _validation;
        private readonly Dictionary<(string Node, string Port), (string Code, MaterialGraphValueType Type)> _outputs = [];
        private int _count;

        public Writer(MaterialGraphValidation validation) => _validation = validation;

        public StringBuilder Declarations { get; } = new();

        public StringBuilder Body { get; } = new();

        public List<ProjectMaterialParameter> Parameters { get; } = [];

        public Dictionary<string, string> NodeOfVariable { get; } = new(StringComparer.Ordinal);

        public bool UsesVertexColor { get; private set; }

        public bool UsesEmissive { get; private set; }

        public void Write(MaterialGraphNode node)
        {
            MaterialGraphNodeDescription.TryGet(node.Type, out var description);
            var variable = "n" + _count++.ToString(CultureInfo.InvariantCulture);
            NodeOfVariable[variable] = node.Id;
            var title = $"// [{variable}] {description.Label}{(node.Name == null ? string.Empty : ": " + CommentText(node.Name))}";
            Body.Append("    ").Append(title).Append('\n');

            if (node.Type == MaterialGraphNodeTypes.Surface)
            {
                WriteSurface(node, description);
                return;
            }

            if (MaterialGraphNodeTypes.IsParameter(node.Type))
            {
                Declare(node, title);
            }

            string In(string port) => Input(node, description.FindInput(port));
            var generic = _validation.TypeOf(node.Id, description.Outputs[0]);
            switch (node.Type)
            {
                case MaterialGraphNodeTypes.Uv:
                    Line(node, variable, "uv", MaterialGraphValueType.Vector2, "input.Uv");
                    break;
                case MaterialGraphNodeTypes.Time:
                    Line(node, variable, "time", MaterialGraphValueType.Float, "input.Time");
                    break;
                case MaterialGraphNodeTypes.VertexColor:
                    UsesVertexColor = true;
                    Line(node, variable, "color", MaterialGraphValueType.Color, "input.VertexColor");
                    break;
                case MaterialGraphNodeTypes.WorldPosition:
                    Line(node, variable, "position", MaterialGraphValueType.Vector3, "input.PositionWS");
                    break;
                case MaterialGraphNodeTypes.Fresnel:
                    // pow(0, 0) is undefined.
                    Line(node, variable, "value", MaterialGraphValueType.Float,
                        $"pow(max(1.0f - saturate(dot(input.NormalWS, input.ViewDirectionWS)), 0.0001f), {In("power")})");
                    break;
                case MaterialGraphNodeTypes.Number:
                    Line(node, variable, "value", MaterialGraphValueType.Float, "P_" + node.Key);
                    break;
                case MaterialGraphNodeTypes.Color:
                    Line(node, variable, "color", MaterialGraphValueType.Color, "P_" + node.Key);
                    break;
                case MaterialGraphNodeTypes.Texture:
                    Line(node, variable, "color", MaterialGraphValueType.Color, $"tex2D(S_{node.Key}, {In("uv")})");
                    break;
                case MaterialGraphNodeTypes.Panner:
                    Line(node, variable, "uv", MaterialGraphValueType.Vector2, $"{In("uv")} + {In("speed")} * input.Time");
                    break;
                case MaterialGraphNodeTypes.Noise:
                    Line(node, variable, "value", MaterialGraphValueType.Float, $"SurfaceNoise({In("uv")} * {In("scale")})");
                    break;
                case MaterialGraphNodeTypes.Add:
                    Line(node, variable, "value", generic, $"{In("a")} + {In("b")}");
                    break;
                case MaterialGraphNodeTypes.Subtract:
                    Line(node, variable, "value", generic, $"{In("a")} - {In("b")}");
                    break;
                case MaterialGraphNodeTypes.Multiply:
                    Line(node, variable, "value", generic, $"{In("a")} * {In("b")}");
                    break;
                case MaterialGraphNodeTypes.Lerp:
                    Line(node, variable, "value", generic, $"lerp({In("a")}, {In("b")}, {In("t")})");
                    break;
                case MaterialGraphNodeTypes.Invert:
                    Line(node, variable, "value", generic, $"1.0f - {In("value")}");
                    break;
                case MaterialGraphNodeTypes.Saturate:
                    Line(node, variable, "value", generic, $"saturate({In("value")})");
                    break;
                case MaterialGraphNodeTypes.Step:
                    Line(node, variable, "value", generic, $"step({In("edge")}, {In("value")})");
                    break;
                case MaterialGraphNodeTypes.Smoothstep:
                    Line(node, variable, "value", generic, $"smoothstep({In("min")}, {In("max")}, {In("value")})");
                    break;
                case MaterialGraphNodeTypes.Split:
                    WriteSplit(node, description, variable);
                    break;
                case MaterialGraphNodeTypes.Combine:
                    Body.Append($"    float4 {variable} = float4({In("r")}, {In("g")}, {In("b")}, {In("a")});\n");
                    _outputs[(node.Id, "vector2")] = (variable + ".xy", MaterialGraphValueType.Vector2);
                    _outputs[(node.Id, "vector3")] = (variable + ".xyz", MaterialGraphValueType.Vector3);
                    _outputs[(node.Id, "color")] = (variable, MaterialGraphValueType.Color);
                    break;
                default:
                    throw new InvalidOperationException($"No code is written for a '{node.Type}' node.");
            }
        }

        private void Line(MaterialGraphNode node, string variable, string output, MaterialGraphValueType type, string expression)
        {
            Body.Append($"    {Hlsl(type)} {variable} = {expression};\n");
            _outputs[(node.Id, output)] = (variable, type);
        }

        // The channels the value does not have are 0.
        private void WriteSplit(MaterialGraphNode node, MaterialGraphNodeDescription description, string variable)
        {
            var type = _validation.TypeOf(node.Id, description.Inputs[0]);
            var value = Input(node, description.Inputs[0]);
            var widened = type switch
            {
                MaterialGraphValueType.Vector2 => $"float4({value}, 0.0f, 0.0f)",
                MaterialGraphValueType.Vector3 => $"float4({value}, 0.0f)",
                MaterialGraphValueType.Float => $"(float4)({value})",
                _ => value,
            };
            Body.Append($"    float4 {variable} = {widened};\n");
            foreach (var (output, swizzle) in new[] { ("r", "x"), ("g", "y"), ("b", "z"), ("a", "w") })
            {
                _outputs[(node.Id, output)] = ($"{variable}.{swizzle}", MaterialGraphValueType.Float);
            }
        }

        private void WriteSurface(MaterialGraphNode node, MaterialGraphNodeDescription description)
        {
            foreach (var port in description.Inputs)
            {
                // What nothing feeds keeps the value the template starts with.
                if (_validation.LinkInto(node.Id, port.Name) == null && !node.Inputs.ContainsKey(port.Name))
                {
                    continue;
                }

                var value = Input(node, port);
                var target = port.Name switch
                {
                    "color" => $"output.Color = ({value}).rgb;",
                    "emissive" => $"output.Emissive = ({value}).rgb;",
                    "opacity" => $"output.Opacity = {value};",
                    _ => $"output.OpacityMask = {value};",
                };
                UsesEmissive |= port.Name == "emissive";
                Body.Append("    ").Append(target).Append('\n');
            }
        }

        private void Declare(MaterialGraphNode node, string title)
        {
            var parameter = "P_" + node.Key;
            Declarations.Append(title).Append('\n');
            var type = node.Type switch
            {
                MaterialGraphNodeTypes.Number => MaterialPropertyType.Float,
                MaterialGraphNodeTypes.Color => MaterialPropertyType.Color,
                _ => MaterialPropertyType.Texture,
            };
            if (type == MaterialPropertyType.Texture)
            {
                var filter = (node.Filter ?? MaterialGraphTextureFilter.Linear).ToString();
                var wrap = (node.Wrap ?? MaterialGraphTextureWrap.Wrap).ToString();
                Declarations.Append($"Texture2D {parameter};\n")
                    .Append($"sampler2D S_{node.Key} = sampler_state {{ Texture = <{parameter}>; ")
                    .Append($"MinFilter = {filter}; MagFilter = {filter}; MipFilter = {filter}; AddressU = {wrap}; AddressV = {wrap}; }};\n");
            }
            else
            {
                Declarations.Append(type == MaterialPropertyType.Float ? "float " : "float4 ").Append(parameter).Append(";\n");
            }

            Parameters.Add(new ProjectMaterialParameter(
                node.Key,
                string.IsNullOrWhiteSpace(node.Name) ? node.Key : node.Name,
                type,
                parameter,
                node.Default,
                node.Min,
                node.Max,
                node.EmptyTexture));
        }

        private string Input(MaterialGraphNode node, MaterialGraphPort port)
        {
            var target = _validation.TypeOf(node.Id, port);
            if (_validation.LinkInto(node.Id, port.Name) is { } link)
            {
                var (code, type) = _outputs[(link.From, link.Output)];
                return Convert(code, type, target);
            }

            if (node.Inputs.TryGetValue(port.Name, out var typed))
            {
                return Convert(Literal(typed), MaterialGraphValidation.TypeOf(typed), target);
            }

            if (port.DefaultsToUv)
            {
                return "input.Uv";
            }

            return Convert(Literal(port.Default), MaterialGraphValidation.TypeOf(port.Default), target);
        }

        private static string Convert(string code, MaterialGraphValueType from, MaterialGraphValueType to)
            => from == to ? code : $"(({Hlsl(to)}){code})";

        private static string Hlsl(MaterialGraphValueType type) => type switch
        {
            MaterialGraphValueType.Float => "float",
            MaterialGraphValueType.Vector2 => "float2",
            MaterialGraphValueType.Vector3 => "float3",
            _ => "float4",
        };

        private static string Literal(MaterialValue value)
        {
            if (value.TryGetFloat(out var number))
            {
                return Number(number);
            }

            if (value.TryGetVector2(out var v2))
            {
                return $"float2({Number(v2.X)}, {Number(v2.Y)})";
            }

            if (value.TryGetVector3(out var v3))
            {
                return $"float3({Number(v3.X)}, {Number(v3.Y)}, {Number(v3.Z)})";
            }

            var v4 = value.TryGetColor(out var color) ? color.ToVector4()
                : value.TryGetVector4(out var vector) ? vector
                : throw new InvalidOperationException($"A value of type '{value.Type}' cannot be written in the effect.");
            return $"float4({Number(v4.X)}, {Number(v4.Y)}, {Number(v4.Z)}, {Number(v4.W)})";
        }

        private static string Number(float number)
        {
            var text = number.ToString("R", CultureInfo.InvariantCulture);
            if (!text.Contains('.') && !text.Contains('E'))
            {
                text += ".0";
            }

            return number < 0f ? $"({text}f)" : text + "f";
        }

        // A line break or a trailing backslash in a title would let it leave its comment.
        private static string CommentText(string text)
            => new(text.Where(character => !char.IsControl(character) && character != '\\' && character != '\u2028' && character != '\u2029')
                .ToArray());
    }

    [GeneratedRegex(@"^\s*// \[(n\d+)\]")]
    private static partial Regex Marker();
}
