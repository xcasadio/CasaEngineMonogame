using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Dialogue.Presentation;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.Yarn;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// The line a <c>ShowDialogue</c> action shows (ADR-0569), found the same way by a play and by the editor.
/// </summary>
internal static class CutsceneDialogueLines
{
    /// <summary>The catalogue type of a <c>.dialogue</c> file.</summary>
    public const string AssetType = "dialogue";

    /// <summary>
    /// The dialogue asset of that id or name, or null. Only the dialogue assets are looked at: an asset of another type may have
    /// the same name.
    /// </summary>
    public static AssetInfo FindAsset(string nameOrId)
    {
        if (string.IsNullOrWhiteSpace(nameOrId))
        {
            return null;
        }

        AssetInfo named = Guid.TryParse(nameOrId, out Guid id) ? AssetCatalog.Get(id) : AssetCatalog.Find(nameOrId);
        if (named == null || IsDialogue(named))
        {
            return named;
        }

        foreach (AssetInfo info in AssetCatalog.AssetInfos)
        {
            if (IsDialogue(info) && string.Equals(info.Name, nameOrId, StringComparison.Ordinal))
            {
                return info;
            }
        }

        return null;
    }

    private static bool IsDialogue(AssetInfo info) => string.Equals(info.AssetType, AssetType, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Gives the line of <paramref name="action"/>, parsed. False, with a reason that reads after "ShowDialogue: ", when the dialogue
    /// asset or its line does not exist, or when the markup of the line is invalid.
    /// </summary>
    /// <param name="findDialogue">Gives the dialogue asset of that name or id, or null. Not called for a direct text.</param>
    public static bool TryGetLine(
        ShowDialogueCutsceneActionData action, Func<string, DialogueAsset> findDialogue, out DialogueLine line, out string failure)
    {
        line = null;
        if (!string.IsNullOrWhiteSpace(action.Text))
        {
            return TryParse(action.Text, out line, out failure);
        }

        if (string.IsNullOrWhiteSpace(action.Dialogue) || string.IsNullOrWhiteSpace(action.Line))
        {
            failure = "it has no line to show.";
            return false;
        }

        if (findDialogue(action.Dialogue) is not { } dialogue)
        {
            failure = $"dialogue '{action.Dialogue}' was not found.";
            return false;
        }

        if (!dialogue.TryGetLineText(action.Line, out string text) || text == null)
        {
            failure = $"dialogue '{action.Dialogue}' has no line '{action.Line}'.";
            return false;
        }

        return TryParse(text, out line, out failure);
    }

    /// <summary>Parses a line and checks its markup: the tags themselves, then the values of <c>speed</c>, <c>pause</c>, <c>space</c>
    /// and <c>value</c>.</summary>
    public static bool TryParse(string text, out DialogueLine line, out string failure)
    {
        if (!YarnLineTextParser.TryParse(text, "en", out line, out string markupError))
        {
            failure = $"the markup of the line '{text}' is invalid: {markupError}";
            return false;
        }

        if (!DialogueRevealSchedule.TryValidate(line.Text, line.Attributes, out string valueError))
        {
            failure = valueError;
            return false;
        }

        failure = null;
        return true;
    }
}
