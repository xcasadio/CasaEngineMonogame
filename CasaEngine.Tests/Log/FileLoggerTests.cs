using System.Diagnostics;
using System.Text;
using CasaEngine.Core.Logging;
using Xunit;

namespace CasaEngine.Tests.Log;

/// <summary>The log never stops the game: a file that cannot be created or written leaves the logger silent.</summary>
public sealed class FileLoggerTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "casaengine-log-" + Guid.NewGuid().ToString("N"));

    public FileLoggerTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void AMissingFolderIsCreated()
    {
        var path = Path.Combine(_folder, "Game", "Logs", "log.txt");

        var logger = new FileLogger(path);
        logger.WriteInfo("hello");
        logger.Close();

        Assert.Contains("[Info] hello", File.ReadAllText(path));
    }

    [Fact]
    public void AFileAlreadyTakenLeavesTheLoggerSilent()
    {
        var path = Path.Combine(_folder, "log.txt");
        using var holder = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);

        var logger = new FileLogger(path);
        logger.WriteInfo("hello");
        logger.Close();
    }

    [Fact]
    public void APathThatIsAFolderLeavesTheLoggerSilent()
    {
        var logger = new FileLogger(_folder);
        logger.WriteError("hello");
        logger.Close();
    }

    [Fact]
    public void AFailedWriteStopsTheLogWithOneMessage()
    {
        var writer = new FailingWriter();
        var messages = new MessageListener();
        Trace.Listeners.Add(messages);
        try
        {
            var logger = new FileLogger(writer);
            logger.WriteInfo("first");
            logger.WriteInfo("second");
            logger.Close();
        }
        finally
        {
            Trace.Listeners.Remove(messages);
        }

        Assert.Equal(1, writer.Attempts);
        Assert.Single(messages.Lines, line => line.Contains("disk full"));
    }

    [Fact]
    public void LinesWrittenTogetherStayWhole()
    {
        const int linesPerThread = 500;
        var writer = new SlowWriter();
        var logger = new FileLogger(writer);

        var threads = new[] { 'a', 'b' }
            .Select(letter => new Thread(() =>
            {
                for (var i = 0; i < linesPerThread; i++)
                {
                    logger.WriteInfo(new string(letter, 40));
                }
            }))
            .ToArray();
        foreach (var thread in threads)
        {
            thread.Start();
        }

        foreach (var thread in threads)
        {
            thread.Join();
        }

        var lines = writer.Text.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2 * linesPerThread, lines.Length);
        Assert.All(lines, line => Assert.Matches("^[^ab]*\\[Info\\] (a{40}|b{40})$", line));
    }

    [Fact]
    public void AFullLogStopsWithALineThatSaysSo()
    {
        var writer = new StringWriter();
        var logger = new FileLogger(writer, maxCharacters: 200);

        for (var i = 0; i < 100; i++)
        {
            logger.WriteWarning("repeated each frame");
        }

        var lines = writer.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.True(writer.ToString().Length < 400);
        Assert.Contains("the log is full", lines[^1]);
        Assert.Single(lines, line => line.Contains("the log is full"));
    }

    [Fact]
    public void WritingAfterCloseDoesNothing()
    {
        var logger = new FileLogger(Path.Combine(_folder, "log.txt"));
        logger.Close();

        logger.WriteInfo("late");
        logger.Close();
    }

    private sealed class FailingWriter : TextWriter
    {
        public int Attempts { get; private set; }

        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(string? value)
        {
            Attempts++;
            throw new IOException("disk full");
        }

        protected override void Dispose(bool disposing) => throw new IOException("disk full");
    }

    // Copies one character at a time and yields, so that two unguarded writers mix their lines.
    private sealed class SlowWriter : TextWriter
    {
        private readonly StringBuilder _text = new();

        public string Text => _text.ToString();

        public override Encoding Encoding => Encoding.UTF8;

        public override void Write(string? value)
        {
            foreach (var character in value!)
            {
                lock (_text)
                {
                    _text.Append(character);
                }

                Thread.Yield();
            }
        }
    }

    private sealed class MessageListener : TraceListener
    {
        public List<string> Lines { get; } = [];

        public override void Write(string? message)
        {
        }

        public override void WriteLine(string? message) => Lines.Add(message ?? string.Empty);
    }
}
