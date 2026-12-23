using CasaEngine.Core.Time;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The camera shots (ADR-0355) on a director on a clock the game advances, 30 steps per second, in exact steps. The camera has
/// no track of its own unless a test needs one. Runs in <see cref="ProjectEnvironmentCollection"/>: the asset catalogue and the
/// log are global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraShotCutsceneActionTests
{
    private const int StepsPerSecond = 30;
    private const float StepSeconds = 1f / StepsPerSecond;
    private const float Reach = 4f;
    private static readonly Vector3 ModelStart = new(0f, 0f, -4f);
    private static readonly Vector3 Far = new(0f, 0f, -10f);

    private static readonly WarningLogger Warnings = CreateLogger();

    private static WarningLogger CreateLogger()
    {
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        return logger;
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Messages { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Messages.Add(msg);
        public void WriteError(string msg) { }
    }

    private static CameraShotPointData At(Vector3 position, CameraShotCurve curve = CameraShotCurve.Cut, float seconds = 0f)
    {
        var point = new CameraShotPointData { Position = position };
        point.Transition.Curve = curve;
        point.Transition.Seconds = seconds;
        return point;
    }

    private static CameraShotPointData OnBone(string offsetEntity, string bone, Vector3 offset, bool follow)
    {
        var point = new CameraShotPointData { Target = offsetEntity, Bone = bone, Offset = offset, Follow = follow };
        return point;
    }

    private static CameraShotPointData Relative(Vector3 offset, bool follow = true, bool anchorHeight = true, CameraShotCurve curve = CameraShotCurve.Cut, float seconds = 0f)
    {
        var point = new CameraShotPointData { RelativeTo = CameraShotRelativePoint.Focus, Offset = offset, Follow = follow, AnchorHeight = anchorHeight };
        point.Transition.Curve = curve;
        point.Transition.Seconds = seconds;
        return point;
    }

    private static CameraShotCutsceneActionData Shot(CameraShotPointData eye, CameraShotPointData focus, bool wait = true)
        => new() { EntityName = "Camera", Eye = eye, Focus = focus, Wait = wait };

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static CutsceneAsset Asset(CutsceneActionData root) => new() { Name = "Shots", RootAction = root };

    private sealed class Scene : IDisposable
    {
        private readonly CameraTrackTestRig _rig;

        public Scene(bool withTrack = false)
        {
            _rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson([0, 1, 2]));
            Mesh = PlaySoundAtEntityCutsceneActionTests.AddSkinnedActor(_rig.World, "Model", ModelStart);
            CameraEntity = _rig.AddCamera(null, "Camera", withTrack ? CameraTrackTestRig.TrackName : string.Empty);
            Camera = CameraTrackTestRig.Camera(CameraEntity);
            Director = _rig.World.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
        }

        public World World => _rig.World;

        public CutsceneDirector Director { get; }

        public SkinnedMeshComponent Mesh { get; }

        public Entity CameraEntity { get; }

        public PerspectiveCameraComponent Camera { get; }

        public void Dispose() => _rig.Dispose();

        public void Play(CutsceneActionData root)
        {
            Director.Play(Asset(root));
            Assert.Equal(CutsceneRuntimeState.Playing, Director.GetDebugSnapshot().State);
        }

        public void Step() => Director.Step();

        public Vector3 Bone() => Vector3.Transform(Mesh.CurrentModelPose!.GetTransform(1).Translation, Mesh.WorldMatrixWithScale);

        public Vector3 Forward() => Vector3.Transform(Vector3.Forward, Camera.LocalOrientation);
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, string label, float tolerance = 1e-5f)
        => Assert.True(Vector3.Distance(expected, actual) < tolerance, $"{label}: expected {expected}, got {actual}");

    [Fact]
    public void Cut_PosesTheEyeAndTheFocusOnTheFirstStep_AndTheCameraLooksAtTheFocus()
    {
        using var scene = new Scene();
        scene.Play(Shot(At(new Vector3(1f, 2f, 3f)), At(Vector3.Zero)));

        scene.Step();

        Assert.Equal(new Vector3(1f, 2f, 3f), scene.Camera.LocalPosition);
        Assert.Equal(Vector3.Zero, scene.Camera.KeptTarget);
        AssertNear(Vector3.Normalize(new Vector3(-1f, -2f, -3f)), scene.Forward(), "forward");
    }

    [Fact]
    public void Linear_GoesFromTheCameraPositionToTheTargetInExactSteps_AndEndsExactlyOnIt()
    {
        using var scene = new Scene();
        scene.Camera.LocalPosition = Vector3.Zero;
        scene.Play(Shot(At(new Vector3(3f, 0f, 0f), CameraShotCurve.Linear, 3 * StepSeconds), At(Far)));

        float[] expected = [0f, 1f, 2f, 3f, 3f, 3f];
        for (int step = 0; step < expected.Length; step++)
        {
            scene.Step();
            Assert.Equal(expected[step], scene.Camera.LocalPosition.X, 1e-5f);
        }

        Assert.Equal(new Vector3(3f, 0f, 0f), scene.Camera.LocalPosition);
    }

    [Fact]
    public void Ease_FollowsTheHalfCosineInExactSteps_AndEndsExactlyOnTheTarget()
    {
        using var scene = new Scene();
        scene.Camera.LocalPosition = Vector3.Zero;
        scene.Play(Shot(At(new Vector3(8f, 0f, 0f), CameraShotCurve.Ease, 4 * StepSeconds), At(Far)));

        for (int step = 0; step < 6; step++)
        {
            scene.Step();
            float expected = step >= 4 ? 8f : 8f * CameraShotBlend.EaseWeight(step / 4f);
            Assert.Equal(expected, scene.Camera.LocalPosition.X, 1e-4f);
        }

        Assert.Equal(8f, scene.Camera.LocalPosition.X);
    }

    [Fact]
    public void Damp_WithAHalfLifeOfOneStep_HalvesTheGapAtEachStep_AndLandsExactly()
    {
        using var scene = new Scene();
        scene.Camera.LocalPosition = Vector3.Zero;
        var eye = At(new Vector3(8f, 0f, 0f));
        eye.Transition.Curve = CameraShotCurve.Damp;
        eye.Transition.HalfLifeSeconds = StepSeconds;
        scene.Play(Shot(eye, At(Far)));

        float[] expected = [0f, 4f, 6f, 7f, 7.5f, 7.75f];
        for (int step = 0; step < expected.Length; step++)
        {
            scene.Step();
            Assert.Equal(expected[step], scene.Camera.LocalPosition.X, 1e-5f);
        }

        for (int step = 0; step < 20; step++)
        {
            scene.Step();
        }

        Assert.Equal(8f, scene.Camera.LocalPosition.X);
    }

    [Fact]
    public void AFollowedBone_IsReadAtEachStep_AfterTheActionsOfTheStep()
    {
        using var scene = new Scene();
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new PlayClipCutsceneActionData { EntityName = "Model", Clip = "Reach", Wait = PlayClipWait.None });
        parallel.Actions.Add(new WaitCutsceneActionData { Seconds = 2f });
        parallel.Actions.Add(Shot(OnBone("Model", "Hand", new Vector3(0f, 1f, 0f), follow: true), At(Far)));
        scene.Play(parallel);

        var previous = float.MinValue;
        for (int step = 0; step < 10; step++)
        {
            scene.Step();
            Vector3 bone = scene.Bone();
            AssertNear(bone + new Vector3(0f, 1f, 0f), scene.Camera.LocalPosition, $"step {step}");
            Assert.True(bone.X > previous, "the bone moves");
            previous = bone.X;
        }

        Assert.Equal(ModelStart.X + Reach * 9.5f * StepSeconds, scene.Bone().X, 1e-4f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SeparateProducer_ControlsBothSingleAndFollowedBoneAnchors(bool optedIn)
    {
        using var scene = new Scene();
        CutsceneDirector producer = scene.World.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond, optedIn);
        producer.Play(Asset(new PlayClipCutsceneActionData { EntityName = "Model", Clip = "Reach" }));
        scene.Play(Sequence(
            Shot(OnBone("Model", "Hand", Vector3.Zero, follow: false),
                OnBone("Model", "Hand", new Vector3(0f, 1f, 0f), follow: true)),
            new WaitCutsceneActionData { Seconds = 5f / StepsPerSecond }));

        producer.Step();
        scene.Step();
        float initial = optedIn ? 0f : Reach * 0.5f * StepSeconds;
        Assert.Equal(initial, scene.Camera.LocalPosition.X, 4);
        producer.Step();
        scene.Step();
        Assert.Equal(initial, scene.Camera.LocalPosition.X, 4);
        Assert.Equal(Reach * (optedIn ? 1f : 1.5f) * StepSeconds, scene.Camera.KeptTarget.Value.X, 4);
    }

    [Fact]
    public void AnchorPose_OnAChildMesh_IsTransformedIntoWorldSpace()
    {
        using var scene = new Scene();
        var root = new AnchorTestRoot { LocalPosition = new Vector3(3f, 0f, -4f) };
        var mesh = new SkinnedMeshComponent
        {
            LocalPosition = new Vector3(2f, 0f, 0f),
            SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh(),
        };
        root.AddChildComponent(mesh);
        scene.World.Entities.Add(new Entity { Name = "Child", RootComponent = root });
        CutsceneDirector producer = scene.World.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond, true);
        producer.Play(Asset(new PlayClipCutsceneActionData { EntityName = "Child", Clip = "Reach" }));
        scene.Play(Sequence(Shot(OnBone("Child", "Hand", Vector3.Zero, follow: true), At(Far)),
            new WaitCutsceneActionData { Seconds = 5f / StepsPerSecond }));

        producer.Step();
        scene.Step();
        producer.Step();
        scene.Step();

        Assert.Equal(5f + Reach * StepSeconds, scene.Camera.LocalPosition.X, 4);
        Assert.Equal(-4f, scene.Camera.LocalPosition.Z, 4);
    }

    private sealed class AnchorTestRoot : SceneComponent
    {
        public override EntityComponent Clone() => new AnchorTestRoot();
    }

    [Fact]
    public void AReadOnceAnchor_IsReadAtTheFirstStepOfTheShot_AndNeverAgain()
    {
        using var scene = new Scene();
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new PlayClipCutsceneActionData { EntityName = "Model", Clip = "Reach", Wait = PlayClipWait.None });
        parallel.Actions.Add(new WaitCutsceneActionData { Seconds = 2f });
        parallel.Actions.Add(Shot(OnBone("Model", "Hand", Vector3.Zero, follow: false), At(Far)));
        scene.Play(parallel);

        scene.Step();
        Vector3 first = scene.Bone();
        for (int step = 0; step < 6; step++)
        {
            AssertNear(first, scene.Camera.LocalPosition, $"step {step}");
            scene.Step();
        }

        Assert.True(scene.Bone().X > first.X + 0.5f, "the bone went on moving");
    }

    [Fact]
    public void AFollowedPoint_ThenAReadOnceShotOnTheSameAnchor_HoldsTheLastFollowedValueExactly()
    {
        using var scene = new Scene();
        var offset = new Vector3(0f, 1f, 0f);
        var sequence = Sequence(
            Shot(OnBone("Model", "Hand", offset, follow: true), At(Far)),
            new WaitCutsceneActionData { Seconds = 3 * StepSeconds },
            Shot(OnBone("Model", "Hand", offset, follow: false), null));
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new PlayClipCutsceneActionData { EntityName = "Model", Clip = "Reach", Wait = PlayClipWait.None });
        parallel.Actions.Add(new WaitCutsceneActionData { Seconds = 2f });
        parallel.Actions.Add(sequence);
        scene.Play(parallel);

        Vector3 held = default;
        for (int step = 0; step < 10; step++)
        {
            scene.Step();
            if (step == 3)
            {
                // The second shot starts on this step: it reads the anchor the first one followed up to here.
                held = scene.Bone() + offset;
            }

            AssertNear(step < 3 ? scene.Bone() + offset : held, scene.Camera.LocalPosition, $"step {step}");
        }

        Assert.True(scene.Bone().X > held.X + 0.5f);
    }

    [Fact]
    public void AShotThatReplacesAPointMidTransition_StartsFromItsLiveValue_AndTheOtherPointKeepsGoing()
    {
        using var scene = new Scene();
        scene.Camera.LocalPosition = Vector3.Zero;
        var first = Shot(At(new Vector3(6f, 0f, 0f), CameraShotCurve.Linear, 6 * StepSeconds), At(Far), wait: false);
        scene.Play(Sequence(
            first,
            new WaitCutsceneActionData { Seconds = 3 * StepSeconds },
            Shot(At(new Vector3(3f, 6f, 0f), CameraShotCurve.Linear, 3 * StepSeconds), null)));

        for (int step = 0; step < 8; step++)
        {
            scene.Step();
            Vector3 expected = step < 3
                ? new Vector3(step, 0f, 0f)
                : new Vector3(3f, 2f * MathF.Min(step - 3, 3), 0f);
            AssertNear(expected, scene.Camera.LocalPosition, $"step {step}");
            Assert.Equal(Far, scene.Camera.KeptTarget);
        }
    }

    [Fact]
    public void ATrackPlay_TakesTheCameraOver_AndClearsTheKeptTarget()
    {
        using var scene = new Scene(withTrack: true);
        scene.Play(Sequence(
            Shot(At(new Vector3(1f, 2f, 3f)), At(Vector3.Zero), wait: false),
            new WaitCutsceneActionData { Seconds = 1f }));
        scene.Step();
        Assert.NotNull(scene.Camera.KeptTarget);

        CameraTrackTestRig.Track(scene.CameraEntity).Play();

        Assert.Null(scene.Camera.KeptTarget);
        Vector3 trackPose = scene.Camera.LocalPosition;
        Assert.Equal(10f, trackPose.X);
        scene.Step();
        scene.Step();
        Assert.Equal(trackPose, scene.Camera.LocalPosition);
        Assert.Null(scene.Camera.KeptTarget);
    }

    [Fact]
    public void AShotStopsATrackThatPlaysOnTheSameCamera()
    {
        using var scene = new Scene(withTrack: true);
        CameraTrackTestRig.Track(scene.CameraEntity).Play();
        Assert.True(CameraTrackTestRig.Track(scene.CameraEntity).IsPlaying);

        scene.Play(Shot(At(new Vector3(1f, 2f, 3f)), At(Vector3.Zero)));
        scene.Step();

        Assert.False(CameraTrackTestRig.Track(scene.CameraEntity).IsPlaying);
        Assert.Equal(new Vector3(1f, 2f, 3f), scene.Camera.LocalPosition);
    }

    [Theory]
    [InlineData(false, 0.2f)]
    [InlineData(true, 4f / 30f)]
    public void CutFromTrackToShotKeepsTheShotAnchorAtItsLogicStepAndTheNextTrackFollowsDrawing(bool clipAnchors, float expectedGap)
    {
        const double interval = 1d / StepsPerSecond;
        using var scene = new Scene(withTrack: true);
        var clock = new RenderInterpolationClock(interval, captureSkinnedPosesSynchronously: true);
        scene.Director.RenderInterpolationClock = clock;
        scene.Camera.AttachRenderInterpolation(clock);
        scene.Camera.SampleCameraTrackAtRenderTime = true;
        var producer = scene.World.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond, clipAnchors);
        producer.RenderInterpolationClock = clock;
        producer.Play(Asset(new PlayClipCutsceneActionData { EntityName = "Model", Clip = "Reach" }));
        var track = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Model", Bone = "Hand" };
        var offset = new Vector3(0f, 2f, 0f);
        scene.Play(Sequence(track,
            Shot(OnBone("Model", "Hand", offset, follow: true), At(Far), wait: false),
            new WaitCutsceneActionData { Seconds = 2f / StepsPerSecond }, track));
        var trackComponent = CameraTrackTestRig.Track(scene.CameraEntity);

        for (int step = 0; step < 9; step++)
        {
            Step(interval);
        }

        Assert.True(trackComponent.IsEnded);
        Step(interval);
        Assert.NotNull(scene.Camera.KeptTarget);
        Vector3 logicEye = scene.Camera.Position;
        clock.OpenRenderScope();
        try
        {
            Vector3 drawnShot = scene.Camera.Position;
            Assert.Equal(logicEye, drawnShot);
            Vector3 gap = drawnShot - offset - DrawnBone();
            AssertNear(new Vector3(expectedGap, 0f, 0f), gap, "shot cut at alpha 0");
        }
        finally
        {
            clock.CloseRenderScope();
        }

        for (int step = 0; trackComponent.PlayGeneration == 1 && step < 4; step++)
        {
            Step(interval);
        }

        Assert.Equal(2, trackComponent.PlayGeneration);
        Assert.Null(scene.Camera.KeptTarget);
        clock.OpenRenderScope();
        try
        {
            AssertNear(new Vector3(10f, 0f, 0f), scene.Camera.Position - DrawnBone(), "track cut at alpha 0");
        }
        finally
        {
            clock.CloseRenderScope();
        }

        void Step(double advance)
        {
            clock.Advance(advance);
            producer.Step();
            scene.Step();
            clock.Commit();
        }

        Vector3 DrawnBone()
        {
            Assert.True(scene.Mesh.TryGetDrawnJoint(1, out var joint));
            return Vector3.Transform(joint.Translation, scene.Mesh.WorldMatrixWithScale);
        }
    }

    [Fact]
    public void AnEasedShotTakesOverBeforeTheTracksFinalIntervalHasBeenPresented()
    {
        using var scene = new Scene(withTrack: true);
        var clock = new RenderInterpolationClock(0.125d);
        scene.Camera.AttachRenderInterpolation(clock);
        scene.Camera.SampleCameraTrackAtRenderTime = true;
        var track = CameraTrackTestRig.Track(scene.CameraEntity);
        track.Play();
        clock.Commit();
        clock.Advance(0.125d);
        track.Update(0.125f);
        clock.Commit();
        clock.Advance(0.125d);
        track.Update(0.25f);
        clock.Commit();
        Assert.True(track.IsEnded);

        var target = new Vector3(40f, 0f, 0f);
        scene.Play(Shot(At(target, CameraShotCurve.Ease, 1f), At(Far, CameraShotCurve.Ease, 1f)));
        scene.Step();
        clock.Advance(0.03125d);
        clock.OpenRenderScope();
        try
        {
            Assert.Equal(22.5f, scene.Camera.Position.X);
        }
        finally
        {
            clock.CloseRenderScope();
        }
        Assert.Equal(30f, scene.Camera.Position.X);
    }

    [Fact]
    public void ALostSource_KeepsTheLastValue_AndWritesOneWarning()
    {
        using var scene = new Scene();
        scene.Play(Sequence(
            Shot(OnBone("Model", null, new Vector3(0f, 1f, 0f), follow: true), At(Far), wait: false),
            new WaitCutsceneActionData { Seconds = 1f }));
        scene.Step();
        scene.Step();
        Vector3 last = scene.Camera.LocalPosition;
        AssertNear(ModelStart + new Vector3(0f, 1f, 0f), last, "followed");
        int before = Warnings.Messages.Count;

        scene.World.Entities.Remove(scene.Mesh.Owner!);
        for (int step = 0; step < 5; step++)
        {
            scene.Step();
            Assert.Equal(last, scene.Camera.LocalPosition);
        }

        Assert.Equal(1, Warnings.Messages.Skip(before).Count(message => message.Contains("cannot be read any more", StringComparison.Ordinal)));
    }

    [Fact]
    public void PlayParameters_ScaleTurnAndAddTheOffset_InThatOrder()
    {
        using var scene = new Scene();
        var eye = At(new Vector3(10f, 0f, 0f));
        eye.Offset = new Vector3(1f, 0f, 0f);
        eye.OffsetScaleParameters.AddRange(["sx", "sy", "sz"]);
        eye.OffsetTurnParameter = "turn";
        eye.OffsetAddParameters.AddRange(["ax", "ay", "az"]);
        var parameters = new Dictionary<string, float>
        {
            ["sx"] = 2f, ["sy"] = 1f, ["sz"] = 1f, ["turn"] = 90f, ["ax"] = 0f, ["ay"] = 0.5f, ["az"] = 0f,
        };

        scene.Director.Play(Asset(Shot(eye, At(Far))), new Dictionary<string, Entity>(), parameters);
        scene.Step();

        // (1,0,0) scaled to (2,0,0), turned 90 degrees about the up axis to (0,0,-2), plus (0,0.5,0).
        AssertNear(new Vector3(10f, 0.5f, -2f), scene.Camera.LocalPosition, "eye");
    }

    [Fact]
    public void AMissingPlayParameter_IsANamedError_AndStartsNothing()
    {
        using var scene = new Scene();
        var eye = At(Vector3.Zero);
        eye.OffsetTurnParameter = "turn";

        scene.Director.Play(Asset(Shot(eye, At(Far))), new Dictionary<string, Entity>(), new Dictionary<string, float>());

        CutsceneDebugSnapshot snapshot = scene.Director.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Invalid, snapshot.State);
        Assert.Contains(snapshot.ValidationMessages, message => message.Message.Contains("'turn'", StringComparison.Ordinal));
    }

    [Fact]
    public void AShotOfANewPlay_StartsFromTheTargetKeptByThePreviousPlay_AndThePreviousPlayKeepsItsLastPose()
    {
        using var scene = new Scene();
        scene.Play(Shot(At(new Vector3(0f, 0f, 5f)), At(Vector3.Zero)));
        scene.Step();

        // The play completed on its first step, and its last pose is still on the camera.
        Assert.Equal(CutsceneRuntimeState.Completed, scene.Director.GetDebugSnapshot().State);
        Assert.Equal(new Vector3(0f, 0f, 5f), scene.Camera.LocalPosition);
        Assert.Equal(Vector3.Zero, scene.Camera.KeptTarget);

        scene.Director.Play(Asset(Shot(null, At(new Vector3(10f, 0f, 0f), CameraShotCurve.Linear, 2 * StepSeconds))));
        float[] expected = [0f, 5f, 10f, 10f];
        for (int step = 0; step < expected.Length; step++)
        {
            scene.Step();
            Assert.Equal(new Vector3(expected[step], 0f, 0f), scene.Camera.KeptTarget);
            Assert.Equal(new Vector3(0f, 0f, 5f), scene.Camera.LocalPosition);
        }
    }

    [Fact]
    public void UnderTheDirectorOfTheWorld_TheShotIsPosedAtTheEndOfEachWorldUpdate()
    {
        using var scene = new Scene();
        scene.Camera.LocalPosition = Vector3.Zero;
        scene.World.CutsceneDirector.Play(Asset(Shot(At(new Vector3(4f, 0f, 0f), CameraShotCurve.Linear, 4 * StepSeconds), At(Far))));

        var frames = new List<float>();
        for (int frame = 1; frame <= 7; frame++)
        {
            scene.World.Update(FrameTime.FromElapsedTime(StepSeconds, frame));
            frames.Add(scene.Camera.LocalPosition.X);
        }

        Assert.Equal(4f, frames[^1]);
        Assert.Equal(0f, frames[0], 1e-5f);
        for (int index = 1; index < frames.Count; index++)
        {
            Assert.True(frames[index] >= frames[index - 1]);
        }

        Assert.Equal(Far, scene.Camera.KeptTarget);
    }

    [Fact]
    public void ACameraWithAParent_IsRefused_NamingTheEntity()
    {
        using var scene = new Scene();
        scene.Camera.Parent = scene.Mesh;

        scene.Play(Shot(At(Vector3.Zero), At(Far)));
        scene.Step();

        CutsceneDebugSnapshot snapshot = scene.Director.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("'Camera' has a parent", snapshot.ActiveActionStopReason ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public void ARelativeEye_IsTheFocusOfTheSamePassPlusItsOffset_WhileTheFocusSlidesToAMovingBone()
    {
        using var scene = new Scene();
        var offset = new Vector3(0.5f, 1f, 3f);
        var focus = OnBone("Model", "Hand", Vector3.Zero, follow: true);
        focus.Transition.Curve = CameraShotCurve.Linear;
        focus.Transition.Seconds = 20 * StepSeconds;
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new PlayClipCutsceneActionData { EntityName = "Model", Clip = "Reach", Wait = PlayClipWait.None });
        parallel.Actions.Add(new WaitCutsceneActionData { Seconds = 2f });
        parallel.Actions.Add(Shot(Relative(offset), focus));
        scene.Play(parallel);

        Vector3? first = null;
        for (int step = 0; step < 24; step++)
        {
            scene.Step();
            Vector3 centre = scene.Camera.KeptTarget!.Value;
            first ??= centre;
            AssertNear(centre + offset, scene.Camera.LocalPosition, $"step {step}");
        }

        AssertNear(scene.Bone(), scene.Camera.KeptTarget!.Value, "the focus reached the bone");
        Assert.True(Vector3.Distance(first!.Value, scene.Camera.KeptTarget!.Value) > 0.5f, "the focus moved");
    }

    [Fact]
    public void AFocusAndARelativeEyeReplacedOnTheSameStep_GoOnWithoutAStep()
    {
        using var scene = new Scene();
        var offset = new Vector3(0f, 1f, 3f);
        scene.Play(Sequence(
            Shot(Relative(offset), At(new Vector3(4f, 0f, 0f)), wait: false),
            new WaitCutsceneActionData { Seconds = 3 * StepSeconds },
            Shot(Relative(offset, curve: CameraShotCurve.Linear, seconds: 3 * StepSeconds), At(new Vector3(-4f, 2f, 0f), CameraShotCurve.Linear, 6 * StepSeconds))));

        for (int step = 0; step < 10; step++)
        {
            scene.Step();
            Vector3 focus = scene.Camera.KeptTarget!.Value;
            if (step <= 3 || step >= 6)
            {
                // At the step of the replacement the old eye was advanced around the old focus of that step, never around the
                // origin of the world, and the new eye starts from it.
                AssertNear(focus + offset, scene.Camera.LocalPosition, $"step {step}");
            }
        }

        AssertNear(new Vector3(-4f, 3f, 3f), scene.Camera.LocalPosition, "end");
    }

    [Fact]
    public void ARelativeEyeReplacedAloneWhileTheFocusSlides_StartsFromTheOldEyeOfTheSameStep()
    {
        using var scene = new Scene();
        scene.Camera.SetPositionAndTarget(new Vector3(0f, 0f, 10f), Vector3.Zero);
        var first = new Vector3(0f, 1f, 3f);
        var second = new Vector3(2f, 0f, 0f);
        scene.Play(Sequence(
            Shot(Relative(first), At(new Vector3(6f, 0f, 0f), CameraShotCurve.Linear, 6 * StepSeconds), wait: false),
            new WaitCutsceneActionData { Seconds = 3 * StepSeconds },
            Shot(Relative(second, curve: CameraShotCurve.Linear, seconds: 3 * StepSeconds), null)));

        for (int step = 0; step < 9; step++)
        {
            scene.Step();
            Vector3 focus = scene.Camera.KeptTarget!.Value;
            Assert.Equal(new Vector3(MathF.Min(step, 6), 0f, 0f), focus);
            if (step <= 3)
            {
                // Step 3 is the first of the new eye: it starts from the old eye around the focus of step 3, not of step 2.
                AssertNear(focus + first, scene.Camera.LocalPosition, $"step {step}");
            }
            else if (step >= 6)
            {
                AssertNear(focus + second, scene.Camera.LocalPosition, $"step {step}");
            }
        }
    }

    [Fact]
    public void AReadOnceRelativeEye_KeepsTheCentreOfItsFirstPose()
    {
        using var scene = new Scene();
        var offset = new Vector3(0f, 1f, 3f);
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new PlayClipCutsceneActionData { EntityName = "Model", Clip = "Reach", Wait = PlayClipWait.None });
        parallel.Actions.Add(new WaitCutsceneActionData { Seconds = 2f });
        parallel.Actions.Add(Shot(Relative(offset, follow: false), OnBone("Model", "Hand", Vector3.Zero, follow: true)));
        scene.Play(parallel);

        scene.Step();
        Vector3 held = scene.Bone() + offset;
        for (int step = 0; step < 6; step++)
        {
            AssertNear(held, scene.Camera.LocalPosition, $"step {step}");
            AssertNear(scene.Bone(), scene.Camera.KeptTarget!.Value, $"focus {step}");
            scene.Step();
        }

        Assert.True(scene.Bone().X > held.X + 0.5f, "the focus went on moving");
    }

    [Fact]
    public void ALostFocusSource_KeepsTheRelativeEyeStill_WithOneWarning()
    {
        using var scene = new Scene();
        var offset = new Vector3(0f, 1f, 3f);
        scene.Play(Sequence(
            Shot(Relative(offset), OnBone("Model", null, Vector3.Zero, follow: true), wait: false),
            new WaitCutsceneActionData { Seconds = 1f }));
        scene.Step();
        scene.Step();
        Vector3 last = scene.Camera.LocalPosition;
        AssertNear(ModelStart + offset, last, "followed");
        int before = Warnings.Messages.Count;

        scene.World.Entities.Remove(scene.Mesh.Owner!);
        for (int step = 0; step < 5; step++)
        {
            scene.Step();
            Assert.Equal(last, scene.Camera.LocalPosition);
            Assert.Equal(ModelStart, scene.Camera.KeptTarget);
        }

        Assert.Equal(1, Warnings.Messages.Skip(before).Count(message => message.Contains("cannot be read any more", StringComparison.Ordinal)));
    }

    [Fact]
    public void AnAnchorWithoutHeight_GivesTheEyeAHeightOfTheWorld()
    {
        using var scene = new Scene();
        var offset = new Vector3(0f, 1.5f, 3f);
        scene.Play(Sequence(
            Shot(null, At(Vector3.Zero)),
            Shot(Relative(offset, anchorHeight: false), At(new Vector3(2f, 5f, 0f), CameraShotCurve.Linear, 4 * StepSeconds))));

        float highest = 0f;
        for (int step = 0; step < 6; step++)
        {
            scene.Step();
            Vector3 focus = scene.Camera.KeptTarget!.Value;
            highest = MathF.Max(highest, focus.Y);
            AssertNear(new Vector3(focus.X, 1.5f, focus.Z + 3f), scene.Camera.LocalPosition, $"step {step}");
        }

        Assert.Equal(5f, highest, 1e-5f);
    }

    [Fact]
    public void ARelativeEyeWithoutAFocusOrAKeptTarget_FailsTheShot_NamingTheCamera()
    {
        using var scene = new Scene();
        Assert.Null(scene.Camera.KeptTarget);

        scene.Play(Shot(Relative(Vector3.One), null));
        scene.Step();

        CutsceneDebugSnapshot snapshot = scene.Director.GetDebugSnapshot();
        Assert.Equal(CutsceneRuntimeState.Failed, snapshot.State);
        Assert.Contains("the eye is relative to the focus, but camera 'Camera' has no focus", snapshot.ActiveActionStopReason ?? string.Empty, StringComparison.Ordinal);
    }

    private static void SetOrbit(CameraShotPointData point, float degrees = 0f, float radius = 0f, float height = 0f, float degreesPerSecond = 0f, float radiusPerSecond = 0f, float heightPerSecond = 0f, float seconds = 0f, bool holdAtEnd = false)
    {
        CameraShotOrbitData orbit = point.Orbit;
        orbit.Degrees = degrees;
        orbit.Radius = radius;
        orbit.Height = height;
        orbit.DegreesPerSecond = degreesPerSecond;
        orbit.RadiusPerSecond = radiusPerSecond;
        orbit.HeightPerSecond = heightPerSecond;
        orbit.Seconds = seconds;
        orbit.HoldAtEnd = holdAtEnd;
    }

    /// <summary>The orbit offset of ADR-0387 P5 and P6 with Y up, at <paramref name="u"/> seconds of the orbit.</summary>
    private static Vector3 OrbitAt(double u, double degrees, double degreesPerSecond, double radius, double radiusPerSecond, double height, double heightPerSecond)
    {
        double angle = (degrees + degreesPerSecond * u) * Math.PI / 180d;
        double r = radius + radiusPerSecond * u;
        return new Vector3((float)(r * Math.Sin(angle)), (float)(height + heightPerSecond * u), (float)(r * Math.Cos(angle)));
    }

    [Fact]
    public void AnOrbitedPointWhoseSourceIsLostAtItsFirstPose_KeepsTheLiveValueWithoutAStep()
    {
        using var scene = new Scene();
        // The point state is built directly: the action refuses a source that is not in the world when it starts.
        Entity gone = scene.Mesh.Owner!;
        scene.World.Entities.Remove(gone);
        var orbit = new CameraShotOrbitData { Radius = 2f, Height = 1f, DegreesPerSecond = 90f, Seconds = 1f };
        var sources = new[] { new CutsceneActionCoroutineFactory.SoundSource(gone, null, null, 0) };
        var point = new CameraShotPointState(scene.World, true, null, sources, true, false, true, Vector3.Up, new Vector3(0f, 0.5f, 0f), orbit, new CameraShotTransitionData(), "the eye anchor entity 'Model'", "Shots");
        Vector3 live = scene.Camera.LocalPosition;

        // ADR-0387 R3: the orbit offset of the first pass (0 degrees: (0, 1, 2), not zero) is not part of the kept anchor.
        point.Advance(scene.Director, scene.Camera, 1, StepSeconds);

        AssertNear(live, point.Current, "first pose");
    }

    [Fact]
    public void AnOrbitAroundAFixedPoint_FollowsTheFormulaAtEachStep_AndKeepsItsLastValueAfterItsDuration()
    {
        using var scene = new Scene();
        var centre = new Vector3(1f, 2f, 3f);
        var eye = At(centre);
        // 30 degrees per step for 15 steps: 0, 90 at step 3, 450 at the end; the radius goes from 2 to 1, the height from 1 to 2.
        SetOrbit(eye, radius: 2f, height: 1f, degreesPerSecond: 900f, radiusPerSecond: -2f, heightPerSecond: 2f, seconds: 0.5f);
        scene.Play(Sequence(Shot(eye, At(Far), wait: false), new WaitCutsceneActionData { Seconds = 1f }));

        for (int step = 0; step < 20; step++)
        {
            scene.Step();
            double u = Math.Min(step / (double)StepsPerSecond, 0.5);
            AssertNear(centre + OrbitAt(u, 0, 900, 2, -2, 1, 2), scene.Camera.LocalPosition, $"step {step}");
            if (step == 0)
            {
                AssertNear(centre + new Vector3(0f, 1f, 2f), scene.Camera.LocalPosition, "0 degrees is the +Z side");
            }
            else if (step == 3)
            {
                AssertNear(centre + new Vector3(1.8f, 1.2f, 0f), scene.Camera.LocalPosition, "90 degrees is the +X side");
            }
            else if (step >= 15)
            {
                AssertNear(centre + new Vector3(1f, 2f, 0f), scene.Camera.LocalPosition, $"450 degrees, held at step {step}");
            }
        }
    }

    [Fact]
    public void ARelativeEyeInOrbitWithoutAnchorHeight_TurnsAroundTheSlidingFocusAtAHeightOfTheWorld()
    {
        using var scene = new Scene();
        var eye = Relative(Vector3.Zero, anchorHeight: false);
        SetOrbit(eye, degrees: 30f, radius: 2f, height: 1.5f, degreesPerSecond: 270f, radiusPerSecond: 1f, seconds: 10 * StepSeconds);
        scene.Play(Sequence(
            Shot(null, At(Vector3.Zero)),
            Shot(eye, At(new Vector3(3f, 4f, -2f), CameraShotCurve.Linear, 10 * StepSeconds), wait: false),
            new WaitCutsceneActionData { Seconds = 1f }));

        float highest = 0f;
        for (int step = 0; step < 14; step++)
        {
            scene.Step();
            Vector3 focus = scene.Camera.KeptTarget!.Value;
            highest = MathF.Max(highest, focus.Y);
            double u = Math.Min(step / (double)StepsPerSecond, 10d / StepsPerSecond);
            Vector3 orbit = OrbitAt(u, 30, 270, 2, 1, 1.5, 0);
            AssertNear(new Vector3(focus.X + orbit.X, 1.5f, focus.Z + orbit.Z), scene.Camera.LocalPosition, $"step {step}");
        }

        Assert.Equal(4f, highest, 1e-5f);
    }

    [Fact]
    public void AnOrbitWhoseDurationIsNotAWholeNumberOfSteps_EndsOnTheStepOfItsRoundedDuration()
    {
        using var scene = new Scene();
        var eye = At(Vector3.Zero);
        // 0.11 s is 3.3 steps: the orbit ends on step 4, at 300 * 4 / 30 = 40 degrees, not at 33.
        SetOrbit(eye, radius: 2f, degreesPerSecond: 300f, seconds: 0.11f);
        scene.Play(Sequence(Shot(eye, At(Far), wait: false), new WaitCutsceneActionData { Seconds = 1f }));

        for (int step = 0; step < 8; step++)
        {
            scene.Step();
            double degrees = 300d * Math.Min(step, 4) / StepsPerSecond;
            AssertNear(OrbitAt(0, degrees, 0, 2, 0, 0, 0), scene.Camera.LocalPosition, $"step {step}");
        }

        AssertNear(OrbitAt(0, 40, 0, 2, 0, 0, 0), scene.Camera.LocalPosition, "end");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HoldAtEnd_StopsARelativeEyeWhereItIsWhenTheOrbitEnds_WhileTheFocusGoesOn(bool holdAtEnd)
    {
        using var scene = new Scene();
        var eye = Relative(Vector3.Zero, anchorHeight: false);
        SetOrbit(eye, radius: 2f, height: 1f, degreesPerSecond: 450f, seconds: 6 * StepSeconds, holdAtEnd: holdAtEnd);
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new PlayClipCutsceneActionData { EntityName = "Model", Clip = "Reach", Wait = PlayClipWait.None });
        parallel.Actions.Add(new WaitCutsceneActionData { Seconds = 2f });
        parallel.Actions.Add(Shot(eye, OnBone("Model", "Hand", Vector3.Zero, follow: true)));
        scene.Play(parallel);

        Vector3 atEnd = default;
        Vector3 focusAtEnd = default;
        for (int step = 0; step < 14; step++)
        {
            scene.Step();
            Vector3 focus = scene.Camera.KeptTarget!.Value;
            AssertNear(scene.Bone(), focus, $"focus {step}");
            Vector3 orbit = OrbitAt(Math.Min(step, 6) / (double)StepsPerSecond, 0, 450, 2, 0, 1, 0);
            Vector3 followed = new(focus.X + orbit.X, 1f, focus.Z + orbit.Z);
            if (step == 6)
            {
                atEnd = followed;
                focusAtEnd = focus;
            }

            AssertNear(holdAtEnd && step > 6 ? atEnd : followed, scene.Camera.LocalPosition, $"step {step}");
        }

        Assert.True(scene.Bone().X > focusAtEnd.X + 0.5f, "the focus went on moving");
    }

    [Fact]
    public void AShotThatWaits_EndsOnTheLastStepOfItsOrbit()
    {
        using var scene = new Scene();
        var eye = At(Vector3.Zero);
        SetOrbit(eye, radius: 2f, degreesPerSecond: 90f, seconds: 6 * StepSeconds);
        var next = new Vector3(5f, 0f, 0f);
        scene.Play(Sequence(Shot(eye, At(Far)), Shot(null, At(next))));

        for (int step = 0; step < 8; step++)
        {
            scene.Step();
            Assert.Equal(step < 6 ? Far : next, scene.Camera.KeptTarget);
        }
    }

    [Fact]
    public void TheOrbitFrame_IsTheWorldPlusZSideTurnedByTheRightHandRule_AboutAnyUpAxis()
    {
        AssertNear(new Vector3(0f, 1f, 2f), CameraShotPointState.OrbitOffset(Vector3.Up, 0, 2, 1), "Y up, 0 degrees");
        AssertNear(new Vector3(2f, 1f, 0f), CameraShotPointState.OrbitOffset(Vector3.Up, 90, 2, 1), "Y up, 90 degrees");
        AssertNear(new Vector3(2f, 1f, 0f), CameraShotPointState.OrbitOffset(Vector3.Up, 450, 2, 1), "Y up, 450 degrees");

        // Z up: +Z is the up axis, so 0 degrees is the +X side, and 90 degrees turns it to +Y (Z cross X).
        AssertNear(new Vector3(2f, 0f, 1f), CameraShotPointState.OrbitOffset(Vector3.UnitZ, 0, 2, 1), "Z up, 0 degrees");
        AssertNear(new Vector3(0f, 2f, 1f), CameraShotPointState.OrbitOffset(Vector3.UnitZ, 90, 2, 1), "Z up, 90 degrees");

        // The frame turns like offset_turn_degrees: a quaternion about the up axis.
        Vector3 turned = Vector3.Transform(new Vector3(0f, 0f, 2f), Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(37f)));
        AssertNear(turned + Vector3.Up, CameraShotPointState.OrbitOffset(Vector3.Up, 37, 2, 1), "same direction as offset_turn_degrees");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThePose_DoesNotAllocate(bool relativeEye)
    {
        using var scene = new Scene();
        var damped = relativeEye ? Relative(new Vector3(0f, 1f, 3f), anchorHeight: false) : At(new Vector3(8f, 0f, 0f));
        if (relativeEye)
        {
            SetOrbit(damped, degrees: 10f, radius: 2f, height: 1f, degreesPerSecond: 45f, radiusPerSecond: -0.01f, heightPerSecond: 0.01f, seconds: 50f, holdAtEnd: true);
        }

        damped.Transition.Curve = CameraShotCurve.Damp;
        damped.Transition.HalfLifeSeconds = 1f;
        var focus = new CameraShotPointData { Target = "Model", Follow = true };
        scene.Play(Sequence(Shot(damped, focus, wait: false), new WaitCutsceneActionData { Seconds = 100f }));
        for (int step = 0; step < 5; step++)
        {
            scene.Step();
        }

        long before = AllocationWindow.Start();
        for (int pass = 0; pass < 200; pass++)
        {
            scene.Director.PoseCameraShots(StepSeconds);
        }

        Assert.Equal(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
