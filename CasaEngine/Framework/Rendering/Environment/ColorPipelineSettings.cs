using CasaEngine.Core.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Rendering.Environment;

/// <summary>
/// Per-world colour pipeline settings. The defaults (<see cref="ColorPipelineMode.Legacy"/>) keep every existing scene
/// unchanged. Serialized by <see cref="WorldEnvironmentSettings"/> under <c>color_pipeline</c>.
/// </summary>
public sealed class ColorPipelineSettings
{
    private float _exposure = DefaultExposure;
    private float _bloomThreshold = DefaultBloomThreshold;
    private float _bloomIntensity = DefaultBloomIntensity;
    private float _bloomRadius = DefaultBloomRadius;
    private float _ssaoRadius = DefaultSsaoRadius;
    private float _ssaoIntensity = DefaultSsaoIntensity;
    private float _ssaoBias = DefaultSsaoBias;
    private float _brightness = DefaultBrightness;
    private float _contrast = DefaultContrast;
    private Vector3 _colorOffset = Vector3.Zero;

    public const float DefaultExposure = 1.0f;

    public const float DefaultBloomThreshold = 1.0f;

    public const float DefaultBloomIntensity = 0.5f;

    public const float DefaultBloomRadius = 1.0f;

    public const float DefaultSsaoRadius = 0.5f;

    public const float DefaultSsaoIntensity = 1.0f;

    public const float DefaultSsaoBias = 0.02f;

    public const float DefaultBrightness = 1.0f;

    public const float DefaultContrast = 1.0f;

    /// <summary>Upper bound of <see cref="Brightness"/> and <see cref="Contrast"/>.</summary>
    public const float MaxBrightnessAndContrast = 8.0f;

    /// <summary>Bound of every component of <see cref="ColorOffset"/>, in both directions.</summary>
    public const float MaxColorOffset = 1.0f;

    public ColorPipelineMode Mode { get; set; } = ColorPipelineMode.Legacy;

    public TonemapOperator Tonemapper { get; set; } = TonemapOperator.AcesApprox;

    /// <summary>
    /// Screen-space anti-aliasing applied after the tonemapping (ADR-0113). <see cref="AntiAliasingMode.None"/> by default,
    /// and without any effect in <see cref="ColorPipelineMode.Legacy"/>.
    /// </summary>
    public AntiAliasingMode AntiAliasing { get; set; } = AntiAliasingMode.None;

    /// <summary>
    /// Scalar exposure applied to the scene colour before the tonemapping operator. A negative or non-finite value
    /// becomes 0.
    /// </summary>
    public float Exposure
    {
        get => _exposure;
        set => _exposure = NormalizeExposure(value);
    }

    /// <summary>
    /// Adds a blurred copy of the bright part of the HDR scene before the tonemapping (ADR-0108). Off by default, and
    /// without any effect in <see cref="ColorPipelineMode.Legacy"/>.
    /// </summary>
    public bool BloomEnabled { get; set; }

    /// <summary>
    /// Scene luminance, in linear light, above which a pixel feeds the bloom (soft knee). A negative or non-finite value
    /// becomes 0.
    /// </summary>
    public float BloomThreshold
    {
        get => _bloomThreshold;
        set => _bloomThreshold = NormalizeNonNegative(value);
    }

    /// <summary>Scale of the blurred bright part added to the scene. A negative or non-finite value becomes 0.</summary>
    public float BloomIntensity
    {
        get => _bloomIntensity;
        set => _bloomIntensity = NormalizeNonNegative(value);
    }

    /// <summary>
    /// Scale of the blur tap spacing: 1 is the base reach, larger values spread the glow further. A negative or non-finite
    /// value becomes 0 (no blur).
    /// </summary>
    public float BloomRadius
    {
        get => _bloomRadius;
        set => _bloomRadius = NormalizeNonNegative(value);
    }

    /// <summary>
    /// Screen-space ambient occlusion (ADR-0116): the view draws a scene depth pre-pass that the SSAO pass reads. Off by
    /// default, and without any effect in <see cref="ColorPipelineMode.Legacy"/>, in a view with a non-perspective projection and in
    /// a view that renders its scene and its interface in one go.
    /// </summary>
    public bool SsaoEnabled { get; set; }

    /// <summary>Radius of the occlusion hemisphere, in world units. A negative or non-finite value becomes 0.</summary>
    public float SsaoRadius
    {
        get => _ssaoRadius;
        set => _ssaoRadius = NormalizeNonNegative(value);
    }

    /// <summary>Strength of the occlusion: 0 leaves the image untouched, 1 applies the full occlusion. A negative or non-finite value becomes 0.</summary>
    public float SsaoIntensity
    {
        get => _ssaoIntensity;
        set => _ssaoIntensity = NormalizeNonNegative(value);
    }

    /// <summary>Depth bias, in world units, that keeps a flat surface from occluding itself. A negative or non-finite value becomes 0.</summary>
    public float SsaoBias
    {
        get => _ssaoBias;
        set => _ssaoBias = NormalizeNonNegative(value);
    }

    /// <summary>
    /// Brightness of the display image: multiplies the colour after <see cref="ColorOffset"/> is added. 1 by default (no
    /// change). The three image settings (<see cref="ColorOffset"/>, <see cref="Brightness"/>, <see cref="Contrast"/>) are
    /// applied to the display image after the tonemapping, in that order, then clamped to [0, 1]; they have no effect in
    /// <see cref="ColorPipelineMode.Legacy"/> (ADR-0156). A non-finite value becomes 1, a negative value becomes 0 and the
    /// value is capped at <see cref="MaxBrightnessAndContrast"/>.
    /// </summary>
    public float Brightness
    {
        get => _brightness;
        set => _brightness = NormalizeBrightnessOrContrast(value);
    }

    /// <summary>
    /// Contrast of the display image around 0.5: <c>(c - 0.5) * Contrast + 0.5</c>, applied after
    /// <see cref="ColorOffset"/> and <see cref="Brightness"/>. 1 by default (no change). A non-finite value becomes 1, a
    /// negative value becomes 0 and the value is capped at <see cref="MaxBrightnessAndContrast"/>. No effect in
    /// <see cref="ColorPipelineMode.Legacy"/>.
    /// </summary>
    public float Contrast
    {
        get => _contrast;
        set => _contrast = NormalizeBrightnessOrContrast(value);
    }

    /// <summary>
    /// Colour offset added per channel to the display image after the tonemapping, before <see cref="Brightness"/> and
    /// <see cref="Contrast"/>. Zero by default (no change). A non-finite component becomes 0 and every component is
    /// bounded to [-<see cref="MaxColorOffset"/>, <see cref="MaxColorOffset"/>]. No effect in
    /// <see cref="ColorPipelineMode.Legacy"/>.
    /// </summary>
    public Vector3 ColorOffset
    {
        get => _colorOffset;
        set => _colorOffset = NormalizeColorOffset(value);
    }

    /// <summary>True when every field has its default value.</summary>
    public bool IsDefault => Mode == ColorPipelineMode.Legacy
        && Tonemapper == TonemapOperator.AcesApprox
        && AntiAliasing == AntiAliasingMode.None
        && _exposure == DefaultExposure
        && !BloomEnabled
        && _bloomThreshold == DefaultBloomThreshold
        && _bloomIntensity == DefaultBloomIntensity
        && _bloomRadius == DefaultBloomRadius
        && !SsaoEnabled
        && _ssaoRadius == DefaultSsaoRadius
        && _ssaoIntensity == DefaultSsaoIntensity
        && _ssaoBias == DefaultSsaoBias
        && _brightness == DefaultBrightness
        && _contrast == DefaultContrast
        && _colorOffset == Vector3.Zero;

    public void ResetToDefaults()
    {
        Mode = ColorPipelineMode.Legacy;
        Tonemapper = TonemapOperator.AcesApprox;
        AntiAliasing = AntiAliasingMode.None;
        Exposure = DefaultExposure;
        BloomEnabled = false;
        BloomThreshold = DefaultBloomThreshold;
        BloomIntensity = DefaultBloomIntensity;
        BloomRadius = DefaultBloomRadius;
        SsaoEnabled = false;
        SsaoRadius = DefaultSsaoRadius;
        SsaoIntensity = DefaultSsaoIntensity;
        SsaoBias = DefaultSsaoBias;
        Brightness = DefaultBrightness;
        Contrast = DefaultContrast;
        ColorOffset = Vector3.Zero;
    }

    public void Load(JObject element)
    {
        ResetToDefaults();

        if (element is null)
        {
            return;
        }

        SettingsBlock.ReadEnum<ColorPipelineMode>(element, "color_pipeline", "mode", value => Mode = value);
        SettingsBlock.ReadEnum<TonemapOperator>(element, "color_pipeline", "tonemapper", value => Tonemapper = value);
        SettingsBlock.ReadEnum<AntiAliasingMode>(element, "color_pipeline", "anti_aliasing", value => AntiAliasing = value);
        SettingsBlock.Read(element, "color_pipeline", "exposure", JsonHelper.GetSingle, value => Exposure = value, () => Exposure);
        SettingsBlock.Read(element, "color_pipeline", "bloom_enabled", JsonHelper.GetBoolean, value => BloomEnabled = value);
        SettingsBlock.Read(element, "color_pipeline", "bloom_threshold", JsonHelper.GetSingle, value => BloomThreshold = value, () => BloomThreshold);
        SettingsBlock.Read(element, "color_pipeline", "bloom_intensity", JsonHelper.GetSingle, value => BloomIntensity = value, () => BloomIntensity);
        SettingsBlock.Read(element, "color_pipeline", "bloom_radius", JsonHelper.GetSingle, value => BloomRadius = value, () => BloomRadius);
        SettingsBlock.Read(element, "color_pipeline", "ssao_enabled", JsonHelper.GetBoolean, value => SsaoEnabled = value);
        SettingsBlock.Read(element, "color_pipeline", "ssao_radius", JsonHelper.GetSingle, value => SsaoRadius = value, () => SsaoRadius);
        SettingsBlock.Read(element, "color_pipeline", "ssao_intensity", JsonHelper.GetSingle, value => SsaoIntensity = value, () => SsaoIntensity);
        SettingsBlock.Read(element, "color_pipeline", "ssao_bias", JsonHelper.GetSingle, value => SsaoBias = value, () => SsaoBias);
        SettingsBlock.Read(element, "color_pipeline", "brightness", JsonHelper.GetSingle, value => Brightness = value, () => Brightness);
        SettingsBlock.Read(element, "color_pipeline", "contrast", JsonHelper.GetSingle, value => Contrast = value, () => Contrast);
        SettingsBlock.Read(element, "color_pipeline", "color_offset", ReadColorOffset, value => ColorOffset = value, () => ColorOffset);
    }

    public void Save(JObject element)
    {
        ArgumentNullException.ThrowIfNull(element);

        element["mode"] = Mode.ToString();
        element["tonemapper"] = Tonemapper.ToString();
        element["anti_aliasing"] = AntiAliasing.ToString();
        element["exposure"] = Exposure;
        element["bloom_enabled"] = BloomEnabled;
        element["bloom_threshold"] = BloomThreshold;
        element["bloom_intensity"] = BloomIntensity;
        element["bloom_radius"] = BloomRadius;
        element["ssao_enabled"] = SsaoEnabled;
        element["ssao_radius"] = SsaoRadius;
        element["ssao_intensity"] = SsaoIntensity;
        element["ssao_bias"] = SsaoBias;

        // The three image settings are written only when they differ from their default and removed otherwise, so a world
        // that already has a color_pipeline object for another reason does not gain a key (ADR-0156).
        if (_brightness != DefaultBrightness)
        {
            element["brightness"] = _brightness;
        }
        else
        {
            element.Remove("brightness");
        }

        if (_contrast != DefaultContrast)
        {
            element["contrast"] = _contrast;
        }
        else
        {
            element.Remove("contrast");
        }

        if (_colorOffset != Vector3.Zero)
        {
            element["color_offset"] = new JObject
            {
                ["x"] = _colorOffset.X,
                ["y"] = _colorOffset.Y,
                ["z"] = _colorOffset.Z,
            };
        }
        else
        {
            element.Remove("color_offset");
        }
    }

    public void CopyFrom(ColorPipelineSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);

        Mode = other.Mode;
        Tonemapper = other.Tonemapper;
        AntiAliasing = other.AntiAliasing;
        Exposure = other.Exposure;
        BloomEnabled = other.BloomEnabled;
        BloomThreshold = other.BloomThreshold;
        BloomIntensity = other.BloomIntensity;
        BloomRadius = other.BloomRadius;
        SsaoEnabled = other.SsaoEnabled;
        SsaoRadius = other.SsaoRadius;
        SsaoIntensity = other.SsaoIntensity;
        SsaoBias = other.SsaoBias;
        Brightness = other.Brightness;
        Contrast = other.Contrast;
        ColorOffset = other.ColorOffset;
    }

    private static float NormalizeExposure(float value)
    {
        return NormalizeNonNegative(value);
    }

    private static float NormalizeBrightnessOrContrast(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            return 1.0f;
        }

        return Math.Clamp(value, 0.0f, MaxBrightnessAndContrast);
    }

    private static Vector3 NormalizeColorOffset(Vector3 value)
    {
        return new Vector3(
            NormalizeOffsetComponent(value.X),
            NormalizeOffsetComponent(value.Y),
            NormalizeOffsetComponent(value.Z));
    }

    private static float NormalizeOffsetComponent(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            return 0.0f;
        }

        return Math.Clamp(value, -MaxColorOffset, MaxColorOffset);
    }

    private static Vector3 ReadColorOffset(JToken token)
    {
        var offset = (JObject)token;
        return new Vector3(ReadComponent(offset, "x"), ReadComponent(offset, "y"), ReadComponent(offset, "z"));
    }

    private static float ReadComponent(JObject element, string name)
    {
        return element.TryGetValue(name, StringComparison.OrdinalIgnoreCase, out var node) ? node.Value<float>() : 0.0f;
    }

    private static float NormalizeNonNegative(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            return 0.0f;
        }

        return MathF.Max(0.0f, value);
    }
}
