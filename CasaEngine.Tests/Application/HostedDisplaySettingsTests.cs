using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Tests.Audio;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>The display settings of a game whose window belongs to a host: kept for the game, applied to nothing.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class HostedDisplaySettingsTests
{
    private static readonly DisplayRateSettings SlowRate = new(true, 30d);

    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.EditorFullGame);

    private ProjectSettings Project => _rig.Context.ProjectSettings;

    public HostedDisplaySettingsTests()
    {
        Project.DebugWidth = 1024;
        Project.DebugHeight = 600;
        Project.DebugIsFullScreen = false;
        Project.VSyncEnabled = true;
        var view = HeadlessGameRig.NewView("Main");
        _rig.Manager.ViewManager.Add(view);
        _rig.AddServices(new FakeAudioBackend());
        _rig.Game.BeginGameSession(new HeadlessGameRig.StandInHost(view));
    }

    private void AssertProjectUnchanged()
    {
        Assert.Equal((1024, 600, false, true), (Project.DebugWidth, Project.DebugHeight, Project.DebugIsFullScreen, Project.VSyncEnabled));
        Assert.Equal(new ProjectSettings().FixedStepsPerSecond, Project.FixedStepsPerSecond);
        Assert.Equal((640, 360), (_rig.Game.ScreenSizeWidth, _rig.Game.ScreenSizeHeight));
    }

    [Fact]
    public void TheFirstReading_GivesTheSettingsOfTheProject()
    {
        var settings = _rig.Game.GetDisplaySettings();

        Assert.Equal((1024, 600, false, true), (settings.Width, settings.Height, settings.IsFullScreen, settings.IsVSyncEnabled));
        Assert.NotNull(settings.Rate);
    }

    [Fact]
    public void ARequest_IsReadBack_AndChangesNothingElse()
    {
        var requested = new DisplaySettings(1280, 720, true, false, SlowRate);

        Assert.True(_rig.Game.ApplyDisplaySettings(requested));
        Assert.False(_rig.Game.ApplyDisplaySettings(requested));

        Assert.Equal(requested, _rig.Game.GetDisplaySettings());
        AssertProjectUnchanged();
    }

    [Fact]
    public void ARequestWithoutARate_KeepsTheOneTheGameAskedFor()
    {
        _rig.Game.ApplyDisplaySettings(new DisplaySettings(1280, 720, true, false, SlowRate));

        _rig.Game.ApplyDisplaySettings(new DisplaySettings(800, 600, false, false));

        Assert.Equal(new DisplaySettings(800, 600, false, false, SlowRate), _rig.Game.GetDisplaySettings());
    }

    [Fact]
    public void ARateTheLoopCannotRun_IsStillRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _rig.Game.ApplyDisplaySettings(new DisplaySettings(1280, 720, true, false, new DisplayRateSettings(true, 1d))));

        Assert.Equal(1024, _rig.Game.GetDisplaySettings().Width);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheFileOfThePlayer_KeepsWhatThePlayerChose(bool applyToGraphicsDevice)
    {
        string file = Path.Combine(Path.GetTempPath(), $"hosted-display-{Guid.NewGuid():N}.json");
        try
        {
            var chosen = new DisplaySettings(1920, 1080, true, false, SlowRate);
            _rig.Game.ApplyDisplaySettings(chosen);
            _rig.Game.SaveDisplaySettings(file);
            _rig.Game.ApplyDisplaySettings(new DisplaySettings(800, 600, false, true));

            Assert.Equal(chosen, _rig.Game.LoadDisplaySettings(file, applyToGraphicsDevice));

            Assert.Equal(chosen, _rig.Game.GetDisplaySettings());
            AssertProjectUnchanged();
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ANewSession_StartsAgainFromTheProject()
    {
        _rig.Game.ApplyDisplaySettings(new DisplaySettings(1280, 720, true, false));
        var host = _rig.Game.Host;
        _rig.Game.EndGameSession();

        _rig.Game.BeginGameSession(host);

        Assert.Equal(1024, _rig.Game.GetDisplaySettings().Width);
    }
}
