namespace CasaEngine.Engine.Physics;

/// <summary>
/// How <see cref="TriangleMeshCollisionField.TrySampleNearestGround"/> breaks a tie between floors at the same distance from
/// the height (ADR-0326, ADR-0332).
/// </summary>
public enum NearestGroundTieBreak
{
    /// <summary>The floor below the height wins, then the lowest triangle index (ADR-0326). Default.</summary>
    BelowThenLowestIndex = 0,

    /// <summary>
    /// The order of the triangles in the mesh decides, above or below: among ordinary candidates the first one wins; when only
    /// fallback triangles touched on their fallback edge remain, the last one wins (ADR-0332).
    /// </summary>
    TriangleOrder = 1,
}
