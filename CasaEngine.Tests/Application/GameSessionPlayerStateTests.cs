using CasaEngine.EditorServices.Configuration;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Tests.Audio;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Media;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>What a session must not leave behind it: mutes, in the mixer and in the project.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameSessionPlayerStateTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("casa-session-state").FullName;
    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.EditorFullGame);
    private readonly HeadlessGameRig.StandInHost _host;
    private readonly bool _wasMuted = GameSettings.ProjectSettings.IsAudioMuted;

    public GameSessionPlayerStateTests()
    {
        var view = HeadlessGameRig.NewView("Main");
        _rig.Manager.ViewManager.Add(view);
        _rig.AddServices(new FakeAudioBackend());
        _host = new HeadlessGameRig.StandInHost(view);
        GameSettings.ProjectSettings.IsAudioMuted = false;
    }

    public void Dispose()
    {
        _rig.Game.EndGameSession();
        GameSettings.ProjectSettings.IsAudioMuted = _wasMuted;
        Directory.Delete(_root, true);
    }

    private AudioBus Bus(string name) => _rig.Game.AudioSystemComponent.Mixer.GetBus(name);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheMuteOfTheGame_LeavesNoTraceInTheSettings_NorInTheMixer(bool wasMuted)
    {
        var audio = _rig.Game.AudioSystemComponent;
        audio.IsMuted = wasMuted;
        _rig.Game.BeginGameSession(_host);

        audio.IsMuted = !wasMuted;
        _rig.Game.EndGameSession();

        Assert.Equal(wasMuted, audio.IsMuted);
        Assert.Equal(wasMuted, _rig.Context.ProjectSettings.IsAudioMuted);
        Assert.Equal(wasMuted, GameSettings.ProjectSettings.IsAudioMuted);

        string file = Path.Combine(_root, "project.json");
        ProjectSettingsJsonWriter.Save(file, GameSettings.ProjectSettings);
        Assert.Equal(wasMuted, File.ReadAllText(file).Contains("IsAudioMuted"));
    }

    [Fact]
    public void TheMuteOfAnyBus_AndOfTheMusicPlayer_IsAsBeforeTheSession()
    {
        Bus(AudioBusNames.Sfx).IsMuted = true;
        bool musicPlayer = MediaPlayer.IsMuted;
        _rig.Game.BeginGameSession(_host);

        Bus(AudioBusNames.Sfx).IsMuted = false;
        Bus(AudioBusNames.Music).IsMuted = true;
        MediaPlayer.IsMuted = !musicPlayer;
        _rig.Game.EndGameSession();

        Assert.True(Bus(AudioBusNames.Sfx).IsMuted);
        Assert.False(Bus(AudioBusNames.Music).IsMuted);
        Assert.Equal(musicPlayer, MediaPlayer.IsMuted);
    }
}
