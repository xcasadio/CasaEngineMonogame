using CasaEngine.Core.Math;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Scene.Interpolation;

/// <summary>
/// The visibility of an entity whose root is drawn on a render clock (ADR-0351): its own <see cref="Entities.Entity.IsVisible"/>
/// kept at the two last committed steps, captured with the transform of the root, at each commit. Drawn by step: the step before
/// until <see cref="RenderInterpolationClock.Alpha"/> reaches 1, then the last step. Allocates nothing once built.
/// </summary>
/// <remarks>
/// It is the one target of the clock for the root: it captures the transform state of the root (<see cref="Transform"/>), then
/// the visibility, so that a root still counts once in <see cref="RenderInterpolationClock.AttachedCount"/>.
/// </remarks>
internal sealed class EntityVisibilityRenderState : IRenderInterpolated
{
    private readonly SceneComponent _root;
    private bool _previous = true;
    private bool _current = true;

    public EntityVisibilityRenderState(SceneComponent root)
    {
        _root = root;
    }

    /// <summary>The render state of the transform of the root, captured first at each commit; null while detached.</summary>
    public IRenderInterpolated Transform { get; set; }

    /// <summary>The visibility of the drawn step at <paramref name="alpha"/>.</summary>
    public bool IsVisibleAt(float alpha) => alpha >= 1f ? _current : _previous;

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        Transform?.CaptureStep(keepPrevious, fromAlpha);

        // A state by step never goes back: fromAlpha does not apply to it.
        if (!keepPrevious)
        {
            _previous = _current;
        }

        _current = ReadLogic();
    }

    /// <summary>Draws the logic visibility until the next step: a reset of the root, or its attachment to a clock.</summary>
    public void Reset()
    {
        _current = ReadLogic();
        _previous = _current;
    }

    private bool ReadLogic() => _root.Owner?.IsVisible ?? true;
}
