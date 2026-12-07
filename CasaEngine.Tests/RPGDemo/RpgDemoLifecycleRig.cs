using System.Reflection;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Input;
using CasaEngine.Tests.Application;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.RPGDemo;

/// <summary>A world of a game that has no device (the constructor of the game is skipped, see <see cref="EntityLeavesWorldDetachTests.CreateWorld"/>),
/// that runs begin and end of play as a game does, and that carries a real input component: what the scripts of RPGDemo read.</summary>
internal static class RpgDemoLifecycleRig
{
    public static World CreateWorld(out InputComponent inputComponent)
    {
        var world = EntityLeavesWorldDetachTests.CreateWorld();

        // The real component, as the game makes it: the one that holds the input mapping manager the scripts add their mappings to.
        inputComponent = new InputComponent(world.Game);
        var field = typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.InputComponent)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(world.Game, inputComponent);

        // Clear (the end of play of the world) releases the physics context of the world through the physics system of the game.
        var physicsField = typeof(CasaEngineGame).GetField($"<{nameof(CasaEngineGame.PhysicsSystemComponent)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(physicsField);
        physicsField!.SetValue(world.Game, new PhysicsSystemComponent(world.Game));
        return world;
    }
}
