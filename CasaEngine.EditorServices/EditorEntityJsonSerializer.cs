using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Animations;
using CasaEngine.EditorServices.Materials;
using CasaEngine.EditorServices.Rendering;
using System.Reflection;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scripting;
using CasaEngine.Engine.Geometry;

using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.EditorServices;

internal static class EditorEntityJsonSerializer
{
    private static readonly ConditionalWeakTable<EntityReference, JObject> LoadedReferenceSnapshots = new();

    // The script keys already named in the log of this session.
    private static readonly HashSet<(string ClassName, string Path)> ReportedScriptKeys = new();

    internal static void CaptureLoadedReferences(World world)
    {
        if (!world.ExecutionPolicy.IsEditorPreview)
        {
            return;
        }

        foreach (var reference in GetEntityReferences(world))
        {
            CaptureLoadedReference(reference);
        }
    }

    internal static void CaptureLoadedReference(EntityReference reference)
    {
        if (reference.AssetId != Guid.Empty && reference.Entity != null)
        {
            LoadedReferenceSnapshots.GetValue(reference, static loaded => CaptureReferenceState(loaded.Entity));
        }
    }

    private static JObject CaptureReferenceState(Entity entity)
    {
        var state = new JObject();
        SaveEntity(entity, state);
        // The world reference envelope already persists the instance's enabled state and the root's transform.
        state.Remove("is_enabled");
        if (state["root_component"] is JObject root)
        {
            root.Remove("local_transform");
            root.Remove("coordinates");
        }
        return state;
    }

    public static void SaveWorld(World world, JObject node)
    {
        SaveWorld(world, GetEntityReferences(world), node);
    }

    /// <summary>Writes the world with the given references instead of the ones the world holds, so a caller can write entities
    /// that were never added to the world. The format is the one <see cref="SaveWorld(World, JObject)"/> writes.</summary>
    public static void SaveWorld(World world, IReadOnlyList<EntityReference> entityReferences, JObject node)
    {
        foreach (var reference in entityReferences)
        {
            if (reference.AssetId == Guid.Empty)
            {
                continue;
            }

            string referenceName = reference.Entity?.Name ?? reference.Name;
            if (!LoadedReferenceSnapshots.TryGetValue(reference, out var expected))
            {
                throw new InvalidOperationException($"Cannot verify referenced entity '{referenceName}' ({reference.AssetId}): its loaded state was not captured.");
            }

            var actual = CaptureReferenceState(reference.Entity);
            // Like the root transform, the instance name is written in the reference envelope.
            actual["name"] = expected["name"]?.DeepClone();
            if (!JToken.DeepEquals(expected, actual))
            {
                string changedEntity = FindChangedEntity(expected, actual);
                throw new InvalidOperationException($"Referenced entity '{referenceName}' ({reference.AssetId}) has changes to '{changedEntity}' that cannot be saved in the world. Undo the changes and edit the source entity asset instead.");
            }
        }

        EditorJsonSaveHelper.SaveObjectBase(world, node);

        var entityReferencesArray = new JArray();
        foreach (var entityReference in entityReferences)
        {
            if (entityReference.Entity.RootComponent != null)
            {
                entityReference.InitialLocalTransform.CopyFrom(entityReference.Entity.RootComponent.LocalTransform);
            }

            var entityReferenceNode = new JObject();
            SaveEntityReference(entityReference, entityReferenceNode);
            entityReferencesArray.Add(entityReferenceNode);
        }

        node.Add("entity_references", entityReferencesArray);
        node.Add("script_class_name", world.GameplayProxyClassName);
        AddGameplayProxyState(world.GameplayProxy, world.GameplayProxyClassName, world.GameplayProxyState,
            world.GameplayProxyStateClassName, $"world '{world.Name}'", node);
        node.Add("space_policy", world.SpacePolicyName);

        // Written only when the world sets a fixed step for its character motion, so a world without one keeps its file unchanged.
        if (world.CharacterMotionFixedTimeStep > 0f)
        {
            node.Add("character_motion_fixed_step", world.CharacterMotionFixedTimeStep);
        }

        node.Add("player_startup_settings_asset_id", world.PlayerStartupSettingsAssetId);
        node.Add("gameplay_mode_asset_id", world.GameplayModeAssetId);

        var environmentNode = new JObject();
        WorldEnvironmentJsonWriter.Save(world.EnvironmentSettings, environmentNode);
        node.Add("environment", environmentNode);

        // ADR-0088: written only when the world names a startup cutscene, so a world without one keeps its file unchanged.
        if (world.StartupCutsceneAssetId != Guid.Empty)
        {
            node.Add("startup_cutscene_asset_id", world.StartupCutsceneAssetId);
        }

        // ADR-0313: written only for a demo world, so a normal world keeps its file unchanged.
        if (world.IsDemoWorld)
        {
            node.Add(CasaEngine.Framework.Scene.World.DemoWorldFlag.Key, true);
        }

        // ADR-0087: written only when the world declares it, so a world without it keeps its file unchanged. A world that
        // uses the whole window (ADR-0300) writes the mode alone. Every other mode, LayeredIntegerFit (ADR-0333) included, is
        // written by its name with the size.
        if (world.UsesWindowResolution)
        {
            node.Add("virtual_resolution", new JObject { ["mode"] = "Window" });
        }
        else if (world.VirtualResolution is { } virtualResolution)
        {
            node.Add("virtual_resolution", new JObject
            {
                ["width"] = virtualResolution.Width,
                ["height"] = virtualResolution.Height,
                ["mode"] = virtualResolution.Mode.ToString(),
            });
        }
    }

    public static void SaveEntity(Entity entity, JObject node)
    {
        EditorJsonSaveHelper.SaveObjectBase(entity, node);
        node.Add("policy_source", entity.Policies.PolicySourceMode.ToString());
        node.Add("mobility", entity.Policies.Mobility.ToString());
        node.Add("tick_policy", entity.Policies.TickPolicy.ToString());
        node.Add("spatial_policy", entity.Policies.SpatialPolicy.ToString());
        node.Add("render_dynamic_policy", entity.Policies.RenderDynamicPolicy.ToString());

        // Written only when the entity starts hidden, so an entity saved before this field existed keeps its file unchanged.
        if (!entity.IsVisible)
        {
            node.Add("is_visible", false);
        }

        // Written only when the entity is disabled (ADR-0583), so an enabled entity keeps its file unchanged.
        if (!entity.IsEnabled)
        {
            node.Add("is_enabled", false);
        }

        // Written only when set (ADR-0427), so an entity without it is saved as before.
        if (!string.IsNullOrEmpty(entity.ParentAttachmentName))
        {
            node.Add("parent_attachment", entity.ParentAttachmentName);
        }

        if (entity.RootComponent != null && ShouldSaveComponent(entity.RootComponent))
        {
            var rootComponentNode = new JObject();
            SaveComponent(entity.RootComponent, rootComponentNode);
            node.Add("root_component", rootComponentNode);
        }
        else
        {
            node.Add("root_component", "null");
        }

        var componentsArray = new JArray();
        foreach (var component in entity.Components)
        {
            if (!ShouldSaveComponent(component))
            {
                continue;
            }

            var componentNode = new JObject();
            SaveComponent(component, componentNode);
            componentsArray.Add(componentNode);
        }

        node.Add("components", componentsArray);
        node.Add("script_class_name", entity.GameplayProxyClassName);
        AddGameplayProxyState(entity.GameplayProxy, entity.GameplayProxyClassName, entity.GameplayProxyState,
            entity.GameplayProxyStateClassName, $"entity '{entity.Name}'", node);

        var children = new JArray();
        foreach (var child in entity.Children)
        {
            var childNode = new JObject();
            SaveEntity(child, childNode);
            children.Add(childNode);
        }

        if (children.Count > 0)
        {
            node.Add("children", children);
        }
    }

    private static string FindChangedEntity(JObject expected, JObject actual)
    {
        string name = (string?)actual["name"] ?? (string?)expected["name"] ?? "<unnamed>";
        foreach (var property in actual.Properties())
        {
            if (property.Name != "children" && !JToken.DeepEquals(expected[property.Name], property.Value))
            {
                return name;
            }
        }

        if (expected["children"] is JArray expectedChildren && actual["children"] is JArray actualChildren)
        {
            for (int i = 0; i < Math.Min(expectedChildren.Count, actualChildren.Count); i++)
            {
                if (!JToken.DeepEquals(expectedChildren[i], actualChildren[i]))
                {
                    return $"{name}/{FindChangedEntity((JObject)expectedChildren[i], (JObject)actualChildren[i])}";
                }
            }
        }

        return name;
    }

    // ADR-0543: the state belongs to the class that saved it. It is what Save writes, completed by the loaded keys it did not write.
    private static void AddGameplayProxyState(
        IGameplayProxy? proxy, string? className, JObject? loadedState, string? stateClassName, string owner, JObject node)
    {
        JObject? loaded = string.Equals(stateClassName, className, StringComparison.Ordinal) ? loadedState : null;

        // No script of the chosen class: it was not created yet, its class was not found, or the class was just changed.
        if (proxy == null || !string.Equals(proxy.GetType().FullName, className, StringComparison.Ordinal))
        {
            if (loaded != null)
            {
                node.Add("script", loaded.DeepClone());
            }

            return;
        }

        var written = new JObject();
        try
        {
            proxy.Save(written);
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"Script '{className}' of {owner} failed in Save: {exception.Message}", exception);
        }

        if (loaded != null)
        {
            // The script may still hold a node it wrote: complete a copy.
            written = (JObject)written.DeepClone();
            CompleteScriptState(written, loaded, string.Empty, className!, owner);
        }

        node.Add("script", written);
    }

    private static void CompleteScriptState(JObject written, JObject loaded, string parentPath, string className, string owner)
    {
        foreach (var property in loaded.Properties())
        {
            string path = parentPath + property.Name;
            if (!written.TryGetValue(property.Name, out var writtenValue))
            {
                written.Add(property.Name, property.Value.DeepClone());
                WarnOnceAboutScriptKey(className, path,
                    $"Script '{className}' of {owner} does not write '{path}' in Save: the file keeps the loaded value.");
            }
            else if (writtenValue is JObject writtenObject && property.Value is JObject loadedObject)
            {
                CompleteScriptState(writtenObject, loadedObject, path + ".", className, owner);
            }
            else if (writtenValue is JArray writtenList && property.Value is JArray loadedList)
            {
                WarnAboutListKeys(writtenList, loadedList, path, className, owner);
            }
        }
    }

    // A list belongs to the script, so it is not completed. A key that none of the written elements has is named, unless
    // the script writes no element at all.
    private static void WarnAboutListKeys(JArray written, JArray loaded, string path, string className, string owner)
    {
        var writtenKeys = new HashSet<(string ObjectPath, string Key)>();
        var writtenObjects = new HashSet<string>();
        CollectKeys(written, path, writtenKeys, writtenObjects);
        var loadedKeys = new HashSet<(string ObjectPath, string Key)>();
        CollectKeys(loaded, path, loadedKeys, new HashSet<string>());

        foreach (var key in loadedKeys)
        {
            if (writtenObjects.Contains(key.ObjectPath) && !writtenKeys.Contains(key))
            {
                string keyPath = $"{key.ObjectPath}.{key.Key}";
                WarnOnceAboutScriptKey(className, keyPath,
                    $"Script '{className}' of {owner} does not write '{keyPath}' in Save: a list belongs to the script, so this key is not kept.");
            }
        }
    }

    private static void CollectKeys(JToken token, string path, HashSet<(string ObjectPath, string Key)> keys, HashSet<string> objects)
    {
        if (token is JArray list)
        {
            foreach (var item in list)
            {
                CollectKeys(item, path + "[]", keys, objects);
            }
        }
        else if (token is JObject value)
        {
            objects.Add(path);
            foreach (var property in value.Properties())
            {
                keys.Add((path, property.Name));
                CollectKeys(property.Value, $"{path}.{property.Name}", keys, objects);
            }
        }
    }

    private static void WarnOnceAboutScriptKey(string className, string path, string message)
    {
        lock (ReportedScriptKeys)
        {
            if (!ReportedScriptKeys.Add((className, path)))
            {
                return;
            }
        }

        Logs.WriteWarning(message);
    }

    internal static void SaveCollision2d(Collision2d collision2d, JObject node, string owner)
    {
        node.Add("collision_profile", collision2d.ProfileName ?? string.Empty);
        node.Add("tag", collision2d.Tag ?? string.Empty);

        var locationNode = new JObject();
        collision2d.LocalPosition.Save(locationNode);
        node.Add("location", locationNode);
        node.Add("orientation", collision2d.Rotation);

        SaveShape2d(collision2d.Shape, node, owner);
    }

    internal static void SaveShape2d(Shape2d shape, JObject node, string owner)
    {
        if (shape is Shape2dCompound)
        {
            throw CompoundShapeRefused(owner);
        }

        node.Add("shape_type", shape.Type.ConvertToString());

        switch (shape)
        {
            case ShapeCircle circle:
                node.Add("radius", circle.Radius);
                break;

            case ShapeRectangle rectangle:
                node.Add("w", rectangle.Width);
                node.Add("h", rectangle.Height);
                break;

            case ShapeLine line:
                var startNode = new JObject();
                line.Start.Save(startNode);
                node.Add("start", startNode);
                var endNode = new JObject();
                line.End.Save(endNode);
                node.Add("end", endNode);
                break;

            case ShapePolygone polygon:
                node.Add("isABox", polygon.IsABox);
                var points = new JArray();
                foreach (var point in polygon.Points)
                {
                    var pointNode = new JObject();
                    point.Save(pointNode);
                    points.Add(pointNode);
                }

                node.Add("points", points);
                break;
        }
    }

    // A compound shape has no file format: writing only its type would lose its shapes (ADR-0534).
    private static InvalidOperationException CompoundShapeRefused(string owner)
        => new($"{owner} cannot be saved: a compound shape has no file format. Use separate shapes instead.");

    internal static void SaveShape3d(Shape3d shape, JObject node, string owner)
    {
        if (shape is Shape3dCompound)
        {
            throw CompoundShapeRefused(owner);
        }

        // The physics cannot simulate a cone, and nothing wrote its data (ADR-0534).
        if (shape is Cone)
        {
            throw new InvalidOperationException($"{owner} cannot be saved: a cone shape cannot be a collision shape. Use another shape.");
        }

        EditorJsonSaveHelper.SaveObjectBase(shape, node);
        node.Add("shape_type", shape.Type.ConvertToString());

        switch (shape)
        {
            case Box box:
                node.Add("w", box.Size.X);
                node.Add("h", box.Size.Y);
                node.Add("l", box.Size.Z);
                break;

            case Capsule capsule:
                node.Add("radius", capsule.Radius);
                node.Add("length", capsule.Length);
                break;

            case Cylinder cylinder:
                node.Add("radius", cylinder.Radius);
                node.Add("length", cylinder.Length);
                break;

            case Sphere sphere:
                node.Add("radius", sphere.Radius);
                break;
        }
    }

    public static IReadOnlyList<EntityReference> GetEntityReferences(World world)
    {
        return world.EntityReferences;
    }

    private static void SaveEntityReference(EntityReference entityReference, JObject node)
    {
        node.Add("asset_id", entityReference.AssetId);

        if (entityReference.AssetId == Guid.Empty)
        {
            var entityNode = new JObject();
            SaveEntity(entityReference.Entity, entityNode);
            node.Add("entity", entityNode);
        }
        else
        {
            string? name = entityReference.Name;
            if (LoadedReferenceSnapshots.TryGetValue(entityReference, out var loaded)
                && !string.Equals((string?)loaded["name"], entityReference.Entity.Name, StringComparison.Ordinal))
            {
                name = entityReference.Entity.Name;
            }
            node.Add("name", name);

            if (!entityReference.Entity.IsEnabled)
            {
                node.Add("is_enabled", false);
            }

            var initialLocalTransformNode = new JObject();
            entityReference.InitialLocalTransform.Save(initialLocalTransformNode);
            node.Add("initial_local_transform", initialLocalTransformNode);
        }
    }

    private static void SaveComponent(EntityComponent component, JObject node)
    {
        SaveComponentCore(component, node);
        //  Properties marked [SerializedProperty] (ADR-0118), which ElementFactory.Load reads back after the type's own keys.
        EditorSerializedPropertyWriter.Save(component, node);
    }

    private static void SaveComponentCore(EntityComponent component, JObject node)
    {
        switch (component)
        {
            case UnresolvedComponent unresolvedComponent:
                SaveUnresolvedComponent(unresolvedComponent, node);
                return;

            case AnimatedSpriteComponent animatedSpriteComponent:
                SaveAnimatedSpriteComponent(animatedSpriteComponent, node);
                return;

            case Camera2dComponent camera2dComponent:
                SaveCamera2dComponent(camera2dComponent, node);
                return;

            case PerspectiveCameraComponent perspectiveCameraComponent:
                SavePerspectiveCameraComponent(perspectiveCameraComponent, node);
                return;

            case CameraComponent cameraComponent:
                SaveCameraComponent(cameraComponent, node);
                return;

            case OrbitCameraComponent orbitCameraComponent:
                SaveOrbitCameraComponent(orbitCameraComponent, node);
                return;

            case Follow2dCameraComponent follow2dCameraComponent:
                SaveFollow2dCameraComponent(follow2dCameraComponent, node);
                return;

            case CollisionComponent collisionComponent:
                SaveCollisionComponent(collisionComponent, node);
                return;

            case CharacterControllerComponent characterControllerComponent:
                SaveCharacterControllerComponent(characterControllerComponent, node);
                return;

            case DepthSortable2DComponent depthSortable2DComponent:
                SaveDepthSortable2DComponent(depthSortable2DComponent, node);
                return;

            case LightComponent lightComponent:
                SaveLightComponent(lightComponent, node);
                return;

            case SkinnedMeshComponent skinnedMeshComponent:
                SaveSkinnedMeshComponent(skinnedMeshComponent, node);
                return;

            case PhysicsBaseComponent physicsBaseComponent:
                SavePhysicsBaseComponent(physicsBaseComponent, node);
                return;

            case ParticleSystemComponent particleSystemComponent:
                SaveParticleSystemComponent(particleSystemComponent, node);
                return;

            case StaticModelComponent staticModelComponent:
                SaveStaticModelComponent(staticModelComponent, node);
                return;

            case StaticSpriteComponent staticSpriteComponent:
                SaveStaticSpriteComponent(staticSpriteComponent, node);
                return;

            case VideoSpriteComponent videoSpriteComponent:
                SaveVideoSpriteComponent(videoSpriteComponent, node);
                return;

            case TileMapComponent tileMapComponent:
                SaveTileMapComponent(tileMapComponent, node);
                return;

            case PlayerStartComponent playerStartComponent:
                SavePlayerStartComponent(playerStartComponent, node);
                return;

            case SoundEmitterComponent soundEmitterComponent:
                SaveSoundEmitterComponent(soundEmitterComponent, node);
                return;

            case LensFlareComponent lensFlareComponent:
                SaveLensFlareComponent(lensFlareComponent, node);
                return;

            case CutsceneBindingComponent cutsceneBindingComponent:
                SaveCutsceneBindingComponent(cutsceneBindingComponent, node);
                return;

            // A sub-mesh added by hand, and the component of a game or of a plugin that derives from it directly.
            case PrimitiveComponent primitiveComponent:
                SaveSceneComponent(primitiveComponent, node);
                SavePrimitiveComponentLighting(primitiveComponent, node);
                return;

            case SceneComponent sceneComponent:
                SaveSceneComponent(sceneComponent, node);
                return;

            case SteeringAgentComponent steeringAgentComponent:
                SaveSteeringAgentComponent(steeringAgentComponent, node);
                return;
            case NavigationAgentComponent navigationAgentComponent:
                SaveNavigationAgentComponent(navigationAgentComponent, node);
                return;
            default:
                SaveEntityComponent(component, node);
                return;
        }
    }

    private static void SaveSteeringAgentComponent(SteeringAgentComponent component, JObject node)
    {
        SaveEntityComponent(component, node);
        var settings = component.Settings;
        node.Add("settings", new JObject
        {
            ["mass"] = settings.Mass,
            ["max_speed"] = settings.MaxSpeed,
            ["max_force"] = settings.MaxForce,
            ["max_turn_rate"] = settings.MaxTurnRate,
            ["output_mode"] = settings.OutputMode.ToString(),
            ["use_prioritized_accumulation"] = settings.UsePrioritizedAccumulation,
            ["neighborhood_participation_mask"] = settings.NeighborhoodParticipationMask,
        });
    }

    private static void SaveNavigationAgentComponent(NavigationAgentComponent component, JObject node)
    {
        SaveEntityComponent(component, node);
        var query = component.Query;
        var agent = query.AgentSettings;
        node.Add("query", new JObject
        {
            ["layer_mask"] = query.LayerMask.ToString(),
            ["allow_diagonal_movement"] = query.AllowDiagonalMovement,
            ["prevent_diagonal_corner_cutting"] = query.PreventDiagonalCornerCutting,
            ["agent_settings"] = new JObject
            {
                ["radius"] = agent.Radius,
                ["height"] = agent.Height,
                ["max_speed"] = agent.MaxSpeed,
                ["layer_mask"] = agent.LayerMask.ToString(),
            },
        });
    }

    /// <summary>Writes back the node the component was loaded from (ADR-0119), with the component's current id (a clone
    /// has a new one) and its current transform (the entity may have been moved).</summary>
    private static void SaveUnresolvedComponent(UnresolvedComponent component, JObject node)
    {
        foreach (var property in component.GetSourceNode().Properties())
        {
            node.Add(property.Name, property.Value);
        }

        node["id"] = component.Id.ToString();
        var transformKey = node.ContainsKey("coordinates") ? "coordinates" : "local_transform";
        if (node.ContainsKey(transformKey))
        {
            var transformNode = new JObject();
            component.LocalTransform.Save(transformNode);
            node[transformKey] = transformNode;
        }
    }

    private static void SaveEntityComponent(EntityComponent component, JObject node)
    {
        EditorJsonSaveHelper.SaveObjectBase(component, node);
        node.Add("type", component.GetType().Name);
    }

    private static void SaveSceneComponent(SceneComponent component, JObject node)
    {
        SaveEntityComponent(component, node);

        var coordinatesNode = new JObject();
        component.LocalTransform.Save(coordinatesNode);
        node.Add("local_transform", coordinatesNode);

        var childrenArray = new JArray();
        foreach (var child in component.Children)
        {
            if (!ShouldSaveComponent(child))
            {
                continue;
            }

            var childNode = new JObject();
            SaveComponent(child, childNode);
            childrenArray.Add(childNode);
        }

        node.Add("children_component", childrenArray);
    }

    private static void SavePlayerStartComponent(PlayerStartComponent component, JObject node)
    {
        SaveSceneComponent(component, node);
        node.Add("player_index", (int)component.PlayerIndex);
    }

    private static void SaveCameraComponent(CameraComponent component, JObject node)
    {
        SaveSceneComponent(component, node);

        var viewportNode = new JObject();
        component.AuthoredViewport.Save(viewportNode);
        node.Add("viewport", viewportNode);
    }

    private static void SaveCamera2dComponent(Camera2dComponent component, JObject node)
    {
        SaveCameraComponent(component, node);

        node.Add("zoom", component.Zoom);
        node.Add("pixel_snap", component.PixelSnap);
    }

    private static void SavePerspectiveCameraComponent(PerspectiveCameraComponent component, JObject node)
    {
        SaveCameraComponent(component, node);
        node.Add("fieldOfView", component.FieldOfView);
    }

    private static void SaveOrbitCameraComponent(OrbitCameraComponent component, JObject node)
    {
        SaveEntityComponent(component, node);

        var targetNode = new JObject();
        component.Target.Save(targetNode);
        node.Add("target", targetNode);
        node.Add("distance", component.Distance);
        node.Add("yaw", component.Yaw);
        node.Add("pitch", component.Pitch);
    }

    //  target_entity_name and dead_zone are serialized properties, written by SaveComponent.
    private static void SaveFollow2dCameraComponent(Follow2dCameraComponent component, JObject node)
    {
        SaveEntityComponent(component, node);

        var limitsNode = new JObject();
        component.Limits.Save(limitsNode);
        node.Add("limits", limitsNode);
    }

    private static void SaveAnimatedSpriteComponent(AnimatedSpriteComponent component, JObject node)
    {
        SaveSceneComponent(component, node);

        var colorNode = new JObject();
        component.Color.Save(colorNode);
        node.Add("color", colorNode);
        node.Add("sprite_effect", component.SpriteEffect.ConvertToString());

        var animationsArray = new JArray();
        foreach (var animationAssetId in component.AnimationAssetIds)
        {
            animationsArray.Add(animationAssetId);
        }

        node.Add("animations", animationsArray);
    }

    private static void SaveStaticSpriteComponent(StaticSpriteComponent component, JObject node)
    {
        var spriteData = component.LoadedSpriteData;
        node.Add("spriteDataName", spriteData?.Name ?? component.PendingSpriteDataName ?? "null");
        // Written only for a chosen asset (ADR-0524), whatever the catalog holds now: a file without a choice does not change.
        if (component.ChosenSpriteAssetId != Guid.Empty)
        {
            node.Add("sprite_asset_id", component.ChosenSpriteAssetId);
        }
        SaveSceneComponent(component, node);

        // Written only when they differ from the defaults, so a sprite saved before these fields existed keeps its file unchanged.
        if (component.Color != Color.White)
        {
            var colorNode = new JObject();
            component.Color.Save(colorNode);
            node.Add("color", colorNode);
        }

        if (component.BlendMode != SpriteBlendMode.Opaque)
        {
            node.Add("blend_mode", component.BlendMode.ToString());
        }

        if (component.DrawOrder != 0)
        {
            node.Add("draw_order", component.DrawOrder);
        }

        if (component.Translucent)
        {
            node.Add("translucent", true);
        }

        if (component.ColorScale != 1f)
        {
            node.Add("color_scale", component.ColorScale);
        }

        if (component.ScreenTexelSnap)
        {
            node.Add("screen_texel_snap", true);
        }

        if (component.Billboard != SpriteBillboardMode.None)
        {
            node.Add("billboard", component.Billboard.ToString());
        }
    }

    private static void SaveVideoSpriteComponent(VideoSpriteComponent component, JObject node)
    {
        SaveSceneComponent(component, node);
        node.Add("video", component.VideoName);

        // Written only when it differs from the default.
        if (component.Color != Color.White)
        {
            var colorNode = new JObject();
            component.Color.Save(colorNode);
            node.Add("color", colorNode);
        }

        if (component.DrawOrder != 0)
        {
            node.Add("draw_order", component.DrawOrder);
        }

        if (component.SoundBus != AudioBusNames.Music)
        {
            node.Add("sound_bus", component.SoundBus);
        }

        if (component.Placement != VideoPlacement.Sprite)
        {
            node.Add("placement", VideoSpriteComponent.GetPlacementName(component.Placement));
        }
    }

    private static void SaveTileMapComponent(TileMapComponent component, JObject node)
    {
        SaveSceneComponent(component, node);
        node.Add("tile_map_data_asset_id", component.TileMapDataAssetId);
    }

    private static void SaveSoundEmitterComponent(SoundEmitterComponent component, JObject node)
    {
        SaveSceneComponent(component, node);
        node.Add("sound_asset_id", component.SoundAssetId.ToString());
        node.Add("play_on_start", component.PlayOnStart);
        node.Add("bus_name", component.BusName);
        node.Add("volume_override", component.VolumeOverride);
        node.Add("pitch_override", component.PitchOverride);
        node.Add("is_looped_override", component.IsLoopedOverride.HasValue
            ? new JValue(component.IsLoopedOverride.Value)
            : JValue.CreateNull());
    }

    /// <summary>
    /// ADR-0261: the settings of the flare, each written only when it differs from its default, and the list of its
    /// elements, always written; the four keys that place and paint an element are always written, its intensity and its
    /// fade only when they differ from their default. <see cref="LensFlareComponent.Load"/> reads them back.
    /// </summary>
    /// <summary>ADR-0313: the bound cutscene, its roles and its parameters, read back by CutsceneBindingComponent.Load. The
    /// maps are written in ordinal order of their names, so a save gives the same file. ADR-0383: then the companions.</summary>
    private static void SaveCutsceneBindingComponent(CutsceneBindingComponent component, JObject node)
    {
        SaveEntityComponent(component, node);
        node.Add(CutsceneBindingComponent.CutsceneAssetIdKey, component.CutsceneAssetId);

        var roles = new JObject();
        foreach (var pair in component.Roles)
        {
            roles.Add(pair.Key, pair.Value);
        }

        node.Add(CutsceneBindingComponent.RolesKey, roles);

        var parameters = new JObject();
        foreach (var pair in component.Parameters)
        {
            parameters.Add(pair.Key, pair.Value);
        }

        node.Add(CutsceneBindingComponent.ParametersKey, parameters);

        // ADR-0383: the companions, in their order, only when there are some; a start of 0 is not written.
        if (component.Companions.Count == 0)
        {
            return;
        }

        var companions = new JArray();
        for (int index = 0; index < component.Companions.Count; index++)
        {
            CutscenePreviewCompanion companion = component.Companions[index];
            var entry = new JObject { { CutsceneBindingComponent.CutsceneAssetIdKey, companion.CutsceneAssetId } };
            if (companion.StartSeconds != 0f)
            {
                entry.Add(CutsceneBindingComponent.CompanionStartSecondsKey, companion.StartSeconds);
            }

            companions.Add(entry);
        }

        node.Add(CutsceneBindingComponent.CompanionsKey, companions);
    }

    private static void SaveLensFlareComponent(LensFlareComponent component, JObject node)
    {
        SaveSceneComponent(component, node);

        if (component.CameraRelative)
        {
            node.Add("camera_relative", true);
        }

        if (component.Intensity != 1f)
        {
            node.Add("intensity", component.Intensity);
        }

        if (component.Size != LensFlareComponent.DefaultSize)
        {
            node.Add("size", component.Size);
        }

        if (component.EdgeFadeStart != 0f)
        {
            node.Add("edge_fade_start", component.EdgeFadeStart);
        }

        // ADR-0262: the occlusion settings, additive keys, written only when they differ from their default.
        if (component.Occlusion)
        {
            node.Add("occlusion", true);
        }

        if (component.OcclusionSize != LensFlareComponent.DefaultOcclusionSize)
        {
            node.Add("occlusion_size", component.OcclusionSize);
        }

        if (component.OcclusionFadeSpeed != LensFlareComponent.DefaultOcclusionFadeSpeed)
        {
            node.Add("occlusion_fade_speed", component.OcclusionFadeSpeed);
        }

        var elementsArray = new JArray();
        foreach (var element in component.Elements)
        {
            // A null entry is skipped, as the layout skips it.
            if (element == null)
            {
                continue;
            }

            var elementNode = new JObject
            {
                { "texture_asset_id", element.TextureAssetId.ToString() },
                { "position", element.Position },
                { "scale", element.Scale },
            };

            var colorNode = new JObject();
            element.Color.Save(colorNode);
            elementNode.Add("color", colorNode);

            if (element.Intensity != 1f)
            {
                elementNode.Add("intensity", element.Intensity);
            }

            if (!element.FadesAtScreenEdge)
            {
                elementNode.Add("fades_at_screen_edge", false);
            }

            elementsArray.Add(elementNode);
        }

        node.Add("elements", elementsArray);
    }

    private static void SaveParticleSystemComponent(ParticleSystemComponent component, JObject node)
    {
        SaveSceneComponent(component, node);
        node.Add("particle_effect_asset_id", component.ParticleEffectAssetId.ToString());
        node.Add("play_on_start", component.PlayOnStart);
        if (component.LoopingOverride is { } looping)
        {
            node.Add("looping_override", looping);
        }

        node.Add("simulate_in_editor", component.SimulateInEditor);
        node.Add("simulation_speed", component.SimulationSpeed);
        node.Add("emission_scale", component.EmissionScale);
        if (component.DrawOrder != 0)
        {
            node.Add("draw_order", component.DrawOrder);
        }

        var colorTintNode = new JObject();
        component.ColorTint.Save(colorTintNode);
        node.Add("color_tint", colorTintNode);

        if (component.ParameterOverrides.Count > 0)
        {
            var parameters = new JObject();
            foreach ((string name, var value) in component.ParameterOverrides.OrderBy(static entry => entry.Key, StringComparer.Ordinal))
            {
                parameters.Add(name, value.Type switch
                {
                    ParticleParameterType.Number => value.Number,
                    ParticleParameterType.Vector => new JObject { ["x"] = value.Vector.X, ["y"] = value.Vector.Y, ["z"] = value.Vector.Z },
                    _ => new JObject { ["r"] = value.Color.R, ["g"] = value.Color.G, ["b"] = value.Color.B, ["a"] = value.Color.A },
                });
            }
            node.Add("parameters", parameters);
        }
    }

    private static void SavePhysicsBaseComponent(PhysicsBaseComponent component, JObject node)
    {
        SaveSceneComponent(component, node);

        var physicsDefinitionNode = new JObject();
        SavePhysicsDefinition(component.PhysicsDefinition, physicsDefinitionNode);
        node.Add("physics_definition", physicsDefinitionNode);
    }

    private static void SaveLightComponent(LightComponent component, JObject node)
    {
        SaveSceneComponent(component, node);

        node.Add("light_type", component.Type.ConvertToString());

        var colorNode = new JObject();
        component.Color.Save(colorNode);
        node.Add("color", colorNode);

        var specularColorNode = new JObject();
        component.SpecularColor.Save(specularColorNode);
        node.Add("specular_color", specularColorNode);

        node.Add("intensity", component.Intensity);
        node.Add("range", component.Range);
        node.Add("inner_cone_angle_degrees", component.InnerConeAngleDegrees);
        node.Add("outer_cone_angle_degrees", component.OuterConeAngleDegrees);
        node.Add("cast_shadows", component.CastShadows);
        SaveLightingLayers(component.LightingLayers, node);
    }

    /// <summary>
    /// <see cref="StaticModelSubMeshComponent"/> is the one <see cref="PrimitiveComponent"/> subclass of the engine
    /// whose case in <see cref="SaveComponent"/> does not call this, so its own <c>cast_shadows</c> and
    /// <c>receive_shadows</c> are never written even though <see cref="PrimitiveComponent.Load"/>
    /// reads both (defaulting to true). That gap is unreachable today, so it is recorded here rather
    /// than fixed: <see cref="SaveStaticModelComponent"/> skips every generated sub-mesh child
    /// outright, and a generated sub-mesh resolves its flags from the ancestor
    /// <see cref="StaticModelComponent"/> (which does write them) instead of from its own. Only a
    /// manually added, non-generated sub-mesh - the "future use" case the class documents - would
    /// lose its own flags, and nothing produces one yet.
    /// </summary>
    private static void SavePrimitiveComponentFlags(PrimitiveComponent component, JObject node)
    {
        node.Add("cast_shadows", component.CastShadows);
        node.Add("receive_shadows", component.ReceiveShadows);
        SavePrimitiveComponentLighting(component, node);
    }

    // Also called for the components without a case of their own, which reach no other method of this file that writes these settings.
    private static void SavePrimitiveComponentLighting(PrimitiveComponent component, JObject node)
    {
        SaveLightingLayers(component.LightingLayers, node);
        if (component.AmbientOverride is { } ambient)
        {
            var ambientNode = new JObject();
            ambient.Save(ambientNode);
            node.Add("ambient_override", ambientNode);
        }
    }

    // Written only when it is not the default one, so a world that sets no layer is saved as before (ADR-0608).
    private static void SaveLightingLayers(LightingLayers layers, JObject node)
    {
        if (layers != LightingLayers.Default)
        {
            node.Add(LightingLayersText.Key, LightingLayersText.Format(layers));
        }
    }

    private static bool ShouldSaveComponent(EntityComponent component)
    {
        return EditorSavedComponents.IsSaved(component);
    }

    private static void SaveCollisionComponent(CollisionComponent component, JObject node)
    {
        SavePhysicsBaseComponent(component, node);
        string owner = $"Entity '{component.Owner?.Name}'";
        node.AddArray("fixtures", component.Fixtures, (ColliderFixture fixture, JObject fixtureNode) => SaveColliderFixture(fixture, fixtureNode, owner));
    }

    /// <summary>
    /// E3.d.0: <see cref="CharacterControllerComponent"/> is an <see cref="EntityComponent"/> (not a
    /// <see cref="SceneComponent"/>), so without this case it fell into the generic
    /// <c>default:</c> branch, which only saves <c>ObjectBase</c> + <c>type</c> - its settings and
    /// control mode were silently dropped on every save even though <see cref="CharacterControllerComponent.Load"/>
    /// reads both back. Keys mirror exactly what <see cref="CharacterControllerSettings.Load"/> reads.
    /// </summary>
    private static void SaveCharacterControllerComponent(CharacterControllerComponent component, JObject node)
    {
        SaveEntityComponent(component, node);

        var settings = component.Settings;
        var settingsNode = new JObject();
        settingsNode.Add("radius", settings.Radius);
        settingsNode.Add("height", settings.Height);
        settingsNode.Add("skin_width", settings.SkinWidth);
        settingsNode.Add("max_horizontal_speed", settings.MaxHorizontalSpeed);
        settingsNode.Add("acceleration", settings.Acceleration);
        settingsNode.Add("deceleration", settings.Deceleration);
        settingsNode.Add("gravity", settings.Gravity);
        settingsNode.Add("jump_speed", settings.JumpSpeed);
        settingsNode.Add("coyote_time_seconds", settings.CoyoteTimeSeconds);
        settingsNode.Add("jump_buffer_seconds", settings.JumpBufferSeconds);
        settingsNode.Add("dash_speed", settings.DashSpeed);
        settingsNode.Add("dash_duration_seconds", settings.DashDurationSeconds);
        settingsNode.Add("dash_cooldown_seconds", settings.DashCooldownSeconds);
        settingsNode.Add("max_slope_angle", settings.MaxSlopeAngle);
        settingsNode.Add("ground_snap_distance", settings.GroundSnapDistance);
        settingsNode.Add("step_height", settings.StepHeight);
        settingsNode.Add("collision_profile", settings.ProfileName);
        settingsNode.Add("hit_triggers", settings.HitTriggers);
        settingsNode.Add("walkability_mask", settings.WalkabilityMask);
        settingsNode.Add("max_fall_speed", settings.MaxFallSpeed);
        settingsNode.Add("min_move_distance", settings.MinMoveDistance);
        settingsNode.Add("ground_offset", settings.GroundOffset);
        settingsNode.Add("slope_mode", settings.SlopeMode.ToString());
        settingsNode.Add("probe_angle", settings.ProbeAngle);
        settingsNode.Add("deflect_step", settings.DeflectStep);
        settingsNode.Add("max_passes", settings.MaxPasses);
        settingsNode.Add("obstacle_contact_stops", settings.ObstacleContactStops);
        settingsNode.Add("front_wall_deflects", settings.FrontWallDeflects);
        settingsNode.Add("orient_to_heading", settings.OrientToHeading);
        settingsNode.Add("input_heading_offset", settings.InputHeadingOffset);
        settingsNode.Add("raises_push_on_contact", settings.RaisesPushOnContact);
        settingsNode.Add("raises_segment_events", settings.RaisesSegmentEvents);
        settingsNode.Add("field_move_mode", settings.FieldMoveMode.ToString());
        if (settings.FieldGroundSelection != CharacterFieldGroundSelection.AtOrBelowProbe)
        {
            settingsNode.Add("field_ground_selection", settings.FieldGroundSelection.ToString());
        }

        settingsNode.Add("raises_region_events", settings.RaisesRegionEvents);
        node.Add("settings", settingsNode);

        node.Add("control_mode", component.ControlMode.ToString());
    }

    /// <summary>
    /// Same defect as <see cref="SaveCharacterControllerComponent"/>:
    /// <see cref="DepthSortable2DComponent"/> is an <see cref="EntityComponent"/> rather than a
    /// <see cref="SceneComponent"/>, so without this case it reached the generic <c>default:</c>
    /// branch, which writes only <c>ObjectBase</c> + <c>type</c> - every depth-sort setting was
    /// dropped on save even though <see cref="DepthSortable2DComponent.Load"/> reads them all back.
    ///
    /// <c>sort_anchor_x</c>/<c>sort_anchor_y</c> are deliberately not written: Load reads the nested
    /// <c>sort_anchor</c> object first, then lets that flat pair override it component-wise, each
    /// defaulting to the value just read. The nested form alone therefore round-trips exactly, and
    /// writing both would store one anchor twice, with two places to diverge.
    /// </summary>
    private static void SaveDepthSortable2DComponent(DepthSortable2DComponent component, JObject node)
    {
        SaveEntityComponent(component, node);

        node.Add("render_pass", component.RenderPass.ToString());
        node.Add("sorting_layer", component.SortingLayer);
        node.Add("order_in_layer", component.OrderInLayer);
        node.Add("elevation", component.Elevation);

        var sortAnchorNode = new JObject();
        component.SortAnchorLocal.Save(sortAnchorNode);
        node.Add("sort_anchor", sortAnchorNode);

        node.Add("local_sort_offset", component.LocalSortOffset);
        node.Add("sort_mode", component.SortMode.ToString());
        node.Add("stable_id", component.StableId);
    }

    internal static void SaveColliderFixture(ColliderFixture fixture, JObject node, string owner)
    {
        var shapeNode = new JObject();
        SaveShape3d(fixture.Shape, shapeNode, owner);
        node.Add("shape", shapeNode);

        var localPositionNode = new JObject();
        fixture.LocalPosition.Save(localPositionNode);
        node.Add("local_position", localPositionNode);

        var localRotationNode = new JObject();
        fixture.LocalRotation.Save(localRotationNode);
        node.Add("local_rotation", localRotationNode);

        node.Add("collision_profile", fixture.ProfileName);
        node.Add("tag", fixture.Tag);
    }

    private static void SaveStaticModelComponent(StaticModelComponent component, JObject node)
    {
        SaveEntityComponent(component, node);

        var localTransformNode = new JObject();
        component.LocalTransform.Save(localTransformNode);
        node.Add("local_transform", localTransformNode);

        var childrenArray = new JArray();
        foreach (var child in component.Children)
        {
            if (!ShouldSaveComponent(child))
            {
                continue;
            }

            var childNode = new JObject();
            SaveComponent(child, childNode);
            childrenArray.Add(childNode);
        }

        node.Add("children_component", childrenArray);
        node.Add("static_model_asset_id", component.StaticModelAssetId.ToString());
        SavePrimitiveComponentFlags(component, node);
        SaveMeshRenderLayer(component.RenderLayer, component.BackgroundPriority, node);

        if (component.MaterialOverrides.Count > 0)
        {
            var materialOverridesArray = new JArray();
            foreach (var materialOverride in component.MaterialOverrides)
            {
                if (!materialOverride.HasAnyOverride)
                {
                    continue;
                }

                var overrideNode = new JObject();
                MaterialSlotOverrideJsonWriter.Save(materialOverride, overrideNode);
                materialOverridesArray.Add(overrideNode);
            }

            if (materialOverridesArray.Count > 0)
            {
                node.Add("material_slot_overrides", materialOverridesArray);
            }
        }
    }

    private static void SaveSkinnedMeshComponent(SkinnedMeshComponent component, JObject node)
    {
        SaveSceneComponent(component, node);
        SavePrimitiveComponentFlags(component, node);
        SaveMeshRenderLayer(component.RenderLayer, component.BackgroundPriority, node);
        // The id of the SkinnedMesh asset (.model), read back by SkinnedMeshComponent.Load; not the id of its rigged model.
        node.Add("skinned_mesh_id", component.SkinnedMeshAssetId);
        // Written only when it differs from the rigged model's mode, so a component that keeps it is saved as before.
        if (component.SkinningModeSelection != SkinningModeSelection.RiggedModelDefault)
        {
            node.Add("skinning_mode_selection", component.SkinningModeSelection.ToString());
        }

        if (component.RootMotionMode != RootMotionMode.Observe)
        {
            node.Add("root_motion_mode", component.RootMotionMode.ToString());
        }

        // Written only when set (ADR-0425), so a component without flipbooks is saved as before.
        SkinnedMeshTextureFlipbookJsonWriter.Save(component, node);
    }

    private static void SaveMeshRenderLayer(MeshRenderLayer layer, int priority, JObject node)
    {
        switch (layer)
        {
            case MeshRenderLayer.Default:
                return;
            case MeshRenderLayer.Background:
                node.Add("render_layer", "background");
                if (priority != 0)
                {
                    node.Add("background_priority", priority);
                }
                return;
            default:
                throw new InvalidDataException($"Invalid mesh render layer '{layer}'.");
        }
    }

    internal static void SavePhysicsDefinition(PhysicsDefinition definition, JObject node)
    {
        node.Add("physics_type", definition.PhysicsType.ConvertToString());
        node.Add("collision_profile", definition.ProfileName);
        node.Add("angular_damping", definition.AngularDamping);

        var angularFactorNode = new JObject();
        definition.AngularFactor.Save(angularFactorNode);
        node.Add("angular_factor", angularFactorNode);

        node.Add("friction", definition.Friction);
        node.Add("linear_damping", definition.LinearDamping);

        var linearFactorNode = new JObject();
        definition.LinearFactor.Save(linearFactorNode);
        node.Add("linear_factor", linearFactorNode);

        node.Add("sleep_threshold", definition.SleepThreshold);
        node.Add("mass", definition.Mass);
        node.Add("restitution", definition.Restitution);
        node.Add("apply_gravity", definition.ApplyGravity);

        if (definition.DebugColor is Color debugColor)
        {
            var debugColorNode = new JObject();
            debugColor.Save(debugColorNode);
            node.Add("debug_color", debugColorNode);
        }
        else
        {
            node.Add("debug_color", "null");
        }
    }
}