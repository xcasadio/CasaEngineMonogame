using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

public class AnimationGraphNodeTests
{
    [Fact]
    public void AnimationClipNode_Evaluate_SamplesClipIntoOutputPose()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(10f, 0f, 0f));
        var node = new AnimationClipNode(clip)
        {
            TimeSeconds = 0.5f,
        };
        var outputPose = skeleton.CreateLocalBindPose();

        node.Evaluate(outputPose);

        Assert.Equal(new Vector3(5f, 0f, 0f), outputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void AnimationClipNode_Advance_WrapsOnTheLoopPeriodNotTheDuration()
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Move", Vector3.Zero, new Vector3(10f, 0f, 0f)).WithLoopPeriod(1.25f);
        var node = new AnimationClipNode(clip, loop: true);

        node.Advance(1.125f);
        Assert.Equal(1.125f, node.TimeSeconds, 4); // past the last key, still inside the cycle

        var outputPose = skeleton.CreateLocalBindPose();
        node.Evaluate(outputPose);
        Assert.Equal(5f, outputPose.GetTransform(0).Translation.X, 3); // walking back to the first key

        node.Advance(0.25f);
        Assert.Equal(0.125f, node.TimeSeconds, 4);
    }

    [Fact]
    public void LinearBlendAnimationNode_Evaluate_BlendsChildren()
    {
        var skeleton = CreateSkeleton();
        var idleClip = CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero);
        var runClip = CreateClip(skeleton, "Run", Vector3.Zero, new Vector3(8f, 0f, 0f));
        var idleNode = new AnimationClipNode(idleClip, loop: false)
        {
            TimeSeconds = 1f,
        };
        var runNode = new AnimationClipNode(runClip, loop: false)
        {
            TimeSeconds = 1f,
        };
        var blendNode = new LinearBlendAnimationNode(idleNode, runNode, 0.25f);
        var outputPose = skeleton.CreateLocalBindPose();

        blendNode.Evaluate(outputPose);

        Assert.Equal(new Vector3(2f, 0f, 0f), outputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void LinearBlendAnimationNode_Evaluate_MultiInputInterpolatesAdjacentEntries()
    {
        var skeleton = CreateSkeleton();
        var idleNode = new AnimationClipNode(CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero), loop: false)
        {
            TimeSeconds = 1f,
        };
        var walkNode = new AnimationClipNode(CreateClip(skeleton, "Walk", Vector3.Zero, new Vector3(4f, 0f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var runNode = new AnimationClipNode(CreateClip(skeleton, "Run", Vector3.Zero, new Vector3(10f, 0f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var blendNode = new LinearBlendAnimationNode(new IAnimationGraphNode[] { idleNode, walkNode, runNode }, 1.5f);
        var outputPose = skeleton.CreateLocalBindPose();

        blendNode.Evaluate(outputPose);

        Assert.Equal(new Vector3(7f, 0f, 0f), outputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void LinearBlendAnimationNode_Evaluate_MultiInputClampsOutsideBounds()
    {
        var skeleton = CreateSkeleton();
        var idleNode = new AnimationClipNode(CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero), loop: false)
        {
            TimeSeconds = 1f,
        };
        var walkNode = new AnimationClipNode(CreateClip(skeleton, "Walk", Vector3.Zero, new Vector3(4f, 0f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var runNode = new AnimationClipNode(CreateClip(skeleton, "Run", Vector3.Zero, new Vector3(10f, 0f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var blendNode = new LinearBlendAnimationNode(new IAnimationGraphNode[] { idleNode, walkNode, runNode }, 4f);
        var outputPose = skeleton.CreateLocalBindPose();

        blendNode.Evaluate(outputPose);

        Assert.Equal(new Vector3(10f, 0f, 0f), outputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void BlendSpace1DNode_Evaluate_InterpolatesNonUniformSamples()
    {
        var skeleton = CreateSkeleton();
        var idleNode = new AnimationClipNode(CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero), loop: false)
        {
            TimeSeconds = 1f,
        };
        var walkNode = new AnimationClipNode(CreateClip(skeleton, "Walk", Vector3.Zero, new Vector3(4f, 0f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var runNode = new AnimationClipNode(CreateClip(skeleton, "Run", Vector3.Zero, new Vector3(10f, 0f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var blendSpace = new BlendSpace1DNode(
            new[]
            {
                new BlendSpace1DSample(0f, idleNode),
                new BlendSpace1DSample(2f, walkNode),
                new BlendSpace1DSample(6f, runNode),
            },
            parameter: 4f);
        var outputPose = skeleton.CreateLocalBindPose();

        blendSpace.Evaluate(outputPose);

        Assert.Equal(new Vector3(7f, 0f, 0f), outputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void BlendSpace1DNode_Evaluate_ClampsOutsideBounds()
    {
        var skeleton = CreateSkeleton();
        var idleNode = new AnimationClipNode(CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero), loop: false)
        {
            TimeSeconds = 1f,
        };
        var runNode = new AnimationClipNode(CreateClip(skeleton, "Run", Vector3.Zero, new Vector3(8f, 0f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var blendSpace = new BlendSpace1DNode(
            new[]
            {
                new BlendSpace1DSample(0f, idleNode),
                new BlendSpace1DSample(1f, runNode),
            },
            parameter: 2f);
        var outputPose = skeleton.CreateLocalBindPose();

        blendSpace.Evaluate(outputPose);

        Assert.Equal(new Vector3(8f, 0f, 0f), outputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void BlendSpace2DNode_Evaluate_BlendsInsideTriangle()
    {
        var skeleton = CreateSkeleton();
        var idleNode = new AnimationClipNode(CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero), loop: false)
        {
            TimeSeconds = 1f,
        };
        var strafeNode = new AnimationClipNode(CreateClip(skeleton, "Strafe", Vector3.Zero, new Vector3(10f, 0f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var forwardNode = new AnimationClipNode(CreateClip(skeleton, "Forward", Vector3.Zero, new Vector3(0f, 10f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var blendSpace = new BlendSpace2DNode(
            new[]
            {
                new BlendSpace2DSample(new Vector2(0f, 0f), idleNode),
                new BlendSpace2DSample(new Vector2(1f, 0f), strafeNode),
                new BlendSpace2DSample(new Vector2(0f, 1f), forwardNode),
            },
            new Vector2(0.25f, 0.25f));
        var outputPose = skeleton.CreateLocalBindPose();

        blendSpace.Evaluate(outputPose);

        Assert.Equal(new Vector3(2.5f, 2.5f, 0f), outputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void BlendSpace2DNode_Evaluate_ClampsToClosestSegmentOutsideHull()
    {
        var skeleton = CreateSkeleton();
        var leftNode = new AnimationClipNode(CreateClip(skeleton, "Left", Vector3.Zero, Vector3.Zero), loop: false)
        {
            TimeSeconds = 1f,
        };
        var rightNode = new AnimationClipNode(CreateClip(skeleton, "Right", Vector3.Zero, new Vector3(10f, 0f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var upNode = new AnimationClipNode(CreateClip(skeleton, "Up", Vector3.Zero, new Vector3(0f, 10f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var blendSpace = new BlendSpace2DNode(
            new[]
            {
                new BlendSpace2DSample(new Vector2(0f, 0f), leftNode),
                new BlendSpace2DSample(new Vector2(1f, 0f), rightNode),
                new BlendSpace2DSample(new Vector2(0f, 1f), upNode),
            },
            new Vector2(0.5f, -0.5f));
        var outputPose = skeleton.CreateLocalBindPose();

        blendSpace.Evaluate(outputPose);

        Assert.Equal(new Vector3(5f, 0f, 0f), outputPose.GetTransform(0).Translation);
    }

    [Fact]
    public void BlendSpace2DNode_Evaluate_UsesDirectionalCenterSampleInsideQuad()
    {
        var skeleton = CreateSkeleton();
        var idleNode = new AnimationClipNode(CreateClip(skeleton, "Idle", Vector3.Zero, Vector3.Zero), loop: false)
        {
            TimeSeconds = 1f,
        };
        var leftNode = new AnimationClipNode(CreateClip(skeleton, "Left", Vector3.Zero, new Vector3(-10f, 0f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var rightNode = new AnimationClipNode(CreateClip(skeleton, "Right", Vector3.Zero, new Vector3(10f, 0f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var forwardNode = new AnimationClipNode(CreateClip(skeleton, "Forward", Vector3.Zero, new Vector3(0f, 10f, 0f)), loop: false)
        {
            TimeSeconds = 1f,
        };
        var blendSpace = new BlendSpace2DNode(
            new[]
            {
                new BlendSpace2DSample(new Vector2(0f, 0f), idleNode),
                new BlendSpace2DSample(new Vector2(-1f, 0f), leftNode),
                new BlendSpace2DSample(new Vector2(0f, 1f), forwardNode),
                new BlendSpace2DSample(new Vector2(1f, 0f), rightNode),
            },
            new Vector2(0.25f, 0.25f));
        var outputPose = skeleton.CreateLocalBindPose();

        blendSpace.Evaluate(outputPose);

        Assert.Equal(new Vector3(2.5f, 2.5f, 0f), outputPose.GetTransform(0).Translation);
    }

    public static TheoryData<string> RootMotionGraphs() => new() { "clip", "linear", "weighted", "blend1d", "blend2d", "triangle" };

    [Theory]
    [MemberData(nameof(RootMotionGraphs))]
    public void Graph_KeepsTheRootMotionGoingAcrossTheLoop(string kind)
    {
        var skeleton = CreateSkeleton();
        var clip = CreateClip(skeleton, "Walk", Vector3.Zero, new Vector3(2f, 0f, 0f));
        var controller = new AnimationController(skeleton);
        controller.PlayGraph(CreateRootMotionGraph(kind, clip));
        var total = 0f;

        for (var index = 0; index < 90; index++)
        {
            controller.Update(1f / 30f);
            total += controller.ConsumeRootMotionDelta().Translation.X;
        }

        Assert.Equal(6f, total, 3);
    }

    [Fact]
    public void Graph_MixesTheStrideOfItsClipsByTheNodeWeight()
    {
        var skeleton = CreateSkeleton();
        var walk = new AnimationClipNode(CreateClip(skeleton, "Walk", Vector3.Zero, new Vector3(2f, 0f, 0f)));
        var run = new AnimationClipNode(CreateClip(skeleton, "Run", Vector3.Zero, new Vector3(6f, 0f, 0f)));
        var controller = new AnimationController(skeleton);
        controller.PlayGraph(new LinearBlendAnimationNode(walk, run, 0.25f));

        controller.Update(2.5f);

        Assert.Equal(7.5f, controller.ConsumeRootMotionDelta().Translation.X, 3);
    }

    [Fact]
    public void Graph_DoesNotReadATimeSetOnANodeAsAMove()
    {
        var skeleton = CreateSkeleton();
        var node = new AnimationClipNode(CreateClip(skeleton, "Walk", Vector3.Zero, new Vector3(2f, 0f, 0f)));
        var controller = new AnimationController(skeleton);
        controller.PlayGraph(node);

        node.TimeSeconds = 0.75f;
        controller.Update(0.125f);

        Assert.Equal(0.25f, controller.ConsumeRootMotionDelta().Translation.X, 3);
    }

    private static IAnimationGraphNode CreateRootMotionGraph(string kind, AnimationClip clip)
    {
        AnimationClipNode Node() => new(clip);
        return kind switch
        {
            "clip" => Node(),
            "linear" => new LinearBlendAnimationNode(new IAnimationGraphNode[] { Node(), Node(), Node() }, 1.5f),
            "weighted" => new WeightedBlendAnimationNode(new IAnimationGraphNode[] { Node(), Node() }, new[] { 1f, 3f }),
            "blend1d" => new BlendSpace1DNode(new[] { new BlendSpace1DSample(0f, Node()), new BlendSpace1DSample(1f, Node()) }, 0.5f),
            "blend2d" => new BlendSpace2DNode(
                new[] { new BlendSpace2DSample(Vector2.Zero, Node()), new BlendSpace2DSample(Vector2.UnitX, Node()) },
                new Vector2(0.5f, 0f)),
            _ => new BlendSpace2DNode(
                new[]
                {
                    new BlendSpace2DSample(Vector2.Zero, Node()),
                    new BlendSpace2DSample(Vector2.UnitX, Node()),
                    new BlendSpace2DSample(Vector2.UnitY, Node()),
                },
                new Vector2(0.25f, 0.25f)),
        };
    }

    private static SkeletonDefinition CreateSkeleton()
    {
        return new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity),
            });
    }

    private static AnimationClip CreateClip(SkeletonDefinition skeleton, string name, Vector3 start, Vector3 end)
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
            1f);
    }
}