using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Splines;

/// <summary>
/// A named position with a value, carried by a <see cref="Spline"/> in its local space but attached to no point: changing the
/// points does not move it. Markers keep their order, and names may repeat.
/// </summary>
public readonly record struct SplineMarker(string Name, Vector3 Position, float Value);
