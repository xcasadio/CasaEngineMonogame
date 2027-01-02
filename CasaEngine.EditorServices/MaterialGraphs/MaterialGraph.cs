using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>A material graph, as a <c>.materialgraph</c> file holds it (ADR-0659).</summary>
public sealed class MaterialGraph
{
    public const int CurrentVersion = 1;

    /// <summary>The asset of the generated effect, empty before the first generation.</summary>
    public Guid ShaderAssetId { get; set; }

    /// <summary>The asset of the generated <c>.matdef</c> file, empty before the first generation.</summary>
    public Guid DefinitionAssetId { get; set; }

    public MaterialSurfaceMode Surface { get; set; }

    public bool TwoSided { get; set; }

    public List<MaterialGraphNode> Nodes { get; } = [];

    public List<MaterialGraphLink> Links { get; } = [];

    public List<MaterialGraphComment> Comments { get; } = [];

    /// <summary>
    /// Why the file cannot be written back (a newer version, a node type this engine does not know), or null. The graph can
    /// still be shown; nothing of it is lost because nothing rewrites it.
    /// </summary>
    public string ReadOnlyReason { get; internal set; }

    /// <summary>A graph of the same content that a later change of this one leaves as it is.</summary>
    public MaterialGraph Copy()
    {
        var copy = new MaterialGraph
        {
            ShaderAssetId = ShaderAssetId,
            DefinitionAssetId = DefinitionAssetId,
            Surface = Surface,
            TwoSided = TwoSided,
            ReadOnlyReason = ReadOnlyReason,
        };
        copy.Nodes.AddRange(Nodes.Select(node => node.Copy()));
        copy.Links.AddRange(Links);
        copy.Comments.AddRange(Comments);
        return copy;
    }
}

/// <summary>One box of a graph. The parameter fields are used by the <c>number</c>, <c>color</c> and <c>texture</c> nodes only.</summary>
public sealed class MaterialGraphNode
{
    public MaterialGraphNode(string id, string type)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        Id = id;
        Type = type;
    }

    public string Id { get; }

    /// <summary>The stable name of the type (<see cref="MaterialGraphNodeTypes"/>).</summary>
    public string Type { get; }

    public Vector2 Position { get; set; }

    /// <summary>The values typed on inputs that no link feeds, by the stable name of the port.</summary>
    public SortedDictionary<string, MaterialValue> Inputs { get; } = new(StringComparer.Ordinal);

    /// <summary>The key of the parameter: it never changes, materials store their values under it.</summary>
    public string Key { get; set; }

    public string Name { get; set; }

    public MaterialValue Default { get; set; }

    public float? Min { get; set; }

    public float? Max { get; set; }

    public ProjectMaterialEmptyTexture? EmptyTexture { get; set; }

    public MaterialGraphTextureFilter? Filter { get; set; }

    public MaterialGraphTextureWrap? Wrap { get; set; }

    internal MaterialGraphNode Copy()
    {
        var copy = new MaterialGraphNode(Id, Type)
        {
            Position = Position,
            Key = Key,
            Name = Name,
            Default = Default,
            Min = Min,
            Max = Max,
            EmptyTexture = EmptyTexture,
            Filter = Filter,
            Wrap = Wrap,
        };
        foreach (var (port, value) in Inputs)
        {
            copy.Inputs[port] = value;
        }

        return copy;
    }
}

public enum MaterialGraphTextureFilter
{
    Linear,
    Point,
}

public enum MaterialGraphTextureWrap
{
    Wrap,
    Clamp,
}

/// <summary>A wire from an output of a node to an input of another, both named by their stable port names.</summary>
public sealed record MaterialGraphLink(string From, string Output, string To, string Input);

/// <summary>A note on the canvas.</summary>
public sealed record MaterialGraphComment(string Id, string Text, Vector2 Position, Vector2 Size);
