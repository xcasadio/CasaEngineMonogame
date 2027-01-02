using System;
using System.Globalization;
using CasaEngine.EditorServices.MaterialGraphs;
using CasaEngine.Framework.Materials;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using MGUI.Core.UI.Graph;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

// The gestures of the graph by the ids and the names of its file, for a caller without a mouse (design D15). Each one is
// the gesture of the view, so it is one entry of the history. A refused one changes nothing and gives its reason.
internal sealed partial class MaterialGraphPanel
{
    /// <summary>A place for a node whose place nobody chose: under all the others, so that none covers another.</summary>
    public Vector2 PositionBelowTheNodes()
    {
        float bottom = 0;
        foreach (var node in _document.Nodes)
        {
            bottom = Math.Max(bottom, node.Position.Y + NodeSpacing);
        }

        return new Vector2(0, bottom);
    }

    // Taller than the tallest node a palette creates.
    private const float NodeSpacing = 192;

    public bool TryAddNode(string type, Vector2 position, out string nodeId, out string error)
    {
        nodeId = null;
        if (!Editable(out error))
        {
            return false;
        }

        GraphNodeDefinition definition = null;
        foreach (var candidate in View.NodePalette.Definitions)
        {
            if (candidate.NodeType == type)
            {
                definition = candidate;
            }
        }

        if (definition == null)
        {
            error = $"'{type}' is not a node type that can be added.";
            return false;
        }

        var node = View.CreateNodeFromDefinition(definition, position);
        if (node == null)
        {
            error = "The node was not added.";
            return false;
        }

        nodeId = ToGraphId(node.Id);
        return true;
    }

    public bool TryRemoveNode(string nodeId, out string error)
    {
        if (!Editable(out error) || !TryFindNode(nodeId, out var node, out error))
        {
            return false;
        }

        View.SelectNode(node.Id);
        if (!View.DeleteSelection())
        {
            error = "The surface node cannot be deleted.";
            return false;
        }

        return true;
    }

    public bool TryConnect(string from, string output, string to, string input, out string error)
    {
        if (!Editable(out error)
            || !TryFindPort(from, output, GraphPortDirection.Output, out var source, out error)
            || !TryFindPort(to, input, GraphPortDirection.Input, out var target, out error))
        {
            return false;
        }

        if (!View.ConnectionController.TryCreateConnection(source.Id, target.Id))
        {
            error = "This wire is refused: the graph could not generate it (types that do not match, a loop, or the same wire).";
            return false;
        }

        return true;
    }

    public bool TryDisconnect(string to, string input, out string error)
    {
        if (!Editable(out error) || !TryFindPort(to, input, GraphPortDirection.Input, out var target, out error))
        {
            return false;
        }

        foreach (var edge in _document.Edges)
        {
            if (edge.TargetPortId == target.Id)
            {
                return Commands.Execute(_document, new DisconnectPortsCommand(edge.Id));
            }
        }

        error = $"No wire feeds '{input}' of '{to}'.";
        return false;
    }

    /// <summary>Sets a value of a node, written as in the file. A null value removes a bound or a value typed on an input.</summary>
    public bool TrySetValue(string nodeId, string property, JToken value, out string error)
    {
        if (!Editable(out error) || !TryFindNode(nodeId, out var node, out error))
        {
            return false;
        }

        if (!TryEncode(node, property, value ?? JValue.CreateNull(), out string key, out string encoded, out error))
        {
            return false;
        }

        if (node.Properties.TryGetValue(key, out var current) ? current == encoded : encoded == null)
        {
            return true;
        }

        IGraphCommand command = key == MaterialGraphDocumentMapper.NameProperty
            ? new MaterialGraphInspector.RenameCommand(node.Id, encoded)
            : new SetNodePropertyCommand(node.Id, key, encoded);
        if (!Commands.Execute(_document, command))
        {
            error = "The value was not set.";
            return false;
        }

        return true;
    }

    private bool TryEncode(GraphNodeModel node, string property, JToken value, out string key, out string encoded, out string error)
    {
        key = property;
        encoded = null;
        error = $"'{property}' is not a value of a '{node.NodeType}' node.";
        bool isSetting = MaterialGraphNodeTypes.IsParameter(node.NodeType);
        bool isRemoval = value.Type == JTokenType.Null;
        if (property.StartsWith(MaterialGraphDocumentMapper.InputPropertyPrefix, StringComparison.Ordinal))
        {
            return TryEncodeInput(node, property, value, out encoded, out error);
        }

        switch (property)
        {
            case MaterialGraphDocumentMapper.NameProperty when isSetting:
                encoded = value.Type == JTokenType.String ? value.Value<string>().Trim() : null;
                error = string.IsNullOrEmpty(encoded) || encoded.Length > Remote.EditorRemoteValidation.MaxPropertyTextLength
                    ? "A name is a text that is not empty." : null;
                return error == null;
            case MaterialGraphDocumentMapper.DefaultProperty when node.NodeType is MaterialGraphNodeTypes.Number or MaterialGraphNodeTypes.Color:
                var type = node.NodeType == MaterialGraphNodeTypes.Number ? MaterialPropertyType.Float : MaterialPropertyType.Color;
                if (!TryReadValue(type, value, out var read, out error))
                {
                    return false;
                }

                encoded = MaterialGraphDocumentMapper.Encode(read);
                return true;
            case MaterialGraphDocumentMapper.MinProperty or MaterialGraphDocumentMapper.MaxProperty
                when node.NodeType == MaterialGraphNodeTypes.Number:
                if (isRemoval)
                {
                    error = null;
                    return true;
                }

                if (!TryReadValue(MaterialPropertyType.Float, value, out var bound, out error))
                {
                    return false;
                }

                bound.TryGetFloat(out float number);
                encoded = MaterialGraphDocumentMapper.Number(number);
                return true;
            case MaterialGraphDocumentMapper.EmptyTextureProperty when node.NodeType == MaterialGraphNodeTypes.Texture:
                return TryEncodeName<ProjectMaterialEmptyTexture>(value, out encoded, out error);
            case MaterialGraphDocumentMapper.FilterProperty when node.NodeType == MaterialGraphNodeTypes.Texture:
                return TryEncodeName<MaterialGraphTextureFilter>(value, out encoded, out error);
            case MaterialGraphDocumentMapper.WrapProperty when node.NodeType == MaterialGraphNodeTypes.Texture:
                return TryEncodeName<MaterialGraphTextureWrap>(value, out encoded, out error);
            case MaterialGraphDocumentMapper.SurfaceProperty when node.NodeType == MaterialGraphNodeTypes.Surface:
                return TryEncodeName<MaterialSurfaceMode>(value, out encoded, out error);
            case MaterialGraphDocumentMapper.TwoSidedProperty when node.NodeType == MaterialGraphNodeTypes.Surface:
                if (value.Type != JTokenType.Boolean)
                {
                    error = "'two_sided' is true or false.";
                    return false;
                }

                encoded = value.Value<bool>() ? "true" : "false";
                error = null;
                return true;
            default:
                return false;
        }
    }

    // A value typed on an input that no wire feeds.
    private bool TryEncodeInput(GraphNodeModel node, string property, JToken value, out string encoded, out string error)
    {
        encoded = null;
        string name = property[MaterialGraphDocumentMapper.InputPropertyPrefix.Length..];
        MaterialGraphPort input = MaterialGraphNodeDescription.TryGet(node.NodeType, out var description) ? description.FindInput(name) : null;
        if (input == null || input.DefaultsToUv || input.Default == null)
        {
            error = $"'{node.NodeType}' has no input '{name}' that takes a typed value.";
            return false;
        }

        if (!TryFindPort(ToGraphId(node.Id), name, GraphPortDirection.Input, out var port, out error))
        {
            return false;
        }

        foreach (var edge in _document.Edges)
        {
            if (edge.TargetPortId == port.Id)
            {
                error = $"A wire feeds '{name}': disconnect it first.";
                return false;
            }
        }

        error = null;
        if (value.Type == JTokenType.Null)
        {
            return true;
        }

        if (!TryReadValue(input.Default.Type, value, out var read, out error))
        {
            return false;
        }

        encoded = MaterialGraphDocumentMapper.Encode(read);
        return true;
    }

    private static bool TryReadValue(MaterialPropertyType type, JToken token, out MaterialValue value, out string error)
    {
        if (!MaterialGraphValueParser.TryParse(type, token, out value, out error))
        {
            return false;
        }

        bool finite = true;
        if (value.TryGetFloat(out float number))
        {
            finite = float.IsFinite(number);
        }
        else if (value.TryGetVector2(out var vector))
        {
            finite = float.IsFinite(vector.X) && float.IsFinite(vector.Y);
        }

        error = finite ? null : "Expected finite numbers.";
        return finite;
    }

    private static bool TryEncodeName<TEnum>(JToken value, out string encoded, out string error) where TEnum : struct, Enum
    {
        foreach (var candidate in Enum.GetNames<TEnum>())
        {
            if (value.Type == JTokenType.String && string.Equals(candidate, value.Value<string>(), StringComparison.OrdinalIgnoreCase))
            {
                encoded = candidate;
                error = null;
                return true;
            }
        }

        encoded = null;
        error = string.Create(CultureInfo.InvariantCulture, $"Allowed values: {string.Join(", ", Enum.GetNames<TEnum>())}.");
        return false;
    }

    private bool Editable(out string error)
    {
        error = _readOnlyReason;
        return error == null;
    }

    private bool TryFindNode(string nodeId, out GraphNodeModel node, out string error)
    {
        foreach (var candidate in _document.Nodes)
        {
            if (ToGraphId(candidate.Id) == nodeId)
            {
                node = candidate;
                error = null;
                return true;
            }
        }

        node = null;
        error = $"The graph has no node '{nodeId}'.";
        return false;
    }

    // Null as the name of an output is the only one the node has.
    private bool TryFindPort(string nodeId, string name, GraphPortDirection direction, out GraphPortModel port, out string error)
    {
        port = null;
        if (!TryFindNode(nodeId, out var node, out error))
        {
            return false;
        }

        int count = 0;
        foreach (var candidate in node.Ports)
        {
            if (candidate.Direction == direction && (name == null || MaterialGraphDocumentMapper.PortName(node, candidate.Id) == name))
            {
                port = candidate;
                count++;
            }
        }

        if (count == 1)
        {
            return true;
        }

        error = name == null
            ? $"'{nodeId}' has {count} outputs: name one."
            : $"'{nodeId}' has no {(direction == GraphPortDirection.Input ? "input" : "output")} '{name}'.";
        return false;
    }
}
