using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Framework.Materials;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Materials.Serialization;
using MGUI.Core.UI;
using MGUI.Core.UI.Graph;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Turns a material graph into the document the graph view edits, and back (ADR-0659, design D11: that document is the only
/// model while a graph is open). The values of a node are its properties, so that each change of one can be undone.
/// </summary>
internal sealed class MaterialGraphDocumentMapper
{
    public const string KeyProperty = "key";
    public const string NameProperty = "name";
    public const string DefaultProperty = "default";
    public const string MinProperty = "min";
    public const string MaxProperty = "max";
    public const string EmptyTextureProperty = "empty_texture";
    public const string FilterProperty = "filter";
    public const string WrapProperty = "wrap";
    public const string InputPropertyPrefix = "input.";
    public const string SurfaceProperty = "surface";
    public const string TwoSidedProperty = "two_sided";

    // The ids of the file are texts; the ids of the view are Guids. What is not a Guid keeps its text here.
    private readonly Dictionary<Guid, string> _nodeIds = new();
    private readonly Dictionary<Guid, string> _commentIds = new();

    /// <summary>The first link of the last graph turned into a document that names a port which does not exist, or null.</summary>
    public MaterialGraphLink UnreadableLink { get; private set; }

    public static GraphNodePalette CreatePalette()
    {
        var definitions = new List<GraphNodeDefinition>();
        foreach (string type in MaterialGraphNodeTypes.All)
        {
            if (type == MaterialGraphNodeTypes.Surface || !MaterialGraphNodeDescription.TryGet(type, out var description))
            {
                continue;
            }

            definitions.Add(new GraphNodeDefinition(type, description.Label, CategoryOf(type), PortsOf(description)));
        }

        return new GraphNodePalette(definitions);
    }

    public GraphDocument ToDocument(MaterialGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        _nodeIds.Clear();
        _commentIds.Clear();
        UnreadableLink = null;

        var document = new GraphDocument { DisallowCycles = true };
        var nodes = new Dictionary<string, GraphNodeModel>(StringComparer.Ordinal);
        foreach (var node in graph.Nodes)
        {
            var model = CreateNode(node, graph);
            document.AddNode(model);
            nodes[node.Id] = model;
        }

        foreach (var link in graph.Links)
        {
            if (!nodes.TryGetValue(link.From, out var from) || !nodes.TryGetValue(link.To, out var to))
            {
                continue;
            }

            var source = FindPort(from, link.Output, GraphPortDirection.Output);
            var target = FindPort(to, link.Input, GraphPortDirection.Input);
            if (source != null && target != null)
            {
                document.AddEdge(new GraphEdgeModel(Guid.NewGuid(), from.Id, source.Id, to.Id, target.Id), validate: false);
            }
            else
            {
                UnreadableLink ??= link;
            }
        }

        foreach (var comment in graph.Comments)
        {
            var id = ToGuid(comment.Id);
            _commentIds[id] = comment.Id;
            document.AddComment(new GraphCommentModel(id,
                new Rectangle((int)MathF.Round(comment.Position.X), (int)MathF.Round(comment.Position.Y),
                    (int)MathF.Round(comment.Size.X), (int)MathF.Round(comment.Size.Y)),
                string.Empty, comment.Text));
        }

        return document;
    }

    /// <summary>The graph the document holds. The ids of the generated files are not in the document: the caller gives them.</summary>
    public MaterialGraph ToGraph(GraphDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var graph = new MaterialGraph();
        foreach (var model in document.Nodes)
        {
            var node = new MaterialGraphNode(NodeIdOf(model.Id), model.NodeType)
            {
                Position = model.Position,
                Key = Read(model, KeyProperty),
                Name = Read(model, NameProperty),
                Default = Decode(Read(model, DefaultProperty)),
                Min = ReadNumber(model, MinProperty),
                Max = ReadNumber(model, MaxProperty),
                EmptyTexture = ReadEnum<ProjectMaterialEmptyTexture>(model, EmptyTextureProperty),
                Filter = ReadEnum<MaterialGraphTextureFilter>(model, FilterProperty),
                Wrap = ReadEnum<MaterialGraphTextureWrap>(model, WrapProperty),
            };

            foreach (var (key, value) in model.Properties)
            {
                if (key.StartsWith(InputPropertyPrefix, StringComparison.Ordinal) && Decode(value) is { } typed)
                {
                    node.Inputs[key[InputPropertyPrefix.Length..]] = typed;
                }
            }

            if (model.NodeType == MaterialGraphNodeTypes.Surface)
            {
                graph.Surface = ReadEnum<MaterialSurfaceMode>(model, SurfaceProperty) ?? MaterialSurfaceMode.Opaque;
                graph.TwoSided = Read(model, TwoSidedProperty) == "true";
            }

            graph.Nodes.Add(node);
        }

        foreach (var edge in document.Edges)
        {
            var source = document.TryGetNode(edge.SourceNodeId);
            var target = document.TryGetNode(edge.TargetNodeId);
            string output = PortName(source, edge.SourcePortId);
            string input = PortName(target, edge.TargetPortId);
            if (output != null && input != null)
            {
                graph.Links.Add(new MaterialGraphLink(NodeIdOf(source.Id), output, NodeIdOf(target.Id), input));
            }
        }

        foreach (var comment in document.Comments)
        {
            graph.Comments.Add(new MaterialGraphComment(
                _commentIds.TryGetValue(comment.Id, out var id) ? id : comment.Id.ToString("N"),
                string.IsNullOrWhiteSpace(comment.Text) ? comment.Title ?? string.Empty : comment.Text,
                new Vector2(comment.Bounds.X, comment.Bounds.Y),
                new Vector2(comment.Bounds.Width, comment.Bounds.Height)));
        }

        return graph;
    }

    public string NodeIdOf(Guid nodeId) => _nodeIds.TryGetValue(nodeId, out var id) ? id : nodeId.ToString("N");

    /// <summary>The stable name of a port of a node of the view, or null: the view only knows its label.</summary>
    public static string PortName(GraphNodeModel node, Guid portId)
    {
        if (node == null || !MaterialGraphNodeDescription.TryGet(node.NodeType, out var description))
        {
            return null;
        }

        foreach (var port in node.Ports)
        {
            if (port.Id != portId)
            {
                continue;
            }

            foreach (var candidate in port.Direction == GraphPortDirection.Input ? description.Inputs : description.Outputs)
            {
                if (candidate.Label == port.Name)
                {
                    return candidate.Name;
                }
            }
        }

        return null;
    }

    public static string Encode(MaterialValue value)
        => value == null ? null : $"{value.Type}:{MaterialValueJsonWriter.Save(value.Type, value).ToString(Formatting.None)}";

    // Only reads what Encode wrote.
    public static MaterialValue Decode(string text)
    {
        int separator = text?.IndexOf(':') ?? -1;
        return separator > 0 && Enum.TryParse<MaterialPropertyType>(text[..separator], out var type)
            ? MaterialValueJsonSerializer.Load(type, JsonHelper.ParseToken(text[(separator + 1)..]))
            : null;
    }

    public static string Number(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    public static GraphValueType ValueTypeOf(MaterialGraphValueType type)
        => type switch
        {
            MaterialGraphValueType.Float => GraphValueType.Float,
            MaterialGraphValueType.Vector2 => GraphValueType.Vector2,
            MaterialGraphValueType.Vector3 => GraphValueType.Vector3,
            MaterialGraphValueType.Vector4 => GraphValueType.Vector4,
            MaterialGraphValueType.Color => GraphValueType.Color,
            _ => GraphValueType.Wildcard,
        };

    private static string CategoryOf(string type)
        => type switch
        {
            MaterialGraphNodeTypes.Uv or MaterialGraphNodeTypes.Time or MaterialGraphNodeTypes.VertexColor
                or MaterialGraphNodeTypes.WorldPosition or MaterialGraphNodeTypes.Fresnel => "Inputs",
            MaterialGraphNodeTypes.Number or MaterialGraphNodeTypes.Color or MaterialGraphNodeTypes.Texture => "Settings",
            MaterialGraphNodeTypes.Panner or MaterialGraphNodeTypes.Noise => "Patterns",
            MaterialGraphNodeTypes.Split or MaterialGraphNodeTypes.Combine => "Channels",
            _ => "Math",
        };

    private static IEnumerable<GraphPortDefinition> PortsOf(MaterialGraphNodeDescription description)
    {
        foreach (var input in description.Inputs)
        {
            yield return new GraphPortDefinition(input.Label, GraphPortDirection.Input, ValueTypeOf(input.Type));
        }

        foreach (var output in description.Outputs)
        {
            yield return new GraphPortDefinition(output.Label, GraphPortDirection.Output, ValueTypeOf(output.Type), GraphPortCardinality.Multiple);
        }
    }

    private GraphNodeModel CreateNode(MaterialGraphNode node, MaterialGraph graph)
    {
        var id = ToGuid(node.Id);
        _nodeIds[id] = node.Id;
        bool known = MaterialGraphNodeDescription.TryGet(node.Type, out var description);
        GraphNodeModel model = new(id, node.Type, node.Name ?? (known ? description.Label : node.Type), node.Position);
        if (known)
        {
            foreach (var port in PortsOf(description))
            {
                model.Ports.Add(new GraphPortModel(id, Guid.NewGuid(), port.Name, port.Direction, port.ValueType, port.Cardinality, port.IsRequired));
            }
        }

        Write(model, KeyProperty, node.Key);
        Write(model, NameProperty, node.Name);
        Write(model, DefaultProperty, Encode(node.Default));
        Write(model, MinProperty, node.Min is { } min ? Number(min) : null);
        Write(model, MaxProperty, node.Max is { } max ? Number(max) : null);
        Write(model, EmptyTextureProperty, node.EmptyTexture?.ToString());
        Write(model, FilterProperty, node.Filter?.ToString());
        Write(model, WrapProperty, node.Wrap?.ToString());
        foreach (var (port, value) in node.Inputs)
        {
            Write(model, InputPropertyPrefix + port, Encode(value));
        }

        if (node.Type == MaterialGraphNodeTypes.Surface)
        {
            Write(model, SurfaceProperty, graph.Surface.ToString());
            Write(model, TwoSidedProperty, graph.TwoSided ? "true" : "false");
            model.EditorMetadata[MGGraphView.PermanentNodeMetadataKey] = "true";
        }

        return model;
    }

    private static GraphPortModel FindPort(GraphNodeModel node, string name, GraphPortDirection direction)
    {
        foreach (var port in node.Ports)
        {
            if (port.Direction == direction && PortName(node, port.Id) == name)
            {
                return port;
            }
        }

        return null;
    }

    private static Guid ToGuid(string id)
        => Guid.TryParseExact(id, "N", out var guid) ? guid : new Guid(MD5.HashData(Encoding.UTF8.GetBytes(id)));

    private static string Read(GraphNodeModel node, string key) => node.Properties.GetValueOrDefault(key);

    private static void Write(GraphNodeModel node, string key, string value)
    {
        if (value != null)
        {
            node.Properties[key] = value;
        }
    }

    private static float? ReadNumber(GraphNodeModel node, string key)
        => float.TryParse(Read(node, key), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static TEnum? ReadEnum<TEnum>(GraphNodeModel node, string key) where TEnum : struct, Enum
        => Enum.TryParse<TEnum>(Read(node, key), out var value) ? value : null;
}
