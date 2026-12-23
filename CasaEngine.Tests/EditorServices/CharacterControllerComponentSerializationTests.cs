using System.Linq;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// E3.d.0: <see cref="CharacterControllerComponent"/> used to fall into
/// <c>EditorEntityJsonSerializer</c>'s generic <c>default:</c> save branch, which only writes
/// <c>ObjectBase</c> + <c>type</c> - its settings and control mode were silently dropped on save even
/// though <see cref="CharacterControllerComponent.Load"/> reads both back
/// (docs/plan-e3-collisions.md, E3.d.0).
/// </summary>
public class CharacterControllerComponentSerializationTests
{
    [Fact]
    public void The_field_ground_selection_is_omitted_at_its_default_and_round_trips_otherwise()
    {
        var entity = new Entity { RootComponent = new TransformComponent() };
        var component = new CharacterControllerComponent();
        entity.AddComponent(component);

        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);

        Assert.DoesNotContain("field_ground_selection", node.ToString(), StringComparison.Ordinal);

        component.Settings.FieldGroundSelection = CharacterFieldGroundSelection.NearestToFoot;
        node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        var loaded = new Entity();
        loaded.Load(node);

        Assert.Contains("\"field_ground_selection\": \"NearestToFoot\"", node.ToString(), StringComparison.Ordinal);
        var loadedComponent = Assert.Single(loaded.Components.OfType<CharacterControllerComponent>());
        Assert.Equal(CharacterFieldGroundSelection.NearestToFoot, loadedComponent.Settings.FieldGroundSelection);
    }

    [Fact]
    public void SaveEntity_ThenLoad_RoundTripsEverySettingAndTheControlMode()
    {
        var entity = new Entity
        {
            RootComponent = new TransformComponent(),
        };

        var component = new CharacterControllerComponent();
        component.Settings.Radius = 7.5f;
        component.Settings.Height = 32f;
        component.Settings.SkinWidth = 0.5f;
        component.Settings.MaxHorizontalSpeed = 12.5f;
        component.Settings.Acceleration = 45f;
        component.Settings.Deceleration = 55f;
        component.Settings.Gravity = 1250f;
        component.Settings.JumpSpeed = 6.5f;
        component.Settings.CoyoteTimeSeconds = 0.08f;
        component.Settings.JumpBufferSeconds = 0.12f;
        component.Settings.DashSpeed = 20f;
        component.Settings.DashDurationSeconds = 0.2f;
        component.Settings.DashCooldownSeconds = 0.9f;
        component.Settings.MaxSlopeAngle = 38f;
        component.Settings.GroundSnapDistance = 4f;
        component.Settings.StepHeight = 3f;
        component.Settings.ProfileName = "CustomProfile";
        component.Settings.HitTriggers = true;
        component.Settings.WalkabilityMask = 0x41u;
        component.Settings.MaxFallSpeed = 800f;
        component.Settings.MinMoveDistance = 0f;
        component.Settings.FieldMoveMode = CharacterFieldMoveMode.TriangleMover;
        component.SetControlMode(CharacterControlMode.AI);

        entity.AddComponent(component);

        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);

        var loaded = new Entity();
        loaded.Load(node);

        var loadedComponent = Assert.Single(loaded.Components.OfType<CharacterControllerComponent>());
        var loadedSettings = loadedComponent.Settings;

        Assert.Equal(7.5f, loadedSettings.Radius);
        Assert.Equal(32f, loadedSettings.Height);
        Assert.Equal(0.5f, loadedSettings.SkinWidth);
        Assert.Equal(12.5f, loadedSettings.MaxHorizontalSpeed);
        Assert.Equal(45f, loadedSettings.Acceleration);
        Assert.Equal(55f, loadedSettings.Deceleration);
        Assert.Equal(1250f, loadedSettings.Gravity);
        Assert.Equal(6.5f, loadedSettings.JumpSpeed);
        Assert.Equal(0.08f, loadedSettings.CoyoteTimeSeconds);
        Assert.Equal(0.12f, loadedSettings.JumpBufferSeconds);
        Assert.Equal(20f, loadedSettings.DashSpeed);
        Assert.Equal(0.2f, loadedSettings.DashDurationSeconds);
        Assert.Equal(0.9f, loadedSettings.DashCooldownSeconds);
        Assert.Equal(38f, loadedSettings.MaxSlopeAngle);
        Assert.Equal(4f, loadedSettings.GroundSnapDistance);
        Assert.Equal(3f, loadedSettings.StepHeight);
        Assert.Equal("CustomProfile", loadedSettings.ProfileName);
        Assert.True(loadedSettings.HitTriggers);
        Assert.Equal(0x41u, loadedSettings.WalkabilityMask);
        Assert.Equal(800f, loadedSettings.MaxFallSpeed);
        Assert.Equal(0f, loadedSettings.MinMoveDistance);
        Assert.Equal(CharacterFieldMoveMode.TriangleMover, loadedSettings.FieldMoveMode);
        Assert.Equal(CharacterControlMode.AI, loadedComponent.ControlMode);
    }

    [Fact]
    public void The_flying_mode_and_settings_round_trip()
    {
        var entity = new Entity { RootComponent = new TransformComponent() };
        var component = new CharacterControllerComponent();
        component.Settings.MaxFlyingSpeed = 746.5f;
        component.Settings.FlyingAcceleration = 0f;
        component.Settings.FlyingDeceleration = 1600f;
        component.Settings.FlyingDashExitSpeed = 12f;
        component.SetMovementMode(CharacterMovementMode.Flying);
        entity.AddComponent(component);

        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);
        var loaded = new Entity();
        loaded.Load(JObject.Parse(node.ToString()));

        var loadedComponent = Assert.Single(loaded.Components.OfType<CharacterControllerComponent>());
        Assert.Equal(CharacterMovementMode.Flying, loadedComponent.MovementMode);
        Assert.Equal(746.5f, loadedComponent.Settings.MaxFlyingSpeed);
        Assert.Equal(0f, loadedComponent.Settings.FlyingAcceleration);
        Assert.Equal(1600f, loadedComponent.Settings.FlyingDeceleration);
        Assert.Equal(12f, loadedComponent.Settings.FlyingDashExitSpeed);
    }

    [Fact]
    public void An_existing_world_gains_no_flying_key()
    {
        var world = JObject.Parse(File.ReadAllText(Path.Combine(FindRepositoryRoot(), "Projects", "WalkMeshSample", "WalkMeshWorld.world")));
        var controllers = world.Descendants().OfType<JObject>().Where(node => (string?)node["type"] == nameof(CharacterControllerComponent)).ToList();
        Assert.Equal(3, controllers.Count);

        foreach (var controller in controllers)
        {
            var component = new CharacterControllerComponent();
            component.Load(controller);
            var entity = new Entity { RootComponent = new TransformComponent() };
            entity.AddComponent(component);
            var node = new JObject();
            EditorEntityJsonSerializer.SaveEntity(entity, node);

            Assert.DoesNotContain("flying", node.ToString(), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("movement_mode", node.ToString(), StringComparison.Ordinal);
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }

    [Fact]
    public void SaveEntity_ThenLoad_RoundTripsTheRegionEventsSetting()
    {
        var entity = new Entity { RootComponent = new TransformComponent() };
        var component = new CharacterControllerComponent();
        component.Settings.RaisesRegionEvents = true;
        entity.AddComponent(component);

        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, node);

        var loaded = new Entity();
        loaded.Load(node);

        var loadedComponent = Assert.Single(loaded.Components.OfType<CharacterControllerComponent>());
        Assert.True(loadedComponent.Settings.RaisesRegionEvents);
        Assert.Contains("raises_region_events", node.ToString());
    }
}
