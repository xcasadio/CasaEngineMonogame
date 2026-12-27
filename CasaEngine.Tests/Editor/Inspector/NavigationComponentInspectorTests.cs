using CasaEngine.Editor.Controls.ComponentEditors;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>The inspector shows the ends of a wall and the settings of the agents; each edit is one history entry and is saved.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class NavigationComponentInspectorTests : IDisposable
{
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.World, "navigation-inspector-tests");

    public NavigationComponentInspectorTests()
    {
        EditorHistoryService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EditorHistoryService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
    }

    private static EditorHistoryStack Stack => EditorHistoryService.Current.GetOrCreate(Context);

    private static InspectorTree Build(EntityComponent component)
        => ComponentEditorRegistry.Create(null, component, historyContext: Context).BuildTree();

    private static void Edit<T>(InspectorTree tree, string id, Func<T> read, T value)
    {
        Assert.True(tree.TryFind(id, out InspectorNode node), id);
        var property = Assert.IsAssignableFrom<IInspectorProperty<T>>(node.Property);
        T previous = read();
        Assert.NotEqual(previous, value);

        Assert.True(property.TrySetValue(value), id);
        Assert.Equal(value, read());
        Stack.Undo();
        Assert.Equal(previous, read());
        Stack.Redo();
        Assert.Equal(value, read());
    }

    private static T Reload<T>(T component) where T : EntityComponent
    {
        var entity = new Entity();
        entity.AddComponent(component);
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        return (T)ElementFactory.Load<EntityComponent>((JObject)node["components"]![0]!);
    }

    [Fact]
    public void TheEndsAndTheThicknessOfAWall()
    {
        var wall = new SteeringWallComponent();
        InspectorTree tree = Build(wall);

        Edit(tree, "Properties/LocalStart", () => wall.LocalStart, new Vector2(-4f, 1f));
        Edit(tree, "Properties/LocalEnd", () => wall.LocalEnd, new Vector2(6f, 2f));
        Edit(tree, "Properties/Thickness", () => wall.Thickness, 3f);

        SteeringWallComponent copy = Reload(wall);
        Assert.Equal((new Vector2(-4f, 1f), new Vector2(6f, 2f), 3f), (copy.LocalStart, copy.LocalEnd, copy.Thickness));
    }

    [Fact]
    public void TheRadiusOfAnObstacle()
    {
        var obstacle = new SteeringObstacleComponent();

        Edit(Build(obstacle), "Properties/Radius", () => obstacle.Radius, 3f);

        Assert.Equal(3f, Reload(obstacle).Radius);
    }

    [Fact]
    public void TheSevenSettingsOfASteeringAgent()
    {
        var agent = new SteeringAgentComponent();
        SteeringAgentSettings settings = agent.Settings;
        InspectorTree tree = Build(agent);

        Edit(tree, "Steering/Mass", () => settings.Mass, 2f);
        Edit(tree, "Steering/MaxSpeed", () => settings.MaxSpeed, 5f);
        Edit(tree, "Steering/MaxForce", () => settings.MaxForce, 7f);
        Edit(tree, "Steering/MaxTurnRate", () => settings.MaxTurnRate, 9f);
        Edit(tree, "Steering/OutputMode", () => settings.OutputMode, SteeringOutputMode.DesiredVelocity);
        Edit(tree, "Steering/UsePrioritizedAccumulation", () => settings.UsePrioritizedAccumulation, true);
        Edit(tree, "Steering/NeighborhoodParticipationMask", () => settings.NeighborhoodParticipationMask, 5u);

        SteeringAgentSettings copy = Reload(agent).Settings;
        Assert.Equal((2f, 5f, 7f, 9f), (copy.Mass, copy.MaxSpeed, copy.MaxForce, copy.MaxTurnRate));
        Assert.Equal((SteeringOutputMode.DesiredVelocity, true, 5u), (copy.OutputMode, copy.UsePrioritizedAccumulation, copy.NeighborhoodParticipationMask));
    }

    [Fact]
    public void TheDistanceTheFlagAndTheQueryOfANavigationAgent()
    {
        var agent = new NavigationAgentComponent();
        NavigationQuery query = agent.Query;
        NavigationAgentSettings size = query.AgentSettings;
        InspectorTree tree = Build(agent);

        Edit(tree, "Properties/StoppingDistance", () => agent.StoppingDistance, 0.75f);
        Edit(tree, "Properties/AutoRequestPathOnUpdate", () => agent.AutoRequestPathOnUpdate, false);
        Edit(tree, "Path query/LayerMask", () => query.LayerMask, NavigationLayerMask.Ground);
        Edit(tree, "Path query/AllowDiagonalMovement", () => query.AllowDiagonalMovement, true);
        Edit(tree, "Path query/PreventDiagonalCornerCutting", () => query.PreventDiagonalCornerCutting, false);
        Edit(tree, "Path agent/Radius", () => size.Radius, 1f);
        Edit(tree, "Path agent/Height", () => size.Height, 4f);
        Edit(tree, "Path agent/MaxSpeed", () => size.MaxSpeed, 6f);
        Edit(tree, "Path agent/LayerMask", () => size.LayerMask, NavigationLayerMask.Water);

        NavigationAgentComponent copy = Reload(agent);
        Assert.Equal((0.75f, false), (copy.StoppingDistance, copy.AutoRequestPathOnUpdate));
        Assert.Equal((NavigationLayerMask.Ground, true, false), (copy.Query.LayerMask, copy.Query.AllowDiagonalMovement, copy.Query.PreventDiagonalCornerCutting));
        NavigationAgentSettings copied = copy.Query.AgentSettings;
        Assert.Equal((1f, 4f, 6f, NavigationLayerMask.Water), (copied.Radius, copied.Height, copied.MaxSpeed, copied.LayerMask));
    }
}
