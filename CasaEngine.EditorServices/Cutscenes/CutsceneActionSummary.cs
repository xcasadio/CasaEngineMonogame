using System.Globalization;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>A one-line description of an action for the action tree, such as <c>Wait  1.5 s</c>.</summary>
public static class CutsceneActionSummary
{
    private const string None = "(none)";
    private const string Unknown = "?";

    public static string Describe(CutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(action);

        return action switch
        {
            WaitCutsceneActionData wait => $"{action.Type}  {Seconds(wait.Seconds, wait.RandomExtraSeconds)}",
            MoveToCutsceneActionData moveTo => $"{action.Type}  {Text(moveTo.EntityName)} → {Vector(moveTo.Destination)}",
            NavigateToCutsceneActionData navigateTo => $"{action.Type}  {Text(navigateTo.EntityName)} → {Vector(navigateTo.Destination)}",
            SequenceCutsceneActionData sequence => $"{action.Type}  {Count(sequence.Actions.Count)}",
            ParallelCutsceneActionData parallel => $"{action.Type}  {Count(parallel.Actions.Count)}",
            AtCutsceneActionData at => $"{action.Type}  {Seconds(at.Seconds, at.RandomExtraSeconds)}",
            RandomChoiceCutsceneActionData choice => $"{action.Type}  {Count(choice.Actions.Count)}",
            RepeatCutsceneActionData repeat => repeat.Count is 0 ? $"{action.Type}  forever" : $"{action.Type}  ×{Number(repeat.Count)}",
            PlaySoundCutsceneActionData playSound => $"{action.Type}  {ShortId(playSound.SoundAssetId)}  vol {Number(playSound.Volume)}{SoundNameSuffix(playSound.Name)}{SoundSourceSuffix(playSound)}{LifetimeSuffix(playSound.Lifetime)}",
            StopSoundCutsceneActionData stopSound => $"{action.Type}  {Text(stopSound.Name)}  fade out {Number(stopSound.FadeOutSeconds)} s",
                      PlayMusicCutsceneActionData playMusic => $"{action.Type}  {ShortId(playMusic.SoundAssetId)}  fade in {Number(playMusic.FadeInSeconds)} s{LifetimeSuffix(playMusic.Lifetime)}",
            StopMusicCutsceneActionData stopMusic => $"{action.Type}  fade out {Number(stopMusic.FadeOutSeconds)} s",
            FadeMusicCutsceneActionData fadeMusic => $"{action.Type}  → {Number(fadeMusic.TargetVolume)} over {Number(fadeMusic.DurationSeconds)} s",
            // An explicit fade gives its duration first: the tree is narrow, and the colours, the longest part, are the part cut.
            FadeScreenCutsceneActionData { IsExplicit: true, Mask: not null } maskScreen => $"{action.Type}  {Number(maskScreen.DurationSeconds)} s{SortOrderSuffix(maskScreen.SortOrder)}  mask {maskScreen.Mask}  {Hex(maskScreen.From)} → {Hex(maskScreen.To)}",
            FadeScreenCutsceneActionData { IsExplicit: true } fadeScreen => $"{action.Type}  {Number(fadeScreen.DurationSeconds)} s{SortOrderSuffix(fadeScreen.SortOrder)}  {Hex(fadeScreen.From)} → {Hex(fadeScreen.To)}",
            FadeScreenCutsceneActionData fadeScreen => $"{action.Type}  → #{fadeScreen.R:X2}{fadeScreen.G:X2}{fadeScreen.B:X2} over {Number(fadeScreen.DurationSeconds)} s",
            OpenScreenCutsceneActionData openScreen => $"{action.Type}  {Text(openScreen.Target)}",
            PlayVideoCutsceneActionData playVideo => $"{action.Type}  {Text(playVideo.Target)}",
            ChangeWorldCutsceneActionData changeWorld => $"{action.Type}  {Text(changeWorld.Target)}",
            ShowSpriteCutsceneActionData showSprite => showSprite.Sprite == null
                ? $"{action.Type}  {Text(showSprite.EntityName)}"
                : $"{action.Type}  {Text(showSprite.EntityName)} ({showSprite.Sprite})",
            HideSpriteCutsceneActionData hideSprite => $"{action.Type}  {Text(hideSprite.EntityName)}",
            PlayVideoSpriteCutsceneActionData playVideoSprite => $"{action.Type}  {Text(playVideoSprite.EntityName)}",
            StartVideoSpriteCutsceneActionData startVideoSprite => $"{action.Type}  {Text(startVideoSprite.EntityName)}",
            PlayCameraTrackCutsceneActionData playCameraTrack => $"{action.Type}  {Text(playCameraTrack.EntityName)}{CameraTrackSuffix(playCameraTrack.TrackName)}{CameraFollowSuffix(playCameraTrack)}",
            StartCameraTrackCutsceneActionData startCameraTrack => $"{action.Type}  {Text(startCameraTrack.EntityName)}{CameraTrackSuffix(startCameraTrack.TrackName)}",
            MoveSpriteCutsceneActionData moveSprite => $"{action.Type}  {Text(moveSprite.EntityName)} → ({Number(moveSprite.X)}, {Number(moveSprite.Y)}) @ {Number(moveSprite.Speed)}",
            ScrollLayerCutsceneActionData scrollLayer => $"{action.Type}  {Text(scrollLayer.EntityName)} → ({Number(scrollLayer.Speed?.X)}, {Number(scrollLayer.Speed?.Y)}) over {Number(scrollLayer.Duration)} s",
            TintSpriteCutsceneActionData tintSprite => $"{action.Type}  {Text(tintSprite.EntityName)} → {Hex(tintSprite.Color)} over {Number(tintSprite.Duration)} s",
            ExitOnInputCutsceneActionData exitOnInput => $"{action.Type}  {Text(exitOnInput.Mapping)}: {(exitOnInput.Inputs.Count == 0 ? None : string.Join(", ", exitOnInput.Inputs))} → {Text(exitOnInput.NextCutscene)}",
            EventCutsceneActionData eventAction => $"{action.Type}  {Text(eventAction.Name)}",
            WaitSignalCutsceneActionData waitSignal => waitSignal.TimeoutSeconds is { } timeout
                ? $"{action.Type}  {Text(waitSignal.Name)}  timeout {Number(timeout)} s"
                : $"{action.Type}  {Text(waitSignal.Name)}",
            PlayClipCutsceneActionData playClip => $"{action.Type}  {Text(playClip.EntityName)}: {Text(playClip.Clip)}",
            FaceEntityCutsceneActionData faceEntity => $"{action.Type}  {Text(faceEntity.EntityName)} → {Text(faceEntity.TowardName)}",
            MoveRelativeCutsceneActionData moveRelative => $"{action.Type}  {Text(moveRelative.EntityName)} → {Text(moveRelative.TowardName)}",
            MoveByCutsceneActionData moveBy => $"{action.Type}  {Text(moveBy.EntityName)}",
            FollowPathCutsceneActionData followPath => $"{action.Type}  {Text(followPath.EntityName)}  {Points(followPath.Points.Count)}  {Number(followPath.GetDurationSeconds())} s",
            RestoreTransformCutsceneActionData restoreTransform => $"{action.Type}  {Text(restoreTransform.EntityName)}",
            FadeEntityCutsceneActionData fadeEntity => $"{action.Type}  {Text(fadeEntity.EntityName)} → {Number(fadeEntity.Opacity)} over {Number(fadeEntity.Seconds)} s",
            SetParticleParameterCutsceneActionData particle => $"{action.Type}  {Text(particle.EntityName)} {Text(particle.Parameter)} → {Number(particle.Value)} over {Number(particle.Duration)} s{(particle.Wait ? string.Empty : ", no wait")}",
            SetTextureFlipbookCutsceneActionData flipbook => $"{action.Type}  {Text(flipbook.EntityName)} {Text(flipbook.Texture)} → {(flipbook.Play ? "play" : Text(flipbook.Image))}",
            PlayEffectCutsceneActionData playEffect => $"{action.Type}  {ShortId(playEffect.EffectAssetId)}{EntitySuffix(playEffect.EntityName)}{(string.IsNullOrEmpty(playEffect.EntityName) || string.IsNullOrEmpty(playEffect.Bone) ? string.Empty : $":{playEffect.Bone}")}",
            CameraShotCutsceneActionData cameraShot => $"{action.Type}  {Text(cameraShot.EntityName)}{CameraShotPointSuffix("eye", cameraShot.Eye)}{CameraShotPointSuffix("focus", cameraShot.Focus)}",
            SetVisibleCutsceneActionData setVisible => $"{action.Type}  {(!string.IsNullOrEmpty(setVisible.Group) ? $"group {setVisible.Group}" : Text(setVisible.EntityName))} → {(setVisible.Visible is { } visible ? (visible ? "visible" : "hidden") : Unknown)}",
            TintGroupCutsceneActionData tintGroup => $"{action.Type}  {Text(tintGroup.Group)}{(tintGroup.Color is { } color ? $" → {Vector(color)}" : string.Empty)}{(tintGroup.Amount is { } amount ? $"  amount {Number(amount)}" : string.Empty)} over {Number(tintGroup.Seconds)} s",
            CameraShakeCutsceneActionData shake => $"{action.Type}  {Text(shake.EntityName)}  {Number(shake.Frequency)} Hz over {Number(shake.Seconds)} s{(shake.Wait ? string.Empty : ", no wait")}",
            AnimateTransformCutsceneActionData animate => $"{action.Type}  {Text(animate.EntityName)}  {TrackNames(animate)} over {Number((float)animate.DurationSeconds)} s{(animate.AtEnd == AnimateTransformEnd.Restore ? ", then back" : string.Empty)}",
            ShowDialogueCutsceneActionData show => $"{action.Type}  {Text(show.Box)}: {DialogueText(show)}{(show.AcceptsInput ? string.Empty : ", no wait")}",
            CloseDialogueCutsceneActionData close => $"{action.Type}  {Text(close.Box)}",
            UnknownCutsceneActionData => $"{action.Type}  (unknown type)",
            _ => action.Type,
        };
    }

    /// <summary>The line of a ShowDialogue (ADR-0569): its text on one line, or "dialogue / line" when it comes from an asset.</summary>
    private static string DialogueText(ShowDialogueCutsceneActionData show)
        => string.IsNullOrWhiteSpace(show.Text) && (!string.IsNullOrWhiteSpace(show.Dialogue) || !string.IsNullOrWhiteSpace(show.Line))
            ? $"{Text(show.Dialogue)} / {Text(show.Line)}"
            : Text(show.Text).ReplaceLineEndings(" ");

    private static string EntitySuffix(string entity) => string.IsNullOrEmpty(entity) ? string.Empty : $"  at {entity}";

    /// <summary>The name of a held sound (ADR-0419): "  held as name", nothing when it has none.</summary>
    private static string SoundNameSuffix(string name) => string.IsNullOrEmpty(name) ? string.Empty : $"  held as {name}";

    /// <summary>Where a sound plays (ADR-0303, ADR-0317): "  at entity", "  at entity:bone", then "  (follow)" when it follows.</summary>
    private static string SoundSourceSuffix(PlaySoundCutsceneActionData playSound)
        => EntitySuffix(playSound.EntityName)
           + (string.IsNullOrEmpty(playSound.EntityName) || string.IsNullOrEmpty(playSound.Bone) ? string.Empty : $":{playSound.Bone}")
           + (playSound.Follow ? "  (follow)" : string.Empty);

    /// <summary>
    /// The screen layer order of an explicit FadeScreen (<c>sort_order</c>, ADR-0391): "  order n", nothing when it is not
    /// given. It comes before the colours, so a narrow tree still shows it.
    /// </summary>
    private static string SortOrderSuffix(int? sortOrder) => sortOrder is { } order ? $"  order {order.ToString(System.Globalization.CultureInfo.InvariantCulture)}" : string.Empty;

    /// <summary>The track a camera action names (ADR-0353): "  plays name", nothing when <c>track</c> is not given.</summary>
    private static string CameraTrackSuffix(string track) => string.IsNullOrEmpty(track) ? string.Empty : $"  plays {track}";

    /// <summary>What a camera track follows (ADR-0347): "  follows entity", "  follows entity:bone", nothing when <c>follow</c> is not given.</summary>
    private static string CameraFollowSuffix(PlayCameraTrackCutsceneActionData playCameraTrack)
        => string.IsNullOrEmpty(playCameraTrack.FollowName)
            ? string.Empty
            : $"  follows {playCameraTrack.FollowName}" + (string.IsNullOrEmpty(playCameraTrack.Bone) ? string.Empty : $":{playCameraTrack.Bone}");

    /// <summary>
    /// A point of a camera shot (ADR-0355): "  eye A:head", "  focus (1, 2, 3)", "  eye centre of 2", "  eye around focus"
    /// (ADR-0387), then its orbit when it has one ("  orbit 0° 90°/s 2 s"), then its transition ("  ease 2 s", "  damp 0.5 s")
    /// unless it cuts; nothing when the shot has no such point.
    /// </summary>
    private static string CameraShotPointSuffix(string name, CameraShotPointData? point)
    {
        if (point == null)
        {
            return string.Empty;
        }

        string source = point.RelativeTo == CameraShotRelativePoint.Focus
            ? "around focus"
            : point.Position is { } position
            ? Vector(position)
            : !string.IsNullOrEmpty(point.Target)
                ? point.Target + (string.IsNullOrEmpty(point.Bone) ? string.Empty : $":{point.Bone}")
                : point.Targets.Count > 0 ? $"centre of {point.Targets.Count.ToString(CultureInfo.InvariantCulture)}" : Unknown;
        CameraShotTransitionData transition = point.Transition;
        string blend = transition.Curve switch
        {
            CameraShotCurve.Linear => $"  linear {Number(transition.Seconds)} s",
            CameraShotCurve.Ease => $"  ease {Number(transition.Seconds)} s",
            CameraShotCurve.Damp => $"  damp {Number(transition.HalfLifeSeconds)} s",
            _ => string.Empty,
        };
        CameraShotOrbitData orbit = point.Orbit;
        string orbitText = orbit.IsDefault
            ? string.Empty
            : $"  orbit {Number(orbit.Degrees)}° {Number(orbit.DegreesPerSecond)}°/s {Number(orbit.Seconds)} s";
        return $"  {name} {source}{orbitText}{blend}";
    }

    /// <summary>The properties an AnimateTransform moves, in the order of the editor: "position, scale", "no track" when there is none.</summary>
    private static string TrackNames(AnimateTransformCutsceneActionData animate)
    {
        string[] names = AnimateTransformCutsceneActionData.Properties
            .Where(property => animate.FindTrack(property) != null)
            .Select(VisualEffectProperties.GetName)
            .ToArray();
        return names.Length == 0 ? "no track" : string.Join(", ", names);
    }

    private static string LifetimeSuffix(CutsceneAudioLifetime lifetime) => lifetime == CutsceneAudioLifetime.World ? string.Empty : "  (game)";

    private static string Number(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private static string Number(float? value) => value is { } number ? Number(number) : Unknown;

    private static string Number(int? value) => value is { } number ? number.ToString(CultureInfo.InvariantCulture) : Unknown;

    // A time drawn between two bounds reads "1–3 s" (ADR-0544).
    private static string Seconds(float seconds, float randomExtraSeconds)
        => randomExtraSeconds > 0f ? $"{Number(seconds)}\u2013{Number(seconds + randomExtraSeconds)} s" : $"{Number(seconds)} s";

    private static string Text(string? value) => string.IsNullOrWhiteSpace(value) ? None : value;

    private static string Vector(Vector3 value) => $"({Number(value.X)}, {Number(value.Y)}, {Number(value.Z)})";

    private static string Count(int count) => count == 1 ? "1 action" : $"{count.ToString(CultureInfo.InvariantCulture)} actions";

    private static string Points(int count) => count == 1 ? "1 point" : $"{count.ToString(CultureInfo.InvariantCulture)} points";

    private static string ShortId(Guid id) => id == Guid.Empty ? None : id.ToString("N")[..8];

    private static string Hex(Color? color)
        => color is { } value
            ? value.A == 255
                ? $"#{value.R:X2}{value.G:X2}{value.B:X2}"
                : $"#{value.R:X2}{value.G:X2}{value.B:X2}{value.A:X2}"
            : Unknown;
}
