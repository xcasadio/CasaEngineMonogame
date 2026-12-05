namespace CasaEngine.Framework.Rendering.ScreenFeedback;

/// <summary>Inputs of <see cref="ScreenFeedbackPlanner.Decide"/> for one view in one tour (ADR-0284).</summary>
/// <param name="Active">The game started the pass and did not stop it.</param>
/// <param name="IsTargetView">The view is the one the pass targets.</param>
/// <param name="Eligible">The view can take the pass (<see cref="FrozenFrames.FrameCapturePlan.ScreenFeedbackEligible"/>).</param>
/// <param name="RetainThisFrame">The view is drawn into the retained target of the frozen frame.</param>
/// <param name="StepPending">The game asked for a step since the last one applied.</param>
/// <param name="OutputMatchesView">A last output exists and has the size of the view.</param>
/// <param name="IneligibleWarned">The warning about an ineligible view was already given since the last start.</param>
internal readonly record struct ScreenFeedbackInputs(
    bool Active,
    bool IsTargetView,
    bool Eligible,
    bool RetainThisFrame,
    bool StepPending,
    bool OutputMatchesView,
    bool IneligibleWarned);
