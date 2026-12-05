namespace CasaEngine.Framework.Rendering.ScreenFeedback;

/// <summary>What the screen feedback pass does for one view in one tour (ADR-0284).</summary>
internal enum ScreenFeedbackAction
{
    /// <summary>Nothing: the pass is inactive, the view is not the target view or not eligible, or no output exists yet. The live image is shown.</summary>
    None,

    /// <summary>Draw the effect of the game into the other history target, then swap.</summary>
    Apply,

    /// <summary>Do not draw the effect again: the last output is shown as it is.</summary>
    ShowLast,
}
