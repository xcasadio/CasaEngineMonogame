using Xunit;

namespace CasaEngine.Tests.Application;

/// <summary>
/// The demos turn vertical synchronisation off to measure frames. <c>CasaEngineGame.Initialize</c> reads the project file, which
/// sets every display setting again, so the option has to come after it. Running that start needs a graphics device, so the order
/// is read in the source of the demos.
/// </summary>
public class DemoFrameStatsOptionTests
{
    [Fact]
    public void TheFrameStatsOption_TurnsVerticalSyncOff_AfterTheProjectIsRead()
    {
        string source = File.ReadAllText(Path.Combine(RepositoryRoot(), "CasaEngine.Demos", "DemosGame.cs"));
        int projectRead = source.IndexOf("base.Initialize();", StringComparison.Ordinal);
        int verticalSyncOff = source.IndexOf("WithVSync(false), persistToProjectSettings: false)", StringComparison.Ordinal);

        Assert.True(projectRead >= 0, "DemosGame no longer calls base.Initialize().");
        Assert.True(verticalSyncOff > projectRead, "Vertical synchronisation must be turned off after base.Initialize().");
        Assert.DoesNotContain("ProjectSettings.VSyncEnabled", source);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "CasaEngine.MonoGame.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("The repository root is not found.");
    }
}
