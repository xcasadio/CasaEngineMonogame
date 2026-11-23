using CasaEngine.Framework.Scene.Entities;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// Enters an entity in a world the way the engine does, without a world list: every component is initialized with the
/// world, then the entry completes, which makes the entity active and raises <c>OnEnable</c> on its components (ADR-0164).
/// Tests of the collision components use it where they used to call <c>InitializeWithWorld</c> on the component alone,
/// which no longer builds any body (ADR-0166: the bodies are <c>OnEnable</c>'s).
/// </summary>
internal static class ManualEntityEntry
{
    public static void Enter(Entity entity, World world)
    {
        entity.InitializeWithWorld(world);
        entity.CompleteEntry();
    }

    /// <summary>The exit of an entity that is not in a world list: the components get <c>OnDisable</c>, then <c>Detach</c>.</summary>
    public static void Leave(Entity entity)
    {
        entity.BeginLeaving();
        entity.RootComponent?.Detach();
    }
}
