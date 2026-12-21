namespace CasaEngine.Framework.Rendering.Environment;

/// <summary>
/// How the distance between the eye and a surface becomes a fog amount (ADR-0321).
/// </summary>
public enum FogMode
{
    /// <summary>No fog. The default, and the only value that leaves every image unchanged.</summary>
    Off,

    /// <summary>The fog grows linearly from 0 at <see cref="FogSettings.Start"/> to its maximum at <see cref="FogSettings.End"/>.</summary>
    Linear,

    /// <summary>The fog follows <c>1 - exp(-density * distance)</c>.</summary>
    Exponential,

    /// <summary>The fog follows <c>1 - exp(-(density * distance)^2)</c>.</summary>
    ExponentialSquared,
}
