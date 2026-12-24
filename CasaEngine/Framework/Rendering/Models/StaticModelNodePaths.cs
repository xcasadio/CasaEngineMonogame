namespace CasaEngine.Framework.Rendering.Models;

/// <summary>
/// The paths that name the nodes of a static model in its morph clips (ADR-0410): the names from the root down, joined by
/// <c>/</c>. A path an earlier node already has, depth first, takes <c>#2</c>, <c>#3</c>… at its end, so every node has its own.
/// </summary>
public static class StaticModelNodePaths
{
    /// <summary>Every node below <paramref name="root"/>, itself included, with its path, depth first.</summary>
    public static IReadOnlyList<(string Path, StaticModelNode Node)> Build(StaticModelNode root)
    {
        var paths = new List<(string, StaticModelNode)>();
        if (root != null)
        {
            Add(root, root.Name ?? string.Empty, paths, new HashSet<string>(StringComparer.Ordinal));
        }

        return paths;
    }

    private static void Add(StaticModelNode node, string path, List<(string, StaticModelNode)> paths, HashSet<string> taken)
    {
        string unique = path;
        for (int number = 2; !taken.Add(unique); number++)
        {
            unique = path + "#" + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        paths.Add((unique, node));
        foreach (StaticModelNode child in node.Children)
        {
            Add(child, unique + "/" + child.Name, paths, taken);
        }
    }
}
