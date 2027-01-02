using System.Globalization;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Scripting.Coroutines;

namespace CasaEngine.EditorServices.Cutscenes;

public static class CutsceneReadOnlyDocumentBuilder
{
    public static CutsceneReadOnlyDocument Build(CutsceneAsset asset, CutsceneDebugSnapshot? runtimeSnapshot = null)
        => Build(asset, runtimeSnapshot, null);

    /// <param name="asset">The cutscene to describe and validate.</param>
    /// <param name="runtimeSnapshot">The state of the game that plays it, if any.</param>
    /// <param name="findDialogue">
    /// The dialogue asset of a name or id (ADR-0569): with it, a <c>ShowDialogue</c> whose asset or line does not exist, or has an
    /// invalid markup, is an error too, as it is when the cutscene plays. Null leaves the lines of the assets unchecked.
    /// </param>
    public static CutsceneReadOnlyDocument Build(CutsceneAsset asset, CutsceneDebugSnapshot? runtimeSnapshot, Func<string, DialogueAsset?>? findDialogue)
    {
        ArgumentNullException.ThrowIfNull(asset);

        var validationResult = asset.Validate();
        if (findDialogue != null && asset.RootAction != null)
        {
            CheckDialogueLines(asset.RootAction, "root_action", findDialogue, validationResult);
        }

        if (asset.RootAction != null && validationResult.IsValid)
        {
            CutsceneParticleOverrunCheck.Check(asset.RootAction, validationResult);
        }

        return new CutsceneReadOnlyDocument(
            string.IsNullOrWhiteSpace(asset.Name) ? "<unnamed cutscene>" : asset.Name,
            asset.FileName ?? string.Empty,
            asset.RootAction == null ? null : BuildAction(asset.RootAction, "root_action"),
            CopyValidationMessages(validationResult.Messages),
            runtimeSnapshot?.State ?? CutsceneRuntimeState.Idle,
            runtimeSnapshot == null ? Array.Empty<CutsceneReadOnlyCoroutineInfo>() : CopyActiveCoroutines(runtimeSnapshot.ActiveCoroutines),
            runtimeSnapshot?.ActiveActionType,
            runtimeSnapshot?.ActiveActionEntityName,
            runtimeSnapshot?.ActiveActionDestination,
            runtimeSnapshot?.ActiveActionState,
            runtimeSnapshot?.ActiveActionStopReason);
    }

    // Only the lines of the assets: the validator has checked the texts, and it reports a line that is given twice or in part.
    private static void CheckDialogueLines(CutsceneActionData action, string path, Func<string, DialogueAsset?> findDialogue, CutsceneValidationResult result)
    {
        if (action is ShowDialogueCutsceneActionData show
            && string.IsNullOrWhiteSpace(show.Text)
            && !string.IsNullOrWhiteSpace(show.Dialogue)
            && !string.IsNullOrWhiteSpace(show.Line)
            && !CutsceneDialogueLines.TryGetLine(show, findDialogue, out _, out string failure))
        {
            result.AddError(path, $"{show.Type}: {failure}");
        }

        var children = CutsceneActionCatalog.GetChildren(action);
        for (int index = 0; index < children.Count; index++)
        {
            CheckDialogueLines(children[index], $"{path}.actions[{index}]", findDialogue, result);
        }
    }

    private static CutsceneReadOnlyActionNode BuildAction(CutsceneActionData action, string path)
    {
        var node = new CutsceneReadOnlyActionNode(action.Type, path);

        switch (action)
        {
            case WaitCutsceneActionData waitAction:
                node.AddProperty("seconds", waitAction.Seconds.ToString("0.###", CultureInfo.InvariantCulture));
                AddRandomExtraSeconds(node, waitAction.RandomExtraSeconds);
                break;

            case MoveToCutsceneActionData moveToAction:
                node.AddProperty("entity", moveToAction.EntityName);
                node.AddProperty("destination", FormatVector3(moveToAction.Destination));
                node.AddProperty("stopping_distance", moveToAction.StoppingDistance.ToString("0.###", CultureInfo.InvariantCulture));
                node.AddProperty("timeout_seconds", moveToAction.TimeoutSeconds.ToString("0.###", CultureInfo.InvariantCulture));
                break;

            case NavigateToCutsceneActionData navigateToAction:
                node.AddProperty("entity", navigateToAction.EntityName);
                node.AddProperty("destination", FormatVector3(navigateToAction.Destination));
                node.AddProperty("stopping_distance", navigateToAction.StoppingDistance.ToString("0.###", CultureInfo.InvariantCulture));
                node.AddProperty("timeout_seconds", navigateToAction.TimeoutSeconds.ToString("0.###", CultureInfo.InvariantCulture));
                break;

            case SequenceCutsceneActionData sequenceAction:
                node.AddProperty("children", sequenceAction.Actions.Count.ToString(CultureInfo.InvariantCulture));
                AddChildren(node, sequenceAction.Actions, path);
                break;

            case ParallelCutsceneActionData parallelAction:
                node.AddProperty("children", parallelAction.Actions.Count.ToString(CultureInfo.InvariantCulture));
                AddChildren(node, parallelAction.Actions, path);
                break;

            case AtCutsceneActionData atAction:
                node.AddProperty("seconds", atAction.Seconds.ToString("0.###", CultureInfo.InvariantCulture));
                AddRandomExtraSeconds(node, atAction.RandomExtraSeconds);
                node.AddProperty("children", atAction.Actions.Count.ToString(CultureInfo.InvariantCulture));
                AddChildren(node, atAction.Actions, path);
                break;

            case RandomChoiceCutsceneActionData randomChoiceAction:
                node.AddProperty("children", randomChoiceAction.Actions.Count.ToString(CultureInfo.InvariantCulture));
                AddChildren(node, randomChoiceAction.Actions, path);
                break;

            case RepeatCutsceneActionData repeatAction:
                node.AddProperty("count", repeatAction.Count?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
                node.AddProperty("children", repeatAction.Actions.Count.ToString(CultureInfo.InvariantCulture));
                AddChildren(node, repeatAction.Actions, path);
                break;

            case FadeScreenCutsceneActionData { IsExplicit: true } fadeScreenAction:
                node.AddProperty("from", FormatColor(fadeScreenAction.From));
                node.AddProperty("to", FormatColor(fadeScreenAction.To));
                node.AddProperty("duration_seconds", FormatNumber(fadeScreenAction.DurationSeconds));
                node.AddProperty("layer", fadeScreenAction.Layer?.ToString() ?? string.Empty);
                if (fadeScreenAction.SortOrder is { } sortOrder)
                {
                    node.AddProperty("sort_order", sortOrder.ToString(CultureInfo.InvariantCulture));
                }

                node.AddProperty("blend_mode", fadeScreenAction.BlendMode.ToString());
                if (fadeScreenAction.WipeEdge is { } wipeEdge)
                {
                    node.AddProperty("wipe_edge", wipeEdge.ToString());
                    node.AddProperty("wipe_from", fadeScreenAction.WipeFrom is { } wipeFrom ? FormatNumber(wipeFrom) : string.Empty);
                    node.AddProperty("wipe_to", fadeScreenAction.WipeTo is { } wipeTo ? FormatNumber(wipeTo) : string.Empty);
                }

                if (fadeScreenAction.Mask != null)
                {
                    node.AddProperty("mask", fadeScreenAction.Mask);
                    node.AddProperty("mask_from", fadeScreenAction.MaskFrom is { } maskFrom ? FormatNumber(maskFrom) : string.Empty);
                    node.AddProperty("mask_to", fadeScreenAction.MaskTo is { } maskTo ? FormatNumber(maskTo) : string.Empty);
                    node.AddProperty("mask_softness", FormatNumber(fadeScreenAction.MaskSoftness ?? FadeScreenCutsceneActionData.DefaultMaskSoftness));
                    node.AddProperty("mask_invert", fadeScreenAction.MaskInvert == true ? "true" : "false");
                }

                break;

            case WaitSignalCutsceneActionData waitSignalAction:
                node.AddProperty("name", waitSignalAction.Name ?? string.Empty);
                node.AddProperty("timeout_seconds", waitSignalAction.TimeoutSeconds is { } timeoutSeconds ? FormatNumber(timeoutSeconds) : string.Empty);
                break;

            case ShowDialogueCutsceneActionData showDialogueAction:
                // The place, the speed and each way to give the line only when given, as they are saved.
                node.AddProperty("box", showDialogueAction.Box ?? string.Empty);
                AddIfGiven(node, "text", showDialogueAction.Text);
                AddIfGiven(node, "dialogue", showDialogueAction.Dialogue);
                AddIfGiven(node, "line", showDialogueAction.Line);
                AddIfGiven(node, "x", showDialogueAction.X?.ToString(CultureInfo.InvariantCulture));
                AddIfGiven(node, "y", showDialogueAction.Y?.ToString(CultureInfo.InvariantCulture));
                AddIfGiven(node, "width", showDialogueAction.Width?.ToString(CultureInfo.InvariantCulture));
                AddIfGiven(node, "height", showDialogueAction.Height?.ToString(CultureInfo.InvariantCulture));
                node.AddProperty("accepts_input", FormatBool(showDialogueAction.AcceptsInput));
                node.AddProperty("blocks_player", FormatBool(showDialogueAction.BlocksPlayer));
                AddIfGiven(node, "characters_per_second", showDialogueAction.CharactersPerSecond is { } speed ? FormatNumber(speed) : null);
                break;

            case CloseDialogueCutsceneActionData closeDialogueAction:
                node.AddProperty("box", closeDialogueAction.Box ?? string.Empty);
                break;

            case SetTextureFlipbookCutsceneActionData setTextureFlipbookAction:
                node.AddProperty("entity", setTextureFlipbookAction.EntityName ?? string.Empty);
                node.AddProperty("texture", setTextureFlipbookAction.Texture ?? string.Empty);
                node.AddProperty("image", setTextureFlipbookAction.Image ?? string.Empty);
                node.AddProperty("play", FormatBool(setTextureFlipbookAction.Play));
                break;

            case OpenScreenCutsceneActionData openScreenAction:
                node.AddProperty("target", openScreenAction.Target ?? string.Empty);
                break;

            case PlayVideoCutsceneActionData playVideoAction:
                node.AddProperty("target", playVideoAction.Target ?? string.Empty);
                break;

            case ChangeWorldCutsceneActionData changeWorldAction:
                node.AddProperty("target", changeWorldAction.Target ?? string.Empty);
                break;

            case ShowSpriteCutsceneActionData showSpriteAction:
                node.AddProperty("entity", showSpriteAction.EntityName ?? string.Empty);
                node.AddProperty("sprite", showSpriteAction.Sprite ?? string.Empty);
                node.AddProperty("x", showSpriteAction.X?.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty);
                node.AddProperty("y", showSpriteAction.Y?.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty);
                node.AddProperty("color", FormatColor(showSpriteAction.Color));
                node.AddProperty("blend_mode", showSpriteAction.BlendMode?.ToString() ?? string.Empty);
                break;

            case HideSpriteCutsceneActionData hideSpriteAction:
                node.AddProperty("entity", hideSpriteAction.EntityName ?? string.Empty);
                break;

            case PlayVideoSpriteCutsceneActionData playVideoSpriteAction:
                node.AddProperty("entity", playVideoSpriteAction.EntityName ?? string.Empty);
                break;

            case StartVideoSpriteCutsceneActionData startVideoSpriteAction:
                node.AddProperty("entity", startVideoSpriteAction.EntityName ?? string.Empty);
                break;

            case PlayCameraTrackCutsceneActionData playCameraTrackAction:
                node.AddProperty("entity", playCameraTrackAction.EntityName ?? string.Empty);

                // ADR-0353 and ADR-0347: the track, then the entity and the bone that the camera follows, each only when
                // given, as they are saved.
                if (!string.IsNullOrEmpty(playCameraTrackAction.TrackName))
                {
                    node.AddProperty("track", playCameraTrackAction.TrackName);
                }

                if (!string.IsNullOrEmpty(playCameraTrackAction.FollowName))
                {
                    node.AddProperty("follow", playCameraTrackAction.FollowName);
                }

                if (!string.IsNullOrEmpty(playCameraTrackAction.Bone))
                {
                    node.AddProperty("bone", playCameraTrackAction.Bone);
                }

                break;

            case StartCameraTrackCutsceneActionData startCameraTrackAction:
                node.AddProperty("entity", startCameraTrackAction.EntityName ?? string.Empty);

                // ADR-0353: only when given, as it is saved.
                if (!string.IsNullOrEmpty(startCameraTrackAction.TrackName))
                {
                    node.AddProperty("track", startCameraTrackAction.TrackName);
                }

                break;

            case MoveSpriteCutsceneActionData moveSpriteAction:
                node.AddProperty("entity", moveSpriteAction.EntityName ?? string.Empty);
                node.AddProperty("x", moveSpriteAction.X?.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty);
                node.AddProperty("y", moveSpriteAction.Y?.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty);
                node.AddProperty("speed", moveSpriteAction.Speed?.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty);
                break;

            case TintSpriteCutsceneActionData tintSpriteAction:
                node.AddProperty("entity", tintSpriteAction.EntityName ?? string.Empty);
                node.AddProperty("color", FormatColor(tintSpriteAction.Color));
                node.AddProperty("duration", tintSpriteAction.Duration?.ToString("0.###", CultureInfo.InvariantCulture) ?? string.Empty);
                break;

            case ScrollLayerCutsceneActionData scrollLayerAction:
                node.AddProperty("entity", scrollLayerAction.EntityName ?? string.Empty);
                node.AddProperty("speed", scrollLayerAction.Speed is { } scrollSpeed
                    ? string.Create(CultureInfo.InvariantCulture, $"{scrollSpeed.X:0.###}, {scrollSpeed.Y:0.###}")
                    : string.Empty);
                node.AddProperty("duration", scrollLayerAction.Duration.ToString("0.###", CultureInfo.InvariantCulture));
                break;

            case ExitOnInputCutsceneActionData exitOnInputAction:
                node.AddProperty("mapping", exitOnInputAction.Mapping ?? string.Empty);
                node.AddProperty("inputs", string.Join(", ", exitOnInputAction.Inputs));
                node.AddProperty("next_cutscene", exitOnInputAction.NextCutscene ?? string.Empty);
                break;

            case EventCutsceneActionData eventAction:
                node.AddProperty("name", eventAction.Name ?? string.Empty);
                node.AddProperty("payload", eventAction.Payload ?? string.Empty);
                break;

            case PlayClipCutsceneActionData playClipAction:
                node.AddProperty("entity", playClipAction.EntityName ?? string.Empty);
                node.AddProperty("clip", playClipAction.Clip ?? string.Empty);
                node.AddProperty("loop", FormatBool(playClipAction.Loop));
                node.AddProperty("wait", playClipAction.Wait == PlayClipWait.None ? "none" : "end");
                node.AddProperty("hold", FormatBool(playClipAction.Hold));
                node.AddProperty("speed", FormatNumber(playClipAction.Speed));
                node.AddProperty("fade_seconds", FormatNumber(playClipAction.FadeSeconds));
                node.AddProperty("start_seconds", FormatNumber(playClipAction.StartSeconds));
                node.AddProperty("start_seconds_add", playClipAction.StartSecondsAddParameter ?? string.Empty);
                break;

            case FaceEntityCutsceneActionData faceEntityAction:
                node.AddProperty("entity", faceEntityAction.EntityName ?? string.Empty);
                node.AddProperty("toward", faceEntityAction.TowardName ?? string.Empty);
                node.AddProperty("seconds", FormatNumber(faceEntityAction.Seconds));
                node.AddProperty("yaw_offset_degrees", FormatNumber(faceEntityAction.YawOffsetDegrees));
                break;

            case MoveRelativeCutsceneActionData moveRelativeAction:
                node.AddProperty("entity", moveRelativeAction.EntityName ?? string.Empty);
                node.AddProperty("toward", moveRelativeAction.TowardName ?? string.Empty);
                node.AddProperty("stop_distance", FormatNumber(moveRelativeAction.StopDistance));
                node.AddProperty("stop_distance_add", moveRelativeAction.StopDistanceAddParameter ?? string.Empty);
                node.AddProperty("seconds", FormatNumber(moveRelativeAction.Seconds));
                node.AddProperty("keep_height", FormatBool(moveRelativeAction.KeepHeight));
                break;

            case MoveByCutsceneActionData moveByAction:
                node.AddProperty("entity", moveByAction.EntityName ?? string.Empty);
                node.AddProperty("offset", FormatVector3(moveByAction.Offset));
                node.AddProperty("seconds", FormatNumber(moveByAction.Seconds));

                // ADR-0354: the turn, only when it is not zero, as it is saved.
                if (moveByAction.TurnDegrees != 0f)
                {
                    node.AddProperty("turn_degrees", FormatNumber(moveByAction.TurnDegrees));
                }

                break;

            // The points are shown here, read-only, one line each: they are edited in the file (ADR-0401).
            case FollowPathCutsceneActionData followPathAction:
                node.AddProperty("entity", followPathAction.EntityName ?? string.Empty);
                node.AddProperty("points", followPathAction.Points.Count.ToString(CultureInfo.InvariantCulture));
                node.AddProperty("seconds", FormatNumber(followPathAction.GetDurationSeconds()));
                node.AddProperty("orient", (followPathAction.Orient ?? FollowPathOrientation.None).ToString());
                node.AddProperty("yaw_offset_degrees", FormatNumber(followPathAction.YawOffsetDegrees ?? 0f));
                node.AddProperty("shape", followPathAction.Shape.ToString());
                node.AddProperty("ease", followPathAction.Ease.ToString());
                node.AddProperty("turn_seconds", FormatNumber(followPathAction.TurnSeconds));
                for (int index = 0; index < followPathAction.Points.Count; index++)
                {
                    node.AddProperty($"points[{index}]", FormatPathPoint(followPathAction.Points[index]));
                }

                break;

            case RestoreTransformCutsceneActionData restoreTransformAction:
                node.AddProperty("entity", restoreTransformAction.EntityName ?? string.Empty);
                node.AddProperty("position", FormatBool(restoreTransformAction.Position));
                node.AddProperty("rotation", FormatBool(restoreTransformAction.Rotation));
                node.AddProperty("seconds", FormatNumber(restoreTransformAction.Seconds));
                break;

            case FadeEntityCutsceneActionData fadeEntityAction:
                node.AddProperty("entity", fadeEntityAction.EntityName ?? string.Empty);
                node.AddProperty("opacity", fadeEntityAction.Opacity is { } opacity ? FormatNumber(opacity) : string.Empty);
                node.AddProperty("seconds", FormatNumber(fadeEntityAction.Seconds));
                node.AddProperty("blend", fadeEntityAction.Blend?.ToString() ?? string.Empty);
                node.AddProperty("layering", fadeEntityAction.Layering?.ToString() ?? string.Empty);
                break;

            case SetParticleParameterCutsceneActionData particleAction:
                node.AddProperty("entity", particleAction.EntityName ?? string.Empty);
                node.AddProperty("parameter", particleAction.Parameter ?? string.Empty);
                node.AddProperty("value", particleAction.Value is { } particleValue ? FormatNumber(particleValue) : string.Empty);
                node.AddProperty("duration", FormatNumber(particleAction.Duration));
                node.AddProperty("wait", FormatBool(particleAction.Wait));
                break;

            case TintGroupCutsceneActionData tintGroupAction:
                node.AddProperty("group", tintGroupAction.Group ?? string.Empty);
                node.AddProperty("color", tintGroupAction.Color is { } groupColor ? FormatVector3(groupColor) : string.Empty);
                node.AddProperty("amount", tintGroupAction.Amount is { } groupAmount ? FormatNumber(groupAmount) : string.Empty);
                node.AddProperty("seconds", FormatNumber(tintGroupAction.Seconds));
                node.AddProperty("interpolation", tintGroupAction.Interpolation.ToString());
                break;

            case CameraShakeCutsceneActionData cameraShakeAction:
                foreach (CutsceneActionProperty row in CutsceneActionPropertyEditor.GetProperties(cameraShakeAction))
                {
                    node.AddProperty(row.Key, row.GetText(cameraShakeAction));
                }

                break;

            case AnimateTransformCutsceneActionData animateTransformAction:
                node.AddProperty("entity", animateTransformAction.EntityName ?? string.Empty);
                node.AddProperty("axes", animateTransformAction.Axes.ToString());
                node.AddProperty("at_end", animateTransformAction.AtEnd.ToString());
                foreach (VisualEffectPropertyTrack track in animateTransformAction.Tracks)
                {
                    int keyCount = track.Track.KeyCount;
                    node.AddProperty(
                        "tracks." + VisualEffectProperties.GetName(track.Property),
                        $"{keyCount.ToString(CultureInfo.InvariantCulture)} key{(keyCount == 1 ? string.Empty : "s")}, last at {FormatNumber((float)track.Track.LastKeyTime)} s");
                }

                break;

            case CameraShotCutsceneActionData cameraShotAction:
                node.AddProperty("entity", cameraShotAction.EntityName ?? string.Empty);
                node.AddProperty("wait", FormatBool(cameraShotAction.Wait));

                // ADR-0355: every row of a point the shot has, under its path (eye.target, focus.blend.curve).
                foreach (var row in CutsceneActionPropertyEditor.GetProperties(cameraShotAction))
                {
                    bool inEye = cameraShotAction.Eye != null && row.Key.StartsWith("eye.", StringComparison.Ordinal);
                    bool inFocus = cameraShotAction.Focus != null && row.Key.StartsWith("focus.", StringComparison.Ordinal);
                    if (inEye || inFocus)
                    {
                        node.AddProperty(row.Key, row.GetText(cameraShotAction));
                    }
                }

                break;

            case PlayEffectCutsceneActionData playEffectAction:
                node.AddProperty("effect", playEffectAction.EffectAssetId.ToString());
                if (!string.IsNullOrEmpty(playEffectAction.EntityName))
                {
                    node.AddProperty("entity", playEffectAction.EntityName);
                }

                if (!string.IsNullOrEmpty(playEffectAction.Bone))
                {
                    node.AddProperty("bone", playEffectAction.Bone);
                }

                node.AddProperty("follow", FormatBool(playEffectAction.Follow));
                node.AddProperty("wait", FormatBool(playEffectAction.Wait));
                break;

            case SetVisibleCutsceneActionData setVisibleAction:
                if (string.IsNullOrEmpty(setVisibleAction.Group) || !string.IsNullOrEmpty(setVisibleAction.EntityName))
                {
                    node.AddProperty("entity", setVisibleAction.EntityName ?? string.Empty);
                }

                if (!string.IsNullOrEmpty(setVisibleAction.Group))
                {
                    node.AddProperty("group", setVisibleAction.Group);
                }

                node.AddProperty("visible", setVisibleAction.Visible is { } visible ? FormatBool(visible) : string.Empty);
                break;

            case PlaySoundCutsceneActionData playSoundAction:
                // The type name stays, as for the actions that have no case here; the entity only when the sound is played at one.
                node.AddProperty("runtime_type", action.GetType().FullName ?? action.GetType().Name);
                if (!string.IsNullOrEmpty(playSoundAction.EntityName))
                {
                    node.AddProperty("entity", playSoundAction.EntityName);
                }

                // ADR-0317: the bone and the follow, each only when given, as they are saved.
                if (!string.IsNullOrEmpty(playSoundAction.Bone))
                {
                    node.AddProperty("bone", playSoundAction.Bone);
                }

                if (playSoundAction.Follow)
                {
                    node.AddProperty("follow", FormatBool(true));
                }

                // ADR-0419: the name of a held sound, only when given, as it is saved.
                if (!string.IsNullOrEmpty(playSoundAction.Name))
                {
                    node.AddProperty("name", playSoundAction.Name);
                }

                break;

            case StopSoundCutsceneActionData stopSoundAction:
                node.AddProperty("name", stopSoundAction.Name ?? string.Empty);
                node.AddProperty("fade_out_seconds", FormatNumber(stopSoundAction.FadeOutSeconds));
                break;

            case UnknownCutsceneActionData unknownAction:
                node.AddProperty("unknown_type", unknownAction.UnknownType);
                break;

            default:
                node.AddProperty("runtime_type", action.GetType().FullName ?? action.GetType().Name);
                break;
        }

        return node;
    }

    private static void AddIfGiven(CutsceneReadOnlyActionNode node, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            node.AddProperty(name, value);
        }
    }

    private static string FormatNumber(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string FormatBool(bool value) => value ? "true" : "false";

    private static string FormatColor(Microsoft.Xna.Framework.Color? color)
    {
        return color is { } value
            ? string.Create(CultureInfo.InvariantCulture, $"{value.R}, {value.G}, {value.B}, {value.A}")
            : string.Empty;
    }

    // Only when it is given, as it is saved (ADR-0544).
    private static void AddRandomExtraSeconds(CutsceneReadOnlyActionNode node, float value)
    {
        if (value != 0f)
        {
            node.AddProperty("random_extra_seconds", FormatNumber(value));
        }
    }

    private static void AddChildren(CutsceneReadOnlyActionNode node, List<CutsceneActionData> actions, string path)
    {
        for (int index = 0; index < actions.Count; index++)
        {
            node.AddChild(BuildAction(actions[index], $"{path}.actions[{index}]"));
        }
    }

    /// <summary>A point of a FollowPath: <c>0.5 s at 1, 0, 0  event step: left</c>; "?" for a field the file left out.</summary>
    private static string FormatPathPoint(FollowPathPoint point)
    {
        if (point == null)
        {
            return "?";
        }

        string time = point.Time is { } seconds ? FormatNumber(seconds) : "?";
        string position = point.Position is { } value ? FormatVector3(value) : "?";
        string text = $"{time} s at {position}";
        if (point.Event != null)
        {
            text += point.Event.Payload == null
                ? $"  event {point.Event.Name}"
                : $"  event {point.Event.Name}: {point.Event.Payload}";
        }

        return text;
    }

    private static string FormatVector3(Microsoft.Xna.Framework.Vector3 value)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{value.X:0.###}, {value.Y:0.###}, {value.Z:0.###}");
    }

    private static IReadOnlyList<CutsceneValidationMessage> CopyValidationMessages(IReadOnlyList<CutsceneValidationMessage> messages)
    {
        if (messages.Count == 0)
        {
            return Array.Empty<CutsceneValidationMessage>();
        }

        var copy = new CutsceneValidationMessage[messages.Count];
        for (int index = 0; index < messages.Count; index++)
        {
            copy[index] = messages[index];
        }

        return copy;
    }

    private static IReadOnlyList<CutsceneReadOnlyCoroutineInfo> CopyActiveCoroutines(IReadOnlyList<CoroutineDebugInfo> activeCoroutines)
    {
        if (activeCoroutines.Count == 0)
        {
            return Array.Empty<CutsceneReadOnlyCoroutineInfo>();
        }

        var copy = new CutsceneReadOnlyCoroutineInfo[activeCoroutines.Count];
        for (int index = 0; index < activeCoroutines.Count; index++)
        {
            var coroutine = activeCoroutines[index];
            copy[index] = new CutsceneReadOnlyCoroutineInfo(
                coroutine.Id,
                coroutine.Name,
                coroutine.OwnerName,
                coroutine.CurrentInstruction,
                coroutine.State,
                coroutine.IsPaused,
                coroutine.RemainingTime);
        }

        return copy;
    }
}