using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools.Internal;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Remote;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.DebugTools;

/// <summary>Changing a value of a running game, from the inspector and from a remote client, without saving anything.</summary>
public sealed class LiveEntityEditTests
{
    [Fact]
    public void TheCommand_ChangesTheValueOfTheRunningEntity()
    {
        var world = WorldWith(out var entity);

        var response = SetLive(world, entity, "LocalPosition", new[] { 1f, 2f, 3f });

        Assert.Null(response.Error);
        Assert.Equal(new Vector3(1f, 2f, 3f), ((SceneComponent)entity.RootComponent!).LocalPosition);
    }

    [Fact]
    public void AForbiddenProperty_AndAValueOfAnotherType_AreRefused()
    {
        var world = WorldWith(out var entity);

        Assert.Contains("not an editable property", SetLive(world, entity, "Owner", "x").Error!.Message);
        Assert.Contains("expects", SetLive(world, entity, "LocalPosition", 3).Error!.Message);
    }

    [Fact]
    public void WhereTheGameDoesNotRun_TheCommandIsRefused()
    {
        var world = WorldWith(out var entity);

        var response = SetLive(world, entity, "LocalPosition", new[] { 1f, 2f, 3f }, whyNotLive: "Only during Play.");

        Assert.Equal("Only during Play.", response.Error!.Message);
        Assert.Equal(Vector3.Zero, ((SceneComponent)entity.RootComponent!).LocalPosition);
    }

    [Fact]
    public void TheCommand_IsMarkedAsAChange()
    {
        var registry = new RemoteCommandRegistry();
        RemoteEntityCommands.Register(registry, () => null, () => null, refusesUnknownArguments: true);

        Assert.True(registry.TryGet("entity.set_live", out var command));
        Assert.False(command.ReadOnly);
    }

    [Fact]
    public void TheInspector_OffersToChangeTheValues_OfAWorldThatIsPlayed_Only()
    {
        Assert.True(IsChangeable(GameplayExecutionPolicies.Runtime));
        Assert.False(IsChangeable(GameplayExecutionPolicies.EditorPreview));
    }

    private static bool IsChangeable(GameplayExecutionPolicy policy)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop(800, 600);
        var window = new MGWindow(desktop, 0, 0, 500, 560);
        var world = WorldWith(out var entity);
        world.ExecutionPolicyOverride = policy;
        var panel = new EntityInspectorPanel(window, () => world);
        window.SetContent(panel.Root);
        desktop.Windows.Add(window);
        panel.Update();
        panel.Select(entity.Id);

        var property = panel.Inspector.Tree.Roots
            .SelectMany(node => node.Children)
            .Single(node => node.Name == "LocalPosition")
            .Property;
        return property is IInspectorProperty<Vector3>;
    }

    private static World WorldWith(out Entity entity)
    {
        var world = new World { Name = "Level" };
        entity = new Entity { Name = "Cart", RootComponent = new StaticModelComponent() };
        world.AddEntity(entity);
        world.EnterPendingEntities();
        return world;
    }

    private static RemoteResponse SetLive(World world, Entity entity, string property, object value, string? whyNotLive = null)
    {
        var registry = new RemoteCommandRegistry();
        RemoteEntityCommands.Register(registry, () => world, () => whyNotLive, refusesUnknownArguments: true);
        var dispatcher = new RemoteDispatcher(registry);
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 1,
            Method = "entity.set_live",
            Params = RemoteMessageCodec.ToElement(new
            {
                entity_id = entity.Id,
                component_id = entity.RootComponent!.Id,
                property,
                value,
            }),
        });
        dispatcher.Enqueue(call);
        dispatcher.Pump();
        return call.Completion.Result;
    }
}
