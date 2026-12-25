using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.CameraShakes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Cutscenes.Serialization;

public static class CutsceneAssetJsonSerializer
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

    public static void Load(CutsceneAsset asset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(node);

        // A file without a version is a version 1 file; a version 1 file is upgraded to seconds before it is read (ADR-0392).
        int version = CutsceneAssetUpgrader.ReadVersion(node);
        if (!CanMigrate(version))
        {
            throw new InvalidOperationException(version > CutsceneAsset.CurrentVersion
                ? $"Cutscene asset version {version} is newer than supported version {CutsceneAsset.CurrentVersion}."
                : $"Cutscene asset version {version} is invalid (the first version is 1).");
        }

        asset.UpgradedFrom = null;
        asset.UpgradeReport = null;
        asset.FramesPerSecondError = null;
        if (version < CutsceneAsset.CurrentVersion)
        {
            node = CutsceneAssetUpgrader.Upgrade(node, out CutsceneUpgradeReport report);
            asset.UpgradedFrom = version;
            asset.UpgradeReport = report;
            asset.FramesPerSecondError = report.RateError;
        }
        else if (node[CutsceneAssetUpgrader.FramesPerSecondKey] != null)
        {
            asset.FramesPerSecondError = $"{CutsceneAssetUpgrader.FramesPerSecondKey} is read only in a version 1 file, to declare the rate of its frames; a version {CutsceneAsset.CurrentVersion} file is in seconds.";
        }

        asset.Version = CutsceneAsset.CurrentVersion;
        LoadRoles(asset, node);
        asset.RootAction = node["root_action"] is JObject rootActionNode
            ? LoadAction(rootActionNode)
            : null;
    }

    /// <summary>A list of strings; anything else is a format error that the validator reports with its context.</summary>
    private static void LoadRoles(CutsceneAsset asset, JObject node)
    {
        asset.Roles.Clear();
        asset.RolesFormatError = null;
        if (node["roles"] is not { } rolesNode)
        {
            return;
        }

        if (rolesNode is not JArray rolesArray)
        {
            asset.RolesFormatError = $"roles must be a list of role names, but is {rolesNode.ToString(Newtonsoft.Json.Formatting.None)}.";
            return;
        }

        for (int index = 0; index < rolesArray.Count; index++)
        {
            JToken item = rolesArray[index];
            if (item is { Type: JTokenType.String })
            {
                asset.Roles.Add(item.GetString());
            }
            else if (asset.RolesFormatError == null)
            {
                asset.RolesFormatError = $"roles[{index}] must be a role name (a string), but is {item.ToString(Newtonsoft.Json.Formatting.None)}.";
            }
        }
    }

    public static bool CanMigrate(int version)
        => version > 0 && version <= CutsceneAsset.CurrentVersion;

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
                break;

            case MoveToCutsceneActionData moveToAction:
                node["entity"] = moveToAction.EntityName;
                node["destination"] = SaveVector3(moveToAction.Destination);
                node["stopping_distance"] = moveToAction.StoppingDistance;
                node["timeout_seconds"] = moveToAction.TimeoutSeconds;
                break;

            case NavigateToCutsceneActionData navigateToAction:
                node["entity"] = navigateToAction.EntityName;
                node["destination"] = SaveVector3(navigateToAction.Destination);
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
                node["actions"] = SaveActions(atAction.Actions);
                break;

            case RepeatCutsceneActionData repeatAction:
                if (repeatAction.Count is { } repeatCount)
                {
                    node["count"] = repeatCount;
                }

                node["actions"] = SaveActions(repeatAction.Actions);
                break;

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
                    node["offset"] = SaveVector3(playEffectAction.Offset);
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

                node["offset"] = SaveVector3(moveByAction.Offset);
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

    private static JArray SaveActions(List<CutsceneActionData> actions)
    {
        var actionsNode = new JArray();
        for (int index = 0; index < actions.Count; index++)
        {
            actionsNode.Add(SaveAction(actions[index]));
        }

        return actionsNode;
    }

    private static CutsceneActionData LoadAction(JObject node)
    {
        string actionType = node["type"]?.GetString() ?? string.Empty;
        return actionType switch
        {
            CutsceneActionTypes.Wait => LoadWait(node),
            CutsceneActionTypes.MoveTo => LoadMoveTo(node),
            CutsceneActionTypes.NavigateTo => LoadNavigateTo(node),
            CutsceneActionTypes.PlaySound => LoadPlaySound(node),
            CutsceneActionTypes.PlayEffect => LoadPlayEffect(node),
            CutsceneActionTypes.PlayMusic => LoadPlayMusic(node),
            CutsceneActionTypes.StopMusic => LoadStopMusic(node),
            CutsceneActionTypes.StopSound => LoadStopSound(node),
            CutsceneActionTypes.FadeMusic => LoadFadeMusic(node),
            CutsceneActionTypes.FadeScreen => LoadFadeScreen(node),
            CutsceneActionTypes.OpenScreen => new OpenScreenCutsceneActionData { Target = ReadTarget(node) },
            CutsceneActionTypes.PlayVideo => new PlayVideoCutsceneActionData { Target = ReadTarget(node) },
            CutsceneActionTypes.ChangeWorld => new ChangeWorldCutsceneActionData { Target = ReadTarget(node) },
            CutsceneActionTypes.ShowSprite => LoadShowSprite(node),
            CutsceneActionTypes.HideSprite => LoadHideSprite(node),
            CutsceneActionTypes.PlayVideoSprite => LoadPlayVideoSprite(node),
            CutsceneActionTypes.StartVideoSprite => LoadStartVideoSprite(node),
            CutsceneActionTypes.PlayCameraTrack => LoadPlayCameraTrack(node),
            CutsceneActionTypes.StartCameraTrack => LoadStartCameraTrack(node),
            CutsceneActionTypes.MoveSprite => LoadMoveSprite(node),
            CutsceneActionTypes.TintSprite => LoadTintSprite(node),
            CutsceneActionTypes.Sequence => LoadSequence(node),
            CutsceneActionTypes.Parallel => LoadParallel(node),
            CutsceneActionTypes.Repeat => LoadRepeat(node),
            CutsceneActionTypes.At => LoadAt(node),
            CutsceneActionTypes.ExitOnInput => LoadExitOnInput(node),
            CutsceneActionTypes.Event => LoadEvent(node),
            CutsceneActionTypes.WaitSignal => LoadWaitSignal(node),
            CutsceneActionTypes.PlayClip => LoadPlayClip(node),
            CutsceneActionTypes.FaceEntity => LoadFaceEntity(node),
            CutsceneActionTypes.MoveRelative => LoadMoveRelative(node),
            CutsceneActionTypes.MoveBy => LoadMoveBy(node),
            CutsceneActionTypes.FollowPath => LoadFollowPath(node),
            CutsceneActionTypes.RestoreTransform => LoadRestoreTransform(node),
            CutsceneActionTypes.SetVisible => LoadSetVisible(node),
            CutsceneActionTypes.FadeEntity => LoadFadeEntity(node),
            CutsceneActionTypes.CameraShot => LoadCameraShot(node),
            CutsceneActionTypes.TintGroup => LoadTintGroup(node),
            CutsceneActionTypes.CameraShake => LoadCameraShake(node),
            CutsceneActionTypes.AnimateTransform => LoadAnimateTransform(node),
            _ => new UnknownCutsceneActionData(actionType)
        };
    }

    private static WaitCutsceneActionData LoadWait(JObject node)
    {
        var action = new WaitCutsceneActionData();
        action.Seconds = ReadNumber(node, "seconds", action.FormatErrors) ?? 0f;
        return action;
    }

    private static MoveToCutsceneActionData LoadMoveTo(JObject node)
    {
        var action = new MoveToCutsceneActionData();
        action.EntityName = ReadOptionalText(node, "entity", action.FormatErrors) ?? string.Empty;
        action.Destination = ReadVector3(node, "destination", action.FormatErrors) ?? Vector3.Zero;
        action.StoppingDistance = ReadNumber(node, "stopping_distance", action.FormatErrors) ?? 0.1f;
        action.TimeoutSeconds = ReadNumber(node, "timeout_seconds", action.FormatErrors) ?? 0f;
        return action;
    }

    private static NavigateToCutsceneActionData LoadNavigateTo(JObject node)
    {
        var action = new NavigateToCutsceneActionData();
        action.EntityName = ReadOptionalText(node, "entity", action.FormatErrors) ?? string.Empty;
        action.Destination = ReadVector3(node, "destination", action.FormatErrors) ?? Vector3.Zero;
        action.StoppingDistance = ReadNumber(node, "stopping_distance", action.FormatErrors) ?? 0.1f;
        action.TimeoutSeconds = ReadNumber(node, "timeout_seconds", action.FormatErrors) ?? 0f;
        return action;
    }

    private static StopMusicCutsceneActionData LoadStopMusic(JObject node)
    {
        var action = new StopMusicCutsceneActionData();
        action.FadeOutSeconds = ReadNumber(node, "fade_out_seconds", action.FormatErrors) ?? 0f;
        return action;
    }

    private static FadeMusicCutsceneActionData LoadFadeMusic(JObject node)
    {
        var action = new FadeMusicCutsceneActionData();
        action.TargetVolume = ReadNumber(node, "target_volume", action.FormatErrors) ?? 0f;
        action.DurationSeconds = ReadNumber(node, "duration_seconds", action.FormatErrors) ?? 0f;
        return action;
    }

    private static PlayEffectCutsceneActionData LoadPlayEffect(JObject node)
    {
        var action = new PlayEffectCutsceneActionData();
        action.EffectAssetId = ReadAssetId(node, "effect", action.FormatErrors);
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Bone = ReadString(node, "bone", action.FormatErrors);
        action.Offset = ReadVector3(node, "offset", action.FormatErrors) ?? Vector3.Zero;
        action.Follow = ReadBoolean(node, "follow", action.FormatErrors) ?? true;
        action.Wait = ReadBoolean(node, "wait", action.FormatErrors) ?? true;
        return action;
    }

    private static PlaySoundCutsceneActionData LoadPlaySound(JObject node)
    {
        var action = new PlaySoundCutsceneActionData();
        action.SoundAssetId = ReadAssetId(node, "sound_asset_id", action.FormatErrors);
        action.Volume = ReadNumber(node, "volume", action.FormatErrors) ?? 1f;
        action.BusName = ReadOptionalText(node, "bus_name", action.FormatErrors) ?? string.Empty;
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Bone = ReadString(node, "bone", action.FormatErrors);
        action.Follow = ReadBoolean(node, "follow", action.FormatErrors) ?? false;
        action.Lifetime = ReadEnum<CutsceneAudioLifetime>(node, "lifetime", action.FormatErrors) ?? CutsceneAudioLifetime.World;
        action.Name = ReadString(node, "name", action.FormatErrors);
        return action;
    }

    private static StopSoundCutsceneActionData LoadStopSound(JObject node)
    {
        var action = new StopSoundCutsceneActionData();
        action.Name = ReadString(node, "name", action.FormatErrors);
        action.FadeOutSeconds = ReadNumber(node, "fade_out_seconds", action.FormatErrors) ?? 0f;
        return action;
    }

    private static PlayMusicCutsceneActionData LoadPlayMusic(JObject node)
    {
        var action = new PlayMusicCutsceneActionData();
        action.SoundAssetId = ReadAssetId(node, "sound_asset_id", action.FormatErrors);
        action.FadeInSeconds = ReadNumber(node, "fade_in_seconds", action.FormatErrors) ?? 0f;
        action.Crossfade = ReadBoolean(node, "crossfade", action.FormatErrors) ?? true;
        action.Lifetime = ReadEnum<CutsceneAudioLifetime>(node, "lifetime", action.FormatErrors) ?? CutsceneAudioLifetime.World;
        return action;
    }

    /// <summary>
    /// The colour-only keys are read as before; the keys of the explicit form (ADR-0340) are read with absent ones staying
    /// null.
    /// </summary>
    private static FadeScreenCutsceneActionData LoadFadeScreen(JObject node)
    {
        var action = new FadeScreenCutsceneActionData
        {
            HasColourChannels = node["r"] != null || node["g"] != null || node["b"] != null,
        };
        action.R = ReadByte(node, "r", action.FormatErrors) ?? 0;
        action.G = ReadByte(node, "g", action.FormatErrors) ?? 0;
        action.B = ReadByte(node, "b", action.FormatErrors) ?? 0;
        action.DurationSeconds = ReadNumber(node, "duration_seconds", action.FormatErrors) ?? 0f;
        action.BlendMode = ReadEnum<SpriteBlendMode>(node, "blend_mode", action.FormatErrors) ?? SpriteBlendMode.Additive;
        action.From = ReadColor(node, "from", action.FormatErrors);
        action.To = ReadColor(node, "to", action.FormatErrors);
        action.Layer = ReadEnum<ScreenEffectLayer>(node, "layer", action.FormatErrors);
        action.SortOrder = ReadInteger(node, "sort_order", action.FormatErrors);
        action.WipeEdge = ReadEnum<ScreenWipeEdge>(node, "wipe_edge", action.FormatErrors);
        action.WipeFrom = ReadNumber(node, "wipe_from", action.FormatErrors);
        action.WipeTo = ReadNumber(node, "wipe_to", action.FormatErrors);
        action.Mask = ReadString(node, "mask", action.FormatErrors);
        action.MaskFrom = ReadNumber(node, "mask_from", action.FormatErrors);
        action.MaskTo = ReadNumber(node, "mask_to", action.FormatErrors);
        action.MaskSoftness = ReadNumber(node, "mask_softness", action.FormatErrors);
        action.MaskInvert = ReadBoolean(node, "mask_invert", action.FormatErrors);
        return action;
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

    private static ShowSpriteCutsceneActionData LoadShowSprite(JObject node)
    {
        var action = new ShowSpriteCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Sprite = ReadString(node, "sprite", action.FormatErrors);
        action.X = ReadNumber(node, "x", action.FormatErrors);
        action.Y = ReadNumber(node, "y", action.FormatErrors);
        action.Color = ReadColor(node, "color", action.FormatErrors);
        action.BlendMode = ReadEnum<SpriteBlendMode>(node, "blend_mode", action.FormatErrors);
        return action;
    }

    private static HideSpriteCutsceneActionData LoadHideSprite(JObject node)
    {
        var action = new HideSpriteCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        return action;
    }

    private static PlayVideoSpriteCutsceneActionData LoadPlayVideoSprite(JObject node)
    {
        var action = new PlayVideoSpriteCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        return action;
    }

    private static StartVideoSpriteCutsceneActionData LoadStartVideoSprite(JObject node)
    {
        var action = new StartVideoSpriteCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        return action;
    }

    private static PlayCameraTrackCutsceneActionData LoadPlayCameraTrack(JObject node)
    {
        var action = new PlayCameraTrackCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.TrackName = ReadString(node, "track", action.FormatErrors);
        action.FollowName = ReadString(node, "follow", action.FormatErrors);
        action.Bone = ReadString(node, "bone", action.FormatErrors);
        return action;
    }

    private static StartCameraTrackCutsceneActionData LoadStartCameraTrack(JObject node)
    {
        var action = new StartCameraTrackCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.TrackName = ReadString(node, "track", action.FormatErrors);
        return action;
    }

    private static MoveSpriteCutsceneActionData LoadMoveSprite(JObject node)
    {
        var action = new MoveSpriteCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.X = ReadNumber(node, "x", action.FormatErrors);
        action.Y = ReadNumber(node, "y", action.FormatErrors);
        action.Speed = ReadNumber(node, "speed", action.FormatErrors);
        return action;
    }

    private static TintSpriteCutsceneActionData LoadTintSprite(JObject node)
    {
        var action = new TintSpriteCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Color = ReadColor(node, "color", action.FormatErrors);
        action.Duration = ReadNumber(node, "duration", action.FormatErrors);
        return action;
    }

    private static WaitSignalCutsceneActionData LoadWaitSignal(JObject node)
    {
        var action = new WaitSignalCutsceneActionData();
        action.Name = ReadString(node, "name", action.FormatErrors);
        action.TimeoutSeconds = ReadNumber(node, "timeout_seconds", action.FormatErrors);
        return action;
    }

    private static EventCutsceneActionData LoadEvent(JObject node)
    {
        var action = new EventCutsceneActionData();
        action.Name = ReadString(node, "name", action.FormatErrors);
        action.Payload = ReadOptionalText(node, "payload", action.FormatErrors);
        return action;
    }

    private static FaceEntityCutsceneActionData LoadFaceEntity(JObject node)
    {
        var action = new FaceEntityCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.TowardName = ReadString(node, "toward", action.FormatErrors);
        action.Seconds = ReadNumber(node, "seconds", action.FormatErrors) ?? 0f;
        action.YawOffsetDegrees = ReadNumber(node, "yaw_offset_degrees", action.FormatErrors) ?? 0f;
        return action;
    }

    private static MoveRelativeCutsceneActionData LoadMoveRelative(JObject node)
    {
        var action = new MoveRelativeCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.TowardName = ReadString(node, "toward", action.FormatErrors);
        action.StopDistance = ReadNumber(node, "stop_distance", action.FormatErrors) ?? 0f;
        action.StopDistanceAddParameter = ReadOptionalText(node, "stop_distance_add", action.FormatErrors);
        action.Seconds = ReadNumber(node, "seconds", action.FormatErrors) ?? 0f;
        action.KeepHeight = ReadBoolean(node, "keep_height", action.FormatErrors) ?? true;
        return action;
    }

    private static JObject SaveCameraShotPoint(CameraShotPointData point)
    {
        // ADR-0355: each key only when it differs from its default, so a point is written back as it was read.
        var node = new JObject();
        if (point.Position is { } position)
        {
            node["position"] = SaveVector3(position);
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
            node["offset"] = SaveVector3(point.Offset);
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

    private static CameraShotCutsceneActionData LoadCameraShot(JObject node)
    {
        var action = new CameraShotCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Eye = ReadCameraShotPoint(node, "eye", action.FormatErrors);
        action.Focus = ReadCameraShotPoint(node, "focus", action.FormatErrors);
        action.Wait = ReadBoolean(node, "wait", action.FormatErrors) ?? true;
        return action;
    }

    /// <summary>
    /// An object with the keys of <see cref="CameraShotPointData"/>; anything else is a format error. Format errors of the
    /// point are copied to <paramref name="errors"/> under <c>key.name</c>, with the message starting by that same name.
    /// </summary>
    private static CameraShotPointData ReadCameraShotPoint(JObject node, string key, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return null;
        }

        if (value is not JObject pointNode)
        {
            errors[key] = $"{key} must be an object, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
            return new CameraShotPointData();
        }

        var point = new CameraShotPointData();
        Dictionary<string, string> local = point.FormatErrors;
        point.Position = ReadVector3(pointNode, "position", local);
        point.Target = ReadString(pointNode, "target", local);
        point.Bone = ReadString(pointNode, "bone", local);
        ReadStringList(pointNode, "targets", point.Targets, local);
        point.RelativeTo = ReadCameraShotRelativePoint(pointNode, local);
        point.Offset = ReadVector3(pointNode, "offset", local) ?? Vector3.Zero;
        point.Follow = ReadBoolean(pointNode, "follow", local) ?? true;
        point.AnchorHeight = ReadBoolean(pointNode, "anchor_height", local) ?? true;
        ReadStringList(pointNode, "offset_scale", point.OffsetScaleParameters, local);
        point.OffsetTurnParameter = ReadString(pointNode, "offset_turn_degrees", local);
        ReadStringList(pointNode, "offset_add", point.OffsetAddParameters, local);
        ReadCameraShotOrbit(pointNode, point.Orbit, local);
        ReadCameraShotTransition(pointNode, point.Transition, local);

        foreach (KeyValuePair<string, string> error in local)
        {
            errors[$"{key}.{error.Key}"] = $"{key}.{error.Value}";
        }

        return point;
    }

    /// <summary><c>"focus"</c> (ADR-0387); anything else is a format error, a missing key reads as none.</summary>
    private static CameraShotRelativePoint ReadCameraShotRelativePoint(JObject pointNode, Dictionary<string, string> errors)
    {
        if (pointNode["relative_to"] is not { } value)
        {
            return CameraShotRelativePoint.None;
        }

        if (value is { Type: JTokenType.String } && value.GetString() == "focus")
        {
            return CameraShotRelativePoint.Focus;
        }

        errors["relative_to"] = $"relative_to must be \"focus\", but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return CameraShotRelativePoint.None;
    }

    /// <summary>The <c>orbit</c> object of a point (ADR-0387); its format errors are named <c>orbit.key</c>.</summary>
    private static void ReadCameraShotOrbit(JObject pointNode, CameraShotOrbitData orbit, Dictionary<string, string> errors)
    {
        if (pointNode["orbit"] is not { } value)
        {
            return;
        }

        if (value is not JObject orbitNode)
        {
            errors["orbit"] = $"orbit must be an object, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
            return;
        }

        var orbitErrors = new Dictionary<string, string>();
        orbit.Degrees = ReadNumber(orbitNode, "degrees", orbitErrors) ?? 0f;
        orbit.Radius = ReadNumber(orbitNode, "radius", orbitErrors) ?? 0f;
        orbit.Height = ReadNumber(orbitNode, "height", orbitErrors) ?? 0f;
        orbit.DegreesPerSecond = ReadNumber(orbitNode, "degrees_per_second", orbitErrors) ?? 0f;
        orbit.RadiusPerSecond = ReadNumber(orbitNode, "radius_per_second", orbitErrors) ?? 0f;
        orbit.HeightPerSecond = ReadNumber(orbitNode, "height_per_second", orbitErrors) ?? 0f;
        orbit.Seconds = ReadNumber(orbitNode, "seconds", orbitErrors) ?? 0f;
        orbit.HoldAtEnd = ReadBoolean(orbitNode, "hold_at_end", orbitErrors) ?? false;

        foreach (KeyValuePair<string, string> error in orbitErrors)
        {
            errors[$"orbit.{error.Key}"] = $"orbit.{error.Value}";
        }
    }

    private static void ReadCameraShotTransition(JObject pointNode, CameraShotTransitionData transition, Dictionary<string, string> errors)
    {
        if (pointNode["blend"] is not { } value)
        {
            return;
        }

        if (value is not JObject blendNode)
        {
            errors["blend"] = $"blend must be an object, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
            return;
        }

        var blendErrors = new Dictionary<string, string>();
        if (blendNode["curve"] is { } curveValue)
        {
            string curveName = curveValue.Type == JTokenType.String ? curveValue.GetString() : null;
            switch (curveName)
            {
                case "cut":
                    transition.Curve = CameraShotCurve.Cut;
                    break;
                case "linear":
                    transition.Curve = CameraShotCurve.Linear;
                    break;
                case "ease":
                    transition.Curve = CameraShotCurve.Ease;
                    break;
                case "damp":
                    transition.Curve = CameraShotCurve.Damp;
                    break;
                default:
                    blendErrors["curve"] = $"curve must be one of cut, linear, ease, damp, but is {curveValue.ToString(Newtonsoft.Json.Formatting.None)}.";
                    break;
            }
        }

        transition.Seconds = ReadNumber(blendNode, "seconds", blendErrors) ?? 0f;
        transition.HalfLifeSeconds = ReadNumber(blendNode, "half_life_seconds", blendErrors) ?? 0f;
        transition.Tolerance = ReadNumber(blendNode, "tolerance", blendErrors) ?? CameraShotBlend.DefaultTolerance;

        foreach (KeyValuePair<string, string> error in blendErrors)
        {
            errors[$"blend.{error.Key}"] = $"blend.{error.Value}";
        }
    }

    private static MoveByCutsceneActionData LoadMoveBy(JObject node)
    {
        var action = new MoveByCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Offset = ReadVector3(node, "offset", action.FormatErrors) ?? Vector3.Zero;
        action.Seconds = ReadNumber(node, "seconds", action.FormatErrors) ?? 0f;
        action.TurnDegrees = ReadNumber(node, "turn_degrees", action.FormatErrors) ?? 0f;
        return action;
    }

    /// <summary>
    /// The points are read in the order of the file, each with its own format errors; <c>points</c> that is not a list, or an
    /// item that is not an object, is a format error of the action under <c>points</c>.
    /// </summary>
    private static FollowPathCutsceneActionData LoadFollowPath(JObject node)
    {
        var action = new FollowPathCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Seconds = ReadNumber(node, "seconds", action.FormatErrors);
        action.Orient = ReadEnum<FollowPathOrientation>(node, "orient", action.FormatErrors);
        action.YawOffsetDegrees = ReadNumber(node, "yaw_offset_degrees", action.FormatErrors);
        if (node["points"] is not { } pointsNode)
        {
            return action;
        }

        if (pointsNode is not JArray pointsArray)
        {
            action.FormatErrors["points"] = $"points must be a list of points, but is {pointsNode.ToString(Newtonsoft.Json.Formatting.None)}.";
            return action;
        }

        for (int index = 0; index < pointsArray.Count; index++)
        {
            if (pointsArray[index] is not JObject pointNode)
            {
                action.FormatErrors["points"] = $"points[{index}] must be an object with time and position, but is {pointsArray[index].ToString(Newtonsoft.Json.Formatting.None)}.";
                action.Points.Clear();
                return action;
            }

            var point = new FollowPathPoint();
            point.Time = ReadNumber(pointNode, "time", point.FormatErrors);
            point.Position = ReadVector3(pointNode, "position", point.FormatErrors);
            if (pointNode["event"] is { } eventNode)
            {
                if (eventNode is JObject eventObject)
                {
                    point.Event = LoadEvent(eventObject);
                }
                else
                {
                    point.FormatErrors["event"] = $"event must be an object with a name and an optional payload, but is {eventNode.ToString(Newtonsoft.Json.Formatting.None)}.";
                }
            }

            action.Points.Add(point);
        }

        return action;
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
                pointNode["position"] = SaveVector3(position);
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
    }

    private static RestoreTransformCutsceneActionData LoadRestoreTransform(JObject node)
    {
        var action = new RestoreTransformCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Position = ReadBoolean(node, "position", action.FormatErrors) ?? true;
        action.Rotation = ReadBoolean(node, "rotation", action.FormatErrors) ?? true;
        action.Seconds = ReadNumber(node, "seconds", action.FormatErrors) ?? 0f;
        return action;
    }

    private static SetVisibleCutsceneActionData LoadSetVisible(JObject node)
    {
        var action = new SetVisibleCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Group = ReadString(node, "group", action.FormatErrors);
        action.Visible = ReadBoolean(node, "visible", action.FormatErrors);
        return action;
    }

    private static FadeEntityCutsceneActionData LoadFadeEntity(JObject node)
    {
        var action = new FadeEntityCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Opacity = ReadNumber(node, "opacity", action.FormatErrors);
        action.Seconds = ReadNumber(node, "seconds", action.FormatErrors) ?? 0f;
        action.Blend = ReadEnum<RiggedMaterialBlendMode>(node, "blend", action.FormatErrors);
        action.Layering = ReadEnum<SkinnedBlendLayering>(node, "layering", action.FormatErrors);
        return action;
    }

    private static TintGroupCutsceneActionData LoadTintGroup(JObject node)
    {
        var action = new TintGroupCutsceneActionData();
        action.Group = ReadString(node, "group", action.FormatErrors);
        action.Color = ReadColorComponents(node, "color", action.FormatErrors);
        action.Amount = ReadNumber(node, "amount", action.FormatErrors);
        action.Seconds = ReadNumber(node, "seconds", action.FormatErrors) ?? 0f;
        action.Interpolation = ReadRampInterpolation(node, action.FormatErrors);
        return action;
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
            node["position_amplitude"] = SaveVector3(action.PositionAmplitude);
        }

        if (action.RotationAmplitudeDegrees != Vector3.Zero)
        {
            node["rotation_amplitude_degrees"] = SaveVector3(action.RotationAmplitudeDegrees);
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

    private static CameraShakeCutsceneActionData LoadCameraShake(JObject node)
    {
        var action = new CameraShakeCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Seconds = ReadNumber(node, "seconds", action.FormatErrors) ?? 0f;
        action.PositionAmplitude = ReadVector3(node, "position_amplitude", action.FormatErrors) ?? Vector3.Zero;
        action.RotationAmplitudeDegrees = ReadVector3(node, "rotation_amplitude_degrees", action.FormatErrors) ?? Vector3.Zero;
        action.Frequency = ReadNumber(node, "frequency", action.FormatErrors) ?? 0f;
        action.Waveform = ReadChoice(node, "waveform", "noise", "sine", action.FormatErrors) ? CameraShakeWaveform.Sine : CameraShakeWaveform.Noise;
        action.Seed = ReadInteger(node, "seed", action.FormatErrors) ?? 0;
        action.FadeInSeconds = ReadNumber(node, "fade_in_seconds", action.FormatErrors) ?? 0f;
        action.HalfLifeSeconds = ReadNumber(node, "half_life_seconds", action.FormatErrors);
        action.FadeOutSeconds = ReadNumber(node, "fade_out_seconds", action.FormatErrors) ?? 0f;
        action.Wait = ReadBoolean(node, "wait", action.FormatErrors) ?? true;
        return action;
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
            tracks[VisualEffectProperties.GetName(track.Property)] = VisualEffectAssetJsonSerializer.SaveTrack(track.Property, track.Track);
        }

        node["tracks"] = tracks;
    }

    private static AnimateTransformCutsceneActionData LoadAnimateTransform(JObject node)
    {
        var action = new AnimateTransformCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Axes = ReadChoice(node, "axes", "entity", "parent", action.FormatErrors) ? TransformOffsetAxes.Parent : TransformOffsetAxes.Entity;
        action.AtEnd = ReadChoice(node, "at_end", "keep", "restore", action.FormatErrors) ? AnimateTransformEnd.Restore : AnimateTransformEnd.Keep;
        const string key = "tracks";
        if (node[key] is not { } token)
        {
            return action;
        }

        if (token is not JObject tracks)
        {
            action.FormatErrors[key] = $"{key} must be an object of position, rotation and scale tracks, but is {token.ToString(Newtonsoft.Json.Formatting.None)}.";
            return action;
        }

        // The tracks have the format and the messages of those of a visual effect (ADR-0437 D1).
        var errors = new List<VisualEffectValidationMessage>();
        foreach (JProperty property in tracks.Properties())
        {
            string trackPath = $"{key}.{property.Name}";
            if (!VisualEffectProperties.TryParse(property.Name, out VisualEffectProperty effectProperty)
                || !AnimateTransformCutsceneActionData.Properties.Contains(effectProperty))
            {
                errors.Add(new VisualEffectValidationMessage(trackPath, "is not a property of a transform: use position, rotation or scale."));
            }
            else if (property.Value is not JObject trackNode)
            {
                errors.Add(new VisualEffectValidationMessage(trackPath, $"must be an object, but is {property.Value.ToString(Newtonsoft.Json.Formatting.None)}."));
            }
            else
            {
                action.Tracks.Add(new VisualEffectPropertyTrack(effectProperty, VisualEffectAssetJsonSerializer.LoadTrack(effectProperty, trackNode, trackPath, errors)));
            }
        }

        foreach (VisualEffectValidationMessage error in errors)
        {
            action.FormatErrors[error.Path] = $"{error.Path} {error.Message}";
        }

        return action;
    }

    /// <summary>True for <paramref name="other"/>, false for <paramref name="normal"/> or a missing key; anything else is a format error.</summary>
    private static bool ReadChoice(JObject node, string key, string normal, string other, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return false;
        }

        string name = value.Type == JTokenType.String ? value.GetString() : null;
        if (name != normal && name != other)
        {
            errors[key] = $"{key} must be \"{normal}\" or \"{other}\", but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        }

        return name == other;
    }

    /// <summary>Three finite numbers, red, green and blue; anything else is a format error, a missing key reads as absent.</summary>
    private static Vector3? ReadColorComponents(JObject node, string key, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return null;
        }

        if (value is JArray { Count: 3 } components
            && TryGetFiniteNumber(components[0], out float red)
            && TryGetFiniteNumber(components[1], out float green)
            && TryGetFiniteNumber(components[2], out float blue))
        {
            return new Vector3(red, green, blue);
        }

        errors[key] = $"{key} must be [ red, green, blue ], three finite numbers, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return null;
    }

    private static string GetRampInterpolationName(CutsceneRampInterpolation interpolation) => interpolation switch
    {
        CutsceneRampInterpolation.Ease => "ease",
        CutsceneRampInterpolation.Accelerate => "accelerate",
        CutsceneRampInterpolation.Decelerate => "decelerate",
        _ => "linear",
    };

    /// <summary>The curve of a ramp by its name, <c>"linear"</c> when the key is missing; anything else is a format error.</summary>
    private static CutsceneRampInterpolation ReadRampInterpolation(JObject node, Dictionary<string, string> errors)
    {
        const string key = "interpolation";
        if (node[key] is not { } value)
        {
            return CutsceneRampInterpolation.Linear;
        }

        string name = value.Type == JTokenType.String ? value.GetString() : null;
        foreach (CutsceneRampInterpolation interpolation in Enum.GetValues<CutsceneRampInterpolation>())
        {
            if (GetRampInterpolationName(interpolation) == name)
            {
                return interpolation;
            }
        }

        errors[key] = $"{key} must be \"linear\", \"ease\", \"accelerate\" or \"decelerate\", but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return CutsceneRampInterpolation.Linear;
    }

    private static PlayClipCutsceneActionData LoadPlayClip(JObject node)
    {
        var action = new PlayClipCutsceneActionData();
        action.EntityName = ReadString(node, "entity", action.FormatErrors);
        action.Clip = ReadString(node, "clip", action.FormatErrors);
        action.Loop = ReadBoolean(node, "loop", action.FormatErrors) ?? false;
        action.Hold = ReadBoolean(node, "hold", action.FormatErrors) ?? false;
        action.Speed = ReadNumber(node, "speed", action.FormatErrors) ?? 1f;
        action.FadeSeconds = ReadNumber(node, "fade_seconds", action.FormatErrors) ?? 0f;
        action.StartSeconds = ReadNumber(node, "start_seconds", action.FormatErrors) ?? 0f;
        action.StartSecondsAddParameter = ReadOptionalText(node, "start_seconds_add", action.FormatErrors);
        action.Wait = ReadPlayClipWait(node, action.FormatErrors) ?? PlayClipWait.End;
        return action;
    }

    /// <summary><c>"end"</c> or <c>"none"</c>; anything else is a format error, a missing key reads as absent.</summary>
    private static PlayClipWait? ReadPlayClipWait(JObject node, Dictionary<string, string> errors)
    {
        if (node["wait"] is not { } value)
        {
            return null;
        }

        if (value is { Type: JTokenType.String })
        {
            switch (value.GetString())
            {
                case "end":
                    return PlayClipWait.End;
                case "none":
                    return PlayClipWait.None;
            }
        }

        errors["wait"] = $"wait must be \"end\" or \"none\", but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return null;
    }

    /// <summary>A true or false; anything else is a format error, a missing key reads as absent.</summary>
    private static bool? ReadBoolean(JObject node, string key, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return null;
        }

        if (value is { Type: JTokenType.Boolean })
        {
            return value.GetBoolean();
        }

        errors[key] = $"{key} must be true or false, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return null;
    }

    /// <summary>Any string, empty included; anything else is a format error, a missing key reads as absent.</summary>
    private static string ReadOptionalText(JObject node, string key, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return null;
        }

        if (value is { Type: JTokenType.String })
        {
            return value.GetString();
        }

        errors[key] = $"{key} must be a string, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return null;
    }

    /// <summary>A non-empty string; anything else is a format error, a missing key reads as absent.</summary>
    private static string ReadString(JObject node, string key, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return null;
        }

        if (value is { Type: JTokenType.String } && !string.IsNullOrWhiteSpace(value.GetString()))
        {
            return value.GetString();
        }

        errors[key] = $"{key} must be a non-empty string, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return null;
    }

    /// <summary>A number, integer or decimal.</summary>
    internal static float? ReadNumber(JObject node, string key, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return null;
        }

        if (value is { Type: JTokenType.Integer or JTokenType.Float })
        {
            float number = value.GetSingle();
            if (float.IsFinite(number))
            {
                return number;
            }

            errors[key] = $"{key} must be a finite number, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
            return null;
        }

        errors[key] = $"{key} must be a number, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return null;
    }

    /// <summary>The target text; anything but a string reads as absent, which the validator refuses.</summary>
    private static string ReadTarget(JObject node)
        => node["target"] is { Type: JTokenType.String } value ? value.GetString() : null;

    /// <summary>An integer, not a decimal number. A negative one is kept, the validator refuses it.</summary>
    internal static int? ReadInteger(JObject node, string key, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return null;
        }

        if (TryGetInteger(value, out long integer) && integer is >= int.MinValue and <= int.MaxValue)
        {
            return (int)integer;
        }

        errors[key] = $"{key} must be an integer, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return null;
    }

    /// <summary>The text of an asset id; anything else is a format error, a missing key reads as no asset.</summary>
    private static Guid ReadAssetId(JObject node, string key, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return Guid.Empty;
        }

        if (value.Type == JTokenType.String && Guid.TryParse(value.GetString(), out var id))
        {
            return id;
        }

        errors[key] = $"{key} must be an asset id, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return Guid.Empty;
    }

    /// <summary>An integer from 0 to 255; anything else is a format error, a missing key reads as absent.</summary>
    private static byte? ReadByte(JObject node, string key, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return null;
        }

        if (TryGetInteger(value, out long integer) && integer is >= byte.MinValue and <= byte.MaxValue)
        {
            return (byte)integer;
        }

        errors[key] = $"{key} must be an integer from 0 to 255, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return null;
    }

    /// <summary>An exact name of the enum: a number parses as an enum too.</summary>
    internal static TEnum? ReadEnum<TEnum>(JObject node, string key, Dictionary<string, string> errors)
        where TEnum : struct, Enum
    {
        if (node[key] is not { } value)
        {
            return null;
        }

        if (value.Type == JTokenType.String && Enum.IsDefined(typeof(TEnum), value.GetString()))
        {
            return Enum.Parse<TEnum>(value.GetString());
        }

        errors[key] = $"{key} must be one of {string.Join(", ", Enum.GetNames<TEnum>())}, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return null;
    }

    /// <summary><c>[r, g, b]</c>, opaque, or <c>[r, g, b, a]</c>, each an integer from 0 to 255.</summary>
    internal static Color? ReadColor(JObject node, string key, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return null;
        }

        if (value is JArray { Count: 3 or 4 } channels)
        {
            var color = new byte[] { 0, 0, 0, byte.MaxValue };
            int read = 0;

            while (read < channels.Count && TryGetInteger(channels[read], out long channel) && channel is >= 0L and <= 255L)
            {
                color[read] = channels[read].GetByte();
                read++;
            }

            if (read == channels.Count)
            {
                return new Color(color[0], color[1], color[2], color[3]);
            }
        }

        errors[key] = $"{key} must be [r, g, b] or [r, g, b, a], each an integer from 0 to 255, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return null;
    }

    /// <summary>
    /// <c>{ "x", "y", "z" }</c>, three finite numbers: the object <see cref="SaveVector3"/> writes and
    /// <see cref="JsonHelper.GetVector3"/> reads. A malformed value is reported as a format error, not thrown.
    /// </summary>
    private static Vector3? ReadVector3(JObject node, string key, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return null;
        }

        if (value is JObject components
            && components["x"] is { } x && TryGetFiniteNumber(x, out _)
            && components["y"] is { } y && TryGetFiniteNumber(y, out _)
            && components["z"] is { } z && TryGetFiniteNumber(z, out _))
        {
            return components.GetVector3();
        }

        errors[key] = $"{key} must be {{ \"x\", \"y\", \"z\" }}, three finite numbers, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
        return null;
    }

    private static bool TryGetFiniteNumber(JToken token, out float number)
    {
        number = 0f;
        if (token is not { Type: JTokenType.Integer or JTokenType.Float })
        {
            return false;
        }

        number = token.GetSingle();
        return float.IsFinite(number);
    }

    /// <summary>An integer token, whether it was parsed from text (long) or built in memory (int, byte).</summary>
    private static bool TryGetInteger(JToken token, out long value)
    {
        value = 0;
        if (token is not JValue { Type: JTokenType.Integer } integer)
        {
            return false;
        }

        switch (integer.Value)
        {
            case long longValue:
                value = longValue;
                return true;
            case int intValue:
                value = intValue;
                return true;
            case byte byteValue:
                value = byteValue;
                return true;
            default:
                return false;
        }
    }

    private static JArray SaveColor(Color color)
    {
        return new JArray(color.R, color.G, color.B, color.A);
    }

    private static SequenceCutsceneActionData LoadSequence(JObject node)
    {
        var action = new SequenceCutsceneActionData();
        LoadActions(node, action.Actions);
        return action;
    }

    private static ParallelCutsceneActionData LoadParallel(JObject node)
    {
        var action = new ParallelCutsceneActionData();
        LoadActions(node, action.Actions);
        return action;
    }

    private static RepeatCutsceneActionData LoadRepeat(JObject node)
    {
        var action = new RepeatCutsceneActionData();
        action.Count = ReadInteger(node, "count", action.FormatErrors);
        LoadActions(node, action.Actions);
        return action;
    }

    private static AtCutsceneActionData LoadAt(JObject node)
    {
        var action = new AtCutsceneActionData();
        action.Seconds = ReadNumber(node, "seconds", action.FormatErrors) ?? 0f;
        LoadActions(node, action.Actions);
        return action;
    }

    private static ExitOnInputCutsceneActionData LoadExitOnInput(JObject node)
    {
        var action = new ExitOnInputCutsceneActionData();
        action.Mapping = ReadString(node, "mapping", action.FormatErrors);
        action.NextCutscene = ReadString(node, "next_cutscene", action.FormatErrors);
        ReadStringList(node, "inputs", action.Inputs, action.FormatErrors);
        return action;
    }

    /// <summary>A list of non-empty strings; anything else is a format error, a missing key reads as an empty list.</summary>
    private static void ReadStringList(JObject node, string key, List<string> values, Dictionary<string, string> errors)
    {
        if (node[key] is not { } value)
        {
            return;
        }

        if (value is not JArray array)
        {
            errors[key] = $"{key} must be a list of non-empty strings, but is {value.ToString(Newtonsoft.Json.Formatting.None)}.";
            return;
        }

        for (int index = 0; index < array.Count; index++)
        {
            JToken item = array[index];
            if (item is { Type: JTokenType.String } && !string.IsNullOrWhiteSpace(item.GetString()))
            {
                values.Add(item.GetString());
            }
            else
            {
                errors[key] = $"{key}[{index}] must be a non-empty string, but is {item.ToString(Newtonsoft.Json.Formatting.None)}.";
                return;
            }
        }
    }

    private static void LoadActions(JObject node, List<CutsceneActionData> actions)
    {
        if (node["actions"] is not JArray actionsNode)
        {
            return;
        }

        for (int index = 0; index < actionsNode.Count; index++)
        {
            if (actionsNode[index] is JObject actionNode)
            {
                actions.Add(LoadAction(actionNode));
            }
        }
    }

    private static JObject SaveVector3(Vector3 value)
    {
        return new JObject
        {
            ["x"] = value.X,
            ["y"] = value.Y,
            ["z"] = value.Z,
        };
    }
}