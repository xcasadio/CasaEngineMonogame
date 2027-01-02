using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>What a port carries. <see cref="Generic"/> takes the type of what feeds the node.</summary>
public enum MaterialGraphValueType
{
    Float,
    Vector2,
    Vector3,
    Vector4,
    Color,
    Generic,
}

/// <summary>One port of a node type, by its stable name.</summary>
/// <param name="Default">The value of an input that no link feeds and that nothing was typed on, or null.</param>
/// <param name="DefaultsToUv">An input that reads the texture coordinates of the mesh when nothing feeds it.</param>
public sealed record MaterialGraphPort(
    string Name,
    string Label,
    MaterialGraphValueType Type,
    MaterialValue Default = null,
    bool DefaultsToUv = false);

/// <summary>A node type, described once for the validation, the translator and the editor.</summary>
public sealed record MaterialGraphNodeDescription(
    string Type,
    string Label,
    IReadOnlyList<MaterialGraphPort> Inputs,
    IReadOnlyList<MaterialGraphPort> Outputs)
{
    private static readonly Dictionary<string, MaterialGraphNodeDescription> Descriptions = Describe()
        .ToDictionary(description => description.Type, StringComparer.Ordinal);

    public static IReadOnlyCollection<MaterialGraphNodeDescription> All => Descriptions.Values;

    public static bool TryGet(string type, out MaterialGraphNodeDescription description)
        => Descriptions.TryGetValue(type, out description);

    public MaterialGraphPort FindInput(string name) => Inputs.FirstOrDefault(port => port.Name == name);

    public MaterialGraphPort FindOutput(string name) => Outputs.FirstOrDefault(port => port.Name == name);

    /// <summary>Equal types, or a number copied over a vector or a colour. Nothing else.</summary>
    public static bool CanConnect(MaterialGraphValueType from, MaterialGraphValueType to)
        => to == MaterialGraphValueType.Generic || from == to || from == MaterialGraphValueType.Float;

    private static IEnumerable<MaterialGraphNodeDescription> Describe()
    {
        var none = Array.Empty<MaterialGraphPort>();

        yield return Node(MaterialGraphNodeTypes.Surface, "Surface",
            [
                In("color", "Color", MaterialGraphValueType.Color, MaterialValue.FromColor(Color.White)),
                In("emissive", "Emissive", MaterialGraphValueType.Color, MaterialValue.FromColor(Color.Black)),
                Number("opacity", "Opacity", 1f),
                Number("opacity_mask", "Opacity Mask", 1f),
            ],
            none);

        yield return Node(MaterialGraphNodeTypes.Uv, "UV", none, [Out("uv", "UV", MaterialGraphValueType.Vector2)]);
        yield return Node(MaterialGraphNodeTypes.Time, "Time", none, [Out("time", "Time", MaterialGraphValueType.Float)]);
        yield return Node(MaterialGraphNodeTypes.VertexColor, "Vertex Color", none, [Out("color", "Color", MaterialGraphValueType.Color)]);
        yield return Node(MaterialGraphNodeTypes.WorldPosition, "World Position", none, [Out("position", "Position", MaterialGraphValueType.Vector3)]);
        yield return Node(MaterialGraphNodeTypes.Fresnel, "Fresnel", [Number("power", "Power", 5f)], [Out("value", "Value", MaterialGraphValueType.Float)]);

        yield return Node(MaterialGraphNodeTypes.Number, "Number", none, [Out("value", "Value", MaterialGraphValueType.Float)]);
        yield return Node(MaterialGraphNodeTypes.Color, "Color", none, [Out("color", "Color", MaterialGraphValueType.Color)]);
        yield return Node(MaterialGraphNodeTypes.Texture, "Texture", [Uv()], [Out("color", "Color", MaterialGraphValueType.Color)]);

        yield return Node(MaterialGraphNodeTypes.Panner, "Panner",
            [Uv(), In("speed", "Speed", MaterialGraphValueType.Vector2, MaterialValue.FromVector2(new Vector2(0.1f, 0f)))],
            [Out("uv", "UV", MaterialGraphValueType.Vector2)]);
        yield return Node(MaterialGraphNodeTypes.Noise, "Noise",
            [Uv(), Number("scale", "Scale", 8f)],
            [Out("value", "Value", MaterialGraphValueType.Float)]);

        yield return Math(MaterialGraphNodeTypes.Add, "Add", ("a", "A", 0f), ("b", "B", 0f));
        yield return Math(MaterialGraphNodeTypes.Subtract, "Subtract", ("a", "A", 0f), ("b", "B", 0f));
        yield return Math(MaterialGraphNodeTypes.Multiply, "Multiply", ("a", "A", 1f), ("b", "B", 1f));
        yield return Node(MaterialGraphNodeTypes.Lerp, "Lerp",
            [Generic("a", "A", 0f), Generic("b", "B", 1f), Number("t", "T", 0.5f)],
            [Out("value", "Value", MaterialGraphValueType.Generic)]);
        yield return Math(MaterialGraphNodeTypes.Invert, "Invert", ("value", "Value", 0f));
        yield return Math(MaterialGraphNodeTypes.Saturate, "Saturate", ("value", "Value", 0f));
        yield return Math(MaterialGraphNodeTypes.Step, "Step", ("edge", "Edge", 0.5f), ("value", "Value", 0f));
        yield return Math(MaterialGraphNodeTypes.Smoothstep, "Smoothstep", ("min", "Min", 0f), ("max", "Max", 1f), ("value", "Value", 0f));

        yield return Node(MaterialGraphNodeTypes.Split, "Split",
            [Generic("value", "Value", 0f)],
            [
                Out("r", "R", MaterialGraphValueType.Float),
                Out("g", "G", MaterialGraphValueType.Float),
                Out("b", "B", MaterialGraphValueType.Float),
                Out("a", "A", MaterialGraphValueType.Float),
            ]);
        yield return Node(MaterialGraphNodeTypes.Combine, "Combine",
            [Number("r", "R", 0f), Number("g", "G", 0f), Number("b", "B", 0f), Number("a", "A", 1f)],
            [
                Out("vector2", "RG", MaterialGraphValueType.Vector2),
                Out("vector3", "RGB", MaterialGraphValueType.Vector3),
                Out("color", "RGBA", MaterialGraphValueType.Color),
            ]);
    }

    private static MaterialGraphNodeDescription Node(
        string type, string label, IReadOnlyList<MaterialGraphPort> inputs, IReadOnlyList<MaterialGraphPort> outputs)
        => new(type, label, inputs, outputs);

    // Every input and the output have the type of what feeds the node.
    private static MaterialGraphNodeDescription Math(string type, string label, params (string Name, string Label, float Default)[] inputs)
        => Node(type, label,
            inputs.Select(input => Generic(input.Name, input.Label, input.Default)).ToArray(),
            [Out("value", "Value", MaterialGraphValueType.Generic)]);

    private static MaterialGraphPort In(string name, string label, MaterialGraphValueType type, MaterialValue value = null)
        => new(name, label, type, value);

    private static MaterialGraphPort Number(string name, string label, float value)
        => new(name, label, MaterialGraphValueType.Float, MaterialValue.FromFloat(value));

    private static MaterialGraphPort Generic(string name, string label, float value)
        => new(name, label, MaterialGraphValueType.Generic, MaterialValue.FromFloat(value));

    private static MaterialGraphPort Uv() => new("uv", "UV", MaterialGraphValueType.Vector2, DefaultsToUv: true);

    private static MaterialGraphPort Out(string name, string label, MaterialGraphValueType type) => new(name, label, type);
}
