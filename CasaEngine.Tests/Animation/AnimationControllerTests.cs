using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

public class AnimationControllerTests
{
    [Fact]
    public void Play_SamplesCurrentClipIntoOutputPose()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "A", Vector3.Zero, new Vector3(4f, 0f, 0f));
        var controller = new AnimationController(skeleton);

        controller.Play(clip);
        controller.Update(0.5f);

        Assert.Equal(new Vector3(2f, 0f, 0f), controller.OutputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void CrossFade_BlendsSourceAndTargetClips()
    {
        var skeleton = CreateSkeleton();
        var clipA = CreateClip(skeleton, "A", Vector3.Zero, Vector3.Zero);
        var clipB = CreateClip(skeleton, "B", new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 0f));
        var controller = new AnimationController(skeleton);

        controller.Play(clipA);
        controller.CrossFade(clipB, 1f);
        controller.Update(0.5f);

        Assert.True(controller.IsCrossFading);
        Assert.Equal(new Vector3(5f, 0f, 0f), controller.OutputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void CrossFade_CompletesAndPromotesTargetState()
    {
        var skeleton = CreateSkeleton();
        var clipA = CreateClip(skeleton, "A", Vector3.Zero, Vector3.Zero);
        var clipB = CreateClip(skeleton, "B", new Vector3(8f, 0f, 0f), new Vector3(8f, 0f, 0f));
        var controller = new AnimationController(skeleton);

        controller.Play(clipA);
        controller.CrossFade(clipB, 0.25f);
        controller.Update(0.3f);

        Assert.False(controller.IsCrossFading);
        Assert.NotNull(controller.CurrentState);
        Assert.Equal("B", controller.CurrentState!.Clip.Name);
        Assert.Equal(new Vector3(8f, 0f, 0f), controller.OutputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void CrossFade_WithEaseOutCubic_UsesNonLinearBlendWeight()
    {
        var skeleton = CreateSkeleton();
        var clipA = CreateClip(skeleton, "A", Vector3.Zero, Vector3.Zero);
        var clipB = CreateClip(skeleton, "B", new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 0f));
        var controller = new AnimationController(skeleton);

        controller.Play(clipA);
        controller.CrossFade(
            clipB,
            1f,
            new AnimationCrossFadeSettings
            {
                EasingMode = AnimationTransitionEasingMode.EaseOutCubic,
            });
        controller.Update(0.5f);

        Assert.Equal(new Vector3(8.75f, 0f, 0f), controller.OutputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void CrossFade_WithRootVelocityPreservation_PushesTransitionForward()
    {
        var skeleton = CreateSkeleton();
        var movingClip = CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(10f, 0f, 0f));
        var idleClip = CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero);
        var defaultController = new AnimationController(skeleton);
        var preservedController = new AnimationController(skeleton);

        defaultController.Play(movingClip);
        preservedController.Play(movingClip);
        defaultController.Update(0.4f);
        preservedController.Update(0.4f);

        defaultController.CrossFade(idleClip, 1f);
        preservedController.CrossFade(
            idleClip,
            1f,
            new AnimationCrossFadeSettings
            {
                PreserveRootTranslationVelocity = true,
            });

        defaultController.Update(0.2f);
        preservedController.Update(0.2f);

        Assert.True(
            preservedController.OutputPose.GetTransform(0).Translation.X > defaultController.OutputPose.GetTransform(0).Translation.X,
            "The preserved transition should keep more forward motion than the default linear cross-fade.");
    }

    [Fact]
    public void Update_ExtractsRootMotionDeltaFromOutputPose()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(10f, 0f, 0f));
        var controller = new AnimationController(skeleton);

        controller.Play(clip);
        controller.Update(0.25f);
        var firstDelta = controller.ConsumeRootMotionDelta();

        controller.Update(0.25f);
        var secondDelta = controller.ConsumeRootMotionDelta();

        Assert.Equal(new Vector3(2.5f, 0f, 0f), firstDelta.Translation);
        Assert.Equal(new Vector3(2.5f, 0f, 0f), secondDelta.Translation);
        Assert.Equal(Quaternion.Identity, firstDelta.Rotation);
    }

    [Fact]
    public void Update_InApplyRootMotionMode_RemovesRootTransformFromOutputPose()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(10f, 0f, 0f));
        var controller = new AnimationController(skeleton)
        {
            RootMotionMode = RootMotionMode.Apply,
        };

        controller.Play(clip);
        controller.Update(0.25f);
        var rootMotionDelta = controller.ConsumeRootMotionDelta();

        Assert.Equal(new Vector3(2.5f, 0f, 0f), rootMotionDelta.Translation);
        Assert.Equal(Vector3.Zero, controller.OutputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void OverrideLayer_WithBoneMask_AffectsOnlyMaskedJoint()
    {
        var skeleton = CreateTwoJointSkeleton();
        var baseClip = CreateTwoJointClip(skeleton, "Base", Vector3.Zero, new Vector3(0f, 1f, 0f));
        var upperBodyClip = CreateTwoJointClip(skeleton, "Upper", Vector3.Zero, new Vector3(0f, 5f, 0f));
        var controller = new AnimationController(skeleton);
        var mask = new BoneMask(skeleton);
        mask.SetWeight(1, 1f);

        controller.Play(baseClip);
        controller.SetLayerAnimation(0, upperBodyClip, mask, 1f, AnimationLayerBlendMode.Override);
        controller.Update(1f);

        Assert.Equal(Vector3.Zero, controller.OutputPose.GetTransform(0).Translation);
        Assert.Equal(new Vector3(0f, 5f, 0f), controller.OutputPose.GetTransform(1).Translation);
    }

    [Fact]
    public void AdditiveLayer_UsesBindPoseAsReference()
    {
        var skeleton = CreateTwoJointSkeleton();
        var baseClip = CreateTwoJointClip(skeleton, "Base", Vector3.Zero, new Vector3(0f, 2f, 0f));
        var additiveClip = CreateTwoJointClip(skeleton, "Add", Vector3.Zero, new Vector3(0f, 4f, 0f));
        var controller = new AnimationController(skeleton);
        var mask = new BoneMask(skeleton);
        mask.SetWeight(1, 1f);

        controller.Play(baseClip);
        controller.SetLayerAnimation(0, additiveClip, mask, 0.5f, AnimationLayerBlendMode.Additive);
        controller.Update(1f);

        Assert.Equal(new Vector3(0f, 3.5f, 0f), controller.OutputPose.GetTransform(1).Translation);
    }

    [Fact]
    public void Update_DispatchesAnimationEvents_WhenCrossingKeyframes()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(
            skeleton,
            "Events",
            Vector3.Zero,
            Vector3.Zero,
            new AnimationEventTrack(
                new[]
                {
                    new AnimationEventKeyframe(0.25f, "Footstep"),
                }));
        var controller = new AnimationController(skeleton);
        var triggeredEvents = new List<string>();
        controller.AnimationEventTriggered += keyframe => triggeredEvents.Add(keyframe.EventName);

        controller.Play(clip);
        controller.Update(0.3f);

        Assert.Single(triggeredEvents);
        Assert.Equal("Footstep", triggeredEvents[0]);
    }

    [Fact]
    public void Seek_DoesNotDispatchAnimationEvents()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(
            skeleton,
            "Events",
            Vector3.Zero,
            Vector3.Zero,
            new AnimationEventTrack(
                new[]
                {
                    new AnimationEventKeyframe(0.25f, "Footstep"),
                }));
        var controller = new AnimationController(skeleton);
        var triggeredEvents = new List<string>();
        controller.AnimationEventTriggered += keyframe => triggeredEvents.Add(keyframe.EventName);

        controller.Play(clip);
        controller.Seek(0.5f);

        Assert.Empty(triggeredEvents);
    }

    [Fact]
    public void Update_DispatchesLoopedAnimationEvents_AfterWrap()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(
            skeleton,
            "Events",
            Vector3.Zero,
            Vector3.Zero,
            new AnimationEventTrack(
                new[]
                {
                    new AnimationEventKeyframe(0.1f, "LoopEvent"),
                    new AnimationEventKeyframe(0.9f, "EndEvent"),
                }));
        var controller = new AnimationController(skeleton);
        var triggeredEvents = new List<string>();
        controller.AnimationEventTriggered += keyframe => triggeredEvents.Add(keyframe.EventName);

        controller.Play(clip);
        controller.Update(0.95f);
        controller.Update(0.2f);

        Assert.Equal(new[] { "LoopEvent", "EndEvent", "LoopEvent" }, triggeredEvents);
    }

    // Characterization of the event crossing rules (add-animation-event-sounds, task 1.1): these tests pin what the
    // controller does today, they do not state a wanted behaviour.

    [Fact]
    public void Update_NeverDispatchesAnEventAtTimeZero_OfALoopingClip()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Events", Vector3.Zero, Vector3.Zero, CreateNamedEventTrack((0f, "Start")));
        var controller = new AnimationController(skeleton);
        var triggeredEvents = RecordEventNames(controller);

        controller.Play(clip, loop: true);
        controller.Update(0.5f);
        controller.Update(0.6f);
        controller.Update(2f);

        Assert.Empty(triggeredEvents);
    }

    [Fact]
    public void Update_DispatchesAnEventAtTheExactDuration_OncePerTurnOfALoopingClip()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Events", Vector3.Zero, Vector3.Zero, CreateNamedEventTrack((1f, "End")));
        var controller = new AnimationController(skeleton);
        var triggeredEvents = RecordEventNames(controller);

        controller.Play(clip, loop: true);
        controller.Update(0.5f);
        Assert.Empty(triggeredEvents);

        controller.Update(0.75f);
        Assert.Equal(new[] { "End" }, triggeredEvents);

        controller.Update(1f);
        Assert.Equal(new[] { "End", "End" }, triggeredEvents);
    }

    [Fact]
    public void Update_DispatchesAnEventAtTheExactDuration_WhenANonLoopingClipReachesItsEnd()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Events", Vector3.Zero, Vector3.Zero, CreateNamedEventTrack((1f, "End")));
        var controller = new AnimationController(skeleton);
        var triggeredEvents = RecordEventNames(controller);

        controller.Play(clip, loop: false);
        controller.Update(1.5f);
        controller.Update(1f);

        Assert.Equal(new[] { "End" }, triggeredEvents);
    }

    [Fact]
    public void Update_BackwardWithinOneTurnOfALoopingClip_DispatchesNothing()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Events", Vector3.Zero, Vector3.Zero, CreateNamedEventTrack((0.5f, "Middle")));
        var controller = new AnimationController(skeleton);
        var triggeredEvents = RecordEventNames(controller);

        controller.Play(clip, loop: true, speed: -1f);
        controller.Seek(0.6f);
        controller.Update(0.2f);

        Assert.Equal(0.4f, controller.CurrentState!.TimeSeconds, 4);
        Assert.Empty(triggeredEvents);
    }

    [Fact]
    public void Update_BackwardAcrossATurnOfALoopingClip_DispatchesThroughTheForwardRanges()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(
            skeleton,
            "Events",
            Vector3.Zero,
            Vector3.Zero,
            CreateNamedEventTrack((0.1f, "A"), (0.5f, "B"), (0.8f, "C")));
        var controller = new AnimationController(skeleton);
        var triggeredEvents = RecordEventNames(controller);

        controller.Play(clip, loop: true, speed: -1f);
        controller.Seek(0.2f);
        controller.Update(0.3f);

        // Time goes from 0.2 to -0.1 (0.9 wrapped): the controller dispatches (0.2, 1] then (0, 0.9], as for a
        // forward step, instead of the events crossed backward (A only).
        Assert.Equal(new[] { "B", "C", "A", "B", "C" }, triggeredEvents);
    }

    [Fact]
    public void CrossFade_DoesNotDispatchTheTargetClipEvents_UntilTheTargetIsCurrent()
    {
        var skeleton = CreateSkeleton();
        var source = CreateClip(skeleton, "Source", Vector3.Zero, Vector3.Zero);
        var target = CreateClip(skeleton, "Target", Vector3.Zero, Vector3.Zero, CreateNamedEventTrack((0.2f, "Step")));
        var controller = new AnimationController(skeleton);
        var triggeredEvents = RecordEventNames(controller);

        controller.Play(source, loop: true);
        controller.CrossFade(target, 0.5f, loop: true);
        controller.Update(0.25f);
        controller.Update(0.25f);

        Assert.False(controller.IsCrossFading);
        Assert.Equal("Target", controller.CurrentState!.Clip.Name);
        Assert.Empty(triggeredEvents);

        controller.Update(0.6f);
        Assert.Empty(triggeredEvents);

        controller.Update(0.2f);
        Assert.Equal(new[] { "Step" }, triggeredEvents);
    }

    [Fact]
    public void PlayGraph_DispatchesNoClipEvent()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Events", Vector3.Zero, Vector3.Zero, CreateNamedEventTrack((0.25f, "Footstep")));
        var controller = new AnimationController(skeleton);
        var triggeredEvents = RecordEventNames(controller);

        controller.PlayGraph(new AnimationClipNode(clip, loop: true));
        controller.Update(0.5f);
        controller.Update(1f);
        controller.Advance(0.5f);

        Assert.Empty(triggeredEvents);
    }

    [Fact]
    public void Seek_PastAnEvent_ThenUpdate_DoesNotDispatchTheSkippedEvent()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Events", Vector3.Zero, Vector3.Zero, CreateNamedEventTrack((0.25f, "Footstep")));
        var controller = new AnimationController(skeleton);
        var triggeredEvents = RecordEventNames(controller);

        controller.Play(clip, loop: false);
        controller.Seek(0.5f);
        controller.Update(0.1f);

        Assert.Empty(triggeredEvents);
    }

    [Fact]
    public void Layer_RaisesItsEventsOnce_AfterTheOnesOfTheCurrentState()
    {
        var controller = CreateControllerWithEventLayer(out _);
        var triggeredEvents = RecordEventNames(controller);

        controller.Update(0.25f);
        Assert.Empty(triggeredEvents);

        controller.Update(0.25f);
        controller.Update(0.25f);

        Assert.Equal(new[] { "Step", "Hit" }, triggeredEvents);
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("paused")]
    [InlineData("weightless")]
    public void Layer_ThatIsMute_RaisesNothing(string why)
    {
        var controller = CreateControllerWithEventLayer(out _);
        var triggeredEvents = RecordEventNames(controller);
        switch (why)
        {
            case "disabled":
                controller.ClearLayer(0);
                break;
            case "paused":
                controller.Layers[0].Pause();
                break;
            default:
                controller.SetLayerWeight(0, 0f);
                break;
        }

        controller.Update(0.75f);

        Assert.DoesNotContain("Hit", triggeredEvents);
    }

    [Fact]
    public void Layer_UnderAGraph_RaisesItsEvents()
    {
        var controller = CreateControllerWithEventLayer(out var clip);
        controller.PlayGraph(new AnimationClipNode(clip));
        var triggeredEvents = RecordEventNames(controller);

        controller.Update(0.75f);

        Assert.Equal(new[] { "Hit" }, triggeredEvents);
    }

    [Fact]
    public void Layer_ReplacedByASubscriber_PlaysTheNewClipFromTheNextUpdate()
    {
        var controller = CreateControllerWithEventLayer(out var clip);
        var second = CreateClip(clip.Skeleton, "Second", Vector3.Zero, Vector3.Zero, CreateNamedEventTrack((0.1f, "Early")));
        var triggeredEvents = RecordEventNames(controller);
        controller.AnimationEventTriggered += keyframe =>
        {
            if (keyframe.EventName == "Step")
            {
                controller.SetLayerAnimation(0, second, loop: false);
            }
        };

        controller.Update(0.75f);
        controller.Update(0.2f);

        // The step that replaced the layer keeps what it had crossed.
        Assert.Equal(new[] { "Step", "Hit", "Early" }, triggeredEvents);
    }

    /// <summary>A current clip with "Step" at 0.3 s and, on layer 0, a clip with "Hit" at 0.4 s.</summary>
    private static AnimationController CreateControllerWithEventLayer(out AnimationClip baseClip)
    {
        var skeleton = CreateSkeleton();
        baseClip = CreateClip(skeleton, "Base", Vector3.Zero, Vector3.Zero, CreateNamedEventTrack((0.3f, "Step")));
        var layerClip = CreateClip(skeleton, "Layer", Vector3.Zero, Vector3.Zero, CreateNamedEventTrack((0.4f, "Hit")));
        var controller = new AnimationController(skeleton);
        controller.Play(baseClip, loop: false);
        controller.SetLayerAnimation(0, layerClip, loop: false);
        return controller;
    }

    private static AnimationEventTrack CreateNamedEventTrack(params (float TimeSeconds, string Name)[] events)
    {
        var keyframes = new AnimationEventKeyframe[events.Length];
        for (var index = 0; index < events.Length; index++)
        {
            keyframes[index] = new AnimationEventKeyframe(events[index].TimeSeconds, events[index].Name);
        }

        return new AnimationEventTrack(keyframes);
    }

    private static List<string> RecordEventNames(AnimationController controller)
    {
        var triggeredEvents = new List<string>();
        controller.AnimationEventTriggered += keyframe => triggeredEvents.Add(keyframe.EventName);
        return triggeredEvents;
    }

    [Fact]
    public void PlayGraph_AdvancesRuntimeNodesAndEvaluatesOutputPose()
    {
        var skeleton = CreateSkeleton();
        var idleNode = new AnimationClipNode(CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero), loop: false);
        var runNode = new AnimationClipNode(CreateClip(skeleton, "Run", Vector3.Zero, new Vector3(8f, 0f, 0f)), loop: false);
        var graphRoot = new BlendSpace1DNode(
            new[]
            {
                new BlendSpace1DSample(0f, idleNode),
                new BlendSpace1DSample(1f, runNode),
            },
            parameter: 0.5f);
        var controller = new AnimationController(skeleton);

        controller.PlayGraph(graphRoot);
        controller.Update(1f);

        Assert.True(controller.HasAnimationGraph);
        Assert.True(controller.IsPlaying);
        Assert.Equal(1f, controller.CurrentTimeSeconds);
        Assert.Equal(new Vector3(4f, 0f, 0f), controller.OutputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void PauseAndResume_GraphPlaybackStopsAndRestartsNodeAdvancement()
    {
        var skeleton = CreateSkeleton();
        var clipNode = new AnimationClipNode(CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(4f, 0f, 0f)), loop: false);
        var controller = new AnimationController(skeleton);

        controller.PlayGraph(clipNode);
        controller.Update(0.25f);
        controller.Pause();
        controller.Update(0.25f);

        Assert.Equal(new Vector3(1f, 0f, 0f), controller.OutputPose.GetTransform(0).Translation);
        Assert.False(controller.IsPlaying);

        controller.Resume();
        controller.Update(0.25f);

        Assert.Equal(new Vector3(2f, 0f, 0f), controller.OutputPose.GetTransform(0).Translation);
        Assert.True(controller.IsPlaying);
    }

    [Fact]
    public void Advance_WhilePausedGraph_StepsPlaybackForward()
    {
        var skeleton = CreateSkeleton();
        var clipNode = new AnimationClipNode(CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(4f, 0f, 0f)), loop: false);
        var controller = new AnimationController(skeleton);

        controller.PlayGraph(clipNode);
        controller.Pause();
        controller.Update(0.5f);

        Assert.Equal(Vector3.Zero, controller.OutputPose.GetTransform(0).Translation);

        controller.Advance(0.25f);

        Assert.Equal(new Vector3(1f, 0f, 0f), controller.OutputPose.GetTransform(0).Translation);
        Assert.False(controller.IsPlaying);
    }

    [Fact]
    public void Advance_WhilePausedSingleState_StepsPlaybackForward()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(8f, 0f, 0f));
        var controller = new AnimationController(skeleton);

        controller.Play(clip, loop: false);
        controller.Pause();
        controller.Update(0.5f);

        Assert.Equal(Vector3.Zero, controller.OutputPose.GetTransform(0).Translation);

        controller.Advance(0.25f);

        Assert.Equal(new Vector3(2f, 0f, 0f), controller.OutputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void Update_UnderAGraph_AdvancesTheLayers()
    {
        var skeleton = CreateSkeleton();
        var clipNode = new AnimationClipNode(CreateClip(skeleton, "Base", Vector3.Zero, Vector3.Zero), loop: false);
        var layerClip = CreateClip(skeleton, "Layer", Vector3.Zero, new Vector3(4f, 0f, 0f));
        var controller = new AnimationController(skeleton);

        controller.PlayGraph(clipNode);
        controller.SetLayerAnimation(0, layerClip, loop: false);
        controller.Update(0.5f);

        Assert.Equal(0.5f, controller.Layers[0].State.TimeSeconds);
        Assert.Equal(new Vector3(2f, 0f, 0f), controller.OutputPose.GetTransform(0).Translation);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Advance_WhilePaused_AdvancesTheLayers(bool underAGraph)
    {
        var skeleton = CreateSkeleton();
        var baseClip = CreateClip(skeleton, "Base", Vector3.Zero, Vector3.Zero);
        var layerClip = CreateClip(skeleton, "Layer", Vector3.Zero, new Vector3(4f, 0f, 0f));
        var controller = new AnimationController(skeleton);

        if (underAGraph)
        {
            controller.PlayGraph(new AnimationClipNode(baseClip, loop: false));
        }
        else
        {
            controller.Play(baseClip, loop: false);
        }

        controller.SetLayerAnimation(0, layerClip, loop: false);
        controller.Pause();
        controller.Advance(0.5f);

        Assert.Equal(0.5f, controller.Layers[0].State.TimeSeconds);
        Assert.Equal(new Vector3(2f, 0f, 0f), controller.OutputPose.GetTransform(0).Translation);
    }

    [Theory]
    [InlineData(AnimationTransitionMode.CrossFade)]
    [InlineData(AnimationTransitionMode.Inertialize)]
    public void Pause_DuringACrossFade_FreezesTheFadeUntilResume(AnimationTransitionMode transitionMode)
    {
        var skeleton = CreateSkeleton();
        var clipA = CreateClip(skeleton, "A", Vector3.Zero, Vector3.Zero);
        var clipB = CreateClip(skeleton, "B", new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, 0f));
        var controller = new AnimationController(skeleton);

        controller.Play(clipA);
        controller.CrossFade(clipB, 1f, new AnimationCrossFadeSettings { TransitionMode = transitionMode });
        controller.Update(0.25f);
        var pausedWeight = controller.CrossFadeBlendWeight;
        var pausedTranslation = controller.OutputPose.GetTransform(0).Translation;

        controller.Pause();
        controller.Update(2f);

        Assert.True(controller.IsCrossFading);
        Assert.Equal(pausedWeight, controller.CrossFadeBlendWeight);
        Assert.Equal(pausedTranslation, controller.OutputPose.GetTransform(0).Translation);

        controller.Resume();
        controller.Update(0.25f);

        Assert.Equal(0.5f, controller.CrossFadeBlendWeight);
    }

    [Fact]
    public void Pause_DuringACrossFadeThatPreservesRootVelocity_KeepsThePose()
    {
        var skeleton = CreateSkeleton();
        var movingClip = CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(10f, 0f, 0f));
        var idleClip = CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero);
        var controller = new AnimationController(skeleton);

        controller.Play(movingClip);
        controller.Update(0.4f);
        controller.CrossFade(idleClip, 1f, new AnimationCrossFadeSettings { PreserveRootTranslationVelocity = true });
        controller.Update(0.2f);
        var pausedTranslation = controller.OutputPose.GetTransform(0).Translation;

        controller.Pause();
        controller.Update(0.2f);

        Assert.Equal(pausedTranslation, controller.OutputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void CrossFade_AfterTheSourceClipEnded_StillRuns()
    {
        var skeleton = CreateSkeleton();
        var clipA = CreateClip(skeleton, "A", Vector3.Zero, Vector3.Zero);
        var clipB = CreateClip(skeleton, "B", Vector3.Zero, Vector3.Zero);
        var controller = new AnimationController(skeleton);

        controller.Play(clipA, loop: false);
        controller.CrossFade(clipB, 1f);
        controller.Update(1.5f);

        Assert.False(controller.IsCrossFading);
        Assert.Equal("B", controller.CurrentState!.Clip.Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CrossFade_WhilePaused_RunsAfterANewRequestOrAdvance(bool advance)
    {
        var skeleton = CreateSkeleton();
        var clipA = CreateClip(skeleton, "A", Vector3.Zero, Vector3.Zero);
        var clipB = CreateClip(skeleton, "B", Vector3.Zero, Vector3.Zero);
        var controller = new AnimationController(skeleton);

        controller.Play(clipA);
        if (advance)
        {
            controller.CrossFade(clipB, 1f);
            controller.Pause();
            controller.Advance(0.5f);
        }
        else
        {
            controller.Pause();
            controller.CrossFade(clipB, 1f);
            controller.Update(0.5f);
        }

        Assert.Equal(0.5f, controller.CrossFadeBlendWeight);
    }

    [Fact]
    public void Inertialize_FirstUpdateAfterTransitionStart_HasNoPop()
    {
        var skeleton = CreateThreeJointSkeleton();
        var movingClip = CreateThreeJointLinearClip(skeleton, "Move", velocityPerSecond: 4f, durationSeconds: 4f);
        var idleClip = CreateThreeJointStationaryClip(skeleton, "Idle", translation: new Vector3(100f, 50f, -30f));
        var controller = new AnimationController(skeleton);

        controller.Play(movingClip, loop: false);
        controller.Update(0.5f);
        controller.Update(0.5f);

        var previousTranslations = new Vector3[skeleton.Count];
        for (var jointIndex = 0; jointIndex < skeleton.Count; jointIndex++)
        {
            previousTranslations[jointIndex] = controller.OutputPose.GetTransform(jointIndex).Translation;
        }

        controller.CrossFade(
            idleClip,
            1f,
            new AnimationCrossFadeSettings { TransitionMode = AnimationTransitionMode.Inertialize },
            loop: false);
        controller.Update(1e-5f);

        for (var jointIndex = 0; jointIndex < skeleton.Count; jointIndex++)
        {
            var newTranslation = controller.OutputPose.GetTransform(jointIndex).Translation;
            Assert.True(
                Vector3.Distance(previousTranslations[jointIndex], newTranslation) < 1e-3f,
                $"Joint {jointIndex} popped: {previousTranslations[jointIndex]} -> {newTranslation}");
        }
    }

    [Fact]
    public void Inertialize_FirstFrameVelocity_MatchesSourceVelocity()
    {
        var skeleton = CreateThreeJointSkeleton();
        const float velocityPerSecond = 4f;
        var movingClip = CreateThreeJointLinearClip(skeleton, "Move", velocityPerSecond, durationSeconds: 4f);
        var idleClip = CreateThreeJointStationaryClip(skeleton, "Idle", translation: new Vector3(100f, 50f, -30f));
        var controller = new AnimationController(skeleton);

        controller.Play(movingClip, loop: false);
        controller.Update(0.5f);
        controller.Update(0.5f);

        var previousTranslation = controller.OutputPose.GetTransform(0).Translation;

        controller.CrossFade(
            idleClip,
            1f,
            new AnimationCrossFadeSettings { TransitionMode = AnimationTransitionMode.Inertialize },
            loop: false);

        const float dt = 1e-3f;
        controller.Update(dt);
        var newTranslation = controller.OutputPose.GetTransform(0).Translation;
        var measuredVelocity = (newTranslation - previousTranslation) / dt;

        Assert.Equal(velocityPerSecond, measuredVelocity.X, tolerance: 0.05f);
    }

    [Fact]
    public void Inertialize_AtTransitionEnd_ConvergesExactlyOnTarget_AndStaysThere()
    {
        var skeleton = CreateThreeJointSkeleton();
        var movingClip = CreateThreeJointLinearClip(skeleton, "Move", velocityPerSecond: 4f, durationSeconds: 4f);
        var targetTranslation = new Vector3(100f, 50f, -30f);
        var idleClip = CreateThreeJointStationaryClip(skeleton, "Idle", translation: targetTranslation);
        var controller = new AnimationController(skeleton);

        controller.Play(movingClip, loop: false);
        controller.Update(0.5f);
        controller.Update(0.5f);

        controller.CrossFade(
            idleClip,
            1f,
            new AnimationCrossFadeSettings { TransitionMode = AnimationTransitionMode.Inertialize },
            loop: false);
        controller.Update(1f);

        Assert.False(controller.IsCrossFading);
        for (var jointIndex = 0; jointIndex < skeleton.Count; jointIndex++)
        {
            Assert.True(Vector3.Distance(targetTranslation, controller.OutputPose.GetTransform(jointIndex).Translation) < 1e-4f);
        }

        controller.Update(0.25f);
        Assert.True(Vector3.Distance(targetTranslation, controller.OutputPose.GetTransform(0).Translation) < 1e-4f);
    }

    [Fact]
    public void Inertialize_RotationOffset_DecaysThroughShortestPath()
    {
        var skeleton = CreateSkeleton();
        var longWayRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(350f));
        var sourceClip = CreateRotationClip(skeleton, "Source", longWayRotation);
        var targetClip = CreateRotationClip(skeleton, "Target", Quaternion.Identity);
        var controller = new AnimationController(skeleton);

        controller.Play(sourceClip, loop: false);
        controller.Update(0.1f);
        controller.Update(0.1f);

        controller.CrossFade(
            targetClip,
            1f,
            new AnimationCrossFadeSettings { TransitionMode = AnimationTransitionMode.Inertialize },
            loop: false);

        controller.Update(0.25f);
        AssertShortestPathAngle(controller.OutputPose.GetTransform(0).Rotation);

        controller.Update(0.25f);
        AssertShortestPathAngle(controller.OutputPose.GetTransform(0).Rotation);

        static void AssertShortestPathAngle(Quaternion rotation)
        {
            var normalized = Quaternion.Normalize(rotation);
            var clampedW = Math.Clamp(MathF.Abs(normalized.W), -1f, 1f);
            var angleDegrees = MathHelper.ToDegrees(2f * MathF.Acos(clampedW));

            // The offset started at -10 degrees (the short way around from 350). If the decay
            // took the long way (350 degrees), the intermediate angle would spike towards 350;
            // taking the short way it must never exceed the initial 10-degree offset (plus a
            // small margin for the quintic's non-monotonic tail).
            Assert.True(angleDegrees < 15f, $"Rotation offset took the long way around: {angleDegrees} degrees.");
        }
    }

    [Fact]
    public void AnimationFinished_IsRaisedOnceAtTheEndOfANonLoopingState_WithoutAnEventTrack()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "A", Vector3.Zero, Vector3.One);
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);

        controller.Play(clip, loop: false);
        controller.Update(0.6f);
        Assert.Empty(recorder.Finished);

        controller.Update(0.6f);
        Assert.Equal(new[] { clip }, recorder.Finished);

        controller.Update(0.6f);
        Assert.Single(recorder.Finished);
        Assert.Empty(recorder.Looped);
    }

    [Fact]
    public void AnimationFinished_IsRaisedWhenAdvanceReachesTheEnd_WhilePaused()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "A", Vector3.Zero, Vector3.One);
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);

        controller.Play(clip, loop: false);
        controller.Pause();
        controller.Update(2f);
        Assert.Empty(recorder.Finished);

        controller.Advance(0.5f);
        Assert.Empty(recorder.Finished);

        controller.Advance(0.6f);
        Assert.Equal(new[] { clip }, recorder.Finished);

        controller.Advance(0.6f);
        Assert.Single(recorder.Finished);
    }

    [Fact]
    public void AnimationFinished_ForAClipWithoutDuration_IsRaisedOnTheFirstUpdate()
    {
        var skeleton = CreateSkeleton();
        var clip = new AnimationClip("Zero", skeleton, Array.Empty<JointAnimationTrack>());
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);

        controller.Play(clip, loop: false);
        Assert.Empty(recorder.Finished);

        controller.Update(0.1f);
        controller.Update(0.1f);

        Assert.Equal(new[] { clip }, recorder.Finished);
    }

    [Fact]
    public void AnimationFinished_PlayingBackward_IsRaisedAtTimeZero()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "A", Vector3.Zero, Vector3.One);
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);

        controller.Play(clip, loop: false, speed: -1f);
        controller.Seek(0.5f);
        controller.Update(0.3f);
        Assert.Empty(recorder.Finished);

        controller.Update(0.3f);
        Assert.Equal(new[] { clip }, recorder.Finished);
        Assert.Equal(0f, controller.CurrentTimeSeconds);
    }

    [Fact]
    public void AnimationFinished_IsNeverRaisedForALoopingState()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "A", Vector3.Zero, Vector3.One);
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);

        controller.Play(clip, loop: true);
        controller.Update(0.6f);
        controller.Update(0.6f);
        controller.Update(0.6f);

        Assert.Empty(recorder.Finished);
    }

    [Fact]
    public void AnimationFinished_IsNeverRaisedWithAZeroSpeed()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "A", Vector3.Zero, Vector3.One);
        var zeroDurationClip = new AnimationClip("Zero", skeleton, Array.Empty<JointAnimationTrack>());
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);

        controller.Play(clip, loop: false, speed: 0f);
        controller.Seek(1f);
        controller.Update(1f);
        controller.Advance(1f);
        controller.Play(zeroDurationClip, loop: false, speed: 0f);
        controller.Update(1f);
        controller.Advance(1f);

        Assert.Empty(recorder.Finished);
    }

    [Fact]
    public void AnimationFinished_IsNotRaisedAgain_AfterSeekThenResume()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "A", Vector3.Zero, Vector3.One);
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);

        controller.Play(clip, loop: false);
        controller.Update(1.2f);
        Assert.Single(recorder.Finished);

        controller.Seek(0.2f);
        controller.Resume();
        controller.Update(1.2f);
        Assert.Single(recorder.Finished);

        controller.Play(clip, loop: false);
        controller.Update(1.2f);
        Assert.Equal(2, recorder.Finished.Count);
    }

    [Fact]
    public void AnimationLooped_IsRaisedOncePerTurn_AndSeveralTimesWhenOneStepCoversSeveralTurns()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "A", Vector3.Zero, Vector3.One);
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);

        controller.Play(clip, loop: true);
        controller.Update(0.6f);
        Assert.Empty(recorder.Looped);

        controller.Update(0.6f);
        Assert.Single(recorder.Looped);

        controller.Update(2.2f);
        Assert.Equal(3, recorder.Looped.Count);
        Assert.All(recorder.Looped, looped => Assert.Same(clip, looped));
        Assert.Empty(recorder.Finished);
    }

    [Fact]
    public void AnimationLooped_UsesTheLoopPeriodOfTheClip()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "A", Vector3.Zero, Vector3.One).WithLoopPeriod(2f);
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);

        controller.Play(clip, loop: true);
        controller.Update(1.5f);
        Assert.Empty(recorder.Looped);

        controller.Update(1f);
        Assert.Single(recorder.Looped);
    }

    [Fact]
    public void AnimationLooped_PlayingBackward_IsRaisedWhenTimeCrossesZero()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "A", Vector3.Zero, Vector3.One);
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);

        controller.Play(clip, loop: true, speed: -1f);
        controller.Seek(0.2f);
        controller.Update(0.1f);
        Assert.Empty(recorder.Looped);

        controller.Update(0.3f);
        Assert.Single(recorder.Looped);
    }

    [Fact]
    public void Signals_ForACrossFadeTarget_AreRaisedAtItsPromotionOnly()
    {
        var skeleton = CreateSkeleton();
        var source = CreateClipWithDuration(skeleton, "Source", 10f);
        var target = CreateClip(skeleton, "Target", Vector3.Zero, Vector3.One);
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);

        controller.Play(source, loop: true);
        controller.CrossFade(target, 2f, loop: false);
        controller.Update(1.2f);

        Assert.True(controller.IsCrossFading);
        Assert.Empty(recorder.Finished);
        Assert.Empty(recorder.Looped);

        controller.Update(1f);

        Assert.False(controller.IsCrossFading);
        Assert.Same(target, controller.CurrentState!.Clip);
        Assert.Equal(new[] { target }, recorder.Finished);

        controller.Update(1f);
        Assert.Single(recorder.Finished);
    }

    [Fact]
    public void AnimationLooped_ForALoopingCrossFadeTarget_IsNotRaisedBeforeItsPromotion()
    {
        var skeleton = CreateSkeleton();
        var source = CreateClipWithDuration(skeleton, "Source", 10f);
        var target = CreateClip(skeleton, "Target", Vector3.Zero, Vector3.One);
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);

        controller.Play(source, loop: true);
        controller.CrossFade(target, 2f, loop: true);
        controller.Update(1.5f);

        Assert.True(controller.IsCrossFading);
        Assert.Empty(recorder.Looped);
    }

    [Fact]
    public void AnimationFinished_ARaisedHandlerCanPlayAnotherAnimation()
    {
        var skeleton = CreateSkeleton();
        var first = CreateClip(skeleton, "First", Vector3.Zero, Vector3.One);
        var next = CreateClip(skeleton, "Next", Vector3.Zero, Vector3.One);
        var controller = new AnimationController(skeleton);

        controller.AnimationFinished += _ => controller.Play(next, loop: true);
        controller.Play(first, loop: false);
        controller.Update(1.2f);

        Assert.Same(next, controller.CurrentState!.Clip);
        Assert.True(controller.IsPlaying);
        Assert.Equal(0f, controller.CurrentTimeSeconds);
    }

    [Fact]
    public void AnimationFinished_ARaisedHandlerCanPlayAnotherAnimation_WhileACrossFadeRuns()
    {
        var skeleton = CreateSkeleton();
        var first = CreateClip(skeleton, "First", Vector3.Zero, Vector3.One);
        var fadeTarget = CreateClipWithDuration(skeleton, "FadeTarget", 10f);
        var next = CreateClip(skeleton, "Next", Vector3.Zero, Vector3.One);
        var controller = new AnimationController(skeleton);

        controller.AnimationFinished += _ => controller.Play(next, loop: true);
        controller.Play(first, loop: false);
        controller.CrossFade(fadeTarget, 2f, loop: true);
        controller.Update(1.2f);

        Assert.False(controller.IsCrossFading);
        Assert.Same(next, controller.CurrentState!.Clip);
        Assert.True(controller.IsPlaying);
    }

    [Fact]
    public void AnimationFinished_ARaisedHandlerCanCrossFade_AtThePromotionOfAFinishedTarget()
    {
        var skeleton = CreateSkeleton();
        var source = CreateClipWithDuration(skeleton, "Source", 10f);
        var target = CreateClip(skeleton, "Target", Vector3.Zero, Vector3.One);
        var next = CreateClipWithDuration(skeleton, "Next", 10f);
        var controller = new AnimationController(skeleton);

        controller.AnimationFinished += _ => controller.CrossFade(next, 1f, loop: true);
        controller.Play(source, loop: true);
        controller.CrossFade(target, 1f, loop: false);
        controller.Update(1.2f);

        Assert.True(controller.IsCrossFading);
        Assert.Same(target, controller.CurrentState!.Clip);
        Assert.Same(next, controller.TargetState!.Clip);
    }

    [Fact]
    public void Update_AnEventHandlerThatStops_LeavesNoStateAndRaisesNoSignal_ForALoopingClip()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Events", Vector3.Zero, Vector3.One, CreateEventTrack(0.25f));
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);
        controller.AnimationEventTriggered += _ => controller.Stop();

        controller.Play(clip, loop: true);
        var exception = Record.Exception(() => controller.Update(0.3f));

        Assert.Null(exception);
        Assert.Null(controller.CurrentState);
        Assert.Empty(recorder.Finished);
        Assert.Empty(recorder.Looped);
    }

    [Fact]
    public void Update_AnEventHandlerThatPlays_OnTheFrameThatCompletesACrossFade_KeepsItsAnimation()
    {
        var skeleton = CreateSkeleton();
        var source = CreateClip(skeleton, "Source", Vector3.Zero, Vector3.One, CreateEventTrack(0.25f));
        var fadeTarget = CreateClipWithDuration(skeleton, "FadeTarget", 10f);
        var next = CreateClipWithDuration(skeleton, "Next", 10f);
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);
        controller.AnimationEventTriggered += _ => controller.Play(next, loop: true);

        controller.Play(source, loop: true);
        controller.CrossFade(fadeTarget, 0.3f, loop: true);
        var exception = Record.Exception(() => controller.Update(0.3f));

        Assert.Null(exception);
        Assert.False(controller.IsCrossFading);
        Assert.Same(next, controller.CurrentState!.Clip);
        Assert.True(controller.IsPlaying);
        Assert.Empty(recorder.Finished);
        Assert.Empty(recorder.Looped);
    }

    [Fact]
    public void AnimationLooped_IsNotRaisedForAClipStartedByTheEventHandlerOfAnotherLoopingClip()
    {
        var skeleton = CreateSkeleton();
        var first = CreateClip(skeleton, "First", Vector3.Zero, Vector3.One, CreateEventTrack(0.25f));
        var next = CreateClipWithDuration(skeleton, "Next", 1f);
        var controller = new AnimationController(skeleton);
        var recorder = new SignalRecorder(controller);
        controller.AnimationEventTriggered += _ => controller.Play(next, loop: true);

        controller.Play(first, loop: true);
        controller.Seek(2.2f);
        controller.Update(0.1f);

        Assert.Same(next, controller.CurrentState!.Clip);
        Assert.Equal(0f, controller.CurrentTimeSeconds);
        Assert.Empty(recorder.Looped);
        Assert.Empty(recorder.Finished);
    }

    [Fact]
    public void Signals_DoNotAllocateWhileUpdating()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "A", Vector3.Zero, Vector3.One);
        var controller = new AnimationController(skeleton);
        var counter = new SignalCounter(controller);

        controller.Play(clip, loop: true);
        for (var warmUp = 0; warmUp < 20; warmUp++)
        {
            controller.Update(0.3f);
        }

        var allocatedBefore = AllocationWindow.Start();
        for (var step = 0; step < 100; step++)
        {
            controller.Update(0.3f);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

        Assert.True(counter.Looped >= 30);
        Assert.Equal(0, allocated);
    }

    private sealed class SignalRecorder
    {
        public SignalRecorder(AnimationController controller)
        {
            controller.AnimationFinished += Finished.Add;
            controller.AnimationLooped += Looped.Add;
        }

        public List<AnimationClip> Finished { get; } = new();

        public List<AnimationClip> Looped { get; } = new();
    }

    private sealed class SignalCounter
    {
        public SignalCounter(AnimationController controller)
        {
            controller.AnimationFinished += OnFinished;
            controller.AnimationLooped += OnLooped;
        }

        public int Finished { get; private set; }

        public int Looped { get; private set; }

        private void OnFinished(AnimationClip clip)
        {
            Finished++;
        }

        private void OnLooped(AnimationClip clip)
        {
            Looped++;
        }
    }

    private static AnimationEventTrack CreateEventTrack(float timeSeconds)
    {
        return new AnimationEventTrack(new[] { new AnimationEventKeyframe(timeSeconds, "Event") });
    }

    private static AnimationClip CreateClipWithDuration(SkeletonDefinition skeleton, string name, float durationSeconds)
    {
        return new AnimationClip(
            name,
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                            new AnimationKeyframe<Vector3>(1f, Vector3.One),
                        }),
                    null,
                    null),
            },
            durationSeconds);
    }

    private static SkeletonDefinition CreateThreeJointSkeleton()
    {
        return new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity),
                new SkeletonJointDefinition(
                    "Middle",
                    0,
                    new BoneTransform(new Vector3(0f, 1f, 0f), Quaternion.Identity, Vector3.One),
                    Matrix.Identity),
                new SkeletonJointDefinition(
                    "Tip",
                    1,
                    new BoneTransform(new Vector3(0f, 1f, 0f), Quaternion.Identity, Vector3.One),
                    Matrix.Identity),
            });
    }

    private static AnimationClip CreateThreeJointLinearClip(SkeletonDefinition skeleton, string name, float velocityPerSecond, float durationSeconds)
    {
        var tracks = new JointAnimationTrack[skeleton.Count];
        for (var jointIndex = 0; jointIndex < skeleton.Count; jointIndex++)
        {
            tracks[jointIndex] = new JointAnimationTrack(
                jointIndex,
                new Vector3AnimationTrack(
                    new[]
                    {
                        new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                        new AnimationKeyframe<Vector3>(durationSeconds, new Vector3(velocityPerSecond * durationSeconds, 0f, 0f)),
                    }),
                null,
                null);
        }

        return new AnimationClip(name, skeleton, tracks, durationSeconds);
    }

    private static AnimationClip CreateThreeJointStationaryClip(SkeletonDefinition skeleton, string name, Vector3 translation)
    {
        var tracks = new JointAnimationTrack[skeleton.Count];
        for (var jointIndex = 0; jointIndex < skeleton.Count; jointIndex++)
        {
            tracks[jointIndex] = new JointAnimationTrack(
                jointIndex,
                new Vector3AnimationTrack(
                    new[]
                    {
                        new AnimationKeyframe<Vector3>(0f, translation),
                        new AnimationKeyframe<Vector3>(1f, translation),
                    }),
                null,
                null);
        }

        return new AnimationClip(name, skeleton, tracks, 1f);
    }

    private static AnimationClip CreateRotationClip(SkeletonDefinition skeleton, string name, Quaternion rotation)
    {
        return new AnimationClip(
            name,
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    null,
                    new QuaternionAnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Quaternion>(0f, rotation),
                            new AnimationKeyframe<Quaternion>(1f, rotation),
                        }),
                    null),
            },
            1f);
    }

    private static SkeletonDefinition CreateSkeleton()
    {
        return new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity),
            });
    }

    private static AnimationClip CreateClip(
        SkeletonDefinition skeleton,
        string name,
        Vector3 start,
        Vector3 end,
        AnimationEventTrack? eventTrack = null)
    {
        return new AnimationClip(
            name,
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, start),
                            new AnimationKeyframe<Vector3>(1f, end),
                        }),
                    null,
                    null),
            },
                    1f,
                    eventTrack);
    }

    private static SkeletonDefinition CreateTwoJointSkeleton()
    {
        return new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity),
                new SkeletonJointDefinition(
                    "Upper",
                    0,
                    new BoneTransform(new Vector3(0f, 1f, 0f), Quaternion.Identity, Vector3.One),
                    Matrix.Identity),
            });
    }

    private static AnimationClip CreateTwoJointClip(SkeletonDefinition skeleton, string name, Vector3 rootTranslation, Vector3 upperTranslation)
    {
        return new AnimationClip(
            name,
            skeleton,
            new[]
            {
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, rootTranslation),
                            new AnimationKeyframe<Vector3>(1f, rootTranslation),
                        }),
                    null,
                    null),
                new JointAnimationTrack(
                    1,
                    new Vector3AnimationTrack(
                        new[]
                        {
                            new AnimationKeyframe<Vector3>(0f, upperTranslation),
                            new AnimationKeyframe<Vector3>(1f, upperTranslation),
                        }),
                    null,
                    null),
            },
            1f);
    }
}