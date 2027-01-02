using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Materials;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>
/// Reads and writes a <c>.materialgraph</c> file. The order of what is written does not depend on the order in memory, so the
/// same graph always gives the same bytes, with <c>\n</c> line ends. Every refusal names the file and the field.
/// </summary>
public static class MaterialGraphJsonSerializer
{
    private static readonly string[] RootKeys =
        ["version", "shader_asset_id", "definition_asset_id", "surface", "two_sided", "nodes", "links", "comments"];

    private static readonly string[] NodeKeys =
        ["id", "type", "position", "inputs", "key", "name", "default", "min", "max", "empty_texture", "filter", "wrap"];

    private static readonly string[] LinkKeys = ["from", "output", "to", "input"];

    private static readonly string[] CommentKeys = ["id", "text", "position", "size"];

    public static MaterialGraph Load(string json, string fileName)
    {
        ArgumentNullException.ThrowIfNull(json);

        JObject root;
        try
        {
            root = JsonHelper.ParseObject(json);
        }
        catch (JsonException exception)
        {
            throw Refuse(fileName, "(the whole file)", exception.Message);
        }

        var graph = new MaterialGraph();
        var version = root["version"] as JValue;
        if (version is not { Value: long number } || number < 1)
        {
            throw Refuse(fileName, "version", "a whole number, 1 or more, is expected.");
        }

        if (number > MaterialGraph.CurrentVersion)
        {
            graph.ReadOnlyReason =
                $"Material graph '{fileName}' has version {number}: this engine writes version {MaterialGraph.CurrentVersion}. It is shown, not saved.";
        }

        // A newer file is only shown: what this engine cannot read of it is left out, and its version is what is reported.
        bool newer = number > MaterialGraph.CurrentVersion;
        if (!newer)
        {
            OnlyKeys(root, "", fileName, RootKeys);
        }

        Tolerate(newer, () => graph.ShaderAssetId = OptionalId(root, "shader_asset_id", fileName));
        Tolerate(newer, () => graph.DefinitionAssetId = OptionalId(root, "definition_asset_id", fileName));
        Tolerate(newer, () => graph.Surface = root["surface"] is null
            ? MaterialSurfaceMode.Opaque
            : Named<MaterialSurfaceMode>(root, "surface", fileName, "surface"));
        Tolerate(newer, () =>
        {
            if (root["two_sided"] is { } twoSided)
            {
                graph.TwoSided = twoSided.Type == JTokenType.Boolean
                    ? twoSided.Value<bool>()
                    : throw Refuse(fileName, "two_sided", "true or false is expected.");
            }
        });

        Tolerate(newer, () => LoadNodes(graph, root, fileName, newer));
        Tolerate(newer, () => LoadLinks(graph, root, fileName, newer));
        Tolerate(newer, () => LoadComments(graph, root, fileName, newer));
        return graph;
    }

    public static string Save(MaterialGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (graph.ReadOnlyReason != null)
        {
            throw new InvalidOperationException(graph.ReadOnlyReason);
        }

        var root = new JObject { ["version"] = MaterialGraph.CurrentVersion };
        if (graph.ShaderAssetId != Guid.Empty)
        {
            root["shader_asset_id"] = graph.ShaderAssetId.ToString();
        }

        if (graph.DefinitionAssetId != Guid.Empty)
        {
            root["definition_asset_id"] = graph.DefinitionAssetId.ToString();
        }

        root["surface"] = graph.Surface.ToString();
        root["two_sided"] = graph.TwoSided;
        root["nodes"] = new JArray(graph.Nodes.OrderBy(node => node.Id, StringComparer.Ordinal).Select(SaveNode));
        root["links"] = new JArray(graph.Links
            .OrderBy(link => link.To, StringComparer.Ordinal)
            .ThenBy(link => link.Input, StringComparer.Ordinal)
            .Select(link => new JObject
            {
                ["from"] = link.From,
                ["output"] = link.Output,
                ["to"] = link.To,
                ["input"] = link.Input,
            }));
        root["comments"] = new JArray(graph.Comments
            .OrderBy(comment => comment.Id, StringComparer.Ordinal)
            .Select(comment => new JObject
            {
                ["id"] = comment.Id,
                ["text"] = comment.Text,
                ["position"] = SavePoint(comment.Position),
                ["size"] = SavePoint(comment.Size),
            }));

        return root.ToString(Formatting.Indented).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
    }

    private static JObject SaveNode(MaterialGraphNode node)
    {
        var json = new JObject
        {
            ["id"] = node.Id,
            ["type"] = node.Type,
            ["position"] = SavePoint(node.Position),
        };

        if (node.Key != null)
        {
            json["key"] = node.Key;
        }

        if (node.Name != null)
        {
            json["name"] = node.Name;
        }

        if (node.Default != null)
        {
            json["default"] = MaterialValueJsonWriter.Save(node.Default.Type, node.Default);
        }

        if (node.Min is { } min)
        {
            json["min"] = min;
        }

        if (node.Max is { } max)
        {
            json["max"] = max;
        }

        if (node.EmptyTexture is { } emptyTexture)
        {
            json["empty_texture"] = emptyTexture.ToString();
        }

        if (node.Filter is { } filter)
        {
            json["filter"] = filter.ToString();
        }

        if (node.Wrap is { } wrap)
        {
            json["wrap"] = wrap.ToString();
        }

        if (node.Inputs.Count > 0)
        {
            var inputs = new JObject();
            foreach (var (port, value) in node.Inputs)
            {
                inputs[port] = MaterialValueJsonWriter.Save(value.Type, value);
            }

            json["inputs"] = inputs;
        }

        return json;
    }

    private static JArray SavePoint(Vector2 point) => [point.X, point.Y];

    private static void LoadNodes(MaterialGraph graph, JObject root, string fileName, bool newer)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (node, path) in Objects(root, "nodes", fileName))
        {
            Tolerate(newer, () => LoadNode(graph, ids, node, fileName, path, newer));
        }

        if (graph.Nodes.Count(node => node.Type == MaterialGraphNodeTypes.Surface) != 1)
        {
            throw Refuse(fileName, "nodes", "exactly one 'surface' node is expected.");
        }
    }

    private static void LoadNode(MaterialGraph graph, HashSet<string> ids, JObject node, string fileName, string path, bool newer)
    {
        var id = Text(node, "id", fileName, $"{path}.id");
        if (!ids.Add(id))
        {
            throw Refuse(fileName, $"{path}.id", $"the id '{id}' is used twice.");
        }

        var type = Text(node, "type", fileName, $"{path}.type");
        var known = MaterialGraphNodeTypes.All.Contains(type, StringComparer.Ordinal);
        if (!known)
        {
            graph.ReadOnlyReason ??= $"Material graph '{fileName}': node '{id}' has the type '{type}', which this engine does not know. It is shown, not saved.";
        }

        var result = new MaterialGraphNode(id, type)
        {
            Position = Point(node, "position", fileName, $"{path}.position"),
            Key = OptionalText(node, "key", fileName, $"{path}.key"),
            Name = OptionalText(node, "name", fileName, $"{path}.name"),
            Min = OptionalNumber(node, "min", fileName, $"{path}.min"),
            Max = OptionalNumber(node, "max", fileName, $"{path}.max"),
            EmptyTexture = node["empty_texture"] is null
                ? null
                : Named<ProjectMaterialEmptyTexture>(node, "empty_texture", fileName, $"{path}.empty_texture"),
            Filter = node["filter"] is null ? null : Named<MaterialGraphTextureFilter>(node, "filter", fileName, $"{path}.filter"),
            Wrap = node["wrap"] is null ? null : Named<MaterialGraphTextureWrap>(node, "wrap", fileName, $"{path}.wrap"),
        };

        // A node this engine does not know is only shown: its values are not read.
        if (known)
        {
            if (!newer)
            {
                OnlyKeys(node, path, fileName, NodeKeys);
            }

            Tolerate(newer, () => LoadValues(result, node, fileName, path));
        }

        graph.Nodes.Add(result);
    }

    private static void LoadValues(MaterialGraphNode result, JObject node, string fileName, string path)
    {
        if (node["default"] is { } defaultToken)
        {
            var type = result.Type switch
            {
                MaterialGraphNodeTypes.Number => MaterialPropertyType.Float,
                MaterialGraphNodeTypes.Color => MaterialPropertyType.Color,
                MaterialGraphNodeTypes.Texture => MaterialPropertyType.Texture,
                _ => throw Refuse(fileName, $"{path}.default", "only a number, color or texture node has a default."),
            };
            result.Default = Value(type, defaultToken, fileName, $"{path}.default");
        }

        if (node["inputs"] is not { } inputsToken)
        {
            return;
        }

        if (inputsToken is not JObject inputs)
        {
            throw Refuse(fileName, $"{path}.inputs", "an object is expected.");
        }

        foreach (var property in inputs.Properties())
        {
            var valuePath = $"{path}.inputs.{property.Name}";
            result.Inputs[property.Name] = Value(ShapeOf(property.Value, fileName, valuePath), property.Value, fileName, valuePath);
        }
    }

    // A value typed on an input has no declared type: its shape says it.
    private static MaterialPropertyType ShapeOf(JToken token, string fileName, string path)
        => token switch
        {
            JValue { Type: JTokenType.Integer or JTokenType.Float } => MaterialPropertyType.Float,
            JObject value when value.ContainsKey("r") => MaterialPropertyType.Color,
            JObject { Count: 2 } => MaterialPropertyType.Vector2,
            JObject { Count: 3 } => MaterialPropertyType.Vector3,
            JObject { Count: 4 } => MaterialPropertyType.Vector4,
            _ => throw Refuse(fileName, path, "a number, a vector or a colour is expected."),
        };

    private static MaterialValue Value(MaterialPropertyType type, JToken token, string fileName, string path)
    {
        // NaN, Infinity and numbers too large for a float are not values of a shader.
        foreach (var number in token is JContainer container ? container.Descendants().OfType<JValue>() : [(JValue)token])
        {
            if (number.Type is JTokenType.Integer or JTokenType.Float)
            {
                Finite(number, fileName, path);
            }
        }

        return MaterialValueJsonSerializer.TryLoad(type, token, out var value, out var reason)
            ? value
            : throw Refuse(fileName, path, $"{reason}.");
    }

    private static void Tolerate(bool newer, Action read)
    {
        try
        {
            read();
        }
        catch (InvalidDataException) when (newer)
        {
        }
    }

    private static void OnlyKeys(JObject node, string path, string fileName, string[] keys)
    {
        foreach (var property in node.Properties())
        {
            if (!keys.Contains(property.Name, StringComparer.Ordinal))
            {
                var field = path.Length == 0 ? property.Name : $"{path}.{property.Name}";
                throw Refuse(fileName, field, "this key is unknown, and saving the graph would lose it.");
            }
        }
    }

    private static void LoadLinks(MaterialGraph graph, JObject root, string fileName, bool newer)
    {
        var ids = graph.Nodes.Select(node => node.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var (link, path) in Objects(root, "links", fileName))
        {
            Tolerate(newer, () => LoadLink(graph, ids, link, fileName, path, newer));
        }
    }

    private static void LoadLink(MaterialGraph graph, HashSet<string> ids, JObject link, string fileName, string path, bool newer)
    {
        if (!newer)
        {
            OnlyKeys(link, path, fileName, LinkKeys);
        }

        var from = Text(link, "from", fileName, $"{path}.from");
        var to = Text(link, "to", fileName, $"{path}.to");
        if (!ids.Contains(from))
        {
            throw Refuse(fileName, $"{path}.from", $"there is no node '{from}'.");
        }

        if (!ids.Contains(to))
        {
            throw Refuse(fileName, $"{path}.to", $"there is no node '{to}'.");
        }

        graph.Links.Add(new MaterialGraphLink(
            from,
            Text(link, "output", fileName, $"{path}.output"),
            to,
            Text(link, "input", fileName, $"{path}.input")));
    }

    private static void LoadComments(MaterialGraph graph, JObject root, string fileName, bool newer)
    {
        foreach (var (comment, path) in Objects(root, "comments", fileName))
        {
            if (!newer)
            {
                OnlyKeys(comment, path, fileName, CommentKeys);
            }

            Tolerate(newer, () => graph.Comments.Add(new MaterialGraphComment(
                Text(comment, "id", fileName, $"{path}.id"),
                comment["text"]?.Type == JTokenType.String
                    ? comment["text"].Value<string>()
                    : throw Refuse(fileName, $"{path}.text", "a text is expected."),
                Point(comment, "position", fileName, $"{path}.position"),
                Point(comment, "size", fileName, $"{path}.size"))));
        }
    }

    private static IEnumerable<(JObject Node, string Path)> Objects(JObject root, string field, string fileName)
    {
        if (root[field] is not { } token)
        {
            yield break;
        }

        if (token is not JArray array)
        {
            throw Refuse(fileName, field, "a list is expected.");
        }

        for (int i = 0; i < array.Count; i++)
        {
            yield return array[i] is JObject node
                ? (node, $"{field}[{i}]")
                : throw Refuse(fileName, $"{field}[{i}]", "an object is expected.");
        }
    }

    private static Guid OptionalId(JObject node, string field, string fileName)
    {
        if (node[field] is not { } token)
        {
            return Guid.Empty;
        }

        return token.Type == JTokenType.String && Guid.TryParse(token.Value<string>(), out var id)
            ? id
            : throw Refuse(fileName, field, "an asset id is expected.");
    }

    private static string Text(JObject node, string field, string fileName, string path)
        => OptionalText(node, field, fileName, path) ?? throw Refuse(fileName, path, "the field is missing.");

    private static string OptionalText(JObject node, string field, string fileName, string path)
    {
        if (node[field] is not { } token)
        {
            return null;
        }

        var text = token.Type == JTokenType.String ? token.Value<string>() : null;
        return string.IsNullOrWhiteSpace(text) ? throw Refuse(fileName, path, "a text is expected.") : text;
    }

    private static float? OptionalNumber(JObject node, string field, string fileName, string path)
    {
        if (node[field] is not { } token)
        {
            return null;
        }

        return Finite(token, fileName, path);
    }

    private static float Finite(JToken token, string fileName, string path)
    {
        // An integer too large for a long is a BigInteger, which does not convert.
        var value = token is JValue { Value: long or double } number ? Convert.ToSingle(number.Value) : float.NaN;
        return float.IsFinite(value) ? value : throw Refuse(fileName, path, "a number is expected.");
    }

    private static Vector2 Point(JObject node, string field, string fileName, string path)
        => node[field] is JArray { Count: 2 } array
            ? new Vector2(Finite(array[0], fileName, path), Finite(array[1], fileName, path))
            : throw Refuse(fileName, path, "two numbers are expected.");

    private static TEnum Named<TEnum>(JObject node, string field, string fileName, string path) where TEnum : struct, Enum
    {
        var text = Text(node, field, fileName, path);
        foreach (var value in Enum.GetValues<TEnum>())
        {
            if (string.Equals(value.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        throw Refuse(fileName, path, $"'{text}' is unknown. Allowed values: {string.Join(", ", Enum.GetNames<TEnum>())}.");
    }

    private static InvalidDataException Refuse(string fileName, string field, string reason)
        => new($"Material graph '{fileName}', field '{field}': {reason}");
}
