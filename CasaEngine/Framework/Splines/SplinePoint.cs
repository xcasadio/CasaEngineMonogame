using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Splines;

/// <summary>
/// A control point of a <see cref="Spline"/>. The tangents are offsets from <see cref="Position"/>; only
/// <see cref="SplineInterpolation.Bezier"/> reads them, the other modes keep them without effect.
/// </summary>
/// <remarks>The equality operators compare numbers (0 equals -0); <see cref="Spline.ContentEquals"/> compares bits.</remarks>
public readonly record struct SplinePoint(Vector3 Position, Vector3 TangentIn, Vector3 TangentOut)
{
    /// <summary>A point without tangents.</summary>
    public SplinePoint(Vector3 position)
        : this(position, Vector3.Zero, Vector3.Zero)
    {
    }
}
