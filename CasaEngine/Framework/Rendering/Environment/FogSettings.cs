using CasaEngine.Core.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Rendering.Environment;

/// <summary>
/// Per-world fog settings (ADR-0321). The defaults (<see cref="FogMode.Off"/>) keep every existing scene unchanged.
/// Serialized by <see cref="WorldEnvironmentSettings"/> under <c>fog</c>, omitted while every field has its default value.
/// </summary>
public sealed class FogSettings
{
    private Vector3 _color = DefaultColor;
    private float _colorIntensity = DefaultColorIntensity;
    private float _start = DefaultStart;
    private float _end = DefaultEnd;
    private float _density = DefaultDensity;
    private float _height = DefaultHeight;
    private float _heightFalloff = DefaultHeightFalloff;
    private float _maxOpacity = DefaultMaxOpacity;

    public static readonly Vector3 DefaultColor = new(0.5f, 0.5f, 0.5f);

    public const float DefaultColorIntensity = 1.0f;

    public const float DefaultStart = 10.0f;

    public const float DefaultEnd = 100.0f;

    public const float DefaultDensity = 0.01f;

    public const float DefaultHeight = 0.0f;

    public const float DefaultHeightFalloff = 0.1f;

    public const float DefaultMaxOpacity = 1.0f;

    public FogMode Mode { get; set; } = FogMode.Off;

    /// <summary>
    /// Fog colour as a display colour (components in [0, 1]); it is decoded to linear light where the view needs it, like
    /// the ambient colour. A non-finite component becomes 0 and every component is bounded to [0, 1].
    /// </summary>
    public Vector3 Color
    {
        get => _color;
        set => _color = NormalizeColor(value);
    }

    /// <summary>
    /// Multiplier of <see cref="Color"/>, applied after the decoding to linear light like the intensity of the ambient colour.
    /// Above 1 the fog can brighten the surfaces it covers. A non-finite value becomes 1 and a negative value becomes 0; there
    /// is no upper bound.
    /// </summary>
    public float ColorIntensity
    {
        get => _colorIntensity;
        set => _colorIntensity = NormalizeNonNegative(value, DefaultColorIntensity);
    }

    /// <summary>
    /// Distance from the eye where <see cref="FogMode.Linear"/> starts. A non-finite value becomes the default and a
    /// negative value becomes 0.
    /// </summary>
    public float Start
    {
        get => _start;
        set => _start = NormalizeNonNegative(value, DefaultStart);
    }

    /// <summary>
    /// Distance from the eye where <see cref="FogMode.Linear"/> reaches its maximum. A non-finite value becomes the
    /// default and a negative value becomes 0. No constraint with <see cref="Start"/> is enforced by the data.
    /// </summary>
    public float End
    {
        get => _end;
        set => _end = NormalizeNonNegative(value, DefaultEnd);
    }

    /// <summary>
    /// Density of <see cref="FogMode.Exponential"/> and <see cref="FogMode.ExponentialSquared"/>. A non-finite value
    /// becomes the default and a negative value becomes 0.
    /// </summary>
    public float Density
    {
        get => _density;
        set => _density = NormalizeNonNegative(value, DefaultDensity);
    }

    /// <summary>The fog thins out with the altitude above <see cref="Height"/>. Off by default.</summary>
    public bool HeightFalloffEnabled { get; set; }

    /// <summary>World altitude (<c>y</c>) at and below which the height attenuation has no effect. A non-finite value becomes the default.</summary>
    public float Height
    {
        get => _height;
        set => _height = float.IsFinite(value) ? value : DefaultHeight;
    }

    /// <summary>
    /// Rate of the exponential decrease of the fog above <see cref="Height"/>. A non-finite value becomes the default
    /// and a negative value becomes 0.
    /// </summary>
    public float HeightFalloff
    {
        get => _heightFalloff;
        set => _heightFalloff = NormalizeNonNegative(value, DefaultHeightFalloff);
    }

    /// <summary>Upper bound of the fog amount, in [0, 1]: 1 lets distant surfaces vanish into the fog. A non-finite value becomes 1.</summary>
    public float MaxOpacity
    {
        get => _maxOpacity;
        set => _maxOpacity = float.IsFinite(value) ? Math.Clamp(value, 0.0f, 1.0f) : DefaultMaxOpacity;
    }

    /// <summary>True when every field has its default value.</summary>
    public bool IsDefault => Mode == FogMode.Off
        && _color == DefaultColor
        && _colorIntensity == DefaultColorIntensity
        && _start == DefaultStart
        && _end == DefaultEnd
        && _density == DefaultDensity
        && !HeightFalloffEnabled
        && _height == DefaultHeight
        && _heightFalloff == DefaultHeightFalloff
        && _maxOpacity == DefaultMaxOpacity;

    public void ResetToDefaults()
    {
        Mode = FogMode.Off;
        Color = DefaultColor;
        ColorIntensity = DefaultColorIntensity;
        Start = DefaultStart;
        End = DefaultEnd;
        Density = DefaultDensity;
        HeightFalloffEnabled = false;
        Height = DefaultHeight;
        HeightFalloff = DefaultHeightFalloff;
        MaxOpacity = DefaultMaxOpacity;
    }

    public void Load(JObject element)
    {
        ResetToDefaults();

        if (element is null)
        {
            return;
        }

        if (element.TryGetValue("mode", StringComparison.OrdinalIgnoreCase, out var modeNode))
        {
            Mode = modeNode.GetEnum<FogMode>();
        }

        if (element.TryGetValue("color", StringComparison.OrdinalIgnoreCase, out var colorNode)
            && colorNode is JObject colorObject)
        {
            Color = new Vector3(
                ReadComponent(colorObject, "x", DefaultColor.X),
                ReadComponent(colorObject, "y", DefaultColor.Y),
                ReadComponent(colorObject, "z", DefaultColor.Z));
        }

        if (element.TryGetValue("color_intensity", StringComparison.OrdinalIgnoreCase, out var colorIntensityNode))
        {
            ColorIntensity = colorIntensityNode.Value<float>();
        }

        if (element.TryGetValue("start", StringComparison.OrdinalIgnoreCase, out var startNode))
        {
            Start = startNode.Value<float>();
        }

        if (element.TryGetValue("end", StringComparison.OrdinalIgnoreCase, out var endNode))
        {
            End = endNode.Value<float>();
        }

        if (element.TryGetValue("density", StringComparison.OrdinalIgnoreCase, out var densityNode))
        {
            Density = densityNode.Value<float>();
        }

        if (element.TryGetValue("height_falloff_enabled", StringComparison.OrdinalIgnoreCase, out var heightFalloffEnabledNode))
        {
            HeightFalloffEnabled = heightFalloffEnabledNode.Value<bool>();
        }

        if (element.TryGetValue("height", StringComparison.OrdinalIgnoreCase, out var heightNode))
        {
            Height = heightNode.Value<float>();
        }

        if (element.TryGetValue("height_falloff", StringComparison.OrdinalIgnoreCase, out var heightFalloffNode))
        {
            HeightFalloff = heightFalloffNode.Value<float>();
        }

        if (element.TryGetValue("max_opacity", StringComparison.OrdinalIgnoreCase, out var maxOpacityNode))
        {
            MaxOpacity = maxOpacityNode.Value<float>();
        }
    }

    public void Save(JObject element)
    {
        ArgumentNullException.ThrowIfNull(element);

        element["mode"] = Mode.ToString();
        element["color"] = new JObject
        {
            ["x"] = _color.X,
            ["y"] = _color.Y,
            ["z"] = _color.Z,
        };
        // Written only when set: a world saved before this key keeps the same bytes.
        if (_colorIntensity != DefaultColorIntensity)
        {
            element["color_intensity"] = _colorIntensity;
        }

        element["start"] = _start;
        element["end"] = _end;
        element["density"] = _density;
        element["height_falloff_enabled"] = HeightFalloffEnabled;
        element["height"] = _height;
        element["height_falloff"] = _heightFalloff;
        element["max_opacity"] = _maxOpacity;
    }

    public void CopyFrom(FogSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);

        Mode = other.Mode;
        Color = other.Color;
        ColorIntensity = other.ColorIntensity;
        Start = other.Start;
        End = other.End;
        Density = other.Density;
        HeightFalloffEnabled = other.HeightFalloffEnabled;
        Height = other.Height;
        HeightFalloff = other.HeightFalloff;
        MaxOpacity = other.MaxOpacity;
    }

    private static Vector3 NormalizeColor(Vector3 value)
    {
        return new Vector3(
            NormalizeColorComponent(value.X),
            NormalizeColorComponent(value.Y),
            NormalizeColorComponent(value.Z));
    }

    private static float NormalizeColorComponent(float value)
    {
        return float.IsFinite(value) ? Math.Clamp(value, 0.0f, 1.0f) : 0.0f;
    }

    private static float NormalizeNonNegative(float value, float fallback)
    {
        return float.IsFinite(value) ? MathF.Max(0.0f, value) : fallback;
    }

    private static float ReadComponent(JObject element, string name, float fallback)
    {
        return element.TryGetValue(name, StringComparison.OrdinalIgnoreCase, out var node) ? node.Value<float>() : fallback;
    }
}
