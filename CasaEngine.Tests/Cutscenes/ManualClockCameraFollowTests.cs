using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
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
    private static readonly float[] PieceBase = [100f, 200f, 300f];

    private readonly ITestOutputHelper _log;

    public ManualClockCameraFollowTests(ITestOutputHelper log) => _log = log;

    /// <summary>A track at 30 keys per second: key f at (baseX + f, 2, 5 + f / 2), so each key of each piece is told apart.</summary>
    private static string TrackJson(int keyCount, float baseX)
    {
        var keys = string.Join(",", Enumerable.Range(0, keyCount).Select(frame => FormattableString.Invariant(
            $"{{\"frame\": {frame}, \"position\": [{baseX + frame}, 2, {5 + frame * 0.5f}], \"rotation\": [0, 0, 0, 1], \"field_of_view\": 0.8}}")));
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
    private static CutsceneActionData ModelActions(string entity)
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new PlayClipCutsceneActionData { EntityName = entity, Clip = "Reach", Wait = PlayClipWait.None });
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

    private sealed class Scene : IDisposable
    {
        private readonly CameraTrackTestRig _rig;
        private readonly CutsceneDirector _director;
        private readonly SkinnedMeshComponent _mesh;
        private readonly RenderInterpolationClock _clock;
        private long _frame;

        /// <param name="withClock">Attach the render interpolation clock: the director to the model, the test to the camera.</param>
        /// <param name="driven">The camera plays three pieces on the director of steps; else one track on the director of the world.</param>
        public Scene(bool withClock, bool driven)
        {
            _rig = new CameraTrackTestRig(driven ? TrackJson(1, 0f) : ConstantTrackJson(200));
            World world = _rig.World;
            _mesh = PlaySoundAtEntityCutsceneActionTests.AddSkinnedActor(world, "Model", ModelStart);
            CameraEntity = _rig.AddCamera(null, "Camera", driven ? string.Empty : CameraTrackTestRig.TrackName);
            Camera = CameraTrackTestRig.Camera(CameraEntity);

            _director = world.RuntimeSystems.CreateCutsceneDirector(StepsPerSecond);
            if (withClock)
            {
                _clock = world.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds);
                _clock.AdvancesWithWorld = false;
                _director.RenderInterpolationClock = _clock;
                Camera.AttachRenderInterpolation(_clock);
            }

            if (driven)
            {
                _rig.AddTrack("shot-1", TrackJson(PieceKeys[0], PieceBase[0]));
                _rig.AddTrack("shot-2", TrackJson(PieceKeys[1], PieceBase[1]));
                _rig.AddTrack("shot-3", TrackJson(PieceKeys[2], PieceBase[2]));

                // The branch of the camera comes first: it starts before the actions that pose the model.
                var pieces = new SequenceCutsceneActionData();
                for (var piece = 1; piece <= PieceKeys.Length; piece++)
                {
                    pieces.Actions.Add(new PlayCameraTrackCutsceneActionData { EntityName = "Camera", TrackName = $"shot-{piece}", FollowName = "Model", Bone = "Hand" });
                }

                var root = new ParallelCutsceneActionData();
                root.Actions.Add(pieces);
                root.Actions.Add(ModelActions("Model"));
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

        public void Dispose() => _rig.Dispose();

        /// <summary>One step of the director of the model, with the clock of the game around it when there is one.</summary>
        public void Step()
        {
            _clock?.Advance(StepSeconds);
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
    }
}
