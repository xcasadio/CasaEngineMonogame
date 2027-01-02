using System.Reflection;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>Small results of the world that were wrong: a clear that stopped midway, a component not found, a null world.</summary>
public sealed class WorldClearAndLookupTests
{
    private sealed class FailingOnLeave : EntityComponent
    {
        public override void Detach() => throw new InvalidOperationException("cannot leave");

        public override EntityComponent Clone() => new FailingOnLeave();
    }

    public class NullProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => null;
    }

    private sealed class Marker : TransformComponent
    {
    }

    [Fact]
    public void Clear_RemovesEveryEntity_EvenWhenOneFailsToLeave_AndTheErrorStaysVisible()
    {
        World world = EntityLeavesWorldDetachTests.CreateWorld();
        var roots = new List<EntityLeavesWorldDetachTests.RecordingSceneComponent>();
        for (int index = 0; index < 3; index++)
        {
            var root = new EntityLeavesWorldDetachTests.RecordingSceneComponent();
            var entity = new Entity { Name = "entity" + index, RootComponent = root };
            if (index == 1)
            {
                entity.AddComponent(new FailingOnLeave());
            }

            EditorWorldEditingService.AddEntityReference(world, new EntityReference { AssetId = Guid.Empty, Entity = entity });
            roots.Add(root);
        }

        world.MovementObstacleProbe = DispatchProxy.Create<IMovementObstacleProbe, NullProxy>();

        var exception = Assert.Throws<InvalidOperationException>(world.Clear);
        Assert.Null(world.MovementObstacleProbe);

        Assert.Equal("cannot leave", exception.Message);
        Assert.Empty(world.Entities);
        Assert.Contains(EntityLeavesWorldDetachTests.Detached, roots[2].Calls);
    }

    [Fact]
    public void GetComponent_FindsAComponentUnderAListedSceneComponent()
    {
        var entity = new Entity { Name = "hero", RootComponent = new TransformComponent() };
        var listed = new TransformComponent();
        var marker = new Marker();
        entity.AddComponent(listed);
        listed.AddChildComponent(marker);

        Assert.Same(marker, entity.GetComponent<Marker>());
    }

    [Fact]
    public void SetWorldToLoad_RefusesANullWorld_AtTheCall()
    {
        var rig = new HeadlessGameRig();

        Assert.Throws<ArgumentNullException>(() => rig.Manager.SetWorldToLoad((World)null!));
    }
}
