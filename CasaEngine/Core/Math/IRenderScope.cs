namespace CasaEngine.Core.Math;

/// <summary>
/// The render scope of a render interpolation clock, as a <see cref="LocalTransform"/> attached to it reads it (ADR-0317).
/// </summary>
public interface IRenderScope
{
    /// <summary>True while the world is drawn: the attached transforms return their drawn state.</summary>
    bool IsRenderScopeOpen { get; }

    /// <summary>How far the drawing is between the state before the last step (0) and the state of that step (1).</summary>
    float Alpha { get; }

    /// <summary>Changes each time a render scope is opened.</summary>
    int RenderScopeVersion { get; }
}

/// <summary>A state attached to a render interpolation clock that keeps its value before and after each step (ADR-0317).</summary>
internal interface IRenderInterpolated
{
    /// <summary>
    /// Takes the current state as the state of the new step. With <paramref name="keepPrevious"/>, the state to draw from
    /// stays the one before the earlier step of the same instant.
    /// </summary>
    void CaptureStep(bool keepPrevious);
}
