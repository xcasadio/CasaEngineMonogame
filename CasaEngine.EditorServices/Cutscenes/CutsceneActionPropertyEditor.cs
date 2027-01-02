using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.CameraShakes;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The editable properties of every cutscene action type. The source of truth is <c>SaveAction</c> in
/// <c>CutsceneAssetJsonSerializer</c>: each field it writes, under its JSON key, <c>type</c> and <c>actions</c> excepted.
/// The service does not touch <c>FormatErrors</c>; the command that sets a property does.
/// </summary>
public static class CutsceneActionPropertyEditor
{
    private static readonly CutsceneActionProperty[] NoProperties = [];

    /// <summary>
    /// The action types that have no editable property: their only field is the list of children, which is the
    /// structure of the tree. An action of an unknown type is exempt too (<see cref="IsExempt"/>).
    /// </summary>
    public static readonly IReadOnlyList<string> ExemptActionTypes = [CutsceneActionTypes.Sequence, CutsceneActionTypes.Parallel, CutsceneActionTypes.RandomChoice];

    private static readonly Dictionary<string, CutsceneActionProperty[]> PropertiesByType = BuildProperties();

    /// <summary>
    /// The weight of a direct child of a <c>RandomChoice</c> (ADR-0544). It comes with the place of the action, whatever its type,
    /// so <see cref="GetProperties(CutsceneActionData)"/> does not list it.
    /// </summary>
    public static CutsceneActionProperty Weight { get; } =
        Number<CutsceneActionData>("weight", a => a.Weight, (a, v) => a.Weight = v).Within(0).OmittedAtDefault();

    /// <summary>The editable properties of an action, in the order the serializer writes them.</summary>
    public static IReadOnlyList<CutsceneActionProperty> GetProperties(CutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return action is UnknownCutsceneActionData ? NoProperties : GetProperties(action.Type);
    }

    /// <summary>The editable properties of an action type; empty for an exempt or an unknown type.</summary>
    public static IReadOnlyList<CutsceneActionProperty> GetProperties(string actionType)
    {
        ArgumentNullException.ThrowIfNull(actionType);
        return PropertiesByType.TryGetValue(actionType, out var properties) ? properties : NoProperties;
    }

    /// <summary>True for the actions that have no editable property by design: Sequence, Parallel, RandomChoice and unknown actions.</summary>
    public static bool IsExempt(CutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return action is UnknownCutsceneActionData || ExemptActionTypes.Contains(action.Type);
    }

    /// <summary>The property of an action under a JSON key, or null.</summary>
    public static CutsceneActionProperty? FindProperty(CutsceneActionData action, string key)
    {
        var properties = GetProperties(action);
        for (int index = 0; index < properties.Count; index++)
        {
            if (string.Equals(properties[index].Key, key, StringComparison.Ordinal))
            {
                return properties[index];
            }
        }

        return null;
    }

    /// <summary>
    /// The <c>FormatErrors</c> dictionary of the action classes that carry one, keyed by JSON key; null for the others.
    /// </summary>
    public static Dictionary<string, string>? GetFormatErrors(CutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return action switch
        {
            PlaySoundCutsceneActionData playSound => playSound.FormatErrors,
            StopSoundCutsceneActionData stopSound => stopSound.FormatErrors,
            PlayMusicCutsceneActionData playMusic => playMusic.FormatErrors,
            FadeScreenCutsceneActionData fadeScreen => fadeScreen.FormatErrors,
            ShowSpriteCutsceneActionData showSprite => showSprite.FormatErrors,
            HideSpriteCutsceneActionData hideSprite => hideSprite.FormatErrors,
            PlayVideoSpriteCutsceneActionData playVideoSprite => playVideoSprite.FormatErrors,
            StartVideoSpriteCutsceneActionData startVideoSprite => startVideoSprite.FormatErrors,
            PlayCameraTrackCutsceneActionData playCameraTrack => playCameraTrack.FormatErrors,
            StartCameraTrackCutsceneActionData startCameraTrack => startCameraTrack.FormatErrors,
            MoveSpriteCutsceneActionData moveSprite => moveSprite.FormatErrors,
            TintSpriteCutsceneActionData tintSprite => tintSprite.FormatErrors,
            ScrollLayerCutsceneActionData scrollLayer => scrollLayer.FormatErrors,
            RepeatCutsceneActionData repeat => repeat.FormatErrors,
            AtCutsceneActionData at => at.FormatErrors,
            WaitCutsceneActionData wait => wait.FormatErrors,
            ExitOnInputCutsceneActionData exitOnInput => exitOnInput.FormatErrors,
            EventCutsceneActionData eventAction => eventAction.FormatErrors,
            WaitSignalCutsceneActionData waitSignal => waitSignal.FormatErrors,
            ShowDialogueCutsceneActionData showDialogue => showDialogue.FormatErrors,
            CloseDialogueCutsceneActionData closeDialogue => closeDialogue.FormatErrors,
            PlayClipCutsceneActionData playClip => playClip.FormatErrors,
            FaceEntityCutsceneActionData faceEntity => faceEntity.FormatErrors,
            MoveRelativeCutsceneActionData moveRelative => moveRelative.FormatErrors,
            MoveByCutsceneActionData moveBy => moveBy.FormatErrors,
            FollowPathCutsceneActionData followPath => followPath.FormatErrors,
            RestoreTransformCutsceneActionData restoreTransform => restoreTransform.FormatErrors,
            SetVisibleCutsceneActionData setVisible => setVisible.FormatErrors,
            FadeEntityCutsceneActionData fadeEntity => fadeEntity.FormatErrors,
            SetTextureFlipbookCutsceneActionData setTextureFlipbook => setTextureFlipbook.FormatErrors,
            CameraShotCutsceneActionData cameraShot => cameraShot.FormatErrors,
            PlayEffectCutsceneActionData playEffect => playEffect.FormatErrors,
            TintGroupCutsceneActionData tintGroup => tintGroup.FormatErrors,
            AnimateTransformCutsceneActionData animateTransform => animateTransform.FormatErrors,
            CameraShakeCutsceneActionData cameraShake => cameraShake.FormatErrors,
            SetParticleParameterCutsceneActionData particleParameter => particleParameter.FormatErrors,
            _ => null,
        };
    }

    private static Dictionary<string, CutsceneActionProperty[]> BuildProperties()
    {
        return new Dictionary<string, CutsceneActionProperty[]>(StringComparer.Ordinal)
        {
            [CutsceneActionTypes.Wait] =
            [
                Number<WaitCutsceneActionData>("seconds", a => a.Seconds, (a, v) => a.Seconds = v).Within(0),
                Number<WaitCutsceneActionData>("random_extra_seconds", a => a.RandomExtraSeconds, (a, v) => a.RandomExtraSeconds = v).Within(0).OmittedAtDefault(),
            ],
            [CutsceneActionTypes.At] =
            [
                Number<AtCutsceneActionData>("seconds", a => a.Seconds, (a, v) => a.Seconds = v).Within(0),
                Number<AtCutsceneActionData>("random_extra_seconds", a => a.RandomExtraSeconds, (a, v) => a.RandomExtraSeconds = v).Within(0).OmittedAtDefault(),
            ],
            [CutsceneActionTypes.MoveTo] =
            [
                Text<MoveToCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Vector<MoveToCutsceneActionData>("destination", a => a.Destination, (a, v) => a.Destination = v),
                Number<MoveToCutsceneActionData>("stopping_distance", a => a.StoppingDistance, (a, v) => a.StoppingDistance = v).Within(0),
                Number<MoveToCutsceneActionData>("timeout_seconds", a => a.TimeoutSeconds, (a, v) => a.TimeoutSeconds = v).Within(0),
            ],
            [CutsceneActionTypes.NavigateTo] =
            [
                Text<NavigateToCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Vector<NavigateToCutsceneActionData>("destination", a => a.Destination, (a, v) => a.Destination = v),
                Number<NavigateToCutsceneActionData>("stopping_distance", a => a.StoppingDistance, (a, v) => a.StoppingDistance = v).Within(0),
                Number<NavigateToCutsceneActionData>("timeout_seconds", a => a.TimeoutSeconds, (a, v) => a.TimeoutSeconds = v).Within(0),
            ],
            [CutsceneActionTypes.Repeat] =
            [
                NullableInteger<RepeatCutsceneActionData>("count", a => a.Count, (a, v) => a.Count = v).Within(0),
            ],
            [CutsceneActionTypes.PlaySound] =
            [
                Identifier<PlaySoundCutsceneActionData>("sound_asset_id", a => a.SoundAssetId, (a, v) => a.SoundAssetId = v).Means(CutsceneActionPropertySemantic.Sound),
                Number<PlaySoundCutsceneActionData>("volume", a => a.Volume, (a, v) => a.Volume = v).Within(0, 1),
                Text<PlaySoundCutsceneActionData>("bus_name", a => a.BusName, (a, v) => a.BusName = v),
                Text<PlaySoundCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Text<PlaySoundCutsceneActionData>("bone", a => a.Bone, (a, v) => a.Bone = v).JointOf("entity"),
                Flag<PlaySoundCutsceneActionData>("follow", a => a.Follow, (a, v) => a.Follow = v),
                Choice<PlaySoundCutsceneActionData, CutsceneAudioLifetime>("lifetime", a => a.Lifetime, (a, v) => a.Lifetime = v),
                Text<PlaySoundCutsceneActionData>("name", a => a.Name, (a, v) => a.Name = v),
            ],
            [CutsceneActionTypes.StopSound] =
            [
                Text<StopSoundCutsceneActionData>("name", a => a.Name, (a, v) => a.Name = v),
                Number<StopSoundCutsceneActionData>("fade_out_seconds", a => a.FadeOutSeconds, (a, v) => a.FadeOutSeconds = v).Within(0),
            ],
            [CutsceneActionTypes.PlayMusic] =
            [
                Identifier<PlayMusicCutsceneActionData>("sound_asset_id", a => a.SoundAssetId, (a, v) => a.SoundAssetId = v).Means(CutsceneActionPropertySemantic.Sound),
                Number<PlayMusicCutsceneActionData>("fade_in_seconds", a => a.FadeInSeconds, (a, v) => a.FadeInSeconds = v).Within(0),
                Flag<PlayMusicCutsceneActionData>("crossfade", a => a.Crossfade, (a, v) => a.Crossfade = v),
                Choice<PlayMusicCutsceneActionData, CutsceneAudioLifetime>("lifetime", a => a.Lifetime, (a, v) => a.Lifetime = v),
            ],
            [CutsceneActionTypes.StopMusic] =
            [
                Number<StopMusicCutsceneActionData>("fade_out_seconds", a => a.FadeOutSeconds, (a, v) => a.FadeOutSeconds = v).Within(0),
            ],
            [CutsceneActionTypes.FadeMusic] =
            [
                Number<FadeMusicCutsceneActionData>("target_volume", a => a.TargetVolume, (a, v) => a.TargetVolume = v).Within(0, 1),
                Number<FadeMusicCutsceneActionData>("duration_seconds", a => a.DurationSeconds, (a, v) => a.DurationSeconds = v).Within(0),
            ],
            [CutsceneActionTypes.FadeScreen] =
            [
                // Editing a channel asks for the colour-only form; editing a key of the explicit form (ADR-0340) leaves it,
                // so that the save writes no r, g, b next to from and to.
                Channel<FadeScreenCutsceneActionData>("r", a => a.R, (a, v) => { a.R = v; a.HasColourChannels = true; }),
                Channel<FadeScreenCutsceneActionData>("g", a => a.G, (a, v) => { a.G = v; a.HasColourChannels = true; }),
                Channel<FadeScreenCutsceneActionData>("b", a => a.B, (a, v) => { a.B = v; a.HasColourChannels = true; }),
                Number<FadeScreenCutsceneActionData>("duration_seconds", a => a.DurationSeconds, (a, v) => a.DurationSeconds = v).Within(0),
                Choice<FadeScreenCutsceneActionData, SpriteBlendMode>("blend_mode", a => a.BlendMode, (a, v) => a.BlendMode = v),
                NullableColor<FadeScreenCutsceneActionData>("from", a => a.From, (a, v) => { a.From = v; a.HasColourChannels = false; }),
                NullableColor<FadeScreenCutsceneActionData>("to", a => a.To, (a, v) => { a.To = v; a.HasColourChannels = false; }),
                NullableChoice<FadeScreenCutsceneActionData, ScreenEffectLayer>("layer", a => a.Layer, (a, v) => { a.Layer = v; a.HasColourChannels = false; }),
                NullableInteger<FadeScreenCutsceneActionData>("sort_order", a => a.SortOrder, (a, v) => { a.SortOrder = v; a.HasColourChannels = false; }),
                NullableChoice<FadeScreenCutsceneActionData, ScreenWipeEdge>("wipe_edge", a => a.WipeEdge, (a, v) => { a.WipeEdge = v; a.HasColourChannels = false; }),
                NullableNumber<FadeScreenCutsceneActionData>("wipe_from", a => a.WipeFrom, (a, v) => { a.WipeFrom = v; a.HasColourChannels = false; }).Within(0, 1),
                NullableNumber<FadeScreenCutsceneActionData>("wipe_to", a => a.WipeTo, (a, v) => { a.WipeTo = v; a.HasColourChannels = false; }).Within(0, 1),
                // The keys of a transition through a mask (ADR-0343) belong to the explicit form too. An empty mask is no
                // mask: the save then writes no mask key, rather than an empty one that the loader refuses.
                Text<FadeScreenCutsceneActionData>("mask", a => a.Mask ?? string.Empty, (a, v) => { a.Mask = string.IsNullOrEmpty(v) ? null : v; a.HasColourChannels = false; }).Means(CutsceneActionPropertySemantic.Texture),
                NullableNumber<FadeScreenCutsceneActionData>("mask_from", a => a.MaskFrom, (a, v) => { a.MaskFrom = v; a.HasColourChannels = false; }).Within(0, 1),
                NullableNumber<FadeScreenCutsceneActionData>("mask_to", a => a.MaskTo, (a, v) => { a.MaskTo = v; a.HasColourChannels = false; }).Within(0, 1),
                NullableNumber<FadeScreenCutsceneActionData>("mask_softness", a => a.MaskSoftness, (a, v) => { a.MaskSoftness = v; a.HasColourChannels = false; }).Within(0, 1),
                NullableFlag<FadeScreenCutsceneActionData>("mask_invert", a => a.MaskInvert, (a, v) => { a.MaskInvert = v; a.HasColourChannels = false; }),
            ],
            [CutsceneActionTypes.OpenScreen] =
            [
                Text<OpenScreenCutsceneActionData>("target", a => a.Target, (a, v) => a.Target = v).Means(CutsceneActionPropertySemantic.Screen),
            ],
            [CutsceneActionTypes.PlayVideo] =
            [
                Text<PlayVideoCutsceneActionData>("target", a => a.Target, (a, v) => a.Target = v).Means(CutsceneActionPropertySemantic.Screen),
            ],
            [CutsceneActionTypes.ChangeWorld] =
            [
                Text<ChangeWorldCutsceneActionData>("target", a => a.Target, (a, v) => a.Target = v).Means(CutsceneActionPropertySemantic.World),
            ],
            [CutsceneActionTypes.ShowSprite] =
            [
                Text<ShowSpriteCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Text<ShowSpriteCutsceneActionData>("sprite", a => a.Sprite, (a, v) => a.Sprite = v).Means(CutsceneActionPropertySemantic.Sprite),
                NullableNumber<ShowSpriteCutsceneActionData>("x", a => a.X, (a, v) => a.X = v),
                NullableNumber<ShowSpriteCutsceneActionData>("y", a => a.Y, (a, v) => a.Y = v),
                NullableColor<ShowSpriteCutsceneActionData>("color", a => a.Color, (a, v) => a.Color = v),
                NullableChoice<ShowSpriteCutsceneActionData, SpriteBlendMode>("blend_mode", a => a.BlendMode, (a, v) => a.BlendMode = v),
            ],
            [CutsceneActionTypes.HideSprite] =
            [
                Text<HideSpriteCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
            ],
            [CutsceneActionTypes.PlayVideoSprite] =
            [
                Text<PlayVideoSpriteCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
            ],
            [CutsceneActionTypes.StartVideoSprite] =
            [
                Text<StartVideoSpriteCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
            ],
            [CutsceneActionTypes.PlayCameraTrack] =
            [
                Text<PlayCameraTrackCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Text<PlayCameraTrackCutsceneActionData>("track", a => a.TrackName, (a, v) => a.TrackName = v).Means(CutsceneActionPropertySemantic.CameraTrack),
                Text<PlayCameraTrackCutsceneActionData>("follow", a => a.FollowName, (a, v) => a.FollowName = v).Means(CutsceneActionPropertySemantic.Entity),
                Text<PlayCameraTrackCutsceneActionData>("bone", a => a.Bone, (a, v) => a.Bone = v).JointOf("follow"),
            ],
            [CutsceneActionTypes.StartCameraTrack] =
            [
                Text<StartCameraTrackCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Text<StartCameraTrackCutsceneActionData>("track", a => a.TrackName, (a, v) => a.TrackName = v).Means(CutsceneActionPropertySemantic.CameraTrack),
            ],
            [CutsceneActionTypes.MoveSprite] =
            [
                Text<MoveSpriteCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                NullableNumber<MoveSpriteCutsceneActionData>("x", a => a.X, (a, v) => a.X = v),
                NullableNumber<MoveSpriteCutsceneActionData>("y", a => a.Y, (a, v) => a.Y = v),
                NullableNumber<MoveSpriteCutsceneActionData>("speed", a => a.Speed, (a, v) => a.Speed = v).Within(0, null, true),
            ],
            [CutsceneActionTypes.TintSprite] =
            [
                Text<TintSpriteCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                NullableColor<TintSpriteCutsceneActionData>("color", a => a.Color, (a, v) => a.Color = v),
                NullableNumber<TintSpriteCutsceneActionData>("duration", a => a.Duration, (a, v) => a.Duration = v).Within(0),
            ],
            [CutsceneActionTypes.ScrollLayer] =
            [
                Text<ScrollLayerCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                NullableVector2<ScrollLayerCutsceneActionData>("speed", a => a.Speed, (a, v) => a.Speed = v),
                Number<ScrollLayerCutsceneActionData>("duration", a => a.Duration, (a, v) => a.Duration = v).Within(0),
            ],
            [CutsceneActionTypes.WaitSignal] =
            [
                Text<WaitSignalCutsceneActionData>("name", a => a.Name, (a, v) => a.Name = v),
                NullableNumber<WaitSignalCutsceneActionData>("timeout_seconds", a => a.TimeoutSeconds, (a, v) => a.TimeoutSeconds = v).Within(0, null, true),
            ],
            [CutsceneActionTypes.Event] =
            [
                Text<EventCutsceneActionData>("name", a => a.Name, (a, v) => a.Name = v),
                Text<EventCutsceneActionData>("payload", a => a.Payload, (a, v) => a.Payload = v),
            ],
            [CutsceneActionTypes.PlayClip] =
            [
                Text<PlayClipCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Text<PlayClipCutsceneActionData>("clip", a => a.Clip, (a, v) => a.Clip = v),
                Flag<PlayClipCutsceneActionData>("loop", a => a.Loop, (a, v) => a.Loop = v),
                Choice<PlayClipCutsceneActionData, PlayClipWait>("wait", a => a.Wait, (a, v) => a.Wait = v),
                Flag<PlayClipCutsceneActionData>("hold", a => a.Hold, (a, v) => a.Hold = v),
                Number<PlayClipCutsceneActionData>("speed", a => a.Speed, (a, v) => a.Speed = v).Within(0, null, true),
                Number<PlayClipCutsceneActionData>("fade_seconds", a => a.FadeSeconds, (a, v) => a.FadeSeconds = v).Within(0),
                Number<PlayClipCutsceneActionData>("start_seconds", a => a.StartSeconds, (a, v) => a.StartSeconds = v).Within(0),
                Text<PlayClipCutsceneActionData>("start_seconds_add", a => a.StartSecondsAddParameter, (a, v) => a.StartSecondsAddParameter = v),
            ],
            [CutsceneActionTypes.FaceEntity] =
            [
                Text<FaceEntityCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Text<FaceEntityCutsceneActionData>("toward", a => a.TowardName, (a, v) => a.TowardName = v).Means(CutsceneActionPropertySemantic.Entity),
                Number<FaceEntityCutsceneActionData>("seconds", a => a.Seconds, (a, v) => a.Seconds = v).Within(0),
                Number<FaceEntityCutsceneActionData>("yaw_offset_degrees", a => a.YawOffsetDegrees, (a, v) => a.YawOffsetDegrees = v),
            ],
            [CutsceneActionTypes.MoveRelative] =
            [
                Text<MoveRelativeCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Text<MoveRelativeCutsceneActionData>("toward", a => a.TowardName, (a, v) => a.TowardName = v).Means(CutsceneActionPropertySemantic.Entity),
                Number<MoveRelativeCutsceneActionData>("stop_distance", a => a.StopDistance, (a, v) => a.StopDistance = v).Within(0),
                Text<MoveRelativeCutsceneActionData>("stop_distance_add", a => a.StopDistanceAddParameter, (a, v) => a.StopDistanceAddParameter = v),
                Number<MoveRelativeCutsceneActionData>("seconds", a => a.Seconds, (a, v) => a.Seconds = v).Within(0),
                Flag<MoveRelativeCutsceneActionData>("keep_height", a => a.KeepHeight, (a, v) => a.KeepHeight = v),
            ],
            [CutsceneActionTypes.MoveBy] =
            [
                Text<MoveByCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Vector<MoveByCutsceneActionData>("offset", a => a.Offset, (a, v) => a.Offset = v),
                Number<MoveByCutsceneActionData>("seconds", a => a.Seconds, (a, v) => a.Seconds = v).Within(0),
                Number<MoveByCutsceneActionData>("turn_degrees", a => a.TurnDegrees, (a, v) => a.TurnDegrees = v),
            ],
            // The points are not edited here: they are shown read-only and edited in the file (Q8 of the change).
            [CutsceneActionTypes.FollowPath] =
            [
                Text<FollowPathCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                NullableNumber<FollowPathCutsceneActionData>("seconds", a => a.Seconds, (a, v) => a.Seconds = v).Within(0),
                NullableChoice<FollowPathCutsceneActionData, FollowPathOrientation>("orient", a => a.Orient, (a, v) => a.Orient = v),
                NullableNumber<FollowPathCutsceneActionData>("yaw_offset_degrees", a => a.YawOffsetDegrees, (a, v) => a.YawOffsetDegrees = v),
                Choice<FollowPathCutsceneActionData, FollowPathShape>("shape", a => a.Shape, (a, v) => a.Shape = v).OmittedAtDefault(),
                Choice<FollowPathCutsceneActionData, FollowPathEase>("ease", a => a.Ease, (a, v) => a.Ease = v).OmittedAtDefault(),
                Number<FollowPathCutsceneActionData>("turn_seconds", a => a.TurnSeconds, (a, v) => a.TurnSeconds = v).Within(0).OmittedAtDefault(),
            ],
            [CutsceneActionTypes.RestoreTransform] =
            [
                Text<RestoreTransformCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Flag<RestoreTransformCutsceneActionData>("position", a => a.Position, (a, v) => a.Position = v),
                Flag<RestoreTransformCutsceneActionData>("rotation", a => a.Rotation, (a, v) => a.Rotation = v),
                Number<RestoreTransformCutsceneActionData>("seconds", a => a.Seconds, (a, v) => a.Seconds = v).Within(0),
            ],
            [CutsceneActionTypes.SetVisible] =
            [
                Text<SetVisibleCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Text<SetVisibleCutsceneActionData>("group", a => a.Group, (a, v) => a.Group = v),
                NullableFlag<SetVisibleCutsceneActionData>("visible", a => a.Visible, (a, v) => a.Visible = v),
            ],
            [CutsceneActionTypes.CameraShot] = BuildCameraShotProperties(),
            [CutsceneActionTypes.CameraShake] =
            [
                Text<CameraShakeCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Number<CameraShakeCutsceneActionData>("seconds", a => a.Seconds, (a, v) => a.Seconds = v).Within(0, isMinimumExclusive: true),
                Vector<CameraShakeCutsceneActionData>("position_amplitude", a => a.PositionAmplitude, (a, v) => a.PositionAmplitude = v).OmittedAtDefault(),
                Vector<CameraShakeCutsceneActionData>("rotation_amplitude_degrees", a => a.RotationAmplitudeDegrees, (a, v) => a.RotationAmplitudeDegrees = v).OmittedAtDefault(),
                Number<CameraShakeCutsceneActionData>("frequency", a => a.Frequency, (a, v) => a.Frequency = v).Within(0, isMinimumExclusive: true),
                Choice<CameraShakeCutsceneActionData, CameraShakeWaveform>("waveform", a => a.Waveform, (a, v) => a.Waveform = v).OmittedAtDefault(),
                Integer<CameraShakeCutsceneActionData>("seed", a => a.Seed, (a, v) => a.Seed = v).OmittedAtDefault(),
                Number<CameraShakeCutsceneActionData>("fade_in_seconds", a => a.FadeInSeconds, (a, v) => a.FadeInSeconds = v).Within(0).OmittedAtDefault(),
                NullableNumber<CameraShakeCutsceneActionData>("half_life_seconds", a => a.HalfLifeSeconds, (a, v) => a.HalfLifeSeconds = v).Within(0, isMinimumExclusive: true),
                Number<CameraShakeCutsceneActionData>("fade_out_seconds", a => a.FadeOutSeconds, (a, v) => a.FadeOutSeconds = v).Within(0).OmittedAtDefault(),
                Flag<CameraShakeCutsceneActionData>("wait", a => a.Wait, (a, v) => a.Wait = v).OmittedAtDefault(),
            ],
            [CutsceneActionTypes.ShowDialogue] =
            [
                Text<ShowDialogueCutsceneActionData>("box", a => a.Box, (a, v) => a.Box = v),
                Text<ShowDialogueCutsceneActionData>("text", a => a.Text, (a, v) => a.Text = v),
                Text<ShowDialogueCutsceneActionData>("dialogue", a => a.Dialogue, (a, v) => a.Dialogue = v).Means(CutsceneActionPropertySemantic.Dialogue),
                Text<ShowDialogueCutsceneActionData>("line", a => a.Line, (a, v) => a.Line = v).Means(CutsceneActionPropertySemantic.DialogueLine),
                NullableInteger<ShowDialogueCutsceneActionData>("x", a => a.X, (a, v) => a.X = v),
                NullableInteger<ShowDialogueCutsceneActionData>("y", a => a.Y, (a, v) => a.Y = v),
                NullableInteger<ShowDialogueCutsceneActionData>("width", a => a.Width, (a, v) => a.Width = v).Within(1),
                NullableInteger<ShowDialogueCutsceneActionData>("height", a => a.Height, (a, v) => a.Height = v).Within(1),
                Flag<ShowDialogueCutsceneActionData>("accepts_input", a => a.AcceptsInput, (a, v) => a.AcceptsInput = v).OmittedAtDefault(),
                Flag<ShowDialogueCutsceneActionData>("blocks_player", a => a.BlocksPlayer, (a, v) => a.BlocksPlayer = v).OmittedAtDefault(),
                NullableNumber<ShowDialogueCutsceneActionData>("characters_per_second", a => a.CharactersPerSecond, (a, v) => a.CharactersPerSecond = v).Within(0),
            ],
            [CutsceneActionTypes.CloseDialogue] =
            [
                Text<CloseDialogueCutsceneActionData>("box", a => a.Box, (a, v) => a.Box = v),
            ],
            [CutsceneActionTypes.PlayEffect] =
            [
                Identifier<PlayEffectCutsceneActionData>("effect", a => a.EffectAssetId, (a, v) => a.EffectAssetId = v).Means(CutsceneActionPropertySemantic.VisualEffect),
                Text<PlayEffectCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Text<PlayEffectCutsceneActionData>("bone", a => a.Bone, (a, v) => a.Bone = v).JointOf("entity"),
                Vector<PlayEffectCutsceneActionData>("offset", a => a.Offset, (a, v) => a.Offset = v).OmittedAtDefault(),
                Flag<PlayEffectCutsceneActionData>("follow", a => a.Follow, (a, v) => a.Follow = v).OmittedAtDefault(),
                Flag<PlayEffectCutsceneActionData>("wait", a => a.Wait, (a, v) => a.Wait = v).OmittedAtDefault(),
            ],
            [CutsceneActionTypes.FadeEntity] =
            [
                Text<FadeEntityCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                NullableNumber<FadeEntityCutsceneActionData>("opacity", a => a.Opacity, (a, v) => a.Opacity = v).Within(0, 1),
                Number<FadeEntityCutsceneActionData>("seconds", a => a.Seconds, (a, v) => a.Seconds = v).Within(0),
                NullableChoice<FadeEntityCutsceneActionData, RiggedMaterialBlendMode>("blend", a => a.Blend, (a, v) => a.Blend = v),
                NullableChoice<FadeEntityCutsceneActionData, SkinnedBlendLayering>("layering", a => a.Layering, (a, v) => a.Layering = v),
            ],
            [CutsceneActionTypes.SetParticleParameter] =
            [
                Text<SetParticleParameterCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Text<SetParticleParameterCutsceneActionData>("parameter", a => a.Parameter, (a, v) => a.Parameter = v),
                NullableNumber<SetParticleParameterCutsceneActionData>("value", a => a.Value, (a, v) => a.Value = v),
                Number<SetParticleParameterCutsceneActionData>("duration", a => a.Duration, (a, v) => a.Duration = v).Within(0),
                Flag<SetParticleParameterCutsceneActionData>("wait", a => a.Wait, (a, v) => a.Wait = v).OmittedAtDefault(),
            ],
            [CutsceneActionTypes.SetTextureFlipbook] =
            [
                Text<SetTextureFlipbookCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Text<SetTextureFlipbookCutsceneActionData>("texture", a => a.Texture, (a, v) => a.Texture = v).Means(CutsceneActionPropertySemantic.TextureFlipbook),
                Text<SetTextureFlipbookCutsceneActionData>("image", a => a.Image, (a, v) => a.Image = v).Means(CutsceneActionPropertySemantic.TextureFlipbookImage),
                Flag<SetTextureFlipbookCutsceneActionData>("play", a => a.Play, (a, v) => a.Play = v).OmittedAtDefault(),
            ],
            [CutsceneActionTypes.TintGroup] =
            [
                Text<TintGroupCutsceneActionData>("group", a => a.Group, (a, v) => a.Group = v),
                NullableVector<TintGroupCutsceneActionData>("color", a => a.Color, (a, v) => a.Color = v),
                NullableNumber<TintGroupCutsceneActionData>("amount", a => a.Amount, (a, v) => a.Amount = v).Within(0, 1),
                Number<TintGroupCutsceneActionData>("seconds", a => a.Seconds, (a, v) => a.Seconds = v).Within(0),
                Choice<TintGroupCutsceneActionData, CutsceneRampInterpolation>("interpolation", a => a.Interpolation, (a, v) => a.Interpolation = v).OmittedAtDefault(),
            ],
            // The tracks are not a row of text: they have their own key editor, as the children of a group have the tree.
            [CutsceneActionTypes.AnimateTransform] =
            [
                Text<AnimateTransformCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
                Choice<AnimateTransformCutsceneActionData, TransformOffsetAxes>("axes", a => a.Axes, (a, v) => a.Axes = v).OmittedAtDefault(),
                Choice<AnimateTransformCutsceneActionData, AnimateTransformEnd>("at_end", a => a.AtEnd, (a, v) => a.AtEnd = v).OmittedAtDefault(),
            ],
            [CutsceneActionTypes.ExitOnInput] =
            [
                Text<ExitOnInputCutsceneActionData>("mapping", a => a.Mapping, (a, v) => a.Mapping = v).Means(CutsceneActionPropertySemantic.ButtonsMapping),
                TextList<ExitOnInputCutsceneActionData>("inputs", a => a.Inputs).Means(CutsceneActionPropertySemantic.InputList),
                Text<ExitOnInputCutsceneActionData>("next_cutscene", a => a.NextCutscene, (a, v) => a.NextCutscene = v).Means(CutsceneActionPropertySemantic.Cutscene),
            ],
        };
    }

    /// <summary>The point of a camera shot a group of rows edits: its name in the JSON and how to read and replace it.</summary>
    private sealed record CameraShotPointSlot(
        string Name,
        Func<CameraShotCutsceneActionData, CameraShotPointData?> Get,
        Action<CameraShotCutsceneActionData, CameraShotPointData?> Set);

    /// <summary>What a row reads while its point is absent: the defaults of a new point. Never written.</summary>
    private static readonly CameraShotPointData AbsentCameraShotPoint = new();

    /// <summary>
    /// The rows of a camera shot (ADR-0355): the entity, then one row per field of the eye and of the focus under the path of its
    /// JSON key (<c>eye.target</c>, <c>eye.blend.curve</c>), then <c>wait</c>. A row writes into its point, which it creates when
    /// the point is absent; a point left with only default values is removed, which is how the eye or the focus is dropped.
    /// <c>relative_to</c> (ADR-0387) is a row of the eye only: the focus may not be relative, so the row would always be refused.
    /// </summary>
    private static CutsceneActionProperty[] BuildCameraShotProperties()
    {
        var rows = new List<CutsceneActionProperty>
        {
            Text<CameraShotCutsceneActionData>("entity", a => a.EntityName, (a, v) => a.EntityName = v).Means(CutsceneActionPropertySemantic.Entity),
        };
        AddCameraShotPointRows(rows, new CameraShotPointSlot("eye", a => a.Eye, (a, point) => a.Eye = point));
        AddCameraShotPointRows(rows, new CameraShotPointSlot("focus", a => a.Focus, (a, point) => a.Focus = point));
        rows.Add(Flag<CameraShotCutsceneActionData>("wait", a => a.Wait, (a, v) => a.Wait = v).OmittedAtDefault());
        return rows.ToArray();
    }

    private static void AddCameraShotPointRows(List<CutsceneActionProperty> rows, CameraShotPointSlot slot)
    {
        rows.Add(PointRow(slot, "position", CutsceneActionPropertyKind.Vector3, true, typeof(Vector3), point => point.Position, (point, v) => point.Position = (Vector3?)v));
        rows.Add(PointRow(slot, "target", CutsceneActionPropertyKind.String, true, typeof(string), point => point.Target ?? string.Empty, (point, v) => point.Target = NullIfEmpty(v)).Means(CutsceneActionPropertySemantic.Entity));
        rows.Add(PointListRow(slot, "targets", point => point.Targets));
        rows.Add(PointRow(slot, "bone", CutsceneActionPropertyKind.String, true, typeof(string), point => point.Bone ?? string.Empty, (point, v) => point.Bone = NullIfEmpty(v)).JointOf(slot.Name + ".target", slot.Name + ".targets"));
        if (slot.Name == "eye")
        {
            rows.Add(PointRow(slot, "relative_to", CutsceneActionPropertyKind.Enum, false, typeof(CameraShotRelativePoint), point => point.RelativeTo, (point, v) => point.RelativeTo = (CameraShotRelativePoint)v!));
        }

        rows.Add(PointRow(slot, "offset", CutsceneActionPropertyKind.Vector3, false, typeof(Vector3), point => point.Offset, (point, v) => point.Offset = (Vector3)v!));
        rows.Add(PointRow(slot, "follow", CutsceneActionPropertyKind.Boolean, false, typeof(bool), point => point.Follow, (point, v) => point.Follow = (bool)v!));
        rows.Add(PointRow(slot, "anchor_height", CutsceneActionPropertyKind.Boolean, false, typeof(bool), point => point.AnchorHeight, (point, v) => point.AnchorHeight = (bool)v!));
        rows.Add(PointListRow(slot, "offset_scale", point => point.OffsetScaleParameters));
        rows.Add(PointRow(slot, "offset_turn_degrees", CutsceneActionPropertyKind.String, true, typeof(string), point => point.OffsetTurnParameter ?? string.Empty, (point, v) => point.OffsetTurnParameter = NullIfEmpty(v)));
        rows.Add(PointListRow(slot, "offset_add", point => point.OffsetAddParameters));
        rows.Add(PointRow(slot, "orbit.degrees", CutsceneActionPropertyKind.Number, false, typeof(float), point => point.Orbit.Degrees, (point, v) => point.Orbit.Degrees = (float)v!));
        rows.Add(PointRow(slot, "orbit.radius", CutsceneActionPropertyKind.Number, false, typeof(float), point => point.Orbit.Radius, (point, v) => point.Orbit.Radius = (float)v!));
        rows.Add(PointRow(slot, "orbit.height", CutsceneActionPropertyKind.Number, false, typeof(float), point => point.Orbit.Height, (point, v) => point.Orbit.Height = (float)v!));
        rows.Add(PointRow(slot, "orbit.degrees_per_second", CutsceneActionPropertyKind.Number, false, typeof(float), point => point.Orbit.DegreesPerSecond, (point, v) => point.Orbit.DegreesPerSecond = (float)v!));
        rows.Add(PointRow(slot, "orbit.radius_per_second", CutsceneActionPropertyKind.Number, false, typeof(float), point => point.Orbit.RadiusPerSecond, (point, v) => point.Orbit.RadiusPerSecond = (float)v!));
        rows.Add(PointRow(slot, "orbit.height_per_second", CutsceneActionPropertyKind.Number, false, typeof(float), point => point.Orbit.HeightPerSecond, (point, v) => point.Orbit.HeightPerSecond = (float)v!));
        rows.Add(PointRow(slot, "orbit.seconds", CutsceneActionPropertyKind.Number, false, typeof(float), point => point.Orbit.Seconds, (point, v) => point.Orbit.Seconds = (float)v!).Within(0));
        rows.Add(PointRow(slot, "orbit.hold_at_end", CutsceneActionPropertyKind.Boolean, false, typeof(bool), point => point.Orbit.HoldAtEnd, (point, v) => point.Orbit.HoldAtEnd = (bool)v!));
        rows.Add(PointRow(slot, "blend.curve", CutsceneActionPropertyKind.Enum, false, typeof(CameraShotCurve), point => point.Transition.Curve, (point, v) => point.Transition.Curve = (CameraShotCurve)v!));
        rows.Add(PointRow(slot, "blend.seconds", CutsceneActionPropertyKind.Number, false, typeof(float), point => point.Transition.Seconds, (point, v) => point.Transition.Seconds = (float)v!).Within(0));
        rows.Add(PointRow(slot, "blend.half_life_seconds", CutsceneActionPropertyKind.Number, false, typeof(float), point => point.Transition.HalfLifeSeconds, (point, v) => point.Transition.HalfLifeSeconds = (float)v!));
        rows.Add(PointRow(slot, "blend.tolerance", CutsceneActionPropertyKind.Number, false, typeof(float), point => point.Transition.Tolerance, (point, v) => point.Transition.Tolerance = (float)v!).Within(0));
    }

    private static CutsceneActionProperty PointRow(
        CameraShotPointSlot slot,
        string field,
        CutsceneActionPropertyKind kind,
        bool isNullable,
        Type valueType,
        Func<CameraShotPointData, object?> read,
        Action<CameraShotPointData, object?> write)
        => new CutsceneActionProperty(
            $"{slot.Name}.{field}",
            kind,
            isNullable,
            valueType,
            a => read(slot.Get((CameraShotCutsceneActionData)a) ?? AbsentCameraShotPoint),
            (a, v) => WriteCameraShotPoint((CameraShotCutsceneActionData)a, slot, point => write(point, v)))
            .OmittedAtDefault();

    /// <summary>A list row: reading copies the list, writing replaces its content from a copy.</summary>
    private static CutsceneActionProperty PointListRow(CameraShotPointSlot slot, string field, Func<CameraShotPointData, List<string>> list)
        => new CutsceneActionProperty(
            $"{slot.Name}.{field}",
            CutsceneActionPropertyKind.StringList,
            false,
            typeof(List<string>),
            a => new List<string>(list(slot.Get((CameraShotCutsceneActionData)a) ?? AbsentCameraShotPoint)),
            (a, v) =>
            {
                var copy = new List<string>((IEnumerable<string>)v!);
                WriteCameraShotPoint((CameraShotCutsceneActionData)a, slot, point =>
                {
                    var target = list(point);
                    target.Clear();
                    target.AddRange(copy);
                });
            })
            .OmittedAtDefault();

    private static string? NullIfEmpty(object? value) => value is string { Length: > 0 } text ? text : null;

    private static void WriteCameraShotPoint(CameraShotCutsceneActionData action, CameraShotPointSlot slot, Action<CameraShotPointData> write)
    {
        var point = slot.Get(action) ?? new CameraShotPointData();
        write(point);
        slot.Set(action, IsDefaultCameraShotPoint(point) ? null : point);
    }

    private static bool IsDefaultCameraShotPoint(CameraShotPointData point)
        => point.Position == null
           && point.Target == null
           && point.Bone == null
           && point.Targets.Count == 0
           && point.RelativeTo == CameraShotRelativePoint.None
           && point.Offset == Vector3.Zero
           && point.Follow
           && point.AnchorHeight
           && point.Orbit.IsDefault
           && point.OffsetScaleParameters.Count == 0
           && point.OffsetTurnParameter == null
           && point.OffsetAddParameters.Count == 0
           && point.Transition.Curve == CameraShotCurve.Cut
           && point.Transition.Seconds == 0f
           && point.Transition.HalfLifeSeconds == 0f
           && point.Transition.Tolerance == CameraShotBlend.DefaultTolerance;

    private static CutsceneActionProperty Number<TAction>(string key, Func<TAction, float> get, Action<TAction, float> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.Number, false, typeof(float), a => get((TAction)a), (a, v) => set((TAction)a, (float)v!));

    private static CutsceneActionProperty NullableNumber<TAction>(string key, Func<TAction, float?> get, Action<TAction, float?> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.Number, true, typeof(float), a => get((TAction)a), (a, v) => set((TAction)a, (float?)v));

    private static CutsceneActionProperty Integer<TAction>(string key, Func<TAction, int> get, Action<TAction, int> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.Integer, false, typeof(int), a => get((TAction)a), (a, v) => set((TAction)a, (int)v!));

    private static CutsceneActionProperty NullableInteger<TAction>(string key, Func<TAction, int?> get, Action<TAction, int?> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.Integer, true, typeof(int), a => get((TAction)a), (a, v) => set((TAction)a, (int?)v));

    private static CutsceneActionProperty Channel<TAction>(string key, Func<TAction, byte> get, Action<TAction, byte> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.Byte, false, typeof(byte), a => get((TAction)a), (a, v) => set((TAction)a, (byte)v!));

    private static CutsceneActionProperty Flag<TAction>(string key, Func<TAction, bool> get, Action<TAction, bool> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.Boolean, false, typeof(bool), a => get((TAction)a), (a, v) => set((TAction)a, (bool)v!));

    private static CutsceneActionProperty NullableFlag<TAction>(string key, Func<TAction, bool?> get, Action<TAction, bool?> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.Boolean, true, typeof(bool), a => get((TAction)a), (a, v) => set((TAction)a, (bool?)v));

    private static CutsceneActionProperty Identifier<TAction>(string key, Func<TAction, Guid> get, Action<TAction, Guid> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.Guid, false, typeof(Guid), a => get((TAction)a), (a, v) => set((TAction)a, (Guid)v!));

    private static CutsceneActionProperty NullableColor<TAction>(string key, Func<TAction, Color?> get, Action<TAction, Color?> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.Color, true, typeof(Color), a => get((TAction)a), (a, v) => set((TAction)a, (Color?)v));

    private static CutsceneActionProperty NullableVector2<TAction>(string key, Func<TAction, Vector2?> get, Action<TAction, Vector2?> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.Vector2, true, typeof(Vector2), a => get((TAction)a), (a, v) => set((TAction)a, (Vector2?)v));

    private static CutsceneActionProperty Vector<TAction>(string key, Func<TAction, Vector3> get, Action<TAction, Vector3> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.Vector3, false, typeof(Vector3), a => get((TAction)a), (a, v) => set((TAction)a, (Vector3)v!));

    private static CutsceneActionProperty NullableVector<TAction>(string key, Func<TAction, Vector3?> get, Action<TAction, Vector3?> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.Vector3, true, typeof(Vector3), a => get((TAction)a), (a, v) => set((TAction)a, (Vector3?)v));

    private static CutsceneActionProperty Choice<TAction, TEnum>(string key, Func<TAction, TEnum> get, Action<TAction, TEnum> set)
        where TAction : CutsceneActionData
        where TEnum : struct, Enum
        => new(key, CutsceneActionPropertyKind.Enum, false, typeof(TEnum), a => get((TAction)a), (a, v) => set((TAction)a, (TEnum)v!));

    private static CutsceneActionProperty NullableChoice<TAction, TEnum>(string key, Func<TAction, TEnum?> get, Action<TAction, TEnum?> set)
        where TAction : CutsceneActionData
        where TEnum : struct, Enum
        => new(key, CutsceneActionPropertyKind.Enum, true, typeof(TEnum), a => get((TAction)a), (a, v) => set((TAction)a, (TEnum?)v));

    private static CutsceneActionProperty Text<TAction>(string key, Func<TAction, string> get, Action<TAction, string> set)
        where TAction : CutsceneActionData
        => new(key, CutsceneActionPropertyKind.String, true, typeof(string), a => get((TAction)a), (a, v) => set((TAction)a, (string)v!));

    /// <summary>The list of the action is read-only and live: reading copies it, writing replaces its content from a copy.</summary>
    private static CutsceneActionProperty TextList<TAction>(string key, Func<TAction, List<string>> list)
        where TAction : CutsceneActionData
        => new(
            key,
            CutsceneActionPropertyKind.StringList,
            false,
            typeof(List<string>),
            a => new List<string>(list((TAction)a)),
            (a, v) =>
            {
                var copy = new List<string>((IEnumerable<string>)v!);
                var target = list((TAction)a);
                target.Clear();
                target.AddRange(copy);
            });
}
