using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.ScreenFeedback;

/// <summary>
/// State of the screen feedback pass: a full-screen effect supplied by the game, drawn at the end of the rendering of
/// the target view, that reads the image of the view and its own previous output (ADR-0288). The only GPU type it
/// knows is the <see cref="Effect"/> it receives.
/// </summary>
/// <remarks>
/// <para>
/// Contract: <see cref="Start"/> turns the pass on, <see cref="Step"/> asks to apply the effect once at the next
/// render of the target view (two calls in one tour count as one), <see cref="Stop"/> gives the live image back at the
/// next tour. Between two steps the last output is shown as it is. The game sets the parameters of its own effect on
/// the <see cref="Effect"/>; the engine only sets the standard inputs the effect declares.
/// </para>
/// <para>
/// The pass runs only on the target view, and only when that view can take it (colour clear, drawn into the back
/// buffer, non-empty rectangle). On another view it does nothing; on a target view that cannot take it, it does nothing
/// and one warning is logged per <see cref="Start"/>.
/// </para>
/// <para>
/// With <see cref="ScreenFeedbackScope.Window"/> in the options, a target view drawn into its own target and shown by a
/// <see cref="VirtualResolutionPresenter"/> gets the effect over the whole window, bands included (ADR-0294). On any
/// other view the scope is ignored and the pass works as in <see cref="ScreenFeedbackScope.View"/>.
/// </para>
/// </remarks>
public sealed class ScreenFeedbackService
{
    private Effect _effect;
    private ScreenFeedbackOptions _options = ScreenFeedbackOptions.Default;
    private bool _stepPending;
    private bool _hasOutput;
    private int _outputWidth;
    private int _outputHeight;
    private bool _ineligibleWarned;
    private long _startCount;

    /// <summary>True between <see cref="Start"/> and <see cref="Stop"/>.</summary>
    public bool IsActive => _effect != null;

    /// <summary>The effect of the game, or null when the pass is not active.</summary>
    public Effect Effect => _effect;

    /// <summary>The options of the current start.</summary>
    public ScreenFeedbackOptions Options => _options;

    /// <summary>
    /// The scope of the effect in progress, kept from <see cref="Start"/> to <see cref="Stop"/>
    /// (<see cref="ScreenFeedbackScope.View"/> when the pass is not active).
    /// </summary>
    public ScreenFeedbackScope Scope => _options.Scope;

    /// <summary>Number of starts; monotone.</summary>
    public long StartCount => _startCount;

    /// <summary>
    /// Turns the pass on with the effect of the game. A start while active starts again from an empty history.
    /// </summary>
    /// <param name="effect">The effect, an asset of the project. Not null.</param>
    /// <param name="options">The options; null for <see cref="ScreenFeedbackOptions.Default"/>.</param>
    public void Start(Effect effect, ScreenFeedbackOptions options = null)
    {
        ArgumentNullException.ThrowIfNull(effect);

        ResetState();
        _effect = effect;
        _options = options ?? ScreenFeedbackOptions.Default;
        _startCount++;
    }

    /// <summary>Asks to apply the effect once, at the next render of the target view. Does nothing when not active.</summary>
    public void Step()
    {
        if (_effect != null)
        {
            _stepPending = true;
        }
    }

    /// <summary>Turns the pass off and forgets everything; the live image of the view is shown at the next tour.</summary>
    public void Stop()
    {
        ResetState();
        _effect = null;
        _options = ScreenFeedbackOptions.Default;
    }

    /// <summary>A step was asked and not applied yet.</summary>
    internal bool StepPending => _stepPending;

    /// <summary>A last output exists.</summary>
    internal bool HasOutput => _hasOutput;

    /// <summary>
    /// Decides what the pass does for a view in this tour and records it: an applied step is consumed and its output
    /// becomes the last one; a last output of another size is dropped.
    /// </summary>
    internal ScreenFeedbackDecision Decide(bool isTargetView, bool eligible, bool retainThisFrame, int width, int height)
    {
        var outputMatchesView = _hasOutput && _outputWidth == width && _outputHeight == height;
        var decision = ScreenFeedbackPlanner.Decide(new ScreenFeedbackInputs(
            IsActive, isTargetView, eligible, retainThisFrame, _stepPending, outputMatchesView, _ineligibleWarned));

        if (decision.WarnIneligible)
        {
            _ineligibleWarned = true;
        }

        switch (decision.Action)
        {
            case ScreenFeedbackAction.Apply:
                _stepPending = false;
                _hasOutput = true;
                _outputWidth = width;
                _outputHeight = height;
                break;

            case ScreenFeedbackAction.None when IsActive && isTargetView && eligible:
                // The target view changed size and no step applies: the last output no longer exists.
                _hasOutput = false;
                break;
        }

        return decision;
    }

    private void ResetState()
    {
        _stepPending = false;
        _hasOutput = false;
        _outputWidth = 0;
        _outputHeight = 0;
        _ineligibleWarned = false;
    }
}
