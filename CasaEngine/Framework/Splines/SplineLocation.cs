namespace CasaEngine.Framework.Splines;

/// <summary>
/// A place on a <see cref="Spline"/>: a segment in [0, <see cref="Spline.SegmentCount"/>) and a parameter in [0, 1] along it.
/// The two are kept apart because their sum in a single <c>float</c> would lose bits of <paramref name="T"/>.
/// </summary>
public readonly record struct SplineLocation(int Segment, float T);
