#nullable enable

namespace CasaEngine.Editor.Controls.Cutscenes;

/// <summary>What a key of the cutscene timeline asked the document to do (ADR-0280, P12 and P14).</summary>
internal enum CutsceneTimelineKeyAction
{
    PlayPause,
    GoToStart,
    GoToEnd,
    StepForward,
    StepBack,
    NudgeForward,
    NudgeBack,
}

/// <summary>
/// The last request made from the keyboard while the timeline has the focus: its kind, the time it aims at when it has one,
/// and whether the document accepted it (with the reason when it did not).
/// </summary>
internal sealed record CutsceneTimelineKeyRequest(CutsceneTimelineKeyAction Action, double? TargetSeconds, bool Accepted, string? Refusal);
