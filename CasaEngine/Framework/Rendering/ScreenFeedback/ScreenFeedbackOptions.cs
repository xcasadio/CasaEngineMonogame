namespace CasaEngine.Framework.Rendering.ScreenFeedback;

/// <summary>
/// Settings given to <see cref="ScreenFeedbackService.Start"/> (ADR-0284).
/// </summary>
/// <remarks>
/// The pass has no setting of its own yet: the parameters of the effect are set by the game on the
/// <c>Effect</c> itself. The type exists so a setting can be added later without changing the signature of
/// <see cref="ScreenFeedbackService.Start"/>.
/// </remarks>
public sealed class ScreenFeedbackOptions
{
    /// <summary>The options used when <c>Start</c> receives none.</summary>
    public static ScreenFeedbackOptions Default { get; } = new();
}
