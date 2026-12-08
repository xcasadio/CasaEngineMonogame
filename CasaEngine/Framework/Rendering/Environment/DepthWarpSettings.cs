using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Rendering.Environment;

/// <summary>
/// Per-world settings of the render-only depth-based height warp (ADR-0289). The defaults (disabled) keep every existing
/// scene unchanged. Serialized by <see cref="WorldEnvironmentSettings"/> under <c>depth_warp</c>, omitted while every field
/// has its default value.
/// </summary>
public sealed class DepthWarpSettings
{
    private float _pivotHeight = DefaultPivotHeight;
    private float _strength = DefaultStrength;

    public const float DefaultPivotHeight = 0.0f;

    public const float DefaultStrength = 0.01f;

    /// <summary>The warp is applied by the colour, depth and shadow passes. Off by default.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// World altitude (<c>y</c>) that the warp leaves fixed: a vertex at this altitude does not move whatever its depth.
    /// A non-finite value becomes the default.
    /// </summary>
    public float PivotHeight
    {
        get => _pivotHeight;
        set => _pivotHeight = float.IsFinite(value) ? value : DefaultPivotHeight;
    }

    /// <summary>
    /// Flattening per unit of view depth: heights above and below <see cref="PivotHeight"/> are scaled by
    /// <c>clamp(1 - Strength * depth, 0, 1)</c>. A non-finite value becomes the default and a negative value becomes 0
    /// (no warp).
    /// </summary>
    public float Strength
    {
        get => _strength;
        set => _strength = float.IsFinite(value) ? MathF.Max(0.0f, value) : DefaultStrength;
    }

    /// <summary>True when every field has its default value.</summary>
    public bool IsDefault => !Enabled
        && _pivotHeight == DefaultPivotHeight
        && _strength == DefaultStrength;

    public void ResetToDefaults()
    {
        Enabled = false;
        PivotHeight = DefaultPivotHeight;
        Strength = DefaultStrength;
    }

    public void Load(JObject element)
    {
        ResetToDefaults();

        if (element is null)
        {
            return;
        }

        if (element.TryGetValue("enabled", StringComparison.OrdinalIgnoreCase, out var enabledNode))
        {
            Enabled = enabledNode.Value<bool>();
        }

        if (element.TryGetValue("pivot_height", StringComparison.OrdinalIgnoreCase, out var pivotHeightNode))
        {
            PivotHeight = pivotHeightNode.Value<float>();
        }

        if (element.TryGetValue("strength", StringComparison.OrdinalIgnoreCase, out var strengthNode))
        {
            Strength = strengthNode.Value<float>();
        }
    }

    public void Save(JObject element)
    {
        ArgumentNullException.ThrowIfNull(element);

        element["enabled"] = Enabled;
        element["pivot_height"] = _pivotHeight;
        element["strength"] = _strength;
    }

    public void CopyFrom(DepthWarpSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);

        Enabled = other.Enabled;
        PivotHeight = other.PivotHeight;
        Strength = other.Strength;
    }
}
