using CasaEngine.EditorServices;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Serialization;

public class NavigationComponentSerializationTests
{
    private static JObject Save(EntityComponent component)
    {
        var entity = new Entity();
        entity.AddComponent(component);
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        return (JObject)node["components"]![0]!;
    }

    private static T Reload<T>(T component) where T : EntityComponent
        => (T)ElementFactory.Load<EntityComponent>(Save(component));

    private static T ReloadAndClone<T>(T component) where T : EntityComponent
        => (T)Reload(component).Clone();

    [Fact]
    public void Obstacle_KeepsItsRadius()
    {
        var copy = ReloadAndClone(new SteeringObstacleComponent { Radius = 3f });

        Assert.Equal(3f, copy.Radius);
    }

    [Fact]
    public void Wall_KeepsItsEndsAndThickness()
    {
        var copy = ReloadAndClone(new SteeringWallComponent
        {
            LocalStart = new Vector2(-4f, 1f),
            LocalEnd = new Vector2(6f, 2f),
            Thickness = 3f,
        });

        Assert.Equal(new Vector2(-4f, 1f), copy.LocalStart);
        Assert.Equal(new Vector2(6f, 2f), copy.LocalEnd);
        Assert.Equal(3f, copy.Thickness);
    }

    [Fact]
    public void SteeringAgent_KeepsItsSettings()
    {
        var agent = new SteeringAgentComponent();
        agent.Settings.Mass = 2f;
        agent.Settings.MaxSpeed = 5f;
        agent.Settings.MaxForce = 7f;
        agent.Settings.MaxTurnRate = 9f;
        agent.Settings.OutputMode = SteeringOutputMode.DesiredVelocity;
        agent.Settings.UsePrioritizedAccumulation = true;
        agent.Settings.NeighborhoodParticipationMask = 5u;

        var settings = ReloadAndClone(agent).Settings;

        Assert.Equal(2f, settings.Mass);
        Assert.Equal(5f, settings.MaxSpeed);
        Assert.Equal(7f, settings.MaxForce);
        Assert.Equal(9f, settings.MaxTurnRate);
        Assert.Equal(SteeringOutputMode.DesiredVelocity, settings.OutputMode);
        Assert.True(settings.UsePrioritizedAccumulation);
        Assert.Equal(5u, settings.NeighborhoodParticipationMask);
    }

    [Fact]
    public void NavigationAgent_KeepsItsDistanceFlagAndQuery()
    {
        var agent = new NavigationAgentComponent
        {
            StoppingDistance = 0.75f,
            AutoRequestPathOnUpdate = false,
            Query = new NavigationQuery
            {
                LayerMask = NavigationLayerMask.Ground | NavigationLayerMask.Water,
                AllowDiagonalMovement = true,
                PreventDiagonalCornerCutting = false,
                AgentSettings = new NavigationAgentSettings
                {
                    Radius = 1f,
                    Height = 4f,
                    MaxSpeed = 8f,
                    LayerMask = NavigationLayerMask.Flying,
                },
            },
        };

        var copy = ReloadAndClone(agent);

        Assert.Equal(0.75f, copy.StoppingDistance);
        Assert.False(copy.AutoRequestPathOnUpdate);
        Assert.Equal(NavigationLayerMask.Ground | NavigationLayerMask.Water, copy.Query.LayerMask);
        Assert.True(copy.Query.AllowDiagonalMovement);
        Assert.False(copy.Query.PreventDiagonalCornerCutting);
        Assert.Equal(1f, copy.Query.AgentSettings.Radius);
        Assert.Equal(4f, copy.Query.AgentSettings.Height);
        Assert.Equal(8f, copy.Query.AgentSettings.MaxSpeed);
        Assert.Equal(NavigationLayerMask.Flying, copy.Query.AgentSettings.LayerMask);
    }

    [Fact]
    public void NavigationDriver_KeepsItsOptions()
    {
        var copy = ReloadAndClone(new CharacterControllerNavigationDriverComponent
        {
            AutoSetControlMode = false,
            ControlMode = CharacterControlMode.Script,
            RestoreControlModeOnComplete = false,
        });

        Assert.False(copy.AutoSetControlMode);
        Assert.Equal(CharacterControlMode.Script, copy.ControlMode);
        Assert.False(copy.RestoreControlModeOnComplete);
    }

    [Fact]
    public void SteeringBridge_KeepsItsOptions()
    {
        var copy = ReloadAndClone(new CharacterControllerSteeringBridgeComponent
        {
            AutoSetControlMode = false,
            ControlMode = CharacterControlMode.Script,
            SteeringUsesXYPlane = false,
            StopWhenIdle = false,
            MinimumCommandSpeed = 0.5f,
        });

        Assert.False(copy.AutoSetControlMode);
        Assert.Equal(CharacterControlMode.Script, copy.ControlMode);
        Assert.False(copy.SteeringUsesXYPlane);
        Assert.False(copy.StopWhenIdle);
        Assert.Equal(0.5f, copy.MinimumCommandSpeed);
    }

    [Fact]
    public void PhysicsBridge_KeepsItsOptions()
    {
        var copy = ReloadAndClone(new SteeringPhysicsBridgeComponent
        {
            AutoOrient = false,
            MinimumFacingSpeed = 0.5f,
            IdleBrakingFactor = 0.25f,
            MinimumLinearSpeed = 0.125f,
        });

        Assert.False(copy.AutoOrient);
        Assert.Equal(0.5f, copy.MinimumFacingSpeed);
        Assert.Equal(0.25f, copy.IdleBrakingFactor);
        Assert.Equal(0.125f, copy.MinimumLinearSpeed);
    }

    [Fact]
    public void OldFileWithoutTheKeys_KeepsTheDefaults()
    {
        var node = new JObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = "Old" };
        T Load<T>() where T : EntityComponent
        {
            node["type"] = typeof(T).Name;
            return (T)ElementFactory.Load<EntityComponent>(node);
        }

        Assert.Equal(8f, Load<SteeringWallComponent>().Thickness);
        Assert.Equal(1f, Load<SteeringAgentComponent>().Settings.MaxSpeed);
        var agent = Load<NavigationAgentComponent>();
        Assert.Equal(0.1f, agent.StoppingDistance);
        Assert.True(agent.Query.PreventDiagonalCornerCutting);
        Assert.Equal(1.8f, agent.Query.AgentSettings.Height);
        Assert.True(Load<CharacterControllerSteeringBridgeComponent>().SteeringUsesXYPlane);
    }
}
