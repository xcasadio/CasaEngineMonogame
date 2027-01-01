using System.ComponentModel;
using System.Diagnostics;
using CasaEngine.EditorServices.Publishing;
using CasaEngine.Processes;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// The bounded start of a process (ADR-0636), with a launcher that stands for a Windows that does not return: it waits for
/// <see cref="_windows"/> before it starts anything. The wait is bounded so that a start that is not, fails the test.
/// </summary>
public sealed class ProcessStarterTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(200);

    private readonly ManualResetEventSlim _windows = new();
    private readonly TaskCompletionSource<Process> _born = new();
    private int _calls;

    public void Dispose()
    {
        _windows.Set();
        if (_born.Task.IsCompletedSuccessfully && !_born.Task.Result.HasExited)
        {
            _born.Task.Result.Kill();
        }
    }

    // cmd.exe loops until it is stopped, and starts no process of its own.
    private static ProcessStartInfo Endless() => new("cmd.exe", "/d /c for /l %i in () do @rem")
    {
        UseShellExecute = false,
        CreateNoWindow = true,
    };

    private ProcessStarter Starter(TimeSpan timeout) => new(
        process =>
        {
            Interlocked.Increment(ref _calls);
            _windows.Wait(Patience);
            process.Start();
            _born.TrySetResult(Process.GetProcessById(process.Id));
        },
        timeout);

    [Fact]
    public void AStartThatDoesNotReturn_FailsAtTheTimeLimit_AndSaysWhatToDo()
    {
        var watch = Stopwatch.StartNew();

        var failure = Assert.Throws<ProcessStartTimeoutException>(() => Starter(Short).Start(Endless()));

        Assert.True(watch.Elapsed < Patience, $"{watch.Elapsed}");
        Assert.Contains("Windows did not finish creating the process 'cmd.exe'", failure.Message);
        Assert.Contains("restart the PC", failure.Message);
    }

    [Fact]
    public void Cancel_ActsWhileTheProcessIsStillBeingCreated()
    {
        using var cancellation = new CancellationTokenSource(Short);
        var watch = Stopwatch.StartNew();

        Assert.ThrowsAny<OperationCanceledException>(() => Starter(TimeSpan.FromSeconds(30)).Start(Endless(), cancellation.Token));

        Assert.True(watch.Elapsed < Patience, $"{watch.Elapsed}");
    }

    [Fact]
    public async Task AProcessBornLate_IsStopped()
    {
        Assert.Throws<ProcessStartTimeoutException>(() => Starter(Short).Start(Endless()));

        _windows.Set();
        Process born = await _born.Task.WaitAsync(Patience);

        Assert.True(born.WaitForExit(Patience));
    }

    [Fact]
    public async Task WhileAStartIsStuck_TheNextOnesAreRefused_AndNothingMoreIsAsked()
    {
        ProcessStarter starter = Starter(Short);
        Assert.Throws<ProcessStartTimeoutException>(() => starter.Start(Endless()));

        var refusal = Assert.Throws<ProcessStartTimeoutException>(() => starter.Start(Endless()));

        Assert.Equal(1, _calls);
        Assert.Contains("earlier", refusal.Message);

        // Windows answers: the next start is asked again.
        _windows.Set();
        Assert.True((await _born.Task.WaitAsync(Patience)).WaitForExit(Patience));
        using Process next = await StartOnceFreed(starter);
        next.Kill();
        Assert.Equal(2, _calls);
    }

    // The late process is seen to exit a moment before the start that bore it is over.
    private static async Task<Process> StartOnceFreed(ProcessStarter starter)
    {
        var watch = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                return starter.Start(Endless());
            }
            catch (ProcessStartTimeoutException) when (watch.Elapsed < Patience)
            {
                await Task.Delay(10);
            }
        }
    }

    [Fact]
    public void AStartThatWindowsRefuses_KeepsItsException_AndBlocksNothing()
    {
        ProcessStarter starter = new(static process => process.Start(), Patience);
        var missing = new ProcessStartInfo("no-such-program-0636.exe") { UseShellExecute = false };

        Assert.Throws<Win32Exception>(() => starter.Start(missing));
        Assert.Throws<Win32Exception>(() => starter.Start(missing));
    }

    [Fact]
    public async Task CancellingAPublication_ThatWaitsForAProcess_EndsIt()
    {
        ProcessStarter starter = Starter(TimeSpan.FromSeconds(30));
        var publication = new BackgroundPublication((_, _, cancellation) =>
        {
            starter.Start(Endless(), cancellation);
            return null!;
        });
        publication.Start(new GamePublishRequest("p", "o", "e", 0));
        var watch = Stopwatch.StartNew();
        while (Volatile.Read(ref _calls) == 0 && watch.Elapsed < Patience)
        {
            await Task.Delay(10);
        }

        publication.Cancel();
        watch.Restart();
        string? error = null;
        while (!publication.TryTakeResult(out _, out error) && watch.Elapsed < Patience)
        {
            await Task.Delay(10);
        }

        Assert.Equal("The publication was cancelled.", error);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"{watch.Elapsed}");
    }
}
