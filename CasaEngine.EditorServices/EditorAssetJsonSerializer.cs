using System.Reflection;
using CasaEngine.Engine.Input;
using CasaEngine.EditorServices.Audio;
using CasaEngine.EditorServices.Splines;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Data;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Assets.Textures;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Audio.Spatial;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Splines;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Framework.UserSettings;
using CasaEngine.Framework.Input;

using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.EditorServices;

internal static class EditorAssetJsonSerializer
{
    private static readonly FieldInfo? TextureAssetIdField = typeof(Texture).GetField("_texture2dAssetId", BindingFlags.Instance | BindingFlags.NonPublic);

    public static bool TrySerialize(object asset, out JObject rootObject)
    {
        rootObject = new JObject();

        switch (asset)
        {
            case ButtonsMapping buttonsMapping:
                SaveButtonsMapping(buttonsMapping, rootObject);
                return true;

            case UserSettingsAsset userSettingsAsset:
                SaveUserSettingsAsset(userSettingsAsset, rootObject);
                return true;

            case Animation2dData animation2dData:
                SaveAnimation2dData(animation2dData, rootObject);
                return true;

            case DirectionalAnimation2dData directionalAnimation2dData:
                SaveDirectionalAnimation2dData(directionalAnimation2dData, rootObject);
                return true;

            case Entity entity:
                EditorEntityJsonSerializer.SaveEntity(entity, rootObject);
                return true;

            case World world:
                EditorEntityJsonSerializer.SaveWorld(world, rootObject);
                return true;

            case PlayerStartupSettings playerStartupSettings:
                SavePlayerStartupSettings(playerStartupSettings, rootObject);
                return true;

            case LitDiffuseMaterial litDiffuseMaterial:
                SaveLitDiffuseMaterial(litDiffuseMaterial, rootObject);
                return true;

            case UnlitTextureMaterial unlitTextureMaterial:
                SaveUnlitTextureMaterial(unlitTextureMaterial, rootObject);
                return true;

            case MaterialAsset materialAsset:
                SaveMaterialAsset(materialAsset, rootObject);
                return true;

            case ParticleEffectAsset particleEffectAsset:
                SaveParticleEffectAsset(particleEffectAsset, rootObject);
                return true;

            case SpriteData spriteData:
                SaveSpriteData(spriteData, rootObject);
                return true;

            case TileMapData tileMapData:
                SaveTileMapData(tileMapData, rootObject);
                return true;

            case TileSetData tileSetData:
                SaveTileSetData(tileSetData, rootObject);
                return true;

            case UIScreenAsset uiScreenAsset:
                SaveUIScreenAsset(uiScreenAsset, rootObject);
                return true;

            case StaticModel staticModel:
                SaveStaticModel(staticModel, rootObject);
                return true;

            case SkeletonAsset skeletonAsset:
                SaveSkeletonAsset(skeletonAsset, rootObject);
                return true;

            case AnimationClipAsset animationClipAsset:
                SaveAnimationClipAsset(animationClipAsset, rootObject);
                return true;

            case SkinnedMeshAsset skinnedMeshAsset:
                SaveSkinnedMeshAsset(skinnedMeshAsset, rootObject);
                return true;

            case Texture texture:
                SaveTexture(texture, rootObject);
                return true;

            case SoundAsset soundAsset:
                SaveSoundAsset(soundAsset, rootObject);
                return true;

            case AudioMixerAsset audioMixerAsset:
                EditorAudioMixerAssetJsonWriter.Save(audioMixerAsset, rootObject);
                return true;

            case CutsceneAsset cutsceneAsset:
                CutsceneAssetJsonSerializer.Save(cutsceneAsset, rootObject);
                return true;

            case VisualEffectAsset visualEffectAsset:
                VisualEffectAssetJsonSerializer.Save(visualEffectAsset, rootObject);
                return true;

            case SplineAsset splineAsset:
                EditorSplineAssetJsonWriter.Save(splineAsset, rootObject);
                return true;

            case TypedDataAsset typedDataAsset:
                rootObject = typedDataAsset.CopyDocument();
                return true;

            default:
                rootObject = null!;
                return false;
        }
    }

    private static void SaveObjectBase(ObjectBase objectBase, JObject node)
    {
        EditorJsonSaveHelper.SaveObjectBase(objectBase, node);
    }

    // The keys PlayerStartupSettings.Load reads, under their current names: the legacy "hud_classClass" is read, never written (ADR-0077).
    private static void SavePlayerStartupSettings(PlayerStartupSettings playerStartupSettings, JObject node)
    {
        SaveObjectBase(playerStartupSettings, node);
        node.Add("default_pawn_asset_id", playerStartupSettings.DefaultPawnAssetId);
        node.Add("player_controller_class", playerStartupSettings.PlayerControllerClass);
        node.Add("ai_controller_class", playerStartupSettings.AIControllerClass);
        node.Add("hud_class", playerStartupSettings.HUDClass);
    }

    private static void SaveButtonsMapping(ButtonsMapping buttonsMapping, JObject node)
    {
        SaveObjectBase(buttonsMapping, node);

        var buttonsArrayNode = new JArray();
        foreach (var button in buttonsMapping.Buttons)
        {
            var buttonNode = new JObject();
            SaveInputMapping(button, buttonNode);
            buttonsArrayNode.Add(buttonNode);
        }

        node.Add("buttons", buttonsArrayNode);

        if (buttonsMapping.RepeatInitialDelayMs.HasValue)
        {
            node.Add("repeat_initial_delay_ms", buttonsMapping.RepeatInitialDelayMs.Value);
        }

        if (buttonsMapping.RepeatIntervalMs.HasValue)
        {
            node.Add("repeat_interval_ms", buttonsMapping.RepeatIntervalMs.Value);
        }

        // Only written when there are some, so a mapping without sequences saves as it always did.
        if (buttonsMapping.Directions is { } directions)
        {
            node.Add("directions", new JObject
            {
                ["up"] = directions.Up,
                ["down"] = directions.Down,
                ["left"] = directions.Left,
                ["right"] = directions.Right,
            });
        }

        if (buttonsMapping.Sequences.Count > 0)
        {
            var sequencesNode = new JArray();
            foreach (var sequence in buttonsMapping.Sequences)
            {
                var stepsNode = new JArray();
                foreach (var step in sequence.Steps)
                {
                    stepsNode.Add(SaveInputSequenceStep(step));
                }

                sequencesNode.Add(new JObject { ["name"] = sequence.Name, ["steps"] = stepsNode });
            }

            node.Add("sequences", sequencesNode);
        }
    }

    private static JObject SaveInputSequenceStep(InputSequenceStep step)
    {
        var node = new JObject();
        if (step.Kind == InputSequenceStepKind.Rotation)
        {
            node.Add("rotation", step.Sense.ToString());
        }
        else
        {
            node.Add("press", step.Action);
        }

        AddWhenSet(node, "count", step.Count);
        AddWhenSet(node, "degrees", step.Degrees);
        AddWhenSet(node, "duration", step.Duration);
        AddWhenSet(node, "within", step.Within);
        return node;
    }

    private static void AddWhenSet<T>(JObject node, string key, T? value)
        where T : struct
    {
        if (value.HasValue)
        {
            node.Add(key, new JValue(value.Value));
        }
    }

    private static void SaveUserSettingsAsset(UserSettingsAsset asset, JObject node)
    {
        SaveObjectBase(asset, node);

        var settings = new JArray();
        foreach (var setting in asset.Settings)
        {
            var settingNode = new JObject { ["name"] = setting.Name };
            switch (setting.Type)
            {
                case UserSettingType.Choice:
                    settingNode["type"] = "choice";
                    settingNode["values"] = new JArray(setting.Values);
                    settingNode["default"] = setting.Default;
                    break;

                case UserSettingType.Boolean:
                    settingNode["type"] = "boolean";
                    settingNode["default"] = setting.Default == UserSettingDefinition.TrueText;
                    break;

                case UserSettingType.InputBindings:
                    settingNode["type"] = "input_bindings";
                    settingNode["player"] = setting.Player;
                    settingNode["actions"] = new JArray(setting.Actions);
                    break;

                default:
                    throw new InvalidOperationException($"User setting '{setting.Name}' has the unknown type '{setting.Type}'.");
            }

            if (setting.EngineTarget != null)
            {
                settingNode["engine_target"] = setting.EngineTarget;
            }

            settings.Add(settingNode);
        }

        node.Add("settings", settings);
    }

    private static JObject SaveAxisDeadZone(AxisDeadZone axisDeadZone)
        => new()
        {
            ["shape"] = axisDeadZone.Shape.ToString(),
            ["lower"] = axisDeadZone.Lower,
            ["upper"] = axisDeadZone.Upper,
        };

    private static void SaveInputMapping(InputMapping inputMapping, JObject node)
    {
        SaveObjectBase(inputMapping, node);

        node.Add("game_pad_number", inputMapping.GamePadNumber.ToString());
        node.Add("button_behavior", inputMapping.ButtonBehavior.ToString());
        node.Add("analog_axis", inputMapping.AnalogAxis.ToString());
        node.Add("invert", inputMapping.Invert);
        node.Add("dead_zone", inputMapping.DeadZone);

        // ADR-0342: only written when there is one, so an entry without it saves as it always did.
        if (inputMapping.AxisDeadZone != null)
        {
            node.Add("axis_dead_zone", SaveAxisDeadZone(inputMapping.AxisDeadZone));
        }

        var keyButtonNode = new JObject();
        SaveKeyButton(inputMapping.KeyButton, keyButtonNode);
        node.Add("key_button", keyButtonNode);

        var alternativeKeyButtonNode = new JObject();
        SaveKeyButton(inputMapping.AlternativeKeyButton, alternativeKeyButtonNode);
        node.Add("alternative_key_button", alternativeKeyButtonNode);

        // ADR-0336: only written when there is one, so a mapping without extra bindings saves as it always did.
        if (inputMapping.AdditionalBindings.Count > 0)
        {
            var bindingsNode = new JArray();
            foreach (var binding in inputMapping.AdditionalBindings)
            {
                var bindingNode = new JObject();
                if (binding.IsHalfAxis)
                {
                    bindingNode.Add("analog_axis", binding.AnalogAxis.ToString());
                    bindingNode.Add("invert", binding.Invert);
                    bindingNode.Add("dead_zone", binding.DeadZone);

                    // ADR-0338: only written when it is not the default, so an older binding saves as it was.
                    if (binding.ReleaseThreshold != InputBinding.DefaultReleaseThreshold)
                    {
                        bindingNode.Add("release_threshold", binding.ReleaseThreshold);
                    }

                    // ADR-0342: only written when there is one.
                    if (binding.AxisDeadZone != null)
                    {
                        bindingNode.Add("axis_dead_zone", SaveAxisDeadZone(binding.AxisDeadZone));
                    }
                }
                else
                {
                    SaveKeyButton(binding.KeyButton, bindingNode);
                }

                bindingsNode.Add(bindingNode);
            }

            node.Add("additional_bindings", bindingsNode);
        }
    }

    private static void SaveKeyButton(KeyButton keyButton, JObject node)
    {
        node.Add("key", keyButton.Key.ToString());
        node.Add("game_pad_button", keyButton.GamePadButton.ToString());
        node.Add("mouse_button", keyButton.MouseButton.ToString());
        node.Add("input_device", keyButton.InputDevice.ToString());
    }

    private static void SaveAnimation2dData(Animation2dData animation2dData, JObject node)
    {
        SaveObjectBase(animation2dData, node);
        animation2dData.EnsureTrackNames();
        node.Add("animation_type", animation2dData.AnimationType.ToString());
        node.Add("event_track_name", animation2dData.GetEventTrackName());

        if (animation2dData.Parts.Count > 0)
        {
            var partsArrayNode = new JArray();
            foreach (var part in animation2dData.Parts)
            {
                partsArrayNode.Add(SaveAnimation2dPartData(part));
            }

            node.Add("parts", partsArrayNode);
        }

        if (animation2dData.Tracks.Count > 0)
        {
            var tracksArrayNode = new JArray();
            for (var trackIndex = 0; trackIndex < animation2dData.Tracks.Count; trackIndex++)
            {
                tracksArrayNode.Add(SaveAnimation2dTrackData(animation2dData.Tracks[trackIndex], animation2dData.GetTrackName(trackIndex)));
            }

            node.Add("tracks", tracksArrayNode);
        }

        var persistedEvents = new JArray();
        foreach (var animationEvent in animation2dData.Events)
        {
            if (string.Equals(animationEvent.EventName, Animation2dEventNames.Restart, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            persistedEvents.Add(AnimationEventAssetJsonSerializer.Save(animationEvent));
        }

        if (persistedEvents.Count > 0)
        {
            node.Add("events", persistedEvents);
        }

        if (animation2dData.CollisionKeyframes.Count > 0)
        {
            var collisionKeyframesArrayNode = new JArray();
            foreach (var collisionKeyframe in animation2dData.CollisionKeyframes)
            {
                collisionKeyframesArrayNode.Add(SaveAnimation2dCollisionKeyframeData(collisionKeyframe));
            }

            node.Add("collision_keyframes", collisionKeyframesArrayNode);
        }
    }

    private static void SaveDirectionalAnimation2dData(DirectionalAnimation2dData directionalAnimation2dData, JObject node)
    {
        SaveObjectBase(directionalAnimation2dData, node);

        var directionsArrayNode = new JArray();
        foreach (var direction in directionalAnimation2dData.Directions)
        {
            var directionNode = new JObject
            {
                ["angle_degrees"] = direction.AngleDegrees,
                ["animation_id"] = direction.AnimationId,
            };
            if (direction.FlipX)
            {
                directionNode.Add("flip_x", true);
            }

            directionsArrayNode.Add(directionNode);
        }

        node.Add("directions", directionsArrayNode);
    }

    private static JObject SaveAnimation2dCollisionKeyframeData(Animation2dCollisionKeyframeData collisionKeyframe)
    {
        var fixturesArrayNode = new JArray();
        foreach (var fixture in collisionKeyframe.Fixtures)
        {
            var fixtureNode = new JObject();
            EditorEntityJsonSerializer.SaveColliderFixture(fixture, fixtureNode);
            fixturesArrayNode.Add(fixtureNode);
        }

        return new JObject
        {
            ["time_seconds"] = collisionKeyframe.TimeSeconds,
            ["fixtures"] = fixturesArrayNode,
        };
    }

    private static JObject SaveAnimation2dPartData(Animation2dPartData part)
    {
        var positionNode = new JObject();
        part.DefaultPosition.Save(positionNode);

        return new JObject
        {
            ["id"] = part.Id,
            ["name"] = part.Name,
            ["default_sprite_id"] = part.DefaultSpriteId,
            ["default_position"] = positionNode,
            ["default_rotation"] = part.DefaultRotation,
            ["default_draw_order"] = part.DefaultDrawOrder,
            ["default_visible"] = part.DefaultVisible,
            ["default_flip_x"] = part.DefaultFlipX,
            ["default_flip_y"] = part.DefaultFlipY,
        };
    }

    private static JObject SaveAnimation2dTrackData(Animation2dTrackData track, string trackName)
    {
        var node = new JObject
        {
            ["name"] = trackName,
            ["target_part_id"] = track.TargetPartId,
            ["property"] = track.Property.ToString(),
            ["interpolation"] = track.Interpolation.ToString(),
        };

        AddGuidKeyframes(node, "sprite_keyframes", track.SpriteKeyframes);
        AddVector2Keyframes(node, "position_keyframes", track.PositionKeyframes);
        AddBoolKeyframes(node, "visible_keyframes", track.VisibleKeyframes);
        AddIntKeyframes(node, "draw_order_keyframes", track.DrawOrderKeyframes);
        AddBoolKeyframes(node, "flip_keyframes", track.FlipKeyframes);
        AddFloatKeyframes(node, "rotation_keyframes", track.RotationKeyframes);
        AddCornersKeyframes(node, "corner_keyframes", track.CornerKeyframes);

        return node;
    }

    // ADR-0069: written only when the list is not empty; a disabled key carries no corners nor offset.
    private static void AddCornersKeyframes(JObject node, string key, IReadOnlyList<Animation2dCornersKeyframeData> keyframes)
    {
        if (keyframes.Count == 0)
        {
            return;
        }

        var keyframesNode = new JArray();
        foreach (var keyframe in keyframes)
        {
            var keyframeNode = new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["enabled"] = keyframe.Enabled,
            };

            if (keyframe.Enabled)
            {
                AddCornerVector(keyframeNode, "top_left", keyframe.TopLeft);
                AddCornerVector(keyframeNode, "top_right", keyframe.TopRight);
                AddCornerVector(keyframeNode, "bottom_left", keyframe.BottomLeft);
                AddCornerVector(keyframeNode, "bottom_right", keyframe.BottomRight);
                keyframeNode["source_offset"] = new JObject
                {
                    ["x"] = keyframe.SourceOffset.X,
                    ["y"] = keyframe.SourceOffset.Y,
                };
            }

            keyframesNode.Add(keyframeNode);
        }

        node.Add(key, keyframesNode);
    }

    private static void AddCornerVector(JObject keyframeNode, string key, Microsoft.Xna.Framework.Vector2 value)
    {
        var valueNode = new JObject();
        value.Save(valueNode);
        keyframeNode[key] = valueNode;
    }

    private static void AddGuidKeyframes(JObject node, string key, IReadOnlyList<Animation2dGuidKeyframeData> keyframes)
    {
        if (keyframes.Count == 0)
        {
            return;
        }

        var keyframesNode = new JArray();
        foreach (var keyframe in keyframes)
        {
            keyframesNode.Add(new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["value"] = keyframe.Value,
            });
        }

        node.Add(key, keyframesNode);
    }

    private static void AddVector2Keyframes(JObject node, string key, IReadOnlyList<Animation2dVector2KeyframeData> keyframes)
    {
        if (keyframes.Count == 0)
        {
            return;
        }

        var keyframesNode = new JArray();
        foreach (var keyframe in keyframes)
        {
            var valueNode = new JObject();
            keyframe.Value.Save(valueNode);
            keyframesNode.Add(new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["value"] = valueNode,
            });
        }

        node.Add(key, keyframesNode);
    }

    private static void AddBoolKeyframes(JObject node, string key, IReadOnlyList<Animation2dBoolKeyframeData> keyframes)
    {
        if (keyframes.Count == 0)
        {
            return;
        }

        var keyframesNode = new JArray();
        foreach (var keyframe in keyframes)
        {
            keyframesNode.Add(new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["value"] = keyframe.Value,
            });
        }

        node.Add(key, keyframesNode);
    }

    private static void AddIntKeyframes(JObject node, string key, IReadOnlyList<Animation2dIntKeyframeData> keyframes)
    {
        if (keyframes.Count == 0)
        {
            return;
        }

        var keyframesNode = new JArray();
        foreach (var keyframe in keyframes)
        {
            keyframesNode.Add(new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["value"] = keyframe.Value,
            });
        }

        node.Add(key, keyframesNode);
    }

    private static void AddFloatKeyframes(JObject node, string key, IReadOnlyList<Animation2dFloatKeyframeData> keyframes)
    {
        if (keyframes.Count == 0)
        {
            return;
        }

        var keyframesNode = new JArray();
        foreach (var keyframe in keyframes)
        {
            keyframesNode.Add(new JObject
            {
                ["time_seconds"] = keyframe.TimeSeconds,
                ["value"] = keyframe.Value,
            });
        }

        node.Add(key, keyframesNode);
    }

    private static void SaveSpriteData(SpriteData spriteData, JObject node)
    {
        SaveObjectBase(spriteData, node);
        node.Add("sprite_sheet_asset_id", spriteData.SpriteSheetAssetId);

        var locationNode = new JObject();
        spriteData.PositionInTexture.Save(locationNode);
        node.Add("location", locationNode);

        var hotspotNode = new JObject();
        spriteData.Origin.Save(hotspotNode);
        node.Add("hotspot", hotspotNode);

        if (spriteData.PsxSemiTransparency != SpritePsxSemiTransparency.None)
        {
            node.Add(SpriteData.PsxSemiTransparencyKey, spriteData.PsxSemiTransparency.ToString());
        }

        var collisionsArray = new JArray();
        foreach (var collisionShape in spriteData.CollisionShapes)
        {
            var collisionNode = new JObject();
            EditorEntityJsonSerializer.SaveCollision2d(collisionShape, collisionNode);
            collisionsArray.Add(collisionNode);
        }

        node.Add("collisions", collisionsArray);

        var socketsArray = new JArray();
        foreach (var socket in spriteData.Sockets)
        {
            var socketNode = new JObject();
            SaveSocket(socket, socketNode);
            socketsArray.Add(socketNode);
        }

        node.Add("sockets", socketsArray);
    }

    private static void SaveSocket(Socket socket, JObject node)
    {
        node.Add("name", socket.Name);

        var positionNode = new JObject();
        socket.Position.Save(positionNode);
        node.Add("position", positionNode);
    }

    private static void SaveTileMapData(TileMapData tileMapData, JObject node)
    {
        SaveObjectBase(tileMapData, node);

        var mapSizeNode = new JObject();
        tileMapData.MapSize.Save(mapSizeNode);
        node.Add("map_size", mapSizeNode);
        node.Add("tile_set_asset_id", tileMapData.TileSetDataAssetId);
        if (tileMapData.TileSetDataAssetIds.Count > 1)
        {
            node.Add("tile_set_asset_ids", new JArray(tileMapData.TileSetDataAssetIds));
        }
        SaveCustomProperties(tileMapData.CustomProperties, node);

        var layersArray = new JArray();
        foreach (var layer in tileMapData.Layers)
        {
            var layerNode = new JObject();
            SaveTileMapLayerData(layer, layerNode);
            layersArray.Add(layerNode);
        }

        node.Add("layers", layersArray);

        if (tileMapData.ObjectLayers.Count > 0)
        {
            var objectLayersArray = new JArray();
            foreach (var objectLayer in tileMapData.ObjectLayers)
            {
                var objectLayerNode = new JObject();
                SaveTileMapObjectLayerData(objectLayer, objectLayerNode);
                objectLayersArray.Add(objectLayerNode);
            }

            node.Add("object_layers", objectLayersArray);
        }
    }

    private static void SaveTileSetData(TileSetData tileSetData, JObject node)
    {
        SaveObjectBase(tileSetData, node);
        node.Add("sprite_sheet_asset_id", tileSetData.SpriteSheetAssetId);

        var tileSizeNode = new JObject();
        tileSetData.TileSize.Save(tileSizeNode);
        node.Add("tile_size", tileSizeNode);

        var tilesArray = new JArray();
        foreach (var tile in tileSetData.Tiles)
        {
            var tileNode = new JObject();
            SaveTileData(tile, tileNode);
            tilesArray.Add(tileNode);
        }

        node.Add("tiles", tilesArray);
    }

    private static void SaveUIScreenAsset(UIScreenAsset uiScreenAsset, JObject node)
    {
        SaveObjectBase(uiScreenAsset, node);
        node.Add("source_xaml_file", uiScreenAsset.SourceXamlFile);
        node.Add("theme_name", uiScreenAsset.ThemeName);

        if (!string.IsNullOrWhiteSpace(uiScreenAsset.ScreenClassName))
        {
            node.Add("screen_class_name", uiScreenAsset.ScreenClassName);
        }

        var previewResolutionNode = new JObject();
        uiScreenAsset.PreviewResolution.Save(previewResolutionNode);
        node.Add("preview_resolution", previewResolutionNode);

        node.Add("resource_files", new JArray(uiScreenAsset.ResourceFiles));

        if (!string.IsNullOrWhiteSpace(uiScreenAsset.DesignTimeDataFile))
        {
            node.Add("design_time_data_file", uiScreenAsset.DesignTimeDataFile);
        }

        if (uiScreenAsset.IsModal)
        {
            node.Add("is_modal", true);
        }

        if (uiScreenAsset.FillView)
        {
            node.Add("fill_view", true);
        }

        if (uiScreenAsset.Parameters.Count > 0)
        {
            node.Add("parameters", SaveUIScreenParameters(uiScreenAsset.Parameters));
        }

        AddTextOrChoiceWhenSet(node, "default_focus", uiScreenAsset.DefaultFocus, uiScreenAsset.DefaultFocusByParameter);

        if (uiScreenAsset.FocusWrap != UIScreenFocusWrap.None)
        {
            node.Add("focus_wrap", UIScreenFocusWrapNames.ToName(uiScreenAsset.FocusWrap));
        }

        if (uiScreenAsset.NavigationDirections != UIScreenNavigationDirections.All)
        {
            node.Add("navigation_directions", UIScreenNavigationDirectionsNames.ToName(uiScreenAsset.NavigationDirections));
        }

        if (!string.IsNullOrWhiteSpace(uiScreenAsset.CancelCommand))
        {
            node.Add("cancel_command", uiScreenAsset.CancelCommand);
        }

        if (!string.IsNullOrWhiteSpace(uiScreenAsset.MoveCommand))
        {
            node.Add("move_command", uiScreenAsset.MoveCommand);
        }

        AddTextOrChoiceWhenSet(node, "on_open_command", uiScreenAsset.OnOpenCommand, uiScreenAsset.OnOpenCommandByParameter);

        if (uiScreenAsset.FocusMarkers.Count > 0)
        {
            var markersNode = new JArray();
            foreach (var marker in uiScreenAsset.FocusMarkers)
            {
                markersNode.Add(new JObject { ["element"] = marker.Element, ["marker"] = marker.Marker });
            }

            node.Add("focus_markers", markersNode);
        }

        if (uiScreenAsset.HideFocusMarkersWhileBlocked)
        {
            node.Add("hide_focus_markers_while_blocked", true);
        }

        if (uiScreenAsset.Fonts.Count > 0)
        {
            node.Add("fonts", new JArray(uiScreenAsset.Fonts));
        }

        if (uiScreenAsset.UICommands.Count > 0)
        {
            var commandsNode = new JArray();
            foreach (var command in uiScreenAsset.UICommands)
            {
                commandsNode.Add(SaveUIScreenCommand(command));
            }

            node.Add("ui_commands", commandsNode);
        }

        if (uiScreenAsset.UIAnimations.Count > 0)
        {
            var animationsNode = new JArray();
            foreach (var animation in uiScreenAsset.UIAnimations)
            {
                var animationNode = new JObject { ["name"] = animation.Name };
                if (animation.Animation != null)
                {
                    animationNode.Add("animation", animation.Animation.DeepClone());
                }

                if (!string.IsNullOrWhiteSpace(animation.CompletedCommand))
                {
                    animationNode.Add("completed_command", animation.CompletedCommand);
                }

                animationsNode.Add(animationNode);
            }

            node.Add("ui_animations", animationsNode);
        }

        if (uiScreenAsset.InputCommands.Count > 0)
        {
            var inputCommandsNode = new JArray();
            foreach (var inputCommand in uiScreenAsset.InputCommands)
            {
                inputCommandsNode.Add(new JObject { ["input"] = inputCommand.Input, ["command"] = inputCommand.Command });
            }

            node.Add("input_commands", inputCommandsNode);
        }

        if (uiScreenAsset.RemembersState)
        {
            node.Add("remember_state", true);
        }

        if (uiScreenAsset.Selectors.Count > 0)
        {
            var selectorsNode = new JArray();
            foreach (var selector in uiScreenAsset.Selectors)
            {
                selectorsNode.Add(SaveUIScreenSelector(selector));
            }

            node.Add("selectors", selectorsNode);
        }

        if (uiScreenAsset.InputBindingRows is { } bindingRows)
        {
            node.Add("input_binding_rows", SaveUIScreenInputBindingRows(bindingRows));
        }

        if (uiScreenAsset.WorldAttachments.Count > 0)
        {
            node.Add("world_attachments", SaveUIScreenWorldAttachments(uiScreenAsset.WorldAttachments));
        }
    }

    private static JObject SaveUIScreenInputBindingRows(UIScreenInputBindingRowsData bindingRows)
    {
        var imagesNode = new JObject();
        foreach (var image in bindingRows.ActionImages)
        {
            imagesNode[image.Action] = image.Image;
        }

        var rowsNode = new JArray();
        foreach (var row in bindingRows.Rows)
        {
            var rowNode = new JObject { ["element"] = row.Element, ["button"] = row.Button, ["image"] = row.Image };
            AddWhenSet(rowNode, "held_marker", row.HeldMarker);
            AddWhenSet(rowNode, "leave_animation", row.LeaveAnimation);
            AddWhenSet(rowNode, "enter_animation", row.EnterAnimation);
            rowsNode.Add(rowNode);
        }

        JToken setting = bindingRows.SettingByParameter is { } choice ? SaveUIScreenParameterChoice(choice) : bindingRows.Setting;
        return new JObject { ["setting"] = setting, ["action_images"] = imagesNode, ["rows"] = rowsNode };
    }

    private static JObject SaveUIScreenSelector(UIScreenSelectorData selector)
    {
        var node = new JObject { ["element"] = selector.Element };
        AddTextOrChoiceWhenSet(node, "setting", selector.Setting, selector.SettingByParameter);
        AddWhenSet(node, "state", selector.State);

        if (!selector.Wrap)
        {
            node.Add("wrap", false);
        }

        var optionsNode = new JArray();
        foreach (var option in selector.Options)
        {
            var optionNode = new JObject { ["value"] = option.Value };
            AddWhenSet(optionNode, "marker", option.Marker);
            AddWhenSet(optionNode, "button", option.Button);
            AddWhenSet(optionNode, "command", option.Command);

            if (option.RequiredGamePad is { } gamePad)
            {
                optionNode.Add("available_when", new JObject { ["gamepad_connected"] = gamePad });
            }

            optionsNode.Add(optionNode);
        }

        node.Add("options", optionsNode);
        return node;
    }

    private static JArray SaveUIScreenParameters(List<UIScreenParameterData> parameters)
    {
        var parametersNode = new JArray();
        foreach (var parameter in parameters)
        {
            var optionsNode = new JArray();
            foreach (var option in parameter.Options)
            {
                var optionNode = new JObject { ["value"] = option.Value };
                if (option.Markers.Count > 0)
                {
                    optionNode.Add("markers", new JArray(option.Markers));
                }

                optionsNode.Add(optionNode);
            }

            parametersNode.Add(new JObject { ["name"] = parameter.Name, ["default"] = parameter.Default, ["options"] = optionsNode });
        }

        return parametersNode;
    }

    private static JObject SaveUIScreenParameterChoice(UIScreenParameterChoiceData choice)
        => new() { ["parameter"] = choice.Parameter, ["values"] = SaveTexts(choice.Values) };

    private static JObject SaveTexts(OrderedDictionary<string, string> texts)
    {
        var node = new JObject();
        foreach (var (name, text) in texts)
        {
            node.Add(name, text);
        }

        return node;
    }

    private static void AddTextOrChoiceWhenSet(JObject node, string key, string text, UIScreenParameterChoiceData choice)
    {
        if (choice != null)
        {
            node.Add(key, SaveUIScreenParameterChoice(choice));
        }
        else
        {
            AddWhenSet(node, key, text);
        }
    }

    private static void AddWhenSet(JObject node, string key, string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            node.Add(key, value);
        }
    }

    /// <summary>The <c>world_attachments</c> of a screen envelope (ADR-0435). A value that is the default of its field is left out.</summary>
    internal static JArray SaveUIScreenWorldAttachments(IReadOnlyList<UIScreenWorldAttachmentData> attachments)
    {
        var node = new JArray();
        foreach (var attachment in attachments)
        {
            node.Add(SaveUIScreenWorldAttachment(attachment));
        }

        return node;
    }

    private static JObject SaveUIScreenWorldAttachment(UIScreenWorldAttachmentData attachment)
    {
        var node = new JObject { ["element"] = attachment.Element };
        var settings = attachment.Settings;
        var defaults = UIWorldAttachmentSettings.Default;

        if (settings.Pivot != defaults.Pivot)
        {
            node.Add("pivot", new JArray(settings.Pivot.X, settings.Pivot.Y));
        }

        if (settings.Offset != defaults.Offset)
        {
            node.Add("offset", new JArray(settings.Offset.X, settings.Offset.Y));
        }

        // The margins are kept with the mode 'none', which does not use them: an author who tries the modes does not lose them.
        var margins = settings.Margins;
        if (settings.BoundsMode != defaults.BoundsMode || margins != defaults.Margins)
        {
            var bounds = new JObject { ["mode"] = UIScreenWorldAttachmentNames.ToName(settings.BoundsMode) };
            AddMargin(bounds, "left", margins.Left);
            AddMargin(bounds, "top", margins.Top);
            AddMargin(bounds, "right", margins.Right);
            AddMargin(bounds, "bottom", margins.Bottom);
            node.Add("bounds", bounds);
        }

        if (settings.WhenTargetLost != defaults.WhenTargetLost)
        {
            node.Add("when_target_lost", UIScreenWorldAttachmentNames.ToName(settings.WhenTargetLost));
        }

        if (attachment.PreviewPoint != UIScreenWorldAttachmentData.DefaultPreviewPoint)
        {
            node.Add("preview_point", new JArray(attachment.PreviewPoint.X, attachment.PreviewPoint.Y));
        }

        return node;

        static void AddMargin(JObject bounds, string name, float value)
        {
            if (value != 0f)
            {
                bounds.Add(name, value);
            }
        }
    }

    private static JObject SaveUIScreenCommand(UIScreenCommandData command)
    {
        var actionsNode = new JArray();
        foreach (var action in command.Actions)
        {
            actionsNode.Add(SaveUIScreenAction(action));
        }

        return new JObject
        {
            ["name"] = command.Name,
            ["actions"] = actionsNode,
        };
    }

    private static JObject SaveUIScreenAction(UIScreenActionData action)
    {
        if (action.Type == UIScreenActionType.Unknown)
        {
            return action.UnknownData != null ? (JObject)action.UnknownData.DeepClone() : new JObject();
        }

        var node = new JObject { ["type"] = UIScreenActionTypeNames.ToName(action.Type) };

        AddTextOrChoiceWhenSet(node, "target", action.Target, action.TargetByParameter);

        if (action.Parameters.Count > 0)
        {
            node.Add("parameters", SaveTexts(action.Parameters));
        }

        if (!string.IsNullOrWhiteSpace(action.Property))
        {
            node.Add("property", action.Property);
        }

        if (action.Layer is { } layer)
        {
            node.Add("layer", layer.ToString());
        }

        if (action.SortOrder is { } sortOrder)
        {
            node.Add("sort_order", sortOrder);
        }

        if (action.BlendMode is { } blendMode)
        {
            node.Add("blend_mode", blendMode.ToString());
        }

        if (action.From is { } from)
        {
            node.Add("from", SaveFadeColor(from));
        }
        else if (action.AnimationFrom is { } animationFrom)
        {
            node.Add("from", SaveAnimationValue(animationFrom));
        }

        if (action.To is { } to)
        {
            node.Add("to", SaveFadeColor(to));
        }
        else if (action.AnimationTo is { } animationTo)
        {
            node.Add("to", SaveAnimationValue(animationTo));
        }

        if (action.DurationSeconds is { } durationSeconds)
        {
            node.Add("duration_seconds", durationSeconds);
        }

        if (action.DelaySeconds is { } delaySeconds)
        {
            node.Add("delay_seconds", delaySeconds);
        }

        if (!string.IsNullOrWhiteSpace(action.Easing))
        {
            node.Add("easing", action.Easing);
        }

        AddWhenSet(node, "succeeded_command", action.SucceededCommand);
        AddWhenSet(node, "failed_command", action.FailedCommand);
        AddWhenSet(node, "not_found_command", action.NotFoundCommand);

        return node;
    }

    /// <summary>
    /// A whole number is written as an integer, so that a colour stays <c>[255, 128, 0]</c> and reads back the same
    /// (ADR-0334).
    /// </summary>
    private static JToken SaveAnimationValue(UIScreenAnimationValue value)
    {
        if (!value.IsArray)
        {
            return SaveAnimationNumber(value.Components[0]);
        }

        var components = new JArray();
        foreach (float component in value.Components)
        {
            components.Add(SaveAnimationNumber(component));
        }

        return components;
    }

    private static JToken SaveAnimationNumber(float number)
        => float.IsFinite(number) && number == MathF.Round(number) && MathF.Abs(number) < 1e9f
            ? new JValue((long)number)
            : new JValue(number);

    /// <summary>The fourth value is only written when it is not the opaque one <c>[r, g, b]</c> stands for.</summary>
    private static JArray SaveFadeColor(Color color)
    {
        var channels = new JArray(color.R, color.G, color.B);

        if (color.A != byte.MaxValue)
        {
            channels.Add(color.A);
        }

        return channels;
    }

    private static void SaveMaterialAsset(MaterialAsset materialAsset, JObject node)
    {
        MaterialAssetJsonSerializer.Save(materialAsset, node);
    }

    private static void SaveParticleEffectAsset(ParticleEffectAsset particleEffectAsset, JObject node)
    {
        ParticleEffectAssetJsonSerializer.Save(particleEffectAsset, node);
    }

    private static void SaveTileMapLayerData(TileMapLayerData layer, JObject node)
    {
        node.Add("name", string.IsNullOrWhiteSpace(layer.Name) ? JValue.CreateNull() : layer.Name);
        node.Add("z_offset", layer.zOffset);
        SaveCustomProperties(layer.CustomProperties, node);
        node.Add("tiles", new JArray(layer.tiles));
        if (layer.HasNonDefaultTileSources())
        {
            var tileSourcesArray = new JArray();
            layer.EnsureTileSourceCount();
            for (var index = 0; index < layer.tileSources.Count; index++)
            {
                tileSourcesArray.Add(layer.tileSources[index]);
            }

            node.Add("tile_sources", tileSourcesArray);
        }

        if (layer.HasTileFlags())
        {
            var flagsArray = new JArray();
            layer.EnsureTileFlagCount();
            for (var index = 0; index < layer.tileFlags.Count; index++)
            {
                flagsArray.Add((int)layer.tileFlags[index]);
            }

            node.Add("tile_flags", flagsArray);
        }
    }

    private static void SaveTileMapObjectLayerData(TileMapObjectLayerData layer, JObject node)
    {
        node.Add("name", string.IsNullOrWhiteSpace(layer.Name) ? JValue.CreateNull() : layer.Name);
        node.Add("z_offset", layer.zOffset);
        SaveCustomProperties(layer.CustomProperties, node);

        var objectsArray = new JArray();
        foreach (var objectData in layer.Objects)
        {
            var objectNode = new JObject();
            SaveTileMapObjectData(objectData, objectNode);
            objectsArray.Add(objectNode);
        }

        node.Add("objects", objectsArray);
    }

    private static void SaveTileMapObjectData(TileMapObjectData objectData, JObject node)
    {
        node.Add("id", objectData.Id);
        node.Add("name", string.IsNullOrWhiteSpace(objectData.Name) ? JValue.CreateNull() : objectData.Name);
        node.Add("type", string.IsNullOrWhiteSpace(objectData.Type) ? JValue.CreateNull() : objectData.Type);
        node.Add("x", objectData.X);
        node.Add("y", objectData.Y);
        node.Add("width", objectData.Width);
        node.Add("height", objectData.Height);
        SaveCustomProperties(objectData.CustomProperties, node);
    }

    private static void SaveStaticModel(StaticModel staticModel, JObject node)
    {
        SaveObjectBase(staticModel, node);

        if (staticModel.RootNode == null)
        {
            node.Add("root_node", JValue.CreateNull());
        }
        else
        {
            var rootNodeObject = new JObject();
            SaveStaticModelNode(staticModel.RootNode, rootNodeObject);
            node.Add("root_node", rootNodeObject);
        }

        node.AddArray("meshes", staticModel.Meshes, SaveStaticModelMesh);
        StaticMorphJsonSerializer.SaveClips(staticModel, node);
    }

    private static void SaveStaticModelNode(StaticModelNode staticModelNode, JObject node)
    {
        node.Add("name", staticModelNode.Name);
        node.Add("mesh_index", staticModelNode.MeshIndex);

        var positionNode = new JObject();
        staticModelNode.Position.Save(positionNode);
        node.Add("position", positionNode);

        var rotationNode = new JObject();
        staticModelNode.Rotation.Save(rotationNode);
        node.Add("rotation", rotationNode);

        var scaleNode = new JObject();
        staticModelNode.Scale.Save(scaleNode);
        node.Add("scale", scaleNode);
        StaticMorphJsonSerializer.SaveNode(staticModelNode, node);

        node.AddArray("children", staticModelNode.Children, SaveStaticModelNode);
    }

    private static void SaveStaticModelMesh(StaticModelMesh staticModelMesh, JObject node)
    {
        node.Add("name", staticModelMesh.Name);
        node.Add("slot_name", staticModelMesh.SlotName);
        node.Add("material_slot_index", staticModelMesh.MaterialSlotIndex);
        node.Add("primitive_type", staticModelMesh.PrimitiveType.ToString());
        node.Add("material_index", staticModelMesh.MaterialIndex);
        node.Add("texture_asset_id", staticModelMesh.TextureAssetId.ToString());

        if (staticModelMesh.MaterialAssetId != Guid.Empty)
        {
            node.Add("material_asset_id", staticModelMesh.MaterialAssetId.ToString());
        }

        if (staticModelMesh.SubMeshes.Count > 0)
        {
            node.AddArray("sub_meshes", staticModelMesh.SubMeshes, SaveSubMesh);
        }

        node.AddArray("vertices", staticModelMesh.GetVertices(), (vertex, vertexNode) => vertex.Save(vertexNode));
        if (staticModelMesh.HasTangents)
        {
            //  One tangent per vertex, in the order of "vertices"; written only for a mesh that has tangents (ADR-0123).
            node.AddArray("tangents", staticModelMesh.GetTangentVertices(), (vertex, tangentNode) => vertex.Tangent.Save(tangentNode));
        }

        if (staticModelMesh.HasVertexColors)
        {
            //  One display colour [r, g, b, a] of bytes per vertex, in the order of "vertices"; written only for a mesh that has
            //  vertex colours (ADR-0299).
            var colors = new JArray();
            foreach (var color in staticModelMesh.GetColors())
            {
                colors.Add(new JArray(color.R, color.G, color.B, color.A));
            }

            node.Add("colors", colors);
        }

        node.AddArray("indices", staticModelMesh.GetIndices());
        StaticMorphJsonSerializer.SaveMesh(staticModelMesh, node);
    }

    private static void SaveSubMesh(SubMesh subMesh, JObject node)
    {
        node.Add("slot_name", subMesh.SlotName);
        node.Add("material_slot_index", subMesh.MaterialSlotIndex);
        node.Add("index_start", subMesh.IndexStart);
        node.Add("primitive_count", subMesh.PrimitiveCount);
        node.Add("vertex_offset", subMesh.VertexOffset);

        if (subMesh.MaterialAssetId != Guid.Empty)
        {
            node.Add("material_asset_id", subMesh.MaterialAssetId.ToString());
        }
    }

    private static void SaveSkeletonAsset(SkeletonAsset skeletonAsset, JObject node)
    {
        SkeletonAssetJsonSerializer.Save(skeletonAsset, node);
    }

    private static void SaveAnimationClipAsset(AnimationClipAsset animationClipAsset, JObject node)
    {
        AnimationClipAssetJsonSerializer.Save(animationClipAsset, node);
    }

    private static void SaveSkinnedMeshAsset(SkinnedMeshAsset skinnedMeshAsset, JObject node)
    {
        SkinnedMeshAssetJsonSerializer.Save(skinnedMeshAsset, node);
    }

    private static void SaveTileData(TileData tile, JObject node)
    {
        node.Add("type", tile.Type.ConvertToString());
        node.Add("id", tile.Id);
        node.Add("collision_type", tile.CollisionType.ConvertToString());
        node.Add("is_breakable", tile.IsBreakable);
        SaveCustomProperties(tile.CustomProperties, node);

        if (tile.CollisionShape == null)
        {
            node.Add("collision", "null");
        }
        else
        {
            var collisionNode = new JObject();
            EditorEntityJsonSerializer.SaveCollision2d(tile.CollisionShape, collisionNode);
            node.Add("collision", collisionNode);
        }

        switch (tile)
        {
            case StaticTileData staticTileData:
                var locationNode = new JObject();
                staticTileData.Location.Save(locationNode);
                node.Add("location", locationNode);
                break;

            case AutoTileData autoTileData:
                node.Add("auto_tile_index", autoTileData.AutoTileIndex);
                var locationsArray = new JArray();
                foreach (var location in autoTileData.Locations)
                {
                    var autoTileLocationNode = new JObject();
                    location.Save(autoTileLocationNode);
                    locationsArray.Add(autoTileLocationNode);
                }

                node.Add("locations", locationsArray);
                break;

            case AnimatedTileData animatedTileData:
                var animatedLocationNode = new JObject();
                animatedTileData.Location.Save(animatedLocationNode);
                node.Add("location", animatedLocationNode);

                if (!string.IsNullOrWhiteSpace(animatedTileData.Animation2dId))
                {
                    node.Add("animation_2d_id", animatedTileData.Animation2dId);
                }

                if (animatedTileData.Frames.Count > 0)
                {
                    var framesArray = new JArray();
                    for (var frameIndex = 0; frameIndex < animatedTileData.Frames.Count; frameIndex++)
                    {
                        var frame = animatedTileData.Frames[frameIndex];
                        framesArray.Add(new JObject
                        {
                            ["tile_id"] = frame.TileId,
                            ["duration_ms"] = frame.DurationMilliseconds,
                        });
                    }

                    node.Add("animation_frames", framesArray);
                }

                break;
        }
    }

    private static void SaveCustomProperties(Dictionary<string, string> customProperties, JObject node)
    {
        if (customProperties.Count == 0)
        {
            return;
        }

        var propertiesNode = new JObject();
        foreach (var customProperty in customProperties)
        {
            propertiesNode.Add(customProperty.Key, customProperty.Value);
        }

        node.Add("custom_properties", propertiesNode);
    }

    private static void SaveSoundAsset(SoundAsset soundAsset, JObject node)
    {
        SaveObjectBase(soundAsset, node);
        node.Add("audio_file_asset_id", soundAsset.AudioFileAssetId.ToString());
        node.Add("volume", soundAsset.Volume);
        node.Add("pitch", soundAsset.Pitch);
        node.Add("is_looped", soundAsset.IsLooped);
        node.Add("bus_name", soundAsset.BusName);
        node.Add("is_streaming", soundAsset.IsStreaming);

        if (soundAsset.LoopStartSample != 0)
        {
            node.Add("loop_start_sample", soundAsset.LoopStartSample);
        }

        if (soundAsset.Priority > 0)
        {
            node.Add("priority", soundAsset.Priority);
        }

        if (soundAsset.ExclusionGroup.Length > 0)
        {
            node.Add("exclusion_group", soundAsset.ExclusionGroup);
        }

        if (soundAsset.ExclusionFadeSeconds > 0f)
        {
            node.Add("exclusion_fade_seconds", soundAsset.ExclusionFadeSeconds);
        }

        var variationIds = new JArray();
        foreach (var variationId in soundAsset.VariationAudioFileAssetIds)
        {
            if (variationId != Guid.Empty)
            {
                variationIds.Add(variationId.ToString());
            }
        }

        if (variationIds.Count > 0)
        {
            node.Add("variation_audio_file_asset_ids", variationIds);
        }

        if (soundAsset.VariationVolumeMin != 1f)
        {
            node.Add("variation_volume_min", soundAsset.VariationVolumeMin);
        }

        if (soundAsset.VariationVolumeMax != 1f)
        {
            node.Add("variation_volume_max", soundAsset.VariationVolumeMax);
        }

        if (soundAsset.VariationPitchMin != 0f)
        {
            node.Add("variation_pitch_min", soundAsset.VariationPitchMin);
        }

        if (soundAsset.VariationPitchMax != 0f)
        {
            node.Add("variation_pitch_max", soundAsset.VariationPitchMax);
        }

        if (soundAsset.SpatialMode != AudioSpatialMode.None)
        {
            node.Add("spatial_mode", soundAsset.SpatialMode.ToString());
        }

        if (soundAsset.DistanceModel != AudioDistanceModel.InverseDistanceClamped)
        {
            node.Add("distance_model", soundAsset.DistanceModel.ToString());
        }

        if (soundAsset.ReferenceDistance != 1f)
        {
            node.Add("reference_distance", soundAsset.ReferenceDistance);
        }

        if (soundAsset.MaxDistance != float.MaxValue)
        {
            node.Add("max_distance", soundAsset.MaxDistance);
        }

        if (soundAsset.RolloffFactor != 1f)
        {
            node.Add("rolloff_factor", soundAsset.RolloffFactor);
        }

        if (soundAsset.DopplerFactor != 0f)
        {
            node.Add("doppler_factor", soundAsset.DopplerFactor);
        }

        if (soundAsset.ParameterBindings.Count > 0)
        {
            var bindings = new JArray();
            foreach (var binding in soundAsset.ParameterBindings)
            {
                bindings.Add(new JObject
                {
                    ["parameter"] = binding.ParameterName,
                    ["target"] = binding.Target.ToString(),
                    ["input_min"] = binding.InputMin,
                    ["input_max"] = binding.InputMax,
                    ["output_min"] = binding.OutputMin,
                    ["output_max"] = binding.OutputMax,
                });
            }

            node.Add("parameter_bindings", bindings);
        }
    }

    private static void SaveTexture(Texture texture, JObject node)
    {
        SaveObjectBase(texture, node);
        node.Add("texture_asset_id", TextureAssetIdField?.GetValue(texture) as Guid? ?? Guid.Empty);

        if (texture.GenerateMipmaps)
        {
            node.Add("generate_mipmaps", true);
        }

        var samplerStateNode = new JObject();
        texture.PreferredSamplerState.Save(samplerStateNode);
        node.Add("sampler_state", samplerStateNode);
    }

    private static void SaveMaterialBase(MaterialBase materialBase, JObject node)
    {
        node["id"] = materialBase.Id.ToString();
        node["name"] = materialBase.Name;
        node["is_transparent"] = materialBase.IsTransparent;
        node["queue"] = materialBase.Queue.ToString();
        node["shader_asset_id"] = materialBase.ShaderAssetId.ToString();
        node["cast_shadows"] = materialBase.CastShadows;
        node["receive_shadows"] = materialBase.ReceiveShadows;
        node["blend_state"] = materialBase.GetBlendStateName();
        node["depth_stencil_state"] = materialBase.GetDepthStateName();
        node["rasterizer_state"] = materialBase.GetRasterizerStateName();
        node["sampler_state"] = materialBase.GetSamplerStateName();
    }

    private static void SaveLitDiffuseMaterial(LitDiffuseMaterial material, JObject node)
    {
        SaveMaterialBase(material, node);
        node["type"] = nameof(LitDiffuseMaterial);
        node["BasColor_asset_id"] = material.BasColorAssetId.ToString();
        node["normal_map_asset_id"] = material.NormalMapAssetId.ToString();
        node["texture_detail_asset_id"] = material.DetailTextureAssetId.ToString();
        node["detail_tiling"] = material.DetailTiling;
        node["diffuse_color"] = new JObject
        {
            ["r"] = material.DiffuseColor.R,
            ["g"] = material.DiffuseColor.G,
            ["b"] = material.DiffuseColor.B,
            ["a"] = material.DiffuseColor.A,
        };
        node["emissive_color"] = new JObject
        {
            ["r"] = material.EmissiveColor.X,
            ["g"] = material.EmissiveColor.Y,
            ["b"] = material.EmissiveColor.Z,
        };
        node["ambient_color"] = new JObject
        {
            ["r"] = material.AmbientColor.X,
            ["g"] = material.AmbientColor.Y,
            ["b"] = material.AmbientColor.Z,
        };
        node["specular_color"] = new JObject
        {
            ["r"] = material.SpecularColor.X,
            ["g"] = material.SpecularColor.Y,
            ["b"] = material.SpecularColor.Z,
        };
        node["specular_power"] = material.SpecularPower;
        node["texture_reflection_asset_id"] = material.ReflectionCubeAssetId.ToString();
    }

    private static void SaveUnlitTextureMaterial(UnlitTextureMaterial material, JObject node)
    {
        SaveMaterialBase(material, node);
        node["type"] = nameof(UnlitTextureMaterial);
        node["BasColor_asset_id"] = material.BasColorAssetId.ToString();
        node["tint_color"] = new JObject
        {
            ["r"] = material.Tint.R,
            ["g"] = material.Tint.G,
            ["b"] = material.Tint.B,
            ["a"] = material.Tint.A,
        };
        node["alpha"] = material.Alpha;
    }
}