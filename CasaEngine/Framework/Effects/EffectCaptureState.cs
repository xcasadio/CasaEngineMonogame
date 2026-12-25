using CasaEngine.Core.Math;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

/// <summary>
/// One image of a visual effect that is playing (ADR-0413): it asks for the image when the effect is built, and gives it back when the
/// effect is over. The image is taken in the render that first draws the step of its start, the one where the meshes that show it
/// appear: on a render interpolation clock (ADR-0378) that render comes after the step. The camera of an image drawn at every render
/// is interpolated between the two last steps, as the bodies it films.
/// </summary>
/// <remarks>The steps are kept as <see cref="EffectElementRenderState"/> keeps those of an element. Allocates nothing once built.</remarks>
internal sealed class EffectCaptureState : IRenderInterpolated
{
    private readonly SceneCaptureService _service;
    private readonly RenderInterpolationClock _clock;
    private readonly SceneCaptureCamera _camera;
    private StepState _logic;
    private StepState _previous;
    private StepState _current;

    /// <param name="description">
    /// What to draw. The rotation of its camera is the one the effect declares; its position is given by <see cref="Show"/>.
    /// </param>
    /// <param name="clock">The clock the meshes that show the image are drawn on, or null when they are drawn at their logic state.</param>
    public EffectCaptureState(SceneCaptureService service, SceneCaptureDescription description, RenderInterpolationClock clock)
    {
        _service = service;
        _clock = clock;
        _camera = description.Camera;
        Image = service.Request(description, IsDue);
        clock?.Attach(this);
    }

    /// <summary>The image. Its texture is null until it is taken.</summary>
    public SceneCapture Image { get; }

    /// <summary>
    /// The state of the logic at this step, from the start of the image on.
    /// </summary>
    /// <param name="isUpdated">False once no mesh shows the image any more: an image drawn at every render is then left as it is.</param>
    /// <param name="rotation">Turns the camera after its own rotation.</param>
    public void Show(bool isUpdated, Vector3 position, Quaternion rotation) => _logic = new StepState(true, isUpdated, position, rotation);

    /// <summary>The effect ended: the image is not drawn again, but its last steps can still be shown.</summary>
    public void End() => _logic = _logic with { IsUpdated = false };

    /// <summary>Gives the image back, or cancels it when it was not taken yet.</summary>
    public void Release()
    {
        _clock?.Detach(this);
        _service.Release(Image);
    }

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        if (!keepPrevious)
        {
            _previous = _previous.IsStarted && fromAlpha < 1f ? Interpolate(fromAlpha) with { IsUpdated = _current.IsUpdated } : _current;
        }

        _current = _logic;
    }

    // Asked by the service at every render, inside the render scope of the clock.
    private bool IsDue()
    {
        StepState drawn = _logic;
        if (_clock is { IsRenderScopeOpen: true })
        {
            drawn = _clock.Alpha >= 1f ? _current : _previous.IsStarted ? Interpolate(_clock.Alpha) : _previous;
        }

        if (!drawn.IsStarted || (Image.Description.UpdatesEveryRender && !drawn.IsUpdated))
        {
            return false;
        }

        Image.Camera = _camera with
        {
            Position = drawn.Position,
            Rotation = Quaternion.Concatenate(_camera.Rotation, drawn.Rotation),
        };
        return true;
    }

    private StepState Interpolate(float alpha) => _previous with
    {
        Position = Vector3.Lerp(_previous.Position, _current.Position, alpha),
        Rotation = Quaternion.Slerp(_previous.Rotation, _current.Rotation, alpha),
    };

    private readonly record struct StepState(bool IsStarted, bool IsUpdated, Vector3 Position, Quaternion Rotation);
}
