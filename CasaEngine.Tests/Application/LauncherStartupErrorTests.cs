using Xunit;

namespace CasaEngine.Tests.Application;

public sealed class LauncherStartupErrorTests
{
    [Fact]
    public void APlayerSeesTheDialog()
    {
        Assert.True(LauncherStartupError.ShowsDialog(_ => null!));
    }

    [Theory]
    [InlineData("CASAENGINE_NO_ERROR_DIALOG", "1")]
    [InlineData("CASAENGINE_LOG_FILE", @"E:\trial\log.txt")]
    [InlineData("CASAENGINE_DEBUG_REMOTE", "1")]
    public void AnUnattendedLaunchIsNeverHeld(string variable, string value)
    {
        Assert.False(LauncherStartupError.ShowsDialog(name => name == variable ? value : null!));
    }

    [Fact]
    public void TheMessageNamesTheLogFile()
    {
        Assert.Contains(@"C:\Logs\log.txt", LauncherStartupError.Failed(@"C:\Logs\log.txt"));
        Assert.Contains(@"C:\Logs\log.txt", LauncherStartupError.NoGame(@"C:\Logs\log.txt"));
    }

    [Fact]
    public void WithoutALogFileTheMessageSaysSo()
    {
        Assert.Contains("No log file", LauncherStartupError.Failed(null!));
    }
}
