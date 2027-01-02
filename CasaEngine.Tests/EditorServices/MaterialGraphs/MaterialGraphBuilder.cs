using CasaEngine.EditorServices.MaterialGraphs;

namespace CasaEngine.Tests.EditorServices.MaterialGraphs;

/// <summary>A graph written in a few lines: nodes by id, wires as "from.port" to "to.port".</summary>
internal sealed class MaterialGraphBuilder
{
    public MaterialGraphBuilder() => Graph.Nodes.Add(new MaterialGraphNode("out", MaterialGraphNodeTypes.Surface));

    public MaterialGraph Graph { get; } = new();

    public MaterialGraphNode Node(string id, string type)
    {
        var node = new MaterialGraphNode(id, type);
        if (MaterialGraphNodeTypes.IsParameter(type))
        {
            node.Key = id;
        }

        Graph.Nodes.Add(node);
        return node;
    }

    public MaterialGraphBuilder Link(string from, string to)
    {
        var source = from.Split('.');
        var target = to.Split('.');
        Graph.Links.Add(new MaterialGraphLink(source[0], source[1], target[0], target[1]));
        return this;
    }
}
