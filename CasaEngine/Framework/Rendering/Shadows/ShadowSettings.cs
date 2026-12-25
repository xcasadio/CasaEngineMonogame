using CasaEngine.Framework.Rendering.Environment;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using CasaEngine.Core.Serialization;

namespace CasaEngine.Framework.Rendering.Shadows;

/// <summary>
/// Authoring/runtime settings that control forward shadow-map generation.
/// V1 keeps the feature disabled by default so existing scenes remain unchanged.
/// </summary>
public sealed class ShadowSettings
{
    private int _resolution = 1024;
    private float _depthBias = 0.001f;
    private float _normalBias;
    private float _maxDistance = 100.0f;
    private Vector3 _shadowColor = Vector3.Zero;
    private float _filterRadius;
    private int _filterTaps = 12;
    private float _fadeDistance;
    private float _depthRange;
    private float _lightDistance = DefaultPerspectiveExtent;
    private float _viewWidth = DefaultPerspectiveExtent;
    private float _viewHeight = DefaultPerspectiveExtent;
    private float _nearPlane = DefaultNearPlane;
    private float _farPlane = DefaultFarPlane;

    private const float DefaultPerspectiveExtent = 100.0f;
    private const float DefaultNearPlane = 1.0f;
    private const float DefaultFarPlane = 200.0f;
    private const float MinPerspectiveExtent = 1.0f;
    private const float MinNearPlane = 0.01f;
    private const float MaxPerspectiveValue = 100000.0f;

    public bool Enabled { get; set; } = false;

    public int Resolution
    {
        get => _resolution;
        set => _resolution = NormalizeResolution(value);
    }

    public float DepthBias
    {
        get => _depthBias;
        set => _depthBias = NormalizeNonNegative(value);
    }

    public float NormalBias
    {
        get => _normalBias;
        set => _normalBias = NormalizeNonNegative(value);
    }

    public float MaxDistance
    {
        get => _maxDistance;
        set => _maxDistance = NormalizeNonNegative(value);
    }

    /// <summary>
    /// How the shadow factor is applied to lit surfaces. <see cref="ShadowMode.OccludeDirectLight"/> (default) is the
    /// historical behaviour.
    /// </summary>
    public ShadowMode Mode { get; set; } = ShadowMode.OccludeDirectLight;

    /// <summary>
    /// Colour a fully shadowed pixel is multiplied by in <see cref="ShadowMode.MultiplyLitColor"/> (default black). Each
    /// component is kept in [0, 1]; a non-finite component becomes 0.
    /// </summary>
    public Vector3 ShadowColor
    {
        get => _shadowColor;
        set => _shadowColor = NormalizeColor(value);
    }

    /// <summary>
    /// Radius, in shadow-map texels, of the Poisson-disc filter that softens shadow edges. 0 (default) keeps the 4-tap filter
    /// of earlier versions; a negative or non-finite value becomes 0.
    /// </summary>
    public float FilterRadius
    {
        get => _filterRadius;
        set => _filterRadius = NormalizeNonNegative(value);
    }

    /// <summary>
    /// Number of shadow-map reads of the soft-edge filter when <see cref="FilterRadius"/> is above 0: 12 (default, the fixed
    /// Poisson disc of earlier versions), 32 or 64 (a Vogel disc, which turns the banded penumbra of a shadow seen at a grazing
    /// angle into a smooth gradient, at a proportional cost). Any other value becomes the nearest of the three: 12 below 22, 32
    /// from 22 to 47, 64 from 48.
    /// </summary>
    public int FilterTaps
    {
        get => _filterTaps;
        set => _filterTaps = NormalizeFilterTaps(value);
    }

    /// <summary>
    /// Width, in world units, of the band before <see cref="MaxDistance"/> over which the shadow fades linearly to "lit",
    /// measured from the centre of the shadow map as a square. 0 (default) keeps the sharp cut at the edge of the map. A
    /// negative or non-finite value becomes 0 and a value above <see cref="MaxDistance"/> reads back as <see cref="MaxDistance"/>.
    /// </summary>
    public float FadeDistance
    {
        get => MathF.Min(_fadeDistance, _maxDistance);
        set => _fadeDistance = NormalizeNonNegative(value);
    }

    /// <summary>
    /// Depth extent of the shadow map, in world units, kept separate from its lateral extent (<see cref="MaxDistance"/>). 0
    /// (default) makes the depth follow <see cref="MaxDistance"/> as in earlier versions; a positive value places the light that
    /// far upstream of the camera and the far plane at twice that distance (at least 1). A negative or non-finite value becomes 0.
    /// </summary>
    public float DepthRange
    {
        get => _depthRange;
        set => _depthRange = NormalizeNonNegative(value);
    }

    /// <summary>
    /// Projection of the shadow map. <see cref="ShadowProjection.Orthographic"/> (default) is the historical square map centred
    /// on the focus point; <see cref="ShadowProjection.Perspective"/> uses the five perspective settings below.
    /// </summary>
    public ShadowProjection Projection { get; set; } = ShadowProjection.Orthographic;

    /// <summary>
    /// Perspective projection only: distance, in world units, from the virtual light to the focus point. Kept in [1, 100000]; a
    /// non-finite value becomes 100 (default).
    /// </summary>
    public float LightDistance
    {
        get => _lightDistance;
        set => _lightDistance = NormalizeRange(value, MinPerspectiveExtent, MaxPerspectiveValue, DefaultPerspectiveExtent);
    }

    /// <summary>
    /// Perspective projection only: width, in world units, of the rectangle the map covers at the distance of the focus point.
    /// Kept in [1, 100000]; a non-finite value becomes 100 (default).
    /// </summary>
    public float ViewWidth
    {
        get => _viewWidth;
        set => _viewWidth = NormalizeRange(value, MinPerspectiveExtent, MaxPerspectiveValue, DefaultPerspectiveExtent);
    }

    /// <summary>
    /// Perspective projection only: height, in world units, of the rectangle the map covers at the distance of the focus point.
    /// Kept in [1, 100000]; a non-finite value becomes 100 (default).
    /// </summary>
    public float ViewHeight
    {
        get => _viewHeight;
        set => _viewHeight = NormalizeRange(value, MinPerspectiveExtent, MaxPerspectiveValue, DefaultPerspectiveExtent);
    }

    /// <summary>
    /// Perspective projection only: distance, in world units, from the virtual light to the near plane; the linear depth stored
    /// in the map is measured from it. Kept in [0.01, 100000]; a non-finite value becomes 1 (default).
    /// </summary>
    public float NearPlane
    {
        get => _nearPlane;
        set => _nearPlane = NormalizeRange(value, MinNearPlane, MaxPerspectiveValue, DefaultNearPlane);
    }

    /// <summary>
    /// Perspective projection only: distance, in world units, from the virtual light to the far plane; nothing beyond it is
    /// shadowed. Kept in [1, 100000]; a non-finite value becomes 200 (default). The order of the two planes is not enforced
    /// here: it is resolved when the matrix is built (a far plane not above the near plane is raised just above it).
    /// </summary>
    public float FarPlane
    {
        get => _farPlane;
        set => _farPlane = NormalizeRange(value, MinPerspectiveExtent, MaxPerspectiveValue, DefaultFarPlane);
    }

    /// <summary>
    /// Runtime only, never serialized: the world position the shadow map is aimed at, set by the game each frame (the car in a
    /// racing game). <c>null</c> (default) aims at the camera. Used by both projections.
    /// </summary>
    public Vector3? FocusPosition { get; set; }

    public void ResetToDefaults()
    {
        Enabled = false;
        Resolution = 1024;
        DepthBias = 0.001f;
        NormalBias = 0.0f;
        MaxDistance = 100.0f;
        Mode = ShadowMode.OccludeDirectLight;
        ShadowColor = Vector3.Zero;
        FilterRadius = 0.0f;
        FilterTaps = 12;
        FadeDistance = 0.0f;
        DepthRange = 0.0f;
        Projection = ShadowProjection.Orthographic;
        LightDistance = DefaultPerspectiveExtent;
        ViewWidth = DefaultPerspectiveExtent;
        ViewHeight = DefaultPerspectiveExtent;
        NearPlane = DefaultNearPlane;
        FarPlane = DefaultFarPlane;
        FocusPosition = null;
    }

    public void Load(JObject element)
    {
        ResetToDefaults();

        if (element is null)
        {
            return;
        }

        SettingsBlock.Read(element, "shadows", "enabled", JsonHelper.GetBoolean, value => Enabled = value);
        SettingsBlock.Read(element, "shadows", "resolution", JsonHelper.GetInt32, value => Resolution = value, () => Resolution);
        SettingsBlock.Read(element, "shadows", "depth_bias", JsonHelper.GetSingle, value => DepthBias = value, () => DepthBias);
        SettingsBlock.Read(element, "shadows", "normal_bias", JsonHelper.GetSingle, value => NormalBias = value, () => NormalBias);
        SettingsBlock.Read(element, "shadows", "max_distance", JsonHelper.GetSingle, value => MaxDistance = value, () => MaxDistance);
        SettingsBlock.ReadEnum<ShadowMode>(element, "shadows", "mode", value => Mode = value);
        SettingsBlock.Read(element, "shadows", "shadow_color", JsonHelper.GetVector3, value => ShadowColor = value, () => ShadowColor);
        SettingsBlock.Read(element, "shadows", "filter_radius", JsonHelper.GetSingle, value => FilterRadius = value, () => FilterRadius);
        SettingsBlock.Read(element, "shadows", "filter_taps", JsonHelper.GetInt32, value => FilterTaps = value, () => FilterTaps);
        SettingsBlock.Read(element, "shadows", "fade_distance", JsonHelper.GetSingle, value => FadeDistance = value, () => FadeDistance);
        SettingsBlock.Read(element, "shadows", "depth_range", JsonHelper.GetSingle, value => DepthRange = value, () => DepthRange);
        SettingsBlock.ReadEnum<ShadowProjection>(element, "shadows", "projection", value => Projection = value);
        SettingsBlock.Read(element, "shadows", "light_distance", JsonHelper.GetSingle, value => LightDistance = value, () => LightDistance);
        SettingsBlock.Read(element, "shadows", "view_width", JsonHelper.GetSingle, value => ViewWidth = value, () => ViewWidth);
        SettingsBlock.Read(element, "shadows", "view_height", JsonHelper.GetSingle, value => ViewHeight = value, () => ViewHeight);
        SettingsBlock.Read(element, "shadows", "near_plane", JsonHelper.GetSingle, value => NearPlane = value, () => NearPlane);
        SettingsBlock.Read(element, "shadows", "far_plane", JsonHelper.GetSingle, value => FarPlane = value, () => FarPlane);
    }

    public void Save(JObject element)
    {
        ArgumentNullException.ThrowIfNull(element);

        element["enabled"] = Enabled;
        element["resolution"] = Resolution;
        element["depth_bias"] = DepthBias;
        element["normal_bias"] = NormalBias;
        element["max_distance"] = MaxDistance;

        // The fields below are optional in the file: written only when they differ from the defaults, so existing worlds keep
        // their format, and a stale key is removed.
        if (Mode != ShadowMode.OccludeDirectLight)
        {
            element["mode"] = Mode.ToString();
        }
        else
        {
            element.Remove("mode");
        }

        if (ShadowColor != Vector3.Zero)
        {
            element["shadow_color"] = new JObject
            {
                ["x"] = ShadowColor.X,
                ["y"] = ShadowColor.Y,
                ["z"] = ShadowColor.Z,
            };
        }
        else
        {
            element.Remove("shadow_color");
        }

        if (FilterRadius > 0.0f)
        {
            element["filter_radius"] = FilterRadius;
        }
        else
        {
            element.Remove("filter_radius");
        }

        if (FilterTaps != 12)
        {
            element["filter_taps"] = FilterTaps;
        }
        else
        {
            element.Remove("filter_taps");
        }

        if (FadeDistance > 0.0f)
        {
            element["fade_distance"] = FadeDistance;
        }
        else
        {
            element.Remove("fade_distance");
        }

        if (DepthRange > 0.0f)
        {
            element["depth_range"] = DepthRange;
        }
        else
        {
            element.Remove("depth_range");
        }

        if (Projection != ShadowProjection.Orthographic)
        {
            element["projection"] = Projection.ToString();
        }
        else
        {
            element.Remove("projection");
        }

        SaveIfNotDefault(element, "light_distance", LightDistance, DefaultPerspectiveExtent);
        SaveIfNotDefault(element, "view_width", ViewWidth, DefaultPerspectiveExtent);
        SaveIfNotDefault(element, "view_height", ViewHeight, DefaultPerspectiveExtent);
        SaveIfNotDefault(element, "near_plane", NearPlane, DefaultNearPlane);
        SaveIfNotDefault(element, "far_plane", FarPlane, DefaultFarPlane);
    }

    public void CopyFrom(ShadowSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);

        Enabled = other.Enabled;
        Resolution = other.Resolution;
        DepthBias = other.DepthBias;
        NormalBias = other.NormalBias;
        MaxDistance = other.MaxDistance;
        Mode = other.Mode;
        ShadowColor = other.ShadowColor;
        FilterRadius = other.FilterRadius;
        FilterTaps = other.FilterTaps;
        FadeDistance = other.FadeDistance;
        DepthRange = other.DepthRange;
        Projection = other.Projection;
        LightDistance = other.LightDistance;
        ViewWidth = other.ViewWidth;
        ViewHeight = other.ViewHeight;
        NearPlane = other.NearPlane;
        FarPlane = other.FarPlane;
        FocusPosition = other.FocusPosition;
    }

    private static void SaveIfNotDefault(JObject element, string key, float value, float defaultValue)
    {
        if (value != defaultValue)
        {
            element[key] = value;
        }
        else
        {
            element.Remove(key);
        }
    }

    private static float NormalizeRange(float value, float min, float max, float defaultValue)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            return defaultValue;
        }

        return MathF.Min(max, MathF.Max(min, value));
    }

    private static int NormalizeResolution(int value)
        => Math.Max(1, value);

    private static Vector3 NormalizeColor(Vector3 value)
        => new(NormalizeUnit(value.X), NormalizeUnit(value.Y), NormalizeUnit(value.Z));

    private static int NormalizeFilterTaps(int value)
        => value < 22 ? 12 : value < 48 ? 32 : 64;

    private static float NormalizeUnit(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
        {
            return 0.0f;
        }

        return MathF.Min(1.0f, MathF.Max(0.0f, value));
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