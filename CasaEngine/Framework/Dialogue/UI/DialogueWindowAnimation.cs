using MGUI.Core.UI.Animation.Easing;

namespace CasaEngine.Framework.Dialogue.UI;

/// <summary>
/// How a <see cref="DialogueScreen"/> opens or closes (ADR-0394): over <see cref="DurationSeconds"/> seconds of elapsed time,
/// between full scale and opacity and <see cref="Scale"/> and <see cref="Opacity"/>, along the named curve <see cref="Easing"/>.
/// The defaults are those of an MGUI entry effect: 0.2 s, from a scale of 0.9 and an opacity of 0, along <c>CubicOut</c>.
/// The screen reads the values when the animation starts.
/// </summary>
public sealed class DialogueWindowAnimation
{
    private double _durationSeconds = 0.2d;
    private float _scale = 0.9f;
    private float _opacity;
    private string _easing = nameof(UIEasing.CubicOut);
    private IUIEasingFunction _easingFunction = UIEasing.CubicOut;

    /// <summary>The length of the animation, in seconds. 0 shows the end values at once.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, infinite or not a number.</exception>
    public double DurationSeconds
    {
        get => _durationSeconds;
        set
        {
            if (!(value >= 0d) || !double.IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The duration must be a finite number of seconds, 0 or more.");
            }

            _durationSeconds = value;
        }
    }

    /// <summary>The scale the box opens from, or closes to, about its pivot: 1 is its full size.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative, infinite or not a number.</exception>
    public float Scale
    {
        get => _scale;
        set
        {
            if (!(value >= 0f) || !float.IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The scale must be a finite number, 0 or more.");
            }

            _scale = value;
        }
    }

    /// <summary>The opacity the box opens from, or closes to, between 0 (invisible) and 1.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is outside [0, 1].</exception>
    public float Opacity
    {
        get => _opacity;
        set
        {
            if (!(value >= 0f && value <= 1f))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The opacity must be between 0 and 1.");
            }

            _opacity = value;
        }
    }

    /// <summary>The name of the curve, as <see cref="UIEasing.TryGet"/> knows it (<c>Linear</c>, <c>CubicOut</c>, a Bezier literal...).</summary>
    /// <exception cref="ArgumentException">No curve has this name.</exception>
    public string Easing
    {
        get => _easing;
        set
        {
            if (!UIEasing.TryGet(value, out IUIEasingFunction function))
            {
                throw new ArgumentException($"No easing curve is named '{value}'.", nameof(value));
            }

            _easing = value;
            _easingFunction = function;
        }
    }

    internal IUIEasingFunction EasingFunction => _easingFunction;
}
