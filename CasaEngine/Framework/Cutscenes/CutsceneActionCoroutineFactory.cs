using System.Collections;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.AI.Navigation;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Dialogue.Assets;
using CasaEngine.Framework.Dialogue.Presentation;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

internal static class CutsceneActionCoroutineFactory
{
    /// <summary>The asset type the catalogue infers for a <c>.sprite</c> file.</summary>
    private const string SpriteAssetType = "sprite";

    public static IEnumerator Create(CutsceneActionData action, World world, CutsceneDirector owner, int playToken)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(owner);

        return ExecuteAction(action, world, owner, playToken);
    }

    private static IEnumerator ExecuteAction(CutsceneActionData action, World world, CutsceneDirector owner, int playToken)
    {
        // Observation only (ADR-0137): a failing action leaves through yield break below and raises no end, and the
        // code after a yield never runs for a stopped play, so no end is raised for it either. Nothing is raised from a finally block.
        owner.RaiseActionStarted(action, playToken);
        switch (action)
        {
            case WaitCutsceneActionData waitAction:
                if (!owner.TryDrawSeconds(waitAction, waitAction.Seconds, waitAction.RandomExtraSeconds, playToken, out float waitSeconds))
                {
                    yield break;
                }

                if (waitSeconds > 0f)
                {
                    yield return WaitFor(owner, waitSeconds);
                }

                break;

            case MoveToCutsceneActionData moveToAction:
                if (!TryStartMoveTo(moveToAction, world, owner, out ICharacterMotionHandle moveToHandle, out string moveToFailure))
                {
                    FailPlay(owner, moveToFailure, playToken);
                    yield break;
                }

                while (moveToHandle.IsActive)
                {
                    yield return null;
                }

                if (moveToHandle.HasTimedOut)
                {
                    FailPlay(owner, $"MoveTo action timed out for entity '{moveToAction.EntityName}'.", playToken);
                    yield break;
                }

                break;

            case NavigateToCutsceneActionData navigateToAction:
                if (!TryStartNavigateTo(navigateToAction, world, owner, out NavigationAgentComponent navigationAgent, out string failureReason))
                {
                    FailPlay(owner, failureReason, playToken);
                    yield break;
                }

                var navigationInstruction = new NavigateToCutsceneInstruction(navigationAgent, navigateToAction.TimeoutSeconds);
                owner.BeginNavigationAction(navigateToAction, navigationAgent);
                try
                {
                    yield return navigationInstruction;
                    owner.UpdateNavigationAction(navigationAgent, navigationInstruction.State, navigationInstruction.StopReason);
                    if (!navigationInstruction.ReachedDestination)
                    {
                        FailPlay(owner, navigationInstruction.StopReason, playToken);
                        yield break;
                    }
                }
                finally
                {
                    owner.EndNavigationAction(navigationAgent);
                }

                break;

            case PlaySoundCutsceneActionData playSoundAction:
                {
                    if (string.IsNullOrEmpty(playSoundAction.EntityName))
                    {
                        AudioService plainSoundService = GetAudioService(world, owner);
                        HoldNamedSound(owner, playSoundAction, plainSoundService, PlaySound(playSoundAction, world, plainSoundService), null, playToken);
                        break;
                    }

                    // The source was just checked, so its position can be read: the mesh has a pose and the joint is in it.
                    if (!TryGetSoundSource(playSoundAction, world, owner, out SoundSource soundSource, out string soundFailure)
                        || !TryGetSoundSourcePosition(soundSource, out System.Numerics.Vector3 soundPosition))
                    {
                        FailPlay(owner, soundFailure, playToken);
                        yield break;
                    }

                    AudioService soundService = GetAudioService(world, owner);
                    AudioVoiceHandle voice = PlaySoundAt(playSoundAction, world, soundService, soundPosition);
                    HoldNamedSound(owner, playSoundAction, soundService, voice, soundSource.Entity, playToken);
                    if (playSoundAction.Follow && voice != AudioVoiceHandle.None)
                    {
                        // ADR-0317 P4: detached, so the action ends now, like a PlaySound; started now, the coroutine first runs on
                        // this same step (ADR-0306 P2), where the voice is already at the source.
                        owner.Coroutines.StartCoroutine(FollowSoundSource(owner, world, soundService, voice, soundSource, playToken), owner, "Cutscene.PlaySound.Follow");
                    }

                    break;
                }

            case PlayMusicCutsceneActionData playMusicAction:
                PlayMusic(playMusicAction, world, owner);
                break;

            case StopMusicCutsceneActionData stopMusicAction:
                GetAudioService(world, owner)?.Music.StopAll(stopMusicAction.FadeOutSeconds);
                break;

            case StopSoundCutsceneActionData stopSoundAction:
                owner.StopHeldSounds(stopSoundAction.Name, stopSoundAction.FadeOutSeconds, playToken);
                break;

            case FadeMusicCutsceneActionData fadeMusicAction:
                AudioService fadeMusicService = GetAudioService(world, owner);
                if (fadeMusicService != null)
                {
                    yield return new FadeMusicBusInstruction(
                        fadeMusicService.Mixer.GetBus(AudioBusNames.Music),
                        fadeMusicAction.TargetVolume,
                        fadeMusicAction.DurationSeconds,
                        owner is { IsManualClock: true } ? owner : null);
                }

                break;

            case FadeScreenCutsceneActionData fadeScreenAction:
                ScreenEffectService fadeScreenService = GetScreenEffectService(world, owner);
                if (owner is { IsManualClock: true })
                {
                    yield return RunSteppedScreenFade(fadeScreenAction, fadeScreenService, world, owner, playToken);
                    break;
                }

                if (fadeScreenService == null)
                {
                    break;
                }

                if (!fadeScreenAction.IsExplicit)
                {
                    yield return new FadeScreenInstruction(fadeScreenService, fadeScreenAction);
                    break;
                }

                if (fadeScreenAction.Mask != null)
                {
                    // ADR-0343: the texture of the mask is read when the action starts; one that cannot be read fails the play.
                    var (maskHold, maskFailure) = AcquireMaskTexture(fadeScreenAction, world);
                    if (maskFailure != null)
                    {
                        FailPlay(owner, maskFailure, playToken);
                        yield break;
                    }

                    // The texture is held while the ramp runs. Given back, it stays loaded until the asset manager collects
                    // what nobody holds, at the next world change (ADR-0036); a ramp that arrives at a coverage of 1 no
                    // longer needs it.
                    try
                    {
                        StartMaskScreenFade(fadeScreenService, fadeScreenAction, maskHold.Asset.Resource);
                        if (fadeScreenService.IsFading)
                        {
                            yield return new WaitForScreenRampInstruction(fadeScreenService);
                        }
                    }
                    finally
                    {
                        maskHold.Dispose();
                    }

                    break;
                }

                // The explicit form (ADR-0340): the layer is set and the ramp started during this very update, so the first
                // value drawn already belongs to the ramp, and the action ends with the service's ramp, on the clock that draws it.
                StartExplicitScreenFade(fadeScreenService, fadeScreenAction);
                if (fadeScreenService.IsFading)
                {
                    yield return new WaitForScreenRampInstruction(fadeScreenService);
                }

                break;

            case OpenScreenCutsceneActionData openScreenAction:
                {
                    if (IsGameRequestRefused(owner, openScreenAction))
                    {
                        break;
                    }

                    GameManager openScreenManager = world.Game?.GameManager;
                    string openScreenFailure = openScreenManager == null
                        ? "OpenScreen needs a running game, and this world has none."
                        : openScreenManager.OpenScreenFromCutscene(openScreenAction.Target);
                    if (openScreenFailure != null)
                    {
                        FailPlay(owner, openScreenFailure, playToken);
                        yield break;
                    }

                    break;
                }

            case PlayVideoCutsceneActionData playVideoAction:
                {
                    if (IsGameRequestRefused(owner, playVideoAction))
                    {
                        break;
                    }

                    GameManager playVideoManager = world.Game?.GameManager;
                    if (playVideoManager == null)
                    {
                        FailPlay(owner, "PlayVideo needs a running game, and this world has none.", playToken);
                        yield break;
                    }

                    yield return PlayVideoScreen(
                        playVideoAction.Target,
                        screenName =>
                        {
                            string failure = playVideoManager.OpenVideoScreenFromCutscene(screenName, out IUIScreen screen, out IUIViewRuntime view);
                            return (failure, screen, view);
                        },
                        owner,
                        playToken);
                    break;
                }

            case ChangeWorldCutsceneActionData changeWorldAction:
                {
                    if (IsGameRequestRefused(owner, changeWorldAction))
                    {
                        break;
                    }

                    GameManager changeWorldManager = world.Game?.GameManager;
                    string changeWorldFailure = changeWorldManager == null
                        ? "ChangeWorld needs a running game, and this world has none."
                        : changeWorldManager.RequestWorldFromCutscene(changeWorldAction.Target);
                    if (changeWorldFailure != null)
                    {
                        FailPlay(owner, changeWorldFailure, playToken);
                        yield break;
                    }

                    break;
                }

            case ShowSpriteCutsceneActionData showSpriteAction:
                {
                    string showSpriteFailure = ShowSprite(showSpriteAction, world, owner);
                    if (showSpriteFailure != null)
                    {
                        FailPlay(owner, showSpriteFailure, playToken);
                        yield break;
                    }

                    break;
                }

            case HideSpriteCutsceneActionData hideSpriteAction:
                {
                    if (!TryGetSpriteEntity(world, owner, hideSpriteAction.EntityName, "HideSprite", out Entity hideEntity, out StaticSpriteComponent hideSprite, out string hideSpriteFailure))
                    {
                        FailPlay(owner, hideSpriteFailure, playToken);
                        yield break;
                    }

                    // Attached before the change, so that it is drawn with its step (ADR-0463).
                    owner.AttachVisibilityForRendering(hideSprite);
                    hideEntity.IsVisible = false;
                    hideSprite.StopMotionAndTint();
                    break;
                }

            case PlayVideoSpriteCutsceneActionData playVideoSpriteAction:
                {
                    if (!TryGetVideoSpriteEntity(world, owner, playVideoSpriteAction.EntityName, "PlayVideoSprite", out Entity videoEntity, out VideoSpriteComponent videoSprite, out string playVideoSpriteFailure))
                    {
                        FailPlay(owner, playVideoSpriteFailure, playToken);
                        yield break;
                    }

                    // Shown and started in the same update; the last picture of the film, or the cleanup below, hides it.
                    videoEntity.IsVisible = true;
                    videoSprite.Play();
                    int playGeneration = videoSprite.PlayGeneration;
                    try
                    {
                        // A later play of the same film (another cutscene, or this one replaced) takes it over.
                        while (videoSprite.IsPlaying && videoSprite.PlayGeneration == playGeneration)
                        {
                            yield return null;
                        }
                    }
                    finally
                    {
                        // A cleared world has already released the component and dropped the entity, and a later play
                        // owns the film it started: in both cases there is nothing to undo here.
                        if (videoSprite.PlayGeneration == playGeneration
                            && videoSprite.HasPlayer
                            && IsEntityInWorld(world, videoEntity))
                        {
                            videoSprite.Stop();
                            videoEntity.IsVisible = false;
                        }
                    }

                    break;
                }

            case StartVideoSpriteCutsceneActionData startVideoSpriteAction:
                {
                    if (!TryGetVideoSpriteEntity(world, owner, startVideoSpriteAction.EntityName, "StartVideoSprite", out Entity startEntity, out VideoSpriteComponent startVideo, out string startVideoSpriteFailure))
                    {
                        FailPlay(owner, startVideoSpriteFailure, playToken);
                        yield break;
                    }

                    // ADR-0132: nothing of the cutscene stays with the film. The component hides the entity when the film
                    // ends; a stop, a replacement or a failure of the play leaves the film running.
                    startEntity.IsVisible = true;
                    startVideo.Play(hideWhenEnded: true);
                    break;
                }

            case PlayCameraTrackCutsceneActionData playCameraTrackAction:
                {
                    if (!TryGetCameraTrackEntity(world, owner, playCameraTrackAction.EntityName, "PlayCameraTrack", !string.IsNullOrEmpty(playCameraTrackAction.TrackName), out Entity trackEntity, out CameraTrackComponent cameraTrack, out string playCameraTrackFailure))
                    {
                        FailPlay(owner, playCameraTrackFailure, playToken);
                        yield break;
                    }

                    // ADR-0352 P6: a track clocked by a video plays on the time of the video, not on the steps of a director.
                    if (owner.IsManualClock && !string.IsNullOrEmpty(cameraTrack.Clock))
                    {
                        FailPlay(owner, $"PlayCameraTrack: entity '{playCameraTrackAction.EntityName}' cannot play its camera track on a game-driven clock: its CameraTrackComponent is clocked by the video '{cameraTrack.Clock}', and a video plays on its own time.", playToken);
                        yield break;
                    }

                    // ADR-0347: with a follow, the position of the entity or of its bone is resolved before the track starts.
                    ICameraTrackFollowSource follow = null;
                    if (!string.IsNullOrEmpty(playCameraTrackAction.FollowName)
                        && !TryGetCameraTrackFollow(world, owner, playCameraTrackAction, trackEntity, out follow, out string followFailure))
                    {
                        FailPlay(owner, followFailure, playToken);
                        yield break;
                    }

                    // ADR-0353: the track the action names, resolved last so that nothing fails after the hold is taken. The
                    // component holds it from the play on, and gives it back whatever happens to the play.
                    AssetHandle<CameraTrackAsset> givenTrack = null;
                    if (!string.IsNullOrEmpty(playCameraTrackAction.TrackName)
                        && !TryAcquireCameraTrack(world, "PlayCameraTrack", playCameraTrackAction.TrackName, out givenTrack, out string givenTrackFailure))
                    {
                        FailPlay(owner, givenTrackFailure, playToken);
                        yield break;
                    }

                    // A track that cannot start (clock or camera not found) is reported by the component and is already ended.
                    // On a game-driven clock the director poses it at each of its steps, after the actions of the step (ADR-0352).
                    if (owner.IsManualClock)
                    {
                        owner.PlayDrivenCameraTrack(cameraTrack, givenTrack, follow, playToken);
                    }
                    else
                    {
                        cameraTrack.Play(givenTrack, follow);
                        owner.HoldPicture(cameraTrack, playToken, endsWithPlay: true);
                    }

                    int trackGeneration = cameraTrack.PlayGeneration;
                    try
                    {
                        // A later play of the same track (another cutscene, or this one replaced) takes it over.
                        while (cameraTrack.IsPlaying && cameraTrack.PlayGeneration == trackGeneration)
                        {
                            yield return null;
                            if (owner.IsManualClock && owner.IsPlayAborted(playToken))
                            {
                                // The director no longer poses the track of a failed play: it would never reach its end, nor the
                                // play its own. A track the world advances ends by itself.
                                yield break;
                            }
                        }
                    }
                    finally
                    {
                        // A cleared world has already detached the component and dropped the entity, and a later play owns
                        // the track it started: in both cases there is nothing to undo here.
                        if (cameraTrack.PlayGeneration == trackGeneration
                            && cameraTrack.IsPlaying
                            && IsEntityInWorld(world, trackEntity))
                        {
                            cameraTrack.Stop();
                        }
                    }

                    break;
                }

            case CameraShotCutsceneActionData cameraShotAction:
                {
                    if (!TryStartCameraShot(cameraShotAction, world, owner, playToken, out CameraShotPointState eyePoint, out CameraShotPointState focusPoint, out string cameraShotFailure))
                    {
                        FailPlay(owner, cameraShotFailure, playToken);
                        yield break;
                    }

                    if (!cameraShotAction.Wait)
                    {
                        break;
                    }

                    // The timed laws and the orbits last their duration, like a Wait; a damped point is done when its gap fell under
                    // the tolerance.
                    float timedSeconds = Math.Max(TimedSeconds(eyePoint), TimedSeconds(focusPoint));
                    if (timedSeconds > 0f)
                    {
                        yield return WaitFor(owner, timedSeconds);
                    }

                    while (IsDampPending(eyePoint) || IsDampPending(focusPoint))
                    {
                        yield return null;
                    }

                    break;
                }

            case CameraShakeCutsceneActionData cameraShakeAction:
                {
                    if (!TryStartCameraShake(cameraShakeAction, world, owner, out string cameraShakeFailure))
                    {
                        FailPlay(owner, cameraShakeFailure, playToken);
                        yield break;
                    }

                    // The director gives the shake its time and ends it with the play (ADR-0417 D5): the action only waits.
                    if (cameraShakeAction.Wait)
                    {
                        yield return WaitFor(owner, cameraShakeAction.Seconds);
                    }

                    break;
                }

            case SetParticleParameterCutsceneActionData particleAction:
                {
                    if (!TryStartParticleParameter(particleAction, world, owner, out CutsceneParticleRamp ramp, out float rampFrom, out string particleFailure))
                    {
                        FailPlay(owner, particleFailure, playToken);
                        yield break;
                    }

                    if (ramp == null)
                    {
                        break;
                    }

                    IEnumerator follow = FollowParticleRamp(owner, ramp, rampFrom, particleAction.Duration, playToken);
                    if (particleAction.Wait)
                    {
                        yield return follow;
                        break;
                    }

                    owner.Coroutines.StartCoroutine(follow, owner, "Cutscene.SetParticleParameter");
                    break;
                }

            case PlayEffectCutsceneActionData playEffectAction:
                {
                    if (!owner.TryDrawEffectSeed(playEffectAction, playToken, out uint drawnEffectSeed))
                    {
                        yield break;
                    }

                    if (!TryStartPlayEffect(playEffectAction, world, owner, playToken, drawnEffectSeed, out VisualEffectRuntime playedEffect, out string playEffectFailure))
                    {
                        FailPlay(owner, playEffectFailure, playToken);
                        yield break;
                    }

                    if (!playEffectAction.Wait)
                    {
                        break;
                    }

                    // Done on the step a Wait of the duration of the effect is done: the step before the one that ends the effect.
                    do
                    {
                        yield return null;
                    }
                    while (!playedEffect.IsEnded && !playedEffect.EndsOnNextStep);

                    break;
                }

            case StartCameraTrackCutsceneActionData startCameraTrackAction:
                {
                    if (!TryGetCameraTrackEntity(world, owner, startCameraTrackAction.EntityName, "StartCameraTrack", !string.IsNullOrEmpty(startCameraTrackAction.TrackName), out _, out CameraTrackComponent startTrack, out string startCameraTrackFailure))
                    {
                        FailPlay(owner, startCameraTrackFailure, playToken);
                        yield break;
                    }

                    AssetHandle<CameraTrackAsset> startGivenTrack = null;
                    if (!string.IsNullOrEmpty(startCameraTrackAction.TrackName)
                        && !TryAcquireCameraTrack(world, "StartCameraTrack", startCameraTrackAction.TrackName, out startGivenTrack, out string startGivenTrackFailure))
                    {
                        FailPlay(owner, startGivenTrackFailure, playToken);
                        yield break;
                    }

                    // Nothing of the cutscene stays with the track: a stop, a replacement or a failure of the play leaves it
                    // running to its end. The component holds the track the action names until its next play or its stop.
                    startTrack.Play(startGivenTrack, null);

                    // The picture is held by both: up to the end of the cutscene and to the end of the track.
                    owner.HoldPicture(startTrack, playToken, endsWithPlay: false);
                    break;
                }

            case MoveSpriteCutsceneActionData moveSpriteAction:
                {
                    if (!TryGetSpriteEntity(world, owner, moveSpriteAction.EntityName, "MoveSprite", out _, out StaticSpriteComponent moveSprite, out string moveSpriteFailure))
                    {
                        FailPlay(owner, moveSpriteFailure, playToken);
                        yield break;
                    }

                    moveSprite.StartMove(new Vector2(moveSpriteAction.X.Value, moveSpriteAction.Y.Value), moveSpriteAction.Speed.Value);
                    break;
                }

            case TintSpriteCutsceneActionData tintSpriteAction:
                {
                    if (!TryGetSpriteEntity(world, owner, tintSpriteAction.EntityName, "TintSprite", out _, out StaticSpriteComponent tintSprite, out string tintSpriteFailure))
                    {
                        FailPlay(owner, tintSpriteFailure, playToken);
                        yield break;
                    }

                    tintSprite.StartTint(tintSpriteAction.Color.Value, tintSpriteAction.Duration.Value);
                    break;
                }

            case ScrollLayerCutsceneActionData scrollLayerAction:
                {
                    if (!TryGetParallaxLayer(world, owner, scrollLayerAction.EntityName, out ParallaxLayerComponent layer, out string scrollLayerFailure))
                    {
                        FailPlay(owner, scrollLayerFailure, playToken);
                        yield break;
                    }

                    layer.StartScrollSpeed(scrollLayerAction.Speed.Value, scrollLayerAction.Duration);
                    break;
                }

            case ExitOnInputCutsceneActionData exitOnInputAction:
                {
                    if (IsGameRequestRefused(owner, exitOnInputAction))
                    {
                        break;
                    }

                    (CutsceneInputWatch watch, string exitOnInputFailure) = owner.ExitOnInputResolver != null
                        ? owner.ExitOnInputResolver(exitOnInputAction)
                        : ResolveExitOnInput(exitOnInputAction, world, owner);
                    if (watch == null)
                    {
                        FailPlay(owner, exitOnInputFailure, playToken);
                        yield break;
                    }

                    owner.ArmInputWatch(watch, playToken);
                    break;
                }

            case WaitSignalCutsceneActionData waitSignalAction:
                {
                    string signalName = waitSignalAction.Name;
                    if (owner.TryConsumeSignal(signalName, playToken))
                    {
                        // A signal sent before the action was reached: the sequence goes on in the same update.
                        owner.EndSignalWait(signalName, playToken, "Signalled", WaitSignalInstruction.SignalReason);
                        break;
                    }

                    float timeout = waitSignalAction.TimeoutSeconds.GetValueOrDefault();
                    var waitSignal = new WaitSignalInstruction(owner, signalName, playToken, timeout > 0f ? WaitFor(owner, timeout) : null);
                    owner.BeginSignalWait(signalName, playToken);
                    try
                    {
                        yield return waitSignal;
                    }
                    finally
                    {
                        owner.EndSignalWait(signalName, playToken, waitSignal.State, waitSignal.StopReason);
                    }
                }

                break;

            case ShowDialogueCutsceneActionData showDialogueAction:
                {
                    if (owner.IsPlayAborted(playToken))
                    {
                        yield break;
                    }

                    if (!TryShowDialogue(showDialogueAction, world, owner, playToken, out WaitDialogueInstruction waitDialogue, out string showDialogueFailure))
                    {
                        FailPlay(owner, $"ShowDialogue: {showDialogueFailure}", playToken);
                        yield break;
                    }

                    if (waitDialogue != null)
                    {
                        yield return waitDialogue;
                    }

                    break;
                }

            case CloseDialogueCutsceneActionData closeDialogueAction:
                if (owner.IsPlayAborted(playToken))
                {
                    yield break;
                }

                if (!owner.DialogueBoxes.TryClose(closeDialogueAction.Box, out string closeDialogueFailure))
                {
                    FailPlay(owner, $"CloseDialogue: {closeDialogueFailure}", playToken);
                    yield break;
                }

                break;

            case EventCutsceneActionData eventAction:
                owner.RaiseEvent(eventAction, playToken);
                if (owner.IsPlayAborted(playToken))
                {
                    // A handler stopped or replaced the play: nothing of this action runs after it, and it ends nothing.
                    yield break;
                }

                break;

            case PlayClipCutsceneActionData playClipAction:
                {
                    if (!TryStartPlayClip(playClipAction, world, owner, out Entity clipEntity, out SkinnedMeshComponent clipMesh, out float clipStartSeconds, out string playClipFailure))
                    {
                        FailPlay(owner, playClipFailure, playToken);
                        yield break;
                    }

                    if (owner.IsManualClock)
                    {
                        // A game-driven clock poses the clip itself at each step (ADR-0304 P3, P5): the clip is paused, so
                        // that the world never advances it, and the counter is read after this action's own calls.
                        clipMesh.PauseAnimation();
                        owner.AttachForRendering(clipEntity.RootComponent);
                        int drivenGeneration = clipMesh.AnimationPlayGeneration;
                        var drive = new ClipDrive(playClipAction, owner, clipMesh, drivenGeneration, clipStartSeconds);

                        // Step 0 is posed now, on the step the action starts; the next steps by the coroutine.
                        if (!drive.Pose(0))
                        {
                            break;
                        }

                        if (playClipAction.Wait == PlayClipWait.None)
                        {
                            // Started now, a coroutine first runs on this same step (ADR-0306 P2): it waits one step, then poses step 1.
                            owner.Coroutines.StartCoroutine(PoseClipOnSteps(drive, world, clipEntity, playToken, waitFirst: true, failOnLeave: false), owner, "Cutscene.PlayClip");
                            break;
                        }

                        yield return PoseClipOnSteps(drive, world, clipEntity, playToken, waitFirst: true, failOnLeave: true);
                        break;
                    }

                    if (playClipAction.Wait == PlayClipWait.None)
                    {
                        break;
                    }

                    // The counter after this action's own call: any other value means another caller took the component.
                    // Polled without allocating; nothing of the clip is undone when the play stops (ADR-0303).
                    int clipGeneration = clipMesh.AnimationPlayGeneration;
                    while (true)
                    {
                        if (!IsEntityInWorld(world, clipEntity))
                        {
                            FailPlay(owner, $"PlayClip: entity '{playClipAction.EntityName}' left the world while clip '{playClipAction.Clip}' was playing.", playToken);
                            yield break;
                        }

                        if (clipMesh.AnimationPlayGeneration != clipGeneration || clipMesh.HasAnimationEnded)
                        {
                            break;
                        }

                        yield return null;
                    }

                    break;
                }

            case FaceEntityCutsceneActionData faceEntityAction:
                {
                    if (!TryStartFaceEntity(faceEntityAction, world, owner, out SceneComponent faceRoot, out Quaternion faceFrom, out Quaternion faceTo, out string faceEntityFailure))
                    {
                        FailPlay(owner, faceEntityFailure, playToken);
                        yield break;
                    }

                    // Followed on the play clock, which is advanced after the coroutines: the reading of the next update is
                    // the time that has passed since the start. A stopped play leaves the entity where it is (ADR-0303).
                    owner.AttachForRendering(faceRoot);
                    double faceStart = owner.PlayElapsedSeconds;
                    long faceStartStep = owner.PlayElapsedFrames;
                    int faceSteps = owner.IsManualClock ? owner.StepsFor(faceEntityAction.Seconds) : 0;
                    while (faceEntityAction.Seconds > 0f)
                    {
                        yield return null;
                        if (owner.IsPlayAborted(playToken))
                        {
                            // The clock of a failed play no longer moves: the gesture would never end, nor the play with it.
                            yield break;
                        }

                        float faceProgress = GestureProgress(owner, faceStart, faceStartStep, faceEntityAction.Seconds, faceSteps);
                        if (faceProgress >= 1f)
                        {
                            break;
                        }

                        faceRoot.Orientation = Quaternion.Slerp(faceFrom, faceTo, faceProgress);
                    }

                    // The exact value, never what an interpolation lands on.
                    faceRoot.Orientation = faceTo;
                    ResetIfPlacement(owner, faceRoot, faceEntityAction.Seconds);
                    break;
                }

            case MoveRelativeCutsceneActionData moveRelativeAction:
                {
                    if (!TryStartMoveRelative(moveRelativeAction, world, owner, out SceneComponent moveRoot, out Vector3 moveFrom, out Vector3 moveTo, out bool moves, out string moveRelativeFailure))
                    {
                        FailPlay(owner, moveRelativeFailure, playToken);
                        yield break;
                    }

                    // Followed on the play clock, like FaceEntity: the reading of the next update is the time that has passed
                    // since the start. An entity that does not move still waits. A stopped play leaves the entity where it is.
                    owner.AttachForRendering(moveRoot);
                    double moveStart = owner.PlayElapsedSeconds;
                    long moveStartStep = owner.PlayElapsedFrames;
                    int moveSteps = owner.IsManualClock ? owner.StepsFor(moveRelativeAction.Seconds) : 0;
                    while (moveRelativeAction.Seconds > 0f)
                    {
                        yield return null;
                        if (owner.IsPlayAborted(playToken))
                        {
                            // The clock of a failed play no longer moves: the gesture would never end, nor the play with it.
                            yield break;
                        }

                        float moveProgress = GestureProgress(owner, moveStart, moveStartStep, moveRelativeAction.Seconds, moveSteps);
                        if (moveProgress >= 1f)
                        {
                            break;
                        }

                        if (moves)
                        {
                            moveRoot.Position = Vector3.Lerp(moveFrom, moveTo, moveProgress);
                        }
                    }

                    // The exact value, never what an interpolation lands on.
                    if (moves)
                    {
                        moveRoot.Position = moveTo;
                        ResetIfPlacement(owner, moveRoot, moveRelativeAction.Seconds);
                    }

                    break;
                }

            case MoveByCutsceneActionData moveByAction:
                {
                    if (!TryStartMoveBy(moveByAction, world, owner, out SceneComponent byRoot, out Vector3 byFrom, out Vector3 byTo, out bool moves, out Quaternion byFromOrientation, out Vector3 byTurnAxis, out float byTurnRadians, out bool turns, out string moveByFailure))
                    {
                        FailPlay(owner, moveByFailure, playToken);
                        yield break;
                    }

                    // Followed on the play clock, like MoveRelative. A stopped play leaves the entity where it is.
                    owner.AttachForRendering(byRoot);
                    double byStart = owner.PlayElapsedSeconds;
                    long byStartStep = owner.PlayElapsedFrames;
                    int bySteps = owner.IsManualClock ? owner.StepsFor(moveByAction.Seconds) : 0;
                    while (moveByAction.Seconds > 0f)
                    {
                        yield return null;
                        if (owner.IsPlayAborted(playToken))
                        {
                            // The clock of a failed play no longer moves: the gesture would never end, nor the play with it.
                            yield break;
                        }

                        float byProgress = GestureProgress(owner, byStart, byStartStep, moveByAction.Seconds, bySteps);
                        if (byProgress >= 1f)
                        {
                            break;
                        }

                        if (moves)
                        {
                            byRoot.Position = Vector3.Lerp(byFrom, byTo, byProgress);
                        }

                        // Only an action that turns writes the orientation, so one that does not leaves a turn made by
                        // another action alone (ADR-0354).
                        if (turns)
                        {
                            byRoot.Orientation = TurnedOrientation(byFromOrientation, byTurnAxis, byTurnRadians, byProgress);
                        }
                    }

                    // The exact value, never what an interpolation lands on.
                    if (moves)
                    {
                        byRoot.Position = byTo;
                    }

                    if (turns)
                    {
                        byRoot.Orientation = TurnedOrientation(byFromOrientation, byTurnAxis, byTurnRadians, 1f);
                    }

                    if (moves || turns)
                    {
                        ResetIfPlacement(owner, byRoot, moveByAction.Seconds);
                    }

                    break;
                }

            case FollowPathCutsceneActionData followPathAction:
                {
                    if (!TryStartFollowPath(followPathAction, world, owner, out FollowPathDrive pathDrive, out string followPathFailure))
                    {
                        FailPlay(owner, followPathFailure, playToken);
                        yield break;
                    }

                    // Followed on the play clock, like MoveBy: the reading of the next update is the time that has passed since
                    // the start. The time of the start is posed now, and its events raised. A stopped play leaves the entity
                    // where it is and raises no more event. A character controller is suspended while the path runs, and
                    // given back its mode however the action ends.
                    double pathStart = owner.PlayElapsedSeconds;
                    long pathStartStep = owner.PlayElapsedFrames;
                    float pathSeconds = followPathAction.GetDurationSeconds();
                    int pathSteps = owner.IsManualClock && pathSeconds > 0f ? owner.StepsFor(pathSeconds) : 0;
                    pathDrive.SuspendController();
                    try
                    {
                        if (!pathDrive.Advance(0d, owner, playToken))
                        {
                            yield break;
                        }

                        while (pathSeconds > 0f)
                        {
                            yield return null;
                            if (owner.IsPlayAborted(playToken))
                            {
                                // The clock of a failed play no longer moves: the path would never end, nor the play with it.
                                yield break;
                            }

                            double pathTime;
                            if (pathSteps > 0)
                            {
                                long pathElapsedSteps = owner.PlayElapsedFrames - pathStartStep;
                                if (pathElapsedSteps >= pathSteps)
                                {
                                    break;
                                }

                                pathTime = (double)pathElapsedSteps / owner.StepsPerSecond;
                            }
                            else
                            {
                                pathTime = owner.PlayElapsedSeconds - pathStart;
                                if (pathTime >= pathSeconds)
                                {
                                    break;
                                }
                            }

                            if (!pathDrive.Advance(pathTime, owner, playToken))
                            {
                                yield break;
                            }
                        }

                        // The exact last point, never what an interpolation lands on, and the events not raised yet.
                        if (!pathDrive.Advance(double.PositiveInfinity, owner, playToken))
                        {
                            yield break;
                        }
                    }
                    finally
                    {
                        pathDrive.RestoreController();
                    }

                    break;
                }

            case AnimateTransformCutsceneActionData animateTransformAction:
                {
                    if (!TryStartAnimateTransform(animateTransformAction, world, owner, out CutsceneTransformAnimation animation, out string animateFailure))
                    {
                        FailPlay(owner, animateFailure, playToken);
                        yield break;
                    }

                    // Followed on the play clock, like MoveBy, from the value of the instant 0 to the last key (ADR-0437 D4). A
                    // stopped play leaves the entity where it is, unless the action gives its pose back: the director then does it
                    // at the end of the play, as the coroutine of a stopped play is disposed only at the next step (D5).
                    bool animateRestores = animateTransformAction.AtEnd == AnimateTransformEnd.Restore;
                    owner.AttachForRendering(animation.Root);
                    if (animateRestores)
                    {
                        owner.AddRestoredAnimation(animation);
                    }

                    try
                    {
                        double animateSeconds = animateTransformAction.DurationSeconds;
                        double animateStart = owner.PlayElapsedSeconds;
                        long animateStartStep = owner.PlayElapsedFrames;
                        int animateSteps = owner.IsManualClock && animateSeconds > 0d ? owner.StepsFor(animateSeconds) : 0;
                        if (animateSteps > 0)
                        {
                            animation.PoseAtStep(0, owner.StepsPerSecond);
                        }
                        else if (animateSeconds > 0d)
                        {
                            animation.PoseAt(0d);
                        }

                        while (animateSeconds > 0d)
                        {
                            yield return null;
                            if (owner.IsPlayAborted(playToken))
                            {
                                // The clock of a failed play no longer moves: the action would never end, nor the play with it.
                                yield break;
                            }

                            if (owner.IsManualClock)
                            {
                                int animateStep = (int)(owner.PlayElapsedFrames - animateStartStep);
                                if (animateStep >= animateSteps)
                                {
                                    break;
                                }

                                animation.PoseAtStep(animateStep, owner.StepsPerSecond);
                            }
                            else
                            {
                                double animateElapsed = owner.PlayElapsedSeconds - animateStart;
                                if (animateElapsed >= animateSeconds)
                                {
                                    break;
                                }

                                animation.PoseAt(animateElapsed);
                            }
                        }

                        // The exact last keys, never what an interpolation lands on.
                        animation.PoseLastKeys();
                        ResetIfPlacement(owner, animation.Root, (float)animateSeconds);
                        if (animateRestores)
                        {
                            // The last keys are drawn on their step; the start pose comes back on the next one, as a cut.
                            yield return null;
                        }
                    }
                    finally
                    {
                        // Also when another branch failed. Nothing when the end of the play already gave the pose back.
                        if (animateRestores)
                        {
                            owner.RestoreAnimatedTransform(animation);
                        }
                    }

                    break;
                }

            case RestoreTransformCutsceneActionData restoreAction:
                {
                    if (!TryStartRestoreTransform(restoreAction, world, owner, out SceneComponent restoreRoot, out Vector3 restoreFromPosition, out Quaternion restoreFromOrientation, out Vector3 restoreToPosition, out Quaternion restoreToOrientation, out string restoreFailure))
                    {
                        FailPlay(owner, restoreFailure, playToken);
                        yield break;
                    }

                    // Followed on the play clock, like FaceEntity. The local pose is written, so that a parent that has moved
                    // since the play started does not shift the pose the entity returns to. A stopped play leaves the
                    // entity where it is.
                    owner.AttachForRendering(restoreRoot);
                    double restoreStart = owner.PlayElapsedSeconds;
                    long restoreStartStep = owner.PlayElapsedFrames;
                    int restoreSteps = owner.IsManualClock ? owner.StepsFor(restoreAction.Seconds) : 0;
                    while (restoreAction.Seconds > 0f)
                    {
                        yield return null;
                        if (owner.IsPlayAborted(playToken))
                        {
                            // The clock of a failed play no longer moves: the gesture would never end, nor the play with it.
                            yield break;
                        }

                        float restoreProgress = GestureProgress(owner, restoreStart, restoreStartStep, restoreAction.Seconds, restoreSteps);
                        if (restoreProgress >= 1f)
                        {
                            break;
                        }

                        if (restoreAction.Position)
                        {
                            restoreRoot.LocalPosition = Vector3.Lerp(restoreFromPosition, restoreToPosition, restoreProgress);
                        }

                        if (restoreAction.Rotation)
                        {
                            restoreRoot.LocalOrientation = Quaternion.Slerp(restoreFromOrientation, restoreToOrientation, restoreProgress);
                        }
                    }

                    // The exact values, never what an interpolation lands on.
                    if (restoreAction.Position)
                    {
                        restoreRoot.LocalPosition = restoreToPosition;
                    }

                    if (restoreAction.Rotation)
                    {
                        restoreRoot.LocalOrientation = restoreToOrientation;
                    }

                    ResetIfPlacement(owner, restoreRoot, restoreAction.Seconds);
                    break;
                }

            case FadeEntityCutsceneActionData fadeEntityAction:
                {
                    if (!TryStartFadeEntity(fadeEntityAction, world, owner, out SkinnedMeshComponent fadeMesh, out float fadeFrom, out float fadeTo, out string fadeEntityFailure))
                    {
                        FailPlay(owner, fadeEntityFailure, playToken);
                        yield break;
                    }

                    // Followed on the play clock, like MoveBy. A stopped play leaves the component where it is, blended at the
                    // opacity it reached (ADR-0303); a later fade that ends at 1 still finds what to give back.
                    double fadeStart = owner.PlayElapsedSeconds;
                    long fadeStartStep = owner.PlayElapsedFrames;
                    int fadeSteps = owner.IsManualClock ? owner.StepsFor(fadeEntityAction.Seconds) : 0;
                    while (fadeEntityAction.Seconds > 0f)
                    {
                        yield return null;
                        if (owner.IsPlayAborted(playToken))
                        {
                            // The clock of a failed play no longer moves: the gesture would never end, nor the play with it.
                            yield break;
                        }

                        float fadeProgress = GestureProgress(owner, fadeStart, fadeStartStep, fadeEntityAction.Seconds, fadeSteps);
                        if (fadeProgress >= 1f)
                        {
                            break;
                        }

                        fadeMesh.Opacity = fadeFrom + ((fadeTo - fadeFrom) * fadeProgress);
                    }

                    // The exact value, never what an interpolation lands on.
                    fadeMesh.Opacity = fadeTo;
                    EndFadeEntity(fadeMesh, fadeTo);
                    break;
                }

            case SetTextureFlipbookCutsceneActionData setTextureFlipbookAction:
                {
                    if (!TrySetTextureFlipbook(setTextureFlipbookAction, world, owner, out string flipbookFailure))
                    {
                        FailPlay(owner, flipbookFailure, playToken);
                        yield break;
                    }

                    break;
                }

            case TintGroupCutsceneActionData tintGroupAction:
                {
                    if (!owner.TryGetGroupTint(tintGroupAction.Group, tintGroupAction.Color, playToken, out CutsceneGroupTint groupTint))
                    {
                        FailPlay(owner, $"TintGroup: the first action of the play on the render group '{tintGroupAction.Group}' needs a color.", playToken);
                        yield break;
                    }

                    // From the value the play reached to the target, on the play clock, like MoveBy (ADR-0436 D7). A property a
                    // later action takes is no longer written here; the tint itself leaves with the play.
                    int groupOwner = groupTint.Take(tintGroupAction.Color.HasValue, tintGroupAction.Amount.HasValue);
                    Vector3 groupFromColor = groupTint.Color;
                    float groupFromAmount = groupTint.Amount;
                    Vector3 groupToColor = tintGroupAction.Color ?? groupFromColor;
                    float groupToAmount = tintGroupAction.Amount ?? groupFromAmount;
                    double groupStart = owner.PlayElapsedSeconds;
                    long groupStartStep = owner.PlayElapsedFrames;
                    int groupSteps = owner.IsManualClock ? owner.StepsFor(tintGroupAction.Seconds) : 0;
                    while (tintGroupAction.Seconds > 0f)
                    {
                        yield return null;
                        if (owner.IsPlayAborted(playToken))
                        {
                            // The clock of a failed play no longer moves: the ramp would never end, nor the play with it.
                            yield break;
                        }

                        float groupProgress = GestureProgress(owner, groupStart, groupStartStep, tintGroupAction.Seconds, groupSteps);
                        if (groupProgress >= 1f)
                        {
                            break;
                        }

                        float weight = GetRampWeight(tintGroupAction.Interpolation, groupProgress);
                        groupTint.Write(groupOwner, Vector3.Lerp(groupFromColor, groupToColor, weight), groupFromAmount + ((groupToAmount - groupFromAmount) * weight));
                    }

                    // The exact target, never what an interpolation lands on.
                    groupTint.Write(groupOwner, groupToColor, groupToAmount);
                    break;
                }

            case SetVisibleCutsceneActionData setVisibleAction:
                {
                    // ADR-0346: instantaneous. Visibility only affects rendering (ADR-0256), so the entity goes on updating.
                    if (!string.IsNullOrEmpty(setVisibleAction.Group))
                    {
                        if (setVisibleAction.Visible is not { } groupVisible)
                        {
                            FailPlay(owner, $"SetVisible: the action on the render group '{setVisibleAction.Group}' has no visible value.", playToken);
                            yield break;
                        }

                        owner.SetGroupVisible(setVisibleAction.Group, groupVisible, playToken);
                        break;
                    }

                    Entity visibleEntity = ResolveEntity(world, owner, setVisibleAction.EntityName);
                    if (visibleEntity == null)
                    {
                        FailPlay(owner, $"SetVisible: entity '{setVisibleAction.EntityName}' was not found in the world.", playToken);
                        yield break;
                    }

                    if (setVisibleAction.Visible is not { } visible)
                    {
                        FailPlay(owner, $"SetVisible: the action on entity '{setVisibleAction.EntityName}' has no visible value.", playToken);
                        yield break;
                    }

                    // Attached before the change, so that the visibility is drawn with the step it changes at, together with
                    // everything else the cutscene changes at that step. The visibility alone: the action moves nothing (ADR-0463).
                    owner.AttachVisibilityForRendering(visibleEntity.RootComponent);
                    visibleEntity.IsVisible = visible;
                    break;
                }

            case SequenceCutsceneActionData sequenceAction:
                for (int index = 0; index < sequenceAction.Actions.Count; index++)
                {
                    yield return ExecuteAction(sequenceAction.Actions[index], world, owner, playToken);
                    if (owner.IsPlayAborted(playToken))
                    {
                        yield break;
                    }
                }

                break;

            case AtCutsceneActionData atAction:
                if (!owner.TryDrawSeconds(atAction, atAction.Seconds, atAction.RandomExtraSeconds, playToken, out float atSeconds))
                {
                    yield break;
                }

                if (atSeconds > 0f)
                {
                    yield return WaitFor(owner, atSeconds);
                    if (owner.IsPlayAborted(playToken))
                    {
                        yield break;
                    }
                }

                for (int index = 0; index < atAction.Actions.Count; index++)
                {
                    yield return ExecuteAction(atAction.Actions[index], world, owner, playToken);
                    if (owner.IsPlayAborted(playToken))
                    {
                        yield break;
                    }
                }

                break;

            case RandomChoiceCutsceneActionData choiceAction:
                // Then as a Sequence of the drawn child alone (ADR-0544): the others neither start nor are notified.
                if (!owner.TryDrawBranch(choiceAction, playToken, out int branch))
                {
                    yield break;
                }

                if (branch >= 0)
                {
                    yield return ExecuteAction(choiceAction.Actions[branch], world, owner, playToken);
                    if (owner.IsPlayAborted(playToken))
                    {
                        yield break;
                    }
                }

                break;

            case RepeatCutsceneActionData repeatAction:
                {
                    int repeatCount = repeatAction.Count.Value;
                    bool endless = repeatCount == 0;
                    if (!endless && repeatAction.Actions.Count == 0)
                    {
                        break;
                    }

                    for (int lap = 0; endless || lap < repeatCount; lap++)
                    {
                        bool framePassed = false;
                        long lapStartStep = owner.IsManualClock ? owner.ManualStepIndex : 0;
                        for (int index = 0; index < repeatAction.Actions.Count; index++)
                        {
                            // The child is driven here, to see whether it yields to the coroutine manager: a nested
                            // enumerator is followed, anything else it yields lets a frame pass.
                            var stack = new Stack<IEnumerator>();
                            stack.Push(ExecuteAction(repeatAction.Actions[index], world, owner, playToken));
                            try
                            {
                                while (stack.Count > 0)
                                {
                                    IEnumerator current = stack.Peek();
                                    if (!current.MoveNext())
                                    {
                                        (stack.Pop() as IDisposable)?.Dispose();
                                        continue;
                                    }

                                    if (current.Current is IEnumerator nested)
                                    {
                                        stack.Push(nested);
                                        continue;
                                    }

                                    framePassed = true;
                                    yield return current.Current;
                                }
                            }
                            finally
                            {
                                while (stack.Count > 0)
                                {
                                    (stack.Pop() as IDisposable)?.Dispose();
                                }
                            }

                            if (owner.IsPlayAborted(playToken))
                            {
                                yield break;
                            }
                        }

                        // On a game-driven clock a lap passes a step only when the step count advanced during it: a lap whose
                        // parallels end on the step they start yields handles yet takes no step (ADR-0306 D4).
                        if (owner.IsManualClock)
                        {
                            framePassed = owner.ManualStepIndex != lapStartStep;
                        }

                        if (endless && !framePassed)
                        {
                            FailPlay(owner, "Repeat: a lap of an endless repeat ended without a frame passing; add a Wait or another action that takes time.", playToken);
                            yield break;
                        }
                    }

                    break;
                }

            case ParallelCutsceneActionData parallelAction:
                if (parallelAction.Actions.Count == 0)
                {
                    break;
                }

                var handles = new List<CoroutineHandle>(parallelAction.Actions.Count);
                for (int index = 0; index < parallelAction.Actions.Count; index++)
                {
                    CoroutineHandle handle = owner.Coroutines.StartCoroutine(
                        ExecuteAction(parallelAction.Actions[index], world, owner, playToken),
                        owner,
                        $"Cutscene.Parallel[{index}]");
                    handles.Add(handle);
                }

                for (int index = 0; index < handles.Count; index++)
                {
                    yield return handles[index];
                    if (owner.IsPlayAborted(playToken))
                    {
                        yield break;
                    }
                }

                break;

            default:
                throw new InvalidOperationException($"Unsupported cutscene action data type: {action.GetType().FullName}");
        }

        owner.RaiseActionEnded(action, playToken);
    }

    /// <summary>
    /// The <c>PlayVideo</c> action: opens the screen, waits until none of its videos is playing, then removes it. The
    /// removal is in a <c>finally</c> so that a stopped cutscene takes its screen away too. When the world is cleared
    /// the views go with it and the removal finds nothing to do.
    /// </summary>
    /// <param name="open">Opens the screen: why it cannot, then the screen and the view it went on (both null when nothing opened).</param>
    internal static IEnumerator PlayVideoScreen(
        string target,
        Func<string, (string Failure, IUIScreen Screen, IUIViewRuntime View)> open,
        CutsceneDirector owner,
        int playToken)
    {
        var (failure, screen, view) = open(target);
        if (failure != null)
        {
            FailPlay(owner, failure, playToken);
            yield break;
        }

        // Under external view management nothing opened, so there is nothing to wait for.
        if (screen == null)
        {
            yield break;
        }

        try
        {
            if (screen is not DataDrivenScreen { VideoCount: > 0 } videoScreen)
            {
                FailPlay(owner, $"PlayVideo: screen '{target}' has no Video element.", playToken);
                yield break;
            }

            yield return new WaitForVideosInstruction(videoScreen);
        }
        finally
        {
            view.RemoveScreen(screen);
        }
    }

    private static AudioService GetAudioService(World world, CutsceneDirector owner)
        => owner?.EffectHost != null ? owner.EffectHost.Audio : world.Game?.AudioSystemComponent?.Service;

    /// <summary>True when the host of the play refuses a request to the running game: the action is then skipped.</summary>
    private static bool IsGameRequestRefused(CutsceneDirector owner, CutsceneActionData action)
        => owner.EffectHost != null && !owner.EffectHost.AllowGameRequest(action);

    /// <summary>
    /// Poses a clip on the steps of a game-driven clock from step 1 on (ADR-0304 P3, P5), until its end step, until another
    /// caller takes the component, or until the play is no longer the one playing: a clip posed by the director stops on its
    /// last pose when the play ends, even a looping one. <paramref name="waitFirst"/> lets a step pass before step 1, for a
    /// routine that runs inline on step 0. An entity that leaves the world fails a play that waits for the clip.
    /// </summary>
    private static IEnumerator PoseClipOnSteps(ClipDrive drive, World world, Entity entity, int playToken, bool waitFirst, bool failOnLeave)
    {
        for (int step = 1; ; step++)
        {
            if (waitFirst || step > 1)
            {
                yield return null;
            }

            if (drive.Owner.IsPlayAborted(playToken) || !drive.Owner.IsPlayingToken(playToken))
            {
                yield break;
            }

            if (!IsEntityInWorld(world, entity))
            {
                if (failOnLeave)
                {
                    FailPlay(drive.Owner, $"PlayClip: entity '{drive.Action.EntityName}' left the world while clip '{drive.Action.Clip}' was playing.", playToken);
                }

                yield break;
            }

            if (!drive.Pose(step))
            {
                yield break;
            }
        }
    }

    /// <summary>
    /// What a FollowPath action follows, copied once when it starts so that an update allocates nothing: the times and the
    /// positions of the points, their events, the segment the last time fell in and the next event to raise. The position at a
    /// time is a function of the points and of that time only, so it does not depend on the rate of the updates.
    /// </summary>
    private sealed class FollowPathDrive
    {
        private readonly FollowPathCutsceneActionData _action;
        private readonly SceneComponent _root;
        private readonly CharacterControllerComponent _controller;
        private readonly float[] _times;
        private readonly Vector3[] _positions;
        private readonly EventCutsceneActionData[] _events;
        private int _segment;
        private int _nextEvent;
        private bool _controllerSuspended;

        // The paths that hold a controller suspended, counted per controller: the first one keeps the mode to give back, the last
        // one to end gives it back. A play that replaces another, or two paths of a Parallel on one entity, overlap: the old path
        // releases its hold only when its coroutine is disposed, after the new path has started, and a hold of its own would give
        // the controller its mode back in the middle of the new path. Weak keys: a controller that leaves keeps nothing alive.
        private static readonly ConditionalWeakTable<CharacterControllerComponent, ControllerSuspension> Suspensions = new();

        /// <summary>The thousandth of a step of <see cref="CutsceneDirector.StepsFor(double)"/>.</summary>
        private const double StepTolerance = 0.001;

        private sealed class ControllerSuspension
        {
            public int Count;
            public CharacterControlMode Mode;
        }

        // Orientation along the path: the start orientation, the vertical axis of the world, the forward axis of the start
        // projected on the horizontal plane, and the offset in radians. Each turn is worked out from the start orientation, as
        // FaceEntity does, so that the offset is never added twice.
        private readonly bool _orients;
        private readonly Quaternion _startOrientation;
        private readonly Vector3 _up;
        private readonly Vector3 _startForward;
        private readonly float _yawOffset;

        // The trajectory of a path with a shape, an ease or a turn time (ADR-0638); null for a path without them, which keeps
        // its linear computation below, to the bit.
        private readonly CutscenePath _path;

        public FollowPathDrive(FollowPathCutsceneActionData action, SceneComponent root, CharacterControllerComponent controller, Vector3 up, Vector3 startForward)
        {
            _action = action;
            _root = root;
            _controller = controller;
            _orients = action.Orient == FollowPathOrientation.Path;
            _startOrientation = root.Orientation;
            _up = up;
            _startForward = startForward;
            _yawOffset = MathHelper.ToRadians(action.YawOffsetDegrees.GetValueOrDefault());
            int count = action.Points.Count;
            _times = new float[count];
            _positions = new Vector3[count];
            _events = new EventCutsceneActionData[count];
            for (int index = 0; index < count; index++)
            {
                FollowPathPoint point = action.Points[index];
                _times[index] = point.Time.GetValueOrDefault();
                _positions[index] = point.Position.GetValueOrDefault();
                _events[index] = point.Event;
            }

            if (action.Shape != FollowPathShape.Linear || action.Ease != FollowPathEase.None || (_orients && action.TurnSeconds > 0f))
            {
                _path = new CutscenePath();
                _path.SetPoints(action.Points, action.Shape, action.Ease, up, action.TurnSeconds);
            }
        }

        /// <summary>
        /// Poses the entity at <paramref name="time"/> seconds since the start of the action, then raises, in the order of the
        /// points, the events of the points whose time it has reached. False when a handler stopped or replaced the play: nothing
        /// more is raised, and the action must end without moving the entity again. An entity with a
        /// <see cref="CharacterControllerComponent"/> is posed through <see cref="CharacterControllerComponent.Teleport(Vector3)"/>,
        /// so that the controller takes the triangle under its new place and keeps no intent nor velocity of its own; the heading
        /// mode puts the root on the plane of that triangle, so the whole position of the path is written again after it.
        /// </summary>
        public bool Advance(double time, CutsceneDirector owner, int playToken)
        {
            Vector3 position = _path?.PositionAt(time) ?? PositionAt(time);
            if (_controller != null)
            {
                _controller.Teleport(position);
            }

            if (_root.Position != position)
            {
                _root.Position = position;
            }

            if (_orients)
            {
                Orient(time);
            }

            // On a game-driven clock, the event of a point is raised on the step StepsFor gives its time, by the same thousandth
            // of a step (ADR-0304 P2): step 6 of 60 a second reaches a point at 0.1 s, though 6 / 60 is a hair under 0.1f.
            double reached = owner.IsManualClock ? time + StepTolerance / owner.StepsPerSecond : time;
            while (_nextEvent < _times.Length && _times[_nextEvent] <= reached)
            {
                EventCutsceneActionData pointEvent = _events[_nextEvent];
                _nextEvent++;
                if (pointEvent == null)
                {
                    continue;
                }

                owner.RaiseEvent(pointEvent, playToken);
                if (owner.IsPlayAborted(playToken))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Sets a character controller to <see cref="CharacterControlMode.Disabled"/> for the time of the path, so that its own
        /// update, which runs after the coroutines in the same update of the world, applies no gravity, ground snap or move to
        /// the pose of the path (measured by the tests of the controller modes: each mode changed the height otherwise). The
        /// mode to give back is the one the controller had when the first of the paths that hold it started, or the one another
        /// caller set since, when it is not Disabled.
        /// </summary>
        public void SuspendController()
        {
            if (_controller == null || _controllerSuspended)
            {
                return;
            }

            if (!Suspensions.TryGetValue(_controller, out ControllerSuspension suspension))
            {
                suspension = new ControllerSuspension();
                Suspensions.Add(_controller, suspension);
            }

            if (suspension.Count == 0 || _controller.ControlMode != CharacterControlMode.Disabled)
            {
                suspension.Mode = _controller.ControlMode;
            }

            suspension.Count++;
            _controllerSuspended = true;
            _controller.SetControlModeFromEngine(CharacterControlMode.Disabled);
        }

        /// <summary>
        /// Releases the hold of this path. The last path to release it gives the controller back its mode, unless another caller
        /// set a mode meanwhile. Runs once, whether the action ends, fails or the play is stopped.
        /// </summary>
        public void RestoreController()
        {
            if (!_controllerSuspended)
            {
                return;
            }

            _controllerSuspended = false;
            if (!Suspensions.TryGetValue(_controller, out ControllerSuspension suspension) || --suspension.Count > 0)
            {
                return;
            }

            if (_controller.ControlMode == CharacterControlMode.Disabled)
            {
                _controller.SetControlModeFromEngine(suspension.Mode);
            }
        }

        /// <summary>
        /// Turns the entity about the vertical axis so that its forward axis, plus the offset, follows the horizontal direction of
        /// the segment the last time fell in (the first one before the time of the first point, the last one after the time of
        /// the last point), by the rule of FaceEntity. A segment with no horizontal length, or a path of one point, leaves the
        /// orientation as it is. A path with a shape, an ease or a turn time takes the direction of its trajectory instead
        /// (<see cref="CutscenePath.TryGetHeading"/>).
        /// </summary>
        private void Orient(double time)
        {
            if (_times.Length < 2)
            {
                return;
            }

            Vector3 direction;
            if (_path != null)
            {
                if (!_path.TryGetHeading(time, out direction))
                {
                    return;
                }
            }
            else
            {
                direction = _positions[_segment + 1] - _positions[_segment];
                direction -= _up * Vector3.Dot(direction, _up);
                if (direction.LengthSquared() < PlanarEpsilonSquared)
                {
                    return;
                }
            }

            float yaw = MathF.Atan2(Vector3.Dot(_up, Vector3.Cross(_startForward, direction)), Vector3.Dot(_startForward, direction)) + _yawOffset;
            _root.Orientation = Quaternion.Normalize(Quaternion.Concatenate(_startOrientation, Quaternion.CreateFromAxisAngle(_up, yaw)));
        }

        /// <summary>The first point before its time, the last one from its time on, the linear position between two points.</summary>
        private Vector3 PositionAt(double time)
        {
            int last = _times.Length - 1;
            if (last == 0 || time <= _times[0])
            {
                return _positions[0];
            }

            if (time >= _times[last])
            {
                _segment = last - 1;
                return _positions[last];
            }

            while (_segment > 0 && time < _times[_segment])
            {
                _segment--;
            }

            while (_segment < last - 1 && time >= _times[_segment + 1])
            {
                _segment++;
            }

            float from = _times[_segment];
            float to = _times[_segment + 1];
            float amount = (float)((time - from) / (to - from));
            return Vector3.Lerp(_positions[_segment], _positions[_segment + 1], amount);
        }
    }

    /// <summary>
    /// The pose of a clip at the steps of a game-driven clock (ADR-0304): step k shows start + (k + 0.5) / rate × speed (ADR-0305
    /// D3), clamped to the duration of a clip that is not looped, and the end step, P2 applied to (duration − start) / speed,
    /// shows the duration, which
    /// raises the finished signal. Before the end step, the pose stays just under the duration, so that the clip ends on that
    /// step and no sooner.
    /// </summary>
    private sealed class ClipDrive
    {
        private static AnimationClip FindClip(SkinnedMeshComponent mesh, string name)
        {
            IReadOnlyList<AnimationClip> clips = mesh.AnimationClips;
            for (int index = 0; index < clips.Count; index++)
            {
                if (string.Equals(clips[index].Name, name, StringComparison.Ordinal))
                {
                    return clips[index];
                }
            }

            return null;
        }

        private readonly int _generation;
        private readonly int _endStep;
        private readonly float _duration;
        private readonly float _stepSeconds;
        private readonly double _startSeconds;

        /// <summary>
        /// <paramref name="startSeconds"/> is the start time of the clip (ADR-0305), already brought into the clip by
        /// <see cref="TryStartPlayClip"/>: the clip is seeked there, and its steps go on from it (D3).
        /// </summary>
        public ClipDrive(PlayClipCutsceneActionData action, CutsceneDirector owner, SkinnedMeshComponent mesh, int generation, float startSeconds)
        {
            Action = action;
            Owner = owner;
            Mesh = mesh;
            _generation = generation;
            _stepSeconds = 1f / owner.StepsPerSecond;
            _startSeconds = startSeconds;
            AnimationClip clip = FindClip(mesh, action.Clip);
            _duration = clip?.DurationSeconds ?? 0f;
            double remaining = _duration - startSeconds;
            _endStep = action.Loop ? -1 : remaining > 0d ? owner.StepsFor(remaining / action.Speed) : 0;
        }

        public PlayClipCutsceneActionData Action { get; }

        public CutsceneDirector Owner { get; }

        public SkinnedMeshComponent Mesh { get; }

        /// <summary>Poses step <paramref name="step"/>; false when the action is over (end step reached or component taken).</summary>
        public bool Pose(int step)
        {
            if (Mesh.AnimationPlayGeneration != _generation)
            {
                return false;
            }

            bool end = _endStep >= 0 && step >= _endStep;
            double time = _startSeconds + (step + 0.5d) / Owner.StepsPerSecond * Action.Speed;
            if (!Action.Loop)
            {
                time = end ? _duration : Math.Min(time, MathF.BitDecrement(_duration));
            }

            AnimationState expectedState = Owner.SampleClipAnchorPoses ? Mesh.CurrentAnimationState : null;
            int anchorRevision = Owner.SampleClipAnchorPoses ? Mesh.CameraAnchorRevision : 0;
            Mesh.DriveAnimation((float)time, _stepSeconds);
            if (Owner.SampleClipAnchorPoses)
            {
                double anchorTime = _startSeconds + (double)step / Owner.StepsPerSecond * Action.Speed;
                if (!Action.Loop)
                {
                    anchorTime = end ? _duration : Math.Min(anchorTime, MathF.BitDecrement(_duration));
                }

                Mesh.SampleCameraAnchorPose(expectedState, _generation, anchorRevision, (float)time, (float)anchorTime);
            }
            if (Owner.RenderInterpolationClock != null && Mesh.AnimationPlayGeneration == _generation)
            {
                // Drawn interpolated, step k shows key k (ADR-0350 D5): the state keeps the middle of the step.
                double renderTime = _startSeconds + (double)step / Owner.StepsPerSecond * Action.Speed;
                Mesh.SetRenderAnimationTime((float)(Action.Loop ? renderTime : Math.Min(renderTime, _duration)));
            }

            return !end && Mesh.AnimationPlayGeneration == _generation;
        }
    }

    /// <summary>
    /// The wait of a positive duration: in seconds of the world for a director the world advances, in whole steps for a
    /// director on a game-driven clock, so that it ends on the step P2 of ADR-0304 gives, without a float remainder.
    /// </summary>
    private static void ResetIfPlacement(CutsceneDirector owner, SceneComponent root, float seconds)
    {
        // A gesture of no duration places the entity: drawn interpolated, the jump is not drawn as a movement. The skeletons
        // of the entity note the placement before the root is reset: at the capture of the step, one whose new pose
        // compensates the jump is cut with the root, the others keep their own render pose (ADR-0379).
        if (seconds <= 0f && owner.RenderInterpolationClock != null && ReferenceEquals(root.RenderInterpolationClock, owner.RenderInterpolationClock))
        {
            root.NotePlacement();
            root.ResetTransformInterpolation();
        }
    }

    private static ICoroutineInstruction WaitFor(CutsceneDirector owner, float seconds)
        => owner.IsManualClock ? new WaitForFrames(owner.StepsFor(seconds)) : new WaitForSeconds(seconds);

    private static float GetRampWeight(CutsceneRampInterpolation interpolation, float progress) => interpolation switch
    {
        CutsceneRampInterpolation.Ease => CameraShotBlend.EaseWeight(progress),
        CutsceneRampInterpolation.Accelerate => progress * progress,
        CutsceneRampInterpolation.Decelerate => 1f - ((1f - progress) * (1f - progress)),
        _ => progress,
    };

    /// <summary>
    /// The progress of an interpolated gesture: elapsed seconds over its duration for a director the world advances, elapsed
    /// steps over its step count for a director on a game-driven clock (ADR-0304 P2). The step count is at least 1.
    /// </summary>
    private static float GestureProgress(CutsceneDirector owner, double startSeconds, long startStep, float seconds, int steps)
        => steps > 0
            ? (float)((double)(owner.PlayElapsedFrames - startStep) / steps)
            : (float)((owner.PlayElapsedSeconds - startSeconds) / seconds);

    /// <summary>
    /// Shows the line of a ShowDialogue action (ADR-0569), and gives what the action waits for, or null when it ends at once: it does
    /// not wait for the player, or no view shows the box. The host of the play may answer in place of the player.
    /// </summary>
    private static bool TryShowDialogue(
        ShowDialogueCutsceneActionData action, World world, CutsceneDirector owner, int playToken, out WaitDialogueInstruction wait, out string failure)
    {
        wait = null;
        float? readSeconds = action.AcceptsInput ? owner.EffectHost?.GetDialogueReadSeconds(action) : null;
        bool waitsForPlayer = action.AcceptsInput && readSeconds == null;
        if (waitsForPlayer && world.Game?.UIInputMapping == null)
        {
            failure = $"the box '{action.Box}' waits for the player, but the project has no UIInputMapping: no key would continue it. Set UIInputMapping in the project, or accepts_input to false.";
            return false;
        }

        if (!TryGetDialogueLine(action, world, out DialogueLine line, out failure)
            || !owner.DialogueBoxes.TryShow(action, line, waitsForPlayer, out DialogueScreen screen, out failure))
        {
            return false;
        }

        ICoroutineInstruction delay = null;
        if (readSeconds != null)
        {
            var typing = new DialogueRevealSchedule();
            typing.Reset(line.Text, line.Attributes, owner.DialogueBoxes.GetCharactersPerSecond(action));
            delay = WaitFor(owner, (float)(typing.DurationSeconds + readSeconds.Value));
        }

        if (delay != null || (waitsForPlayer && screen != null))
        {
            wait = new WaitDialogueInstruction(owner, playToken, action.Box, screen, line, delay);
        }

        return true;
    }

    /// <summary>Gives the line of a ShowDialogue action. Its dialogue asset is held for that time alone (ADR-0037): only its text is read.</summary>
    private static bool TryGetDialogueLine(ShowDialogueCutsceneActionData action, World world, out DialogueLine line, out string failure)
    {
        AssetHandle<DialogueAsset> handle = null;
        try
        {
            return CutsceneDialogueLines.TryGetLine(
                action,
                nameOrId =>
                {
                    if (CutsceneDialogueLines.FindAsset(nameOrId) is not { } info)
                    {
                        return null;
                    }

                    AssetContentManager assets = world.Game?.AssetContentManager ?? throw new InvalidOperationException("this world has no game to load assets with.");
                    handle = assets.Acquire<DialogueAsset>(info.Id);
                    return handle.Asset;
                },
                out line,
                out failure);
        }
        catch (Exception exception)
        {
            line = null;
            failure = $"dialogue '{action.Dialogue}' cannot be loaded: {exception.Message}";
            return false;
        }
        finally
        {
            handle?.Dispose();
        }
    }

    /// <summary>Fails the play and logs the reason once: the action ends here, so this runs once per play.</summary>
    private static void FailPlay(CutsceneDirector owner, string reason, int playToken)
    {
        Logs.WriteError($"Cutscene action failed: {reason}");
        owner.MarkRuntimeFailure(reason, playToken);
    }

    /// <summary>
    /// A FadeScreen on a game-driven clock (ADR-0434 D1): over F steps, step k of the action poses k / F of the way and step F
    /// the exact target; the next action runs on step F + 1, as on the world's director. No duration poses the target and the
    /// next action runs on the same step. Without a <paramref name="service"/> the steps still pass. A fade the end of its play
    /// interrupts is finished by the director (ADR-0434 D5): a stopped coroutine is disposed only at the next step. Nothing is
    /// allocated per step.
    /// </summary>
    private static IEnumerator RunSteppedScreenFade(FadeScreenCutsceneActionData action, ScreenEffectService service, World world, CutsceneDirector owner, int playToken)
    {
        int steps = action.DurationSeconds > 0f ? owner.StepsFor(action.DurationSeconds) : 0;
        AssetHandle<Assets.Textures.Texture> maskHold = null;
        if (action.Mask != null && service != null)
        {
            (maskHold, string maskFailure) = AcquireMaskTexture(action, world);
            if (maskFailure != null)
            {
                FailPlay(owner, maskFailure, playToken);
                yield break;
            }
        }

        CutsceneSteppedScreenFade fade = null;
        try
        {
            if (service != null)
            {
                fade = new CutsceneSteppedScreenFade(service, action, steps, maskHold == null ? null : new ScreenTransitionMask(maskHold.Asset.Resource));
                if (steps == 0)
                {
                    fade.Finish();
                    yield break;
                }

                owner.AddSteppedScreenFade(fade);
            }

            for (int step = 1; step <= steps; step++)
            {
                fade?.PoseStep(step);
                yield return null;
            }
        }
        finally
        {
            owner.RemoveSteppedScreenFade(fade);
            maskHold?.Dispose();
        }
    }

    /// <summary>
    /// Sets the order, then the layer, and starts the ramp of the explicit form of FadeScreen (ADR-0340). The order is
    /// always set, null when the action has no <c>sort_order</c>, so the order of an earlier fade never applies (ADR-0391).
    /// </summary>
    private static void StartExplicitScreenFade(ScreenEffectService service, FadeScreenCutsceneActionData action)
    {
        Color from = action.From.GetValueOrDefault();
        Color to = action.To.GetValueOrDefault();
        float duration = Math.Max(0f, action.DurationSeconds);
        service.SortOrder = action.SortOrder;
        service.Layer = action.Layer.GetValueOrDefault(ScreenEffectLayer.BelowUI);
        if (action.WipeEdge is { } wipeEdge)
        {
            service.StartFade(
                from.R, from.G, from.B, from.A,
                to.R, to.G, to.B, to.A,
                duration,
                action.BlendMode,
                wipeEdge,
                action.WipeFrom.GetValueOrDefault(1f),
                action.WipeTo.GetValueOrDefault(1f));
        }
        else
        {
            service.StartFade(
                from.R, from.G, from.B, from.A,
                to.R, to.G, to.B, to.A,
                duration,
                action.BlendMode);
        }
    }

    /// <summary>Sets the order, then the layer, and starts the ramp of a FadeScreen through a mask texture (ADR-0343).</summary>
    private static void StartMaskScreenFade(ScreenEffectService service, FadeScreenCutsceneActionData action, Microsoft.Xna.Framework.Graphics.Texture2D texture)
    {
        Color from = action.From.GetValueOrDefault();
        Color to = action.To.GetValueOrDefault();
        service.SortOrder = action.SortOrder;
        service.Layer = action.Layer.GetValueOrDefault(ScreenEffectLayer.BelowUI);
        service.StartFade(
            from.R, from.G, from.B, from.A,
            to.R, to.G, to.B, to.A,
            Math.Max(0f, action.DurationSeconds),
            action.BlendMode,
            new ScreenTransitionMask(texture),
            action.MaskFrom.GetValueOrDefault(),
            action.MaskTo.GetValueOrDefault(),
            action.MaskSoftness.GetValueOrDefault(FadeScreenCutsceneActionData.DefaultMaskSoftness),
            action.MaskInvert.GetValueOrDefault());
    }

    /// <summary>
    /// Takes a hold on the texture asset of the mask of a FadeScreen and loads its image (ADR-0343), or says why it cannot:
    /// no running game, no texture asset of that name or id, or an image that cannot be read.
    /// </summary>
    private static (AssetHandle<Assets.Textures.Texture> Hold, string Failure) AcquireMaskTexture(FadeScreenCutsceneActionData action, World world)
    {
        CasaEngineGame game = world.Game;
        if (game?.AssetContentManager == null)
        {
            return (null, $"FadeScreen: mask '{action.Mask}' needs a running game to read its texture, and this world has none.");
        }

        AssetHandle<Assets.Textures.Texture> hold = null;
        try
        {
            hold = game.AssetContentManager.Acquire<Assets.Textures.Texture>(GameManager.FindTextureAsset(action.Mask).Id);
            hold.Asset.Load(game.AssetContentManager);
            if (hold.Asset.Resource == null)
            {
                hold.Dispose();
                return (null, $"FadeScreen: mask '{action.Mask}' has no image.");
            }

            return (hold, null);
        }
        catch (Exception exception)
        {
            hold?.Dispose();
            return (null, $"FadeScreen: mask '{action.Mask}' cannot be used. {exception.Message}");
        }
    }

    /// <summary>The service the fades and the veils of <paramref name="owner"/> use: the one of its host when it has one, else the game's; null without any.</summary>
    internal static ScreenEffectService GetScreenEffectService(World world, CutsceneDirector owner)
        => owner?.EffectHost != null ? owner.EffectHost.ScreenEffects : world.Game?.ScreenEffectComponent?.Service;

    /// <summary>
    /// Acquires the <see cref="SoundAsset"/> for the duration of the action alone (ADR-0037): the handle
    /// is given back before this method returns, once <paramref name="useAsset"/> has read from it
    /// everything <c>AudioService.PlaySound</c> and <c>MusicPlayer.Play</c> need - both only read the
    /// asset synchronously to start playback, they do not keep it.
    /// </summary>
    private static void WithSoundAsset(World world, Guid soundAssetId, Action<SoundAsset> useAsset)
    {
        if (soundAssetId == Guid.Empty || world.Game == null)
        {
            return;
        }

        try
        {
            using var soundAssetHandle = world.Game.AssetContentManager.Acquire<SoundAsset>(soundAssetId);
            useAsset(soundAssetHandle.Asset);
        }
        catch (Exception exception)
        {
            Logs.WriteException(new Exception($"Cutscene cannot load sound asset '{soundAssetId}'.", exception));
        }
    }

    /// <summary>Plays the sound on the service of the game, with no host involved (kept for the tests that reach it by reflection).</summary>
    private static void PlaySound(PlaySoundCutsceneActionData action, World world)
        => PlaySound(action, world, GetAudioService(world, null));

    /// <summary>Plays the sound without a position. Returns the voice, or <see cref="AudioVoiceHandle.None"/> when nothing started.</summary>
    private static AudioVoiceHandle PlaySound(PlaySoundCutsceneActionData action, World world, AudioService audioService)
    {
        if (audioService == null)
        {
            return AudioVoiceHandle.None;
        }

        AudioVoiceHandle voice = AudioVoiceHandle.None;
        WithSoundAsset(world, action.SoundAssetId, asset =>
        {
            var overrides = new SoundPlaybackOverrides(
                volume: asset.Volume * action.Volume,
                busName: action.BusName);

            voice = audioService.PlaySound(asset, overrides, GetVoiceOwner(action.Lifetime, world));
        });

        return voice;
    }

    /// <summary>A sound with a name belongs to its play (ADR-0419); one without a name plays on, as before.</summary>
    private static void HoldNamedSound(CutsceneDirector owner, PlaySoundCutsceneActionData action, AudioService audioService, AudioVoiceHandle voice, Entity entity, int playToken)
    {
        if (!string.IsNullOrEmpty(action.Name) && voice != AudioVoiceHandle.None)
        {
            owner.HoldSound(audioService, voice, action.Name, entity, playToken);
        }
    }

    /// <summary>
    /// The same sound, with the same overrides, owner and lifetime, played at <paramref name="position"/> (ADR-0303). A sound
    /// whose asset is not spatial plays as <see cref="PlaySound(PlaySoundCutsceneActionData, World, AudioService)"/> does: the
    /// position only matters to a spatial asset. Returns the voice, which a follow moves (ADR-0317), or
    /// <see cref="AudioVoiceHandle.None"/> when nothing started.
    /// </summary>
    private static AudioVoiceHandle PlaySoundAt(PlaySoundCutsceneActionData action, World world, AudioService audioService, System.Numerics.Vector3 position)
    {
        if (audioService == null)
        {
            return AudioVoiceHandle.None;
        }

        AudioVoiceHandle voice = AudioVoiceHandle.None;
        WithSoundAsset(world, action.SoundAssetId, asset =>
        {
            var overrides = new SoundPlaybackOverrides(
                volume: asset.Volume * action.Volume,
                busName: action.BusName);

            voice = audioService.PlaySoundAt(asset, position, overrides, GetVoiceOwner(action.Lifetime, world));
        });

        return voice;
    }

    /// <summary>
    /// ADR-0317 P4: moves a voice to its source on each update of the director, from the step it starts on. Stops, leaving the voice
    /// at its last position, at the first of: the play is aborted or no longer the one playing (as <see cref="PoseClipOnSteps"/>),
    /// the voice is gone, the entity left the world, or the source can no longer be read. Allocates nothing per update.
    /// </summary>
    private static IEnumerator FollowSoundSource(CutsceneDirector owner, World world, AudioService audioService, AudioVoiceHandle voice, SoundSource source, int playToken)
    {
        while (!owner.IsPlayAborted(playToken)
               && owner.IsPlayingToken(playToken)
               && audioService.IsAlive(voice)
               && IsEntityInWorld(world, source.Entity)
               && TryGetSoundSourcePosition(source, out System.Numerics.Vector3 position))
        {
            audioService.SetVoicePosition(voice, position);
            yield return null;
        }
    }

    /// <summary>
    /// What a PlaySound action with an entity is played at (ADR-0303, ADR-0317): the root component of the entity, or with a
    /// bone a joint of the mesh <c>PlayClip</c> would use. Read once when the action starts, again on each update when it follows.
    /// </summary>
    internal readonly struct SoundSource
    {
        public SoundSource(Entity entity, SkinnedMeshComponent mesh, SkeletonDefinition skeleton, int joint)
        {
            Entity = entity;
            Mesh = mesh;
            Skeleton = skeleton;
            Joint = joint;
        }

        public Entity Entity { get; }

        /// <summary>The mesh whose joint the sound is at, or null for the root of the entity.</summary>
        public SkinnedMeshComponent Mesh { get; }

        /// <summary>The skeleton <see cref="Joint"/> was found in: a mesh that changes skeleton no longer has that joint.</summary>
        public SkeletonDefinition Skeleton { get; }

        public int Joint { get; }
    }

    /// <summary>
    /// The source of a PlaySound action with an entity, resolved when the action starts. Fails, naming the entity, when it is
    /// not in the world or has no root component; with a bone, also naming the bone, when the entity has no
    /// <see cref="SkinnedMeshComponent"/>, the mesh has no pose, or its skeleton has no such joint (ADR-0317 P2).
    /// </summary>
    private static bool TryGetSoundSource(PlaySoundCutsceneActionData action, World world, CutsceneDirector owner, out SoundSource source, out string failure)
    {
        source = default;
        Entity entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failure = $"PlaySound: entity '{action.EntityName}' was not found in the world.";
            return false;
        }

        if (entity.RootComponent == null)
        {
            failure = $"PlaySound: entity '{action.EntityName}' has no root component to play the sound at.";
            return false;
        }

        if (string.IsNullOrEmpty(action.Bone))
        {
            source = new SoundSource(entity, null, null, -1);
            failure = null;
            return true;
        }

        return TryGetJointSource("PlaySound", entity, action.EntityName, action.Bone, out source, out failure);
    }

    /// <summary>
    /// The joint <paramref name="bone"/> of the mesh <c>PlayClip</c> would animate on <paramref name="entity"/> (ADR-0317 P2,
    /// shared with the camera track that follows a bone, ADR-0347). Fails naming the entity and the bone, with the name of the
    /// action first, when the entity has no <see cref="SkinnedMeshComponent"/>, the mesh has no pose, or its skeleton has no such joint.
    /// </summary>
    internal static bool TryGetJointSource(string actionName, Entity entity, string entityName, string bone, out SoundSource source, out string failure)
    {
        source = default;

        // The mesh PlayClip would animate (ADR-0303 P1), so a sound placed on a bone follows the clip a sequence plays.
        SkinnedMeshComponent mesh = entity.RootComponent as SkinnedMeshComponent ?? entity.GetComponent<SkinnedMeshComponent>();
        if (mesh == null)
        {
            failure = $"{actionName}: entity '{entityName}' has no SkinnedMeshComponent to find bone '{bone}'.";
            return false;
        }

        SkeletonPoseModel pose = mesh.CurrentModelPose;
        if (pose == null)
        {
            failure = $"{actionName}: entity '{entityName}' has no animated pose to find bone '{bone}'.";
            return false;
        }

        if (!pose.Skeleton.TryGetJointIndex(bone, out int joint))
        {
            failure = $"{actionName}: bone '{bone}' was not found in the skeleton of entity '{entityName}'.";
            return false;
        }

        source = new SoundSource(entity, mesh, pose.Skeleton, joint);
        failure = null;
        return true;
    }

    /// <summary>The seconds a point moves on the clock: its linear or ease law, and its orbit (ADR-0387 P8), the longest.</summary>
    private static float TimedSeconds(CameraShotPointState point)
        => point == null ? 0f : Math.Max(point.Curve is CameraShotCurve.Linear or CameraShotCurve.Ease ? point.Seconds : 0f, point.OrbitSeconds);

    private static bool IsDampPending(CameraShotPointState point)
        => point != null && point.Curve == CameraShotCurve.Damp && !point.Finished && !point.Dead;

    /// <summary>Checks the camera and the settings of a CameraShake, then starts it. A failure leaves the view as it is.</summary>
    private static bool TryStartCameraShake(CameraShakeCutsceneActionData action, World world, CutsceneDirector owner, out string failure)
    {
        Entity cameraEntity = ResolveEntity(world, owner, action.EntityName);
        if (cameraEntity == null)
        {
            failure = $"CameraShake: entity '{action.EntityName}' was not found in the world.";
            return false;
        }

        PerspectiveCameraComponent camera = cameraEntity.GetComponent<PerspectiveCameraComponent>();
        if (camera == null)
        {
            failure = $"CameraShake: entity '{action.EntityName}' has no PerspectiveCameraComponent.";
            return false;
        }

        CameraShakeSettings settings = action.ToSettings();
        if (settings.GetError() is { } error)
        {
            failure = $"CameraShake.{error}";
            return false;
        }

        owner.StartCameraShake(camera, in settings);
        failure = null;
        return true;
    }

    // Applies the value at once when the action has no duration (ramp is then null), or gives the ramp to follow. Everything
    // is checked before anything changes.
    private static bool TryStartParticleParameter(
        SetParticleParameterCutsceneActionData action, World world, CutsceneDirector owner, out CutsceneParticleRamp ramp, out float from, out string failure)
    {
        ramp = null;
        from = 0f;
        Entity entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failure = $"SetParticleParameter: entity '{action.EntityName}' was not found in the world.";
            return false;
        }

        // The root, the listed components, and what hangs under either of them, like Entity.GetComponent.
        ParticleSystemComponent particles = null;
        int count = 0;
        CountParticles(entity.RootComponent, ref particles, ref count);
        foreach (EntityComponent listed in entity.Components)
        {
            CountParticles(listed, ref particles, ref count);
        }

        if (count != 1)
        {
            failure = $"SetParticleParameter: entity '{action.EntityName}' must have exactly one ParticleSystemComponent, but has {count}.";
            return false;
        }

        if (!particles.TryGetParameter(action.Parameter, out from))
        {
            failure = $"SetParticleParameter: the particle effect of entity '{action.EntityName}' has no number parameter '{action.Parameter}'.";
            return false;
        }

        failure = null;
        float to = action.Value ?? from;
        owner.ReleaseParticleParameter(particles, action.Parameter);
        if (action.Duration > 0f)
        {
            ramp = owner.AddParticleRamp(particles, action.Parameter, to);
        }
        else
        {
            particles.SetParameter(action.Parameter, to);
        }

        return true;
    }

    private static void CountParticles(EntityComponent component, ref ParticleSystemComponent particles, ref int count)
    {
        if (component is ParticleSystemComponent found)
        {
            particles = found;
            count++;
        }

        if (component is SceneComponent scene)
        {
            for (int index = 0; index < scene.Children.Count; index++)
            {
                CountParticles(scene.Children[index], ref particles, ref count);
            }
        }
    }

    // Linear over the play clock, like MoveBy. A play that ends first leaves the final value to the director.
    private static IEnumerator FollowParticleRamp(CutsceneDirector owner, CutsceneParticleRamp ramp, float from, float seconds, int playToken)
    {
        double start = owner.PlayElapsedSeconds;
        long startStep = owner.PlayElapsedFrames;
        int steps = owner.IsManualClock ? owner.StepsFor(seconds) : 0;
        while (!ramp.IsDone)
        {
            yield return null;
            if (owner.IsPlayAborted(playToken) || ramp.IsDone)
            {
                yield break;
            }

            float progress = GestureProgress(owner, start, startStep, seconds, steps);
            if (progress >= 1f)
            {
                break;
            }

            ramp.Component.SetParameter(ramp.Parameter, from + ((ramp.To - from) * progress));
        }

        ramp.Finish();
    }

    /// <summary>
    /// Resolves the points of a CameraShot action and starts them on the camera (ADR-0355). Everything is checked before
    /// anything changes. Says why it cannot, naming the entity, the point and what is missing.
    /// </summary>
    private static bool TryStartCameraShot(CameraShotCutsceneActionData action, World world, CutsceneDirector owner, int playToken, out CameraShotPointState eye, out CameraShotPointState focus, out string failure)
    {
        eye = null;
        focus = null;
        Entity cameraEntity = ResolveEntity(world, owner, action.EntityName);
        if (cameraEntity == null)
        {
            failure = $"CameraShot: entity '{action.EntityName}' was not found in the world.";
            return false;
        }

        PerspectiveCameraComponent camera = cameraEntity.GetComponent<PerspectiveCameraComponent>();
        if (camera == null)
        {
            failure = $"CameraShot: entity '{action.EntityName}' has no PerspectiveCameraComponent.";
            return false;
        }

        if (camera.Parent != null || cameraEntity.Parent != null)
        {
            failure = $"CameraShot: the camera of entity '{action.EntityName}' has a parent; a camera shot poses a camera that has none (its position and its target are world coordinates).";
            return false;
        }

        string cutsceneName = owner.CurrentCutsceneName;
        if (action.Eye != null && !TryBuildShotPoint(action.Eye, true, "eye", action, cameraEntity, world, owner, cutsceneName, out eye, out failure))
        {
            return false;
        }

        if (action.Focus != null && !TryBuildShotPoint(action.Focus, false, "focus", action, cameraEntity, world, owner, cutsceneName, out focus, out failure))
        {
            return false;
        }

        // ADR-0387 P1: a relative eye needs a centre when it starts: this focus, the live focus of the shot, or the kept target.
        if (eye != null && eye.IsRelative && focus == null && !camera.KeptTarget.HasValue && !owner.HasLiveCameraShotFocus(camera, playToken))
        {
            failure = $"CameraShot: the eye is relative to the focus, but camera '{action.EntityName}' has no focus.";
            return false;
        }

        owner.StartCameraShot(camera, cameraEntity.GetComponent<CameraTrackComponent>(), eye, focus, playToken);
        failure = null;
        return true;
    }

    private static bool TryBuildShotPoint(CameraShotPointData data, bool isEye, string pointName, CameraShotCutsceneActionData action, Entity cameraEntity, World world, CutsceneDirector owner, string cutsceneName, out CameraShotPointState point, out string failure)
    {
        point = null;
        if (!TryResolveShotOffset(data, pointName, world, owner, cutsceneName, out Vector3 offset, out failure))
        {
            return false;
        }

        Vector3? fixedPosition = data.Position;
        bool relative = data.RelativeTo == CameraShotRelativePoint.Focus;
        SoundSource[] sources = null;
        string description = null;
        if (relative)
        {
            sources = Array.Empty<SoundSource>();
            description = $"the {pointName} anchor on the focus";
        }
        else if (!fixedPosition.HasValue)
        {
            int count = data.Targets.Count > 0 ? data.Targets.Count : 1;
            sources = new SoundSource[count];
            for (int index = 0; index < count; index++)
            {
                string name = data.Targets.Count > 0 ? data.Targets[index] : data.Target;
                Entity entity = ResolveEntity(world, owner, name);
                if (entity == null)
                {
                    failure = $"CameraShot: {pointName} entity '{name}' was not found in the world.";
                    return false;
                }

                if (ReferenceEquals(entity, cameraEntity))
                {
                    failure = $"CameraShot: {pointName} entity '{name}' is the camera itself and cannot be its own anchor.";
                    return false;
                }

                if (entity.RootComponent == null)
                {
                    failure = $"CameraShot: {pointName} entity '{name}' has no root component to read.";
                    return false;
                }

                if (string.IsNullOrEmpty(data.Bone))
                {
                    sources[index] = new SoundSource(entity, null, null, -1);
                }
                else if (!TryGetJointSource("CameraShot", entity, name, data.Bone, out sources[index], out failure))
                {
                    return false;
                }
            }

            description = data.Targets.Count > 0
                ? $"the {pointName} anchor of the centre of {count} entities"
                : string.IsNullOrEmpty(data.Bone) ? $"the {pointName} anchor entity '{data.Target}'" : $"the {pointName} anchor bone '{data.Bone}' of entity '{data.Target}'";
        }

        point = new CameraShotPointState(world, isEye, fixedPosition, sources, data.Follow, relative, data.AnchorHeight, ResolveUp(world), offset, data.Orbit, data.Transition, description, cutsceneName);
        failure = null;
        return true;
    }

    /// <summary>Reads the play parameter <paramref name="name"/>; false when the play does not supply it.</summary>
    internal delegate bool PlayParameterReader(string name, out float value);

    /// <summary>
    /// The offset of an anchor for this play (ADR-0355 P11): the offset of the file multiplied axis by axis by the three scale
    /// parameters, turned about the up axis of the world by the turn parameter in degrees, then added the three add
    /// parameters. A parameter the play does not supply is a named error. Shared by the camera shots and the visual effects
    /// (ADR-0351 P6), whose anchors are the same.
    /// </summary>
    private static bool TryResolveShotOffset(CameraShotPointData data, string pointName, World world, CutsceneDirector owner, string cutsceneName, out Vector3 offset, out string failure)
    {
        if (TryResolveAnchorOffset(data.Offset, data.OffsetScaleParameters, data.OffsetTurnParameter, data.OffsetAddParameters, ResolveUp(world), owner.TryGetPlayParameter, out offset, out string missing))
        {
            failure = null;
            return true;
        }

        failure = MissingShotParameter(missing, cutsceneName);
        return false;
    }

    /// <summary>
    /// Works out the offset of an anchor from its file value and the names of the play parameters that adjust it, in that order:
    /// multiply axis by axis (when three names are given), turn about <paramref name="up"/> by the turn parameter in degrees,
    /// add (when three names are given). On a parameter the play does not supply, returns false and names it.
    /// </summary>
    internal static bool TryResolveAnchorOffset(Vector3 fileOffset, List<string> scaleNames, string turnName, List<string> addNames, Vector3 up, PlayParameterReader read, out Vector3 offset, out string missingParameter)
    {
        offset = fileOffset;
        missingParameter = null;
        if (scaleNames.Count == 3)
        {
            if (!TryReadParameterTriple(scaleNames, read, out Vector3 scale, out missingParameter))
            {
                return false;
            }

            offset = new Vector3(offset.X * scale.X, offset.Y * scale.Y, offset.Z * scale.Z);
        }

        if (!string.IsNullOrEmpty(turnName))
        {
            if (!read(turnName, out float degrees))
            {
                missingParameter = turnName;
                return false;
            }

            offset = Vector3.Transform(offset, Quaternion.CreateFromAxisAngle(up, MathHelper.ToRadians(degrees)));
        }

        if (addNames.Count == 3)
        {
            if (!TryReadParameterTriple(addNames, read, out Vector3 add, out missingParameter))
            {
                return false;
            }

            offset += add;
        }

        return true;
    }

    private static bool TryReadParameterTriple(List<string> names, PlayParameterReader read, out Vector3 value, out string missingParameter)
    {
        value = default;
        missingParameter = null;
        if (!read(names[0], out float x))
        {
            missingParameter = names[0];
            return false;
        }

        if (!read(names[1], out float y))
        {
            missingParameter = names[1];
            return false;
        }

        if (!read(names[2], out float z))
        {
            missingParameter = names[2];
            return false;
        }

        value = new Vector3(x, y, z);
        return true;
    }

    private static string MissingShotParameter(string name, string cutsceneName)
        => $"CameraShot: play parameter '{name}' of cutscene '{cutsceneName}' is not supplied.";

    /// <summary>
    /// The position a PlayCameraTrack action follows (ADR-0347), resolved when the action starts. Fails, with a message that starts
    /// with PlayCameraTrack and names the entity (and the bone), when the entity is not in the world, is the camera itself (its
    /// position would drift with each pose), has no root component, has no usable bone (as for PlaySound), or its position
    /// cannot be read.
    /// </summary>
    internal static bool TryGetCameraTrackFollow(World world, CutsceneDirector owner, PlayCameraTrackCutsceneActionData action, Entity cameraEntity, out ICameraTrackFollowSource follow, out string failure)
    {
        follow = null;
        Entity entity = ResolveEntity(world, owner, action.FollowName);
        if (entity == null)
        {
            failure = $"PlayCameraTrack: entity '{action.FollowName}' to follow was not found in the world.";
            return false;
        }

        if (ReferenceEquals(entity, cameraEntity))
        {
            failure = $"PlayCameraTrack: entity '{action.FollowName}' is the camera of the track and cannot follow itself.";
            return false;
        }

        if (entity.RootComponent == null)
        {
            failure = $"PlayCameraTrack: entity '{action.FollowName}' has no root component to follow.";
            return false;
        }

        SoundSource source;
        if (string.IsNullOrEmpty(action.Bone))
        {
            source = new SoundSource(entity, null, null, -1);
        }
        else if (!TryGetJointSource("PlayCameraTrack", entity, action.FollowName, action.Bone, out source, out failure))
        {
            return false;
        }

        string description = string.IsNullOrEmpty(action.Bone) ? $"entity '{action.FollowName}'" : $"bone '{action.Bone}' of entity '{action.FollowName}'";
        var candidate = new CameraTrackFollowSource(world, source, description);
        if (!candidate.TryGetWorldPosition(out _))
        {
            failure = $"PlayCameraTrack: the position of {description} cannot be read.";
            return false;
        }

        follow = candidate;
        failure = null;
        return true;
    }

    /// <summary>
    /// The position a camera track follows (ADR-0347): the origin of the joint, or the root of the entity, now. Created once per
    /// action; a read allocates nothing. Unreadable once the entity left the world or the joint can no longer be read.
    /// </summary>
    private sealed class CameraTrackFollowSource : ICameraTrackFollowSource
    {
        private readonly World _world;
        private readonly SoundSource _source;

        public CameraTrackFollowSource(World world, SoundSource source, string description)
        {
            _world = world;
            _source = source;
            Description = description;
        }

        public string Description { get; }

        public bool MovedByPhysicsStep() => IsMovedByStep(_world, _source);

        public bool TryGetWorldPosition(out Vector3 position)
        {
            if (IsEntityInWorld(_world, _source.Entity) && TryGetSoundSourcePosition(_source, out System.Numerics.Vector3 world))
            {
                position = new Vector3(world.X, world.Y, world.Z);
                return true;
            }

            position = default;
            return false;
        }

        public bool CanReadDrawnWorldPosition(RenderInterpolationClock clock)
            => TryResolveDrawnSource(clock, out _) && (_source.Mesh?.CanReadDrawnJoint(_source.Joint) ?? true);

        private bool TryResolveDrawnSource(RenderInterpolationClock clock, out SceneComponent root)
        {
            var entity = _source.Entity;
            root = entity.RootComponent;
            if (entity.ToBeRemoved || root == null || !IsEntityInWorld(_world, entity))
            {
                return false;
            }

            var mesh = _source.Mesh;
            if (mesh == null)
            {
                return SharesRenderClock(root, clock);
            }

            return (root.RenderInterpolationClock == null || ReferenceEquals(root.RenderInterpolationClock, clock))
                && SharesRenderClock(mesh, clock)
                && ReferenceEquals(mesh.CurrentModelPose?.Skeleton, _source.Skeleton);
        }

        public bool TryGetDrawnWorldPosition(RenderInterpolationClock clock, out Vector3 position)
        {
            position = default;
            if (!TryResolveDrawnSource(clock, out var root))
            {
                return false;
            }

            var mesh = _source.Mesh;
            if (mesh == null)
            {
                position = root.WorldMatrixWithScale.Translation;
                return true;
            }

            return mesh.TryGetDrawnJointPosition(_source.Joint, out position);
        }

        private static bool SharesRenderClock(SceneComponent component, RenderInterpolationClock clock)
        {
            return (component.RenderInterpolationClock == null || ReferenceEquals(component.RenderInterpolationClock, clock))
                && (component.SpatialParent is not { } above || SharesRenderClock(above, clock));
        }
    }

    /// <summary>True when the last step of the physics moved what the source is read from (ADR-0499).</summary>
    internal static bool IsMovedByStep(World world, in SoundSource source)
        => world.WasMovedByStep((SceneComponent)source.Mesh ?? source.Entity.RootComponent);

    /// <summary>
    /// The world position of a sound source now: the root component's, or the origin of the joint in the mesh's current pose,
    /// placed by the mesh's world matrix as the skinned renderer places it. False when the joint can no longer be read (the
    /// mesh lost its pose or changed skeleton), which a follow takes as its end.
    /// </summary>
    internal static bool TryGetSoundSourcePosition(in SoundSource source, out System.Numerics.Vector3 position)
    {
        if (source.Mesh == null)
        {
            if (source.Entity.RootComponent == null)
            {
                position = default;
                return false;
            }

            position = AudioScenePose.GetWorldPosition(source.Entity.RootComponent);
            return true;
        }

        SkeletonPoseModel pose = source.Mesh.CurrentModelPose;
        if (pose == null || !ReferenceEquals(pose.Skeleton, source.Skeleton))
        {
            position = default;
            return false;
        }

        position = AudioScenePose.GetJointWorldPosition(pose, source.Joint, source.Mesh.WorldMatrixWithScale);
        return true;
    }

    /// <summary>
    /// Where a source is drawn (ADR-0459): the origin of the joint, as <see cref="TryGetSoundSourcePosition"/>, or the root of the
    /// entity with the scale of its parent entities, which a sound leaves out (ADR-0432). Without a scaled parent the two are
    /// the same, to the bit. Outside a render scope it is the logic state of the step. Allocation free.
    /// </summary>
    internal static bool TryGetDrawnSourcePosition(in SoundSource source, out Vector3 position)
    {
        if (source.Mesh == null && source.Entity.RootComponent is { } root)
        {
            position = root.WorldMatrixWithScale.Translation;
            return true;
        }

        bool found = TryGetSoundSourcePosition(source, out System.Numerics.Vector3 joint);
        position = new Vector3(joint.X, joint.Y, joint.Z);
        return found;
    }

    private static void PlayMusic(PlayMusicCutsceneActionData action, World world, CutsceneDirector owner)
        => PlayMusic(action, world, GetAudioService(world, owner));

    private static void PlayMusic(PlayMusicCutsceneActionData action, World world, AudioService audioService)
    {
        if (audioService == null)
        {
            return;
        }

        WithSoundAsset(world, action.SoundAssetId, asset =>
        {
            if (action.Crossfade)
            {
                // Fading the previous tracks out over the same duration is what makes it a crossfade.
                audioService.Music.StopAll(action.FadeInSeconds);
            }

            audioService.Music.Play(asset, action.FadeInSeconds, GetVoiceOwner(action.Lifetime, world));
        });
    }

    /// <summary>The world stops its voices when it is cleared; a null owner is left alone by that (ADR-0161).</summary>
    private static object GetVoiceOwner(CutsceneAudioLifetime lifetime, World world)
        => lifetime == CutsceneAudioLifetime.Game ? null : world;

    private static bool TryStartNavigateTo(NavigateToCutsceneActionData action, World world, CutsceneDirector owner, out NavigationAgentComponent navigationAgent, out string failureReason)
    {
        navigationAgent = null;
        failureReason = string.Empty;

        Entity entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failureReason = $"NavigateTo action target entity '{action.EntityName}' was not found.";
            return false;
        }

        navigationAgent = entity.GetComponent<NavigationAgentComponent>();
        if (navigationAgent == null)
        {
            failureReason = $"NavigateTo action target entity '{action.EntityName}' has no NavigationAgentComponent.";
            return false;
        }

        if (navigationAgent.NavigationMap == null)
        {
            failureReason = $"NavigateTo action target entity '{action.EntityName}' has no NavigationMap.";
            return false;
        }

        if (entity.GetComponent<CharacterControllerNavigationDriverComponent>() == null)
        {
            failureReason = $"NavigateTo action target entity '{action.EntityName}' has no CharacterControllerNavigationDriverComponent.";
            return false;
        }

        if (entity.GetComponent<CharacterControllerComponent>() == null)
        {
            failureReason = $"NavigateTo action target entity '{action.EntityName}' has no CharacterControllerComponent.";
            return false;
        }

        navigationAgent.StoppingDistance = action.StoppingDistance;
        navigationAgent.MoveTo(action.Destination);
        if (!navigationAgent.RequestPath())
        {
            navigationAgent.Cancel();
            failureReason = $"NavigateTo action target entity '{action.EntityName}' could not find a navigation path.";
            return false;
        }

        return true;
    }

    private static bool TryStartMoveTo(MoveToCutsceneActionData action, World world, CutsceneDirector owner, out ICharacterMotionHandle handle, out string failureReason)
    {
        handle = null;
        failureReason = null;

        Entity entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failureReason = $"MoveTo action target entity '{action.EntityName}' was not found.";
            return false;
        }

        if (entity.GetComponent<CharacterControllerComponent>() == null)
        {
            failureReason = $"MoveTo action target entity '{action.EntityName}' has no CharacterControllerComponent.";
            return false;
        }

        handle = world.RuntimeSystems.CharacterMotion.MoveTo(
            entity,
            action.Destination,
            new CharacterMoveToOptions
            {
                StoppingDistance = action.StoppingDistance,
                TimeoutSeconds = action.TimeoutSeconds,
                ControlMode = CharacterControlMode.Cutscene,
            },
            owner);
        return true;
    }

    /// <summary>Finds the entity and its root sprite component, or says why it cannot.</summary>
    private static bool TryGetSpriteEntity(World world, CutsceneDirector owner, string entityName, string actionName, out Entity entity, out StaticSpriteComponent sprite, out string failure)
    {
        sprite = null;
        entity = ResolveEntity(world, owner, entityName);
        if (entity == null)
        {
            failure = $"{actionName}: entity '{entityName}' was not found in the world.";
            return false;
        }

        sprite = entity.RootComponent as StaticSpriteComponent;
        if (sprite == null)
        {
            failure = $"{actionName}: the root component of entity '{entityName}' is not a StaticSpriteComponent.";
            return false;
        }

        failure = null;
        return true;
    }

    /// <summary>Finds the parallax layer of the entity, the one that is applied when it has several, or says why it cannot.</summary>
    private static bool TryGetParallaxLayer(World world, CutsceneDirector owner, string entityName, out ParallaxLayerComponent layer, out string failure)
    {
        layer = null;
        Entity entity = ResolveEntity(world, owner, entityName);
        if (entity == null)
        {
            failure = $"ScrollLayer: entity '{entityName}' was not found in the world.";
            return false;
        }

        layer = entity.ParallaxLayer ?? entity.GetComponent<ParallaxLayerComponent>();
        failure = layer == null ? $"ScrollLayer: entity '{entityName}' has no {nameof(ParallaxLayerComponent)}." : null;
        return layer != null;
    }

    /// <summary>Finds the entity and its root video component, or says why it cannot.</summary>
    private static bool TryGetVideoSpriteEntity(World world, CutsceneDirector owner, string entityName, string actionName, out Entity entity, out VideoSpriteComponent video, out string failure)
    {
        video = null;
        entity = ResolveEntity(world, owner, entityName);
        if (entity == null)
        {
            failure = $"{actionName}: entity '{entityName}' was not found in the world.";
            return false;
        }

        video = entity.RootComponent as VideoSpriteComponent;
        if (video == null)
        {
            failure = $"{actionName}: the root component of entity '{entityName}' is not a VideoSpriteComponent.";
            return false;
        }

        if (!video.HasPlayer)
        {
            failure = $"{actionName}: the video of entity '{entityName}' is not loaded (the component was not initialized in a world).";
            return false;
        }

        failure = null;
        return true;
    }

    /// <summary>
    /// Takes a hold on the camera track an action names (ADR-0353): by id or by name, of the <c>cameratrack</c> type, loaded
    /// through the asset cache. Says why it cannot, naming the action and the value; nothing is held then.
    /// </summary>
    /// <summary>
    /// Starts the effect of a PlayEffect action (ADR-0351 P7): the anchor of the action is the one of the elements that have none of
    /// their own; without an entity the offset is a position of the world. The effect holds its asset until it ends.
    /// </summary>
    private static bool TryStartPlayEffect(PlayEffectCutsceneActionData action, World world, CutsceneDirector owner, int playToken, uint drawnSeed, out VisualEffectRuntime effect, out string failure)
    {
        effect = null;
        AssetContentManager assets = world.Game?.AssetContentManager;
        if (assets == null)
        {
            failure = $"PlayEffect: effect {action.EffectAssetId} cannot be loaded, this world has no game to load assets with.";
            return false;
        }

        AssetHandle<VisualEffectAsset> handle;
        try
        {
            handle = assets.Acquire<VisualEffectAsset>(action.EffectAssetId);
        }
        catch (Exception exception)
        {
            failure = $"PlayEffect: effect {action.EffectAssetId} cannot be loaded: {exception.Message}";
            return false;
        }

        var anchor = new EffectAnchorData { Follow = action.Follow };
        if (string.IsNullOrEmpty(action.EntityName))
        {
            anchor.Position = action.Offset;
        }
        else
        {
            anchor.Target = action.EntityName;
            anchor.Bone = action.Bone;
            anchor.Offset = action.Offset;
        }

        effect = owner.StartPlayEffect(handle.Asset, anchor, playToken, drawnSeed, out string reason);
        if (effect == null)
        {
            handle.Dispose();
            failure = $"PlayEffect: {reason}";
            return false;
        }

        effect.AssetHandle = handle;
        failure = null;
        return true;
    }

    private static bool TryAcquireCameraTrack(World world, string actionName, string trackName, out AssetHandle<CameraTrackAsset> handle, out string failure)
    {
        handle = null;
        AssetContentManager assets = world.Game?.AssetContentManager;
        if (assets == null)
        {
            failure = $"{actionName}: track '{trackName}' cannot be loaded, this world has no game to load assets with.";
            return false;
        }

        handle = CameraTrackComponent.TryAcquire(trackName, assets, out string reason, out _);
        if (handle == null)
        {
            failure = $"{actionName}: track '{trackName}' cannot be played: {reason}";
            return false;
        }

        failure = null;
        return true;
    }

    private static bool TryGetCameraTrackEntity(World world, CutsceneDirector owner, string entityName, string actionName, bool trackGiven, out Entity entity, out CameraTrackComponent track, out string failure)
    {
        track = null;
        entity = ResolveEntity(world, owner, entityName);
        if (entity == null)
        {
            failure = $"{actionName}: entity '{entityName}' was not found in the world.";
            return false;
        }

        track = entity.GetComponent<CameraTrackComponent>();
        if (track == null)
        {
            failure = $"{actionName}: entity '{entityName}' has no CameraTrackComponent.";
            return false;
        }

        // ADR-0353: a track the action names does not need the own track of the component.
        if (!trackGiven && !track.IsLoaded)
        {
            failure = string.IsNullOrEmpty(track.Track)
                ? $"{actionName}: entity '{entityName}' has no camera track to play: its CameraTrackComponent names no 'track' and the action gives none."
                : $"{actionName}: the camera track of entity '{entityName}' is not loaded (the component was not initialized in a world).";
            return false;
        }

        failure = null;
        return true;
    }

    /// <summary>
    /// Starts the clip of a PlayClip action on the root skinned mesh of the entity, or else the first one among its components.
    /// Everything is checked before anything changes. Says why it cannot, naming the entity and the clip.
    /// </summary>
    private static bool TryStartPlayClip(PlayClipCutsceneActionData action, World world, CutsceneDirector owner, out Entity entity, out SkinnedMeshComponent mesh, out float startSeconds, out string failure)
    {
        mesh = null;
        startSeconds = 0f;
        entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failure = $"PlayClip: entity '{action.EntityName}' was not found in the world (clip '{action.Clip}').";
            return false;
        }

        mesh = entity.RootComponent as SkinnedMeshComponent ?? entity.GetComponent<SkinnedMeshComponent>();
        if (mesh == null)
        {
            failure = $"PlayClip: entity '{action.EntityName}' has no SkinnedMeshComponent to play clip '{action.Clip}'.";
            return false;
        }

        IReadOnlyList<AnimationClip> clips = mesh.AnimationClips;
        int clipIndex = -1;
        for (int index = 0; index < clips.Count; index++)
        {
            if (string.Equals(clips[index].Name, action.Clip, StringComparison.Ordinal))
            {
                clipIndex = index;
                break;
            }
        }

        if (clipIndex < 0)
        {
            failure = $"PlayClip: the skinned mesh of entity '{action.EntityName}' has no clip '{action.Clip}'.";
            return false;
        }

        if (!TryResolveClipStart(action, owner, clips[clipIndex], out startSeconds, out failure))
        {
            return false;
        }

        mesh.AnimationPlaybackSpeed = action.Speed;
        if (action.FadeSeconds > 0f)
        {
            mesh.CrossFadeToAnimation(clipIndex, action.FadeSeconds, action.Loop);
        }
        else if (!mesh.PlayAnimation(action.Clip, action.Loop))
        {
            failure = $"PlayClip: the skinned mesh of entity '{action.EntityName}' could not play clip '{action.Clip}'.";
            return false;
        }

        if (startSeconds > 0f)
        {
            // A seek raises no event: the keyframes before the start are not raised (ADR-0305 P4), and the next update or
            // step plays on from the start. It does not change the play counter.
            mesh.SeekAnimation(startSeconds);
        }

        failure = null;
        return true;
    }

    /// <summary>
    /// The start time of a PlayClip action (ADR-0305): <c>start_seconds</c> plus the play parameter <c>start_seconds_add</c>
    /// names, in seconds of the clip. A looping clip starts at it modulo its cycle; a clip that is not looped starts at most at
    /// its duration (P2). A missing parameter, or a negative or non-finite sum, fails the action, naming it.
    /// </summary>
    private static bool TryResolveClipStart(PlayClipCutsceneActionData action, CutsceneDirector owner, AnimationClip clip, out float startSeconds, out string failure)
    {
        startSeconds = action.StartSeconds;
        if (!string.IsNullOrEmpty(action.StartSecondsAddParameter))
        {
            if (!owner.TryGetPlayParameter(action.StartSecondsAddParameter, out float added))
            {
                failure = $"PlayClip: play parameter '{action.StartSecondsAddParameter}' is not supplied, to start clip '{action.Clip}' of entity '{action.EntityName}'.";
                return false;
            }

            startSeconds += added;
        }

        if (!(startSeconds >= 0f) || !float.IsFinite(startSeconds))
        {
            failure = $"PlayClip: the start time of clip '{action.Clip}' of entity '{action.EntityName}' must be a finite number of seconds, zero or more, but is {startSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}.";
            startSeconds = 0f;
            return false;
        }

        if (action.Loop)
        {
            float period = clip.LoopPeriodSeconds;
            startSeconds = period > 0f ? startSeconds % period : 0f;
        }
        else
        {
            startSeconds = MathF.Min(startSeconds, clip.DurationSeconds);
        }

        failure = null;
        return true;
    }

    /// <summary>
    /// The distance, squared, under which two positions are the same point for a turn or a move, and the planar length, squared,
    /// under which an axis is parallel to the vertical axis.
    /// </summary>
    private const float PlanarEpsilonSquared = 1e-10f;

    /// <summary>
    /// The vertical axis of the world: the one of its simulation space policy, or Y-up without a physics world. The rule of
    /// <c>CharacterControllerComponent</c> (ADR-0303).
    /// </summary>
    internal static Vector3 ResolveUp(World world)
        => world.PhysicsWorld?.SpacePolicy?.Up ?? Vector3.Up;

    /// <summary>
    /// Why the transform of the entity belongs to another system, so that a gesture of the actions would not hold (P8,
    /// ADR-0303), or null when a gesture may write it. A dynamic physics body copies its pose to the entity at each update, and a
    /// <see cref="CharacterControllerComponent"/> writes its position and its orientation. A kinematic body follows the scene
    /// and a static one is driven by gameplay: both are allowed. Reads the whole entity, not only its root. Allocates nothing.
    /// </summary>
    internal static string GetTransformDriverReason(Entity entity)
    {
        if (HasDynamicBody(entity.RootComponent))
        {
            return "it has a dynamic physics body, which writes its transform at each update";
        }

        IReadOnlyList<EntityComponent> components = entity.ComponentList;
        for (int index = 0; index < components.Count; index++)
        {
            EntityComponent component = components[index];
            if (component is CharacterControllerComponent)
            {
                return "it has a CharacterControllerComponent, which writes its transform";
            }

            if (component is SceneComponent sceneComponent && HasDynamicBody(sceneComponent))
            {
                return "it has a dynamic physics body, which writes its transform at each update";
            }
        }

        return null;
    }

    /// <summary>True when the root of the entity, or any scene component of it, holds a dynamic physics body. Allocates nothing.</summary>
    private static bool HasDynamicBody(Entity entity)
    {
        if (HasDynamicBody(entity.RootComponent))
        {
            return true;
        }

        IReadOnlyList<EntityComponent> components = entity.ComponentList;
        for (int index = 0; index < components.Count; index++)
        {
            if (components[index] is SceneComponent sceneComponent && HasDynamicBody(sceneComponent))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasDynamicBody(SceneComponent component)
    {
        if (component == null)
        {
            return false;
        }

        if (component is PhysicsBaseComponent { PhysicsType: PhysicsType.Dynamic })
        {
            return true;
        }

        for (int index = 0; index < component.Children.Count; index++)
        {
            if (HasDynamicBody(component.Children[index]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// What a skinned mesh had before its first fade (ADR-0346): the blend mode override and the layering that a fade ending
    /// at 1 gives back. Weakly keyed by the component, so that it keeps nothing alive and outlives no play of its own: the entry
    /// is added when a fade starts on a component that has none, and removed when a fade ends at 1. Read only when a fade
    /// starts or ends, never per update.
    /// </summary>
    private sealed class FadeRestoreState
    {
        public FadeRestoreState(RiggedMaterialBlendMode? blendModeOverride, SkinnedBlendLayering blendLayering)
        {
            BlendModeOverride = blendModeOverride;
            BlendLayering = blendLayering;
        }

        public RiggedMaterialBlendMode? BlendModeOverride { get; }

        public SkinnedBlendLayering BlendLayering { get; }
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SkinnedMeshComponent, FadeRestoreState> FadeRestoreStates = new();

    /// <summary>
    /// Works out a FadeEntity action when it starts and puts the component in its blended state: the mesh is the one PlayClip
    /// would use, the fade starts at its current opacity, and its blend mode and layering are set for the fade, after the ones it
    /// has now are kept (unless a fade already kept them). Everything is checked before anything changes, so a failure leaves
    /// the component as it is.
    /// </summary>
    private static bool TryStartFadeEntity(FadeEntityCutsceneActionData action, World world, CutsceneDirector owner, out SkinnedMeshComponent mesh, out float from, out float to, out string failure)
    {
        mesh = null;
        from = 0f;
        to = 0f;
        Entity entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failure = $"FadeEntity: entity '{action.EntityName}' was not found in the world.";
            return false;
        }

        if (action.Opacity is not { } opacity)
        {
            failure = $"FadeEntity: the action on entity '{action.EntityName}' has no opacity.";
            return false;
        }

        mesh = entity.RootComponent as SkinnedMeshComponent ?? entity.GetComponent<SkinnedMeshComponent>();
        if (mesh == null)
        {
            failure = $"FadeEntity: entity '{action.EntityName}' has no SkinnedMeshComponent to fade.";
            return false;
        }

        // Attached before the change, with the values of now, so that the fade is drawn from its first step (ADR-0463).
        owner.AttachFadeForRendering(mesh);
        if (!FadeRestoreStates.TryGetValue(mesh, out _))
        {
            FadeRestoreStates.Add(mesh, new FadeRestoreState(mesh.BlendModeOverride, mesh.BlendLayering));
        }

        mesh.BlendModeOverride = action.Blend ?? RiggedMaterialBlendMode.Alpha;
        mesh.BlendLayering = action.Layering ?? SkinnedBlendLayering.NearestLayer;
        from = mesh.Opacity;
        to = Math.Clamp(opacity, 0f, 1f);
        failure = null;
        return true;
    }

    /// <summary>
    /// A SetTextureFlipbook action (ADR-0648): the mesh is the one PlayClip would use. Everything is checked before anything
    /// changes.
    /// </summary>
    private static bool TrySetTextureFlipbook(SetTextureFlipbookCutsceneActionData action, World world, CutsceneDirector owner, out string failure)
    {
        Entity entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failure = $"SetTextureFlipbook: entity '{action.EntityName}' was not found in the world.";
            return false;
        }

        SkinnedMeshComponent mesh = entity.RootComponent as SkinnedMeshComponent ?? entity.GetComponent<SkinnedMeshComponent>();
        if (mesh == null)
        {
            failure = $"SetTextureFlipbook: entity '{action.EntityName}' has no SkinnedMeshComponent.";
            return false;
        }

        int flipbook = mesh.FindTextureFlipbook(action.Texture);
        if (flipbook < 0)
        {
            string what = action.Play ? "to play" : $"to show the image '{action.Image}'";
            failure = $"SetTextureFlipbook: entity '{action.EntityName}' has no texture flipbook of texture '{action.Texture}' {what}.";
            return false;
        }

        if (!action.Play && mesh.TextureFlipbooks[flipbook].FindImage(action.Image) < 0)
        {
            failure = $"SetTextureFlipbook: the texture flipbook of texture '{action.Texture}' of entity '{action.EntityName}' has no image '{action.Image}'.";
            return false;
        }

        // Attached before the change, with the image of now, so that it is drawn with its step (ADR-0648).
        owner.AttachFlipbookForRendering(mesh);
        if (action.Play)
        {
            mesh.PlayTextureFlipbook(flipbook);
        }
        else
        {
            mesh.ShowTextureFlipbookImage(flipbook, action.Image);
        }

        failure = null;
        return true;
    }

    /// <summary>
    /// Ends a fade: at an opacity of 1 the component gets back the blend mode override and the layering it had before its first
    /// fade, so that no blending remains; below 1 the fade stays in place.
    /// </summary>
    private static void EndFadeEntity(SkinnedMeshComponent mesh, float opacity)
    {
        if (opacity < 1f || !FadeRestoreStates.TryGetValue(mesh, out FadeRestoreState before))
        {
            return;
        }

        mesh.BlendModeOverride = before.BlendModeOverride;
        mesh.BlendLayering = before.BlendLayering;
        FadeRestoreStates.Remove(mesh);
    }

    /// <summary>
    /// Works out the turn of a FaceEntity action when it starts. Everything is checked before anything changes, so a failure
    /// leaves the pose as it is. The entity turns about the vertical axis only: <paramref name="to"/> is its orientation
    /// turned by the yaw that brings its forward axis, projected on the horizontal plane, onto the direction of the target in
    /// the same plane, then by the offset. Two positions that are the same point in the plane make no turn at all.
    /// </summary>
    private static bool TryStartFaceEntity(FaceEntityCutsceneActionData action, World world, CutsceneDirector owner, out SceneComponent root, out Quaternion from, out Quaternion to, out string failure)
    {
        root = null;
        from = Quaternion.Identity;
        to = Quaternion.Identity;
        Entity entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failure = $"FaceEntity: entity '{action.EntityName}' was not found in the world.";
            return false;
        }

        Entity toward = ResolveEntity(world, owner, action.TowardName);
        if (toward == null)
        {
            failure = $"FaceEntity: entity '{action.TowardName}' (toward) was not found in the world, to turn entity '{action.EntityName}' toward it.";
            return false;
        }

        if (entity.RootComponent == null)
        {
            failure = $"FaceEntity: entity '{action.EntityName}' has no root component to turn.";
            return false;
        }

        if (toward.RootComponent == null)
        {
            failure = $"FaceEntity: entity '{action.TowardName}' (toward) has no root component to aim at, to turn entity '{action.EntityName}' toward it.";
            return false;
        }

        string driver = GetTransformDriverReason(entity);
        if (driver != null)
        {
            failure = $"FaceEntity: entity '{action.EntityName}' cannot be turned, {driver}.";
            return false;
        }

        root = entity.RootComponent;
        from = root.Orientation;
        to = from;
        Vector3 up = ResolveUp(world);
        Vector3 direction = toward.RootComponent.Position - root.Position;
        direction -= up * Vector3.Dot(direction, up);
        if (direction.LengthSquared() < PlanarEpsilonSquared)
        {
            failure = null;
            return true;
        }

        Vector3 forward = Vector3.Transform(Vector3.Forward, from);
        forward -= up * Vector3.Dot(forward, up);
        if (forward.LengthSquared() < PlanarEpsilonSquared)
        {
            failure = $"FaceEntity: the forward axis of entity '{action.EntityName}' is parallel to the vertical axis of the world, so no turn about it can aim the entity.";
            return false;
        }

        float yaw = MathF.Atan2(Vector3.Dot(up, Vector3.Cross(forward, direction)), Vector3.Dot(forward, direction))
            + MathHelper.ToRadians(action.YawOffsetDegrees);
        to = Quaternion.Normalize(Quaternion.Concatenate(from, Quaternion.CreateFromAxisAngle(up, yaw)));
        failure = null;
        return true;
    }

    /// <summary>
    /// Works out the move of a MoveRelative action when it starts. Everything is checked before anything changes, so a failure
    /// leaves the pose as it is. The target point is on the line from <c>toward</c> to the start position, at the stop distance
    /// from <c>toward</c>, measured in the plane perpendicular to the vertical axis when the action keeps the height (and then
    /// the entity keeps its height along that axis). An entity that is already as close as that, or that is at the same point
    /// as <c>toward</c> in the measuring space, does not move: <paramref name="moves"/> is false.
    /// </summary>
    private static bool TryStartMoveRelative(MoveRelativeCutsceneActionData action, World world, CutsceneDirector owner, out SceneComponent root, out Vector3 from, out Vector3 to, out bool moves, out string failure)
    {
        root = null;
        from = Vector3.Zero;
        to = Vector3.Zero;
        moves = false;
        Entity entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failure = $"MoveRelative: entity '{action.EntityName}' was not found in the world.";
            return false;
        }

        Entity toward = ResolveEntity(world, owner, action.TowardName);
        if (toward == null)
        {
            failure = $"MoveRelative: entity '{action.TowardName}' (toward) was not found in the world, to move entity '{action.EntityName}' toward it.";
            return false;
        }

        if (entity.RootComponent == null)
        {
            failure = $"MoveRelative: entity '{action.EntityName}' has no root component to move.";
            return false;
        }

        if (toward.RootComponent == null)
        {
            failure = $"MoveRelative: entity '{action.TowardName}' (toward) has no root component to move toward, for entity '{action.EntityName}'.";
            return false;
        }

        string driver = GetTransformDriverReason(entity);
        if (driver != null)
        {
            failure = $"MoveRelative: entity '{action.EntityName}' cannot be moved, {driver}.";
            return false;
        }

        float distance = action.StopDistance;
        if (!string.IsNullOrEmpty(action.StopDistanceAddParameter))
        {
            if (!owner.TryGetPlayParameter(action.StopDistanceAddParameter, out float added))
            {
                failure = $"MoveRelative: play parameter '{action.StopDistanceAddParameter}' is not supplied, to move entity '{action.EntityName}'.";
                return false;
            }

            distance += added;
        }

        if (!float.IsFinite(distance) || distance < 0f)
        {
            failure = $"MoveRelative: the stop distance of entity '{action.EntityName}' is {distance.ToString(System.Globalization.CultureInfo.InvariantCulture)}, but it must be a finite number greater than or equal to zero.";
            return false;
        }

        root = entity.RootComponent;
        from = root.Position;
        to = from;
        Vector3 towardPosition = toward.RootComponent.Position;
        Vector3 offset = from - towardPosition;
        Vector3 up = ResolveUp(world);
        Vector3 heightPart = Vector3.Zero;
        if (action.KeepHeight)
        {
            heightPart = up * Vector3.Dot(offset, up);
            offset -= heightPart;
        }

        float lengthSquared = offset.LengthSquared();
        if (lengthSquared < PlanarEpsilonSquared || lengthSquared <= distance * distance)
        {
            failure = null;
            return true;
        }

        to = towardPosition + offset * (distance / MathF.Sqrt(lengthSquared)) + heightPart;
        moves = true;
        failure = null;
        return true;
    }

    /// <summary>
    /// Works out the move of a MoveBy action when it starts. Everything is checked before anything changes, so a failure leaves
    /// the pose as it is. The target is the start position plus the offset turned by the start orientation, which is the frame
    /// of the entity at that moment: the entity keeps going the same way if it turns while it moves.
    /// An offset of zero does not move the entity: <paramref name="moves"/> is false. A turn of zero does not turn it:
    /// <paramref name="turns"/> is false. The turn is about <paramref name="turnAxis"/>, the vertical axis of the world, from
    /// <paramref name="fromOrientation"/> (ADR-0354).
    /// </summary>
    private static bool TryStartMoveBy(MoveByCutsceneActionData action, World world, CutsceneDirector owner, out SceneComponent root, out Vector3 from, out Vector3 to, out bool moves, out Quaternion fromOrientation, out Vector3 turnAxis, out float turnRadians, out bool turns, out string failure)
    {
        root = null;
        from = Vector3.Zero;
        to = Vector3.Zero;
        moves = false;
        fromOrientation = Quaternion.Identity;
        turnAxis = Vector3.Up;
        turnRadians = 0f;
        turns = false;
        Entity entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failure = $"MoveBy: entity '{action.EntityName}' was not found in the world.";
            return false;
        }

        if (entity.RootComponent == null)
        {
            failure = $"MoveBy: entity '{action.EntityName}' has no root component to move.";
            return false;
        }

        string driver = GetTransformDriverReason(entity);
        if (driver != null)
        {
            failure = $"MoveBy: entity '{action.EntityName}' cannot be moved, {driver}.";
            return false;
        }

        root = entity.RootComponent;
        from = root.Position;
        fromOrientation = root.Orientation;
        to = from + Vector3.Transform(action.Offset, fromOrientation);
        moves = action.Offset != Vector3.Zero;
        turns = action.TurnDegrees != 0f;
        turnAxis = ResolveUp(world);
        turnRadians = MathHelper.ToRadians(action.TurnDegrees);
        failure = null;
        return true;
    }

    /// <summary>Checks the entity of an AnimateTransform like that of a MoveBy, then reads its start pose. A failure leaves the pose as it is.</summary>
    private static bool TryStartAnimateTransform(AnimateTransformCutsceneActionData action, World world, CutsceneDirector owner, out CutsceneTransformAnimation animation, out string failure)
    {
        animation = null;
        Entity entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failure = $"AnimateTransform: entity '{action.EntityName}' was not found in the world.";
            return false;
        }

        if (entity.RootComponent == null)
        {
            failure = $"AnimateTransform: entity '{action.EntityName}' has no root component to move.";
            return false;
        }

        string driver = GetTransformDriverReason(entity);
        if (driver != null)
        {
            failure = $"AnimateTransform: entity '{action.EntityName}' cannot be moved, {driver}.";
            return false;
        }

        return CutsceneTransformAnimation.TryCreate(action, world, entity, owner, out animation, out failure);
    }

    /// <summary>
    /// Gives the start pose of an AnimateTransform back, drawn as a cut (ADR-0437 D5), but for what another one of
    /// <paramref name="running"/> still moves: see <see cref="CutsceneTransformAnimation.Restore"/>.
    /// </summary>
    internal static void RestoreAnimatedTransform(CutsceneDirector owner, CutsceneTransformAnimation animation, List<CutsceneTransformAnimation> running, int startedAfter)
    {
        if (animation.Restore(running, startedAfter))
        {
            ResetIfPlacement(owner, animation.Root, 0f);
        }
    }

    /// <summary>
    /// Reads what a FollowPath action needs when it starts. Everything is checked before anything changes, so a failure leaves
    /// the pose as it is.
    /// </summary>
    private static bool TryStartFollowPath(FollowPathCutsceneActionData action, World world, CutsceneDirector owner, out FollowPathDrive drive, out string failure)
    {
        drive = null;
        Entity entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failure = $"FollowPath: entity '{action.EntityName}' was not found in the world.";
            return false;
        }

        if (entity.RootComponent == null)
        {
            failure = $"FollowPath: entity '{action.EntityName}' has no root component to move.";
            return false;
        }

        if (action.Points.Count == 0)
        {
            failure = $"FollowPath: the path of entity '{action.EntityName}' has no point.";
            return false;
        }

        // Unlike the gestures of ADR-0303, a character controller is accepted: the drive poses it through the controller. A
        // dynamic body still copies its pose to the entity at each update, so it is refused like for the gestures.
        if (HasDynamicBody(entity))
        {
            failure = $"FollowPath: entity '{action.EntityName}' cannot be moved, it has a dynamic physics body, which writes its transform at each update.";
            return false;
        }

        if (action.Orient == FollowPathOrientation.Path && GetPathOrientationRefusal(world, entity, action.EntityName) is { } refusal)
        {
            failure = refusal;
            return false;
        }

        Vector3 up = ResolveUp(world);
        Vector3 forward = GetHorizontalForward(entity, up);
        drive = new FollowPathDrive(action, entity.RootComponent, entity.GetComponent<CharacterControllerComponent>(), up, forward);
        failure = null;
        return true;
    }

    /// <summary>
    /// Why <paramref name="entity"/> cannot be turned along a path, or null. Its turns about the vertical axis keep the answer,
    /// so an editor can tell it before the action starts. The entity must have a root component.
    /// </summary>
    internal static string GetPathOrientationRefusal(World world, Entity entity, string entityName)
        => GetHorizontalForward(entity, ResolveUp(world)).LengthSquared() < PlanarEpsilonSquared
            ? $"FollowPath: the forward axis of entity '{entityName}' is parallel to the vertical axis of the world, so no turn about it can orient the entity along the path."
            : null;

    private static Vector3 GetHorizontalForward(Entity entity, Vector3 up)
    {
        Vector3 forward = Vector3.Transform(Vector3.Forward, entity.RootComponent.Orientation);
        return forward - up * Vector3.Dot(forward, up);
    }

    /// <summary>
    /// The orientation of a turn at <paramref name="progress"/>: the start orientation, then a rotation about the world axis of
    /// <paramref name="radians"/> times the progress. Cumulative, not a slerp from the start to the end, so it keeps the
    /// direction and the turns of 360 degrees and more; the composition of <c>FaceEntity</c> (ADR-0354).
    /// </summary>
    private static Quaternion TurnedOrientation(Quaternion from, Vector3 axis, float radians, float progress)
        => Quaternion.Normalize(Quaternion.Concatenate(from, Quaternion.CreateFromAxisAngle(axis, radians * progress)));

    /// <summary>
    /// Reads what a RestoreTransform action needs when it starts: the local pose of the root component now, and the one the play
    /// recorded for the role when it started. Everything is checked before anything changes, so a failure leaves the pose as
    /// it is.
    /// </summary>
    private static bool TryStartRestoreTransform(RestoreTransformCutsceneActionData action, World world, CutsceneDirector owner, out SceneComponent root, out Vector3 fromPosition, out Quaternion fromOrientation, out Vector3 toPosition, out Quaternion toOrientation, out string failure)
    {
        root = null;
        fromPosition = Vector3.Zero;
        fromOrientation = Quaternion.Identity;
        toPosition = Vector3.Zero;
        toOrientation = Quaternion.Identity;
        Entity entity = ResolveEntity(world, owner, action.EntityName);
        if (entity == null)
        {
            failure = $"RestoreTransform: entity '{action.EntityName}' was not found in the world.";
            return false;
        }

        if (entity.RootComponent == null)
        {
            failure = $"RestoreTransform: entity '{action.EntityName}' has no root component to restore.";
            return false;
        }

        string driver = GetTransformDriverReason(entity);
        if (driver != null)
        {
            failure = $"RestoreTransform: entity '{action.EntityName}' cannot be restored, {driver}.";
            return false;
        }

        if (!owner.TryGetRolePose(CutsceneRoles.GetRoleName(action.EntityName), out toPosition, out toOrientation))
        {
            failure = $"RestoreTransform: no pose was recorded for entity '{action.EntityName}' when the play started: its entity had no root component.";
            return false;
        }

        root = entity.RootComponent;
        fromPosition = root.LocalPosition;
        fromOrientation = root.LocalOrientation;
        failure = null;
        return true;
    }

    /// <summary>Applies a ShowSprite action. Everything is checked before anything changes. Returns why it failed, or null.</summary>
    private static string ShowSprite(ShowSpriteCutsceneActionData action, World world, CutsceneDirector owner)
    {
        if (!TryGetSpriteEntity(world, owner, action.EntityName, "ShowSprite", out Entity entity, out StaticSpriteComponent sprite, out string failure))
        {
            return failure;
        }

        if (action.Sprite != null)
        {
            AssetInfo spriteInfo = AssetCatalog.Find(action.Sprite);
            if (spriteInfo == null)
            {
                return $"ShowSprite: sprite '{action.Sprite}' is not in the asset catalog.";
            }

            if (!string.Equals(spriteInfo.AssetType, SpriteAssetType, StringComparison.OrdinalIgnoreCase))
            {
                return $"ShowSprite: sprite '{action.Sprite}' is not a sprite asset (it is catalogued as '{spriteInfo.AssetType}').";
            }

            try
            {
                // A sprite that fails to load leaves the current sprite of the entity in place.
                sprite.TryLoadSpriteDataFromFile(action.Sprite);
            }
            catch (Exception exception)
            {
                return $"ShowSprite: sprite '{action.Sprite}' cannot be loaded. {exception.Message}";
            }
        }

        // Attached before the change, so that the sprite shows with its step (ADR-0463).
        owner.AttachVisibilityForRendering(sprite);
        if (action.X is { } x && action.Y is { } y)
        {
            sprite.Position = new Vector3(x, y, sprite.Position.Z);
            if (owner.RenderInterpolationClock != null && ReferenceEquals(sprite.RenderInterpolationClock, owner.RenderInterpolationClock))
            {
                // A gesture attached the sprite, which is placed here, not moved. Its drawn visibility stays by step, so the visibility is not reset with it.
                sprite.LocalTransform.ResetRenderInterpolation();
            }
        }

        if (action.Color is { } color)
        {
            sprite.Color = color;
        }

        if (action.BlendMode is { } blendMode)
        {
            sprite.BlendMode = blendMode;
        }

        sprite.StopMotionAndTint();
        entity.IsVisible = true;
        return null;
    }

    /// <summary>Reads the devices of the running game, the mapping and the next cutscene of an ExitOnInput action, or says why it cannot.</summary>
    private static (CutsceneInputWatch Watch, string Failure) ResolveExitOnInput(ExitOnInputCutsceneActionData action, World world, CutsceneDirector owner)
    {
        CasaEngineGame game = world.Game;
        if (game?.InputComponent == null)
        {
            return (null, "ExitOnInput needs a running game, and this world has none.");
        }

        ButtonsMapping mapping;
        try
        {
            mapping = game.AssetContentManager.LoadCopy<ButtonsMapping>(GameManager.FindButtonsMappingAsset(action.Mapping).Id);
        }
        // Whatever the damaged file throws, the action says so and the cutscene goes on.
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return (null, $"ExitOnInput: mapping '{action.Mapping}' cannot be used. {exception.Message}");
        }

        var inputs = new List<InputMapping>(action.Inputs.Count);
        for (int index = 0; index < action.Inputs.Count; index++)
        {
            InputMapping found = null;
            for (int buttonIndex = 0; buttonIndex < mapping.Buttons.Count && found == null; buttonIndex++)
            {
                if (string.Equals(mapping.Buttons[buttonIndex].Name, action.Inputs[index], StringComparison.Ordinal))
                {
                    found = mapping.Buttons[buttonIndex];
                }
            }

            if (found == null)
            {
                return (null, $"ExitOnInput: input '{action.Inputs[index]}' is not in mapping '{action.Mapping}'.");
            }

            inputs.Add(found);
        }

        CutsceneAsset next;
        try
        {
            // ADR-0037: a cutscene is read as a copy that the director's play owns.
            next = game.AssetContentManager.LoadCopy<CutsceneAsset>(GameManager.FindCutsceneAsset(action.NextCutscene).Id);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return (null, $"ExitOnInput: next_cutscene '{action.NextCutscene}' cannot be used. {exception.Message}");
        }

        return (new CutsceneInputWatch(owner, inputs, game.InputComponent.KeyboardManager, game.InputComponent.MouseManager, game.InputComponent.GamePadManager, next), null);
    }

    /// <summary>
    /// The entity an action targets, looked up when the action starts: the entity bound to the role of a <c>$name</c>
    /// reference, else the entity with that exact name. Null when there is none, or when the bound entity is no longer in
    /// the world.
    /// </summary>
    internal static Entity ResolveEntity(World world, CutsceneDirector owner, string entityReference)
    {
        if (CutsceneRoles.IsRoleReference(entityReference))
        {
            Entity bound = owner.GetBoundEntity(CutsceneRoles.GetRoleName(entityReference));
            return bound != null && IsEntityInWorld(world, bound) ? bound : null;
        }

        return FindEntityByName(world, entityReference);
    }

    /// <summary>Whether this very entity is in the world, by reference: two entities may share a name.</summary>
    internal static bool IsEntityInWorld(World world, Entity entity)
    {
        for (int index = 0; index < world.Entities.Count; index++)
        {
            if (ReferenceEquals(world.Entities[index], entity))
            {
                return true;
            }
        }

        return false;
    }

    internal static Entity FindEntityByName(World world, string entityName)
    {
        for (int index = 0; index < world.Entities.Count; index++)
        {
            Entity entity = world.Entities[index];
            if (string.Equals(entity.Name, entityName, StringComparison.Ordinal))
            {
                return entity;
            }
        }

        return null;
    }

    /// <summary>
    /// Ramps the Music bus volume with the real frame delta, and completes when it reaches the
    /// target. On a game-driven clock it counts the steps instead and completes on step
    /// <see cref="CutsceneDirector.StepsFor(double)"/> (ADR-0304 P2). Blocking on purpose: the next
    /// cutscene action must start on the new level.
    /// </summary>
    private sealed class FadeMusicBusInstruction : ICoroutineInstruction
    {
        private readonly AudioBus _bus;
        private readonly float _startVolume;
        private readonly float _targetVolume;
        private readonly float _duration;
        private readonly int _stepCount;
        private int _step;
        private float _elapsed;

        public FadeMusicBusInstruction(AudioBus bus, float targetVolume, float durationSeconds, CutsceneDirector steppedOwner)
        {
            if (steppedOwner != null && durationSeconds > 0f)
            {
                _stepCount = steppedOwner.StepsFor(durationSeconds);
            }

            _bus = bus;
            _startVolume = bus.Volume;
            _targetVolume = Math.Clamp(targetVolume, AudioVoiceParameters.MinVolume, AudioVoiceParameters.MaxVolume);
            _duration = durationSeconds;
        }

        public bool IsCompleted(CoroutineUpdateContext context)
        {
            if (_duration <= 0f)
            {
                _bus.Volume = _targetVolume;
                return true;
            }

            float progress;
            if (_stepCount > 0)
            {
                _step++;
                progress = _step >= _stepCount ? 1f : (float)_step / _stepCount;
            }
            else
            {
                _elapsed += context.DeltaTime;
                progress = Math.Clamp(_elapsed / _duration, 0f, 1f);
            }

            _bus.Volume = _startVolume + ((_targetVolume - _startVolume) * progress);

            return progress >= 1f;
        }
    }

    /// <summary>
    /// Starts the service's ramp on its first tick, then waits for <see cref="_duration"/> to
    /// elapse. Blocking on purpose: the next cutscene action must start once the screen has
    /// reached the new colour. The ramp itself is advanced by <see cref="ScreenEffectService.Update"/>
    /// every frame (driven by <c>ScreenEffectComponent</c>), not by this instruction - it only
    /// decides when to stop yielding, exactly like <see cref="FadeMusicBusInstruction"/> decides from
    /// its own elapsed time.
    /// </summary>
    private sealed class FadeScreenInstruction : ICoroutineInstruction
    {
        private readonly ScreenEffectService _service;
        private readonly byte _fromR;
        private readonly byte _fromG;
        private readonly byte _fromB;
        private readonly FadeScreenCutsceneActionData _action;
        private readonly float _duration;
        private bool _started;
        private float _elapsed;

        public FadeScreenInstruction(ScreenEffectService service, FadeScreenCutsceneActionData action)
        {
            _service = service;
            _fromR = service.R;
            _fromG = service.G;
            _fromB = service.B;
            _action = action;
            _duration = Math.Max(0f, action.DurationSeconds);
        }

        public bool IsCompleted(CoroutineUpdateContext context)
        {
            if (!_started)
            {
                _started = true;
                _service.StartFade(_fromR, _fromG, _fromB, _action.R, _action.G, _action.B, _duration, _action.BlendMode);

                if (_duration <= 0f)
                {
                    return true;
                }
            }

            _elapsed += context.DeltaTime;
            return _elapsed >= _duration;
        }
    }

    /// <summary>
    /// Completes when the ramp of the service that was current when this instruction was built is over, or when another
    /// ramp or overlay replaced it (<see cref="ScreenEffectService.RampSerial"/>, ADR-0340). It keeps no clock of its own:
    /// the service is advanced by whatever draws it.
    /// </summary>
    private sealed class WaitForScreenRampInstruction : ICoroutineInstruction
    {
        private readonly ScreenEffectService _service;
        private readonly int _rampSerial;

        public WaitForScreenRampInstruction(ScreenEffectService service)
        {
            _service = service;
            _rampSerial = service.RampSerial;
        }

        public bool IsCompleted(CoroutineUpdateContext context)
            => !_service.IsFading || _service.RampSerial != _rampSerial;
    }

    /// <summary>
    /// Completes when the director holds a signal of its name for its play (ADR-0344), or when its delay, if any, is over.
    /// Checked once per update of the director, on either clock. Allocation free.
    /// </summary>
    private sealed class WaitSignalInstruction : ICoroutineInstruction
    {
        public const string SignalReason = "Signal";
        public const string TimeoutReason = "Timeout";

        private readonly CutsceneDirector _owner;
        private readonly string _name;
        private readonly int _playToken;
        private readonly ICoroutineInstruction _timeout;

        public WaitSignalInstruction(CutsceneDirector owner, string name, int playToken, ICoroutineInstruction timeout)
        {
            _owner = owner;
            _name = name;
            _playToken = playToken;
            _timeout = timeout;
        }

        /// <summary>Waiting, Signalled or TimedOut.</summary>
        public string State { get; private set; } = "Waiting";

        /// <summary>Null while waiting and when the wait was cut short (stop, replaced play); then Signal or Timeout.</summary>
        public string StopReason { get; private set; }

        public bool IsCompleted(CoroutineUpdateContext context)
        {
            if (_owner.IsPlayAborted(_playToken))
            {
                // A failed play takes no signal: the wait is cut short, or without a delay it would never end, nor the play with it.
                return true;
            }

            if (_owner.TryConsumeSignal(_name, _playToken))
            {
                State = "Signalled";
                StopReason = SignalReason;
                return true;
            }

            if (_timeout != null && _timeout.IsCompleted(context))
            {
                State = "TimedOut";
                StopReason = TimeoutReason;
                return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Completes when the player continues after the whole line of a box, or when its delay is over if the host of the play answers in
    /// place of the player (ADR-0569). Also completes when the box no longer shows the line: it was closed, its view went away, or
    /// another line took its place. The box then stays open and takes no key. Checked once per update of the director, on either
    /// clock. Allocation free.
    /// </summary>
    private sealed class WaitDialogueInstruction : ICoroutineInstruction
    {
        private readonly CutsceneDirector _owner;
        private readonly int _playToken;
        private readonly string _name;
        private readonly DialogueScreen _screen;
        private readonly DialogueLine _line;
        private readonly ICoroutineInstruction _delay;
        private bool _isContinued;

        /// <param name="screen">The box, or null when no view shows it: only the delay counts then.</param>
        /// <param name="delay">What the action waits for in place of the player, or null.</param>
        public WaitDialogueInstruction(CutsceneDirector owner, int playToken, string name, DialogueScreen screen, DialogueLine line, ICoroutineInstruction delay)
        {
            _owner = owner;
            _playToken = playToken;
            _name = name;
            _screen = screen;
            _line = line;
            _delay = delay;
            if (delay == null)
            {
                screen.ContinueRequested += OnContinueRequested;
            }
        }

        public bool IsCompleted(CoroutineUpdateContext context)
        {
            bool isCompleted = _isContinued
                || _owner.IsPlayAborted(_playToken)
                || (_screen != null && !_owner.DialogueBoxes.IsShowing(_name, _screen, _line))
                || (_delay != null && _delay.IsCompleted(context));
            if (isCompleted && _delay == null)
            {
                _screen.ContinueRequested -= OnContinueRequested;
            }

            return isCompleted;
        }

        private void OnContinueRequested(object sender, EventArgs e)
        {
            // Another line may have taken the place of this one since the last check.
            if (_isContinued || !_owner.DialogueBoxes.IsShowing(_name, _screen, _line))
            {
                return;
            }

            // At once and not at the next check: a second press is for another box, or for the game.
            _isContinued = true;
            _screen.AcceptsInput = false;
        }
    }

    /// <summary>Completes once no video of the screen is playing: each has ended or been skipped.</summary>
    private sealed class WaitForVideosInstruction : ICoroutineInstruction
    {
        private readonly DataDrivenScreen _screen;

        public WaitForVideosInstruction(DataDrivenScreen screen) => _screen = screen;

        public bool IsCompleted(CoroutineUpdateContext context) => !_screen.IsAnyVideoPlaying;
    }

    private sealed class NavigateToCutsceneInstruction : ICoroutineInstruction
    {
        private const string ReachedDestinationReason = "ReachedDestination";
        private const string CancelledReason = "Cancelled";
        private const string TimeoutReason = "Timeout";

        private readonly NavigationAgentComponent _navigationAgent;
        private readonly float _timeoutSeconds;
        private float _elapsedSeconds;

        public NavigateToCutsceneInstruction(NavigationAgentComponent navigationAgent, float timeoutSeconds)
        {
            _navigationAgent = navigationAgent ?? throw new ArgumentNullException(nameof(navigationAgent));
            _timeoutSeconds = timeoutSeconds;
            State = "Moving";
            StopReason = string.Empty;
        }

        public bool ReachedDestination { get; private set; }

        public string State { get; private set; }

        public string StopReason { get; private set; }

        public bool IsCompleted(CoroutineUpdateContext context)
        {
            if (_navigationAgent.ReachedDestination)
            {
                ReachedDestination = true;
                State = "Completed";
                StopReason = ReachedDestinationReason;
                return true;
            }

            if (!_navigationAgent.HasDestination && !_navigationAgent.HasPath && !_navigationAgent.IsPathRequestPending)
            {
                State = "Cancelled";
                StopReason = CancelledReason;
                return true;
            }

            if (_timeoutSeconds > 0f)
            {
                _elapsedSeconds += Math.Max(0f, context.DeltaTime);
                if (_elapsedSeconds >= _timeoutSeconds)
                {
                    _navigationAgent.Cancel();
                    State = "TimedOut";
                    StopReason = TimeoutReason;
                    return true;
                }
            }

            State = _navigationAgent.IsPathRequestPending ? "PathPending" : "Moving";
            return false;
        }
    }
}