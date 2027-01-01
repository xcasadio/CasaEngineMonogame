using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.ExceptionServices;

namespace CasaEngine.Processes;

/// <summary>
/// Starts a process without waiting without end for Windows to create it (ADR-0636): <see cref="Process.Start()"/> may
/// never return when Windows is stuck, and no time limit or cancellation given to the process has begun by then. The start
/// runs on a thread of its own. When it is given up, that thread cannot be freed: every later start is refused until it
/// returns, and a process it then gives is stopped. Only the start is bounded, not what the process does afterwards.
/// </summary>
public sealed class ProcessStarter
{
    /// <summary>How long a start is waited for.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    /// <summary>How long a start waits for one that was cancelled and has not returned, before it is refused.</summary>
    private static readonly TimeSpan CancelledStartGrace = TimeSpan.FromSeconds(2);

    /// <summary>How long to wait for a process that was forced to stop.</summary>
    public static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);

    private readonly Action<Process> _start;
    private readonly TimeSpan _timeout;
    private readonly object _lock = new();
    private readonly List<Attempt> _givenUp = [];

    /// <param name="start">Starts the process: <see cref="Process.Start()"/>, except in tests.</param>
    /// <param name="timeout">How long a start is waited for.</param>
    public ProcessStarter(Action<Process> start, TimeSpan timeout)
    {
        ArgumentNullException.ThrowIfNull(start);
        _start = start;
        _timeout = timeout;
    }

    /// <summary>The starter of this program: one, so that a stuck start is known to every caller.</summary>
    public static ProcessStarter Shared { get; } = new(static process => process.Start(), DefaultTimeout);

    /// <param name="prepare">Called before the start, to subscribe to the output of the process.</param>
    /// <returns>The started process, to be disposed by the caller.</returns>
    /// <exception cref="ProcessStartTimeoutException">Windows did not create the process in time, or still has not created an
    /// earlier one.</exception>
    /// <exception cref="OperationCanceledException">Cancelled before the process was there; none is left running.</exception>
    /// <exception cref="Win32Exception">Windows refused to start the program.</exception>
    public Process Start(ProcessStartInfo startInfo, CancellationToken cancellation = default, Action<Process>? prepare = null)
    {
        ArgumentNullException.ThrowIfNull(startInfo);
        cancellation.ThrowIfCancellationRequested();

        var name = Path.GetFileName(startInfo.FileName);
        WaitForTheGivenUpStarts(name, cancellation);

        var attempt = new Attempt(new Process { StartInfo = startInfo }, name);
        try
        {
            prepare?.Invoke(attempt.Process);

            // A background thread: a stuck one does not keep the program from ending.
            new Thread(() => Run(attempt)) { IsBackground = true, Name = "Process start" }.Start();
        }
        catch
        {
            attempt.Process.Dispose();
            throw;
        }

        try
        {
            attempt.Returned.Wait(_timeout, cancellation);
        }
        catch (OperationCanceledException)
        {
            // Seen below, once it is known whether the start has returned.
        }

        lock (_lock)
        {
            if (!attempt.HasReturned)
            {
                // The thread owns the process from here on.
                attempt.Cancelled = cancellation.IsCancellationRequested;
                _givenUp.Add(attempt);
                cancellation.ThrowIfCancellationRequested();
                var seconds = _timeout.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);
                throw new ProcessStartTimeoutException(
                    $"Windows did not finish creating the process '{name}' in {seconds} s: restart the PC.");
            }
        }

        if (attempt.Failure != null)
        {
            attempt.Process.Dispose();
            attempt.Failure.Throw();
        }

        if (cancellation.IsCancellationRequested)
        {
            Stop(attempt.Process);
            attempt.Process.Dispose();
            cancellation.ThrowIfCancellationRequested();
        }

        return attempt.Process;
    }

    // A cancelled start is most often Windows being a little slow: it is waited for a moment. One that is not back after the
    // time limit, cancelled or not, is a stuck Windows.
    private void WaitForTheGivenUpStarts(string name, CancellationToken cancellation)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            Attempt earlier;
            lock (_lock)
            {
                if (_givenUp.Count == 0)
                {
                    return;
                }

                earlier = _givenUp.Find(attempt => !attempt.Cancelled || attempt.Age.Elapsed >= _timeout) ?? _givenUp[0];
            }

            if (!earlier.Cancelled || earlier.Age.Elapsed >= _timeout)
            {
                throw new ProcessStartTimeoutException(
                    $"'{name}' is not started: Windows did not finish creating the process '{earlier.Name}' earlier. Restart the PC.");
            }

            var left = CancelledStartGrace - waited.Elapsed;
            if (left <= TimeSpan.Zero)
            {
                throw new ProcessStartTimeoutException(
                    $"'{name}' is not started: the start of '{earlier.Name}', which was cancelled, has not finished yet. Try again in a moment.");
            }

            var untilStuck = _timeout - earlier.Age.Elapsed;
            if (untilStuck < left)
            {
                left = untilStuck > TimeSpan.Zero ? untilStuck : TimeSpan.Zero;
            }

            // Set once the late process is stopped and the attempt is out of the list.
            earlier.Returned.Wait(left, cancellation);
        }
    }

    private void Run(Attempt attempt)
    {
        try
        {
            _start(attempt.Process);
        }
        catch (Exception exception)
        {
            // Given to the caller; on this thread it would end the program.
            attempt.Failure = ExceptionDispatchInfo.Capture(exception);
        }

        bool givenUp;
        lock (_lock)
        {
            attempt.HasReturned = true;
            givenUp = _givenUp.Contains(attempt);
        }

        if (givenUp)
        {
            if (attempt.Failure == null)
            {
                Stop(attempt.Process);
            }

            attempt.Process.Dispose();
            lock (_lock)
            {
                _givenUp.Remove(attempt);
            }
        }

        attempt.Returned.Set();
    }

    // That process alone, through its handle: never by name.
    private static void Stop(Process process)
    {
        try
        {
            process.Kill();
            process.WaitForExit(StopTimeout);
        }
        catch (Exception exception) when (exception is InvalidOperationException or Win32Exception)
        {
            // It has ended by itself.
        }
    }

    private sealed class Attempt(Process process, string name)
    {
        public Process Process { get; } = process;

        public string Name { get; } = name;

        // Not disposed: the thread of a given up start may set it at any later time.
        public ManualResetEventSlim Returned { get; } = new();

        public bool HasReturned { get; set; }

        /// <summary>Given up because the caller cancelled, not because the time limit was reached.</summary>
        public bool Cancelled { get; set; }

        /// <summary>Since the start was asked.</summary>
        public Stopwatch Age { get; } = Stopwatch.StartNew();

        public ExceptionDispatchInfo? Failure { get; set; }
    }
}
