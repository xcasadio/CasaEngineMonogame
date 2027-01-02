using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.ScreenEffects;

namespace CasaEngine.Framework.Cutscenes;

public static class CutsceneValidator
{
    public static CutsceneValidationResult Validate(CutsceneAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        var result = new CutsceneValidationResult();
        if (asset.FramesPerSecondError != null)
        {
            result.AddError(Serialization.CutsceneAssetUpgrader.FramesPerSecondKey, asset.FramesPerSecondError);
        }

        ValidateRoles(asset, result);
        if (asset.RootAction == null)
        {
            result.AddError("root_action", "RootAction is required.");
            return result;
        }

        ValidateAction(asset.RootAction, "root_action", asset.Roles, result);

        var soundNames = new HashSet<string>(StringComparer.Ordinal);
        CollectSoundNames(asset.RootAction, soundNames);
        ValidateSoundNames(asset.RootAction, "root_action", soundNames, null, result);

        // A frame action of a version 1 file that its upgrade could not convert reads as an unknown type (ADR-0392, D6):
        // its own error gives the cause and the conversion the upgrade would have made.
        if (asset.UpgradeReport != null)
        {
            foreach (var issue in asset.UpgradeReport.NotConverted)
            {
                result.AddError(issue.Path, issue.Message);
            }
        }

        return result;
    }

    private static void ValidateAction(CutsceneActionData action, string path, List<string> roles, CutsceneValidationResult result)
    {
        if (action == null)
        {
            result.AddError(path, "Action is required.");
            return;
        }

        ValidateRoleReference(action, path, roles, result);

        switch (action)
        {
            case WaitCutsceneActionData waitAction:
                ReportFormatError("seconds", waitAction.FormatErrors, path, "Wait", result);

                if (waitAction.Seconds < 0f)
                {
                    result.AddError(path, "Wait.seconds must be greater than or equal to zero.");
                }

                ValidateRandomExtraSeconds(waitAction.RandomExtraSeconds, waitAction.FormatErrors, path, "Wait", result);

                break;

            case MoveToCutsceneActionData moveToAction:
                ReportFormatError("entity", moveToAction.FormatErrors, path, "MoveTo", result);
                ReportFormatError("destination", moveToAction.FormatErrors, path, "MoveTo", result);
                ReportFormatError("stopping_distance", moveToAction.FormatErrors, path, "MoveTo", result);
                ReportFormatError("timeout_seconds", moveToAction.FormatErrors, path, "MoveTo", result);

                if (string.IsNullOrWhiteSpace(moveToAction.EntityName))
                {
                    result.AddError(path, "MoveTo.entity is required.");
                }

                if (moveToAction.StoppingDistance < 0f)
                {
                    result.AddError(path, "MoveTo.stopping_distance must be greater than or equal to zero.");
                }

                if (moveToAction.TimeoutSeconds < 0f)
                {
                    result.AddError(path, "MoveTo.timeout_seconds must be greater than or equal to zero.");
                }

                break;

            case NavigateToCutsceneActionData navigateToAction:
                ReportFormatError("entity", navigateToAction.FormatErrors, path, "NavigateTo", result);
                ReportFormatError("destination", navigateToAction.FormatErrors, path, "NavigateTo", result);
                ReportFormatError("stopping_distance", navigateToAction.FormatErrors, path, "NavigateTo", result);
                ReportFormatError("timeout_seconds", navigateToAction.FormatErrors, path, "NavigateTo", result);

                if (string.IsNullOrWhiteSpace(navigateToAction.EntityName))
                {
                    result.AddError(path, "NavigateTo.entity is required.");
                }

                if (navigateToAction.StoppingDistance < 0f)
                {
                    result.AddError(path, "NavigateTo.stopping_distance must be greater than or equal to zero.");
                }

                if (navigateToAction.TimeoutSeconds < 0f)
                {
                    result.AddError(path, "NavigateTo.timeout_seconds must be greater than or equal to zero.");
                }

                break;

            case PlayEffectCutsceneActionData playEffectAction:
                ReportFormatError("effect", playEffectAction.FormatErrors, path, "PlayEffect", result);

                if (playEffectAction.EffectAssetId == Guid.Empty)
                {
                    result.AddError(path, "PlayEffect.effect is required.");
                }

                ReportFormatError("entity", playEffectAction.FormatErrors, path, "PlayEffect", result);
                ReportFormatError("bone", playEffectAction.FormatErrors, path, "PlayEffect", result);
                ReportFormatError("offset", playEffectAction.FormatErrors, path, "PlayEffect", result);
                ReportFormatError("follow", playEffectAction.FormatErrors, path, "PlayEffect", result);
                ReportFormatError("wait", playEffectAction.FormatErrors, path, "PlayEffect", result);

                // The bone is a bone of the entity the effect is placed at.
                if (string.IsNullOrEmpty(playEffectAction.EntityName)
                    && !playEffectAction.FormatErrors.ContainsKey("entity")
                    && !string.IsNullOrEmpty(playEffectAction.Bone))
                {
                    result.AddError(path, "PlayEffect.bone needs an entity.");
                }

                break;

            case PlaySoundCutsceneActionData playSoundAction:
                ReportFormatError("sound_asset_id", playSoundAction.FormatErrors, path, "PlaySound", result);
                ReportFormatError("volume", playSoundAction.FormatErrors, path, "PlaySound", result);
                ReportFormatError("bus_name", playSoundAction.FormatErrors, path, "PlaySound", result);

                if (playSoundAction.SoundAssetId == Guid.Empty)
                {
                    result.AddError(path, "PlaySound.sound_asset_id is required.");
                }

                if (playSoundAction.Volume is < 0f or > 1f)
                {
                    result.AddError(path, "PlaySound.volume must be between zero and one.");
                }

                ReportFormatError("entity", playSoundAction.FormatErrors, path, "PlaySound", result);
                ReportFormatError("bone", playSoundAction.FormatErrors, path, "PlaySound", result);
                ReportFormatError("follow", playSoundAction.FormatErrors, path, "PlaySound", result);
                ReportFormatError("lifetime", playSoundAction.FormatErrors, path, "PlaySound", result);

                // ADR-0317: a bone and a follow are relative to the entity the sound plays at.
                if (string.IsNullOrEmpty(playSoundAction.EntityName) && !playSoundAction.FormatErrors.ContainsKey("entity"))
                {
                    if (!string.IsNullOrEmpty(playSoundAction.Bone))
                    {
                        result.AddError(path, "PlaySound.bone needs an entity.");
                    }

                    if (playSoundAction.Follow)
                    {
                        result.AddError(path, "PlaySound.follow needs an entity.");
                    }
                }

                // ADR-0419: a named sound ends with its play, so it cannot outlive its world.
                ReportFormatError("name", playSoundAction.FormatErrors, path, "PlaySound", result);
                if (!string.IsNullOrEmpty(playSoundAction.Name))
                {
                    if (string.IsNullOrWhiteSpace(playSoundAction.Name))
                    {
                        result.AddError(path, "PlaySound.name must not be blank.");
                    }

                    if (playSoundAction.Lifetime == CutsceneAudioLifetime.Game)
                    {
                        result.AddError(path, $"PlaySound.name '{playSoundAction.Name}' makes the sound end with its play, so its lifetime cannot be {nameof(CutsceneAudioLifetime.Game)}.");
                    }
                }

                break;

            case PlayMusicCutsceneActionData playMusicAction:
                ReportFormatError("sound_asset_id", playMusicAction.FormatErrors, path, "PlayMusic", result);
                ReportFormatError("fade_in_seconds", playMusicAction.FormatErrors, path, "PlayMusic", result);
                ReportFormatError("crossfade", playMusicAction.FormatErrors, path, "PlayMusic", result);

                if (playMusicAction.SoundAssetId == Guid.Empty)
                {
                    result.AddError(path, "PlayMusic.sound_asset_id is required.");
                }

                if (playMusicAction.FadeInSeconds < 0f)
                {
                    result.AddError(path, "PlayMusic.fade_in_seconds must be greater than or equal to zero.");
                }

                ReportFormatError("lifetime", playMusicAction.FormatErrors, path, "PlayMusic", result);

                break;

            case StopMusicCutsceneActionData stopMusicAction:
                ReportFormatError("fade_out_seconds", stopMusicAction.FormatErrors, path, "StopMusic", result);

                if (stopMusicAction.FadeOutSeconds < 0f)
                {
                    result.AddError(path, "StopMusic.fade_out_seconds must be greater than or equal to zero.");
                }

                break;

            case StopSoundCutsceneActionData stopSoundAction:
                if (string.IsNullOrWhiteSpace(stopSoundAction.Name))
                {
                    ReportMissing("name", stopSoundAction.FormatErrors, path, "StopSound", result);
                }

                ReportFormatError("fade_out_seconds", stopSoundAction.FormatErrors, path, "StopSound", result);

                // An endless fade would never give the voice back.
                if (!float.IsFinite(stopSoundAction.FadeOutSeconds) || stopSoundAction.FadeOutSeconds < 0f)
                {
                    result.AddError(path, "StopSound.fade_out_seconds must be a finite number greater than or equal to zero.");
                }

                break;

            case FadeMusicCutsceneActionData fadeMusicAction:
                ReportFormatError("target_volume", fadeMusicAction.FormatErrors, path, "FadeMusic", result);
                ReportFormatError("duration_seconds", fadeMusicAction.FormatErrors, path, "FadeMusic", result);

                if (fadeMusicAction.TargetVolume is < 0f or > 1f)
                {
                    result.AddError(path, "FadeMusic.target_volume must be between zero and one.");
                }

                if (fadeMusicAction.DurationSeconds < 0f)
                {
                    result.AddError(path, "FadeMusic.duration_seconds must be greater than or equal to zero.");
                }

                break;

            case FadeScreenCutsceneActionData fadeScreenAction:
                ReportFormatError("r", fadeScreenAction.FormatErrors, path, "FadeScreen", result);
                ReportFormatError("g", fadeScreenAction.FormatErrors, path, "FadeScreen", result);
                ReportFormatError("b", fadeScreenAction.FormatErrors, path, "FadeScreen", result);
                ReportFormatError("duration_seconds", fadeScreenAction.FormatErrors, path, "FadeScreen", result);
                ReportFormatError("blend_mode", fadeScreenAction.FormatErrors, path, "FadeScreen", result);

                if (fadeScreenAction.DurationSeconds < 0f)
                {
                    result.AddError(path, "FadeScreen.duration_seconds must be greater than or equal to zero.");
                }

                if (fadeScreenAction.IsExplicit)
                {
                    ValidateExplicitFadeScreen(fadeScreenAction, path, result);
                }

                break;

            case OpenScreenCutsceneActionData openScreenAction:
                ValidateTarget(openScreenAction.Target, path, "OpenScreen", result);
                break;

            case PlayVideoCutsceneActionData playVideoAction:
                ValidateTarget(playVideoAction.Target, path, "PlayVideo", result);
                break;

            case ChangeWorldCutsceneActionData changeWorldAction:
                ValidateTarget(changeWorldAction.Target, path, "ChangeWorld", result);
                break;

            case ShowSpriteCutsceneActionData showSpriteAction:
                ValidateRequiredString(showSpriteAction.EntityName, "entity", showSpriteAction.FormatErrors, path, "ShowSprite", result);
                ReportFormatError("sprite", showSpriteAction.FormatErrors, path, "ShowSprite", result);
                ReportFormatError("x", showSpriteAction.FormatErrors, path, "ShowSprite", result);
                ReportFormatError("y", showSpriteAction.FormatErrors, path, "ShowSprite", result);
                ReportFormatError("color", showSpriteAction.FormatErrors, path, "ShowSprite", result);
                ReportFormatError("blend_mode", showSpriteAction.FormatErrors, path, "ShowSprite", result);
                if (showSpriteAction.X.HasValue != showSpriteAction.Y.HasValue
                    && !showSpriteAction.FormatErrors.ContainsKey("x")
                    && !showSpriteAction.FormatErrors.ContainsKey("y"))
                {
                    result.AddError(path, "ShowSprite.x and ShowSprite.y must be given together.");
                }

                break;

            case HideSpriteCutsceneActionData hideSpriteAction:
                ValidateRequiredString(hideSpriteAction.EntityName, "entity", hideSpriteAction.FormatErrors, path, "HideSprite", result);
                break;

            case PlayVideoSpriteCutsceneActionData playVideoSpriteAction:
                ValidateRequiredString(playVideoSpriteAction.EntityName, "entity", playVideoSpriteAction.FormatErrors, path, "PlayVideoSprite", result);
                break;

            case StartVideoSpriteCutsceneActionData startVideoSpriteAction:
                ValidateRequiredString(startVideoSpriteAction.EntityName, "entity", startVideoSpriteAction.FormatErrors, path, "StartVideoSprite", result);
                break;

            case PlayCameraTrackCutsceneActionData playCameraTrackAction:
                ValidateRequiredString(playCameraTrackAction.EntityName, "entity", playCameraTrackAction.FormatErrors, path, "PlayCameraTrack", result);
                ReportFormatError("track", playCameraTrackAction.FormatErrors, path, "PlayCameraTrack", result);
                ReportFormatError("follow", playCameraTrackAction.FormatErrors, path, "PlayCameraTrack", result);
                ReportFormatError("bone", playCameraTrackAction.FormatErrors, path, "PlayCameraTrack", result);

                // ADR-0347: a bone is a bone of the followed entity.
                if (string.IsNullOrEmpty(playCameraTrackAction.FollowName)
                    && !playCameraTrackAction.FormatErrors.ContainsKey("follow")
                    && !string.IsNullOrEmpty(playCameraTrackAction.Bone))
                {
                    result.AddError(path, "PlayCameraTrack.bone needs follow.");
                }

                break;

            case StartCameraTrackCutsceneActionData startCameraTrackAction:
                ValidateRequiredString(startCameraTrackAction.EntityName, "entity", startCameraTrackAction.FormatErrors, path, "StartCameraTrack", result);
                ReportFormatError("track", startCameraTrackAction.FormatErrors, path, "StartCameraTrack", result);
                break;

            case MoveSpriteCutsceneActionData moveSpriteAction:
                ValidateRequiredString(moveSpriteAction.EntityName, "entity", moveSpriteAction.FormatErrors, path, "MoveSprite", result);
                ValidateRequiredNumber(moveSpriteAction.X, "x", moveSpriteAction.FormatErrors, path, "MoveSprite", result);
                ValidateRequiredNumber(moveSpriteAction.Y, "y", moveSpriteAction.FormatErrors, path, "MoveSprite", result);
                ValidateRequiredNumber(moveSpriteAction.Speed, "speed", moveSpriteAction.FormatErrors, path, "MoveSprite", result);
                if (moveSpriteAction.Speed is <= 0f)
                {
                    result.AddError(path, "MoveSprite.speed must be greater than zero.");
                }

                break;

            case TintSpriteCutsceneActionData tintSpriteAction:
                ValidateRequiredString(tintSpriteAction.EntityName, "entity", tintSpriteAction.FormatErrors, path, "TintSprite", result);
                if (tintSpriteAction.Color == null)
                {
                    ReportMissing("color", tintSpriteAction.FormatErrors, path, "TintSprite", result);
                }

                ValidateRequiredNumber(tintSpriteAction.Duration, "duration", tintSpriteAction.FormatErrors, path, "TintSprite", result);
                if (tintSpriteAction.Duration is < 0f)
                {
                    result.AddError(path, "TintSprite.duration must be greater than or equal to zero.");
                }

                break;

            case ScrollLayerCutsceneActionData scrollLayerAction:
                ValidateRequiredString(scrollLayerAction.EntityName, "entity", scrollLayerAction.FormatErrors, path, "ScrollLayer", result);
                if (scrollLayerAction.Speed == null)
                {
                    ReportMissing("speed", scrollLayerAction.FormatErrors, path, "ScrollLayer", result);
                }

                ReportFormatError("duration", scrollLayerAction.FormatErrors, path, "ScrollLayer", result);
                if (scrollLayerAction.Duration < 0f)
                {
                    result.AddError(path, "ScrollLayer.duration must be greater than or equal to zero.");
                }

                break;

            case SequenceCutsceneActionData sequenceAction:
                ValidateActionList(sequenceAction.Actions, path, "Sequence", roles, result);
                break;

            case ParallelCutsceneActionData parallelAction:
                ValidateActionList(parallelAction.Actions, path, "Parallel", roles, result);
                break;

            case RepeatCutsceneActionData repeatAction:
                ValidateRequired(repeatAction.Count, "count", repeatAction.FormatErrors, path, "Repeat", result);
                if (repeatAction.Count is < 0)
                {
                    result.AddError(path, "Repeat.count must be greater than or equal to zero (0 repeats without end).");
                }

                if (repeatAction.Count is 0 && CanLapPickAnInstantBranch(repeatAction))
                {
                    result.AddError(path, "Repeat has no end, and a lap can pass in no time when a RandomChoice picks an instant branch: give each branch, or the lap, something that takes time, such as a Wait.");
                }

                ValidateActionList(repeatAction.Actions, path, "Repeat", roles, result);
                break;

            case RandomChoiceCutsceneActionData randomChoiceAction:
                ValidateRandomChoice(randomChoiceAction, path, roles, result);
                break;

            case AtCutsceneActionData atAction:
                ReportFormatError("seconds", atAction.FormatErrors, path, "At", result);
                if (atAction.Seconds < 0f)
                {
                    result.AddError(path, "At.seconds must be greater than or equal to zero.");
                }

                ValidateRandomExtraSeconds(atAction.RandomExtraSeconds, atAction.FormatErrors, path, "At", result);

                ValidateActionList(atAction.Actions, path, "At", roles, result);
                break;

            case ExitOnInputCutsceneActionData exitOnInputAction:
                ValidateRequiredString(exitOnInputAction.Mapping, "mapping", exitOnInputAction.FormatErrors, path, "ExitOnInput", result);
                ValidateRequiredString(exitOnInputAction.NextCutscene, "next_cutscene", exitOnInputAction.FormatErrors, path, "ExitOnInput", result);
                if (exitOnInputAction.FormatErrors.ContainsKey("inputs"))
                {
                    ReportFormatError("inputs", exitOnInputAction.FormatErrors, path, "ExitOnInput", result);
                }
                else if (exitOnInputAction.Inputs.Count == 0)
                {
                    result.AddError(path, "ExitOnInput.inputs must name at least one input.");
                }

                break;

            case WaitSignalCutsceneActionData waitSignalAction:
                if (waitSignalAction.FormatErrors.ContainsKey("name"))
                {
                    ReportFormatError("name", waitSignalAction.FormatErrors, path, "WaitSignal", result);
                }
                else if (string.IsNullOrWhiteSpace(waitSignalAction.Name))
                {
                    result.AddError(path, "WaitSignal.name is required.");
                }

                ReportFormatError("timeout_seconds", waitSignalAction.FormatErrors, path, "WaitSignal", result);
                if (waitSignalAction.TimeoutSeconds is { } timeoutSeconds && !(timeoutSeconds > 0f))
                {
                    result.AddError(path, $"WaitSignal.timeout_seconds must be greater than zero, but is {timeoutSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}.");
                }

                break;

            case ShowDialogueCutsceneActionData showDialogueAction:
                ValidateShowDialogue(showDialogueAction, path, result);
                break;

            case CloseDialogueCutsceneActionData closeDialogueAction:
                ValidateBox(closeDialogueAction.Box, closeDialogueAction.FormatErrors, path, closeDialogueAction.Type, result);
                break;

            case EventCutsceneActionData eventAction:
                if (eventAction.FormatErrors.ContainsKey("name"))
                {
                    ReportFormatError("name", eventAction.FormatErrors, path, "Event", result);
                }
                else if (string.IsNullOrWhiteSpace(eventAction.Name))
                {
                    result.AddError(path, "Event.name is required.");
                }

                ReportFormatError("payload", eventAction.FormatErrors, path, "Event", result);
                break;

            case PlayClipCutsceneActionData playClipAction:
                ValidateRequiredString(playClipAction.EntityName, "entity", playClipAction.FormatErrors, path, "PlayClip", result);
                ValidateRequiredString(playClipAction.Clip, "clip", playClipAction.FormatErrors, path, "PlayClip", result);
                ReportFormatError("loop", playClipAction.FormatErrors, path, "PlayClip", result);
                ReportFormatError("wait", playClipAction.FormatErrors, path, "PlayClip", result);
                ReportFormatError("hold", playClipAction.FormatErrors, path, "PlayClip", result);
                ReportFormatError("speed", playClipAction.FormatErrors, path, "PlayClip", result);
                ReportFormatError("fade_seconds", playClipAction.FormatErrors, path, "PlayClip", result);
                ReportFormatError("start_seconds", playClipAction.FormatErrors, path, "PlayClip", result);
                ReportFormatError("start_seconds_add", playClipAction.FormatErrors, path, "PlayClip", result);
                if (playClipAction.Loop && playClipAction.Wait == PlayClipWait.End && !playClipAction.FormatErrors.ContainsKey("loop") && !playClipAction.FormatErrors.ContainsKey("wait"))
                {
                    result.AddError(path, "PlayClip.loop with wait \"end\" would never end: use wait \"none\", or loop false.");
                }

                if (!playClipAction.FormatErrors.ContainsKey("speed") && !(playClipAction.Speed > 0f))
                {
                    result.AddError(path, "PlayClip.speed must be greater than zero.");
                }

                if (!playClipAction.FormatErrors.ContainsKey("fade_seconds") && playClipAction.FadeSeconds < 0f)
                {
                    result.AddError(path, "PlayClip.fade_seconds must be greater than or equal to zero.");
                }

                ValidatePlayClipStart(playClipAction, path, result);

                break;

            case FaceEntityCutsceneActionData faceEntityAction:
                ValidateRequiredString(faceEntityAction.EntityName, "entity", faceEntityAction.FormatErrors, path, "FaceEntity", result);
                ValidateRequiredString(faceEntityAction.TowardName, "toward", faceEntityAction.FormatErrors, path, "FaceEntity", result);
                ReportFormatError("seconds", faceEntityAction.FormatErrors, path, "FaceEntity", result);
                ReportFormatError("yaw_offset_degrees", faceEntityAction.FormatErrors, path, "FaceEntity", result);
                if (!faceEntityAction.FormatErrors.ContainsKey("seconds") && faceEntityAction.Seconds < 0f)
                {
                    result.AddError(path, "FaceEntity.seconds must be greater than or equal to zero.");
                }

                break;

            case MoveRelativeCutsceneActionData moveRelativeAction:
                ValidateRequiredString(moveRelativeAction.EntityName, "entity", moveRelativeAction.FormatErrors, path, "MoveRelative", result);
                ValidateRequiredString(moveRelativeAction.TowardName, "toward", moveRelativeAction.FormatErrors, path, "MoveRelative", result);
                ReportFormatError("stop_distance", moveRelativeAction.FormatErrors, path, "MoveRelative", result);
                ReportFormatError("stop_distance_add", moveRelativeAction.FormatErrors, path, "MoveRelative", result);
                ReportFormatError("seconds", moveRelativeAction.FormatErrors, path, "MoveRelative", result);
                ReportFormatError("keep_height", moveRelativeAction.FormatErrors, path, "MoveRelative", result);
                if (!moveRelativeAction.FormatErrors.ContainsKey("stop_distance") && moveRelativeAction.StopDistance < 0f)
                {
                    result.AddError(path, "MoveRelative.stop_distance must be greater than or equal to zero.");
                }

                if (!moveRelativeAction.FormatErrors.ContainsKey("seconds") && moveRelativeAction.Seconds < 0f)
                {
                    result.AddError(path, "MoveRelative.seconds must be greater than or equal to zero.");
                }

                if (!moveRelativeAction.FormatErrors.ContainsKey("stop_distance_add")
                    && !string.IsNullOrEmpty(moveRelativeAction.StopDistanceAddParameter)
                    && !CutscenePlayParameters.IsValidName(moveRelativeAction.StopDistanceAddParameter))
                {
                    result.AddError(path, $"MoveRelative.stop_distance_add '{moveRelativeAction.StopDistanceAddParameter}' is not a parameter name: use ASCII letters, digits, '-' and '_'.");
                }

                break;

            case MoveByCutsceneActionData moveByAction:
                ValidateRequiredString(moveByAction.EntityName, "entity", moveByAction.FormatErrors, path, "MoveBy", result);
                ReportFormatError("offset", moveByAction.FormatErrors, path, "MoveBy", result);
                ReportFormatError("seconds", moveByAction.FormatErrors, path, "MoveBy", result);
                ReportFormatError("turn_degrees", moveByAction.FormatErrors, path, "MoveBy", result);
                if (!moveByAction.FormatErrors.ContainsKey("seconds") && moveByAction.Seconds < 0f)
                {
                    result.AddError(path, "MoveBy.seconds must be greater than or equal to zero.");
                }

                break;

            case FollowPathCutsceneActionData followPathAction:
                ValidateFollowPath(followPathAction, path, result);
                break;

            case CameraShotCutsceneActionData cameraShotAction:
                ValidateRequiredString(cameraShotAction.EntityName, "entity", cameraShotAction.FormatErrors, path, "CameraShot", result);
                ReportFormatError("wait", cameraShotAction.FormatErrors, path, "CameraShot", result);
                ReportFormatError("eye", cameraShotAction.FormatErrors, path, "CameraShot", result);
                ReportFormatError("focus", cameraShotAction.FormatErrors, path, "CameraShot", result);
                if (cameraShotAction.Eye == null && cameraShotAction.Focus == null)
                {
                    result.AddError(path, "CameraShot needs an eye, a focus, or both.");
                }

                ValidateCameraShotPoint(cameraShotAction.Eye, "eye", cameraShotAction.FormatErrors, path, roles, result);
                ValidateCameraShotPoint(cameraShotAction.Focus, "focus", cameraShotAction.FormatErrors, path, roles, result);
                break;

            case FadeEntityCutsceneActionData fadeEntityAction:
                ValidateRequiredString(fadeEntityAction.EntityName, "entity", fadeEntityAction.FormatErrors, path, "FadeEntity", result);
                ValidateRequiredNumber(fadeEntityAction.Opacity, "opacity", fadeEntityAction.FormatErrors, path, "FadeEntity", result);
                ReportFormatError("seconds", fadeEntityAction.FormatErrors, path, "FadeEntity", result);
                ReportFormatError("blend", fadeEntityAction.FormatErrors, path, "FadeEntity", result);
                ReportFormatError("layering", fadeEntityAction.FormatErrors, path, "FadeEntity", result);
                if (fadeEntityAction.Opacity is < 0f or > 1f)
                {
                    result.AddError(path, "FadeEntity.opacity must be between zero and one.");
                }

                if (!fadeEntityAction.FormatErrors.ContainsKey("seconds") && fadeEntityAction.Seconds < 0f)
                {
                    result.AddError(path, "FadeEntity.seconds must be greater than or equal to zero.");
                }

                break;

            case SetParticleParameterCutsceneActionData particleAction:
                ValidateRequiredString(particleAction.EntityName, "entity", particleAction.FormatErrors, path, "SetParticleParameter", result);
                ValidateRequiredString(particleAction.Parameter, "parameter", particleAction.FormatErrors, path, "SetParticleParameter", result);
                ValidateRequiredNumber(particleAction.Value, "value", particleAction.FormatErrors, path, "SetParticleParameter", result);
                ReportFormatError("duration", particleAction.FormatErrors, path, "SetParticleParameter", result);
                ReportFormatError("wait", particleAction.FormatErrors, path, "SetParticleParameter", result);
                if (particleAction.Parameter != null && !CutscenePlayParameters.IsValidName(particleAction.Parameter))
                {
                    result.AddError(path, $"SetParticleParameter.parameter '{particleAction.Parameter}' is not a parameter name: use ASCII letters, digits, '-' and '_'.");
                }

                if (!particleAction.FormatErrors.ContainsKey("duration") && particleAction.Duration < 0f)
                {
                    result.AddError(path, "SetParticleParameter.duration must be greater than or equal to zero.");
                }

                break;

            case CameraShakeCutsceneActionData cameraShakeAction:
                ValidateCameraShake(cameraShakeAction, path, result);
                break;

            case TintGroupCutsceneActionData tintGroupAction:
                ValidateTintGroup(tintGroupAction, path, result);
                break;

            case AnimateTransformCutsceneActionData animateTransformAction:
                ValidateAnimateTransform(animateTransformAction, path, result);
                break;

            case SetVisibleCutsceneActionData setVisibleAction:
                ValidateSetVisible(setVisibleAction, path, result);
                break;

            case SetTextureFlipbookCutsceneActionData setTextureFlipbookAction:
                ValidateSetTextureFlipbook(setTextureFlipbookAction, path, result);
                break;

            case RestoreTransformCutsceneActionData restoreTransformAction:
                ValidateRequiredString(restoreTransformAction.EntityName, "entity", restoreTransformAction.FormatErrors, path, "RestoreTransform", result);
                ReportFormatError("position", restoreTransformAction.FormatErrors, path, "RestoreTransform", result);
                ReportFormatError("rotation", restoreTransformAction.FormatErrors, path, "RestoreTransform", result);
                ReportFormatError("seconds", restoreTransformAction.FormatErrors, path, "RestoreTransform", result);
                if (restoreTransformAction.EntityName != null && !CutsceneRoles.IsRoleReference(restoreTransformAction.EntityName))
                {
                    result.AddError(path, $"RestoreTransform.entity '{restoreTransformAction.EntityName}' is not a role: the pose it returns to is recorded by the play for the roles it binds, so use '$' followed by a role name.");
                }

                if (!restoreTransformAction.FormatErrors.ContainsKey("position")
                    && !restoreTransformAction.FormatErrors.ContainsKey("rotation")
                    && !restoreTransformAction.Position
                    && !restoreTransformAction.Rotation)
                {
                    result.AddError(path, "RestoreTransform.position and RestoreTransform.rotation are both false: the action would restore nothing.");
                }

                if (!restoreTransformAction.FormatErrors.ContainsKey("seconds") && restoreTransformAction.Seconds < 0f)
                {
                    result.AddError(path, "RestoreTransform.seconds must be greater than or equal to zero.");
                }

                break;

            case UnknownCutsceneActionData unknownAction:
                result.AddError(path, RemovedFrameActionMessage(unknownAction.UnknownType) ?? $"Unknown cutscene action type: {unknownAction.UnknownType}.");
                break;

            default:
                result.AddError(path, $"Unsupported cutscene action data type: {action.GetType().FullName}.");
                break;
        }
    }

    private static void ValidateRoles(CutsceneAsset asset, CutsceneValidationResult result)
    {
        if (asset.RolesFormatError != null)
        {
            result.AddError("roles", asset.RolesFormatError);
        }

        for (int index = 0; index < asset.Roles.Count; index++)
        {
            string role = asset.Roles[index];
            string path = $"roles[{index}]";
            if (string.IsNullOrEmpty(role))
            {
                result.AddError(path, "A role name must not be empty.");
            }
            else if (!CutsceneRoles.IsValidName(role))
            {
                result.AddError(path, $"Role name '{role}' is not an identifier: use ASCII letters, digits, '-' and '_'.");
            }

            for (int earlier = 0; earlier < index; earlier++)
            {
                if (string.Equals(asset.Roles[earlier], role, StringComparison.Ordinal))
                {
                    result.AddError(path, $"Role '{role}' is declared more than once.");
                    break;
                }
            }
        }
    }

    /// <summary>A <c>$name</c> in an entity field (<c>entity</c>, and <c>toward</c> or <c>follow</c> of the actions that have one) must be a role the asset declares.</summary>
    private static void ValidateRoleReference(CutsceneActionData action, string path, List<string> roles, CutsceneValidationResult result)
    {
        ValidateRoleReference(action, CutsceneRoles.GetEntityReference(action), "entity", path, roles, result);
        ValidateRoleReference(action, CutsceneRoles.GetTowardReference(action), "toward", path, roles, result);
        ValidateRoleReference(action, CutsceneRoles.GetFollowReference(action), "follow", path, roles, result);
    }

    private static void ValidateRoleReference(CutsceneActionData action, string reference, string field, string path, List<string> roles, CutsceneValidationResult result)
    {
        if (!CutsceneRoles.IsRoleReference(reference))
        {
            return;
        }

        string roleName = CutsceneRoles.GetRoleName(reference);
        for (int index = 0; index < roles.Count; index++)
        {
            if (string.Equals(roles[index], roleName, StringComparison.Ordinal))
            {
                return;
            }
        }

        result.AddError(path, $"{action.Type}.{field} '{reference}' is not a declared role of the cutscene.");
    }

    /// <summary>
    /// One point of a CameraShot (ADR-0355): exactly one source, a bone only with a target, valid role references and parameter
    /// names, and a transition whose numbers fit its curve. The format errors of the point are the entries of
    /// <paramref name="actionErrors"/> under <c>name.</c>: the editor clears them there, one key at a time.
    /// </summary>
    private static void ValidateCameraShotPoint(CameraShotPointData point, string name, Dictionary<string, string> actionErrors, string path, List<string> roles, CutsceneValidationResult result)
    {
        if (point == null)
        {
            return;
        }

        const string actionName = "CameraShot";
        string errorPrefix = name + ".";
        foreach (KeyValuePair<string, string> error in actionErrors)
        {
            if (error.Key.StartsWith(errorPrefix, StringComparison.Ordinal))
            {
                result.AddError(path, $"{actionName}.{error.Value}");
            }
        }

        bool Has(string key) => actionErrors.ContainsKey(errorPrefix + key);

        bool sourceKnown = Has("position") || Has("target") || Has("targets") || Has("relative_to");
        bool relative = point.RelativeTo != CameraShotRelativePoint.None;
        int sources = (point.Position.HasValue ? 1 : 0) + (point.Target != null ? 1 : 0) + (point.Targets.Count > 0 ? 1 : 0) + (relative ? 1 : 0);
        if (sources > 1 || (sources == 0 && !sourceKnown))
        {
            result.AddError(path, relative
                ? $"{actionName}.{name} needs exactly one of position, target, targets and relative_to."
                : $"{actionName}.{name} needs exactly one of position, target and targets.");
        }

        // ADR-0387 O2: only the eye may be anchored on the other point, so the two points never read each other.
        if (relative && name == "focus")
        {
            result.AddError(path, $"{actionName}.focus.relative_to is refused: only the eye may be relative to the focus.");
        }

        if (!point.AnchorHeight && point.Position.HasValue)
        {
            result.AddError(path, $"{actionName}.{name}.anchor_height false needs an anchor that reads an entity or the other point, not a position.");
        }

        if (!Has("orbit.seconds") && !(point.Orbit.Seconds >= 0f))
        {
            result.AddError(path, $"{actionName}.{name}.orbit.seconds must be greater than or equal to zero.");
        }

        if (point.Bone != null && point.Target == null && !Has("target"))
        {
            result.AddError(path, $"{actionName}.{name}.bone needs target.");
        }

        ValidateCameraShotRole(point.Target, $"{name}.target", path, roles, result);
        for (int index = 0; index < point.Targets.Count; index++)
        {
            ValidateCameraShotRole(point.Targets[index], $"{name}.targets[{index}]", path, roles, result);
        }

        ValidateCameraShotParameterList(point.OffsetScaleParameters, $"{name}.offset_scale", Has("offset_scale"), path, result);
        ValidateCameraShotParameterList(point.OffsetAddParameters, $"{name}.offset_add", Has("offset_add"), path, result);
        if (point.OffsetTurnParameter != null && !CutscenePlayParameters.IsValidName(point.OffsetTurnParameter))
        {
            result.AddError(path, $"{actionName}.{name}.offset_turn_degrees '{point.OffsetTurnParameter}' is not a parameter name: use ASCII letters, digits, '-' and '_'.");
        }

        CameraShotTransitionData transition = point.Transition;
        if (!Has("blend.seconds") && !(transition.Seconds >= 0f))
        {
            result.AddError(path, $"{actionName}.{name}.blend.seconds must be greater than or equal to zero.");
        }

        if (!Has("blend.tolerance") && !(transition.Tolerance >= 0f))
        {
            result.AddError(path, $"{actionName}.{name}.blend.tolerance must be greater than or equal to zero.");
        }

        if (transition.Curve == CameraShotCurve.Damp
            && !Has("blend.half_life_seconds")
            && !(transition.HalfLifeSeconds > 0f))
        {
            result.AddError(path, $"{actionName}.{name}.blend.half_life_seconds must be greater than zero for the damp curve.");
        }
    }

    private static void ValidateCameraShotRole(string reference, string field, string path, List<string> roles, CutsceneValidationResult result)
    {
        if (!CutsceneRoles.IsRoleReference(reference))
        {
            return;
        }

        string roleName = CutsceneRoles.GetRoleName(reference);
        for (int index = 0; index < roles.Count; index++)
        {
            if (string.Equals(roles[index], roleName, StringComparison.Ordinal))
            {
                return;
            }
        }

        result.AddError(path, $"CameraShot.{field} '{reference}' is not a declared role of the cutscene.");
    }

    private static void ValidateCameraShotParameterList(List<string> names, string field, bool hasFormatError, string path, CutsceneValidationResult result)
    {
        if (hasFormatError || names.Count == 0)
        {
            return;
        }

        if (names.Count != 3)
        {
            result.AddError(path, $"CameraShot.{field} must list three parameter names (x, y, z), but lists {names.Count}.");
            return;
        }

        for (int index = 0; index < names.Count; index++)
        {
            if (!CutscenePlayParameters.IsValidName(names[index]))
            {
                result.AddError(path, $"CameraShot.{field}[{index}] '{names[index]}' is not a parameter name: use ASCII letters, digits, '-' and '_'.");
            }
        }
    }

    /// <summary>
    /// The error of a frame action, removed with the durations in frames (ADR-0392): its replacement in seconds, which the
    /// load of a version 1 file writes; null for any other type.
    /// </summary>
    private static string RemovedFrameActionMessage(string type) => type switch
    {
        "WaitFrames" => "WaitFrames was removed (ADR-0392): durations are in seconds. Use a Wait with seconds = frames / rate; a version 1 file is upgraded to it on load.",
        "FadeScreenFrames" => "FadeScreenFrames was removed (ADR-0392): durations are in seconds. Use the explicit FadeScreen with the same keys and duration_seconds = frames / rate; a version 1 file is upgraded to it on load.",
        _ => null,
    };

    private static void ValidateTarget(string target, string path, string actionName, CutsceneValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(target))
        {
            result.AddError(path, $"{actionName}.target is required and must not be empty.");
        }
    }

    private static void ValidateRequired<T>(T? value, string key, Dictionary<string, string> formatErrors, string path, string actionName, CutsceneValidationResult result)
        where T : struct
    {
        if (value == null)
        {
            ReportMissing(key, formatErrors, path, actionName, result);
        }
    }

    /// <summary>
    /// FollowPath: an entity, at least one point, each with a finite time that is not negative and greater than the one before
    /// it and a well-formed position, an optional event checked like an Event action, a duration at least the time of the last
    /// point, and a known orientation. The messages of a point are reported on the path of that point.
    /// </summary>
    private static void ValidateFollowPath(FollowPathCutsceneActionData action, string path, CutsceneValidationResult result)
    {
        const string actionName = "FollowPath";
        ValidateRequiredString(action.EntityName, "entity", action.FormatErrors, path, actionName, result);
        ReportFormatError("seconds", action.FormatErrors, path, actionName, result);
        ReportFormatError("orient", action.FormatErrors, path, actionName, result);
        ReportFormatError("yaw_offset_degrees", action.FormatErrors, path, actionName, result);
        ReportFormatError("shape", action.FormatErrors, path, actionName, result);
        ReportFormatError("ease", action.FormatErrors, path, actionName, result);
        ReportFormatError("turn_seconds", action.FormatErrors, path, actionName, result);
        if (!float.IsFinite(action.TurnSeconds) || action.TurnSeconds < 0f)
        {
            result.AddError(path, $"FollowPath.turn_seconds must be a finite number greater than or equal to zero, but is {action.TurnSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}.");
        }

        if (action.FormatErrors.ContainsKey("points"))
        {
            ReportFormatError("points", action.FormatErrors, path, actionName, result);
        }
        else if (action.Points.Count == 0)
        {
            result.AddError(path, "FollowPath.points must hold at least one point.");
        }

        float? previousTime = null;
        for (int index = 0; index < action.Points.Count; index++)
        {
            FollowPathPoint point = action.Points[index];
            string pointPath = $"{path}.points[{index}]";
            string pointName = $"{actionName}.points[{index}]";
            if (point == null)
            {
                result.AddError(pointPath, $"{pointName} is required.");
                previousTime = null;
                continue;
            }

            ValidateRequired(point.Time, "time", point.FormatErrors, pointPath, pointName, result);
            ValidateRequired(point.Position, "position", point.FormatErrors, pointPath, pointName, result);
            ReportFormatError("event", point.FormatErrors, pointPath, pointName, result);
            if (point.Position is { } position && !(float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z)))
            {
                result.AddError(pointPath, $"{pointName}.position must be three finite numbers.");
            }

            if (point.Time is { } time)
            {
                if (!float.IsFinite(time) || time < 0f)
                {
                    result.AddError(pointPath, $"{pointName}.time must be a finite number greater than or equal to zero, but is {time.ToString(System.Globalization.CultureInfo.InvariantCulture)}.");
                }
                else if (previousTime is { } before && !(time > before))
                {
                    result.AddError(pointPath, $"{pointName}.time ({time.ToString(System.Globalization.CultureInfo.InvariantCulture)}) must be greater than the time of the point before it ({before.ToString(System.Globalization.CultureInfo.InvariantCulture)}): the times of the points must increase strictly.");
                }

                previousTime = float.IsFinite(time) && time >= 0f ? time : null;
            }
            else
            {
                previousTime = null;
            }

            if (point.Event != null)
            {
                string eventName = $"{pointName}.event";
                if (point.Event.FormatErrors.ContainsKey("name"))
                {
                    ReportFormatError("name", point.Event.FormatErrors, pointPath, eventName, result);
                }
                else if (string.IsNullOrWhiteSpace(point.Event.Name))
                {
                    result.AddError(pointPath, $"{eventName}.name is required.");
                }

                ReportFormatError("payload", point.Event.FormatErrors, pointPath, eventName, result);
            }
        }

        if (action.Seconds is { } seconds)
        {
            if (!float.IsFinite(seconds) || seconds < 0f)
            {
                result.AddError(path, $"FollowPath.seconds must be a finite number greater than or equal to zero, but is {seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}.");
            }
            else if (action.Points.Count > 0
                && action.Points[action.Points.Count - 1]?.Time is { } lastTime
                && float.IsFinite(lastTime)
                && seconds < lastTime)
            {
                result.AddError(path, $"FollowPath.seconds ({seconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}) must be at least the time of the last point ({lastTime.ToString(System.Globalization.CultureInfo.InvariantCulture)}).");
            }
        }

        if (action.YawOffsetDegrees is { } yawOffsetDegrees && !float.IsFinite(yawOffsetDegrees))
        {
            result.AddError(path, "FollowPath.yaw_offset_degrees must be a finite number.");
        }

        if (action.Orient is { } orient && !Enum.IsDefined(orient))
        {
            result.AddError(path, $"FollowPath.orient must be one of {string.Join(", ", Enum.GetNames<FollowPathOrientation>())}, but is {(int)orient}.");
        }
    }

    private static void ValidateRequiredString(string value, string key, Dictionary<string, string> formatErrors, string path, string actionName, CutsceneValidationResult result)
    {
        if (value == null)
        {
            ReportMissing(key, formatErrors, path, actionName, result);
        }
    }

    private static void ValidateRequiredNumber(float? value, string key, Dictionary<string, string> formatErrors, string path, string actionName, CutsceneValidationResult result)
    {
        if (value == null)
        {
            ReportMissing(key, formatErrors, path, actionName, result);
        }
    }

    private static readonly string[] ShowDialogueKeys =
    [
        "text", "dialogue", "line", "x", "y", "width", "height", "accepts_input", "blocks_player", "characters_per_second",
    ];

    /// <summary>
    /// ShowDialogue (ADR-0569): a box, one line given in one way with a valid markup, a whole place or none, and a speed that is not
    /// negative. Whether the line exists in the dialogue asset is not known here: the play and the editor check it
    /// (<see cref="CutsceneDialogueLines"/>).
    /// </summary>
    private static void ValidateShowDialogue(ShowDialogueCutsceneActionData action, string path, CutsceneValidationResult result)
    {
        const string actionName = "ShowDialogue";
        Dictionary<string, string> formatErrors = action.FormatErrors;
        ValidateBox(action.Box, formatErrors, path, actionName, result);
        foreach (string key in ShowDialogueKeys)
        {
            ReportFormatError(key, formatErrors, path, actionName, result);
        }

        bool hasText = !string.IsNullOrWhiteSpace(action.Text);
        bool hasDialogue = !string.IsNullOrWhiteSpace(action.Dialogue);
        bool hasLine = !string.IsNullOrWhiteSpace(action.Line);
        if (hasText && (hasDialogue || hasLine))
        {
            result.AddError(path, "ShowDialogue has a line given twice: give text, or dialogue and line, not both.");
        }
        else if (hasText)
        {
            if (!CutsceneDialogueLines.TryParse(action.Text, out _, out string failure))
            {
                result.AddError(path, $"ShowDialogue: {failure}");
            }
        }
        else if (!formatErrors.ContainsKey("text") && !formatErrors.ContainsKey("dialogue") && !formatErrors.ContainsKey("line"))
        {
            if (!hasDialogue && !hasLine)
            {
                result.AddError(path, "ShowDialogue has no line: give text, or dialogue and line.");
            }
            else if (!hasDialogue || !hasLine)
            {
                result.AddError(path, $"ShowDialogue needs dialogue and line together: {(hasDialogue ? "line" : "dialogue")} is missing.");
            }
        }

        if (action.Width is { } width && width <= 0)
        {
            result.AddError(path, $"ShowDialogue.width must be greater than zero, but is {width.ToString(System.Globalization.CultureInfo.InvariantCulture)}.");
        }

        if (action.Height is { } height && height <= 0)
        {
            result.AddError(path, $"ShowDialogue.height must be greater than zero, but is {height.ToString(System.Globalization.CultureInfo.InvariantCulture)}.");
        }

        int placeFields = (action.X != null ? 1 : 0) + (action.Y != null ? 1 : 0) + (action.Width != null ? 1 : 0) + (action.Height != null ? 1 : 0);
        if (placeFields is not 0 and not 4
            && !formatErrors.ContainsKey("x") && !formatErrors.ContainsKey("y") && !formatErrors.ContainsKey("width") && !formatErrors.ContainsKey("height"))
        {
            result.AddError(path, "ShowDialogue needs x, y, width and height together, or none of them for the default place.");
        }

        if (action.CharactersPerSecond is { } speed && (!(speed >= 0f) || !float.IsFinite(speed)))
        {
            result.AddError(path, "ShowDialogue.characters_per_second must be a finite number greater than or equal to zero.");
        }
    }

    private static void ValidateBox(string box, Dictionary<string, string> formatErrors, string path, string actionName, CutsceneValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(box))
        {
            ReportMissing("box", formatErrors, path, actionName, result);
        }
    }

    private static readonly string[] CameraShakeKeys =
    [
        "seconds", "position_amplitude", "rotation_amplitude_degrees", "frequency", "waveform", "seed", "fade_in_seconds",
        "half_life_seconds", "fade_out_seconds", "wait",
    ];

    /// <summary>CameraShake (ADR-0417 D3): a camera, then every rule of the shake its values break.</summary>
    private static void ValidateCameraShake(CameraShakeCutsceneActionData action, string path, CutsceneValidationResult result)
    {
        const string actionName = "CameraShake";
        ValidateRequiredString(action.EntityName, "entity", action.FormatErrors, path, actionName, result);
        bool isWellFormed = true;
        foreach (string key in CameraShakeKeys)
        {
            isWellFormed &= !action.FormatErrors.ContainsKey(key);
            ReportFormatError(key, action.FormatErrors, path, actionName, result);
        }

        // A malformed value reads as its default: the rules would speak of a value the file does not hold.
        if (isWellFormed)
        {
            foreach (string error in action.ToSettings().GetErrors())
            {
                result.AddError(path, $"{actionName}.{error}");
            }
        }
    }

    /// <summary>
    /// SetVisible (ADR-0346, ADR-0463 D6): an entity or a render group, not both, and what it becomes. An empty target, as the
    /// editor leaves a cleared field, is an absent one.
    /// </summary>
    private static void ValidateSetVisible(SetVisibleCutsceneActionData action, string path, CutsceneValidationResult result)
    {
        const string actionName = "SetVisible";
        bool hasEntity = !string.IsNullOrEmpty(action.EntityName);
        bool hasGroup = !string.IsNullOrEmpty(action.Group);
        ReportFormatError("group", action.FormatErrors, path, actionName, result);
        if (!hasGroup && !action.FormatErrors.ContainsKey("group"))
        {
            ValidateRequiredString(hasEntity ? action.EntityName : null, "entity", action.FormatErrors, path, actionName, result);
        }
        else
        {
            ReportFormatError("entity", action.FormatErrors, path, actionName, result);
        }

        if (hasGroup && hasEntity)
        {
            result.AddError(path, "SetVisible names an entity or a group, not both.");
        }

        if (hasGroup && string.IsNullOrWhiteSpace(action.Group))
        {
            result.AddError(path, "SetVisible.group must name a render group.");
        }

        ValidateRequired(action.Visible, "visible", action.FormatErrors, path, actionName, result);
    }

    /// <summary>SetTextureFlipbook (ADR-0648): an entity, a texture, and an image or <c>play</c>, not both.</summary>
    private static void ValidateSetTextureFlipbook(SetTextureFlipbookCutsceneActionData action, string path, CutsceneValidationResult result)
    {
        const string actionName = "SetTextureFlipbook";
        ValidateRequiredString(action.EntityName, "entity", action.FormatErrors, path, actionName, result);
        ValidateRequiredString(action.Texture, "texture", action.FormatErrors, path, actionName, result);
        ReportFormatError("image", action.FormatErrors, path, actionName, result);
        ReportFormatError("play", action.FormatErrors, path, actionName, result);
        if (action.FormatErrors.ContainsKey("image") || action.FormatErrors.ContainsKey("play"))
        {
            return;
        }

        bool hasImage = !string.IsNullOrEmpty(action.Image);
        if (hasImage == action.Play)
        {
            result.AddError(path, hasImage
                ? "SetTextureFlipbook names an image or plays, not both."
                : "SetTextureFlipbook needs an image, or play true.");
        }
    }

    /// <summary>TintGroup (ADR-0436 D7): a group, a colour or an amount at least, each in its range.</summary>
    private static void ValidateTintGroup(TintGroupCutsceneActionData action, string path, CutsceneValidationResult result)
    {
        const string actionName = "TintGroup";
        ValidateRequiredString(action.Group, "group", action.FormatErrors, path, actionName, result);
        ReportFormatError("color", action.FormatErrors, path, actionName, result);
        ReportFormatError("amount", action.FormatErrors, path, actionName, result);
        ReportFormatError("seconds", action.FormatErrors, path, actionName, result);
        ReportFormatError("interpolation", action.FormatErrors, path, actionName, result);
        if (action.Group != null && string.IsNullOrWhiteSpace(action.Group))
        {
            result.AddError(path, "TintGroup.group must name a render group.");
        }

        if (action.Color == null && action.Amount == null
            && !action.FormatErrors.ContainsKey("color") && !action.FormatErrors.ContainsKey("amount"))
        {
            result.AddError(path, "TintGroup needs a color, an amount, or both.");
        }

        if (action.Color is { } color && !(color.X >= 0f && color.Y >= 0f && color.Z >= 0f))
        {
            result.AddError(path, "TintGroup.color must be three numbers greater than or equal to zero (above one is allowed).");
        }

        if (action.Amount is { } amount && !(amount >= 0f && amount <= 1f))
        {
            result.AddError(path, "TintGroup.amount must be between zero and one.");
        }

        if (!action.FormatErrors.ContainsKey("seconds") && action.Seconds < 0f)
        {
            result.AddError(path, "TintGroup.seconds must be greater than or equal to zero.");
        }
    }

    /// <summary>AnimateTransform (ADR-0437): one track at least among position, rotation and scale, each well formed, and a scale above zero.</summary>
    private static void ValidateAnimateTransform(AnimateTransformCutsceneActionData action, string path, CutsceneValidationResult result)
    {
        const string actionName = "AnimateTransform";
        ValidateRequiredString(action.EntityName, "entity", action.FormatErrors, path, actionName, result);
        bool hasTrackError = false;
        foreach ((string key, string message) in action.FormatErrors)
        {
            if (key != "entity")
            {
                hasTrackError |= key.StartsWith("tracks", StringComparison.Ordinal);
                result.AddError(path, $"{actionName}.{message}");
            }
        }

        if (action.Tracks.Count == 0 && !hasTrackError)
        {
            result.AddError(path, "AnimateTransform.tracks needs a position, a rotation or a scale track.");
        }

        for (int index = 0; index < action.Tracks.Count; index++)
        {
            VisualEffectPropertyTrack entry = action.Tracks[index];
            string name = $"{actionName}.tracks.{VisualEffectProperties.GetName(entry.Property)}";
            if (!AnimateTransformCutsceneActionData.Properties.Contains(entry.Property))
            {
                result.AddError(path, $"{name} is not a property of a transform: use position, rotation or scale.");
                continue;
            }

            if (!ReferenceEquals(action.FindTrack(entry.Property), entry.Track))
            {
                result.AddError(path, $"{name} is given twice.");
                continue;
            }

            ValidateTransformTrack(entry.Property, entry.Track, name, hasTrackError, path, result);
        }
    }

    private static void ValidateTransformTrack(VisualEffectProperty property, EffectTrack track, string name, bool hasFormatError, string path, CutsceneValidationResult result)
    {
        bool isScale = property == VisualEffectProperty.Scale;
        if (track.Kind != EffectTrackKind.Vector3 && !(isScale && track.Kind == EffectTrackKind.Number))
        {
            result.AddError(path, $"{name} must hold vectors{(isScale ? " or numbers" : string.Empty)}, but holds {track.Kind} values.");
            return;
        }

        // A key the loader could not read is reported by the loader.
        if (track.KeyCount == 0 && !hasFormatError)
        {
            result.AddError(path, $"{name} has no key.");
        }

        for (int index = 0; index < track.KeyCount; index++)
        {
            EffectTrackKey key = track.Keys[index];
            if (key.Time < 0d)
            {
                result.AddError(path, $"{name}.keys[{index}].t must be greater than or equal to zero, but is {key.Time}.");
            }

            if (isScale && !(key.Value.X > 0f && (track.Kind == EffectTrackKind.Number || (key.Value.Y > 0f && key.Value.Z > 0f))))
            {
                result.AddError(path, $"{name}.keys[{index}].v must be above zero: an entity without size has no inverse transform. Use SetVisible or FadeEntity to make it disappear.");
            }
        }

        if (track.ScaleByParameter != null && !CutscenePlayParameters.IsValidName(track.ScaleByParameter))
        {
            result.AddError(path, $"{name}.scale_by '{track.ScaleByParameter}' is not a parameter name: use ASCII letters, digits, '-' and '_'.");
        }

        if (track.Min is { } min && !float.IsFinite(min))
        {
            result.AddError(path, $"{name}.min must be a finite number.");
        }

        if (track.Max is { } max && !(float.IsFinite(max) && (!isScale || max > 0f)))
        {
            result.AddError(path, isScale ? $"{name}.max must be a finite number above zero." : $"{name}.max must be a finite number.");
        }

        if (track.Min > track.Max)
        {
            result.AddError(path, $"{name}.min ({track.Min}) is greater than its max ({track.Max}).");
        }
    }

    /// <summary>
    /// The explicit form of FadeScreen (ADR-0340): <c>from</c> and <c>to</c> required, no <c>r</c>, <c>g</c> or <c>b</c>,
    /// a well-formed layer, and the wipe rules.
    /// </summary>
    private static void ValidateExplicitFadeScreen(FadeScreenCutsceneActionData action, string path, CutsceneValidationResult result)
    {
        const string actionName = "FadeScreen";
        ValidateRequired(action.From, "from", action.FormatErrors, path, actionName, result);
        ValidateRequired(action.To, "to", action.FormatErrors, path, actionName, result);
        ReportFormatError("layer", action.FormatErrors, path, actionName, result);
        ReportFormatError("sort_order", action.FormatErrors, path, actionName, result);
        if (action.HasColourChannels)
        {
            result.AddError(path, $"{actionName}.r, g and b belong to the colour-only form: with from, to, layer, sort_order or a wipe, give the target colour in to.");
        }

        ValidateWipe(action.WipeEdge, action.WipeFrom, action.WipeTo, action.FormatErrors, path, actionName, result);
        ValidateMask(action, path, result);
    }

    /// <summary>
    /// The mask keys of FadeScreen (ADR-0343): <c>mask_from</c> and <c>mask_to</c> required with a <c>mask</c>, every value
    /// from 0 to 1, no mask key without a mask, and no mask together with a wipe.
    /// </summary>
    private static void ValidateMask(FadeScreenCutsceneActionData action, string path, CutsceneValidationResult result)
    {
        const string actionName = "FadeScreen";
        ReportFormatError("mask", action.FormatErrors, path, actionName, result);
        ReportFormatError("mask_from", action.FormatErrors, path, actionName, result);
        ReportFormatError("mask_to", action.FormatErrors, path, actionName, result);
        ReportFormatError("mask_softness", action.FormatErrors, path, actionName, result);
        ReportFormatError("mask_invert", action.FormatErrors, path, actionName, result);

        var hasMask = action.Mask != null || action.FormatErrors.ContainsKey("mask");
        ValidateMaskValue(action.MaskFrom, "mask_from", hasMask, true, action.FormatErrors, path, result);
        ValidateMaskValue(action.MaskTo, "mask_to", hasMask, true, action.FormatErrors, path, result);
        ValidateMaskValue(action.MaskSoftness, "mask_softness", hasMask, false, action.FormatErrors, path, result);

        if (!hasMask && (action.MaskFrom.HasValue || action.MaskTo.HasValue || action.MaskSoftness.HasValue || action.MaskInvert.HasValue
                         || action.FormatErrors.ContainsKey("mask_from") || action.FormatErrors.ContainsKey("mask_to")
                         || action.FormatErrors.ContainsKey("mask_softness") || action.FormatErrors.ContainsKey("mask_invert")))
        {
            result.AddError(path, $"{actionName}.mask is required with mask_from, mask_to, mask_softness and mask_invert.");
        }

        if (hasMask && (action.WipeEdge.HasValue || action.FormatErrors.ContainsKey("wipe_edge")))
        {
            result.AddError(path, $"{actionName}.mask and wipe_edge cannot be used together: a fade is either a wipe or a transition through a mask.");
        }
    }

    private static void ValidateMaskValue(float? value, string key, bool hasMask, bool required, Dictionary<string, string> formatErrors, string path, CutsceneValidationResult result)
    {
        if (formatErrors.ContainsKey(key))
        {
            return;
        }

        if (!value.HasValue)
        {
            if (hasMask && required)
            {
                result.AddError(path, $"FadeScreen.{key} is required with a mask.");
            }
        }
        else if (!(value.Value >= 0f && value.Value <= 1f))
        {
            result.AddError(path, $"FadeScreen.{key} must be a number from 0 to 1, but is {value.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}.");
        }
    }

    private static void ValidateWipe(ScreenWipeEdge? wipeEdge, float? wipeFrom, float? wipeTo, Dictionary<string, string> formatErrors, string path, string actionName, CutsceneValidationResult result)
    {
        ReportFormatError("wipe_edge", formatErrors, path, actionName, result);
        ReportFormatError("wipe_from", formatErrors, path, actionName, result);
        ReportFormatError("wipe_to", formatErrors, path, actionName, result);

        var hasEdge = wipeEdge.HasValue || formatErrors.ContainsKey("wipe_edge");
        ValidateWipeCoverage(wipeFrom, "wipe_from", hasEdge, formatErrors, path, actionName, result);
        ValidateWipeCoverage(wipeTo, "wipe_to", hasEdge, formatErrors, path, actionName, result);
        if (!hasEdge && (wipeFrom.HasValue || wipeTo.HasValue || formatErrors.ContainsKey("wipe_from") || formatErrors.ContainsKey("wipe_to")))
        {
            result.AddError(path, $"{actionName}.wipe_edge is required with wipe_from and wipe_to.");
        }
    }

    private static void ValidateWipeCoverage(float? value, string key, bool hasEdge, Dictionary<string, string> formatErrors, string path, string actionName, CutsceneValidationResult result)
    {
        if (formatErrors.ContainsKey(key))
        {
            return;
        }

        if (!value.HasValue)
        {
            if (hasEdge)
            {
                result.AddError(path, $"{actionName}.{key} is required with a wipe_edge.");
            }
        }
        else if (!ScreenEffectService.IsValidCoverage(value.Value))
        {
            result.AddError(path, $"{actionName}.{key} must be a number from 0 to 1, but is {value.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}.");
        }
    }

    /// <summary>
    /// The start time of a clip (ADR-0305): a finite number of seconds, zero or more; a valid parameter name; and no start
    /// together with a cross-fade (P3).
    /// </summary>
    private static void ValidatePlayClipStart(PlayClipCutsceneActionData action, string path, CutsceneValidationResult result)
    {
        bool startKnown = !action.FormatErrors.ContainsKey("start_seconds");
        if (startKnown && !(action.StartSeconds >= 0f && float.IsFinite(action.StartSeconds)))
        {
            result.AddError(path, "PlayClip.start_seconds must be a finite number greater than or equal to zero.");
        }

        bool parameterKnown = !action.FormatErrors.ContainsKey("start_seconds_add");
        if (parameterKnown
            && !string.IsNullOrEmpty(action.StartSecondsAddParameter)
            && !CutscenePlayParameters.IsValidName(action.StartSecondsAddParameter))
        {
            result.AddError(path, $"PlayClip.start_seconds_add '{action.StartSecondsAddParameter}' is not a parameter name: use ASCII letters, digits, '-' and '_'.");
        }

        bool hasStart = (startKnown && action.StartSeconds > 0f)
            || (parameterKnown && !string.IsNullOrEmpty(action.StartSecondsAddParameter));
        if (hasStart && !action.FormatErrors.ContainsKey("fade_seconds") && action.FadeSeconds > 0f)
        {
            result.AddError(path, "PlayClip cannot both cross-fade (fade_seconds) and start at a given time (start_seconds, start_seconds_add).");
        }
    }

    /// <summary>Reports what the loader found malformed in an optional field.</summary>
    private static void ReportFormatError(string key, Dictionary<string, string> formatErrors, string path, string actionName, CutsceneValidationResult result)
    {
        if (formatErrors.TryGetValue(key, out string message))
        {
            result.AddError(path, $"{actionName}.{message}");
        }
    }

    private static void ReportMissing(string key, Dictionary<string, string> formatErrors, string path, string actionName, CutsceneValidationResult result)
    {
        result.AddError(path, formatErrors.TryGetValue(key, out string message)
            ? $"{actionName}.{message}"
            : $"{actionName}.{key} is required.");
    }

    private static void ValidateRandomExtraSeconds(float value, Dictionary<string, string> formatErrors, string path, string actionName, CutsceneValidationResult result)
    {
        ReportFormatError("random_extra_seconds", formatErrors, path, actionName, result);
        if (!(value >= 0f) || !float.IsFinite(value))
        {
            result.AddError(path, $"{actionName}.random_extra_seconds must be a finite number greater than or equal to zero.");
        }
    }

    /// <summary>
    /// RandomChoice (ADR-0544): every weight is a finite number that is not negative, and one at least is above zero. All the
    /// branches are checked, picked or not, so that a play never fails because of what it drew.
    /// </summary>
    private static void ValidateRandomChoice(RandomChoiceCutsceneActionData action, string path, List<string> roles, CutsceneValidationResult result)
    {
        if (action.Actions.Count == 0)
        {
            result.AddWarning(path, "RandomChoice action has no children.");
            return;
        }

        bool canPick = false;
        for (int index = 0; index < action.Actions.Count; index++)
        {
            CutsceneActionData branch = action.Actions[index];
            string branchPath = $"{path}.actions[{index}]";
            if (branch != null)
            {
                if (branch.WeightFormatError != null)
                {
                    result.AddError(branchPath, $"{branch.Type}.{branch.WeightFormatError}");
                }
                else if (!(branch.Weight >= 0f) || !float.IsFinite(branch.Weight))
                {
                    result.AddError(branchPath, $"{branch.Type}.weight must be a finite number greater than or equal to zero.");
                }

                canPick |= branch.Weight != 0f;
            }

            // An empty Sequence is how a branch does nothing: no warning here.
            if (branch is not SequenceCutsceneActionData { Actions.Count: 0 })
            {
                ValidateAction(branch, branchPath, roles, result);
            }
        }

        if (!canPick)
        {
            result.AddError(path, "RandomChoice needs at least one child with a weight greater than zero.");
        }
    }

    /// <summary>
    /// True when a lap can surely end in no time because of a RandomChoice: an endless Repeat would then fail its play at random.
    /// Only the actions known to be instant count. A Parallel that holds actions never does: on the clock of the world it lets
    /// a frame pass, and on a clock the game drives the play itself reports the lap (ADR-0544).
    /// </summary>
    private static bool CanLapPickAnInstantBranch(RepeatCutsceneActionData repeat)
    {
        bool picks = false;
        return CanAllBeInstant(repeat.Actions, ref picks) && picks;
    }

    private static bool CanAllBeInstant(List<CutsceneActionData> actions, ref bool picks)
    {
        for (int index = 0; index < actions.Count; index++)
        {
            if (!CanBeInstant(actions[index], ref picks))
            {
                return false;
            }
        }

        return true;
    }

    private static bool CanBeInstant(CutsceneActionData action, ref bool picks)
    {
        switch (action)
        {
            case WaitCutsceneActionData wait:
                return wait.Seconds <= 0f && wait.RandomExtraSeconds <= 0f;

            case AtCutsceneActionData at:
                return at.Seconds <= 0f && at.RandomExtraSeconds <= 0f && CanAllBeInstant(at.Actions, ref picks);

            case SequenceCutsceneActionData sequence:
                return CanAllBeInstant(sequence.Actions, ref picks);

            case RepeatCutsceneActionData { Count: > 0 } repeat:
                return CanAllBeInstant(repeat.Actions, ref picks);

            case ParallelCutsceneActionData parallel:
                return parallel.Actions.Count == 0;

            case RandomChoiceCutsceneActionData choice:
                picks = true;
                for (int index = 0; index < choice.Actions.Count; index++)
                {
                    if (choice.Actions[index] is { Weight: > 0f } branch && CanBeInstant(branch, ref picks))
                    {
                        return true;
                    }
                }

                return choice.Actions.Count == 0;

            case EventCutsceneActionData:
            case SetVisibleCutsceneActionData:
            case SetTextureFlipbookCutsceneActionData:
            case ShowSpriteCutsceneActionData:
            case HideSpriteCutsceneActionData:
            case MoveSpriteCutsceneActionData:
            case TintSpriteCutsceneActionData:
            case ScrollLayerCutsceneActionData:
            case PlaySoundCutsceneActionData:
            case StopSoundCutsceneActionData:
            case PlayMusicCutsceneActionData:
            case StopMusicCutsceneActionData:
            case StartVideoSpriteCutsceneActionData:
            case StartCameraTrackCutsceneActionData:
            case ExitOnInputCutsceneActionData:
            case ShowDialogueCutsceneActionData { AcceptsInput: false }:
            case CloseDialogueCutsceneActionData:
                return true;

            default:
                return false;
        }
    }

    /// <summary>The names the PlaySound actions of the tree give to their sounds (ADR-0419).</summary>
    private static void CollectSoundNames(CutsceneActionData action, HashSet<string> names)
    {
        if (action is PlaySoundCutsceneActionData { Name.Length: > 0 } playSound)
        {
            names.Add(playSound.Name);
        }

        List<CutsceneActionData> children = GetChildren(action);
        for (int index = 0; index < children?.Count; index++)
        {
            CollectSoundNames(children[index], names);
        }
    }

    /// <summary>
    /// The rules that need the whole tree (ADR-0419): a StopSound names a sound of the cutscene, or a typing mistake would let
    /// the sound go on; and a named sound that a <c>Repeat</c> starts again is stopped in that same Repeat, or its voices add up.
    /// </summary>
    /// <param name="scopes">
    /// Where a StopSound surely runs in the same lap as the action: the nearest Repeat of more than one lap around it, then the
    /// branches of the RandomChoice between them (ADR-0544). Null outside such a Repeat.
    /// </param>
    private static void ValidateSoundNames(CutsceneActionData action, string path, HashSet<string> soundNames, List<CutsceneActionData> scopes, CutsceneValidationResult result)
    {
        if (action is StopSoundCutsceneActionData { Name.Length: > 0 } stopSound && !soundNames.Contains(stopSound.Name))
        {
            result.AddError(path, $"StopSound.name '{stopSound.Name}' is not the name of a PlaySound of the cutscene.");
        }
        else if (scopes != null && action is PlaySoundCutsceneActionData { Name.Length: > 0 } playSound && !AnyStopsSound(scopes, playSound.Name))
        {
            result.AddWarning(path, $"PlaySound.name '{playSound.Name}' is started again by a Repeat that has no StopSound of that name: a sound that loops adds a voice at each lap.");
        }

        if (action is RepeatCutsceneActionData { Count: not 1 } innerRepeat)
        {
            scopes = [innerRepeat];
        }

        List<CutsceneActionData> children = GetChildren(action);
        for (int index = 0; index < children?.Count; index++)
        {
            bool isBranch = scopes != null && action is RandomChoiceCutsceneActionData;
            if (isBranch)
            {
                scopes.Add(children[index]);
            }

            ValidateSoundNames(children[index], $"{path}.actions[{index}]", soundNames, scopes, result);
            if (isBranch)
            {
                scopes.RemoveAt(scopes.Count - 1);
            }
        }
    }

    private static bool AnyStopsSound(List<CutsceneActionData> scopes, string name)
    {
        for (int index = 0; index < scopes.Count; index++)
        {
            if (StopsSound(scopes[index], name))
            {
                return true;
            }
        }

        return false;
    }

    private static bool StopsSound(CutsceneActionData action, string name)
    {
        if (action is StopSoundCutsceneActionData stopSound)
        {
            return string.Equals(stopSound.Name, name, StringComparison.Ordinal);
        }

        // Only one branch runs: the sound is surely stopped when each branch that can be picked stops it.
        if (action is RandomChoiceCutsceneActionData choice)
        {
            bool stops = false;
            for (int index = 0; index < choice.Actions.Count; index++)
            {
                if (choice.Actions[index] is { Weight: > 0f } branch)
                {
                    if (!StopsSound(branch, name))
                    {
                        return false;
                    }

                    stops = true;
                }
            }

            return stops;
        }

        List<CutsceneActionData> children = GetChildren(action);
        for (int index = 0; index < children?.Count; index++)
        {
            if (StopsSound(children[index], name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The children of a container, null for any other action.</summary>
    internal static List<CutsceneActionData> GetChildren(CutsceneActionData action) => action switch
    {
        SequenceCutsceneActionData sequence => sequence.Actions,
        ParallelCutsceneActionData parallel => parallel.Actions,
        RepeatCutsceneActionData repeat => repeat.Actions,
        AtCutsceneActionData at => at.Actions,
        RandomChoiceCutsceneActionData choice => choice.Actions,
        _ => null,
    };

    private static void ValidateActionList(List<CutsceneActionData> actions, string path, string actionName, List<string> roles, CutsceneValidationResult result)
    {
        if (actions.Count == 0)
        {
            result.AddWarning(path, $"{actionName} action has no children.");
            return;
        }

        for (int index = 0; index < actions.Count; index++)
        {
            ValidateAction(actions[index], $"{path}.actions[{index}]", roles, result);
        }
    }
}