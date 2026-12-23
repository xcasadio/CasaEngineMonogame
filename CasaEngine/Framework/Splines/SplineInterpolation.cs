namespace CasaEngine.Framework.Splines;

/// <summary>How a <see cref="Spline"/> joins its control points. The mode applies to the whole curve.</summary>
public enum SplineInterpolation
{
    /// <summary>Each segment is a straight line.</summary>
    Linear,

    /// <summary>Uniform Catmull-Rom through the points: the exact result of MonoGame's <c>Vector3.CatmullRom</c>.</summary>
    CatmullRom,

    /// <summary>Cubic Bezier, shaped by the tangents of the points.</summary>
    Bezier,
}
