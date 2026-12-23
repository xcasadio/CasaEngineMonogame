using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>
/// The dissolve of a skinned mesh component (ADR-0386): a value noise fixed to the body, read at the bind position, is compared with
/// <see cref="Amount"/>. Under it the pixel is rejected in every pass that draws the surface (colour, nearest layer depth, shadow, scene
/// depth); in the band [<see cref="Amount"/>, <see cref="Amount"/> + <see cref="EdgeWidth"/>) the colour passes paint
/// <see cref="EdgeColor"/>, neither lit nor tinted. An amount of 0 changes nothing; an amount of 1 rejects the whole body.
/// </summary>
public readonly struct SkinnedDissolve : IEquatable<SkinnedDissolve>
{
    /// <summary>The number of noise cells along the largest dimension of the bind box of the model, by default.</summary>
    public const float DefaultNoiseCells = 8.0f;

    /// <summary>The span, in noise cells, of the offset a seed gives the noise.</summary>
    private const float SeedOffsetSpan = 64.0f;

    /// <summary>No dissolve: an amount of 0 and the default values.</summary>
    public static readonly SkinnedDissolve None = new(0.0f, Vector3.One, 0.0f, DefaultNoiseCells, 0u);

    /// <summary>
    /// The values are brought into their bounds as the component brings them: <paramref name="amount"/> and <paramref name="edgeWidth"/>
    /// clamped to [0, 1] with a NaN taken as 0; each component of <paramref name="edgeColor"/> brought to 0 or more, with no upper
    /// bound, a non-finite one taken as 0.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="noiseCells"/> is not a finite number above 0.</exception>
    public SkinnedDissolve(float amount, Vector3 edgeColor, float edgeWidth, float noiseCells, uint seed)
    {
        ValidateNoiseCells(noiseCells);
        Amount = NormalizeUnit(amount);
        EdgeColor = NormalizeColor(edgeColor);
        EdgeWidth = NormalizeUnit(edgeWidth);
        NoiseCells = noiseCells;
        Seed = seed;
    }

    /// <summary>From 0 (no dissolve) to 1 (the whole body rejected).</summary>
    public float Amount { get; }

    /// <summary>The colour of the edge band, a display colour; above 1 allowed.</summary>
    public Vector3 EdgeColor { get; }

    /// <summary>The width of the edge band, in noise values, from 0 (no band) to 1.</summary>
    public float EdgeWidth { get; }

    /// <summary>The number of noise cells along the largest dimension of the bind box of the model.</summary>
    public float NoiseCells { get; }

    /// <summary>The seed of the noise: the same seed gives the same dissolve.</summary>
    public uint Seed { get; }

    /// <summary>Throws when <paramref name="noiseCells"/> is not a finite number above 0.</summary>
    internal static void ValidateNoiseCells(float noiseCells)
    {
        if (!float.IsFinite(noiseCells) || noiseCells <= 0.0f)
        {
            throw new ArgumentOutOfRangeException(nameof(noiseCells), noiseCells, "The dissolve noise cells must be a finite number above 0.");
        }
    }

    internal static float NormalizeUnit(float value) => float.IsNaN(value) ? 0.0f : Math.Clamp(value, 0.0f, 1.0f);

    internal static Vector3 NormalizeColor(Vector3 value) => new(NormalizeComponent(value.X), NormalizeComponent(value.Y), NormalizeComponent(value.Z));

    private static float NormalizeComponent(float value) => float.IsFinite(value) ? Math.Max(value, 0.0f) : 0.0f;

    /// <summary>
    /// The <c>SkinnedDissolveNoise</c> constant of the shader for a model whose bind box has <paramref name="bindLargestDimension"/> as its
    /// largest dimension: (scale, offset xyz), the noise position being the bind position times the scale plus the offset. A model without
    /// extent gets a scale of 0 (one noise value for the whole body).
    /// </summary>
    internal Vector4 GetShaderNoise(float bindLargestDimension)
    {
        float cells = NoiseCells > 0.0f ? NoiseCells : DefaultNoiseCells;
        float scale = bindLargestDimension > 0.0f && float.IsFinite(bindLargestDimension) ? cells / bindLargestDimension : 0.0f;
        uint seedBase = Seed * 3u;
        return new Vector4(
            scale,
            ToUnit(seedBase) * SeedOffsetSpan,
            ToUnit(seedBase + 1u) * SeedOffsetSpan,
            ToUnit(seedBase + 2u) * SeedOffsetSpan);
    }

    /// <summary>An integer hash of 32 bits (the "lowbias32" finalizer of C. Wellons, public domain), mapped to [0, 1) on 24 bits.</summary>
    private static float ToUnit(uint value)
    {
        value ^= value >> 16;
        value *= 0x7feb352du;
        value ^= value >> 15;
        value *= 0x846ca68bu;
        value ^= value >> 16;
        return (value >> 8) * (1.0f / 16777216.0f);
    }

    public bool Equals(SkinnedDissolve other)
        => Amount.Equals(other.Amount) && EdgeColor.Equals(other.EdgeColor) && EdgeWidth.Equals(other.EdgeWidth)
            && NoiseCells.Equals(other.NoiseCells) && Seed == other.Seed;

    public override bool Equals(object obj) => obj is SkinnedDissolve other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Amount, EdgeColor, EdgeWidth, NoiseCells, Seed);

    public static bool operator ==(SkinnedDissolve left, SkinnedDissolve right) => left.Equals(right);

    public static bool operator !=(SkinnedDissolve left, SkinnedDissolve right) => !left.Equals(right);
}
