using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The character faces forward when a graph starts to play, whatever the time of its clip nodes (ADR-0495, ADR-0579). The reference
/// is the same clip behind a node written by a game, whose move is measured on the output pose.
/// </summary>
public class AnimationGraphFacingTests
{
    private const float Step = 1f / 60f;
    private const int Updates = 24;

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    public void PlayGraph_WithAClipNodeAtAnyTime_FacesForwardFromThere(float startSeconds)
    {
        var turn = CreateTurningClip(out var skeleton);
        var node = new AnimationClipNode(turn) { TimeSeconds = startSeconds };
        var controller = CreateController(skeleton);

        controller.PlayGraph(node);

        AssertClose(Reference(turn, startSeconds), Walk(controller, Updates));
    }

    [Fact]
    public void PlayGraph_Again_FacesForwardFromTheTimeTheNodeHasReached()
    {
        var turn = CreateTurningClip(out var skeleton);
        var node = new AnimationClipNode(turn);
        var controller = CreateController(skeleton);
        controller.PlayGraph(node);
        Walk(controller, 30);

        controller.PlayGraph(node);

        AssertClose(Reference(turn, 30 * Step), Walk(controller, Updates));
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(1f, 0.5f)]
    public void PlayGraph_OfABlendOfInputsAtDifferentTimes_GivesEachInputItsOwnFacing(float weight, float startSeconds)
    {
        var turn = CreateTurningClip(out var skeleton);
        var blend = new LinearBlendAnimationNode(
            new AnimationClipNode(turn),
            new AnimationClipNode(turn) { TimeSeconds = 0.5f },
            weight);
        var controller = CreateController(skeleton);

        controller.PlayGraph(blend);

        AssertClose(Reference(turn, startSeconds), Walk(controller, Updates));
    }

    [Fact]
    public void AClipNodeSharedWithASecondController_KeepsTheFacingOfTheFirst()
    {
        var turn = CreateTurningClip(out var skeleton);
        var node = new AnimationClipNode(turn);
        var first = CreateController(skeleton);
        first.PlayGraph(node);
        var position = Walk(first, 12);
        var orientation = _orientation;

        node.TimeSeconds = 0.75f;
        CreateController(skeleton).PlayGraph(node);
        node.TimeSeconds = 12 * Step;

        AssertClose(Reference(turn, 0f), Walk(first, 12, position, orientation));
    }

    [Fact]
    public void AClipNodeAddedToAPlayingGraph_FacesForwardFromTheTimeItJoins()
    {
        var turn = CreateTurningClip(out var skeleton);
        var inputs = new IAnimationGraphNode[] { new AnimationClipNode(turn), new AnimationClipNode(turn) };
        var blend = new LinearBlendAnimationNode(inputs, 1f);
        var controller = CreateController(skeleton);
        controller.PlayGraph(blend);
        Walk(controller, 6);

        inputs[1] = new AnimationClipNode(turn) { TimeSeconds = 0.25f };

        AssertClose(Reference(turn, 0.25f), Walk(controller, Updates));
    }

    [Fact]
    public void ATimeSetOnAClipNodeWhilePlaying_DoesNotChangeItsFacing()
    {
        var turn = CreateTurningClip(out var skeleton);
        var node = new AnimationClipNode(turn);
        var controller = CreateController(skeleton);
        controller.PlayGraph(node);
        Walk(controller, 6);

        node.TimeSeconds = 0.5f;

        // Forward is still the root rotation at time 0: the root is now an eighth of a turn away from it.
        AssertClose(SeenFromAnEighthTurn(), Walk(controller, Updates));
    }

    [Fact]
    public void Seek_OfAClip_DoesNotChangeItsFacing()
    {
        var turn = CreateTurningClip(out var skeleton);
        var controller = CreateController(skeleton);
        controller.Play(turn);

        controller.Seek(0.5f);

        AssertClose(SeenFromAnEighthTurn(), Walk(controller, Updates));
    }

    private Quaternion _orientation = Quaternion.Identity;

    private Vector3 Walk(AnimationController controller, int updates)
    {
        return Walk(controller, updates, Vector3.Zero, Quaternion.Identity);
    }

    private Vector3 Walk(AnimationController controller, int updates, Vector3 position, Quaternion orientation)
    {
        for (var index = 0; index < updates; index++)
        {
            controller.Update(Step);
            var delta = controller.ConsumeRootMotionDelta();
            position += Vector3.Transform(delta.Translation, orientation);
            orientation = Quaternion.Normalize(orientation * delta.Rotation);
        }

        _orientation = orientation;
        return position;
    }

    // The move of the clip over the updates of a test, for a character an eighth of a turn behind its root.
    private static Vector3 SeenFromAnEighthTurn()
    {
        return Vector3.Transform(
            new Vector3(0f, 0f, 2f * Updates * Step),
            Quaternion.CreateFromAxisAngle(Vector3.Up, -MathHelper.PiOver4));
    }

    private Vector3 Reference(AnimationClip clip, float startSeconds)
    {
        var node = new PoseOnlyNode(new AnimationClipNode(clip) { TimeSeconds = startSeconds });
        var controller = CreateController(clip.Skeleton);
        controller.PlayGraph(node);
        return Walk(controller, Updates);
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) <= 0.001f, $"Expected {expected}, got {actual}");
    }

    private static AnimationController CreateController(SkeletonDefinition skeleton)
    {
        return new AnimationController(skeleton) { RootMotionMode = RootMotionMode.Apply };
    }

    // One second: the root goes 2 units along +Z and turns a quarter turn.
    private static AnimationClip CreateTurningClip(out SkeletonDefinition skeleton)
    {
        skeleton = new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity) });
        var translation = new Vector3AnimationTrack(
            new[] { new AnimationKeyframe<Vector3>(0f, Vector3.Zero), new AnimationKeyframe<Vector3>(1f, new Vector3(0f, 0f, 2f)) });
        var rotation = new QuaternionAnimationTrack(
            new[]
            {
                new AnimationKeyframe<Quaternion>(0f, Quaternion.Identity),
                new AnimationKeyframe<Quaternion>(1f, Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2)),
            });
        return new AnimationClip("Turn", skeleton, new[] { new JointAnimationTrack(0, translation, rotation, null) }, 1f);
    }

    private sealed class PoseOnlyNode : IAnimationGraphRuntimeNode
    {
        private readonly AnimationClipNode _inner;

        public PoseOnlyNode(AnimationClipNode inner)
        {
            _inner = inner;
        }

        public SkeletonDefinition Skeleton => _inner.Skeleton;

        public void Advance(float elapsedSeconds)
        {
            _inner.Advance(elapsedSeconds);
        }

        public void Evaluate(SkeletonPoseLocal outputPose)
        {
            _inner.Evaluate(outputPose);
        }
    }
}
