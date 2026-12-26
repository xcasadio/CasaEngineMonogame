using CasaEngine.EditorServices.Configuration;
using CasaEngine.Engine;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>
/// The update and draw rate of the display settings (ADR-0349): its values, its file and project fields, and that settings
/// built without a rate keep the old file and leave the rate of the game alone.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class DisplayRateSettingsTests
{
    [Fact]
    public void TheDefaultRate_IsTheStepAGameHasToday()
    {
        var rate = new DisplayRateSettings(true, DisplayRateSettings.DefaultFixedStepsPerSecond);

        // The default TargetElapsedTime of a game: 1/60 s rounded to the tick.
        Assert.Equal(TimeSpan.FromTicks(166667), rate.FixedStep);
        Assert.Equal(0d, rate.MaxFramesPerSecond);
        Assert.Equal(60d, DisplayRateSettings.StepsPerSecond(rate.FixedStep), 3);
    }

    [Theory]
    [InlineData(120d, 83333L)]
    [InlineData(30d, 333333L)]
    [InlineData(144d, 69444L)]
    public void TheFixedStep_IsTheRateRoundedToTheTick(double stepsPerSecond, long ticks)
    {
        var rate = new DisplayRateSettings(true, stepsPerSecond);

        Assert.Equal(ticks, rate.FixedStep.Ticks);
        Assert.Equal(stepsPerSecond, DisplayRateSettings.StepsPerSecond(rate.FixedStep), 2);
    }

    [Theory]
    [InlineData(0d, 0d)]
    [InlineData(-60d, 0d)]
    [InlineData(double.NaN, 0d)]
    [InlineData(double.PositiveInfinity, 0d)]
    [InlineData(3e7, 0d)]
    [InlineData(60d, -1d)]
    [InlineData(60d, double.NaN)]
    [InlineData(60d, double.PositiveInfinity)]
    [InlineData(60d, 3e7)]
    public void AnInvalidRate_IsRefused(double fixedStepsPerSecond, double maxFramesPerSecond)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new DisplayRateSettings(false, fixedStepsPerSecond, maxFramesPerSecond));

    [Fact]
    public void DisplaySettings_WithoutARate_HaveNone_AndWithRateAndWithVSyncKeepTheRest()
    {
        var settings = new DisplaySettings(800, 600, false, true);
        Assert.Null(settings.Rate);

        var rate = new DisplayRateSettings(false, 60d, 75d);
        var withRate = settings.WithRate(rate);
        Assert.Equal(rate, withRate.Rate);
        Assert.Equal((800, 600, false, true), (withRate.Width, withRate.Height, withRate.IsFullScreen, withRate.IsVSyncEnabled));

        var withoutVSync = withRate.WithVSync(false);
        Assert.False(withoutVSync.IsVSyncEnabled);
        Assert.Equal(rate, withoutVSync.Rate);
    }

    [Fact]
    public void TheFile_RoundTripsTheRate()
    {
        using var directory = new TemporaryDirectory();
        string fileName = Path.Combine(directory.Path, "display.json");
        var rate = new DisplayRateSettings(true, 120d, 75d);

        DisplaySettingsPersistence.Save(fileName, new DisplaySettings(1280, 720, false, false, rate));
        var loaded = DisplaySettingsPersistence.Load(fileName, new DisplaySettings(640, 480, true, true, new DisplayRateSettings(false, 60d)));

        Assert.Equal(rate, loaded.Rate);
        Assert.Equal((1280, 720, false, false), (loaded.Width, loaded.Height, loaded.IsFullScreen, loaded.IsVSyncEnabled));
    }

    [Fact]
    public void SettingsWithoutARate_WriteTheOldFile_AndLoadedKeepTheRateOfTheFallback()
    {
        using var directory = new TemporaryDirectory();
        string fileName = Path.Combine(directory.Path, "display.json");

        DisplaySettingsPersistence.Save(fileName, new DisplaySettings(1280, 720, false, true));
        var document = JObject.Parse(File.ReadAllText(fileName));
        Assert.Equal(new[] { "Width", "Height", "IsFullScreen", "IsVSyncEnabled" }, document.Properties().Select(property => property.Name));

        var fallbackRate = new DisplayRateSettings(true, 30d);
        var loaded = DisplaySettingsPersistence.Load(fileName, new DisplaySettings(640, 480, false, true, fallbackRate));
        Assert.Equal(fallbackRate, loaded.Rate);
    }

    [Fact]
    public void AFileWithSomeRateFields_TakesTheOthersFromTheFallback()
    {
        using var directory = new TemporaryDirectory();
        string fileName = Path.Combine(directory.Path, "display.json");
        File.WriteAllText(fileName, "{ \"Width\": 800, \"Height\": 600, \"MaxFramesPerSecond\": 90 }");

        var loaded = DisplaySettingsPersistence.Load(fileName, new DisplaySettings(640, 480, false, true, new DisplayRateSettings(false, 120d)));
        Assert.Equal(new DisplayRateSettings(false, 120d, 90d), loaded.Rate);

        // Without a fallback rate, the missing fields are the default rate.
        var withoutFallbackRate = DisplaySettingsPersistence.Load(fileName, new DisplaySettings(640, 480, false, true));
        Assert.Equal(new DisplayRateSettings(false, 60d, 90d), withoutFallbackRate.Rate);
    }

    [Fact]
    public void AFileWithAnInvalidRate_LoadsTheFallback()
    {
        using var directory = new TemporaryDirectory();
        string fileName = Path.Combine(directory.Path, "display.json");
        File.WriteAllText(fileName, "{ \"Width\": 800, \"Height\": 600, \"FixedStepsPerSecond\": -5 }");
        var fallback = new DisplaySettings(640, 480, false, true, new DisplayRateSettings(true, 60d));

        var loaded = DisplaySettingsPersistence.Load(fileName, fallback);

        Assert.Equal(640, loaded.Width);
        Assert.Equal(fallback.Rate, loaded.Rate);
    }

    [Fact]
    public void TheProjectFile_RoundTripsTheRate_AndWritesNothingForTheDefault()
    {
        using var directory = new TemporaryDirectory();
        string fileName = Path.Combine(directory.Path, "Project.json");
        string previousProjectPath = EngineEnvironment.ProjectPath;
        var settings = GameSettings.ProjectSettings;
        var previous = (settings.FixedStepsPerSecond, settings.MaxFramesPerSecond);
        try
        {
            settings.FixedStepsPerSecond = DisplayRateSettings.DefaultFixedStepsPerSecond;
            settings.MaxFramesPerSecond = 0d;
            ProjectSettingsJsonWriter.Save(fileName);
            var document = JObject.Parse(File.ReadAllText(fileName));
            Assert.Null(document["FixedStepsPerSecond"]);
            Assert.Null(document["MaxFramesPerSecond"]);

            settings.FixedStepsPerSecond = 120d;
            settings.MaxFramesPerSecond = 75d;
            ProjectSettingsJsonWriter.Save(fileName);
            settings.FixedStepsPerSecond = 1d;
            settings.MaxFramesPerSecond = 1d;
            ProjectSettingsHelper.Load(fileName);
            Assert.Equal(120d, settings.FixedStepsPerSecond);
            Assert.Equal(75d, settings.MaxFramesPerSecond);
        }
        finally
        {
            (settings.FixedStepsPerSecond, settings.MaxFramesPerSecond) = previous;
            EngineEnvironment.ProjectPath = previousProjectPath;
        }
    }

    [Fact]
    public void AProjectFileWithoutTheRate_LoadsTheDefault_EvenAfterAProjectWithOne()
    {
        using var directory = new TemporaryDirectory();
        string withRate = Path.Combine(directory.Path, "WithRate.json");
        string plain = Path.Combine(directory.Path, "Plain.json");
        string previousProjectPath = EngineEnvironment.ProjectPath;
        var settings = GameSettings.ProjectSettings;
        var previous = (settings.FixedStepsPerSecond, settings.MaxFramesPerSecond);
        try
        {
            settings.FixedStepsPerSecond = DisplayRateSettings.DefaultFixedStepsPerSecond;
            settings.MaxFramesPerSecond = 0d;
            ProjectSettingsJsonWriter.Save(plain);
            settings.FixedStepsPerSecond = 30d;
            settings.MaxFramesPerSecond = 50d;
            ProjectSettingsJsonWriter.Save(withRate);

            ProjectSettingsHelper.Load(withRate);
            ProjectSettingsHelper.Load(plain);

            Assert.Equal(DisplayRateSettings.DefaultFixedStepsPerSecond, settings.FixedStepsPerSecond);
            Assert.Equal(0d, settings.MaxFramesPerSecond);
        }
        finally
        {
            (settings.FixedStepsPerSecond, settings.MaxFramesPerSecond) = previous;
            EngineEnvironment.ProjectPath = previousProjectPath;
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "casa-rate-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
