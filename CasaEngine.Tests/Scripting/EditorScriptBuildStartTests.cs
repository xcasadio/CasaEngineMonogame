using System.Diagnostics;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Processes;
using Xunit;

namespace CasaEngine.Tests.Scripting;

/// <summary>The start of the compiler of the scripts is bounded and can be cancelled (ADR-0636).</summary>
public sealed class EditorScriptBuildStartTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("casa-build-start-").FullName;
    private readonly ManualResetEventSlim _windowsMayCreate = new();

    private string Csproj => Path.Combine(_directory, "FixtureScripts.csproj");

    public EditorScriptBuildStartTests()
    {
        File.WriteAllText(Csproj, "<Project />");
    }

    public void Dispose()
    {
        _windowsMayCreate.Set();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    [Fact]
    public void AStartThatNeverReturns_FailsTheBuild_WithItsReason()
    {
        var result = Build(StuckStarter(TimeSpan.FromMilliseconds(200)), CancellationToken.None);

        Assert.False(result.Success);
        Assert.True(result.CompilerNotStarted);
        Assert.Contains("Windows did not finish creating the process", Assert.Single(result.Errors));
    }

    [Fact]
    public void ABuildCancelledWhileItStarts_IsGivenUp()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        Assert.ThrowsAny<OperationCanceledException>(() => Build(StuckStarter(TimeSpan.FromSeconds(30)), cancellation.Token));
    }

    // Closing the editor cancels: the compiler it started is stopped.
    [Fact]
    public async Task ACancelledBuild_StopsTheCompilerItStarted()
    {
        string compiler = Path.Combine(_directory, "slow.cmd");
        File.WriteAllText(compiler, "@echo off\r\nping -n 15 127.0.0.1 >nul\r\n");
        using var cancellation = new CancellationTokenSource();
        var started = new TaskCompletionSource<int>();

        var build = Task.Run(() => EditorScriptBuildService.BuildWithCompiler(
            compiler, Csproj, Path.Combine(_directory, "build-output"), cancellation: cancellation.Token,
            started: process => started.SetResult(process.Id)));
        int id = await started.Task.WaitAsync(TimeSpan.FromSeconds(30));
        using var process = Process.GetProcessById(id);
        cancellation.Cancel();

        Assert.True(process.WaitForExit(5000), "The compiler still runs.");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => build.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    private ProcessStarter StuckStarter(TimeSpan timeout)
        => new(_ => _windowsMayCreate.Wait(TimeSpan.FromSeconds(5)), timeout);

    private ScriptBuildResult Build(ProcessStarter starter, CancellationToken cancellation)
    {
        string compiler = Path.Combine(_directory, "compiler.cmd");
        File.WriteAllText(compiler, "@echo off\r\nexit /b 1\r\n");
        return EditorScriptBuildService.BuildWithCompiler(
            compiler, Csproj, Path.Combine(_directory, "build-output"), cancellation: cancellation, starter: starter);
    }
}
