using CasaEngine.Framework.Application;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.SaveGames;
using CasaEngine.Tests.Audio;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Media;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>What a session must not leave behind it: save games in the folder of the player, and mutes in the project.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameSessionPlayerStateTests : IDisposable
{
    private sealed class Data : ISaveGameData
    {
        public int LatestDataVersion => 1;

        public void Serialize(SaveGameArchive archive)
        {
        }
    }

    private readonly string _root = Directory.CreateTempSubdirectory("casa-session-saves").FullName;
    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.EditorFullGame);
    private readonly HeadlessGameRig.StandInHost _host;
    private readonly bool _wasMuted = GameSettings.ProjectSettings.IsAudioMuted;

    public GameSessionPlayerStateTests()
    {
        var view = HeadlessGameRig.NewView("Main");
        _rig.Manager.ViewManager.Add(view);
        _rig.AddServices(new FakeAudioBackend());
        _rig.Game.SessionSaveGames = new SaveGameService(new SaveGameFileStorage(() => _root, () => "MyGame"));
        _host = new HeadlessGameRig.StandInHost(view);
        GameSettings.ProjectSettings.IsAudioMuted = false;
    }

    public void Dispose()
    {
        _rig.Game.EndGameSession();
        GameSettings.ProjectSettings.IsAudioMuted = _wasMuted;
        Directory.Delete(_root, true);
    }

    private SaveGameService Saves => _rig.Game.SessionSaveGames;
    private string GameFolder => Path.Combine(_root, "MyGame", "SaveGames");
    private AudioBus Bus(string name) => _rig.Game.AudioSystemComponent.Mixer.GetBus(name);

    [Fact]
    public void WithoutASession_TheGameSavesInItsFolder()
        => Assert.Equal(GameFolder, Saves.ResolveFolderPath());

    [Fact]
    public void ASessionOfAHost_SavesInTheFolderTheHostGives_AndTheEndGivesTheFolderOfTheGameBack()
    {
        string hostFolder = Path.Combine(_root, "host");
        _rig.Game.BeginGameSession(_host, () => hostFolder);

        Assert.True(Saves.Save("slot", new Data(), SaveGameFormat.Json).IsSuccess);

        Assert.True(File.Exists(Path.Combine(hostFolder, "slot.sav")));
        Assert.False(Directory.Exists(GameFolder));
        _rig.Game.EndGameSession();
        Assert.Equal(GameFolder, Saves.ResolveFolderPath());
    }

    [Fact]
    public void TheNextSession_NeverWritesInTheFolderOfThePreviousOne()
    {
        string first = Path.Combine(_root, "first");
        string second = Path.Combine(_root, "second");
        _rig.Game.BeginGameSession(_host, () => first);
        Saves.Save("one", new Data(), SaveGameFormat.Json);
        _rig.Game.EndGameSession();

        _rig.Game.BeginGameSession(_host, () => second);
        Saves.Save("two", new Data(), SaveGameFormat.Json);

        Assert.Equal(["one.sav"], Directory.GetFiles(first).Select(Path.GetFileName));
        Assert.Equal(["two.sav"], Directory.GetFiles(second).Select(Path.GetFileName));
    }

    [Fact]
    public void TheGameInstance_StillSavesInTheSessionFolder_WhenItShutsDown()
    {
        string hostFolder = Path.Combine(_root, "host");
        _rig.Context.GameInstanceFactory = () => new SavingAtShutdown(() => Saves.Save("last", new Data(), SaveGameFormat.Json));
        _rig.Game.BeginGameSession(_host, () => hostFolder);
        _rig.Game.StartGameInstance(GameStartMode.FullGame, [], isInEditor: true);

        _rig.Game.EndGameSession();

        Assert.True(File.Exists(Path.Combine(hostFolder, "last.sav")));
        Assert.False(Directory.Exists(GameFolder));
    }

    private sealed class SavingAtShutdown(Action save) : GameInstance
    {
        protected internal override void OnShutdown() => save();
    }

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
        ProjectSettingsHelper.Save(file, GameSettings.ProjectSettings);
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
