using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Tests.Application;
using CasaEngine.Tests.Audio;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.DebugTools;

/// <summary>The tools of time of the engine, and the sound of a paused game.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class TimeDebugToolsTests
{
    private sealed class Scene
    {
        private TimeSpan _total;

        public Scene(GameplayExecutionPolicy? policy = null)
        {
            // The loop of the editor policy updates the components of the list itself.
            Rig = new HeadlessGameRig(policy ?? GameplayExecutionPolicies.EditorFullGame);
            Backend = new FakeAudioBackend();
            var audio = new AudioSystemComponent(Rig.Game, Backend);
            Rig.Set(typeof(CasaEngineGame), "<AudioSystemComponent>k__BackingField", audio);
            Audio = audio.Service;
            Audio.ClipProvider = new FakeAudioClipProvider();
            Rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
            Frame();
        }

        public HeadlessGameRig Rig { get; }
        public FakeAudioBackend Backend { get; }
        public AudioService Audio { get; }
        public SimulationClock Clock => Rig.Game.SimulationClock;
        public DebugToolRegistry Tools => Rig.Game.DebugTools;

        public void Frame(double milliseconds = 20)
        {
            var elapsed = TimeSpan.FromMilliseconds(milliseconds);
            _total += elapsed;
            Rig.Update(new GameTime(_total, elapsed));
        }

        public DebugTool Tool(string id)
        {
            Assert.True(Tools.TryFind(id, out var tool), id);
            return tool;
        }

        public AudioVoiceHandle Play(string bus = AudioBusNames.Sfx)
            => Audio.PlayClip(new FakeAudioClip(), bus, AudioVoiceParameters.Default);

        public void StartSession() => Rig.Game.BeginGameSession(new HeadlessGameRig.StandInHost(HeadlessGameRig.NewView("Host")));
    }

    private static Scene InSession()
    {
        var scene = new Scene();
        scene.StartSession();
        return scene;
    }

    [Fact]
    public void ThePauseTool_FollowsTheClockAndTheClockFollowsIt()
    {
        var scene = InSession();
        var pause = scene.Tool("time.pause");

        Assert.True(scene.Tools.TrySet(pause, DebugToolValue.Toggle(true)).Succeeded);
        Assert.True(scene.Clock.IsPaused);

        scene.Clock.Resume();
        Assert.False(scene.Tools.Read(pause).AsBool());

        scene.Clock.Pause();
        Assert.True(scene.Tools.Read(pause).AsBool());
        Assert.True(scene.Tools.TrySet(pause, DebugToolValue.Toggle(false)).Succeeded);
        Assert.False(scene.Clock.IsPaused);
    }

    [Fact]
    public void TheStepTool_IsPendingUntilTheStepsAreRun()
    {
        var scene = InSession();
        var step = (DebugAction)scene.Tool("time.step");
        long frame = scene.Rig.Manager.LastFrameTime.FrameIndex;

        Assert.True(scene.Tools.TryRun(step, 3).Succeeded);
        Assert.True(scene.Clock.IsPaused);
        Assert.True(step.IsPending!());

        scene.Frame();
        scene.Frame();
        Assert.True(step.IsPending!());
        scene.Frame();
        Assert.False(step.IsPending!());
        Assert.Equal(frame + 3, scene.Rig.Manager.LastFrameTime.FrameIndex);

        Assert.Equal(600, step.MaximumCount);
        Assert.False(scene.Tools.TryRun(step, 601).Succeeded);
        Assert.Equal(0, scene.Clock.PendingSteps);
    }

    [Fact]
    public void TheSpeedTool_SlowsTheClockWithinItsBounds()
    {
        var scene = InSession();
        var speed = scene.Tool("time.speed");

        Assert.True(scene.Tools.TrySet(speed, DebugToolValue.Number(0.5f)).Succeeded);
        Assert.Equal(0.5f, scene.Clock.Speed);
        Assert.False(scene.Tools.TrySet(speed, DebugToolValue.Number(2f)).Succeeded);
        Assert.False(scene.Tools.TrySet(speed, DebugToolValue.Number(0.01f)).Succeeded);
        Assert.Equal(0.5f, scene.Tools.Read(speed).AsNumber());
    }

    [Fact]
    public void TheFrameTool_GivesTheFrameNumberOfTheGame()
    {
        var scene = InSession();
        scene.Frame();

        Assert.Equal(scene.Rig.Manager.LastFrameTime.FrameIndex.ToString(), scene.Tools.Read(scene.Tool("time.frame")).AsText());
    }

    [Fact]
    public void UnderTheEditorOutsideASession_TheToolsOfTimeAreNotAvailable()
    {
        var scene = new Scene();

        var result = scene.Tools.TrySet(scene.Tool("time.pause"), DebugToolValue.Toggle(true));

        Assert.False(result.Succeeded);
        Assert.Contains("session", result.Error);
        Assert.False(scene.Clock.IsPaused);
        Assert.False(scene.Tools.TryRun(scene.Tool("time.step")).Succeeded);
    }

    [Fact]
    public void InAGameAlone_TheToolsOfTimeAreAvailable()
    {
        var scene = new Scene(GameplayExecutionPolicies.Runtime);

        Assert.True(scene.Tools.TrySet(scene.Tool("time.pause"), DebugToolValue.Toggle(true)).Succeeded);
    }

    [Fact]
    public void Paused_TheSoundOfTheGameIsSilentAndAPreviewOfTheEditorPlays()
    {
        var scene = InSession();
        var voice = scene.Play();
        var preview = scene.Play(AudioBusNames.Editor);

        scene.Clock.Pause();
        var started = scene.Play();

        Assert.Equal(AudioVoiceState.Paused, scene.Backend.GetState(voice));
        Assert.Equal(AudioVoiceState.Paused, scene.Backend.GetState(started));
        Assert.Equal(AudioVoiceState.Playing, scene.Backend.GetState(preview));

        // A step leaves the sound suspended.
        scene.Clock.RequestSteps(1);
        scene.Frame();
        Assert.Equal(AudioVoiceState.Paused, scene.Backend.GetState(voice));

        scene.Clock.Resume();
        Assert.Equal(AudioVoiceState.Playing, scene.Backend.GetState(voice));
        Assert.Equal(AudioVoiceState.Playing, scene.Backend.GetState(started));
    }

    [Fact]
    public void InAGameAlone_NoBusKeepsPlayingWhilePaused()
    {
        var scene = new Scene(GameplayExecutionPolicies.Runtime);
        var voice = scene.Play(AudioBusNames.Editor);

        scene.Clock.Pause();

        Assert.Equal(AudioVoiceState.Paused, scene.Backend.GetState(voice));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PausedOrSlowed_AFadeOfAPreviewGoesAtItsNormalSpeed(bool paused)
    {
        var scene = InSession();
        var preview = scene.Play(AudioBusNames.Editor);
        if (paused)
        {
            scene.Clock.Pause();
        }
        else
        {
            scene.Clock.Speed = 0.05f;
        }

        scene.Audio.FadeVoice(preview, 0f, 1f);
        for (int i = 0; i < 25; i++)
        {
            scene.Frame();
        }

        // Half of the second has passed.
        Assert.Equal(0.5f, scene.Backend.GetParameters(preview).Volume, 0.001f);
    }
}
