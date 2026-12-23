using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>The signal names the <c>WaitSignal</c> actions of a cutscene wait for (ADR-0344), for the preview's signal buttons.</summary>
public static class CutsceneSignalNames
{
    /// <summary>
    /// Fills <paramref name="names"/> with the distinct non-blank names of the <c>WaitSignal</c> actions under
    /// <paramref name="root"/>, in the order of the tree, compared ordinally. The list is cleared first.
    /// </summary>
    public static void Collect(CutsceneActionData? root, List<string> names)
    {
        ArgumentNullException.ThrowIfNull(names);

        names.Clear();
        if (root != null)
        {
            CollectFrom(root, names);
        }
    }

    private static void CollectFrom(CutsceneActionData action, List<string> names)
    {
        if (action is WaitSignalCutsceneActionData { Name: { } name } && !string.IsNullOrWhiteSpace(name) && !names.Contains(name, StringComparer.Ordinal))
        {
            names.Add(name);
        }

        var children = CutsceneActionCatalog.GetChildren(action);
        for (int index = 0; index < children.Count; index++)
        {
            if (children[index] != null)
            {
                CollectFrom(children[index], names);
            }
        }
    }
}
