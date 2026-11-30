using CasaEngine.Framework.Audio.Streaming;
using Xunit;

namespace CasaEngine.Tests.Audio;

public class BoundedReadStreamTests
{
    private const int Prefix = 37;
    private const int Suffix = 21;

    /// <summary>Synthetic container: garbage, a wav, garbage. The wav is returned apart for comparison.</summary>
    private static (byte[] Container, byte[] Wav) CreateContainer(int sampleCount = 100)
    {
        var wav = WavBuilder.CreatePcm16(sampleRate: 22050, channelCount: 2, sampleCount: sampleCount);
        var container = new byte[Prefix + wav.Length + Suffix];
        Array.Fill(container, (byte)0xEE);
        wav.CopyTo(container, Prefix);
        return (container, wav);
    }

    [Fact]
    public void WavStreamReader_ReadsAWavStoredAtANonZeroOffset()
    {
        var (container, wav) = CreateContainer();
        var direct = new MemoryStream(wav);
        using var expected = new WavStreamReader(direct);

        using var view = new BoundedReadStream(new MemoryStream(container), Prefix, wav.Length, leaveOpen: false);
        using var reader = new WavStreamReader(view);

        Assert.Equal(expected.Format.SampleRate, reader.Format.SampleRate);
        Assert.Equal(expected.Format.ChannelCount, reader.Format.ChannelCount);
        Assert.Equal(expected.Format.DataOffset, reader.Format.DataOffset);
        Assert.Equal(expected.Format.DataLength, reader.Format.DataLength);

        var expectedBytes = new byte[expected.Format.DataLength];
        var actualBytes = new byte[reader.Format.DataLength];
        Assert.Equal(expectedBytes.Length, expected.Read(expectedBytes, 0, expectedBytes.Length));
        Assert.Equal(actualBytes.Length, reader.Read(actualBytes, 0, actualBytes.Length));
        Assert.Equal(expectedBytes, actualBytes);
    }

    [Fact]
    public void WavStreamReader_ExactEndOfData_StopsBeforeTheBytesThatFollowTheRange()
    {
        var (container, wav) = CreateContainer(sampleCount: 10);
        using var view = new BoundedReadStream(new MemoryStream(container), Prefix, wav.Length);
        using var reader = new WavStreamReader(view, ownsStream: false);

        var buffer = new byte[4096];
        var total = 0;
        int read;
        while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
        }

        Assert.Equal(10 * 2 * 2, total);
        Assert.True(reader.IsEndOfStream);
    }

    [Fact]
    public void WavStreamReader_SeekToSampleAndRewind_UseTheStartOfTheRange()
    {
        var (container, wav) = CreateContainer();
        using var view = new BoundedReadStream(new MemoryStream(container), Prefix, wav.Length);
        using var reader = new WavStreamReader(view, ownsStream: false);

        var first = new byte[8];
        reader.Read(first, 0, first.Length);

        reader.SeekToSample(10);
        var tenth = new byte[4];
        reader.Read(tenth, 0, tenth.Length);
        Assert.Equal(new[] { wav[reader.Format.DataOffset + 40], wav[reader.Format.DataOffset + 41], wav[reader.Format.DataOffset + 42], wav[reader.Format.DataOffset + 43] }, tenth);

        reader.Rewind();
        var again = new byte[8];
        reader.Read(again, 0, again.Length);
        Assert.Equal(first, again);
    }

    [Fact]
    public void Read_NeverGoesPastTheRange_AndSeeksTheInnerStreamEachTime()
    {
        var (container, wav) = CreateContainer();
        var inner = new MemoryStream(container);
        using var view = new BoundedReadStream(inner, Prefix, wav.Length);

        var buffer = new byte[wav.Length + 50];
        Assert.Equal(wav.Length, view.Read(buffer, 0, buffer.Length));
        Assert.Equal(0, view.Read(buffer, 0, buffer.Length));

        view.Position = 4;
        inner.Position = 0;
        Assert.Equal(wav[4], view.ReadByte());
    }

    [Fact]
    public void Seek_OutsideTheRange_IsRefused()
    {
        var (container, wav) = CreateContainer();
        using var view = new BoundedReadStream(new MemoryStream(container), Prefix, wav.Length);

        Assert.Equal(wav.Length, view.Seek(0, SeekOrigin.End));
        Assert.Throws<ArgumentOutOfRangeException>(() => view.Seek(1, SeekOrigin.End));
        Assert.Throws<ArgumentOutOfRangeException>(() => view.Seek(-1, SeekOrigin.Begin));
    }

    [Theory]
    [InlineData(-1, 10)]
    [InlineData(0, -1)]
    [InlineData(0, 1001)]
    [InlineData(990, 11)]
    [InlineData(1001, 0)]
    public void Constructor_RangeOutsideTheFile_IsRefused(long offset, long length)
    {
        var inner = new MemoryStream(new byte[1000]);

        Assert.Throws<ArgumentOutOfRangeException>(() => new BoundedReadStream(inner, offset, length));
    }

    [Fact]
    public void Constructor_WholeStreamRange_IsAccepted()
    {
        using var whole = new BoundedReadStream(new MemoryStream(new byte[1000]), 0, 1000);

        Assert.Equal(1000, whole.Length);
    }

    [Fact]
    public void Dispose_ClosesTheInnerStreamOnlyWhenAsked()
    {
        var kept = new MemoryStream(new byte[16]);
        new BoundedReadStream(kept, 0, 16, leaveOpen: true).Dispose();
        Assert.True(kept.CanRead);

        var closed = new MemoryStream(new byte[16]);
        new BoundedReadStream(closed, 0, 16, leaveOpen: false).Dispose();
        Assert.False(closed.CanRead);
    }

    [Fact]
    public void Writing_IsNotSupported()
    {
        using var view = new BoundedReadStream(new MemoryStream(new byte[16]), 0, 16);

        Assert.False(view.CanWrite);
        Assert.Throws<NotSupportedException>(() => view.Write(new byte[1], 0, 1));
        Assert.Throws<NotSupportedException>(() => view.SetLength(1));
    }
}
