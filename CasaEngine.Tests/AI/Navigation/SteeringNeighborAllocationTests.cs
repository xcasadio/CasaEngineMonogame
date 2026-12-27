using CasaEngine.EditorServices;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.AI.Navigation;

/// <summary>
/// Audit S25-D11 and D12: the grid reuses its cell lists from one update to the next, and the three neighbourhood
/// behaviours walk the neighbours without boxing an enumerator.
/// </summary>
public sealed class SteeringNeighborAllocationTests
{
    private const float CellSize = UniformGridSteeringSpatialIndex.DefaultCellSize;

    private static Entity AddAgent(World world, string name, float x)
    {
        var entity = new Entity { Name = name, RootComponent = new LightComponent() };
        entity.RootComponent.Position = new Vector3(x, 0f, 0f);
        entity.AddComponent(new SteeringAgentComponent());
        EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
        return entity;
    }

    private static List<SteeringNeighborSnapshot> Query(World world, Entity asker, float x)
    {
        var results = new List<SteeringNeighborSnapshot>();
        world.SpatialServices.SteeringIndex.QueryNeighbors(asker, new Vector3(x, 0f, 0f), 10f, results, out _, out _, out _, out int nonEmptyCellCount);
        Assert.Equal(results.Count > 0 ? 1 : 0, nonEmptyCellCount);
        return results;
    }

    [Fact]
    public void RebuildingTheNeighborGrid_DoesNotAllocateAfterTheFirstUpdate()
    {
        var world = new World { Name = "SteeringAllocationWorld" };
        AddAgent(world, "a", 20f);
        Entity moving = AddAgent(world, "b", 30f);
        var index = world.SpatialServices.SteeringIndex;
        index.PrepareForWorldUpdate();
        moving.RootComponent.Position = new Vector3(20f + 5f * CellSize, 0f, 0f);
        index.PrepareForWorldUpdate();
        moving.RootComponent.Position = new Vector3(20f + 9f * CellSize, 0f, 0f);

        long before = AllocationWindow.Start();
        index.PrepareForWorldUpdate();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void AnEmptiedCell_ReturnsNoNeighbor()
    {
        var world = new World { Name = "SteeringAllocationWorld" };
        var asker = new Entity { Name = "asker" };
        Entity moving = AddAgent(world, "b", 20f);
        var index = world.SpatialServices.SteeringIndex;
        index.PrepareForWorldUpdate();
        Assert.Same(moving, Assert.Single(Query(world, asker, 20f)).Entity);

        moving.RootComponent.Position = new Vector3(20f + 5f * CellSize, 0f, 0f);
        index.PrepareForWorldUpdate();

        Assert.Empty(Query(world, asker, 20f));
        Assert.Same(moving, Assert.Single(Query(world, asker, 20f + 5f * CellSize)).Entity);
    }

    public static TheoryData<string> Behaviors => new() { "separation", "alignment", "cohesion" };

    [Theory]
    [MemberData(nameof(Behaviors))]
    public void ANeighborhoodBehavior_DoesNotAllocateAfterTheFirstEvaluation(string kind)
    {
        var world = new World { Name = "SteeringAllocationWorld" };
        Entity first = AddAgent(world, "a", 20f);
        AddAgent(world, "b", 30f);
        SteeringAgentComponent agent = first.GetComponent<SteeringAgentComponent>();
        agent.RefreshKinematics();
        SteeringBehaviorRuntime behavior = kind switch
        {
            "separation" => new SeparationSteeringBehaviorRuntime(),
            "alignment" => new AlignmentSteeringBehaviorRuntime(),
            _ => new CohesionSteeringBehaviorRuntime(),
        };
        Vector3 warmUp = behavior.Evaluate(agent.Kinematics, agent, 0.016f);

        long before = AllocationWindow.Start();
        Vector3 force = behavior.Evaluate(agent.Kinematics, agent, 0.016f);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0L, allocated);
        Assert.Equal(warmUp, force);
        Assert.Single(agent.FindNeighborSnapshots(120f));
    }
}
