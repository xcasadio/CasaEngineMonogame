using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Cutscenes.Serialization;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// The CameraShake action (ADR-0417 D3, D5): its format, its two clocks, its ends and its drawing. A sine of 2.5 cycles per second
/// at ten steps per second is 0, 1, 0, -1 at its successive steps. Runs in <see cref="ProjectEnvironmentCollection"/>: the asset
/// catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraShakeCutsceneActionTests : IDisposable
{
    private const int Rate = 10;
    private const float StepSeconds = 1f / Rate;

    private readonly CameraTrackTestRig _rig = new(CameraTrackTestRig.TrackJson([0, 1, 2]));
    private readonly Entity _entity;
    private readonly PerspectiveCameraComponent _camera;
    private long _frame;

    public CameraShakeCutsceneActionTests()
    {
        _entity = _rig.AddCamera(null, "Camera", string.Empty);
        _camera = CameraTrackTestRig.Camera(_entity);
    }

    public void Dispose() => _rig.Dispose();

    private World World => _rig.World;

    private CameraShakeSystem Shakes => World.RuntimeSystems.CameraShakes;

    private float ShakeHeight => _camera.ShakeOffset.Position.Y;

    // ---- format ----

    [Fact]
    public void EveryField_RoundTrips()
    {
        CameraShakeCutsceneActionData action = RoundTrip(new CameraShakeCutsceneActionData
        {
            EntityName = "$camera",
            Seconds = 0.8f,
            PositionAmplitude = new Vector3(0f, 0.3f, 0f),
            RotationAmplitudeDegrees = new Vector3(0f, 0f, 1.5f),
            Frequency = 12f,
            Waveform = CameraShakeWaveform.Sine,
            Seed = -7,
            FadeInSeconds = 0.05f,
            HalfLifeSeconds = 0.2f,
            FadeOutSeconds = 0.1f,
            Wait = false,
        });

        Assert.Empty(action.FormatErrors);
        Assert.Equal("$camera", action.EntityName);
        Assert.False(action.Wait);
        Assert.Equal(
            new CameraShakeSettings
            {
                Seconds = 0.8f,
                PositionAmplitude = new Vector3(0f, 0.3f, 0f),
                RotationAmplitudeDegrees = new Vector3(0f, 0f, 1.5f),
                Frequency = 12f,
                Waveform = CameraShakeWaveform.Sine,
                Seed = -7,
                FadeInSeconds = 0.05f,
                HalfLifeSeconds = 0.2f,
                FadeOutSeconds = 0.1f,
            },
            action.ToSettings());
    }

    [Fact]
    public void Defaults_AreNotWritten_AndReadBack()
    {
        JObject node = Save(Action(1f));
        Assert.Equal(["type", "entity", "seconds", "position_amplitude", "frequency", "waveform"], node.Properties().Select(property => property.Name).ToArray());

        CameraShakeCutsceneActionData action = Load("""{"type":"CameraShake","entity":"Camera","seconds":1,"position_amplitude":{"x":1,"y":0,"z":0},"frequency":4}""");
        Assert.Equal(CameraShakeWaveform.Noise, action.Waveform);
        Assert.Null(action.HalfLifeSeconds);
        Assert.True(action.Wait);
        Assert.True(Validate(action).IsValid);
    }

    [Theory]
    [InlineData("""{"seconds":1,"position_amplitude":{"x":1,"y":0,"z":0},"frequency":4}""", "entity")]
    [InlineData("""{"entity":"Camera","position_amplitude":{"x":1,"y":0,"z":0},"frequency":4}""", "CameraShake.seconds must be")]
    [InlineData("""{"entity":"Camera","seconds":"long","position_amplitude":{"x":1,"y":0,"z":0},"frequency":4}""", "seconds must be a number")]
    [InlineData("""{"entity":"Camera","seconds":1,"frequency":4}""", "position_amplitude or rotation_amplitude_degrees")]
    [InlineData("""{"entity":"Camera","seconds":1,"position_amplitude":[1,0,0],"frequency":4}""", "position_amplitude must be {")]
    [InlineData("""{"entity":"Camera","seconds":1,"position_amplitude":{"x":-1,"y":0,"z":0},"frequency":4}""", "position_amplitude must be three")]
    [InlineData("""{"entity":"Camera","seconds":1,"rotation_amplitude_degrees":{"x":0,"y":0,"z":-1},"frequency":4}""", "rotation_amplitude_degrees must be three")]
    [InlineData("""{"entity":"Camera","seconds":1,"position_amplitude":{"x":1,"y":0,"z":0}}""", "frequency must be")]
    [InlineData("""{"entity":"Camera","seconds":1,"position_amplitude":{"x":1,"y":0,"z":0},"frequency":4,"waveform":"square"}""", "waveform must be")]
    [InlineData("""{"entity":"Camera","seconds":1,"position_amplitude":{"x":1,"y":0,"z":0},"frequency":4,"seed":1.5}""", "seed must be an integer")]
    [InlineData("""{"entity":"Camera","seconds":1,"position_amplitude":{"x":1,"y":0,"z":0},"frequency":4,"fade_in_seconds":-1}""", "fade_in_seconds must be")]
    [InlineData("""{"entity":"Camera","seconds":1,"position_amplitude":{"x":1,"y":0,"z":0},"frequency":4,"half_life_seconds":0}""", "half_life_seconds must be")]
    [InlineData("""{"entity":"Camera","seconds":1,"position_amplitude":{"x":1,"y":0,"z":0},"frequency":4,"fade_out_seconds":-1}""", "fade_out_seconds must be")]
    [InlineData("""{"entity":"Camera","seconds":1,"position_amplitude":{"x":1,"y":0,"z":0},"frequency":4,"fade_in_seconds":0.6,"fade_out_seconds":0.6}""", "must fit in seconds")]
    [InlineData("""{"entity":"Camera","seconds":1,"position_amplitude":{"x":1,"y":0,"z":0},"frequency":4,"wait":"no"}""", "wait must be true or false")]
    public void ABrokenRule_IsOneErrorThatNamesItsKey(string body, string expected)
    {
        JObject node = JObject.Parse(body);
        node.AddFirst(new JProperty("type", "CameraShake"));
        CutsceneValidationResult result = Validate(Load(node.ToString()));
        Assert.False(result.IsValid);
        Assert.Contains(expected, Assert.Single(result.Messages).Message, StringComparison.Ordinal);
    }

    // ---- the play ----

    [Fact]
    public void OnAGameDrivenClock_EachStepIsAtItsInstant_AndTheLastOneIsExactlyStill()
    {
        Matrix before = _camera.ViewMatrix;
        CutsceneDirector director = Play(Sequence(Action(0.4f), Event("after")));
        var after = new List<long>();
        director.EventRaised += (in CutsceneEventNotification notification) => after.Add(notification.ElapsedFrames);

        // 0, 1, 0, -1 then the end, on the step the next action runs.
        AssertHeights(director, 0f, 1f, 0f, -1f, 0f);
        Assert.Equal([4L], after);
        Assert.Equal(before, _camera.ViewMatrix);
        Assert.Equal(0, Shakes.Count);
    }

    [Fact]
    public void WithoutWait_TheSequenceGoesOn_AndTheShakeLasts()
    {
        CameraShakeCutsceneActionData action = Action(0.4f);
        action.Wait = false;
        CutsceneDirector director = Play(Sequence(action, Event("after"), Wait(2f)));
        long after = -1;
        director.EventRaised += (in CutsceneEventNotification notification) => after = notification.ElapsedFrames;

        AssertHeights(director, 0f, 1f, 0f, -1f, 0f);
        Assert.Equal(0L, after);
        Assert.Equal(0, Shakes.Count);
        Assert.True(director.IsPlaying);
    }

    [Fact]
    public void OnTheClockOfTheWorld_TheShakeFollowsTheTimeOfThePlay()
    {
        CutsceneDirector director = World.RuntimeSystems.CutsceneDirector;
        director.Play(Asset(Sequence(Action(0.4f), Wait(1f))));
        Update(0.05f);
        Assert.Equal(0f, ShakeHeight);
        Update(0.05f);
        Assert.Equal(MathF.Sin(MathHelper.TwoPi * 2.5f * 0.05f), ShakeHeight, 4);

        // A stopped time holds it: the play shows its instant again.
        Update(0f);
        Assert.Equal(1f, ShakeHeight, 4);
        Update(0f);
        Assert.Equal(1f, ShakeHeight, 4);

        Update(0.35f);
        Update(0.05f);
        Assert.Equal(0f, ShakeHeight);
        Assert.Equal(0, Shakes.Count);
        Assert.True(director.IsPlaying);
    }

    [Fact]
    public void OnTopOfAShotThatMoves_ThePositionIsThatOfTheShotAlone()
    {
        var alone = new List<Vector3>();
        CutsceneDirector director = Play(Shot());
        for (int step = 0; step < 6; step++)
        {
            director.Step();
            alone.Add(_camera.Position);
        }

        director.Stop();
        _camera.SetPositionAndTarget(Vector3.Zero, new Vector3(0f, 0f, -10f));
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(Shot());
        parallel.Actions.Add(Action(1f));
        director = Play(parallel);
        for (int step = 0; step < 6; step++)
        {
            director.Step();
            Assert.Equal(alone[step], _camera.Position);
            Assert.Equal(alone[step], RenderFrameFactory.From(_camera).UnshakenCameraPosition);
        }

        Assert.Equal(1f, ShakeHeight, 4);

        static CameraShotCutsceneActionData Shot()
        {
            var eye = new CameraShotPointData { Position = new Vector3(6f, 0f, 0f) };
            eye.Transition.Curve = CameraShotCurve.Linear;
            eye.Transition.Seconds = 0.6f;
            return new CameraShotCutsceneActionData { EntityName = "Camera", Eye = eye, Focus = new CameraShotPointData { Position = new Vector3(0f, 0f, -10f) } };
        }
    }

    [Fact]
    public void ACutOfTheCamera_DoesNotTouchTheShake()
    {
        CameraShakeCutsceneActionData action = Action(1f);
        action.Wait = false;
        var cut = new CameraShotCutsceneActionData
        {
            EntityName = "Camera",
            Eye = new CameraShotPointData { Position = new Vector3(50f, 0f, 0f) },
            Focus = new CameraShotPointData { Position = Vector3.Zero },
        };
        CutsceneDirector director = Play(Sequence(action, Wait(0.1f), cut, Wait(5f)));
        AssertHeights(director, 0f, 1f, 0f, -1f);
        Assert.Equal(new Vector3(50f, 0f, 0f), _camera.Position);
    }

    [Fact]
    public void Shakes_OfAPlayAndOfTheGame_AddUp()
    {
        CameraShakeSettings game = new() { Seconds = 10f, PositionAmplitude = Vector3.UnitX, Frequency = 2.5f, Waveform = CameraShakeWaveform.Sine };
        CameraShakeHandle handle = Shakes.Start(_camera, in game);
        CutsceneDirector director = Play(Action(1f));
        Update(0f);
        Update(0.1f);
        Heights(director, 2);
        Assert.Equal(1f, _camera.ShakeOffset.Position.X, 4);
        Assert.Equal(1f, _camera.ShakeOffset.Position.Y, 4);

        director.Stop();
        Assert.Equal(1f, _camera.ShakeOffset.Position.X, 4);
        Assert.Equal(0f, _camera.ShakeOffset.Position.Y);
        Assert.True(handle.IsValid);
    }

    // ---- ends ----

    [Fact]
    public void EveryEndOfThePlay_GivesTheViewBack()
    {
        Matrix before = _camera.ViewMatrix;
        CutsceneDirector stopped = Play(Action(5f));
        Heights(stopped, 2);
        Assert.NotEqual(before, _camera.ViewMatrix);
        stopped.Stop();
        AssertStill();

        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(Sequence(Wait(0.1f), new SetVisibleCutsceneActionData { EntityName = "Nobody", Visible = false }));
        parallel.Actions.Add(Action(5f));
        CutsceneDirector failed = Play(parallel);
        Heights(failed, 4);
        Assert.Equal(CutsceneRuntimeState.Failed, failed.GetDebugSnapshot().State);
        AssertStill();

        CutsceneDirector replaced = Play(Action(5f));
        Heights(replaced, 2);
        replaced.Play(Asset(Wait(1f)));
        AssertStill();

        CameraShakeCutsceneActionData left = Action(5f);
        left.Wait = false;
        CutsceneDirector completed = Play(Sequence(left, Wait(0.1f)));
        Heights(completed, 4);
        Assert.False(completed.IsPlaying);
        AssertStill();

        CutsceneDirector cleared = Play(Action(5f));
        Heights(cleared, 2);
        World.RuntimeSystems.Clear();
        AssertStill();

        void AssertStill()
        {
            Assert.Equal(before, _camera.ViewMatrix);
            Assert.Equal(0, Shakes.Count);
        }
    }

    [Fact]
    public void ACameraThatLeaves_EndsTheShake_AndNotThePlay()
    {
        CutsceneDirector director = Play(Sequence(Action(0.5f), Wait(5f)));
        Heights(director, 2);
        World.RemoveEntityImmediate(_entity);
        Update(0f);
        Heights(director, 6);
        Assert.True(_camera.ShakeOffset.IsZero);
        Assert.True(director.IsPlaying);
    }

    [Theory]
    [InlineData("Nobody", "CameraShake: entity 'Nobody' was not found in the world.")]
    [InlineData("Prop", "CameraShake: entity 'Prop' has no PerspectiveCameraComponent.")]
    public void WithoutAPerspectiveCamera_ThePlayFails_AndNamesTheEntity(string entity, string reason)
    {
        World.AddRuntimeEntityImmediate(new Entity { Name = "Prop", RootComponent = new TransformComponent() });
        CameraShakeCutsceneActionData action = Action(1f);
        action.EntityName = entity;
        CutsceneDirector director = Play(action);
        director.Step();
        Assert.Equal(CutsceneRuntimeState.Failed, director.GetDebugSnapshot().State);
        Assert.Equal(reason, director.GetDebugSnapshot().ActiveActionStopReason);
        Assert.Equal(0, Shakes.Count);
    }

    // ---- drawing ----

    [Fact]
    public void OnARenderClock_TheOffsetIsDrawnBetweenTheSteps_HeldWithThem_AndGoesBackToZero()
    {
        RenderInterpolationClock clock = World.RuntimeSystems.CreateRenderInterpolationClock(StepSeconds);
        clock.AdvancesWithWorld = false;
        clock.Commit();
        CutsceneDirector director = World.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.RenderInterpolationClock = clock;
        director.Play(Asset(Action(0.4f)));

        AssertStep(0f, 0f, 0f);
        AssertStep(0f, 0.5f, 1f);

        // The game holds the clock: nothing is committed, the last step stays.
        clock.Advance(3f);
        Assert.Equal(1f, DrawnHeight(), 4);
        Assert.Equal(1f, ShakeHeight, 4);
        AssertStep(1f, 0.5f, 0f);
        AssertStep(0f, -0.5f, -1f);

        // The play completes on this step: the way back is still drawn.
        AssertStep(-1f, -0.5f, 0f);
        Assert.Equal(0f, ShakeHeight);
        while (director.IsPlaying)
        {
            director.Step();
        }

        clock.Commit();
        Update(0f);
        Assert.Equal(0, Shakes.Count);
        Assert.Equal(0, clock.AttachedCount);

        void AssertStep(float before, float between, float after)
        {
            director.Step();
            clock.Commit();
            Update(0f);
            Assert.Equal(before, DrawnHeight(), 4);
            clock.Advance(clock.IntervalSeconds / 2d);
            Assert.Equal(between, DrawnHeight(), 4);
            clock.Advance(clock.IntervalSeconds / 2d);
            Assert.Equal(after, DrawnHeight(), 4);
        }

        float DrawnHeight()
        {
            clock.OpenRenderScope();
            float height = RenderFrameFactory.From(_camera).CameraPosition.Y;
            clock.CloseRenderScope();
            return height;
        }
    }

    [Fact]
    public void AStepOfAShakenPlay_AllocatesNothing()
    {
        CutsceneDirector director = Play(Action(50f));
        Heights(director, 5);
        long before = AllocationWindow.Start();
        for (int step = 0; step < 50; step++)
        {
            director.Step();
            _ = _camera.ViewMatrix;
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static CameraShakeCutsceneActionData Action(float seconds) => new()
    {
        EntityName = "Camera",
        Seconds = seconds,
        PositionAmplitude = Vector3.UnitY,
        Frequency = 2.5f,
        Waveform = CameraShakeWaveform.Sine,
    };

    private static WaitCutsceneActionData Wait(float seconds) => new() { Seconds = seconds };

    private static EventCutsceneActionData Event(string name) => new() { Name = name };

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static CutsceneAsset Asset(CutsceneActionData root) => new() { Name = "Shake", RootAction = root };

    private CutsceneDirector Play(CutsceneActionData root)
    {
        CutsceneDirector director = World.RuntimeSystems.CreateCutsceneDirector(Rate);
        director.Play(Asset(root));
        Assert.True(director.IsPlaying);
        return director;
    }

    private float[] Heights(CutsceneDirector director, int steps)
    {
        var heights = new float[steps];
        for (int step = 0; step < steps; step++)
        {
            director.Step();
            heights[step] = ShakeHeight;
        }

        return heights;
    }

    private void Update(float elapsed)
    {
        FrameTime frameTime = FrameTime.FromElapsedTime(elapsed, ++_frame);
        World.RuntimeSystems.Update(frameTime);
        World.RuntimeSystems.PoseCameraShots(frameTime);
    }

    private static JObject Save(CutsceneActionData action)
    {
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(new CutsceneAsset { Name = "shake", RootAction = action }, node);
        return (JObject)node["root_action"];
    }

    private static CameraShakeCutsceneActionData RoundTrip(CameraShakeCutsceneActionData action) => Load(Save(action).ToString());

    private static CameraShakeCutsceneActionData Load(string json)
        => Assert.IsType<CameraShakeCutsceneActionData>(AnimateTransformCutsceneActionTests.Load(json).RootAction);

    private static CutsceneValidationResult Validate(CutsceneActionData action)
        => new CutsceneAsset { Name = "shake", RootAction = action }.Validate();

    private void AssertHeights(CutsceneDirector director, params float[] expected)
    {
        float[] actual = Heights(director, expected.Length);
        for (int step = 0; step < expected.Length; step++)
        {
            Assert.Equal(expected[step], actual[step], 4);
        }
    }
}
