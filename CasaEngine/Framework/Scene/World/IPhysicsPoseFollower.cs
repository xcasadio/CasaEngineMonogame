namespace CasaEngine.Framework.Scene.World;

/// <summary>Something posed from an entity during the update of a world, posed again once the physics has stepped (ADR-0499).</summary>
internal interface IPhysicsPoseFollower
{
    void FollowPhysicsPose();
}
