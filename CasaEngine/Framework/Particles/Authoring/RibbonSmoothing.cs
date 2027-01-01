namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>
/// Draws a ribbon along a curve through its points instead of straight segments (ADR-0418). The points, their number and their
/// lifetime do not change; only what is drawn between two of them does.
/// </summary>
public sealed class RibbonSmoothing
{
    public const int MinSubdivisions = 2;
    public const int MaxSubdivisionsLimit = 16;

    /// <summary>The length a piece of the curve should not exceed, in world units.</summary>
    public float MaxSegmentLength { get; set; } = 0.05f;

    /// <summary>The number of pieces between two points at most, whatever their distance.</summary>
    public int MaxSubdivisions { get; set; } = 8;

    /// <summary>The first setting that is not accepted, beginning with its key, or null.</summary>
    internal string GetConfigurationError()
        => !(float.IsFinite(MaxSegmentLength) && MaxSegmentLength > 0f) ? "max_segment_length must be finite and greater than zero."
            : MaxSubdivisions is < MinSubdivisions or > MaxSubdivisionsLimit ? $"max_subdivisions must be from {MinSubdivisions} to {MaxSubdivisionsLimit}, but is {MaxSubdivisions}."
            : null;
}
