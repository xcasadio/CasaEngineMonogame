using CasaEngine.Core.Math;
using CasaEngine.Framework.Scene.Interpolation;

namespace CasaEngine.Framework.Scene.RenderGroups;

/// <summary>
/// The hide one source holds on one render group (ADR-0463 D2). Pooled by <see cref="RenderGroupSystem"/>. With a render clock, it
/// is drawn by step, with the rules of a tint of the group (<see cref="RenderGroupContribution"/>, ADR-0378).
/// </summary>
internal sealed class RenderGroupHide : IRenderInterpolated
{
    private bool _previous;
    private bool _current;

    /// <summary>The system that made this hide.</summary>
    public required RenderGroupSystem System { get; init; }

    /// <summary>The name of the hidden group.</summary>
    public string Group { get; private set; }

    /// <summary>True while the logic of the source hides the group.</summary>
    public bool IsHidden { get; set; }

    /// <summary>The clock the hide is drawn on; null to draw the state of the logic.</summary>
    public RenderInterpolationClock Clock { get; private set; }

    /// <summary>True from <see cref="RenderGroupSystem.Hide"/> until the hide is given back.</summary>
    public bool IsHeld { get; private set; }

    /// <summary>Changes each time the hide is given back, so that an older handle becomes stale.</summary>
    public int Generation { get; private set; }

    /// <summary>True when the drawn step is hidden: the state by step inside the render scope of the clock, the logic outside.</summary>
    public bool IsDrawnHidden => Clock is not { IsRenderScopeOpen: true } ? IsHidden : Clock.Alpha >= 1f ? _current : _previous;

    /// <summary>Starts a hold. The step before the first commit is not hidden, as the step the source was not there yet.</summary>
    public void Take(string group, RenderInterpolationClock clock)
    {
        Group = group;
        IsHidden = true;
        IsHeld = true;
        Clock = clock;
        _previous = false;
        _current = false;
        clock?.Attach(this);
    }

    /// <summary>Ends the hold at once, the steps of its clock included, and makes its handles stale.</summary>
    public void GiveBack()
    {
        IsHidden = false;
        IsHeld = false;
        Generation++;
        Group = null;
        Clock?.Detach(this);
        Clock = null;
    }

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        // A state by step never goes back: fromAlpha does not apply to it (ADR-0378).
        if (!keepPrevious)
        {
            _previous = _current;
        }

        _current = IsHidden;
    }
}
