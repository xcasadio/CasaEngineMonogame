using CasaEngine.Framework.Rendering.Environment;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// The camera and the warp constants of one view, as the shaders receive them (ADR-0322). <see cref="Strength"/> is 0 when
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

    /// <summary>The warp of the view of <paramref name="frame"/>: its camera, with the settings of its environment.</summary>
    public static DepthWarpView Create(in RenderFrame frame)
    {
        ResolvedEnvironmentSettings environment = frame.Environment;
        return Create(in environment, frame.CameraPosition, DepthWarpShaderBinder.GetCameraForward(frame.View));
    }

    /// <summary>True when the warp moves something: a positive strength (it is 0 when the warp is disabled).</summary>
    public bool IsActive => Strength > 0.0f;
}

/// <summary>
/// Render-only depth-based height warp: <c>y' = y0 + (y - y0) * clamp(1 - k * d, 0, 1)</c>, where <c>d</c> is the view depth
/// of the position before the warp, measured from the eye along the camera forward axis (ADR-0322). The shaders apply the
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

    /// <summary>Half-height of the culling volume of <see cref="GetCullingBounds"/>: far beyond any altitude a world holds.</summary>
    private const float CullingLimit = 1.0e18f;

    /// <summary>
    /// The box an entity must touch to be drawn in a view whose frustum is <paramref name="frustum"/> once the warp is active.
    /// The warp only moves a point along <c>y</c>, so a point drawn inside the frustum has the <c>x</c> and <c>z</c> it
    /// is stored with: the box is the horizontal extent of the frustum. Its height is unbounded because the warp is
    /// not invertible: from the depth <c>1 / k</c> every height collapses onto the pivot, and a camera that looks up
    /// folds the heights above it, so no height can be excluded from the frustum alone. The culling is thus only
    /// horizontal while the warp is active, and exact (the frustum) otherwise. A frustum with a corner that is not finite
    /// (an infinite far plane) gives a box unbounded on every axis. <paramref name="corners"/> is scratch of
    /// <see cref="BoundingFrustum.CornerCount"/> corners, so that nothing is allocated.
    /// </summary>
    public static BoundingBox GetCullingBounds(BoundingFrustum frustum, Vector3[] corners)
    {
        ArgumentNullException.ThrowIfNull(frustum);
        ArgumentNullException.ThrowIfNull(corners);

        frustum.GetCorners(corners);

        var min = new Vector3(float.MaxValue, 0.0f, float.MaxValue);
        var max = new Vector3(float.MinValue, 0.0f, float.MinValue);
        for (int i = 0; i < BoundingFrustum.CornerCount; i++)
        {
            Vector3 corner = corners[i];
            if (!float.IsFinite(corner.X) || !float.IsFinite(corner.Y) || !float.IsFinite(corner.Z))
            {
                return new BoundingBox(new Vector3(-CullingLimit), new Vector3(CullingLimit));
            }

            min.X = Math.Min(min.X, corner.X);
            min.Z = Math.Min(min.Z, corner.Z);
            max.X = Math.Max(max.X, corner.X);
            max.Z = Math.Max(max.Z, corner.Z);
        }

        min.Y = -CullingLimit;
        max.Y = CullingLimit;
        return new BoundingBox(min, max);
    }

    /// <summary>The position the renderer draws <paramref name="position"/> at. Only <c>y</c> changes.</summary>
    public static Vector3 Apply(Vector3 position, in DepthWarpView view)
    {
        position.Y += DeltaY(position, in view);
        return position;
    }
}
