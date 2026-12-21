namespace CasaEngine.Framework.Rendering.ScreenFeedback;

/// <summary>Decision of <see cref="ScreenFeedbackPlanner.Decide"/> for one view in one tour (ADR-0288).</summary>
/// <param name="Action">What the pass does.</param>
/// <param name="HistoryValid">The history holds the output of the previous step at the size of the view; false at the first step and after a size change.</param>
/// <param name="CopyOutputToRetainedTarget">The output is copied back into the retained target (the retention of the frozen frame is on) rather than the scene target.</param>
/// <param name="WarnIneligible">The pass is active on the target view but the view cannot take it: warn (once per start).</param>
internal readonly record struct ScreenFeedbackDecision(
    ScreenFeedbackAction Action,
    bool HistoryValid,
    bool CopyOutputToRetainedTarget,
    bool WarnIneligible);
