namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>The stable names of the node types (ADR-0659): the twenty a graph is made of, and the final surface.</summary>
public static class MaterialGraphNodeTypes
{
    public const string Surface = "surface";

    public const string Uv = "uv";
    public const string Time = "time";
    public const string VertexColor = "vertex_color";
    public const string WorldPosition = "world_position";
    public const string Fresnel = "fresnel";

    public const string Number = "number";
    public const string Color = "color";
    public const string Texture = "texture";

    public const string Panner = "panner";
    public const string Noise = "noise";

    public const string Add = "add";
    public const string Subtract = "subtract";
    public const string Multiply = "multiply";
    public const string Lerp = "lerp";
    public const string Invert = "invert";
    public const string Saturate = "saturate";
    public const string Step = "step";
    public const string Smoothstep = "smoothstep";

    public const string Split = "split";
    public const string Combine = "combine";

    public static IReadOnlyList<string> All { get; } =
    [
        Surface,
        Uv, Time, VertexColor, WorldPosition, Fresnel,
        Number, Color, Texture,
        Panner, Noise,
        Add, Subtract, Multiply, Lerp, Invert, Saturate, Step, Smoothstep,
        Split, Combine,
    ];

    /// <summary>The nodes that are a setting of the materials made from the graph.</summary>
    public static bool IsParameter(string type) => type is Number or Color or Texture;
}
