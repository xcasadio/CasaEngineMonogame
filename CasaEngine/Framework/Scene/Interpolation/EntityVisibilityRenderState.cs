using CasaEngine.Core.Math;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Scene.Interpolation;

/// <summary>
/// The visibility of an entity whose root, or whose visibility alone (ADR-0463), is drawn on a render clock (ADR-0378): its own <see cref="Entities.Entity.IsVisible"/>
/// kept at the two last committed steps, captured with the transform of the root, at each commit. Drawn by step: the step before
/// until <see cref="RenderInterpolationClock.Alpha"/> reaches 1, then the last step. Allocates nothing once built.
/// </summary>
/// <remarks>
/// It is the one target of the clock for the root: it captures the transform state of the root (<see cref="Transform"/>), then
/// the visibility, so that a root still counts once in <see cref="RenderInterpolationClock.AttachedCount"/>.
/// A skinned pose of the entity cut with its root (ADR-0379) cuts the visibility too, by the number of the commit of its step
/// (<see cref="CutAt"/>): at once when this state has captured that commit, at the end of its capture of that commit
/// otherwise, whatever the order of the targets of the clock; a cut of an older commit is ignored.
/// </remarks>
internal sealed class EntityVisibilityRenderState : IRenderInterpolated
{
    private readonly SceneComponent _root;
    private bool _previous = true;
    private bool _current = true;
    private int _capturedCommit = -1;
    private int _cutCommit = -1;

    public EntityVisibilityRenderState(SceneComponent root)
    {
        _root = root;
    }

    /// <summary>The render state of the transform of the root, captured first at each commit; null while the root is drawn at its logic state.</summary>
    public IRenderInterpolated Transform { get; set; }

    /// <summary>
    /// The visibility of the drawn step at <paramref name="alpha"/>. With the visibility alone on the clock, the last step
    /// reached gives way to the logic: when no other step comes, what the game shows or hides is drawn at once.
    /// </summary>
    public bool IsVisibleAt(float alpha)
    {
        if (alpha < 1f)
        {
            return _previous;
        }

        if (Transform == null)
        {
            // Kept, so that the next step starts from what was drawn.
            _current = ReadLogic();
        }

        return _current;
    }

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        Transform?.CaptureStep(keepPrevious, fromAlpha);

        // A state by step never goes back: fromAlpha does not apply to it.
        if (!keepPrevious)
        {
            _previous = _current;
        }

        _current = ReadLogic();

        // A pose captured before this state in the same commit asked for the cut: it is applied now, after the capture.
        _capturedCommit = _root.DrawnVisibilityClock?.CommitCount ?? 0;
        if (_cutCommit == _capturedCommit)
        {
            _previous = _current;
        }

        _cutCommit = -1;
    }

    /// <summary>
    /// Draws the visibility of the step committed as <paramref name="commit"/> from the start of its interval: the body of the
    /// entity was cut with its root (ADR-0379). Ignored for a commit older than the last one this state captured.
    /// </summary>
    public void CutAt(int commit)
    {
        if (commit == _capturedCommit)
        {
            _previous = _current;
        }
        else if (commit > _capturedCommit)
        {
            _cutCommit = commit;
        }
    }

    /// <summary>Draws the logic visibility until the next step: a reset of the root, or its attachment to a clock.</summary>
    public void Reset()
    {
        _current = ReadLogic();
        _previous = _current;
    }

    private bool ReadLogic() => _root.Owner?.IsVisible ?? true;
}
