using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.RenderGroups;

/// <summary>
/// A tint of the modulation colour of a surface (ADR-0296, ADR-0436): <c>texel * lerp(modulation, Color, Amount)</c>, in display
/// colours. An amount of 0 changes nothing. An amount of 1 gives <c>texel * Color</c>: the texture stays visible, except on black.
/// </summary>
/// <param name="Color">The target of the modulation colour; its components are 0 or more, with no upper bound.</param>
/// <param name="Amount">How far the modulation colour goes towards <paramref name="Color"/>, from 0 to 1.</param>
public readonly record struct RenderGroupTint(Vector3 Color, float Amount)
{
    /// <summary>The tint that changes nothing.</summary>
    public static readonly RenderGroupTint None = new(Vector3.One, 0f);

    /// <summary>True when the tint changes nothing.</summary>
    public bool IsNone => Amount <= 0f;

    /// <summary>
    /// The single tint equal to this one followed by <paramref name="next"/>: <c>lerp(lerp(m, a), b)</c> for every modulation
    /// colour <c>m</c>. A tint followed or preceded by one that changes nothing is returned as it is.
    /// </summary>
    public RenderGroupTint Then(in RenderGroupTint next)
    {
        if (next.IsNone)
        {
            return IsNone ? None : this;
        }

        if (IsNone || next.Amount >= 1f)
        {
            return next;
        }

        float kept = Amount * (1f - next.Amount);
        float amount = kept + next.Amount;
        return new RenderGroupTint((Color * kept + next.Color * next.Amount) / amount, amount);
    }

    /// <summary>
    /// A tint with values every surface accepts, with the rule of the base tint of a skinned mesh (ADR-0296): a component of the
    /// colour below 0 or not finite becomes 0, the amount is clamped to 0..1 and an amount that is not a number becomes 0.
    /// </summary>
    public static RenderGroupTint Sanitize(Vector3 color, float amount)
    {
        return new RenderGroupTint(
            new Vector3(SanitizeComponent(color.X), SanitizeComponent(color.Y), SanitizeComponent(color.Z)),
            float.IsNaN(amount) ? 0f : Math.Clamp(amount, 0f, 1f));
    }

    private static float SanitizeComponent(float value) => float.IsFinite(value) ? Math.Max(value, 0f) : 0f;
}
