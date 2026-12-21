using System.Reflection;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// A gesture of no duration on a director drawn on a render clock (ADR-0323): the root is placed, drawn at its new place over
/// the whole interval of its step. These tests characterize the placements that the skeleton does not compensate, which must
/// be drawn the same with and without the cut of a compensated placement (ADR-0352). At 15 steps per second, the actor has a
/// root joint and a tip one unit in front of it on z; "Idle" keeps the root joint at 0, "Walk" moves it from x = 1 to x = 9
/// over 10 steps.
/// </summary>
public sealed class ManualClockPlacementCutTests
{
    private const int Rate = 15;
    private const double StepSeconds = 1d / Rate;
    private const float Tolerance = 1e-4f;

    public enum ClockMode
    {
        None,
        Deferred,
        Synchronous,
    }

    public static TheoryData<ClockMode> DrawnModes => new() { ClockMode.Deferred, ClockMode.Synchronous };

    public static TheoryData<ClockMode, string> UncompensatedPlacements
    {
        get
        {
            var data = new TheoryData<ClockMode, string>();
            foreach (ClockMode mode in new[] { ClockMode.Deferred, ClockMode.Synchronous })
            {
                foreach (string placement in new[] { "MoveBy", "FaceEntity", "TurnBy", "RestoreTransform", "MoveRelative", "SameClip" })
                {
                    data.Add(mode, placement);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void AnUncompensatedMove_DrawsTheNewRootWithTheSkeletonBlendedFromThePoseBefore(ClockMode mode)
    {
        Run run = Play(mode, "MoveBy");
        int placed = run.PlacementStep;

        // Before: the root at 0 and Idle. The step of the placement: the new root at once, the joint from Idle (0) to the
        // first key of Walk (1). The step after: the joint from key 1 to key 2 (1.8).
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            float alpha = quarter * 0.25f;
            AssertNear(0f, run.Interval(placed - 1)[quarter].Root.X);
            AssertNear(0f, run.Interval(placed - 1)[quarter].Joint.X);
            AssertNear(3f, run.Interval(placed)[quarter].Root.X);
            AssertNear(3f + alpha, run.Interval(placed)[quarter].Joint.X);
            AssertNear(3f + alpha, run.Interval(placed)[quarter].Tip.X);
            AssertNear(1f, run.Interval(placed)[quarter].Tip.Z);
            AssertNear(3f, run.Interval(placed + 1)[quarter].Root.X);
            AssertNear(3f + MathHelper.Lerp(1f, 1.8f, alpha), run.Interval(placed + 1)[quarter].Joint.X);
        }
    }

    [Theory]
    [MemberData(nameof(UncompensatedPlacements))]
    public void AnUncompensatedPlacement_IsDrawnWithItsRootCutAndItsSkeletonBlended(ClockMode mode, string placement)
    {
        Run run = Play(mode, placement);
        int placed = run.PlacementStep;
        Assert.True(placed > 1, $"{placement}: placed at step {placed}.");

        // The root is cut: drawn at its logic state of the step over the whole interval. The skeleton is blended from the pose
        // of the step before to that of the step, under the new root.
        Sample[] interval = run.Interval(placed);
        Sample[] before = run.Interval(placed - 1);
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            float alpha = quarter * 0.25f;
            Sample sample = interval[quarter];
            AssertNear(run.LogicRoots[placed].Position, sample.Root);
            AssertSameRotation(run.LogicRoots[placed].Orientation, sample.Orientation);
            Matrix root = run.LogicRoots[placed].Matrix;
            AssertNear(Vector3.Transform(Vector3.Lerp(before[4].ModelJoint, interval[4].ModelJoint, alpha), root), sample.Joint);
            AssertNear(Vector3.Transform(Vector3.Lerp(before[4].ModelTip, interval[4].ModelTip, alpha), root), sample.Tip);
        }

        // The step after is drawn between its two steps, as any step.
        Sample[] after = run.Interval(placed + 1);
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            float alpha = quarter * 0.25f;
            AssertNear(Vector3.Lerp(run.LogicRoots[placed].Position, run.LogicRoots[placed + 1].Position, alpha), after[quarter].Root);
            AssertNear(Vector3.Lerp(interval[4].ModelJoint, after[4].ModelJoint, alpha), after[quarter].ModelJoint);
        }
    }

    [Theory]
    [InlineData("MoveBy")]
    [InlineData("FaceEntity")]
    [InlineData("TurnBy")]
    [InlineData("RestoreTransform")]
    [InlineData("MoveRelative")]
    [InlineData("SameClip")]
    public void WithoutAClock_ThePlacementIsTheLogicAndTheTraceIsTheSame(string placement)
    {
        Run plain = Play(ClockMode.None, placement);
        Run deferred = Play(ClockMode.Deferred, placement);
        Run synchronous = Play(ClockMode.Synchronous, placement);

        Assert.Null(plain.Root.RenderInterpolationClock);
        Assert.Equal(plain.Trace, deferred.Trace);
        Assert.Equal(plain.Trace, synchronous.Trace);
        Assert.Contains(plain.Trace, line => line.StartsWith("ended", StringComparison.Ordinal));
        for (int step = 0; step < plain.Samples.Count; step++)
        {
            Sample[] interval = plain.Interval(step);
            for (int quarter = 0; quarter <= 4; quarter++)
            {
                AssertNear(plain.LogicRoots[step].Position, interval[quarter].Root);
            }
        }
    }

    [Theory]
    [MemberData(nameof(DrawnModes))]
    public void AnEntityWithoutASkeleton_IsDrawnAtItsNewPlaceAndKeepsItsVisibility(ClockMode mode)
    {
        Run run = Play(mode, "MoveBy", withSkeleton: false);
        int placed = run.PlacementStep;

        for (int quarter = 0; quarter <= 4; quarter++)
        {
            AssertNear(3f, run.Interval(placed)[quarter].Root.X);
            AssertNear(0f, run.Interval(placed - 1)[quarter].Root.X);
            Assert.True(run.Interval(placed)[quarter].Visible);
            Assert.True(run.Interval(placed)[quarter].HasVisibility);
        }
    }

    [Theory]
    [InlineData(ClockMode.Deferred, true)]
    [InlineData(ClockMode.Deferred, false)]
    [InlineData(ClockMode.Synchronous, true)]
    [InlineData(ClockMode.Synchronous, false)]
    public void VisibilityAndValuesChangedAtAnUncompensatedPlacement_AreDrawnByStep(ClockMode mode, bool beforeTheGesture)
    {
        Run run = Play(mode, "MoveBy", change: beforeTheGesture ? ChangeAt.BeforeTheGesture : ChangeAt.AfterTheGesture);
        int placed = run.PlacementStep;

        for (int quarter = 0; quarter <= 4; quarter++)
        {
            Sample sample = run.Interval(placed)[quarter];
            bool last = quarter == 4;

            // The reset of the root draws its logic visibility until the next step: a change made before the gesture is
            // drawn at once, one made after it at the end of the interval (O5 of the plan, kept as it is).
            Assert.True(sample.HasVisibility);
            Assert.Equal(!beforeTheGesture && !last, sample.Visible);

            // The values are captured with the pose, which the root cut does not touch: drawn by step.
            Assert.True(sample.HasValues);
            Assert.Equal(last ? 0.5f : 1f, sample.Opacity);
            Assert.Equal(last ? 0.25f : 0f, sample.TintAmount);
            AssertNear(3f, sample.Root.X);
        }
    }

    internal enum ChangeAt
    {
        Never,
        BeforeTheGesture,
        AfterTheGesture,
    }

    internal readonly record struct LogicRoot(Vector3 Position, Quaternion Orientation, Vector3 Scale)
    {
        public Matrix Matrix => Matrix.CreateScale(Scale) * Matrix.CreateFromQuaternion(Orientation) * Matrix.CreateTranslation(Position);
    }

    internal readonly record struct Sample(
        Vector3 Root, Quaternion Orientation, Vector3 ModelJoint, Vector3 ModelTip, Vector3 Joint, Vector3 Tip,
        bool HasVisibility, bool Visible, bool HasValues, float Opacity, float TintAmount);

    internal sealed class Run
    {
        public List<string> Trace { get; } = new();

        public List<LogicRoot> LogicRoots { get; } = new();

        public List<Sample[]> Samples { get; } = new();

        public SceneComponent Root { get; set; }

        public int PlacementStep { get; set; } = -1;

        public Sample[] Interval(int step) => Samples[step];
    }

    // Plays the placement, a step per frame: each step is committed, then drawn at alpha 0, 1/4, 1/2, 3/4 and 1 of its interval.
    internal static Run Play(ClockMode mode, string placement, bool withSkeleton = true, ChangeAt change = ChangeAt.Never)
    {
        var world = new World();
        Entity actor = withSkeleton ? AddActor(world, "Actor") : AddEntity(world, "Actor", Vector3.Zero);
        AddEntity(world, "Target", new Vector3(10f, 0f, 0f));
        CutsceneDirector director = world.RuntimeSystems.CreateCutsceneDirector(Rate);
        RenderInterpolationClock clock = mode switch
        {
            ClockMode.Deferred => new RenderInterpolationClock(StepSeconds),
            ClockMode.Synchronous => world.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds, captureSkinnedPosesSynchronously: true),
            _ => null,
        };
        if (clock != null)
        {
            director.RenderInterpolationClock = clock;
        }

        var run = new Run { Root = actor.RootComponent };
        var mesh = actor.RootComponent as SkinnedMeshComponent;
        int step = 0;
        if (mesh != null)
        {
            mesh.AnimationEventTriggered += e => run.Trace.Add($"{e.EventName}@{step}");
            mesh.AnimationFinished += _ => run.Trace.Add($"finished@{step}");
        }

        director.ActionEnded += (in CutsceneActionNotification n) => run.Trace.Add($"ended:{n.Action.Type}@{step}");
        director.EventRaised += (in CutsceneEventNotification n) =>
        {
            actor.IsVisible = false;
            if (mesh != null)
            {
                mesh.Opacity = 0.5f;
                mesh.TintAmount = 0.25f;
            }
        };

        var asset = new CutsceneAsset { Name = placement, RootAction = CreateSequence(placement, withSkeleton, change) };
        asset.Roles.Add("actor");
        director.Play(asset, new Dictionary<string, Entity> { ["actor"] = actor });

        for (step = 0; step < 24 && director.IsPlaying; step++)
        {
            Vector3 before = actor.RootComponent!.Position;
            Quaternion beforeOrientation = actor.RootComponent.Orientation;
            director.Step();
            var root = new LogicRoot(actor.RootComponent.Position, actor.RootComponent.Orientation, actor.RootComponent.Scale);
            run.LogicRoots.Add(root);
            run.Trace.Add($"{step}:{root.Position}:{root.Orientation}:{(mesh != null ? MathF.Round(mesh.AnimationTimeSeconds * Rate, 3) : 0f)}");
            if (run.PlacementStep < 0 && step > 0 && (Vector3.Distance(before, root.Position) > 2f || Quaternion.Dot(beforeOrientation, root.Orientation) < 0.99f))
            {
                run.PlacementStep = step;
            }

            var samples = new Sample[5];
            clock?.Commit();
            for (int quarter = 0; quarter <= 4; quarter++)
            {
                samples[quarter] = Draw(clock, actor, mesh);
                if (quarter < 4)
                {
                    clock?.Advance(StepSeconds / 4d);
                }
            }

            run.Samples.Add(samples);
        }

        Assert.False(director.IsPlaying);
        return run;
    }

    // Idle, a few steps, then the placement of no duration followed by a clip on the same step, then a few steps.
    private static SequenceCutsceneActionData CreateSequence(string placement, bool withSkeleton, ChangeAt change)
    {
        var sequence = new SequenceCutsceneActionData();
        if (withSkeleton)
        {
            sequence.Actions.Add(new PlayClipCutsceneActionData { EntityName = "$actor", Clip = placement == "SameClip" ? "Walk" : "Idle", Loop = placement != "SameClip", Wait = PlayClipWait.None });
        }

        // A gesture of some steps first, which attaches the entity to the clock: a slow turn of 15 degrees a step that the
        // zero-duration gesture goes back from, or a wait in place.
        bool restore = placement == "RestoreTransform";
        sequence.Actions.Add(new MoveByCutsceneActionData { EntityName = "$actor", TurnDegrees = restore ? 90f : 0f, Seconds = (restore ? 6f : 2f) / Rate });

        if (change == ChangeAt.BeforeTheGesture)
        {
            sequence.Actions.Add(new EventCutsceneActionData { Name = "change" });
        }

        sequence.Actions.Add(placement switch
        {
            "FaceEntity" => new FaceEntityCutsceneActionData { EntityName = "$actor", TowardName = "Target" },
            "TurnBy" => new MoveByCutsceneActionData { EntityName = "$actor", TurnDegrees = 120f },
            "RestoreTransform" => new RestoreTransformCutsceneActionData { EntityName = "$actor", Position = false },
            "MoveRelative" => new MoveRelativeCutsceneActionData { EntityName = "$actor", TowardName = "Target", StopDistance = 4f },
            _ => new MoveByCutsceneActionData { EntityName = "$actor", Offset = new Vector3(3f, 0f, 0f) },
        });

        if (change == ChangeAt.AfterTheGesture)
        {
            sequence.Actions.Add(new EventCutsceneActionData { Name = "change" });
        }

        if (withSkeleton && placement != "SameClip")
        {
            sequence.Actions.Add(new PlayClipCutsceneActionData { EntityName = "$actor", Clip = placement == "MoveBy" ? "Walk" : "Idle", Loop = placement != "MoveBy", Wait = PlayClipWait.None });
        }

        sequence.Actions.Add(new WaitFramesCutsceneActionData { Frames = 3 });
        return sequence;
    }

    private static Sample Draw(RenderInterpolationClock clock, Entity actor, SkinnedMeshComponent mesh)
    {
        clock?.OpenRenderScope();
        try
        {
            SceneComponent root = actor.RootComponent!;
            bool hasVisibility = root.TryGetDrawnVisibility(out bool visible);
            SkinnedMaterialValues values = default;
            bool hasValues = mesh != null && GetRenderPose(mesh)?.TryGetDrawnMaterialValues(out values) == true;
            Vector3 modelJoint = Vector3.Zero;
            Vector3 modelTip = Vector3.Zero;
            Matrix world = root.WorldMatrixWithScale;
            if (mesh != null)
            {
                Assert.True(mesh.TryGetDrawnJoint(0, out Matrix joint));
                Assert.True(mesh.TryGetDrawnJoint(1, out Matrix tip));
                modelJoint = joint.Translation;
                modelTip = tip.Translation;
            }

            return new Sample(
                root.Position, root.Orientation, modelJoint, modelTip,
                Vector3.Transform(modelJoint, world), Vector3.Transform(modelTip, world),
                hasVisibility, hasVisibility ? visible : actor.IsVisible, hasValues, hasValues ? values.Opacity : 1f, hasValues ? values.TintAmount : 0f);
        }
        finally
        {
            clock?.CloseRenderScope();
        }
    }

    internal static SkinnedMeshRenderPose GetRenderPose(SkinnedMeshComponent component)
    {
        var field = typeof(SkinnedMeshComponent).GetField("_renderPose", BindingFlags.Instance | BindingFlags.NonPublic);
        return (SkinnedMeshRenderPose)field!.GetValue(component);
    }

    private static void AssertNear(float expected, float actual)
    {
        Assert.InRange(MathF.Abs(expected - actual), 0f, Tolerance);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
    {
        Assert.True(Vector3.Distance(expected, actual) <= Tolerance, $"{actual} drawn, {expected} expected.");
    }

    private static void AssertSameRotation(Quaternion expected, Quaternion actual)
    {
        Assert.True(MathF.Abs(Quaternion.Dot(expected, actual)) > 0.99999f, $"{actual} drawn, {expected} expected.");
    }

    private static Entity AddEntity(World world, string name, Vector3 position)
    {
        var entity = new Entity { Name = name, RootComponent = new TestSceneComponent() };
        entity.RootComponent.Position = position;
        world.Entities.Add(entity);
        return entity;
    }

    internal static Entity AddActor(World world, string name)
    {
        var mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
        var entity = new Entity { Name = name, RootComponent = mesh };
        world.Entities.Add(entity);
        return entity;
    }

    // A root joint and a tip one unit in front of it on z.
    private static SkinnedMesh CreateSkinnedMesh()
    {
        var tipBind = new Vector3(0f, 0f, 1f);
        var riggedModel = new RiggedModel();
        var rootNode = new RiggedModel.RiggedModelNode
        {
            Name = "Root",
            IsTheRootNode = true,
            IsThisARealBone = true,
            BoneShaderFinalTransformIndex = 0,
            BindLocalTransformMg = Matrix.Identity,
            LocalTransformMg = Matrix.Identity,
            CombinedTransformMg = Matrix.Identity,
            OffsetMatrixMg = Matrix.Identity,
        };
        var tipNode = new RiggedModel.RiggedModelNode
        {
            Name = "Tip",
            Parent = rootNode,
            IsThisARealBone = true,
            BoneShaderFinalTransformIndex = 1,
            BindLocalTransformMg = Matrix.CreateTranslation(tipBind),
            OffsetMatrixMg = Matrix.CreateTranslation(-tipBind),
        };
        rootNode.Children.Add(tipNode);
        riggedModel.RootNodeOfTree = rootNode;
        riggedModel.FirstRealBoneInTree = rootNode;
        riggedModel.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        riggedModel.FlatListToAllNodes.Add(rootNode);
        riggedModel.FlatListToAllNodes.Add(tipNode);
        riggedModel.FlatListToBoneNodes.Add(rootNode);
        riggedModel.FlatListToBoneNodes.Add(tipNode);
        riggedModel.NumberOfBonesInUse = 2;
        riggedModel.NumberOfNodesInUse = 2;
        var skeleton = new SkeletonDefinition([
            new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
            new SkeletonJointDefinition("Tip", 0, new BoneTransform(tipBind, Quaternion.Identity, Vector3.One), tipNode.OffsetMatrixMg, 1),
        ]);
        riggedModel.OverrideRuntimeAnimationAssets(skeleton, [
            CreateClip(skeleton, "Idle", 1f, Vector3.Zero, Vector3.Zero),
            CreateClip(skeleton, "Walk", 10f / Rate, new Vector3(1f, 0f, 0f), new Vector3(9f, 0f, 0f)),
        ]);

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        return skinnedMesh;
    }

    internal static AnimationClip CreateClip(SkeletonDefinition skeleton, string name, float duration, Vector3 from, Vector3 to)
    {
        return new AnimationClip(
            name,
            skeleton,
            [
                new JointAnimationTrack(
                    0,
                    new Vector3AnimationTrack([new AnimationKeyframe<Vector3>(0f, from), new AnimationKeyframe<Vector3>(duration, to)]),
                    null,
                    null),
            ],
            duration,
            new AnimationEventTrack([new AnimationEventKeyframe(3f / Rate, "hit")]));
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public override EntityComponent Clone() => new TestSceneComponent();
    }
}
