using System.Globalization;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>The unit a declared duration is written in.</summary>
public enum CutsceneDurationUnit
{
    /// <summary>A number of seconds, written as a <see cref="float"/>.</summary>
    Seconds,

    /// <summary>A number of frames of 1/60 s, written as a whole number.</summary>
    Frames,
}

/// <summary>
/// The declared duration of a cutscene action (ADR-0280): which property of which action type holds it and in which unit,
/// and the undoable command that resizes it from the timeline. Only the twelve types that declare a duration have one:
/// Wait, WaitFrames, FadeScreen, FadeScreenFrames, FadeMusic, TintSprite, PlayMusic, StopMusic and, in seconds, the entity
/// gestures FaceEntity, MoveRelative, MoveBy and RestoreTransform (ADR-0303). PlayClip has none: its bar is the length of
/// the clip, or the measured duration of the play.
/// </summary>
public static class CutsceneActionDuration
{
    /// <summary>The timeline aligns a duration on this many frames per second.</summary>
    public const double FramesPerSecond = CutsceneTimelineProjection.FramesPerSecond;

    /// <summary>
    /// The property that holds the declared duration of an action and its unit, or false when the action has no declared
    /// duration (any other type, including the measured ones, and an unknown action).
    /// </summary>
    public static bool TryGetProperty(CutsceneActionData action, out CutsceneActionProperty property, out CutsceneDurationUnit unit)
    {
        ArgumentNullException.ThrowIfNull(action);

        string? key;
        switch (action.Type)
        {
            case CutsceneActionTypes.Wait:
            case CutsceneActionTypes.FaceEntity:
            case CutsceneActionTypes.MoveRelative:
            case CutsceneActionTypes.MoveBy:
            case CutsceneActionTypes.RestoreTransform:
                key = "seconds";
                unit = CutsceneDurationUnit.Seconds;
                break;

            case CutsceneActionTypes.FadeScreen:
            case CutsceneActionTypes.FadeMusic:
                key = "duration_seconds";
                unit = CutsceneDurationUnit.Seconds;
                break;

            case CutsceneActionTypes.TintSprite:
                key = "duration";
                unit = CutsceneDurationUnit.Seconds;
                break;

            case CutsceneActionTypes.PlayMusic:
                key = "fade_in_seconds";
                unit = CutsceneDurationUnit.Seconds;
                break;

            case CutsceneActionTypes.StopMusic:
                key = "fade_out_seconds";
                unit = CutsceneDurationUnit.Seconds;
                break;

            case CutsceneActionTypes.WaitFrames:
            case CutsceneActionTypes.FadeScreenFrames:
                key = "frames";
                unit = CutsceneDurationUnit.Frames;
                break;

            default:
                key = null;
                unit = CutsceneDurationUnit.Seconds;
                break;
        }

        var found = key == null ? null : CutsceneActionPropertyEditor.FindProperty(action, key);
        if (found == null)
        {
            property = null!;
            return false;
        }

        property = found;
        return true;
    }

    /// <summary>True when the action has a declared duration (<see cref="TryGetProperty"/>).</summary>
    public static bool HasDeclaredDuration(CutsceneActionData action) => TryGetProperty(action, out _, out _);

    /// <summary>
    /// The number of frames a requested duration is aligned on: the nearest whole number of 1/60 s, at least one. The
    /// request must be a finite number.
    /// </summary>
    public static int AlignToFrames(double seconds)
    {
        double frames = Math.Round(seconds * FramesPerSecond, MidpointRounding.AwayFromZero);
        if (!(frames >= 1))
        {
            return 1;
        }

        return frames >= int.MaxValue ? int.MaxValue : (int)frames;
    }

    /// <summary>The duration in seconds that <see cref="AlignToFrames"/> gives.</summary>
    public static double AlignSeconds(double seconds) => AlignToFrames(seconds) / FramesPerSecond;

    /// <summary>
    /// The reason an action cannot be resized to a duration, or null when it can. Refused: an action that is not in the
    /// cutscene, an action without a declared duration, a duration that is not a finite number, and a duration that is
    /// already the one of the action once aligned. A negative or null request is not refused: it is aligned to one frame.
    /// </summary>
    public static string? GetResizeRefusal(CutsceneEditSession session, CutsceneActionData action, double seconds)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(action);

        var root = session.Asset.RootAction;
        if (root == null || !CutsceneActionTree.Contains(root, action))
        {
            return "The action is not in the cutscene.";
        }

        if (!TryGetProperty(action, out var property, out var unit))
        {
            return "This action has no declared duration: only a Wait, a fade, a tint or a timed entity gesture can be resized.";
        }

        if (!double.IsFinite(seconds))
        {
            return "The duration must be a number of seconds.";
        }

        return AlignedValue(seconds, unit).Equals(property.GetValue(action)) ? "The action already has this duration." : null;
    }

    /// <summary>
    /// Creates the command that resizes an action, as one history entry: it writes the declared duration, aligned on 1/60 s
    /// and at least one frame, in seconds or in frames according to the type. Returns null, with the reason, when the
    /// resize is refused (<see cref="GetResizeRefusal"/>).
    /// </summary>
    public static IEditorCommand? TryCreateResize(CutsceneEditSession session, CutsceneActionData action, double seconds, out string error)
    {
        error = GetResizeRefusal(session, action, seconds) ?? string.Empty;
        if (error.Length > 0)
        {
            return null;
        }

        TryGetProperty(action, out var property, out var unit);
        string description = $"Resize {action.Type} to {AlignSeconds(seconds).ToString("0.###", CultureInfo.InvariantCulture)} s";
        return new EditorCompositeCommand(description, new SetCutsceneActionPropertyCommand(session, action, property, AlignedValue(seconds, unit)));
    }

    // The boxed value the property takes: a float of seconds, or an int of frames.
    private static object AlignedValue(double seconds, CutsceneDurationUnit unit)
        => unit == CutsceneDurationUnit.Frames ? (object)AlignToFrames(seconds) : (float)AlignSeconds(seconds);
}
