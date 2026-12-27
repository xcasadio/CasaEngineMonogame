using System.ComponentModel;
using System.Reflection;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.EditorServices;

/// <summary>
/// Which components of an entity the editor writes to its file. Saving and every editor operation that adds a component ask
/// here, so that nothing is added where the file would lose it.
/// </summary>
public static class EditorSavedComponents
{
    /// <summary>
    /// False for a component hidden from the editor (<c>[Browsable(false)]</c>) and for a Sub Mesh that a Static Model builds
    /// from its model: it is built again, with its subtree, every time the model is.
    /// </summary>
    public static bool IsSaved(EntityComponent component)
    {
        return component is not StaticModelSubMeshComponent { IsGeneratedFromModel: true }
            && component.GetType().GetCustomAttribute<BrowsableAttribute>()?.Browsable != false;
    }

    /// <summary>
    /// True when a component added under <paramref name="parent"/> would not be saved, because <paramref name="parent"/> or one
    /// of its ancestors is not.
    /// </summary>
    /// <param name="savedParent">
    /// The component to add it under instead: the closest one above every unsaved component of the chain. Null when there is none.
    /// </param>
    /// <param name="reason">What to tell the user; null when the answer is false.</param>
    public static bool IsRefusedParent(SceneComponent parent, out SceneComponent savedParent, out string reason)
    {
        SceneComponent unsaved = null;
        for (var current = parent; current != null; current = current.Parent)
        {
            if (!IsSaved(current))
            {
                unsaved = current;
            }
        }

        savedParent = unsaved?.Parent;
        reason = unsaved == null
            ? null
            : savedParent == null
                ? $"'{parent.Name}' is not saved: a component added under it would be lost."
                : $"'{parent.Name}' is built by {Describe(savedParent)} and is not saved: a component added under it would be lost.";
        return unsaved != null;
    }

    /// <summary>How a message names <paramref name="component"/>.</summary>
    public static string Describe(SceneComponent component)
    {
        return component is StaticModelComponent ? $"the Static Model '{component.Name}'" : $"'{component.Name}'";
    }
}
