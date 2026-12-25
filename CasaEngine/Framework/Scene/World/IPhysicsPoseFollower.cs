namespace CasaEngine.Framework.Scene.World;

/// <summary>Something posed from an entity during the update of a world, posed again once the physics has stepped (ADR-0499).</summary>
internal interface IPhysicsPoseFollower
{
    void FollowPhysicsPose();

    /// <summary>
    /// The entities <paramref name="translated"/> were shifted by <paramref name="offset"/> since it was queued: the positions
    /// kept for <see cref="FollowPhysicsPose"/> are shifted with a camera that is one of them.
    /// </summary>
    void OnShifted(IReadOnlySet<Scene.Entities.Entity> translated, Microsoft.Xna.Framework.Vector3 offset);
}
