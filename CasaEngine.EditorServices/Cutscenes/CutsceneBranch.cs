using System.Globalization;
using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>What an action is as a branch: a direct child of a <c>RandomChoice</c>, picked by its weight (ADR-0544).</summary>
public static class CutsceneBranch
{
    /// <summary>True when the action is a direct child of a RandomChoice of the tree, with that RandomChoice and its index in it.</summary>
    public static bool TryGetChoice(CutsceneActionData? root, CutsceneActionData action, out RandomChoiceCutsceneActionData choice, out int index)
    {
        ArgumentNullException.ThrowIfNull(action);

        index = -1;
        choice = null!;
        if (root == null || !CutsceneActionTree.TryFindParent(root, action, out var parent, out int found) || parent is not RandomChoiceCutsceneActionData randomChoice)
        {
            return false;
        }

        choice = randomChoice;
        index = found;
        return true;
    }

    /// <summary>How often the branch is picked, as "25 %": its weight over the sum of the weights of the choice.</summary>
    public static string DescribeShare(RandomChoiceCutsceneActionData choice, int index)
    {
        ArgumentNullException.ThrowIfNull(choice);

        double percent = CutsceneRandomDraws.GetShare(choice.Actions, index) * 100d;
        return percent.ToString("0.#", CultureInfo.InvariantCulture) + " %";
    }
}
