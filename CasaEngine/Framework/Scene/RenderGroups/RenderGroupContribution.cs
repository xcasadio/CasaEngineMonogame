using CasaEngine.Core.Math;
using CasaEngine.Framework.Scene.Interpolation;

namespace CasaEngine.Framework.Scene.RenderGroups;

/// <summary>
/// The tint one source gives to one render group (ADR-0404 D2). Pooled by <see cref="RenderGroupSystem"/>. With a render clock,
/// it keeps the tint at the two last committed steps of the clock and is drawn by step (ADR-0404 D5), with the rules of the
/// material values of a skinned mesh (ADR-0378): at every commit that is not at the same instant as the previous one, the state
/// before takes the state after and the state after takes the logic tint.
/// </summary>
internal sealed class RenderGroupContribution : IRenderInterpolated
{
    private RenderGroupTint _previous;
    private RenderGroupTint _current;

    /// <summary>The system that made this contribution.</summary>
    public required RenderGroupSystem System { get; init; }

    /// <summary>The name of the tinted group.</summary>
    public string Group { get; private set; }

    /// <summary>The tint of the logic.</summary>
    public RenderGroupTint Tint { get; set; }

    /// <summary>The clock the tint is drawn on; null to draw the tint of the logic.</summary>
    public RenderInterpolationClock Clock { get; private set; }

    /// <summary>True from <see cref="RenderGroupSystem.AddTint"/> until the tint is removed.</summary>
    public bool IsHeld { get; private set; }

    /// <summary>Changes each time the contribution is given back, so that an older handle becomes stale.</summary>
    public int Generation { get; private set; }

    /// <summary>The tint to draw: the state by step inside the render scope of the clock, the tint of the logic outside.</summary>
    public RenderGroupTint Drawn => Clock is not { IsRenderScopeOpen: true } ? Tint : Clock.Alpha >= 1f ? _current : _previous;

    /// <summary>Starts a hold. The step before the first commit has no tint, as the step the source was not there yet.</summary>
    public void Take(string group, RenderGroupTint tint, RenderInterpolationClock clock)
    {
        Group = group;
        Tint = tint;
        IsHeld = true;
        Clock = clock;
        _previous = RenderGroupTint.None;
        _current = RenderGroupTint.None;
        clock?.Attach(this);
    }

    /// <summary>Ends the hold at once: nothing of the tint is drawn any more, and its handles are stale.</summary>
    public void GiveBack()
    {
        IsHeld = false;
        Generation++;
        Group = null;
        Clock?.Detach(this);
        Clock = null;
    }

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        // fromAlpha only shortens the interpolation of a transform: a state by step never goes back (ADR-0378).
        if (!keepPrevious)
        {
            _previous = _current;
        }

        _current = Tint;
    }
}
