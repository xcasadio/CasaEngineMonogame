using CasaEngine.Framework.Audio;
using CasaEngine.Framework.SaveGames;
using CasaEngine.Framework.UserSettings;
using CasaEngine.Tests.Audio;
using Xunit;

namespace CasaEngine.Tests.UserSettings;

/// <summary>A setting that names <c>audio.output_mode</c> drives the output of the engine (ADR-0406).</summary>
public sealed class UserSettingTargetTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "CasaEngine-UserSettingTarget-" + Guid.NewGuid().ToString("N"));
    private readonly AudioService _audio = new(new FakeAudioBackend());

    public void Dispose()
    {
        _audio.Dispose();

        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private UserSettingsService Start(string defaultValue)
    {
        var asset = new UserSettingsAsset();
        asset.Add(UserSettingDefinition.Choice("audio.output", new[] { "stereo", "mono" }, defaultValue, "audio.output_mode"));
        asset.Add(UserSettingDefinition.Boolean("game.hints", true));
        var service = new UserSettingsService();
        service.Start(asset, new SaveGameFileStorage(_folder, UserFileKind.UserSettings), new UserSettingTargets(_audio));
        return service;
    }

    [Fact]
    public void TheTarget_TakesTheDefaultAtStartup_AndTheSavedValueAtTheNextOne()
    {
        var service = Start("mono");
        Assert.Equal(AudioOutputMode.Mono, _audio.OutputMode);

        service.SetValue("audio.output", "stereo");
        Assert.Equal(AudioOutputMode.Stereo, _audio.OutputMode);
        service.Save();
        _audio.OutputMode = AudioOutputMode.Mono;

        Start("mono");
        Assert.Equal(AudioOutputMode.Stereo, _audio.OutputMode);
    }

    [Fact]
    public void AChangeAResetAndAReload_ReachTheTarget_BeforeTheEvent()
    {
        var service = Start("stereo");
        service.Save();
        var seen = new List<AudioOutputMode>();
        service.SettingChanged += _ => seen.Add(_audio.OutputMode);

        service.SetValue("audio.output", "mono");
        service.Reset("audio.output");
        service.SetValue("audio.output", "mono");
        Assert.Equal(UserSettingsLoadStatus.Loaded, service.Reload());

        Assert.Equal(new[] { AudioOutputMode.Mono, AudioOutputMode.Stereo, AudioOutputMode.Mono, AudioOutputMode.Stereo }, seen);
    }

    [Fact]
    public void ARefusedFile_DoesNotReachTheTarget()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "settings.json"), """{ "settings": { "audio.output": "mono", "game.hints": 1 } }""");

        Start("stereo");

        Assert.Equal(AudioOutputMode.Stereo, _audio.OutputMode);
    }

    [Fact]
    public void WithoutAudio_TheSettingStillWorks()
    {
        var asset = new UserSettingsAsset();
        asset.Add(UserSettingDefinition.Choice("audio.output", new[] { "stereo", "mono" }, "stereo", "audio.output_mode"));
        var service = new UserSettingsService();
        service.Start(asset, null, new UserSettingTargets(null));

        service.SetValue("audio.output", "mono");

        Assert.Equal("mono", service.GetValue("audio.output"));
    }
}
