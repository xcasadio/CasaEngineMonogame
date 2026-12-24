using CasaEngine.Core.Math;
using CasaEngine.Framework.Scene.Interpolation;

namespace CasaEngine.Framework.Scene.CameraShakes;

/// <summary>
/// One offset on the view of a camera (ADR-0417 D1). With a render clock it keeps its value at the two last committed steps and is
/// drawn between them, as the camera is (D5).
/// </summary>
internal class CameraOffsetLayer : IRenderInterpolated
{
    private CameraShakeOffset _previous;
    private CameraShakeOffset _current;

    /// <summary>The clock the offset is drawn on; null to draw the offset of the logic.</summary>
    public RenderInterpolationClock Clock { get; private set; }

    /// <summary>The offset of the logic.</summary>
    public CameraShakeOffset Offset { get; set; }

    /// <summary>The offset to draw: between the two last steps inside the render scope of the clock, that of the logic outside.</summary>
    public CameraShakeOffset Drawn => Clock is not { IsRenderScopeOpen: true } ? Offset : Interpolate(Clock.Alpha);

    /// <summary>True when neither the logic nor the last step has an offset left.</summary>
    public bool IsAtRest => Offset.IsZero && (Clock == null || (_previous.IsZero && _current.IsZero));

    /// <summary>Leaves from no offset, on a clock or without one.</summary>
    public void Attach(RenderInterpolationClock clock)
    {
        Offset = default;
        _previous = default;
        _current = default;
        Clock = clock;
        clock?.Attach(this);
    }

    public void Detach()
    {
        Clock?.Detach(this);
        Clock = null;
    }

    private CameraShakeOffset Interpolate(float alpha)
        => alpha >= 1f ? _current : CameraShakeOffset.Lerp(_previous, _current, alpha);

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        if (!keepPrevious)
        {
            _previous = Interpolate(fromAlpha);
        }

        _current = Offset;
    }
}
