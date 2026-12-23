using CasaEngine.Framework.Scene.Entities;

namespace CasaEngine.Framework.Effects;

/// <summary>
/// The descent of the <c>child_path</c> of an effect target (ADR-0361): one child per segment, by exact name, below the entity the
/// target names. Shared by the runtime of the effects and by the editor, which offers the joints of the same child (ADR-0381).
/// </summary>
internal static class EffectChildPath
{
    /// <summary>
    /// Walks <paramref name="childPath"/> down from <paramref name="root"/>. Fails, naming <paramref name="reference"/> and the
    /// path, when the path is invalid, or when a segment matches no child or more than one. It does not check that the child is
    /// in a world: the caller does.
    /// </summary>
    internal static bool TryResolve(Entity root, string reference, string childPath, out Entity target, out string failure)
    {
        target = root;
        if (!VisualEffectValidator.IsValidChildPath(childPath))
        {
            failure = $"entity '{reference}', child_path '{childPath}': invalid path.";
            target = null;
            return false;
        }

        string[] segments = childPath.Split('/');
        for (int index = 0; index < segments.Length; index++)
        {
            Entity found = null;
            IReadOnlyList<Entity> children = target.ChildList;
            for (int childIndex = 0; childIndex < children.Count; childIndex++)
            {
                Entity child = children[childIndex];
                if (!string.Equals(child.Name, segments[index], StringComparison.Ordinal))
                {
                    continue;
                }

                if (found != null)
                {
                    failure = $"entity '{reference}', child_path '{childPath}': segment '{segments[index]}' is ambiguous.";
                    target = null;
                    return false;
                }

                found = child;
            }

            if (found == null)
            {
                failure = $"entity '{reference}', child_path '{childPath}': segment '{segments[index]}' was not found.";
                target = null;
                return false;
            }

            target = found;
        }

        failure = null;
        return true;
    }
}
