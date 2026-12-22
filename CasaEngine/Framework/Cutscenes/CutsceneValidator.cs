using CasaEngine.Framework.Rendering.ScreenEffects;

namespace CasaEngine.Framework.Cutscenes;

public static class CutsceneValidator
{
    public static CutsceneValidationResult Validate(CutsceneAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        var result = new CutsceneValidationResult();
        ValidateRoles(asset, result);
        if (asset.RootAction == null)
        {
            result.AddError("root_action", "RootAction is required.");
            return result;
        }

        ValidateAction(asset.RootAction, "root_action", asset.Roles, result);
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
                if (waitAction.Seconds < 0f)
                {
                    result.AddError(path, "Wait.seconds must be greater than or equal to zero.");
                }

                break;

            case MoveToCutsceneActionData moveToAction:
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

                break;

            case PlayMusicCutsceneActionData playMusicAction:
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
                if (stopMusicAction.FadeOutSeconds < 0f)
                {
                    result.AddError(path, "StopMusic.fade_out_seconds must be greater than or equal to zero.");
                }

                break;

            case FadeMusicCutsceneActionData fadeMusicAction:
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
                if (fadeScreenAction.DurationSeconds < 0f)
                {
                    result.AddError(path, "FadeScreen.duration_seconds must be greater than or equal to zero.");
                }

                break;

            case WaitFramesCutsceneActionData waitFramesAction:
                ValidateFrames(waitFramesAction.Frames, waitFramesAction.FormatErrors, path, "WaitFrames", result);
                break;

            case FadeScreenFramesCutsceneActionData fadeFramesAction:
                ValidateRequired(fadeFramesAction.From, "from", fadeFramesAction.FormatErrors, path, "FadeScreenFrames", result);
                ValidateRequired(fadeFramesAction.To, "to", fadeFramesAction.FormatErrors, path, "FadeScreenFrames", result);
                ValidateFrames(fadeFramesAction.Frames, fadeFramesAction.FormatErrors, path, "FadeScreenFrames", result);
                ValidateRequired(fadeFramesAction.Layer, "layer", fadeFramesAction.FormatErrors, path, "FadeScreenFrames", result);
                ValidateRequired(fadeFramesAction.BlendMode, "blend_mode", fadeFramesAction.FormatErrors, path, "FadeScreenFrames", result);
                ValidateWipe(fadeFramesAction, path, result);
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

                // ADR-0320: a bone is a bone of the followed entity.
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

                ValidateActionList(repeatAction.Actions, path, "Repeat", roles, result);
                break;

            case AtCutsceneActionData atAction:
                ReportFormatError("seconds", atAction.FormatErrors, path, "At", result);
                if (atAction.Seconds < 0f)
                {
                    result.AddError(path, "At.seconds must be greater than or equal to zero.");
                }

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

            case SetVisibleCutsceneActionData setVisibleAction:
                ValidateRequiredString(setVisibleAction.EntityName, "entity", setVisibleAction.FormatErrors, path, "SetVisible", result);
                ValidateRequired(setVisibleAction.Visible, "visible", setVisibleAction.FormatErrors, path, "SetVisible", result);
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
                result.AddError(path, $"Unknown cutscene action type: {unknownAction.UnknownType}.");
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
    /// One point of a CameraShot (ADR-0328): exactly one source, a bone only with a target, valid role references and parameter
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

        // ADR-0360 O2: only the eye may be anchored on the other point, so the two points never read each other.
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

    private static void ValidateFrames(int? frames, Dictionary<string, string> formatErrors, string path, string actionName, CutsceneValidationResult result)
    {
        if (frames == null)
        {
            ReportMissing("frames", formatErrors, path, actionName, result);
        }
        else if (frames < 0)
        {
            result.AddError(path, $"{actionName}.frames must be greater than or equal to zero.");
        }
    }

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

    /// <summary>Reports what the loader found malformed in an optional field.</summary>
    private static void ValidateWipe(FadeScreenFramesCutsceneActionData action, string path, CutsceneValidationResult result)
    {
        const string actionName = "FadeScreenFrames";
        ReportFormatError("wipe_edge", action.FormatErrors, path, actionName, result);
        ReportFormatError("wipe_from", action.FormatErrors, path, actionName, result);
        ReportFormatError("wipe_to", action.FormatErrors, path, actionName, result);

        var hasEdge = action.WipeEdge.HasValue || action.FormatErrors.ContainsKey("wipe_edge");
        ValidateWipeCoverage(action.WipeFrom, "wipe_from", hasEdge, action.FormatErrors, path, result);
        ValidateWipeCoverage(action.WipeTo, "wipe_to", hasEdge, action.FormatErrors, path, result);
        if (!hasEdge && (action.WipeFrom.HasValue || action.WipeTo.HasValue || action.FormatErrors.ContainsKey("wipe_from") || action.FormatErrors.ContainsKey("wipe_to")))
        {
            result.AddError(path, $"{actionName}.wipe_edge is required with wipe_from and wipe_to.");
        }
    }

    private static void ValidateWipeCoverage(float? value, string key, bool hasEdge, Dictionary<string, string> formatErrors, string path, CutsceneValidationResult result)
    {
        if (formatErrors.ContainsKey(key))
        {
            return;
        }

        if (!value.HasValue)
        {
            if (hasEdge)
            {
                result.AddError(path, $"FadeScreenFrames.{key} is required with a wipe_edge.");
            }
        }
        else if (!ScreenEffectService.IsValidCoverage(value.Value))
        {
            result.AddError(path, $"FadeScreenFrames.{key} must be a number from 0 to 1, but is {value.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}.");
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