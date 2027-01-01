using CasaEngine.Framework.Animations;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// An event at 0 s of a skeletal clip fires when the clip starts playing and once at each turn; backward, each time the playback
/// reaches the start (ADR-0617). The clips last 1 s.
/// </summary>
public class AnimationStartEventTests
{
    [Fact]
    public void Play_RaisesNothing_TheFirstUpdateThatMovesDoes()
    {
        var (controller, raised) = Create((0f, "Start"));

        controller.Play(Clip((0f, "Start")), loop: false);
        controller.Update(0f);
        Assert.Empty(raised);
        controller.Update(0.1f);
        controller.Update(0.1f);

        Assert.Equal(new[] { "Start" }, raised);
    }

    [Fact]
    public void APausedClip_RaisesItWhenItResumes_AndNotAgainAfterALaterPause()
    {
        var (controller, raised) = Create((0f, "Start"));
        controller.Pause();
        controller.Update(0.1f);
        Assert.Empty(raised);

        controller.Resume();
        controller.Update(0.1f);
        controller.Pause();
        controller.Update(0.1f);
        controller.Resume();
        controller.Update(0.1f);

        Assert.Equal(new[] { "Start" }, raised);
    }

    [Fact]
    public void ASeek_RaisesNothing_EvenBackToTheStart()
    {
        var (controller, raised) = Create((0f, "Start"));

        controller.Seek(0f);
        controller.Update(0.1f);

        Assert.Empty(raised);
    }

    [Fact]
    public void ALoopingClip_RaisesTheEventOfTheEndAndThatOfTheStart_OnceEachPerTurn()
    {
        var (controller, raised) = Create((0f, "Start"), (1f, "End"));

        controller.Update(0.5f);
        controller.Update(2f);

        Assert.Equal(new[] { "Start", "End", "Start", "End", "Start" }, raised);
    }

    [Fact]
    public void AStepThatLandsOnTheEndOfATurn_RaisesBothAtOnce_AndTheNextStepNothing()
    {
        var (controller, raised) = Create((0f, "Start"), (1f, "End"));

        controller.Update(1f);
        controller.Update(0.25f);

        Assert.Equal(new[] { "Start", "End", "Start" }, raised);
    }

    [Fact]
    public void Backward_TheEventOfTheStartFiresEachTimeTheStartIsReached_NotWhenThePlaybackStarts()
    {
        var (controller, raised) = Create((0f, "Start"), (1f, "End"));
        controller.PlaybackSpeed = -1f;

        controller.Update(0.5f);
        Assert.Empty(raised);
        controller.Update(0.5f);
        // Backward, the start is reached first, then the end of the turn before it: the same instant.
        Assert.Equal(new[] { "Start", "End" }, raised);
        controller.Update(1f);

        Assert.Equal(new[] { "Start", "End", "Start", "End" }, raised);
    }

    [Fact]
    public void Backward_AClipWithoutLoop_RaisesItWhenItReachesTheStart()
    {
        var (controller, raised) = Create((0f, "Start"));
        controller.Play(Clip((0f, "Start")), loop: false, speed: -1f);
        controller.Seek(0.5f);

        controller.Update(0.6f);
        controller.Update(0.6f);

        Assert.Equal(new[] { "Start" }, raised);
    }

    [Fact]
    public void ALayer_RaisesItsStartEvent_ButNotLaterWhenItStartedMuted()
    {
        var (controller, raised) = Create();
        controller.SetLayerAnimation(0, Clip((0f, "Layer")));
        controller.SetLayerAnimation(1, Clip((0f, "Muted")), weight: 0f);

        controller.Update(0.1f);
        controller.SetLayerWeight(1, 1f);
        controller.Update(0.1f);

        Assert.Equal(new[] { "Layer" }, raised);
    }

    [Fact]
    public void ACrossFadeTarget_DoesNotRaiseItAtItsStart_ButAtItsNextTurn()
    {
        var (controller, raised) = Create((0f, "Source"));
        controller.CrossFade(Clip((0f, "Target")), 0.2f);

        controller.Update(0.1f);
        controller.Update(0.2f);
        controller.Update(0.1f);
        Assert.Equal(new[] { "Source" }, raised);
        controller.Update(0.7f);

        Assert.Equal(new[] { "Source", "Target" }, raised);
    }

    private static (AnimationController Controller, List<string> Raised) Create(params (float, string)[] events)
    {
        var controller = new AnimationController(Skeleton);
        var raised = new List<string>();
        controller.AnimationEventTriggered += keyframe => raised.Add(keyframe.EventName);
        controller.Play(Clip(events));
        return (controller, raised);
    }

    private static readonly SkeletonDefinition Skeleton = new(
        new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Microsoft.Xna.Framework.Matrix.Identity) });

    private static AnimationClip Clip(params (float TimeSeconds, string Name)[] events)
        => new(
            "Clip",
            Skeleton,
            Array.Empty<JointAnimationTrack>(),
            1f,
            new AnimationEventTrack(events.Select(item => new AnimationEventKeyframe(item.TimeSeconds, item.Name)).ToArray()));
}
