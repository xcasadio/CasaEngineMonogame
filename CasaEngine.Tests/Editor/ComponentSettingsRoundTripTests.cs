using System.ComponentModel;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>Every setting the inspector lets a user change is written and read back.</summary>
public sealed class ComponentSettingsRoundTripTests
{
    // Properties the inspector accepts and no file keeps, each with why. "*." stands for every component.
    private static readonly Dictionary<string, string> NotSaved = new()
    {
        ["*.FileName"] = "identity of the object as an asset, not a setting of a component",
        ["*.AssetId"] = "identity of the object as an asset, not a setting of a component",
        ["AnimatedSpriteComponent.IsPlaybackPaused"] = "playback state",
        ["ArrowComponent.BackgroundPriority"] = "only kept with a background render layer",
        ["SkinnedMeshComponent.BackgroundPriority"] = "only kept with a background render layer",
        ["StaticModelComponent.BackgroundPriority"] = "only kept with a background render layer",
        ["CharacterControllerComponent.IsVerticalOwnedExternally"] = "set by the script that drives the height",
        ["CollisionComponent.Velocity"] = "game state: there is no body outside a world",
        ["OrbitCameraComponent.UpAxis"] = "left out on purpose (audit S8)",
        ["ParticleSystemComponent.OwnerDriven"] = "documented as a runtime value",
        ["PerspectiveCameraComponent.SampleCameraTrackAtRenderTime"] = "documented as runtime only",
        ["SkinnedMeshComponent.AnimationPlaybackSpeed"] = "documented as not serialized, cutscenes set it",
        ["SkinnedMeshComponent.FootLockApplyConstraints"] = "acts on a foot lock attached at runtime",
        ["StaticModelSubMeshComponent.IsGeneratedFromModel"] = "marks a child the model generates",
        ["SteeringAgentComponent.TargetPosition"] = "game state",
        ["TileMapComponent.SkipMainPassDraw"] = "documented as runtime only",
        ["UnresolvedComponent.LocalPosition"] = "written back only when the data it was read from has a transform",
        ["UnresolvedComponent.LocalScale"] = "written back only when the data it was read from has a transform",
        ["UnresolvedComponent.Position"] = "written back only when the data it was read from has a transform",
        ["UnresolvedComponent.Scale"] = "written back only when the data it was read from has a transform",
        ["CharacterControllerMoveToDriverComponent.*"] = "never saved: the component is not browsable",

        // Open: authored values that are lost, to be decided (not part of this change).
        ["StaticModelSubMeshComponent.CastShadows"] = "audit S7",
        ["StaticModelSubMeshComponent.ReceiveShadows"] = "audit S7",
    };

    [Fact]
    public void EveryEditableSettingOfEveryComponent_IsSavedAndReadBack()
    {
        var lost = new List<string>();
        var used = new HashSet<string>();
        foreach (var type in typeof(EntityComponent).Assembly.GetTypes()
                     .Where(type => typeof(EntityComponent).IsAssignableFrom(type) && !type.IsAbstract
                         && type.GetConstructor(Type.EmptyTypes) != null)
                     .OrderBy(type => type.Name))
        {
            var component = (EntityComponent)Activator.CreateInstance(type)!;
            foreach (var property in EditorPropertyRules.GetEditableProperties(component))
            {
                string? fault = RoundTrip(type, property.Name);
                if (fault == null)
                {
                    continue;
                }

                string? exception = new[] { $"{type.Name}.*", $"{type.Name}.{property.Name}", $"*.{property.Name}" }
                    .FirstOrDefault(NotSaved.ContainsKey);
                if (exception != null)
                {
                    used.Add(exception);
                }
                else
                {
                    lost.Add($"{type.Name}.{property.Name}: {fault}");
                }
            }
        }

        Assert.True(lost.Count == 0, "Lost settings:\n" + string.Join("\n", lost));
        // An exception that no longer applies has to leave the list.
        Assert.Empty(NotSaved.Keys.Except(used));
    }

    [Fact]
    public void TheInspectorOfAStaticSprite_ShowsNoSpriteEffect()
    {
        var names = EditorPropertyRules.GetEditableProperties(new StaticSpriteComponent()).Select(property => property.Name);

        Assert.DoesNotContain("SpriteEffect", names);
    }

    [Fact]
    public void ALoadedFileWithoutTheKeys_KeepsTheDefaults()
    {
        foreach (var component in Seven())
        {
            var entity = Host(component);
            var node = new JObject();
            EditorEntityJsonSerializer.SaveEntity(entity, node);
            foreach (var key in Keys.Values)
            {
                foreach (var property in node.DescendantsAndSelf().OfType<JProperty>().Where(p => p.Name == key).ToList())
                {
                    property.Remove();
                }
            }

            var loaded = new Entity();
            loaded.Load(JObject.Parse(node.ToString()));

            var read = component is SceneComponent ? loaded.RootComponent : loaded.Components.Single();
            var fresh = (EntityComponent)Activator.CreateInstance(component.GetType())!;
            foreach (var name in Keys.Keys.Where(name => read.GetType().GetProperty(name) != null))
            {
                Assert.Equal(read.GetType().GetProperty(name)!.GetValue(fresh), read.GetType().GetProperty(name)!.GetValue(read));
            }
        }
    }

    [Fact]
    public void AClone_KeepsTheChangedSettings()
    {
        foreach (var component in Seven())
        {
            var properties = component.GetType().GetProperties().Where(p => Keys.ContainsKey(p.Name)).ToList();
            foreach (var property in properties)
            {
                property.SetValue(component, !(bool)property.GetValue(component)!);
            }

            var clone = component.Clone();

            Assert.All(properties, property => Assert.Equal(property.GetValue(component), property.GetValue(clone)));
        }
    }

    [Fact]
    public void ARootMotionMode_IsWrittenOnlyWhenItIsNotTheDefault_AndAnUnknownOneIsRefused()
    {
        var node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(Host(new SkinnedMeshComponent()), node);
        Assert.DoesNotContain("root_motion_mode", node.ToString());
        var loaded = new Entity();
        loaded.Load(JObject.Parse(node.ToString()));
        Assert.Equal(RootMotionMode.Observe, ((SkinnedMeshComponent)loaded.RootComponent!).RootMotionMode);

        node = new JObject();
        EditorEntityJsonSerializer.SaveEntity(Host(new SkinnedMeshComponent { RootMotionMode = RootMotionMode.Apply }), node);
        var property = node.DescendantsAndSelf().OfType<JProperty>().Single(p => p.Name == "root_motion_mode");
        property.Value = "Sideways";

        Assert.Throws<InvalidDataException>(() => new Entity().Load(JObject.Parse(node.ToString())));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASubMeshAddedByHand_WithAChild_IsSavedAndReadBackWhole(bool underAStaticModel)
    {
        var subMesh = new StaticModelSubMeshComponent { Name = "By hand" };
        subMesh.LocalPosition = new Vector3(1f, 2f, 3f);
        subMesh.AddChildComponent(new ArrowComponent { Name = "Child" });
        SceneComponent root = subMesh;
        if (underAStaticModel)
        {
            root = new StaticModelComponent();
            root.AddChildComponent(subMesh);
        }

        var saved = new JObject();
        EditorEntityJsonSerializer.SaveEntity(Host(root), saved);
        var loaded = new Entity();
        loaded.Load(JObject.Parse(saved.ToString()));
        var again = new JObject();
        EditorEntityJsonSerializer.SaveEntity(loaded, again);

        var read = underAStaticModel ? loaded.RootComponent!.Children.Single() : loaded.RootComponent!;
        Assert.IsType<StaticModelSubMeshComponent>(read);
        Assert.Equal(new Vector3(1f, 2f, 3f), read.LocalPosition);
        Assert.Equal("Child", Assert.IsType<ArrowComponent>(read.Children.Single()).Name);
        Assert.Equal(saved["root_component"]!.ToString(), again["root_component"]!.ToString());
    }

    private static readonly Dictionary<string, string> Keys = new()
    {
        ["SimulatePhysics"] = "simulate_physics",
        ["CreatePhysicsForEachFrame"] = "create_physics_for_each_frame",
        ["SnapToPixel"] = "snap_to_pixel",
        ["ForceApplyRootMotionMode"] = "force_apply_root_motion_mode",
        ["ApplyRotation"] = "apply_rotation",
        ["SyncRootFromReferenceBodyOnExit"] = "sync_root_from_reference_body_on_exit",
        ["RestoreVelocityFromReferenceBodyOnExit"] = "restore_velocity_from_reference_body_on_exit",
    };

    private static EntityComponent[] Seven() => new EntityComponent[]
    {
        new CollisionComponent(), new AnimatedSpriteComponent(), new RenderProjectionComponent(),
        new CharacterControllerRootMotionBridgeComponent(), new CharacterControllerRagdollBridgeComponent(),
    };

    private static Entity Host(EntityComponent component)
    {
        var entity = new Entity();
        if (component is SceneComponent root)
        {
            entity.RootComponent = root;
        }
        else
        {
            entity.AddComponent(component);
        }

        return entity;
    }

    // A video sprite is only read back with a video.
    private static EntityComponent Create(Type type)
    {
        var component = (EntityComponent)Activator.CreateInstance(type)!;
        if (component is VideoSpriteComponent video)
        {
            video.VideoName = "video";
        }

        return component;
    }

    // One setting at a time, on a new component: changed, saved in an entity, and loaded again.
    private static string? RoundTrip(Type type, string propertyName)
    {
        var component = Create(type);
        var property = EditorPropertyRules.FindEditableProperty(component, propertyName);
        object? before;
        object? changed;
        try
        {
            before = property.GetValue(component);
            property.SetValue(component, Change(property.PropertyType, before));
            changed = property.GetValue(component);
        }
        catch (Exception exception)
        {
            return $"cannot be changed ({(exception.InnerException ?? exception).Message})";
        }

        if (Equals(before, changed))
        {
            return "the change is ignored";
        }

        try
        {
            var entity = Host(component);
            var node = new JObject();
            EditorEntityJsonSerializer.SaveEntity(entity, node);
            var loaded = new Entity();
            loaded.Load(JObject.Parse(node.ToString()));
            var read = component is SceneComponent ? loaded.RootComponent : loaded.Components.Single();
            if (read.GetType() != type)
            {
                return $"loaded as {read.GetType().Name}";
            }

            object? value = EditorPropertyRules.FindEditableProperty(read, propertyName).GetValue(read);
            return Same(value, changed) ? null : $"saved '{changed}', read '{value}'";
        }
        catch (Exception exception)
        {
            return $"round trip fails ({(exception.InnerException ?? exception).Message})";
        }
    }

    private static object Change(Type type, object? value)
    {
        Type valueType = Nullable.GetUnderlyingType(type) ?? type;
        if (valueType == typeof(bool)) return !(value as bool? ?? false);
        if (valueType == typeof(int)) return (value as int? ?? 0) + 1;
        if (valueType == typeof(float)) return (value as float? ?? 0f) is var f && f is > 0f and <= 1f ? f * 0.5f : 0.75f;
        if (valueType == typeof(double)) return (value as double? ?? 0d) + 0.5d;
        if (valueType == typeof(string)) return "changed";
        if (valueType == typeof(Guid)) return Guid.NewGuid();
        if (valueType == typeof(Vector2)) return (value as Vector2? ?? Vector2.Zero) + new Vector2(0.5f, 0.25f);
        if (valueType == typeof(Vector3)) return (value as Vector3? ?? Vector3.Zero) + new Vector3(0.5f, 0.25f, 0.125f);
        if (valueType == typeof(Color)) return new Color(10, 20, 30, 40);
        // Two names may share a value: the next one has to differ.
        var values = Enum.GetValues(valueType).Cast<object>().Distinct().ToArray();
        return values.GetValue((value == null ? 0 : Array.IndexOf(values, value) + 1) % values.Length)!;
    }

    private static bool Same(object? read, object? written) => (read, written) switch
    {
        (float a, float b) => MathF.Abs(a - b) < 0.0001f,
        (Vector2 a, Vector2 b) => Vector2.DistanceSquared(a, b) < 0.0001f,
        (Vector3 a, Vector3 b) => Vector3.DistanceSquared(a, b) < 0.0001f,
        _ => Equals(read, written),
    };
}
