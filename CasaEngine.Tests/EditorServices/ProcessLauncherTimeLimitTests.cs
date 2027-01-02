using System.Diagnostics;
using CasaEngine.Shaders;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

public class ProcessLauncherTimeLimitTests
{
    [Fact]
    public void AProgramThatDoesNotEnd_IsStoppedAtTheTimeLimit()
    {
        var waited = Stopwatch.StartNew();

        var error = Assert.Throws<TimeoutException>(() => ProcessLauncher.Run(
            "cmd.exe", "/c ping -n 30 127.0.0.1", out _, out _, runTimeout: TimeSpan.FromSeconds(1)));

        Assert.Contains("did not end in 1 s", error.Message);
        Assert.True(waited.Elapsed < TimeSpan.FromSeconds(20), waited.Elapsed.ToString());
    }
}
