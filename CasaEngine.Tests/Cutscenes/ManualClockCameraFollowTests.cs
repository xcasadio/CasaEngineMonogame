using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using Xunit.Abstractions;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The gate of ADR-0325: a camera that follows a bone of a model, on a director on a clock the game advances. The model, a
/// skinned mesh, is animated by a PlayClip ("Reach" moves its hand 4 units along X in a second, 0.133 per step at 30 steps per
/// second) and moved by a MoveBy (3 units along X in a second, 0.1 per step) of the same director, so the model travels 0.233
/// per step, and the camera plays three
/// pieces in a row (<c>track</c>, 8 + 10 + 8 keys at 30 keys per second), each following the hand (<c>follow</c>,
/// <c>bone</c>). The branch of the camera comes first in the Parallel, so it starts before the actions that pose the model.
/// At each step the camera must be at the key of the step plus the position of the hand posed by that same step. The witness
/// is the same scene with the camera played by the director of the world and the model stepped after the update of the world:
/// the camera then reads the hand of the previous step. Each is run without a render interpolation clock, and with one the test
/// attaches (the director attaches the model, the test the camera). Runs in <see cref="ProjectEnvironmentCollection"/>: the asset
/// catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ManualClockCameraFollowTests
{
    private const int StepsPerSecond = 30;
    private const float StepSeconds = 1f / StepsPerSecond;
    private const float Reach = 4f;
    private static readonly Vector3 RootOffset = new(3f, 0f, 0f);
    private static readonly double TravelPerStep = (RootOffset.X + Reach) * StepSeconds;
    private static readonly Vector3 ModelStart = new(0f, 0f, -4f);
    private static readonly Vector3 WitnessKey = new(0f, 2f, 5f);
    private static readonly int[] PieceKeys = [8, 10, 8];
    private static readonly float[] PieceBase = [10f, 40f, 70f];

    private readonly ITestOutputHelper _log;

    public ManualClockCameraFollowTests(ITestOutputHelper log) => _log = log;

    /// <summary>A track at 30 keys per second: key f at (baseX + f, 2, 5 + f / 2), so each key of each piece is told apart.</summary>
    private static string TrackJson(int keyCount, float baseX, int? opticalPiece = null)
    {
        string optics = opticalPiece is int piece
            ? FormattableString.Invariant($"\"field_of_view\": {0.55f + piece * 0.1f}, \"near_plane\": {0.5f + piece}, \"far_plane\": {100f + piece * 100f}")
            : "\"field_of_view\": 0.8";
        var keys = string.Join(",", Enumerable.Range(0, keyCount).Select(frame => FormattableString.Invariant(
            $"{{\"frame\": {frame}, \"position\": [{baseX + frame}, 2, {5 + frame * 0.5f}], \"rotation\": [0, 0, 0, 1], {optics}}}")));
        return $"{{\"frame_rate\": {{\"numerator\": {StepsPerSecond}, \"denominator\": 1}}, \"interpolation\": \"step\", \"keys\": [{keys}]}}";
    }

    /// <summary>A long track of one key repeated: the witness tells the followed position from it, whatever the frame.</summary>
    private static string ConstantTrackJson(int keyCount)
    {
        var keys = string.Join(",", Enumerable.Range(0, keyCount).Select(frame => FormattableString.Invariant(
            $"{{\"frame\": {frame}, \"position\": [{WitnessKey.X}, {WitnessKey.Y}, {WitnessKey.Z}], \"rotation\": [0, 0, 0, 1], \"field_of_view\": 0.8}}")));
        return $"{{\"frame_rate\": {{\"numerator\": {StepsPerSecond}, \"denominator\": 1}}, \"interpolation\": \"step\", \"keys\": [{keys}]}}";
    }

    private static Vector3 KeyOfStep(int step, out int piece)
    {
        for (piece = 0; piece < PieceKeys.Length; piece++)
        {
            if (step < PieceKeys[piece])
            {
                return new Vector3(PieceBase[piece] + step, 2f, 5f + step * 0.5f);
            }

            step -= PieceKeys[piece];
        }

        throw new ArgumentOutOfRangeException(nameof(step));
    }

    /// <summary>The model: the hand moves with the clip, and the root with the move, each at its own constant speed.</summary>
    private static CutsceneActionData ModelActions(string entity, string clip = "Reach")
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new PlayClipCutsceneActionData { EntityName = entity, Clip = clip, Wait = PlayClipWait.None });
        parallel.Actions.Add(new MoveByCutsceneActionData { EntityName = entity, Offset = RootOffset, Seconds = 1f });
        return parallel;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCameraOfADirectorOfSteps_IsTheKeyOfTheStepPlusTheBoneOfTheSameStep_ThroughThreePiecesWithNoStepLost(bool withClock)
    {
        using var scene = new Scene(withClock, driven: true);

        var steps = PieceKeys.Sum();
        var maxError = 0d;
        var maxModelError = 0d;
        for (var step = 0; step < steps; step++)
        {
            scene.Step();

            // The model, from its own constants: the root is at 0.1 per step, the hand at 0.133 per step on the middle of the step.
            var bone = scene.LogicBone();
            var expectedBone = ModelStart + RootOffset * (step * StepSeconds) + new Vector3(Reach * (step + 0.5f) * StepSeconds, 0f, 0f);
            maxModelError = Math.Max(maxModelError, (bone - expectedBone).Length());
            Assert.True((bone - expectedBone).Length() < 1e-4f, $"step {step}: the bone is at {bone}, expected {expectedBone}");

            // The camera: the key of this step of its piece plus the bone of this step.
            var key = KeyOfStep(step, out var piece);
            var error = (scene.Camera.LocalPosition - (key + bone)).Length();
            maxError = Math.Max(maxError, error);
            Assert.True(error < 1e-5f, $"step {step}: the camera is at {scene.Camera.LocalPosition}, expected {key + bone} (the key {key} and the bone {bone})");
            Assert.Equal(piece + 1, scene.Track.PlayGeneration);
        }

        _log.WriteLine($"Driven, {(withClock ? "with" : "without")} a render clock: {steps} steps over {PieceKeys.Length} pieces, the camera is at the key plus the bone of the same step, largest gap {maxError:E3}; the model is at its constants within {maxModelError:E3}.");
        Assert.True(scene.Track.IsPlaying || scene.Track.IsEnded);
        Assert.Equal(PieceKeys.Length, scene.Track.PlayGeneration);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheWitness_TheCameraOfTheWorldDirector_ShowsTheBoneOfThePreviousStep_WhenTheModelIsSteppedAfterTheWorldUpdate(bool withClock)
    {
        using var scene = new Scene(withClock, driven: false);

        // Step 0 of the model first: the camera needs a pose to follow when its action starts.
        scene.Step();
        var previousBone = scene.LogicBone();
        var worstGap = 0d;
        var frames = 0;
        var lagged = 0;
        for (var frame = 0; frame < 25; frame++)
        {
            scene.WorldUpdate();
            var followed = scene.Camera.LocalPosition - WitnessKey;
            scene.Step();
            var bone = scene.LogicBone();

            // The camera followed the bone as it was before this step of the model, and the model has moved since.
            Assert.True((followed - previousBone).Length() < 1e-4f, $"frame {frame}: the camera followed {followed}, the bone of the previous step was {previousBone}");
            var gap = (followed - bone).Length();
            worstGap = Math.Max(worstGap, gap);
            frames++;
            if (gap > TravelPerStep * 0.9)
            {
                lagged++;
            }

            previousBone = bone;
        }

        _log.WriteLine($"Witness, {(withClock ? "with" : "without")} a render clock: the camera of the world director shows the bone of the previous step on {lagged} of {frames} updates, a gap of {worstGap:G6} units (the model travels {TravelPerStep:G6} per step).");
        Assert.True(lagged >= 1, "The witness must show a lag on at least one update.");
        Assert.True(worstGap > TravelPerStep * 0.9, $"The gap of the witness is {worstGap}.");
    }

    [Fact]
    public void DrivenPiecesFollowTheDrawnJointAcrossCatchUpAndCutsWithoutChangingTheLogicTrace()
    {
        Assert.Equal(Run(sample: false), Run(sample: true));

        (Vector3 Eye, Vector3 Bone, float ClipTime, int Events, int Generation, bool Ended, int CutsceneEnds)[] Run(bool sample)
        {
            using var scene = new Scene(withClock: true, driven: true, rotating: true);
            scene.Camera.SampleCameraTrackAtRenderTime = sample;
            int steps = PieceKeys.Sum();
            var trace = new (Vector3, Vector3, float, int, int, bool, int)[35];
            for (int step = 0; step < trace.Length; step++)
            {
                scene.Step();
                var logic = (Eye: scene.Camera.Position, Bone: scene.LogicBone(), scene.Mesh.AnimationTimeSeconds,
                    scene.AnimationEvents, scene.Track.PlayGeneration, scene.Track.IsEnded, scene.CutsceneEnds);
                trace[step] = logic;
                if (!sample || step >= steps || step is 2 or 3)
                {
                    continue;
                }

                var key = KeyOfStep(step, out int piece);
                bool cut = step == 0 || step == PieceKeys[0] || step == PieceKeys[0] + PieceKeys[1];
                bool ended = step == PieceKeys[0] - 1 || step == PieceKeys[0] + PieceKeys[1] - 1 || step == steps - 1;
                Assert.Equal(piece + 1, scene.Track.PlayGeneration);
                Assert.Equal(ended, scene.Track.IsEnded);
                Assert.Equal(0f, scene.Clock.Alpha);

                for (int quarter = 0; quarter <= 4; quarter++)
                {
                    scene.Clock.OpenRenderScope();
                    try
                    {
                        Vector3 eye = scene.Camera.Position;
                        var palette = SkinnedMeshRenderPoseTests.GetRenderPose(scene.Mesh).SkinningPalette;
                        var joint = Matrix.Invert(scene.Mesh.SkeletonDefinition.GetInverseBindMatrix(1)) * palette[1];
                        var drawnBone = Vector3.Transform(joint.Translation, scene.Mesh.WorldMatrixWithScale);
                        Vector3 expectedKey = cut || quarter == 4 ? key : KeyOfStep(step - 1, out _);
                        if (ended && quarter == 0)
                        {
                            Assert.True(Vector3.Distance(logic.Bone, drawnBone) > 1e-3f);
                        }

                        var followed = eye - expectedKey;
                        Assert.True(Vector3.Distance(drawnBone, followed) <= 1e-5f,
                            $"step {step}, alpha {scene.Clock.Alpha}, ended {ended}: eye minus key {followed}, drawn bone {drawnBone}");
                        Assert.Equal(eye, scene.Camera.Position);
                        Assert.Equal(0.55f + piece * 0.1f, scene.Camera.FieldOfView);
                        Assert.Equal(0.5f + piece, scene.Camera.NearPlane);
                        Assert.Equal(100f + piece * 100f, scene.Camera.FarPlane);
                    }
                    finally
                    {
                        scene.Clock.CloseRenderScope();
                    }

                    if (quarter != 4)
                    {
                        scene.Clock.Advance(StepSeconds / 4d);
                    }
                }

                Assert.Equal(logic, (scene.Camera.Position, scene.LogicBone(), scene.Mesh.AnimationTimeSeconds,
                    scene.AnimationEvents, scene.Track.PlayGeneration, scene.Track.IsEnded, scene.CutsceneEnds));
            }

            Assert.Equal(1, scene.CutsceneEnds);
            Assert.Equal(1, scene.AnimationEvents);
            return trace;
        }
    }

    [Fact]
    public void DrivenFollowCommitsAndDrawingAllocateNothingAcrossTerminalIntervalsAndCuts()
    {
        using var scene = new Scene(withClock: true, driven: true, rotating: true);
        scene.Camera.SampleCameraTrackAtRenderTime = true;
        var follow = scene.PrepareFollow();
        Run();
        long before = AllocationWindow.Start();
        var (commitBytes, drawBytes, checksum) = Run();
        long cycleBytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, cycleBytes);
        Assert.Equal(0, commitBytes);
        Assert.Equal(0, drawBytes);
        Assert.True(checksum > 0f);

        (long CommitBytes, long DrawBytes, float Checksum) Run()
        {
            float sum = 0f;
            long commitBytes = 0;
            long drawBytes = 0;
            for (int cycle = 0; cycle < 1200; cycle++)
            {
                scene.Track.PlayDriven(null, follow);
                scene.Mesh.LocalPosition = ModelStart + new Vector3(cycle % 9, 0f, 0f);
                scene.Mesh.SeekAnimation(0f);
                scene.Track.PoseDriven(0, StepsPerSecond);
                scene.Track.ResetRenderInterpolation(scene.Clock);
                Commit();
                Draw();

                scene.Clock.Advance(StepSeconds);
                scene.Mesh.SeekAnimation(0.5f);
                scene.Track.PoseDriven(1, StepsPerSecond);
                Commit();
                scene.Clock.Advance(StepSeconds);
                scene.Mesh.SeekAnimation(cycle % 2 == 0 ? 0.75f : 1f);
                scene.Track.PoseDriven(2, StepsPerSecond);
                Commit();

                double fraction = (cycle % 4) * 0.25d;
                scene.Clock.Advance(StepSeconds * fraction);
                Draw();
                scene.Clock.Advance(StepSeconds * (1d - fraction));
            }

            return (commitBytes, drawBytes, sum);

            void Commit()
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                scene.Clock.Commit();
                commitBytes += GC.GetAllocatedBytesForCurrentThread() - before;
            }

            void Draw()
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                scene.Clock.OpenRenderScope();
                var view = RenderFrameFactory.From(scene.Camera);
                sum += view.CameraPosition.X + scene.Camera.Position.X + scene.Camera.ProjectionMatrix.M11;
                scene.Clock.CloseRenderScope();
                drawBytes += GC.GetAllocatedBytesForCurrentThread() - before;
            }
        }
    }

    private sealed class Scene : IDisposable
    {
        private readonly CameraTrackTestRig _rig;
        private readonly CutsceneDirector _director;
        private readonly SkinnedMeshComponent _mesh;
        private readonly RenderInterpolationClock _clock;
        private long _frame;

        /// <param name="withClock">Attach the render interpolation clock: the director to the model, the test to the camera.</param>
        /// <param name="driven">The camera plays three pieces on the director of steps; else one track on the director of the world.</param>
        public Scene(bool withClock, bool driven, bool rotating = false)
        {
            _rig = new CameraTrackTestRig(rotating ? TrackJson(3, 10f) : driven ? TrackJson(1, 0f) : ConstantTrackJson(200));
            World world = _rig.World;
            if (rotating)
            {
                _mesh = SkinnedMeshRenderPoseTests.CreateRotatingJointActor();
                _mesh.Owner.Name = "Model";
                _mesh.LocalPosition = ModelStart;
                world.Entities.Add(_mesh.Owner);
            }
            else
            {
                _mesh = PlaySoundAtEntityCutsceneActionTests.AddSkinnedActor(world, "Model", ModelStart);
            }

            CameraEntity = _rig.AddCamera(null, "Camera", driven && !rotating ? string.Empty : CameraTrackTestRig.TrackName);
            Camera = CameraTrackTestRig.Camera(CameraEntity);

            _director = world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
            if (withClock)
            {
                _clock = world.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds, captureSkinnedPosesSynchronously: rotating);
                _clock.AdvancesWithWorld = false;
                _director.RenderInterpolationClock = _clock;
                Camera.AttachRenderInterpolation(_clock);
            }

            if (driven)
            {
                // The branch of the camera comes first: it starts before the actions that pose the model.
                var pieces = new SequenceCutsceneActionData();
                for (int piece = 0; piece < PieceKeys.Length; piece++)
                {
                    string name = $"shot-{piece + 1}";
                    _rig.AddTrack(name, TrackJson(PieceKeys[piece], PieceBase[piece], rotating ? piece : null));
                    pieces.Actions.Add(new PlayCameraTrackCutsceneActionData
                    {
                        EntityName = "Camera", TrackName = name, FollowName = "Model", Bone = rotating ? "Child" : "Hand",
                    });
                }

                var root = new ParallelCutsceneActionData();
                root.Actions.Add(pieces);
                root.Actions.Add(ModelActions("Model", rotating ? "Turn" : "Reach"));
                _director.Ended += (_, _) => CutsceneEnds++;
                _mesh.AnimationEventTriggered += _ => AnimationEvents++;
                _director.Play(new CutsceneAsset { Name = "Driven", RootAction = root });
            }
            else
            {
                _director.Play(new CutsceneAsset { Name = "Model", RootAction = ModelActions("Model") });
                world.CutsceneDirector.Play(new CutsceneAsset
                {
                    Name = "Camera",
                    RootAction = new PlayCameraTrackCutsceneActionData { EntityName = "Camera", FollowName = "Model", Bone = "Hand" },
                });
            }
        }

        public Entity CameraEntity { get; }

        public PerspectiveCameraComponent Camera { get; }

        public CameraTrackComponent Track => CameraTrackTestRig.Track(CameraEntity);
        public SkinnedMeshComponent Mesh => _mesh;
        public RenderInterpolationClock Clock => _clock;
        public int AnimationEvents { get; private set; }
        public int CutsceneEnds { get; private set; }
        public ICameraTrackFollowSource PrepareFollow()
        {
            _director.Stop();
            _mesh.PlayAnimation("Turn", false);
            _mesh.AttachRenderInterpolation(_clock);
            Assert.True(CutsceneActionCoroutineFactory.TryGetCameraTrackFollow(_rig.World, _director,
                new PlayCameraTrackCutsceneActionData { FollowName = "Model", Bone = "Child" }, CameraEntity,
                out var follow, out var failure), failure);
            return follow;
        }

        public void Dispose() => _rig.Dispose();

        /// <summary>One step of the director of the model, with the clock of the game around it when there is one.</summary>
        public void Step()
        {
            if (_clock != null)
            {
                _clock.Advance(StepSeconds - Math.Min(StepSeconds, _clock.TimeSeconds - _lastCommit));
                _lastCommit = _clock.TimeSeconds;
            }
            _director.Step();
            _clock?.Commit();
        }

        /// <summary>One update of the world, which runs its director and updates its entities, the camera track included.</summary>
        public void WorldUpdate() => _rig.World.Update(FrameTime.FromElapsedTime(StepSeconds, ++_frame));

        /// <summary>The logic position of the hand, in the world, outside any render scope.</summary>
        public Vector3 LogicBone()
        {
            return Vector3.Transform(_mesh.CurrentModelPose!.GetTransform(1).Translation, _mesh.WorldMatrixWithScale);
        }

        private double _lastCommit;
    }
}
