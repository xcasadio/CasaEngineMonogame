using System.Text.RegularExpressions;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>Something wrong or worth knowing about a graph, on a node and, when known, on one of its ports.</summary>
/// <param name="Blocks">No preview and no generation; the graph can still be saved.</param>
public sealed record MaterialGraphProblem(string NodeId, string Port, string Message, bool Blocks);

/// <summary>
/// Checks a graph without compiling it (ADR-0659) and resolves the type of each node: the translator and the editor read the
/// same result.
/// </summary>
public sealed partial class MaterialGraphValidation
{
    public const int WarnedTextures = 6;
    public const int MaxTextures = 16;
    public const int WarnedParameters = 16;

    private readonly Dictionary<string, MaterialGraphNode> _nodes = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Node, string Port), MaterialGraphLink> _inputs = [];
    private readonly Dictionary<string, MaterialGraphValueType> _generic = new(StringComparer.Ordinal);
    private readonly List<MaterialGraphProblem> _problems = [];
    private readonly List<MaterialGraphNode> _ordered = [];

    private MaterialGraphValidation()
    {
    }

    public IReadOnlyList<MaterialGraphProblem> Problems => _problems;

    public bool CanGenerate => _problems.All(problem => !problem.Blocks);

    /// <summary>The nodes that reach the surface, each after the nodes that feed it; ties go by id. The surface is last.</summary>
    public IReadOnlyList<MaterialGraphNode> Reached => _ordered;

    /// <summary>The link that feeds <paramref name="port"/> of <paramref name="node"/>, or null.</summary>
    public MaterialGraphLink LinkInto(string node, string port) => _inputs.GetValueOrDefault((node, port));

    /// <summary>The type of a port of a node of the graph, a generic one resolved.</summary>
    public MaterialGraphValueType TypeOf(string node, MaterialGraphPort port)
        => port.Type == MaterialGraphValueType.Generic ? _generic.GetValueOrDefault(node, MaterialGraphValueType.Float) : port.Type;

    public static MaterialGraphValueType TypeOf(MaterialValue value)
        => value.Type switch
        {
            MaterialPropertyType.Vector2 => MaterialGraphValueType.Vector2,
            MaterialPropertyType.Vector3 => MaterialGraphValueType.Vector3,
            MaterialPropertyType.Vector4 => MaterialGraphValueType.Vector4,
            MaterialPropertyType.Color => MaterialGraphValueType.Color,
            _ => MaterialGraphValueType.Float,
        };

    public static MaterialGraphValidation Validate(MaterialGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);

        var result = new MaterialGraphValidation();
        foreach (var node in graph.Nodes)
        {
            result._nodes[node.Id] = node;
            if (!MaterialGraphNodeDescription.TryGet(node.Type, out var description))
            {
                result.Error(node.Id, null, $"The node type '{node.Type}' is not known.");
                continue;
            }

            foreach (var port in node.Inputs.Keys.Where(port => description.FindInput(port) == null))
            {
                result.Error(node.Id, port, $"A '{description.Label}' node has no input '{port}'.");
            }
        }

        result.CheckLinks(graph);
        var order = result.Order();
        result.ResolveTypes(order);
        result.CheckParameters(graph);
        result.Reach(order);
        result.CheckLimits(graph);
        return result;
    }

    private void CheckLinks(MaterialGraph graph)
    {
        foreach (var link in graph.Links.OrderBy(link => link.To, StringComparer.Ordinal).ThenBy(link => link.Input, StringComparer.Ordinal))
        {
            if (!_nodes.TryGetValue(link.From, out var from) || !_nodes.TryGetValue(link.To, out var to)
                || !MaterialGraphNodeDescription.TryGet(from.Type, out var source)
                || !MaterialGraphNodeDescription.TryGet(to.Type, out var target))
            {
                Error(link.To, link.Input, "A link names a node that is not there or not known.");
            }
            else if (source.FindOutput(link.Output) == null)
            {
                Error(link.From, link.Output, $"A '{source.Label}' node has no output '{link.Output}'.");
            }
            else if (target.FindInput(link.Input) == null)
            {
                Error(link.To, link.Input, $"A '{target.Label}' node has no input '{link.Input}'.");
            }
            else if (!_inputs.TryAdd((link.To, link.Input), link))
            {
                Error(link.To, link.Input, $"The input '{link.Input}' has two links.");
            }
        }
    }

    // Each node after the nodes that feed it, the smallest id first: the order does not depend on the order of the file.
    private List<MaterialGraphNode> Order()
    {
        var waiting = _nodes.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        foreach (var link in _inputs.Values)
        {
            waiting[link.To]++;
        }

        var ready = new SortedSet<string>(waiting.Where(pair => pair.Value == 0).Select(pair => pair.Key), StringComparer.Ordinal);
        var order = new List<MaterialGraphNode>(_nodes.Count);
        while (ready.Count > 0)
        {
            var id = ready.Min;
            ready.Remove(id);
            order.Add(_nodes[id]);
            foreach (var link in _inputs.Values)
            {
                if (link.From == id && --waiting[link.To] == 0)
                {
                    ready.Add(link.To);
                }
            }
        }

        foreach (var id in waiting.Where(pair => pair.Value > 0).Select(pair => pair.Key).Order(StringComparer.Ordinal))
        {
            Error(id, null, "The links of this node go round in a loop.");
        }

        return order;
    }

    private void ResolveTypes(List<MaterialGraphNode> order)
    {
        foreach (var node in order)
        {
            if (!MaterialGraphNodeDescription.TryGet(node.Type, out var description))
            {
                continue;
            }

            foreach (var port in description.Inputs)
            {
                MaterialGraphValueType? fed = null;
                if (_inputs.TryGetValue((node.Id, port.Name), out var link))
                {
                    var source = _nodes[link.From];
                    MaterialGraphNodeDescription.TryGet(source.Type, out var sourceDescription);
                    fed = TypeOf(source.Id, sourceDescription.FindOutput(link.Output));
                }
                else if (node.Inputs.TryGetValue(port.Name, out var typed))
                {
                    fed = TypeOf(typed);
                }

                if (fed is not { } type)
                {
                    continue;
                }

                if (port.Type != MaterialGraphValueType.Generic)
                {
                    if (!MaterialGraphNodeDescription.CanConnect(type, port.Type))
                    {
                        Error(node.Id, port.Name, $"A {type} cannot feed '{port.Label}', which takes a {port.Type}.");
                    }
                }
                else if (type != MaterialGraphValueType.Float)
                {
                    if (!_generic.TryAdd(node.Id, type) && _generic[node.Id] != type)
                    {
                        Error(node.Id, port.Name, $"A {type} cannot be mixed with a {_generic[node.Id]}.");
                    }
                }
            }
        }
    }

    private void CheckParameters(MaterialGraph graph)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in graph.Nodes.OrderBy(node => node.Id, StringComparer.Ordinal))
        {
            if (!MaterialGraphNodeTypes.IsParameter(node.Type))
            {
                if (node.Key != null || node.Default != null)
                {
                    Error(node.Id, null, "Only a number, color or texture node is a setting.");
                }

                continue;
            }

            // The key goes into the name of the effect parameter: nothing else of the graph is copied into the code.
            if (node.Key == null || !KeyPattern().IsMatch(node.Key))
            {
                Error(node.Id, null, "The key of a setting is a letter then letters, digits or '_', 64 at most.");
            }
            else if (!keys.Add(node.Key))
            {
                Error(node.Id, null, $"The key '{node.Key}' is used twice.");
            }

            if (node.Type != MaterialGraphNodeTypes.Number && (node.Min != null || node.Max != null))
            {
                Error(node.Id, null, "Only a number has bounds.");
            }

            if (node.Min > node.Max)
            {
                Error(node.Id, null, "The minimum is above the maximum.");
            }
            else if (node.Default != null && node.Default.TryGetFloat(out var number) && (number < node.Min || number > node.Max))
            {
                Error(node.Id, null, "The default is outside the bounds.");
            }

            if (node.Type != MaterialGraphNodeTypes.Texture && (node.EmptyTexture != null || node.Filter != null || node.Wrap != null))
            {
                Error(node.Id, null, "Only a texture has an empty image and a sampling.");
            }
        }
    }

    private void Reach(List<MaterialGraphNode> order)
    {
        var surface = order.FirstOrDefault(node => node.Type == MaterialGraphNodeTypes.Surface);
        if (surface == null)
        {
            return;
        }

        var reached = new HashSet<string>(StringComparer.Ordinal) { surface.Id };
        for (int i = order.Count - 1; i >= 0; i--)
        {
            if (!reached.Contains(order[i].Id))
            {
                continue;
            }

            foreach (var link in _inputs.Values)
            {
                if (link.To == order[i].Id)
                {
                    reached.Add(link.From);
                }
            }
        }

        _ordered.AddRange(order.Where(node => reached.Contains(node.Id) && node != surface));
        _ordered.Add(surface);
    }

    private void CheckLimits(MaterialGraph graph)
    {
        var surface = _ordered.LastOrDefault();
        if (surface == null)
        {
            return;
        }

        var textures = _ordered.Count(node => node.Type == MaterialGraphNodeTypes.Texture);
        if (textures > MaxTextures)
        {
            Error(surface.Id, null, $"The graph uses {textures} textures; {MaxTextures} at most can be drawn.");
        }
        else if (textures > WarnedTextures)
        {
            Warn(surface.Id, null, $"The graph uses {textures} textures; above {WarnedTextures}, its cost is high.");
        }

        var parameters = _ordered.Count(node => MaterialGraphNodeTypes.IsParameter(node.Type));
        if (parameters > WarnedParameters)
        {
            Warn(surface.Id, null, $"The graph has {parameters} settings, more than {WarnedParameters}.");
        }

        if (_inputs.ContainsKey((surface.Id, "opacity_mask")))
        {
            Warn(surface.Id, "opacity_mask",
                "The shadow stays solid where the mask cuts the surface; 'cast_shadows' set to false in a material removes it.");
        }
    }

    private void Error(string node, string port, string message) => _problems.Add(new MaterialGraphProblem(node, port, message, true));

    private void Warn(string node, string port, string message) => _problems.Add(new MaterialGraphProblem(node, port, message, false));

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]{0,63}\\z")]
    private static partial Regex KeyPattern();
}
