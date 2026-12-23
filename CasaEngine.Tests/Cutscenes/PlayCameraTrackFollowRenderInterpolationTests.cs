using System.Reflection;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scripting;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using Xunit.Abstractions;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// A camera that follows a bone (ADR-0346) against the interpolated draw (ADR-0349), measured in a render scope. The
/// configuration: a render interpolation clock the test advances; the model, a skinned mesh whose "Head" bone moves at a
/// constant speed along X by a clip and whose root is moved by MoveBy at a constant speed, posed by a director on a game-driven
/// clock that is on the render interpolation clock (it attaches the root of the model itself); a camera entity whose root the
/// test attaches to the same clock, added after the model; the track, played by a director of the world. A frame: the clock
/// advances, the model director steps (zero, one or two steps, the frame times are irregular), then <c>World.Update</c> (the
/// director of the world, then the entities, so the camera track), then the drawing: the scope is open and the drawn camera and
/// the drawn bone are read.
/// <para/>
/// The supported configuration is the one where the commit of a step comes after every write of that step, the camera that
/// follows the bone included: the bone and the camera are captured in the same step and interpolated together
/// (<see cref="Variant.CommitAfterCameraPose"/>, and <see cref="Variant.CommitInWorldProxy"/> for the same order given by the
/// gameplay proxy of the world, which runs at the end of <c>World.Update</c>). The measured counter-example commits before
/// the entities are updated (<see cref="Variant.CommitBeforeEntityUpdates"/>): the camera is posed after that commit, so it is
/// captured one commit late. The witness does not attach the camera to the clock (<see cref="Variant.CameraNotAttached"/>).
/// <para/>
/// <c>e</c> is the drawn position of the camera, minus the offset of the key, minus the drawn position of the bone (root
/// matrix, then the palette of the joint, whose bind pose is neutral). The saccade is the largest change of <c>e</c> from a
/// drawn frame to the next, from the third committed step; the bias is the constant value of <c>e</c>.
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
        /// <summary>The commit comes after <c>World.Update</c> returns: after the camera is posed. The supported configuration ("V1").</summary>
        CommitAfterCameraPose,

        /// <summary>The commit is made by the gameplay proxy of the world, at the end of <c>World.Update</c>: the same order, by a safe point of the engine.</summary>
        CommitInWorldProxy,

        /// <summary>The commit comes before the update of the entities: the camera is posed after it. The measured counter-example ("C1").</summary>
        CommitBeforeEntityUpdates,

        /// <summary>The camera is not attached to the clock, the commit comes before the update of the entities. The witness ("V2").</summary>
        CameraNotAttached,
    }

    private readonly record struct Measure(double Saccade, Vector3 Bias, int Frames, int StepsPerFrameMin, int StepsPerFrameMax);

    [Fact]
    public void TheLogicOfTheModel_MovesAtAConstantSpeed_AndTheCameraTrackStartsAndFollows()
    {
        using var scene = new Scene(Variant.CommitAfterCameraPose);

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
    /// The criterion of the plan (D8): with the commit after the camera is posed (V1), a camera that follows a bone does not
    /// jitter against the drawn model (saccade under 1e-3), and the witness, a camera not attached to the clock, does (so the
    /// test measures something).
    /// </summary>
    [Fact]
    public void ACameraThatFollowsABone_DoesNotJitterAgainstTheDrawnModel_WhenTheCommitComesAfterTheCameraPose()
    {
        var v1 = Run(Variant.CommitAfterCameraPose);
        var witness = Run(Variant.CameraNotAttached);

        _log.WriteLine($"V1 commit after the camera pose: saccade {v1.Saccade:G6}, bias {v1.Bias}, {v1.Frames} drawn frames, {v1.StepsPerFrameMin} to {v1.StepsPerFrameMax} steps per frame");
        _log.WriteLine($"V2 witness, not attached:        saccade {witness.Saccade:G6}, bias {witness.Bias}, {witness.Frames} drawn frames");

        Assert.True(v1.StepsPerFrameMin == 0 && v1.StepsPerFrameMax == 2, "The frames mix zero, one and two steps.");
        Assert.True(witness.Saccade >= 1e-3, $"The witness, a camera not attached to the clock, must jitter: {witness.Saccade}.");
        Assert.True(v1.Saccade < 1e-3, $"V1 saccade {v1.Saccade} (bias {v1.Bias}).");
    }

    /// <summary>The same order, given by a safe point of the engine: the commit is made by the gameplay proxy of the world, which runs at the end of <c>World.Update</c>.</summary>
    [Fact]
    public void ACameraThatFollowsABone_DoesNotJitterAgainstTheDrawnModel_WhenTheWorldProxyCommits()
    {
        var proxy = Run(Variant.CommitInWorldProxy);

        _log.WriteLine($"V1 commit by the world proxy: saccade {proxy.Saccade:G6}, bias {proxy.Bias}, {proxy.Frames} drawn frames, {proxy.StepsPerFrameMin} to {proxy.StepsPerFrameMax} steps per frame");

        Assert.True(proxy.StepsPerFrameMin == 0 && proxy.StepsPerFrameMax == 2, "The frames mix zero, one and two steps.");
        Assert.True(proxy.Saccade < 1e-3, $"Proxy saccade {proxy.Saccade} (bias {proxy.Bias}).");
    }

    /// <summary>
    /// What was measured for the plan (E3.5), in world units, with a bone that moves at 9 units per second (0.3 per step at 30
    /// steps per second) and frames of zero, one or two steps. The counter-example, the commit before the update of the
    /// entities (C1): the camera is posed after the commit of the frame, so it shows the bone one commit late, and its gap to the drawn bone
    /// changes by up to about a step of travel from a frame to the next (not at all when every frame has exactly one step,
    /// where the lag is a constant bias). The supported order (V1): the camera and the model are captured by the same commit,
    /// and the gap stays constant (a bias, no saccade). The witness (V2), the camera not attached: it jumps at each frame.
    /// </summary>
    [Fact]
    public void TheMeasure_OfTheSaccadeInTheCounterExampleAndTheSupportedOrder_IsRecorded()
    {
        var c1 = Run(Variant.CommitBeforeEntityUpdates);
        var v1 = Run(Variant.CommitAfterCameraPose);
        var notAttached = Run(Variant.CameraNotAttached);

        _log.WriteLine($"C1 commit before the entities: saccade {c1.Saccade:G6}, bias {c1.Bias}, {c1.Frames} drawn frames, {c1.StepsPerFrameMin} to {c1.StepsPerFrameMax} steps per frame");
        _log.WriteLine($"V1 commit after the camera:    saccade {v1.Saccade:G6}, bias {v1.Bias}, {v1.Frames} drawn frames");
        _log.WriteLine($"V2 not attached:               saccade {notAttached.Saccade:G6}, bias {notAttached.Bias}, {notAttached.Frames} drawn frames");

        var regular = Run(Variant.CommitBeforeEntityUpdates, [StepSeconds]);
        _log.WriteLine($"C1, one step per frame: saccade {regular.Saccade:G6}, bias {regular.Bias}, {regular.Frames} drawn frames, {regular.StepsPerFrameMin} to {regular.StepsPerFrameMax} steps per frame");

        Assert.True(c1.StepsPerFrameMin == 0 && c1.StepsPerFrameMax == 2, "C1 mixes frames of zero, one and two steps.");
        Assert.True(notAttached.Saccade >= 1e-3, $"The witness must jitter: {notAttached.Saccade}.");
        Assert.True(c1.Saccade >= 1e-3, $"The counter-example (commit before the entities are updated) was measured above 1e-3; now {c1.Saccade}: review the rule written in ADR-0346.");
        Assert.True(regular.Saccade < 1e-3, $"C1 with one step per frame, saccade {regular.Saccade}.");
        Assert.True(v1.Saccade < 1e-3, $"V1 saccade {v1.Saccade} (bias {v1.Bias}).");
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
        private int _stepsToCommit;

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

            if (variant == Variant.CommitInWorldProxy)
            {
                InstallWorldProxy(world);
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
            _stepsToCommit = steps;
            var commitBefore = _variant is Variant.CommitBeforeEntityUpdates or Variant.CameraNotAttached;
            if (steps > 0 && commitBefore)
            {
                CommitStep();
            }

            _frameIndex++;
            _rig.World.Update(FrameTime.FromElapsedTime((float)seconds, _frameIndex));
            if (steps > 0 && _variant == Variant.CommitAfterCameraPose)
            {
                CommitStep();
            }
        }

        /// <summary>The commit of the step, with the accumulator left after the steps of the frame.</summary>
        private void CommitStep() => Clock.Commit(Math.Max(0d, _accumulator));

        /// <summary>
        /// The gameplay proxy of the world calls the commit at the end of <c>World.Update</c>. The camera joined the world under the
        /// editor preview policy (it reads the screen size then); the policy that updates the scripts replaces it for the frames.
        /// </summary>
        private void InstallWorldProxy(World world)
        {
            var preview = GameplayExecutionPolicies.EditorPreview;
            _rig.Harness.Game.ExecutionPolicy = new GameplayExecutionPolicy
            {
                IsEditorPreview = preview.IsEditorPreview,
                UseExternalViewManagement = preview.UseExternalViewManagement,
                InitializePlayerControllers = preview.InitializePlayerControllers,
                InitializeGameplayOnLoad = preview.InitializeGameplayOnLoad,
                RunBeginPlay = preview.RunBeginPlay,
                UpdateGameplayScripts = true,
                UpdateAnimatedSprites = preview.UpdateAnimatedSprites,
                UpdatePhysicsComponents = preview.UpdatePhysicsComponents,
                UpdatePhysicsEngine = preview.UpdatePhysicsEngine,
                RaiseGameplayNotifications = preview.RaiseGameplayNotifications,
                ThrowOnScriptTypeResolution = preview.ThrowOnScriptTypeResolution,
            };
            typeof(World).GetProperty(nameof(World.GameplayProxy), BindingFlags.Instance | BindingFlags.Public)!
                .SetValue(world, new CommitProxy(this));
        }

        private sealed class CommitProxy : GameplayProxy
        {
            private readonly Scene _scene;

            public CommitProxy(Scene scene) => _scene = scene;

            public override void InitializeWithWorld(World world) { }

            public override void Update(float elapsedTime)
            {
                if (_scene._stepsToCommit > 0)
                {
                    _scene.CommitStep();
                }
            }

            public override void Draw() { }

            public override void OnHit(CasaEngine.Framework.Physics.Collision collision) { }

            public override void OnHitEnded(CasaEngine.Framework.Physics.Collision collision) { }

            public override void OnBeginPlay(World world) { }

            public override void OnEndPlay(World world) { }

            public override IGameplayProxy Clone() => new CommitProxy(_scene);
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
