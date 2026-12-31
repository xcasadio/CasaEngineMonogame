using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Dialogue.Presentation;
using CasaEngine.Framework.Dialogue.Runtime;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// How long a <c>ShowDialogue</c> that waits for the player lasts on the timeline and in the preview (ADR-0569): the time its line
/// takes to be typed, plus <see cref="ReadSeconds"/> to read it.
/// </summary>
/// <param name="FindDialogue">The dialogue asset of a name or id, or null.</param>
/// <param name="DefaultCharactersPerSecond">The speed of an action that gives none: that of the default options of the world.</param>
public sealed record CutsceneDialogueTiming(Func<string, DialogueAsset?> FindDialogue, float DefaultCharactersPerSecond = 0f)
{
    /// <summary>The time left to read a line once it is typed, in seconds.</summary>
    public const double ReadSeconds = 1.0;

    /// <summary>No dialogue asset is known, and a line without a speed is shown at once.</summary>
    public static CutsceneDialogueTiming None { get; } = new(static _ => null);

    /// <summary>The length of the bar in seconds, or null when the action has no valid line.</summary>
    public double? GetBarSeconds(ShowDialogueCutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);

        float speed = action.CharactersPerSecond ?? DefaultCharactersPerSecond;
        if (!CutsceneDialogueLines.TryGetLine(action, FindDialogue, out DialogueLine line, out _) || !float.IsFinite(speed))
        {
            return null;
        }

        var schedule = new DialogueRevealSchedule();
        schedule.Reset(line.Text, line.Attributes, speed);
        return schedule.DurationSeconds + ReadSeconds;
    }
}
