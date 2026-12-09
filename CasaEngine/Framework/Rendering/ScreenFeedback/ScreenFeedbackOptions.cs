namespace CasaEngine.Framework.Rendering.ScreenFeedback;

/// <summary>
/// Settings given to <see cref="ScreenFeedbackService.Start"/> (ADR-0288).
/// </summary>
/// <remarks>
/// The parameters of the effect are set by the game on the <c>Effect</c> itself. The only setting of the pass is its
/// <see cref="Scope"/> (ADR-0294); the type lets a setting be added without changing the signature of
/// <see cref="ScreenFeedbackService.Start"/>.
/// </remarks>
public sealed class ScreenFeedbackOptions
{
    /// <summary>The options used when <c>Start</c> receives none.</summary>
    public static ScreenFeedbackOptions Default { get; } = new();

    /// <summary>
    /// The image the pass reads and rewrites. <see cref="ScreenFeedbackScope.View"/> by default; with
    /// <see cref="ScreenFeedbackScope.Window"/>, a view shown by a <see cref="VirtualResolutionPresenter"/> gets the effect
    /// over the whole window, bands included, for as long as the pass is active (ADR-0294).
    /// </summary>
    public ScreenFeedbackScope Scope { get; init; } = ScreenFeedbackScope.View;
}
