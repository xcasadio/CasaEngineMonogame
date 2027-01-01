namespace CasaEngine.Framework.Particles.Authoring;

internal static class CurveMath
{
    /// <summary><paramref name="value"/> kept between 0 and 1; 0 for a NaN or an infinity.</summary>
    public static float Clamp01(float value)
        => float.IsFinite(value) ? Microsoft.Xna.Framework.MathHelper.Clamp(value, 0.0f, 1.0f) : 0.0f;
}
