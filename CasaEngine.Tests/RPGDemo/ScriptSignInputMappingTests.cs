using CasaEngine.Framework.Input;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.RPGDemo.Scripts;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.RPGDemo;

/// <summary>
/// ADR-0180 and ADR-0183: the input mappings of the sign of RPGDemo live in the input manager of the game, which outlives its
/// world, so they are added at the begin of play of the world and taken back at its end of play. They used to be added when
/// the sign entered the world: each return to the default world added five more, and nothing took them back.
/// </summary>
public class ScriptSignInputMappingTests
{
    private static readonly string[] MappingNames = ["Action", "MoveRight", "MoveLeft", "MoveUp", "MoveDown"];

    private static int Count(InputMappingManager manager) => MappingNames.Count(name => manager.Contains(name));

    private static int CountAll(InputMappingManager manager)
    {
        // The manager has no count: the mappings it holds are the five names above, each added once per begin of play.
        var field = typeof(InputMappingManager).GetField("_inputMappings", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(field);
        return ((System.Collections.ICollection)field!.GetValue(manager)!).Count;
    }

    private static World NewWorldWithSign(out InputComponent input)
    {
        var world = RpgDemoLifecycleRig.CreateWorld(out input);
        var sign = new Entity { Name = "sign" };
        sign.SetGameplayProxy(new ScriptSign());
        world.AddEntity(sign);
        world.Update(1f / 60f);
        return world;
    }

    [Fact]
    public void TheSignHoldsFiveMappingsAtTheBeginOfPlay_AndNoneAtTheEnd()
    {
        var world = NewWorldWithSign(out var input);

        // Entering the world takes nothing from the input manager: the mappings belong to the play.
        Assert.Equal(0, CountAll(input.InputMappingManager));

        world.BeginPlay();
        Assert.Equal(5, CountAll(input.InputMappingManager));
        Assert.Equal(5, Count(input.InputMappingManager));

        world.Clear();
        Assert.Equal(0, CountAll(input.InputMappingManager));
    }

    [Fact]
    public void ComingBackToTheWorld_DoesNotPileTheMappingsUp()
    {
        // Two cycles of the same world: the sign is a new entity each time, the input manager of the game is the same.
        var world = NewWorldWithSign(out var input);
        world.BeginPlay();
        Assert.Equal(5, CountAll(input.InputMappingManager));
        world.Clear();
        Assert.Equal(0, CountAll(input.InputMappingManager));

        var sign = new Entity { Name = "sign" };
        sign.SetGameplayProxy(new ScriptSign());
        world.AddEntity(sign);
        world.Update(1f / 60f);
        world.BeginPlay();

        Assert.Equal(5, CountAll(input.InputMappingManager));
        world.Clear();
        Assert.Equal(0, CountAll(input.InputMappingManager));
    }

    [Fact]
    public void TwoSignsOfTheSameWorld_EachTakeBackOnlyTheirOwnMappings()
    {
        var world = NewWorldWithSign(out var input);
        var other = new Entity { Name = "other sign" };
        other.SetGameplayProxy(new ScriptSign());
        world.AddEntity(other);
        world.Update(1f / 60f);

        world.BeginPlay();
        Assert.Equal(10, CountAll(input.InputMappingManager));

        world.Clear();
        Assert.Equal(0, CountAll(input.InputMappingManager));
    }
}
