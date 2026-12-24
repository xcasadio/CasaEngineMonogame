using CasaEngine.Core.Math;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using GameWorld = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.Rendering.ScreenEffects;

/// <summary>
/// A full-view colour veil next to the main overlay of <see cref="ScreenEffectService"/> (ADR-0398 D6): a flash, a held tint.
/// It belongs to a world and covers every view of that world, under any camera, and no other view. Made by
/// <see cref="ScreenEffectService.AddVeil"/>; its values may change at any time.
/// </summary>
/// <remarks>
/// With a render clock, the colour and the opacity are drawn by step, with the poses of the same step (ADR-0378); the blend, the
/// layer and the order are read as they are.
/// </remarks>
public sealed class ScreenVeil : IRenderInterpolated
{
    private Vector3 _color = Vector3.One;
    private float _opacity;
    private State _previous;
    private State _current;
    private RenderInterpolationClock _clock;

    internal ScreenVeil(GameWorld world, RenderInterpolationClock clock)
    {
        World = world;
        _clock = clock;
        clock?.Attach(this);
    }

    /// <summary>The world whose views the veil covers.</summary>
    public GameWorld World { get; }

    /// <summary>The colour, a display colour from 0 to 1. White by default; a component that is not finite becomes 0, others are clamped.</summary>
    public Vector3 Color
    {
        get => _color;
        set => _color = new Vector3(Saturate(value.X), Saturate(value.Y), Saturate(value.Z));
    }

    /// <summary>
    /// How much the veil changes the picture in its blend, from 0 (nothing is drawn, the default) to 1, clamped. The result is
    /// <c>lerp(picture, colour, opacity)</c> in alpha, <c>picture + colour * opacity</c> in additive and
    /// <c>picture - colour * opacity</c> in subtractive.
    /// </summary>
    public float Opacity
    {
        get => _opacity;
        set => _opacity = Saturate(value);
    }

    /// <summary>The blend of the veil. <see cref="SpriteBlendMode.AlphaBlend"/> by default.</summary>
    public SpriteBlendMode Blend { get; set; } = SpriteBlendMode.AlphaBlend;

    /// <summary>Under the interface, the default, or above it. Ignored while <see cref="SortOrder"/> is set.</summary>
    public ScreenEffectLayer Layer { get; set; } = ScreenEffectLayer.BelowUI;

    /// <summary>
    /// The order among the screen-space layers of the view (ADR-0391), or null, the default, for the order that follows from
    /// <see cref="Layer"/>: <see cref="ScreenLayerOrder.Veil"/> under the interface. Veils of the same order draw in the order they
    /// were added, after the main overlay of the service when it has that order.
    /// </summary>
    public int? SortOrder { get; set; }

    /// <summary>True until the veil is removed or its world is cleared.</summary>
    public bool IsHeld { get; private set; } = true;

    /// <summary>True when the veil draws after the interface and every screen-space layer.</summary>
    internal bool IsAboveInterface => SortOrder == null && Layer == ScreenEffectLayer.AboveUI;

    /// <summary>The order of the veil when it is a screen-space layer.</summary>
    internal int ScreenLayerOrderOrDefault => SortOrder ?? ScreenLayerOrder.Veil;

    private State Drawn => _clock is not { IsRenderScopeOpen: true }
        ? new State(_color, _opacity)
        : _clock.Alpha >= 1f ? _current : _previous;

    /// <summary>
    /// The vertex colour that draws the veil with a white texel, false when it draws nothing. The additive and subtractive blends
    /// ignore the alpha, so the opacity multiplies the colour there. Inside the render scope of the clock of the veil, the values
    /// are those of the drawn step.
    /// </summary>
    public bool TryGetDrawColor(out Color color)
    {
        State drawn = Drawn;
        if (drawn.Opacity <= 0f)
        {
            color = default;
            return false;
        }

        color = Blend is SpriteBlendMode.Additive or SpriteBlendMode.Subtractive
            ? new Color(drawn.Color * drawn.Opacity)
            : new Color(new Vector4(drawn.Color, drawn.Opacity));
        return true;
    }

    /// <summary>Ends the hold at once, the steps of the render clock included.</summary>
    internal void Release()
    {
        IsHeld = false;
        _clock?.Detach(this);
        _clock = null;
        _opacity = 0f;
    }

    void IRenderInterpolated.CaptureStep(bool keepPrevious, float fromAlpha)
    {
        // A state by step never goes back: fromAlpha only shortens the interpolation of a transform (ADR-0378).
        if (!keepPrevious)
        {
            _previous = _current;
        }

        _current = new State(_color, _opacity);
    }

    private static float Saturate(float value) => float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f;

    // The step before the first commit is the default: no opacity, as the step the veil was not there yet.
    private readonly record struct State(Vector3 Color, float Opacity);
}
