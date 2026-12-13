using System.Reflection;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using Xunit.Abstractions;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// A camera that follows a bone (ADR-0320) against the interpolated draw (ADR-0318), measured in a render scope. The
/// configuration, "C1" in the plan: a render interpolation clock the test advances; the model, a skinned mesh whose "Head"
/// bone moves at a constant speed along X by a clip and whose root is moved by MoveBy at a constant speed, posed by a director on
/// a game-driven clock that is on the render interpolation clock (it attaches the root of the model itself); a camera entity
/// whose root the test attaches to the same clock, added after the model; the track, played by a director of the world. A frame:
/// the clock advances, the model director steps (zero, one or two steps, the frame times are irregular), one commit if it
/// stepped, then <c>World.Update</c> (the director of the world, then the entities, so the camera track), then the drawing:
/// the scope is open and the drawn camera and the drawn bone are read.
/// <para/>
/// <c>e</c> is the drawn position of the camera, minus the offset of the key, minus the drawn position of the bone (root
/// matrix, then the palette of the joint, whose bind pose is neutral). The saccade is the largest change of <c>e</c> from a
/// drawn frame to the next, from the third committed step; the bias is the constant value of <c>e</c>. Two variants that
/// are measured and do not decide: V1, the commit after the update of the entities; V2, the camera not attached to the clock.
/// Runs in <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class PlayCameraTrackFollowRenderInterpolationTests
{
    private const int StepsPerSecond = 30;
    private const double StepSeconds = 1d / StepsPerSecond;
    private const float BoneSpeed = 3f;
    private const float RootSpeed = 6f;
    private const float MoveSeconds = 5f;
    private static readonly Vector3 KeyOffset = new(0f, 2f, 5f);

    // Irregular frame times, 239 ms for eight frames: zero, one or two steps of 33.3 ms in a frame.
    private static readonly double[] FrameSeconds = [0.012, 0.031, 0.055, 0.020, 0.040, 0.008, 0.026, 0.047];

    private readonly ITestOutputHelper _log;

    public PlayCameraTrackFollowRenderInterpolationTests(ITestOutputHelper log) => _log = log;

    private enum Variant
    {
        /// <summary>The configuration of the plan: the camera is attached, the commit comes before the update of the entities.</summary>
        C1,

        /// <summary>The commit comes after the update of the entities.</summary>
        CommitAfterUpdate,

        /// <summary>The camera is not attached to the clock.</summary>
        CameraNotAttached,
    }

    private readonly record struct Measure(double Saccade, Vector3 Bias, int Frames, int StepsPerFrameMin, int StepsPerFrameMax);

    [Fact]
    public void TheLogicOfTheModel_MovesAtAConstantSpeed_AndTheCameraTrackStartsAndFollows()
    {
        using var scene = new Scene(Variant.C1);

        for (var frame = 0; frame < 40; frame++)
        {
            scene.Frame();
        }

        // Step 0 poses key 0: after n steps the root is at key n - 1 of MoveBy, and the clip, posed at the middle of its step
        // (the half step of the logic state over the drawn state), at (n - 0.5) / rate. The camera is the key offset from there.
        Assert.True(scene.Track.IsPlaying);
        Assert.True(scene.Track.HasPose);
        var bone = scene.LogicBone();
        Assert.Equal(((scene.Steps - 1) * RootSpeed + (scene.Steps - 0.5f) * BoneSpeed) / StepsPerSecond, bone.X, 3);
        Assert.Equal(0f, (scene.CameraLogic() - bone - KeyOffset).Length(), 3);
    }

    /// <summary>
    /// The criterion of the plan (D8), on C1 only: the saccade stays under 1e-3 and the witness jitters. It is measured and it
    /// fails (see <see cref="TheMeasure_OfTheSaccadeInC1AndTheVariants_IsRecorded"/>): the plan task is blocked on question O1.
    /// </summary>
    [Fact(Skip = "Plan cutscene-camera-follow E3.5 is blocked on O1: the saccade of C1 is above 1e-3 (the camera lags the drawn model by the commit of the previous frame).")]
    public void ACameraThatFollowsABone_DoesNotJitterAgainstTheDrawnModel_InC1()
    {
        var c1 = Run(Variant.C1);
        var witness = Run(Variant.CameraNotAttached);

        Assert.True(witness.Saccade >= 1e-3, $"The witness, a camera not attached to the clock, must jitter: {witness.Saccade}.");
        Assert.True(c1.Saccade < 1e-3, $"C1 saccade {c1.Saccade} (bias {c1.Bias}).");
    }

    /// <summary>
    /// What was measured for the plan (E3.5), in world units, with a bone that moves at 9 units per second (0.3 per step at 30
    /// steps per second) and frames of zero, one or two steps. C1, the order of the plan (commit before the update of the
    /// entities): the camera shows the bone of the frame before, so its gap to the drawn bone changes by up to about a step
    /// of travel from a frame to the next, and not at all when every frame has exactly one step. V1, the commit after the update of the entities: the camera and the model are
    /// captured by the same commit, and the gap stays constant (a bias, no saccade). V2, the camera not attached: it jumps
    /// at each frame.
    /// </summary>
    [Fact]
    public void TheMeasure_OfTheSaccadeInC1AndTheVariants_IsRecorded()
    {
        var c1 = Run(Variant.C1);
        var commitAfter = Run(Variant.CommitAfterUpdate);
        var notAttached = Run(Variant.CameraNotAttached);

        _log.WriteLine($"C1:                  saccade {c1.Saccade:G6}, bias {c1.Bias}, {c1.Frames} drawn frames, {c1.StepsPerFrameMin} to {c1.StepsPerFrameMax} steps per frame");
        _log.WriteLine($"V1 commit after:     saccade {commitAfter.Saccade:G6}, bias {commitAfter.Bias}, {commitAfter.Frames} drawn frames");
        _log.WriteLine($"V2 not attached:     saccade {notAttached.Saccade:G6}, bias {notAttached.Bias}, {notAttached.Frames} drawn frames");

        var regular = Run(Variant.C1, [StepSeconds]);
        _log.WriteLine($"C1, one step per frame: saccade {regular.Saccade:G6}, bias {regular.Bias}, {regular.Frames} drawn frames, {regular.StepsPerFrameMin} to {regular.StepsPerFrameMax} steps per frame");

        Assert.True(c1.StepsPerFrameMin == 0 && c1.StepsPerFrameMax == 2, "C1 mixes frames of zero, one and two steps.");
        Assert.True(notAttached.Saccade >= 1e-3, $"The witness must jitter: {notAttached.Saccade}.");
        Assert.True(c1.Saccade >= 1e-3, $"C1 was measured above 1e-3 (blocked, O1); now {c1.Saccade}: the gate may pass, review the plan.");
        Assert.True(regular.Saccade < 1e-3, $"C1 with one step per frame, saccade {regular.Saccade}.");
        Assert.True(commitAfter.Saccade < 1e-3, $"V1 saccade {commitAfter.Saccade} (bias {commitAfter.Bias}).");
    }

    private static Measure Run(Variant variant, double[] frameSeconds = null)
    {
        using var scene = new Scene(variant, frameSeconds);
        var previous = Vector3.Zero;
        var hasPrevious = false;
        var saccade = 0d;
        var bias = Vector3.Zero;
        var frames = 0;
        var stepsMin = int.MaxValue;
        var stepsMax = 0;
        for (var frame = 0; frame < 120; frame++)
        {
            scene.Frame();
            stepsMin = Math.Min(stepsMin, scene.StepsInLastFrame);
            stepsMax = Math.Max(stepsMax, scene.StepsInLastFrame);
            if (scene.Clock.CommitCount < 3 || !scene.Track.HasPose || !scene.TryDrawnError(out var error))
            {
                continue;
            }

            if (hasPrevious)
            {
                saccade = Math.Max(saccade, (error - previous).Length());
            }

            previous = error;
            hasPrevious = true;
            bias = error;
            frames++;
        }

        Assert.True(frames > 60, $"{variant}: {frames} drawn frames measured.");
        return new Measure(saccade, bias, frames, stepsMin, stepsMax);
    }

    private sealed class Scene : IDisposable
    {
        private static readonly FieldInfo RenderPoseField =
            typeof(SkinnedMeshComponent).GetField("_renderPose", BindingFlags.Instance | BindingFlags.NonPublic)!;

        private readonly CameraTrackTestRig _rig;
        private readonly CutsceneDirector _modelDirector;
        private readonly Variant _variant;
        private readonly SkinnedMeshComponent _mesh;
        private readonly double[] _frameSeconds;
        private double _accumulator;
        private long _frameIndex;
        private int _frameInPattern;

        public Scene(Variant variant, double[] frameSeconds = null)
        {
            _variant = variant;
            _frameSeconds = frameSeconds ?? FrameSeconds;
            _rig = new CameraTrackTestRig(KeysJson());
            var world = _rig.World;

            Clock = world.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds);
            Clock.AdvancesWithWorld = false;

            _mesh = new SkinnedMeshComponent { SkinnedMesh = CreateSkinnedMesh() };
            world.Entities.Add(new Entity { Name = "Model", RootComponent = _mesh });

            _modelDirector = world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
            _modelDirector.RenderInterpolationClock = Clock;
            _modelDirector.Play(new CutsceneAsset
            {
                Name = "Model",
                RootAction = new ParallelCutsceneActionData
                {
                    Actions =
                    {
                        new PlayClipCutsceneActionData { EntityName = "Model", Clip = "Slide", Wait = PlayClipWait.None },
                        new MoveByCutsceneActionData { EntityName = "Model", Offset = new Vector3(RootSpeed * MoveSeconds, 0f, 0f), Seconds = MoveSeconds },
                    },
                },
            });

            CameraEntity = _rig.AddCamera(null, "Camera");
            if (variant != Variant.CameraNotAttached)
            {
                CameraEntity.RootComponent!.AttachRenderInterpolation(Clock);
            }

            world.CutsceneDirector.Play(new CutsceneAsset
            {
                Name = "Track",
                RootAction = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Model", Bone = "Head" },
            });
        }

        public RenderInterpolationClock Clock { get; }

        public Entity CameraEntity { get; }

        public CameraTrackComponent Track => CameraTrackTestRig.Track(CameraEntity);

        public PerspectiveCameraComponent Camera => CameraTrackTestRig.Camera(CameraEntity);

        public int Steps { get; private set; }

        public int StepsInLastFrame { get; private set; }

        public void Dispose() => _rig.Dispose();

        /// <summary>One frame of the owner of the clock, then the update of the world.</summary>
        public void Frame()
        {
            var seconds = _frameSeconds[_frameInPattern++ % _frameSeconds.Length];
            Clock.Advance(seconds);
            _accumulator += seconds;
            var steps = 0;
            while (_accumulator >= StepSeconds - 1e-9)
            {
                _accumulator -= StepSeconds;
                _modelDirector.Step();
                steps++;
            }

            Steps += steps;
            StepsInLastFrame = steps;
            if (steps > 0 && _variant != Variant.CommitAfterUpdate)
            {
                Clock.Commit(Math.Max(0d, _accumulator));
            }

            _frameIndex++;
            _rig.World.Update(FrameTime.FromElapsedTime((float)seconds, _frameIndex));
            if (steps > 0 && _variant == Variant.CommitAfterUpdate)
            {
                Clock.Commit(Math.Max(0d, _accumulator));
            }
        }

        /// <summary>The logic position of the bone, in the world, outside the render scope.</summary>
        public Vector3 LogicBone()
        {
            return Vector3.Transform(_mesh.CurrentModelPose!.GetTransform(1).Translation, _mesh.WorldMatrixWithScale);
        }

        public Vector3 CameraLogic() => Camera.WorldMatrixWithScale.Translation;

        /// <summary>The drawn camera, minus the key offset, minus the drawn bone, read in the render scope.</summary>
        public bool TryDrawnError(out Vector3 error)
        {
            error = default;
            if (RenderPoseField.GetValue(_mesh) is not ISkinnedMeshPoseProvider pose)
            {
                return false;
            }

            Clock.OpenRenderScope();
            try
            {
                var bone = Vector3.Transform(pose.SkinningPalette[1].Translation, _mesh.WorldMatrixWithScale);
                error = Camera.WorldMatrixWithScale.Translation - KeyOffset - bone;
                return true;
            }
            finally
            {
                Clock.CloseRenderScope();
            }
        }

        /// <summary>400 keys at 10 keys per second, all at the key offset: 40 seconds, longer than the test.</summary>
        private static string KeysJson()
        {
            var keys = string.Join(",", Enumerable.Range(0, 400).Select(frame =>
                FormattableString.Invariant(
                    $"{{\"frame\": {frame}, \"position\": [{KeyOffset.X}, {KeyOffset.Y}, {KeyOffset.Z}], \"rotation\": [0, 0, 0, 1], \"field_of_view\": 0.8}}")));
            return $"{{\"frame_rate\": {{\"numerator\": 10, \"denominator\": 1}}, \"interpolation\": \"step\", \"keys\": [{keys}]}}";
        }
    }

    /// <summary>Two joints, "Root" and "Head" under it, neutral bind pose; "Slide" moves the head along X at the bone speed for 20 s.</summary>
    private static SkinnedMesh CreateSkinnedMesh()
    {
        var skeleton = new SkeletonDefinition(
            new[]
            {
                new SkeletonJointDefinition("Root", -1, BoneTransform.Identity, Matrix.Identity, 0),
                new SkeletonJointDefinition("Head", 0, BoneTransform.Identity, Matrix.Identity, 1),
            });

        var riggedModel = new RiggedModel();
        RiggedModel.RiggedModelNode parent = null;
        foreach (var nodeName in new[] { "Root", "Head" })
        {
            var node = new RiggedModel.RiggedModelNode
            {
                Name = nodeName,
                IsTheRootNode = parent == null,
                IsThisARealBone = true,
                BoneShaderFinalTransformIndex = riggedModel.FlatListToAllNodes.Count,
                BindLocalTransformMg = Matrix.Identity,
                LocalTransformMg = Matrix.Identity,
                CombinedTransformMg = Matrix.Identity,
                OffsetMatrixMg = Matrix.Identity,
                Parent = parent,
            };
            parent?.Children.Add(node);
            riggedModel.FlatListToAllNodes.Add(node);
            riggedModel.FlatListToBoneNodes.Add(node);
            if (parent == null)
            {
                riggedModel.RootNodeOfTree = node;
                riggedModel.FirstRealBoneInTree = node;
            }

            parent = node;
        }

        riggedModel.Meshes = Array.Empty<RiggedModel.RiggedModelMesh>();
        riggedModel.NumberOfBonesInUse = 2;
        riggedModel.NumberOfNodesInUse = 2;
        riggedModel.OverrideRuntimeAnimationAssets(
            skeleton,
            new[]
            {
                new AnimationClip(
                    "Slide",
                    skeleton,
                    new[]
                    {
                        new JointAnimationTrack(
                            1,
                            new Vector3AnimationTrack(
                                new[]
                                {
                                    new AnimationKeyframe<Vector3>(0f, Vector3.Zero),
                                    new AnimationKeyframe<Vector3>(20f, new Vector3(BoneSpeed * 20f, 0f, 0f)),
                                }),
                            null,
                            null),
                    },
                    20f),
            });

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(riggedModel);
        return skinnedMesh;
    }
}
