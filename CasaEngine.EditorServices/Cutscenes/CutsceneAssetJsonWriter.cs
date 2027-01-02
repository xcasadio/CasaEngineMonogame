using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.CameraShakes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using static CasaEngine.Framework.Cutscenes.Serialization.CutsceneAssetJsonSerializer;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>Writes a <see cref="CutsceneAsset"/> as JSON (ADR-0527).</summary>
public static class CutsceneAssetJsonWriter
{
    public static void Save(CutsceneAsset asset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(node);

        node["id"] = asset.Id.ToString();
        node["name"] = asset.Name;
        node["type"] = nameof(CutsceneAsset);
        node["version"] = asset.Version;
        node["schema_version"] = CutsceneAsset.CurrentVersion;

        if (asset.Roles.Count > 0)
        {
            var roles = new JArray();
            for (int index = 0; index < asset.Roles.Count; index++)
            {
                roles.Add(asset.Roles[index]);
            }

            node["roles"] = roles;
        }

        if (asset.RootAction != null)
        {
            node["root_action"] = SaveAction(asset.RootAction);
        }
    }

    private static JObject SaveAction(CutsceneActionData action)
    {
        var node = new JObject
        {
            ["type"] = action.Type
        };

        switch (action)
        {
            case WaitCutsceneActionData waitAction:
                node["seconds"] = waitAction.Seconds;
                SaveRandomExtraSeconds(waitAction.RandomExtraSeconds, node);
                break;

            case MoveToCutsceneActionData moveToAction:
                node["entity"] = moveToAction.EntityName;
                node["destination"] = JsonValueWriter.SaveVector3(moveToAction.Destination);
                node["stopping_distance"] = moveToAction.StoppingDistance;
                node["timeout_seconds"] = moveToAction.TimeoutSeconds;
                break;

            case NavigateToCutsceneActionData navigateToAction:
                node["entity"] = navigateToAction.EntityName;
                node["destination"] = JsonValueWriter.SaveVector3(navigateToAction.Destination);
                node["stopping_distance"] = navigateToAction.StoppingDistance;
                node["timeout_seconds"] = navigateToAction.TimeoutSeconds;
                break;

            case SequenceCutsceneActionData sequenceAction:
                node["actions"] = SaveActions(sequenceAction.Actions);
                break;

            case ParallelCutsceneActionData parallelAction:
                node["actions"] = SaveActions(parallelAction.Actions);
                break;

            case AtCutsceneActionData atAction:
                node["seconds"] = atAction.Seconds;
                SaveRandomExtraSeconds(atAction.RandomExtraSeconds, node);
                node["actions"] = SaveActions(atAction.Actions);
                break;

            case RepeatCutsceneActionData repeatAction:
                if (repeatAction.Count is { } repeatCount)
                {
                    node["count"] = repeatCount;
                }

                node["actions"] = SaveActions(repeatAction.Actions);
                break;

            case RandomChoiceCutsceneActionData randomChoiceAction:
                {
                    // The weight of a branch comes right after its type, and only when it is not the default (ADR-0544).
                    JArray branches = SaveActions(randomChoiceAction.Actions);
                    for (int index = 0; index < branches.Count; index++)
                    {
                        if (randomChoiceAction.Actions[index].Weight != 1f)
                        {
                            branches[index]["type"]!.Parent!.AddAfterSelf(new JProperty("weight", randomChoiceAction.Actions[index].Weight));
                        }
                    }

                    node["actions"] = branches;
                    break;
                }

            case PlayEffectCutsceneActionData playEffectAction:
                node["effect"] = playEffectAction.EffectAssetId.ToString();
                if (!string.IsNullOrEmpty(playEffectAction.EntityName))
                {
                    node["entity"] = playEffectAction.EntityName;
                }

                if (!string.IsNullOrEmpty(playEffectAction.Bone))
                {
                    node["bone"] = playEffectAction.Bone;
                }

                if (playEffectAction.Offset != Vector3.Zero)
                {
                    node["offset"] = JsonValueWriter.SaveVector3(playEffectAction.Offset);
                }

                // Each flag only when it leaves its default, so that a file without them is written back as it was.
                if (!playEffectAction.Follow)
                {
                    node["follow"] = false;
                }

                if (!playEffectAction.Wait)
                {
                    node["wait"] = false;
                }

                break;

            case PlaySoundCutsceneActionData playSoundAction:
                node["sound_asset_id"] = playSoundAction.SoundAssetId.ToString();
                node["volume"] = playSoundAction.Volume;
                node["bus_name"] = playSoundAction.BusName;
                if (!string.IsNullOrEmpty(playSoundAction.EntityName))
                {
                    node["entity"] = playSoundAction.EntityName;
                }

                // ADR-0317: each key only when given, so a file without them is written back as it was.
                if (!string.IsNullOrEmpty(playSoundAction.Bone))
                {
                    node["bone"] = playSoundAction.Bone;
                }

                if (playSoundAction.Follow)
                {
                    node["follow"] = true;
                }

                if (playSoundAction.Lifetime != CutsceneAudioLifetime.World)
                {
                    node["lifetime"] = playSoundAction.Lifetime.ToString();
                }

                if (!string.IsNullOrEmpty(playSoundAction.Name))
                {
                    node["name"] = playSoundAction.Name;
                }

                break;

            case PlayMusicCutsceneActionData playMusicAction:
                node["sound_asset_id"] = playMusicAction.SoundAssetId.ToString();
                node["fade_in_seconds"] = playMusicAction.FadeInSeconds;
                node["crossfade"] = playMusicAction.Crossfade;
                if (playMusicAction.Lifetime != CutsceneAudioLifetime.World)
                {
                    node["lifetime"] = playMusicAction.Lifetime.ToString();
                }

                break;

            case StopMusicCutsceneActionData stopMusicAction:
                node["fade_out_seconds"] = stopMusicAction.FadeOutSeconds;
                break;

            case StopSoundCutsceneActionData stopSoundAction:
                if (stopSoundAction.Name != null)
                {
                    node["name"] = stopSoundAction.Name;
                }

                node["fade_out_seconds"] = stopSoundAction.FadeOutSeconds;
                break;

            case FadeMusicCutsceneActionData fadeMusicAction:
                node["target_volume"] = fadeMusicAction.TargetVolume;
                node["duration_seconds"] = fadeMusicAction.DurationSeconds;
                break;

            case FadeScreenCutsceneActionData fadeScreenAction:
                SaveFadeScreen(fadeScreenAction, node);
                break;

            case OpenScreenCutsceneActionData openScreenAction:
                if (openScreenAction.Target != null)
                {
                    node["target"] = openScreenAction.Target;
                }

                break;

            case ShowSpriteCutsceneActionData showSpriteAction:
                if (showSpriteAction.EntityName != null)
                {
                    node["entity"] = showSpriteAction.EntityName;
                }

                if (showSpriteAction.Sprite != null)
                {
                    node["sprite"] = showSpriteAction.Sprite;
                }

                if (showSpriteAction.X is { } showX)
                {
                    node["x"] = showX;
                }

                if (showSpriteAction.Y is { } showY)
                {
                    node["y"] = showY;
                }

                if (showSpriteAction.Color is { } showColor)
                {
                    node["color"] = SaveColor(showColor);
                }

                if (showSpriteAction.BlendMode is { } showBlendMode)
                {
                    node["blend_mode"] = showBlendMode.ToString();
                }

                break;

            case HideSpriteCutsceneActionData hideSpriteAction:
                if (hideSpriteAction.EntityName != null)
                {
                    node["entity"] = hideSpriteAction.EntityName;
                }

                break;

            case PlayVideoSpriteCutsceneActionData playVideoSpriteAction:
                if (playVideoSpriteAction.EntityName != null)
                {
                    node["entity"] = playVideoSpriteAction.EntityName;
                }

                break;

            case StartVideoSpriteCutsceneActionData startVideoSpriteAction:
                if (startVideoSpriteAction.EntityName != null)
                {
                    node["entity"] = startVideoSpriteAction.EntityName;
                }

                break;

            case PlayCameraTrackCutsceneActionData playCameraTrackAction:
                if (playCameraTrackAction.EntityName != null)
                {
                    node["entity"] = playCameraTrackAction.EntityName;
                }

                // ADR-0353 and ADR-0347: each key only when given, so a file without them is written back as it was.
                if (!string.IsNullOrEmpty(playCameraTrackAction.TrackName))
                {
                    node["track"] = playCameraTrackAction.TrackName;
                }

                if (!string.IsNullOrEmpty(playCameraTrackAction.FollowName))
                {
                    node["follow"] = playCameraTrackAction.FollowName;
                }

                if (!string.IsNullOrEmpty(playCameraTrackAction.Bone))
                {
                    node["bone"] = playCameraTrackAction.Bone;
                }

                break;

            case StartCameraTrackCutsceneActionData startCameraTrackAction:
                if (startCameraTrackAction.EntityName != null)
                {
                    node["entity"] = startCameraTrackAction.EntityName;
                }

                // ADR-0353: only when given, so a file without it is written back as it was.
                if (!string.IsNullOrEmpty(startCameraTrackAction.TrackName))
                {
                    node["track"] = startCameraTrackAction.TrackName;
                }

                break;

            case MoveSpriteCutsceneActionData moveSpriteAction:
                if (moveSpriteAction.EntityName != null)
                {
                    node["entity"] = moveSpriteAction.EntityName;
                }

                if (moveSpriteAction.X is { } moveX)
                {
                    node["x"] = moveX;
                }

                if (moveSpriteAction.Y is { } moveY)
                {
                    node["y"] = moveY;
                }

                if (moveSpriteAction.Speed is { } moveSpeed)
                {
                    node["speed"] = moveSpeed;
                }

                break;

            case ScrollLayerCutsceneActionData scrollLayerAction:
                if (scrollLayerAction.EntityName != null)
                {
                    node["entity"] = scrollLayerAction.EntityName;
                }

                if (scrollLayerAction.Speed is { } scrollSpeed)
                {
                    node["speed"] = new JObject { ["x"] = scrollSpeed.X, ["y"] = scrollSpeed.Y };
                }

                node["duration"] = scrollLayerAction.Duration;
                break;

            case TintSpriteCutsceneActionData tintSpriteAction:
                if (tintSpriteAction.EntityName != null)
                {
                    node["entity"] = tintSpriteAction.EntityName;
                }

                if (tintSpriteAction.Color is { } tintColor)
                {
                    node["color"] = SaveColor(tintColor);
                }

                if (tintSpriteAction.Duration is { } tintDuration)
                {
                    node["duration"] = tintDuration;
                }

                break;

            case ExitOnInputCutsceneActionData exitOnInputAction:
                if (exitOnInputAction.Mapping != null)
                {
                    node["mapping"] = exitOnInputAction.Mapping;
                }

                var exitInputs = new JArray();
                for (int index = 0; index < exitOnInputAction.Inputs.Count; index++)
                {
                    exitInputs.Add(exitOnInputAction.Inputs[index]);
                }

                node["inputs"] = exitInputs;
                if (exitOnInputAction.NextCutscene != null)
                {
                    node["next_cutscene"] = exitOnInputAction.NextCutscene;
                }

                break;

            case WaitSignalCutsceneActionData waitSignalAction:
                if (waitSignalAction.Name != null)
                {
                    node["name"] = waitSignalAction.Name;
                }

                if (waitSignalAction.TimeoutSeconds is { } timeoutSeconds)
                {
                    node["timeout_seconds"] = timeoutSeconds;
                }

                break;

            case ShowDialogueCutsceneActionData showDialogueAction:
                SaveShowDialogue(showDialogueAction, node);
                break;

            case CloseDialogueCutsceneActionData closeDialogueAction:
                SaveText("box", closeDialogueAction.Box, node);
                break;

            case SetTextureFlipbookCutsceneActionData setTextureFlipbookAction:
                SaveText("entity", setTextureFlipbookAction.EntityName, node);
                SaveText("texture", setTextureFlipbookAction.Texture, node);
                // A cleared field leaves an empty text: an absent image.
                if (!string.IsNullOrEmpty(setTextureFlipbookAction.Image))
                {
                    node["image"] = setTextureFlipbookAction.Image;
                }

                if (setTextureFlipbookAction.Play)
                {
                    node["play"] = true;
                }

                break;

            case EventCutsceneActionData eventAction:
                if (eventAction.Name != null)
                {
                    node["name"] = eventAction.Name;
                }

                if (eventAction.Payload != null)
                {
                    node["payload"] = eventAction.Payload;
                }

                break;

            case PlayClipCutsceneActionData playClipAction:
                if (playClipAction.EntityName != null)
                {
                    node["entity"] = playClipAction.EntityName;
                }

                if (playClipAction.Clip != null)
                {
                    node["clip"] = playClipAction.Clip;
                }

                node["loop"] = playClipAction.Loop;
                node["wait"] = playClipAction.Wait == PlayClipWait.None ? "none" : "end";
                node["hold"] = playClipAction.Hold;
                node["speed"] = playClipAction.Speed;
                node["fade_seconds"] = playClipAction.FadeSeconds;
                if (playClipAction.StartSeconds != 0f)
                {
                    node["start_seconds"] = playClipAction.StartSeconds;
                }

                if (playClipAction.StartSecondsAddParameter != null)
                {
                    node["start_seconds_add"] = playClipAction.StartSecondsAddParameter;
                }

                break;

            case FaceEntityCutsceneActionData faceEntityAction:
                if (faceEntityAction.EntityName != null)
                {
                    node["entity"] = faceEntityAction.EntityName;
                }

                if (faceEntityAction.TowardName != null)
                {
                    node["toward"] = faceEntityAction.TowardName;
                }

                node["seconds"] = faceEntityAction.Seconds;
                node["yaw_offset_degrees"] = faceEntityAction.YawOffsetDegrees;
                break;

            case MoveRelativeCutsceneActionData moveRelativeAction:
                if (moveRelativeAction.EntityName != null)
                {
                    node["entity"] = moveRelativeAction.EntityName;
                }

                if (moveRelativeAction.TowardName != null)
                {
                    node["toward"] = moveRelativeAction.TowardName;
                }

                node["stop_distance"] = moveRelativeAction.StopDistance;
                if (moveRelativeAction.StopDistanceAddParameter != null)
                {
                    node["stop_distance_add"] = moveRelativeAction.StopDistanceAddParameter;
                }

                node["seconds"] = moveRelativeAction.Seconds;
                node["keep_height"] = moveRelativeAction.KeepHeight;
                break;

            case MoveByCutsceneActionData moveByAction:
                if (moveByAction.EntityName != null)
                {
                    node["entity"] = moveByAction.EntityName;
                }

                node["offset"] = JsonValueWriter.SaveVector3(moveByAction.Offset);
                node["seconds"] = moveByAction.Seconds;
                if (moveByAction.TurnDegrees != 0f)
                {
                    node["turn_degrees"] = moveByAction.TurnDegrees;
                }

                break;

            case FollowPathCutsceneActionData followPathAction:
                SaveFollowPath(followPathAction, node);
                break;

            case RestoreTransformCutsceneActionData restoreTransformAction:
                if (restoreTransformAction.EntityName != null)
                {
                    node["entity"] = restoreTransformAction.EntityName;
                }

                node["position"] = restoreTransformAction.Position;
                node["rotation"] = restoreTransformAction.Rotation;
                node["seconds"] = restoreTransformAction.Seconds;
                break;

            case FadeEntityCutsceneActionData fadeEntityAction:
                if (fadeEntityAction.EntityName != null)
                {
                    node["entity"] = fadeEntityAction.EntityName;
                }

                if (fadeEntityAction.Opacity is { } fadeOpacity)
                {
                    node["opacity"] = fadeOpacity;
                }

                node["seconds"] = fadeEntityAction.Seconds;
                if (fadeEntityAction.Blend is { } fadeBlend)
                {
                    node["blend"] = fadeBlend.ToString();
                }

                if (fadeEntityAction.Layering is { } fadeLayering)
                {
                    node["layering"] = fadeLayering.ToString();
                }

                break;

            case TintGroupCutsceneActionData tintGroupAction:
                if (tintGroupAction.Group != null)
                {
                    node["group"] = tintGroupAction.Group;
                }

                if (tintGroupAction.Color is { } groupColor)
                {
                    node["color"] = new JArray(groupColor.X, groupColor.Y, groupColor.Z);
                }

                if (tintGroupAction.Amount is { } groupAmount)
                {
                    node["amount"] = groupAmount;
                }

                node["seconds"] = tintGroupAction.Seconds;
                if (tintGroupAction.Interpolation != CutsceneRampInterpolation.Linear)
                {
                    node["interpolation"] = GetRampInterpolationName(tintGroupAction.Interpolation);
                }

                break;

            case SetParticleParameterCutsceneActionData particleAction:
                if (particleAction.EntityName != null)
                {
                    node["entity"] = particleAction.EntityName;
                }

                if (particleAction.Parameter != null)
                {
                    node["parameter"] = particleAction.Parameter;
                }

                if (particleAction.Value is { } particleValue)
                {
                    node["value"] = particleValue;
                }

                node["duration"] = particleAction.Duration;
                if (!particleAction.Wait)
                {
                    node["wait"] = false;
                }

                break;

            case CameraShakeCutsceneActionData cameraShakeAction:
                SaveCameraShake(cameraShakeAction, node);
                break;

            case AnimateTransformCutsceneActionData animateTransformAction:
                SaveAnimateTransform(animateTransformAction, node);
                break;

            case CameraShotCutsceneActionData cameraShotAction:
                if (cameraShotAction.EntityName != null)
                {
                    node["entity"] = cameraShotAction.EntityName;
                }

                if (cameraShotAction.Eye != null)
                {
                    node["eye"] = SaveCameraShotPoint(cameraShotAction.Eye);
                }

                if (cameraShotAction.Focus != null)
                {
                    node["focus"] = SaveCameraShotPoint(cameraShotAction.Focus);
                }

                if (!cameraShotAction.Wait)
                {
                    node["wait"] = false;
                }

                break;

            case SetVisibleCutsceneActionData setVisibleAction:
                // The editor leaves an empty text in a cleared field: it is written as an absent target.
                if (!string.IsNullOrEmpty(setVisibleAction.EntityName))
                {
                    node["entity"] = setVisibleAction.EntityName;
                }

                if (!string.IsNullOrEmpty(setVisibleAction.Group))
                {
                    node["group"] = setVisibleAction.Group;
                }

                if (setVisibleAction.Visible is { } visible)
                {
                    node["visible"] = visible;
                }

                break;

            case PlayVideoCutsceneActionData playVideoAction:
                if (playVideoAction.Target != null)
                {
                    node["target"] = playVideoAction.Target;
                }

                break;

            case ChangeWorldCutsceneActionData changeWorldAction:
                if (changeWorldAction.Target != null)
                {
                    node["target"] = changeWorldAction.Target;
                }

                break;
        }

        return node;
    }

    // Only when it leaves its default, so that a file without it is written back as it was.
    private static void SaveRandomExtraSeconds(float value, JObject node)
    {
        if (value != 0f)
        {
            node["random_extra_seconds"] = value;
        }
    }

    private static JArray SaveActions(List<CutsceneActionData> actions)
    {
        var actionsNode = new JArray();
        for (int index = 0; index < actions.Count; index++)
        {
            actionsNode.Add(SaveAction(actions[index]));
        }

        return actionsNode;
    }

    /// <summary>The colour-only form writes what it always wrote; the explicit form writes only the keys that are set.</summary>
    private static void SaveFadeScreen(FadeScreenCutsceneActionData action, JObject node)
    {
        if (!action.IsExplicit || action.HasColourChannels)
        {
            node["r"] = action.R;
            node["g"] = action.G;
            node["b"] = action.B;
        }

        node["duration_seconds"] = action.DurationSeconds;
        node["blend_mode"] = action.BlendMode.ToString();

        if (action.From is { } from)
        {
            node["from"] = SaveColor(from);
        }

        if (action.To is { } to)
        {
            node["to"] = SaveColor(to);
        }

        if (action.Layer is { } layer)
        {
            node["layer"] = layer.ToString();
        }

        if (action.SortOrder is { } sortOrder)
        {
            node["sort_order"] = sortOrder;
        }

        if (action.WipeEdge is { } wipeEdge)
        {
            node["wipe_edge"] = wipeEdge.ToString();
        }

        if (action.WipeFrom is { } wipeFrom)
        {
            node["wipe_from"] = wipeFrom;
        }

        if (action.WipeTo is { } wipeTo)
        {
            node["wipe_to"] = wipeTo;
        }

        if (action.Mask != null)
        {
            node["mask"] = action.Mask;
        }

        if (action.MaskFrom is { } maskFrom)
        {
            node["mask_from"] = maskFrom;
        }

        if (action.MaskTo is { } maskTo)
        {
            node["mask_to"] = maskTo;
        }

        if (action.MaskSoftness is { } maskSoftness)
        {
            node["mask_softness"] = maskSoftness;
        }

        if (action.MaskInvert is { } maskInvert)
        {
            node["mask_invert"] = maskInvert;
        }
    }

    private static JObject SaveCameraShotPoint(CameraShotPointData point)
    {
        // ADR-0355: each key only when it differs from its default, so a point is written back as it was read.
        var node = new JObject();
        if (point.Position is { } position)
        {
            node["position"] = JsonValueWriter.SaveVector3(position);
        }

        if (point.Target != null)
        {
            node["target"] = point.Target;
        }

        if (point.Targets.Count > 0)
        {
            node["targets"] = new JArray(point.Targets);
        }

        if (point.Bone != null)
        {
            node["bone"] = point.Bone;
        }

        if (point.RelativeTo == CameraShotRelativePoint.Focus)
        {
            node["relative_to"] = "focus";
        }

        if (point.Offset != Vector3.Zero)
        {
            node["offset"] = JsonValueWriter.SaveVector3(point.Offset);
        }

        if (!point.Follow)
        {
            node["follow"] = false;
        }

        if (!point.AnchorHeight)
        {
            node["anchor_height"] = false;
        }

        if (point.OffsetScaleParameters.Count > 0)
        {
            node["offset_scale"] = new JArray(point.OffsetScaleParameters);
        }

        if (point.OffsetTurnParameter != null)
        {
            node["offset_turn_degrees"] = point.OffsetTurnParameter;
        }

        if (point.OffsetAddParameters.Count > 0)
        {
            node["offset_add"] = new JArray(point.OffsetAddParameters);
        }

        if (!point.Orbit.IsDefault)
        {
            node["orbit"] = SaveCameraShotOrbit(point.Orbit);
        }

        var blend = new JObject();
        CameraShotTransitionData transition = point.Transition;
        if (transition.Curve != CameraShotCurve.Cut)
        {
            blend["curve"] = SaveCameraShotCurve(transition.Curve);
        }

        if (transition.Seconds != 0f)
        {
            blend["seconds"] = transition.Seconds;
        }

        if (transition.HalfLifeSeconds != 0f)
        {
            blend["half_life_seconds"] = transition.HalfLifeSeconds;
        }

        if (transition.Tolerance != CameraShotBlend.DefaultTolerance)
        {
            blend["tolerance"] = transition.Tolerance;
        }

        if (blend.Count > 0)
        {
            node["blend"] = blend;
        }

        return node;
    }

    private static JObject SaveCameraShotOrbit(CameraShotOrbitData orbit)
    {
        // ADR-0387: each key only when it differs from its default, like the other keys of a point.
        var node = new JObject();
        if (orbit.Degrees != 0f)
        {
            node["degrees"] = orbit.Degrees;
        }

        if (orbit.Radius != 0f)
        {
            node["radius"] = orbit.Radius;
        }

        if (orbit.Height != 0f)
        {
            node["height"] = orbit.Height;
        }

        if (orbit.DegreesPerSecond != 0f)
        {
            node["degrees_per_second"] = orbit.DegreesPerSecond;
        }

        if (orbit.RadiusPerSecond != 0f)
        {
            node["radius_per_second"] = orbit.RadiusPerSecond;
        }

        if (orbit.HeightPerSecond != 0f)
        {
            node["height_per_second"] = orbit.HeightPerSecond;
        }

        if (orbit.Seconds != 0f)
        {
            node["seconds"] = orbit.Seconds;
        }

        if (orbit.HoldAtEnd)
        {
            node["hold_at_end"] = true;
        }

        return node;
    }

    private static string SaveCameraShotCurve(CameraShotCurve curve)
    {
        return curve switch
        {
            CameraShotCurve.Linear => "linear",
            CameraShotCurve.Ease => "ease",
            CameraShotCurve.Damp => "damp",
            _ => "cut",
        };
    }

    /// <summary>Writes only what the action holds: an optional field left null is not written.</summary>
    private static void SaveFollowPath(FollowPathCutsceneActionData action, JObject node)
    {
        if (action.EntityName != null)
        {
            node["entity"] = action.EntityName;
        }

        var points = new JArray();
        for (int index = 0; index < action.Points.Count; index++)
        {
            FollowPathPoint point = action.Points[index];
            var pointNode = new JObject();
            if (point.Time is { } time)
            {
                pointNode["time"] = time;
            }

            if (point.Position is { } position)
            {
                pointNode["position"] = JsonValueWriter.SaveVector3(position);
            }

            if (point.Event != null)
            {
                var eventNode = new JObject();
                if (point.Event.Name != null)
                {
                    eventNode["name"] = point.Event.Name;
                }

                if (point.Event.Payload != null)
                {
                    eventNode["payload"] = point.Event.Payload;
                }

                pointNode["event"] = eventNode;
            }

            points.Add(pointNode);
        }

        node["points"] = points;
        if (action.Seconds is { } seconds)
        {
            node["seconds"] = seconds;
        }

        if (action.Orient is { } orient)
        {
            node["orient"] = orient.ToString();
        }

        if (action.YawOffsetDegrees is { } yawOffsetDegrees)
        {
            node["yaw_offset_degrees"] = yawOffsetDegrees;
        }

        if (action.Shape != FollowPathShape.Linear)
        {
            node["shape"] = action.Shape.ToString();
        }

        if (action.Ease != FollowPathEase.None)
        {
            node["ease"] = action.Ease.ToString();
        }

        if (action.TurnSeconds != 0f)
        {
            node["turn_seconds"] = action.TurnSeconds;
        }
    }

    // A value at its default is not written, nor an empty text.
    private static void SaveShowDialogue(ShowDialogueCutsceneActionData action, JObject node)
    {
        SaveText("box", action.Box, node);
        SaveText("text", action.Text, node);
        SaveText("dialogue", action.Dialogue, node);
        SaveText("line", action.Line, node);
        SaveInteger("x", action.X, node);
        SaveInteger("y", action.Y, node);
        SaveInteger("width", action.Width, node);
        SaveInteger("height", action.Height, node);
        if (!action.AcceptsInput)
        {
            node["accepts_input"] = false;
        }

        if (!action.BlocksPlayer)
        {
            node["blocks_player"] = false;
        }

        if (action.CharactersPerSecond is { } charactersPerSecond)
        {
            node["characters_per_second"] = charactersPerSecond;
        }
    }

    private static void SaveText(string key, string? text, JObject node)
    {
        if (!string.IsNullOrEmpty(text))
        {
            node[key] = text;
        }
    }

    private static void SaveInteger(string key, int? value, JObject node)
    {
        if (value is { } integer)
        {
            node[key] = integer;
        }
    }

    // A value at its default is not written, except the duration and the frequency, which have none.
    private static void SaveCameraShake(CameraShakeCutsceneActionData action, JObject node)
    {
        if (action.EntityName != null)
        {
            node["entity"] = action.EntityName;
        }

        node["seconds"] = action.Seconds;
        if (action.PositionAmplitude != Vector3.Zero)
        {
            node["position_amplitude"] = JsonValueWriter.SaveVector3(action.PositionAmplitude);
        }

        if (action.RotationAmplitudeDegrees != Vector3.Zero)
        {
            node["rotation_amplitude_degrees"] = JsonValueWriter.SaveVector3(action.RotationAmplitudeDegrees);
        }

        node["frequency"] = action.Frequency;
        if (action.Waveform == CameraShakeWaveform.Sine)
        {
            node["waveform"] = "sine";
        }

        if (action.Seed != 0)
        {
            node["seed"] = action.Seed;
        }

        if (action.FadeInSeconds != 0f)
        {
            node["fade_in_seconds"] = action.FadeInSeconds;
        }

        if (action.HalfLifeSeconds is { } halfLife)
        {
            node["half_life_seconds"] = halfLife;
        }

        if (action.FadeOutSeconds != 0f)
        {
            node["fade_out_seconds"] = action.FadeOutSeconds;
        }

        if (!action.Wait)
        {
            node["wait"] = false;
        }
    }

    private static void SaveAnimateTransform(AnimateTransformCutsceneActionData action, JObject node)
    {
        if (action.EntityName != null)
        {
            node["entity"] = action.EntityName;
        }

        if (action.Axes == TransformOffsetAxes.Parent)
        {
            node["axes"] = "parent";
        }

        if (action.AtEnd == AnimateTransformEnd.Restore)
        {
            node["at_end"] = "restore";
        }

        var tracks = new JObject();
        foreach (VisualEffectPropertyTrack track in action.Tracks)
        {
            tracks[VisualEffectProperties.GetName(track.Property)] = VisualEffectAssetJsonWriter.SaveTrack(track.Property, track.Track);
        }

        node["tracks"] = tracks;
    }

    private static JArray SaveColor(Color color)
    {
        return new JArray(color.R, color.G, color.B, color.A);
    }
}
