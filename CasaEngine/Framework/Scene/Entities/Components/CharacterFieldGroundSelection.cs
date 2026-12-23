namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Which floor of a stacked <see cref="CasaEngine.Engine.Physics.TriangleMeshCollisionField"/> the corners of the footprint
/// take, in <see cref="CharacterFieldMoveMode.Footprint"/> mode (ADR-0326).
/// </summary>
public enum CharacterFieldGroundSelection
{
    /// <summary>The nearest floor at or below the probe, which starts one step height above the foot: the behaviour of before.</summary>
    AtOrBelowProbe = 0,

    /// <summary>
    /// The floor nearest to the foot, at most one step height above it and with no limit below it
    /// (<see cref="CasaEngine.Engine.Physics.TriangleMeshCollisionField.TrySampleNearestGround"/>). Only in
    /// <see cref="CharacterFieldMoveMode.Footprint"/> mode on a triangle field; elsewhere it has no effect and says so once in
    /// the log.
    /// </summary>
    NearestToFoot = 1,
}
