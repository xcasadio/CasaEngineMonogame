namespace CasaEngine.Framework.Splines;

/// <summary>
/// A named part of a <see cref="Spline"/>, both ends included: a tunnel, a bridge. Names may repeat and ranges may overlap. On a
/// closed curve, a range whose end comes before its start passes through the junction; on an open curve it holds nothing.
/// </summary>
public readonly record struct SplineRange(string Name, SplineLocation Start, SplineLocation End);
