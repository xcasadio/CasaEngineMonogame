using System.Globalization;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>The unit a declared duration is written in: seconds only since ADR-0392.</summary>
public enum CutsceneDurationUnit
{
    /// <summary>A number of seconds, written as a <see cref="float"/>.</summary>
    Seconds,
}

/// <summary>
/// The declared duration of a cutscene action (ADR-0280): which property of which action type holds it and in which unit,
/// and the undoable command that resizes it from the timeline. Every declared duration is in seconds (ADR-0392). Only the sixteen
/// types that declare a duration have one: Wait, FadeScreen, FadeMusic, TintSprite, ScrollLayer (ADR-0612), PlayMusic, StopMusic, StopSound (ADR-0419), the entity gestures
/// FaceEntity, MoveRelative, MoveBy and RestoreTransform (ADR-0303), FadeEntity (ADR-0346), TintGroup (ADR-0436), CameraShake (ADR-0417) and
/// SetParticleParameter (ADR-0657) and FollowPath (ADR-0401), whose optional <c>seconds</c> cannot be less than the time of its last point. PlayClip has none: its bar is the length of
/// the clip, or the measured duration of the play; resizing the bar of a PlayClip that does not loop changes its speed (ADR-0314).
/// </summary>
public static class CutsceneActionDuration
{
    /// <summary>The timeline snaps a duration to this many frames per second, a rate of snapping and display only.</summary>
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
            case CutsceneActionTypes.FadeEntity:
            case CutsceneActionTypes.FollowPath:
            case CutsceneActionTypes.TintGroup:
            case CutsceneActionTypes.CameraShake:
                key = "seconds";
                unit = CutsceneDurationUnit.Seconds;
                break;

            case CutsceneActionTypes.FadeScreen:
            case CutsceneActionTypes.FadeMusic:
                key = "duration_seconds";
                unit = CutsceneDurationUnit.Seconds;
                break;

            case CutsceneActionTypes.TintSprite:
            case CutsceneActionTypes.ScrollLayer:
            case CutsceneActionTypes.SetParticleParameter:
                key = "duration";
                unit = CutsceneDurationUnit.Seconds;
                break;

            case CutsceneActionTypes.PlayMusic:
                key = "fade_in_seconds";
                unit = CutsceneDurationUnit.Seconds;
                break;

            case CutsceneActionTypes.StopMusic:
            case CutsceneActionTypes.StopSound:
                key = "fade_out_seconds";
                unit = CutsceneDurationUnit.Seconds;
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
    /// The number of snapping steps of 1/60 s a requested duration is aligned on: the nearest whole number, at least one. The
    /// request must be a finite number. The duration itself is written in seconds (<see cref="AlignSeconds"/>).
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
    /// The duration to write for a bar dragged from <paramref name="drawnSeconds"/> to <paramref name="requestedSeconds"/>. They
    /// are the same thing except for a Wait with a random part (ADR-0544): its bar has the drawn length, so its <c>seconds</c>
    /// change by as much as the bar does, not below 0, and its random part stays.
    /// </summary>
    public static double ConvertResize(CutsceneActionData action, double drawnSeconds, double requestedSeconds)
    {
        ArgumentNullException.ThrowIfNull(action);

        return HasRandomPart(action) && double.IsFinite(drawnSeconds)
            ? Math.Max(0d, ((WaitCutsceneActionData)action).Seconds + (requestedSeconds - drawnSeconds))
            : requestedSeconds;
    }

    // Its random part alone makes it last, so its declared duration may be 0.
    private static bool HasRandomPart(CutsceneActionData action) => action is WaitCutsceneActionData { RandomExtraSeconds: > 0f };

    /// <summary>
    /// The reason an action cannot be resized to a duration, or null when it can. Refused: an action that is not in the
    /// cutscene, an action without a declared duration, a duration that is not a finite number, and a duration that is
    /// already the one of the action once aligned. A negative or null request is not refused: it is aligned to one step of 1/60 s.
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

        if (!TryGetProperty(action, out var property, out _))
        {
            return "This action has no declared duration: only a Wait, a fade, a tint or a timed entity gesture can be resized.";
        }

        if (!double.IsFinite(seconds))
        {
            return "The duration must be a number of seconds.";
        }

        // The points of a FollowPath keep their times: its bar only lengthens or shortens the hold on its last point. Compared as
        // the float the file holds, like the validator does: 0.1 s aligned is a hair under 0.1f, and still reaches the last point.
        if (action is FollowPathCutsceneActionData followPath
            && followPath.Points.Count > 0
            && followPath.Points[followPath.Points.Count - 1]?.Time is { } lastTime
            && (float)AlignSeconds(seconds) < lastTime)
        {
            return $"A FollowPath lasts at least the time of its last point ({lastTime.ToString("0.###", CultureInfo.InvariantCulture)} s): move its last point to shorten the path.";
        }

        return AlignedValue(action, seconds).Equals(property.GetValue(action)) ? "The action already has this duration." : null;
    }

    /// <summary>
    /// Creates the command that resizes an action, as one history entry: it writes the declared duration in seconds, aligned
    /// on 1/60 s and at least 1/60 s. Returns null, with the reason, when the resize is refused (<see cref="GetResizeRefusal"/>).
    /// </summary>
    public static IEditorCommand? TryCreateResize(CutsceneEditSession session, CutsceneActionData action, double seconds, out string error)
    {
        error = GetResizeRefusal(session, action, seconds) ?? string.Empty;
        if (error.Length > 0)
        {
            return null;
        }

        TryGetProperty(action, out var property, out _);
        string description = $"Resize {action.Type} to {((float)AlignedValue(action, seconds)).ToString("0.###", CultureInfo.InvariantCulture)} s";
        return new EditorCompositeCommand(description, new SetCutsceneActionPropertyCommand(session, action, property, AlignedValue(action, seconds)));
    }

    /// <summary>
    /// True when the bar of <paramref name="action"/> has a right edge that changes its speed (ADR-0314, P7): a PlayClip that does
    /// not loop. The answer depends on the type and <c>loop</c> only, never on a time, so that it stays right when only the times of
    /// the timeline are written (ADR-0310).
    /// </summary>
    public static bool ResizesClipSpeed(CutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return action is PlayClipCutsceneActionData { Loop: false };
    }

    /// <summary>
    /// The reason the bar of a PlayClip cannot be resized to <paramref name="seconds"/>, or null when it can (ADR-0314, P7): an action
    /// that is not in the cutscene, a clip that loops, a duration that is not a number, an unknown clip length, a fixed start at or
    /// after the end of the clip, and a speed that is already the one of the action.
    /// </summary>
    /// <param name="clipSeconds">The length of the clip in the preview world, or null when it is not known.</param>
    public static string? GetClipResizeRefusal(CutsceneEditSession session, PlayClipCutsceneActionData action, double seconds, double? clipSeconds)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(action);

        var root = session.Asset.RootAction;
        if (root == null || !CutsceneActionTree.Contains(root, action))
        {
            return "The action is not in the cutscene.";
        }

        if (action.Loop)
        {
            return "A clip that loops has no end: it cannot be resized.";
        }

        if (!double.IsFinite(seconds))
        {
            return "The duration must be a number of seconds.";
        }

        if (clipSeconds is not { } length || !double.IsFinite(length))
        {
            return "The length of the clip is not known: preview the cutscene in a world that has its entity, or that binds its role.";
        }

        double playable = PlayableSeconds(action, length);
        if (!(playable > 0))
        {
            return "The clip starts at or after its end: there is nothing to resize.";
        }

        return ClipSpeed(playable, seconds) == action.Speed ? "The clip already has this duration." : null;
    }

    /// <summary>
    /// Creates the command that resizes the bar of a PlayClip (ADR-0314, P7), as one history entry: the duration is aligned on 1/60 s,
    /// at least one frame, then <c>speed</c> = (clip length − <c>start_seconds</c>) / duration. Returns null, with the reason, when the
    /// resize is refused (<see cref="GetClipResizeRefusal"/>).
    /// </summary>
    public static IEditorCommand? TryCreateClipResize(CutsceneEditSession session, PlayClipCutsceneActionData action, double seconds, double? clipSeconds, out string error)
    {
        error = GetClipResizeRefusal(session, action, seconds, clipSeconds) ?? string.Empty;
        if (error.Length > 0)
        {
            return null;
        }

        var property = CutsceneActionPropertyEditor.FindProperty(action, "speed")!;
        float speed = ClipSpeed(PlayableSeconds(action, clipSeconds!.Value), seconds);
        string description = $"Resize {action.Type} to {AlignSeconds(seconds).ToString("0.###", CultureInfo.InvariantCulture)} s";
        return new EditorCompositeCommand(description, new SetCutsceneActionPropertyCommand(session, action, property, speed));
    }

    // A clip that does not loop plays from its fixed start (ADR-0305), as the projection draws it.
    private static double PlayableSeconds(PlayClipCutsceneActionData action, double clipSeconds)
        => float.IsFinite(action.StartSeconds) && action.StartSeconds > 0f ? clipSeconds - action.StartSeconds : clipSeconds;

    private static float ClipSpeed(double playableSeconds, double seconds)
        => (float)(playableSeconds / AlignSeconds(seconds));

    // The boxed value the property takes: a float of seconds.
    private static object AlignedValue(CutsceneActionData action, double seconds)
        => HasRandomPart(action) && seconds * FramesPerSecond < 0.5 ? 0f : (float)AlignSeconds(seconds);
}
