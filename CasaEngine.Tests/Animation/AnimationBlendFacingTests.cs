using CasaEngine.Framework.Animations;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// The facing of a character moved by its animation across blends (ADR-0618): the sway of a looping walk follows the weight of the
/// blend, as the pose does, and a clip that really turns keeps what it turned.
/// </summary>
public class AnimationBlendFacingTests
{
    private const float Ramp = 0.2f;
    private const float Tolerance = 0.1f; // degrees

    public static TheoryData<float, float, int> Rhythms()
    {
        var data = new TheoryData<float, float, int>();
        foreach (var (hold, rest) in new[] { (0.1f, 0.5f), (0.35f, 0.25f), (0.6f, 1f), (0.8f, 0.8f) })
        {
            foreach (var rate in new[] { 30, 60, 120 })
            {
                data.Add(hold, rest, rate);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Rhythms))]
    public void AGraph_KeepsTheFacing_AfterEightReturnsToRest(float hold, float rest, int rate)
    {
        var skeleton = CreateSkeleton();
        var blend = new LinearBlendAnimationNode(new AnimationClipNode(CreateIdle(skeleton)), new AnimationClipNode(CreateWalk(skeleton)), 0f);
        var walker = new Walker(skeleton, rate);
        walker.Controller.PlayGraph(blend);

        for (var turn = 0; turn < 8; turn++)
        {
            var ramp = Updates(Ramp, rate);
            for (var update = 1; update <= ramp; update++)
            {
                blend.Weight = (float)update / ramp;
                walker.Update();
            }

            walker.Run(Updates(hold, rate));
            for (var update = 1; update <= ramp; update++)
            {
                blend.Weight = 1f - (float)update / ramp;
                walker.Update();
            }

            walker.Run(Updates(rest, rate));
        }

        AssertFacingForward(walker);

        blend.Weight = 1f;
        walker.Run(1);
        var start = walker.Position;
        walker.Run(rate);
        AssertForward(walker.Position - start);
    }

    [Theory]
    [MemberData(nameof(Rhythms))]
    public void AFade_KeepsTheFacing_AfterEightReturnsToRest(float hold, float rest, int rate)
    {
        var skeleton = CreateSkeleton();
        var idle = CreateIdle(skeleton);
        var walk = CreateWalk(skeleton);
        var walker = new Walker(skeleton, rate);
        walker.Controller.Play(idle);

        for (var turn = 0; turn < 8; turn++)
        {
            walker.Controller.CrossFade(walk, Ramp);
            walker.Run(Updates(Ramp, rate) + 1 + Updates(hold, rate));
            walker.Controller.CrossFade(idle, Ramp);
            walker.Run(Updates(Ramp, rate) + 1 + Updates(rest, rate));
        }

        AssertFacingForward(walker);

        walker.Controller.Play(walk);
        var start = walker.Position;
        walker.Run(rate);
        AssertForward(walker.Position - start);
    }

    [Fact]
    public void AWalkPlayedAlone_SwaysAsItsRootDoes()
    {
        var skeleton = CreateSkeleton();
        var walker = new Walker(skeleton, 60);
        walker.Controller.Play(CreateWalk(skeleton));

        walker.Run(15);

        // A quarter of the turn: the top of the sway, 5 degrees.
        Assert.InRange(walker.YawDegrees, 5f - Tolerance, 5f + Tolerance);
    }

    // A game may stop a loop to let the cycle finish, or make a clip loop again: the clip played alone turns as its root does.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void ChangingLoopWhileAClipPlaysAlone_DoesNotTurnTheCharacter(bool loopFirst, bool graph)
    {
        var skeleton = CreateSkeleton();
        var walk = CreateWalk(skeleton);
        var walker = new Walker(skeleton, 60);
        var node = new AnimationClipNode(walk, loopFirst);
        if (graph)
        {
            walker.Controller.PlayGraph(node);
        }
        else
        {
            walker.Controller.Play(walk, loopFirst);
        }

        walker.Run(15);
        if (graph)
        {
            node.Loop = !loopFirst;
        }
        else
        {
            walker.Controller.CurrentState!.Loop = !loopFirst;
        }

        walker.Run(1);
        Assert.InRange(walker.YawDegrees, 4.5f, 5f + Tolerance);

        walker.Run(loopFirst ? 60 : 44);
        Assert.InRange(walker.YawDegrees, -Tolerance, Tolerance);
    }

    [Fact]
    public void ATurnInterruptedByAFade_IsNotUndone()
    {
        var skeleton = CreateSkeleton();
        var walker = new Walker(skeleton, 60);
        walker.Controller.Play(CreateTurn(skeleton, "HalfTurn", MathHelper.Pi), loop: false);
        walker.Run(30);
        walker.Controller.CrossFade(CreateIdle(skeleton), Ramp);

        walker.Run(60);

        Assert.InRange(MathF.Abs(walker.YawDegrees), 90f, 180f);
    }

    [Fact]
    public void ALoopedPirouette_LeftMidway_IsNotUndone()
    {
        var skeleton = CreateSkeleton();
        var walker = new Walker(skeleton, 60);
        walker.Controller.Play(CreateTurn(skeleton, "Pirouette", MathHelper.TwoPi));
        walker.Run(15);
        walker.Controller.CrossFade(CreateIdle(skeleton), Ramp);

        walker.Run(60);

        Assert.InRange(MathF.Abs(walker.YawDegrees), 90f, 180f);
    }

    [Fact]
    public void BlendedSwayingClips_DoNotAllocate()
    {
        var skeleton = CreateSkeleton();
        var blend = new LinearBlendAnimationNode(new AnimationClipNode(CreateIdle(skeleton)), new AnimationClipNode(CreateWalk(skeleton)), 0.5f);
        var controller = new AnimationController(skeleton) { RootMotionMode = RootMotionMode.Apply };
        controller.PlayGraph(blend);
        for (var update = 0; update < 100; update++)
        {
            controller.Update(1f / 60f);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var update = 0; update < 300; update++)
        {
            blend.Weight = update % 2 == 0 ? 0.25f : 0.75f;
            controller.Update(1f / 60f);
            controller.ConsumeRootMotionDelta();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static int Updates(float seconds, int rate) => (int)MathF.Round(seconds * rate);

    private static void AssertFacingForward(Walker walker)
    {
        Assert.InRange(walker.YawDegrees, -Tolerance, Tolerance);
    }

    private static void AssertForward(Vector3 move)
    {
        Assert.True(move.Z > 1.9f, $"Walked {move}");
        Assert.InRange(MathHelper.ToDegrees(MathF.Atan2(move.X, move.Z)), -Tolerance, Tolerance);
    }

    private static SkeletonDefinition CreateSkeleton()
    {
        return new SkeletonDefinition(new[] { new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity) });
    }

    private static AnimationClip CreateClip(SkeletonDefinition skeleton, string name, Vector3 end, Func<float, float> yaw)
    {
        var rotations = new AnimationKeyframe<Quaternion>[17];
        for (var index = 0; index < rotations.Length; index++)
        {
            var time = index / 16f;
            rotations[index] = new AnimationKeyframe<Quaternion>(time, Quaternion.CreateFromAxisAngle(Vector3.Up, yaw(time)));
        }

        var translation = new Vector3AnimationTrack(
            new[] { new AnimationKeyframe<Vector3>(0f, Vector3.Zero), new AnimationKeyframe<Vector3>(1f, end) });
        return new AnimationClip(
            name,
            skeleton,
            new[] { new JointAnimationTrack(0, translation, new QuaternionAnimationTrack(rotations), null) },
            1f,
            null);
    }

    private static AnimationClip CreateIdle(SkeletonDefinition skeleton) => CreateClip(skeleton, "Idle", Vector3.Zero, _ => 0f);

    // Two units a second forward, the root swaying 5 degrees each way in a turn of one second.
    private static AnimationClip CreateWalk(SkeletonDefinition skeleton)
    {
        return CreateClip(
            skeleton, "Walk", new Vector3(0f, 0f, 2f), time => MathHelper.ToRadians(5f) * MathF.Sin(MathHelper.TwoPi * time));
    }

    private static AnimationClip CreateTurn(SkeletonDefinition skeleton, string name, float angle)
    {
        return CreateClip(skeleton, name, Vector3.Zero, time => angle * time);
    }

    // A component that applies the deltas as ADR-0495 says.
    private sealed class Walker
    {
        private readonly float _step;
        private Quaternion _orientation = Quaternion.Identity;

        public Walker(SkeletonDefinition skeleton, int rate)
        {
            Controller = new AnimationController(skeleton) { RootMotionMode = RootMotionMode.Apply };
            _step = 1f / rate;
        }

        public AnimationController Controller { get; }

        public Vector3 Position { get; private set; }

        public float YawDegrees
        {
            get
            {
                var forward = Vector3.Transform(Vector3.UnitZ, _orientation);
                return MathHelper.ToDegrees(MathF.Atan2(forward.X, forward.Z));
            }
        }

        public void Update()
        {
            Controller.Update(_step);
            var delta = Controller.ConsumeRootMotionDelta();
            Position += Vector3.Transform(delta.Translation, _orientation);
            _orientation = Quaternion.Normalize(_orientation * delta.Rotation);
        }

        public void Run(int updates)
        {
            for (var update = 0; update < updates; update++)
            {
                Update();
            }
        }
    }
}
