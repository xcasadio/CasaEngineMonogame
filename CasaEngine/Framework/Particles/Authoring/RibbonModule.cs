using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Particles.Authoring;

/// <summary>
/// The ribbon each particle of an emitter leaves behind it (ADR-0409): a line of points taken where the particle passed, each one
/// kept <see cref="LifetimeSeconds"/>. Its blending, layer, queue, depth, sorting and camera offset are those of the emitter.
/// </summary>
public sealed class RibbonModule : EmitterModule
{
    public override EmitterModuleType Type => EmitterModuleType.Ribbon;

    public const int MinPoints = 2;
    public const int MaxPointsLimit = 256;

    /// <summary>The number of points the ribbons of one emitter can hold together.</summary>
    public const int PointBudget = 65_536;

    /// <summary>How long a point of the ribbon is kept, in seconds; the tail is cut exactly there.</summary>
    public float LifetimeSeconds { get; set; } = 0.5f;

    /// <summary>How far the particle goes before the next point is left, in units of the simulation space.</summary>
    public float MinVertexDistance { get; set; } = 0.05f;

    /// <summary>The number of points of a ribbon, the one on the particle included; at the limit the oldest one is removed.</summary>
    public int MaxPoints { get; set; } = 16;

    /// <summary>The width of the ribbon, in world units.</summary>
    public float Width { get; set; } = 0.1f;

    /// <summary>Multiplies the width by the age of the point over the lifetime: 0 at the head, 1 at the tail.</summary>
    public FloatCurve WidthOverTrail { get; set; } = FloatCurve.Constant(1f);

    /// <summary>The colour of a point by its age over the lifetime: 0 at the head, 1 at the tail.</summary>
    public ColorGradient ColorOverTrail { get; set; } = ColorGradient.White;

    /// <summary>The texture of the ribbon, or empty for none: it is not that of the particles.</summary>
    public Guid TextureAssetId { get; set; }

    public RibbonTextureMode TextureMode { get; set; }

    public RibbonAlignment Alignment { get; set; }

    /// <summary>The direction of the width with <see cref="RibbonAlignment.Axis"/>, in the axes of the emitter.</summary>
    public Vector3 WidthAxis { get; set; } = Vector3.Up;

    /// <summary>How far each point but the head can be moved sideways, in world units.</summary>
    public float Jitter { get; set; }

    /// <summary>The seconds between two draws of the jitter; 0 keeps the first one.</summary>
    public float JitterIntervalSeconds { get; set; }

    /// <summary>Multiplies the ribbon by the colour, the alpha and the intensity of its particle.</summary>
    public bool InheritParticleColor { get; set; } = true;

    /// <summary>Removes the ribbon with its particle, instead of letting it fade over its own lifetime.</summary>
    public bool DieWithParticle { get; set; } = true;

    /// <summary>Draws the particle too, at the head of its ribbon.</summary>
    public bool DrawParticle { get; set; } = true;

    /// <summary>Draws a curve through the points instead of straight segments, or null (ADR-0418).</summary>
    public RibbonSmoothing Smoothing { get; set; }

    /// <summary>The ribbons an emitter of <paramref name="maxParticles"/> keeps: two per particle when they outlive it.</summary>
    public long GetRibbonCount(int maxParticles) => DieWithParticle ? maxParticles : 2L * maxParticles;

    /// <summary>The points an emitter of <paramref name="maxParticles"/> can draw, those of the curves included; <see cref="PointBudget"/> at most.</summary>
    public long GetPointCount(int maxParticles) => GetRibbonCount(maxParticles) * MaxPoints * (Smoothing?.MaxSubdivisions ?? 1);

    /// <summary>The first setting that is not accepted, beginning with its key, or null.</summary>
    internal string GetConfigurationError(int maxParticles)
    {
        long ribbons = GetRibbonCount(maxParticles);
        return !(float.IsFinite(LifetimeSeconds) && LifetimeSeconds > 0f) ? "lifetime_seconds must be finite and greater than zero."
            : !IsFiniteOrZero(MinVertexDistance) ? "min_vertex_distance must be finite and non-negative."
            : MaxPoints is < MinPoints or > MaxPointsLimit ? $"max_points must be from {MinPoints} to {MaxPointsLimit}, but is {MaxPoints}."
            : ribbons * MaxPoints > PointBudget ? $"max_points: {ribbons} ribbons of {MaxPoints} points make {ribbons * MaxPoints} points, above the limit of {PointBudget} for an emitter."
            : !(float.IsFinite(Width) && Width > 0f) ? "width must be finite and greater than zero."
            : WidthOverTrail is not { Count: > 0 } ? "width_over_trail needs at least one key."
            : HasNegativeWidth() ? "width_over_trail cannot have negative values."
            : ColorOverTrail == null ? "color_over_trail is missing."
            : !Enum.IsDefined(TextureMode) ? "texture_mode must be stretch or repeat_per_segment."
            : !Enum.IsDefined(Alignment) ? "alignment must be camera or axis."
            : !(float.IsFinite(WidthAxis.X) && float.IsFinite(WidthAxis.Y) && float.IsFinite(WidthAxis.Z)) ? "width_axis must be finite."
            : WidthAxis == Vector3.Zero ? "width_axis cannot be zero."
            : !IsFiniteOrZero(Jitter) ? "jitter must be finite and non-negative."
            : !IsFiniteOrZero(JitterIntervalSeconds) ? "jitter_interval_seconds must be finite and non-negative."
            : Smoothing?.GetConfigurationError() is { } smoothingError ? $"smoothing.{smoothingError}"
            : GetPointCount(maxParticles) > PointBudget ? $"smoothing.max_subdivisions: {ribbons} ribbons of {MaxPoints} points in {Smoothing.MaxSubdivisions} pieces make {GetPointCount(maxParticles)} points, above the limit of {PointBudget} for an emitter."
            : null;
    }

    private bool HasNegativeWidth()
    {
        foreach (FloatCurveKey key in WidthOverTrail.Keys)
        {
            if (!(key.Value >= 0f))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsFiniteOrZero(float value) => float.IsFinite(value) && value >= 0f;
}
