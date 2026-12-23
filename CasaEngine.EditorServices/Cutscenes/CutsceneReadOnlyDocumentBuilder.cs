using System.Globalization;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scripting.Coroutines;

namespace CasaEngine.EditorServices.Cutscenes;

public static class CutsceneReadOnlyDocumentBuilder
{
    public static CutsceneReadOnlyDocument Build(CutsceneAsset asset, CutsceneDebugSnapshot? runtimeSnapshot = null)
    {
        ArgumentNullException.ThrowIfNull(asset);

        var validationResult = asset.Validate();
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

    private static CutsceneReadOnlyActionNode BuildAction(CutsceneActionData action, string path)
    {
        var node = new CutsceneReadOnlyActionNode(action.Type, path);

        switch (action)
        {
            case WaitCutsceneActionData waitAction:
                node.AddProperty("seconds", waitAction.Seconds.ToString("0.###", CultureInfo.InvariantCulture));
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
                node.AddProperty("children", atAction.Actions.Count.ToString(CultureInfo.InvariantCulture));
                AddChildren(node, atAction.Actions, path);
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

#pragma warning disable CS0618 // ADR-0341: the engine still reads, writes and runs the deprecated frame actions.
            case WaitFramesCutsceneActionData waitFramesAction:
                AddFrames(node, waitFramesAction.Frames);
                break;

            case FadeScreenFramesCutsceneActionData fadeFramesAction:
#pragma warning restore CS0618
                node.AddProperty("from", FormatColor(fadeFramesAction.From));
                node.AddProperty("to", FormatColor(fadeFramesAction.To));
                AddFrames(node, fadeFramesAction.Frames);
                node.AddProperty("layer", fadeFramesAction.Layer?.ToString() ?? string.Empty);
                node.AddProperty("blend_mode", fadeFramesAction.BlendMode?.ToString() ?? string.Empty);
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
                break;

            case StartCameraTrackCutsceneActionData startCameraTrackAction:
                node.AddProperty("entity", startCameraTrackAction.EntityName ?? string.Empty);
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
                break;

            // The points are shown here, read-only, one line each: they are edited in the file (ADR-0355).
            case FollowPathCutsceneActionData followPathAction:
                node.AddProperty("entity", followPathAction.EntityName ?? string.Empty);
                node.AddProperty("points", followPathAction.Points.Count.ToString(CultureInfo.InvariantCulture));
                node.AddProperty("seconds", FormatNumber(followPathAction.GetDurationSeconds()));
                node.AddProperty("orient", (followPathAction.Orient ?? FollowPathOrientation.None).ToString());
                node.AddProperty("yaw_offset_degrees", FormatNumber(followPathAction.YawOffsetDegrees ?? 0f));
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

    private static string FormatNumber(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string FormatBool(bool value) => value ? "true" : "false";

    private static void AddFrames(CutsceneReadOnlyActionNode node, int? frames)
    {
        node.AddProperty("frames", frames?.ToString(CultureInfo.InvariantCulture) ?? string.Empty);
    }

    private static string FormatColor(Microsoft.Xna.Framework.Color? color)
    {
        return color is { } value
            ? string.Create(CultureInfo.InvariantCulture, $"{value.R}, {value.G}, {value.B}, {value.A}")
            : string.Empty;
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