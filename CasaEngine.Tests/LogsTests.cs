using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using Xunit;

namespace CasaEngine.Tests;

/// <summary>The loggers may change while another thread writes.</summary>
// The loggers are global: no other test may close them meanwhile.
[Collection(ProjectEnvironmentCollection.Name)]
public class LogsTests
{
    private sealed class Counting : ILogger
    {
        public int Errors;

        public void WriteError(string msg) => Interlocked.Increment(ref Errors);

        public void Close()
        {
        }

        public void WriteTrace(string msg)
        {
        }

        public void WriteDebug(string msg)
        {
        }

        public void WriteInfo(string msg)
        {
        }

        public void WriteWarning(string msg)
        {
        }
    }

    // Close detaches every logger, those of the tests running in parallel included: each test removes its own.
    [Fact]
    public void NoTest_ClosesTheLoggersOfTheWholeProcess()
    {
        string forbidden = nameof(Logs) + "." + nameof(Logs.Close) + "()";
        var root = Path.GetDirectoryName(ThisFile())!;

        var offenders = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(root, path).StartsWith("obj", StringComparison.Ordinal))
            .Where(path => File.ReadLines(path).Any(line => line.Contains(forbidden, StringComparison.Ordinal)))
            .Select(path => Path.GetRelativePath(root, path))
            .ToList();

        Assert.Empty(offenders);
    }

    private static string ThisFile([CallerFilePath] string path = "") => path;

    [Fact]
    public void ARemovedLogger_IsNotWrittenTo()
    {
        var logger = new Counting();
        Logs.AddLogger(logger);

        Logs.WriteError("first");
        Assert.True(Logs.RemoveLogger(logger));
        Logs.WriteError("second");

        Assert.Equal(1, logger.Errors);
        Assert.False(Logs.RemoveLogger(logger));
    }

    [Fact]
    public void LoggersAddedAndRemovedWhileAnotherThreadWrites_BreakNothing()
    {
        var steady = new Counting();
        Logs.AddLogger(steady);
        Exception? failure = null;
        var writer = new Thread(() =>
        {
            try
            {
                for (int index = 0; index < 20_000; index++)
                {
                    Logs.WriteError("written");
                }
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });

        try
        {
            writer.Start();
            while (writer.IsAlive)
            {
                var passing = new Counting();
                Logs.AddLogger(passing);
                Logs.RemoveLogger(passing);
            }

            writer.Join();
        }
        finally
        {
            Logs.RemoveLogger(steady);
        }

        Assert.Null(failure);
        Assert.Equal(20_000, steady.Errors);
    }

    [Fact]
    public void Writing_AllocatesNothing()
    {
        var logger = new Counting();
        Logs.AddLogger(logger);
        try
        {
            Logs.WriteError("warm up");
            long before = AllocationWindow.Start();
            Logs.WriteError("written");
            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }
    }
}
