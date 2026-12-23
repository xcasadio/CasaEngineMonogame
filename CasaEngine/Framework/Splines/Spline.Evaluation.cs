using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Splines;

// Positions and directions, in the local space of the curve.
public sealed partial class Spline
{
    // Far above the rounding of a double sum, far below what the last step of a float parameter before 1 gives.
    private const double RoundingShare = 1e-12;

    /// <summary>
    /// The position at <paramref name="t"/>, in [0, 1], of a segment. In <see cref="SplineInterpolation.CatmullRom"/> it is, bit
    /// for bit, what <see cref="Vector3.CatmullRom(Vector3, Vector3, Vector3, Vector3, float)"/> returns for the point before,
    /// the two points of the segment and the point after. That formula, and the one of <see cref="SplineInterpolation.Linear"/>, do
    /// not always reach the end point exactly at <paramref name="t"/> = 1: for the exact point, read the next segment at 0.
    /// Allocates nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The curve has no such segment, or <paramref name="t"/> is outside [0, 1].</exception>
    public Vector3 EvaluatePosition(int segment, float t) => EvaluatePosition(new SplineLocation(segment, t));

    /// <inheritdoc cref="EvaluatePosition(int, float)"/>
    public Vector3 EvaluatePosition(SplineLocation location)
    {
        ThrowIfNotALocation(location, nameof(location));
        GetSegmentPoints(location.Segment, out int previous, out int start, out int end, out int next);
        float t = location.T;
        switch (_interpolation)
        {
            case SplineInterpolation.Linear:
                return Vector3.Lerp(_points[start].Position, _points[end].Position, t);

            case SplineInterpolation.CatmullRom:
                // Called as it is, never rewritten: a consumer relies on the very same bits (ADR-0391).
                return Vector3.CatmullRom(
                    _points[previous].Position, _points[start].Position, _points[end].Position, _points[next].Position, t);

            default:
                return EvaluateBezier(_points[start], _points[end], t);
        }
    }

    /// <summary>
    /// The derivative of the position, per unit of <see cref="SplineLocation.T"/>: its length is not a speed in units per second.
    /// Allocates nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The place is not on the curve.</exception>
    public Vector3 EvaluateDerivative(SplineLocation location)
    {
        ThrowIfNotALocation(location, nameof(location));
        GetCubic(location.Segment).Derivative(location.T, out double x, out double y, out double z);
        return new Vector3((float)x, (float)y, (float)z);
    }

    /// <summary>
    /// The unit direction of travel. False, with a zero vector, where the derivative is zero: between points at the same place,
    /// or at a Bezier point whose tangent on that side is zero. Allocates nothing.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The place is not on the curve.</exception>
    public bool TryEvaluateDirection(SplineLocation location, out Vector3 direction)
    {
        ThrowIfNotALocation(location, nameof(location));
        var cubic = GetCubic(location.Segment);
        cubic.Derivative(location.T, out double x, out double y, out double z);
        double length = Math.Sqrt(x * x + y * y + z * z);

        // A derivative that cancels leaves the rounding of its terms: that is no direction.
        if (!(length > RoundingShare * cubic.DerivativeScale))
        {
            direction = Vector3.Zero;
            return false;
        }

        direction = new Vector3((float)(x / length), (float)(y / length), (float)(z / length));
        return true;
    }

    // In double, and in the form whose two ends are exactly the two points.
    private static Vector3 EvaluateBezier(in SplinePoint start, in SplinePoint end, float t)
    {
        return new Vector3(
            Axis(start.Position.X, start.TangentOut.X, end.TangentIn.X, end.Position.X, t),
            Axis(start.Position.Y, start.TangentOut.Y, end.TangentIn.Y, end.Position.Y, t),
            Axis(start.Position.Z, start.TangentOut.Z, end.TangentIn.Z, end.Position.Z, t));

        static float Axis(double start, double tangentOut, double tangentIn, double end, double t)
        {
            double s = 1.0 - t;
            return (float)(s * s * s * start + 3.0 * s * s * t * (start + tangentOut) + 3.0 * s * t * t * (end + tangentIn) + t * t * t * end);
        }
    }

    // The segment as a cubic a t³ + b t² + c t + d in double, for what has no exact reference: derivative and length.
    private Cubic GetCubic(int segment)
    {
        GetSegmentPoints(segment, out int previous, out int start, out int end, out int next);
        var from = _points[start];
        var to = _points[end];
        switch (_interpolation)
        {
            case SplineInterpolation.Linear:
                return new Cubic(
                    LinearAxis(from.Position.X, to.Position.X),
                    LinearAxis(from.Position.Y, to.Position.Y),
                    LinearAxis(from.Position.Z, to.Position.Z));

            case SplineInterpolation.CatmullRom:
                var before = _points[previous].Position;
                var after = _points[next].Position;
                return new Cubic(
                    CatmullRomAxis(before.X, from.Position.X, to.Position.X, after.X),
                    CatmullRomAxis(before.Y, from.Position.Y, to.Position.Y, after.Y),
                    CatmullRomAxis(before.Z, from.Position.Z, to.Position.Z, after.Z));

            default:
                return new Cubic(
                    BezierAxis(from.Position.X, from.TangentOut.X, to.TangentIn.X, to.Position.X),
                    BezierAxis(from.Position.Y, from.TangentOut.Y, to.TangentIn.Y, to.Position.Y),
                    BezierAxis(from.Position.Z, from.TangentOut.Z, to.TangentIn.Z, to.Position.Z));
        }

        static CubicAxis LinearAxis(double start, double end) => new(0.0, 0.0, end - start, start);

        static CubicAxis CatmullRomAxis(double before, double start, double end, double after) => new(
            0.5 * (after - before + 3.0 * (start - end)),
            before - start + 2.0 * (end - start) - 0.5 * (after - start),
            0.5 * (end - before),
            start);

        static CubicAxis BezierAxis(double start, double tangentOut, double tangentIn, double end) => new(
            2.0 * (start - end) + 3.0 * (tangentOut - tangentIn),
            3.0 * (end - start + tangentIn - 2.0 * tangentOut),
            3.0 * tangentOut,
            start);
    }

    private readonly record struct CubicAxis(double A, double B, double C, double D)
    {
        public double Position(double t) => ((A * t + B) * t + C) * t + D;

        public double Derivative(double t) => (3.0 * A * t + 2.0 * B) * t + C;

        public double DerivativeScale => 3.0 * Math.Abs(A) + 2.0 * Math.Abs(B) + Math.Abs(C);
    }

    private readonly record struct Cubic(CubicAxis X, CubicAxis Y, CubicAxis Z)
    {
        public double DerivativeScale => Math.Max(X.DerivativeScale, Math.Max(Y.DerivativeScale, Z.DerivativeScale));

        public void Position(double t, out double x, out double y, out double z)
        {
            x = X.Position(t);
            y = Y.Position(t);
            z = Z.Position(t);
        }

        public void Derivative(double t, out double x, out double y, out double z)
        {
            x = X.Derivative(t);
            y = Y.Derivative(t);
            z = Z.Derivative(t);
        }
    }
}
