using CasaEngine.Remote;
using Xunit;

namespace CasaEngine.Tests.Remote;

/// <summary>The log lines a game keeps for <c>logs.read</c>.</summary>
public sealed class DebugLogBufferTests
{
    private static DebugLogBuffer Filled(int count)
    {
        var buffer = new DebugLogBuffer();
        for (int i = 0; i < count; i++)
        {
            buffer.WriteInfo($"line {i}");
        }

        return buffer;
    }

    [Fact]
    public void WithoutACursor_TheLatestLinesAreRead_WithTheNextCursor()
    {
        var page = Filled(10).Read(null, 3);

        Assert.Equal(["line 7", "line 8", "line 9"], page.Entries.Select(line => line.Message));
        Assert.Equal(10, page.NextSequence);
        Assert.Equal(0, page.Lost);
    }

    [Fact]
    public void FromTheCursor_OnlyTheNewLinesAreRead_WithTheirLevel()
    {
        var buffer = Filled(3);
        long next = buffer.Read(null, 10).NextSequence;
        buffer.WriteError("broken");

        var line = Assert.Single(buffer.Read(next, 10).Entries);

        Assert.Equal((3L, "error", "broken"), (line.Sequence, line.Level, line.Message));
        Assert.Empty(buffer.Read(next + 1, 10).Entries);
    }

    [Fact]
    public void AFullBuffer_DropsTheOldestLines_AndSaysHowMany()
    {
        var page = Filled(DebugLogBuffer.Capacity + 5).Read(0, 2);

        Assert.Equal(5, page.Lost);
        Assert.Equal(["line 5", "line 6"], page.Entries.Select(line => line.Message));
        Assert.Equal(7, page.NextSequence);
    }

    [Fact]
    public void LongLines_AreCut_AndAPageStaysUnderItsSize()
    {
        var buffer = new DebugLogBuffer();
        for (int i = 0; i < 100; i++)
        {
            buffer.WriteInfo(new string('a', 5000));
        }

        var page = buffer.Read(0, 100);

        Assert.Equal(DebugLogBuffer.MaxMessageLength + 1, page.Entries[0].Message.Length);
        Assert.InRange(page.Entries.Sum(line => line.Message.Length), 1, DebugLogBuffer.MaxCharactersPerRead);
        Assert.Equal(page.Entries.Count, page.NextSequence);
    }
}
