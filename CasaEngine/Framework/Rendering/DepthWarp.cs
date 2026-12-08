using CasaEngine.Framework.Rendering.Environment;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// The camera and the warp constants of one view, as the shaders receive them (ADR-0289). <see cref="Strength"/> is 0 when
/// the warp is disabled, which makes <see cref="DepthWarp.Apply"/> the identity.
/// </summary>
public readonly record struct DepthWarpView(Vector3 Eye, Vector3 Forward, float PivotHeight, float Strength)
{
    /// <summary>The neutral view: no warp whatever the position.</summary>
    public static DepthWarpView Neutral => new(Vector3.Zero, Vector3.Forward, 0.0f, 0.0f);

    /// <summary>
    /// Builds the view from the resolved environment and the camera of the view. <paramref name="forward"/> is the unit
    /// direction the camera looks along.
    /// </summary>
    public static DepthWarpView Create(in ResolvedEnvironmentSettings environment, Vector3 eye, Vector3 forward)
    {
        return new DepthWarpView(
            eye,
            forward,
            environment.DepthWarpPivotHeight,
            environment.DepthWarpEnabled ? environment.DepthWarpStrength : 0.0f);
    }
}

/// <summary>
/// Render-only depth-based height warp: <c>y' = y0 + (y - y0) * clamp(1 - k * d, 0, 1)</c>, where <c>d</c> is the view depth
/// of the position before the warp, measured from the eye along the camera forward axis (ADR-0289). The shaders apply the
/// same formula; this helper is the C# reference for the code that has to place something at the warped position (a lens
/// flare source, the culling volume) and for the tests.
/// </summary>
public static class DepthWarp
{
    /// <summary>The factor that scales the height above the pivot for a given view depth: 1 at depth 0, 0 from depth 1/k.</summary>
    public static float HeightScale(float depth, float strength)
    {
        return Math.Clamp(1.0f - strength * depth, 0.0f, 1.0f);
    }

    /// <summary>The view depth of <paramref name="position"/> before the warp: its distance from the eye along the forward axis.</summary>
    public static float Depth(Vector3 position, in DepthWarpView view)
    {
        return Vector3.Dot(position - view.Eye, view.Forward);
    }

    /// <summary>The altitude shift <c>y' - y</c> of <paramref name="position"/>: the term the shaders add to the clip position.</summary>
    public static float DeltaY(Vector3 position, in DepthWarpView view)
    {
        float scale = HeightScale(Depth(position, in view), view.Strength);
        return (view.PivotHeight - position.Y) * (1.0f - scale);
    }

    /// <summary>The position the renderer draws <paramref name="position"/> at. Only <c>y</c> changes.</summary>
    public static Vector3 Apply(Vector3 position, in DepthWarpView view)
    {
        position.Y += DeltaY(position, in view);
        return position;
    }
}
