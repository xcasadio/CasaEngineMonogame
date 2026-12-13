using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The container and the index of every action of a tree, found by a single walk of the tree. It answers what
/// <see cref="CutsceneActionTree.TryFindParent"/> answers without walking the tree again, so a caller that asks for many
/// actions of the same tree pays once. It describes the tree as it was when built: a change of the tree needs a new index.
/// Actions are compared by reference; an action found twice keeps the first place, in the order of
/// <see cref="CutsceneActionTree.TryFindParent"/>.
/// </summary>
public sealed class CutsceneActionParentIndex
{
    private readonly Dictionary<CutsceneActionData, (CutsceneActionData Parent, int Index)> _parents = new(ReferenceEqualityComparer.Instance);

    public CutsceneActionParentIndex(CutsceneActionData root)
    {
        ArgumentNullException.ThrowIfNull(root);

        Root = root;
        AddChildren(root);
    }

    /// <summary>The root of the indexed tree.</summary>
    public CutsceneActionData Root { get; }

    /// <summary>Same answer as <see cref="CutsceneActionTree.TryFindParent"/> on <see cref="Root"/>.</summary>
    public bool TryGetParent(CutsceneActionData action, out CutsceneActionData parent, out int index)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (_parents.TryGetValue(action, out var place))
        {
            parent = place.Parent;
            index = place.Index;
            return true;
        }

        parent = Root;
        index = -1;
        return false;
    }

    private void AddChildren(CutsceneActionData container)
    {
        var children = CutsceneLoadFidelity.GetChildren(container);
        if (children == null)
        {
            return;
        }

        for (int index = 0; index < children.Count; index++)
        {
            var child = children[index];
            _parents.TryAdd(child, (container, index));
            AddChildren(child);
        }
    }
}
