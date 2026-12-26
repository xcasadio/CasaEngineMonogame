using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Tells the <c>Wait</c> actions that delay an action from those that hold an end (ADR-0542). A <c>Wait</c> is before an
/// action when, in the same list of a <c>Sequence</c>, an <c>At</c> or a <c>Repeat</c>, an element other than a
/// <c>Wait</c> comes after it; a direct child of a <c>Parallel</c> never is. It reads the tree and changes nothing.
/// </summary>
public static class CutsceneWaitPlacement
{
    /// <summary>The number of <c>Wait</c> of the tree that are before an action.</summary>
    public static int CountBeforeAction(CutsceneActionData root)
    {
        ArgumentNullException.ThrowIfNull(root);

        var children = CutsceneActionCatalog.GetChildren(root);
        var holdsDelays = root is SequenceCutsceneActionData or AtCutsceneActionData or RepeatCutsceneActionData;
        var followedByAnAction = false;
        var count = 0;
        for (var index = children.Count - 1; index >= 0; index--)
        {
            var child = children[index];
            if (child is WaitCutsceneActionData)
            {
                count += holdsDelays && followedByAnAction ? 1 : 0;
            }
            else
            {
                followedByAnAction = true;
                count += CountBeforeAction(child);
            }
        }

        return count;
    }

    /// <summary>True when <paramref name="wait"/> is a <c>Wait</c> of the tree that is before an action.</summary>
    public static bool IsBeforeAction(CutsceneActionData root, CutsceneActionData wait)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(wait);

        return wait is WaitCutsceneActionData
               && CutsceneActionTree.TryFindParent(root, wait, out var parent, out var index)
               && HasActionFrom(parent, index + 1);
    }

    /// <summary>
    /// True when an element of the list of <paramref name="container"/>, from <paramref name="index"/> on, is not a
    /// <c>Wait</c>, the list being one where a <c>Wait</c> delays what follows it: never for a <c>Parallel</c>.
    /// </summary>
    public static bool HasActionFrom(CutsceneActionData container, int index)
    {
        ArgumentNullException.ThrowIfNull(container);

        if (container is not (SequenceCutsceneActionData or AtCutsceneActionData or RepeatCutsceneActionData))
        {
            return false;
        }

        var children = CutsceneActionCatalog.GetChildren(container);
        for (var next = Math.Max(0, index); next < children.Count; next++)
        {
            if (children[next] is not WaitCutsceneActionData)
            {
                return true;
            }
        }

        return false;
    }
}
