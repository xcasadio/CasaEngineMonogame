namespace CasaEngine.Framework.Rendering.ScreenFeedback;

/// <summary>
/// Pure per-tour decision of the screen feedback pass, provable without a GPU (ADR-0284).
/// </summary>
internal static class ScreenFeedbackPlanner
{
    internal static ScreenFeedbackDecision Decide(in ScreenFeedbackInputs inputs)
    {
        if (!inputs.Active || !inputs.IsTargetView)
        {
            return default;
        }

        if (!inputs.Eligible)
        {
            return new ScreenFeedbackDecision(ScreenFeedbackAction.None, false, false, !inputs.IneligibleWarned);
        }

        // The history is valid only when the last output exists at the size of the view: the first step, and the
        // first step after a size change, start from the image of the view.
        if (inputs.StepPending)
        {
            return new ScreenFeedbackDecision(ScreenFeedbackAction.Apply, inputs.OutputMatchesView, inputs.RetainThisFrame, false);
        }

        if (inputs.OutputMatchesView)
        {
            return new ScreenFeedbackDecision(ScreenFeedbackAction.ShowLast, true, inputs.RetainThisFrame, false);
        }

        return default;
    }
}
