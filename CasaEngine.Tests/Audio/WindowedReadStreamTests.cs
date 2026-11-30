using CasaEngine.Framework.Audio.Streaming;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// <see cref="WindowedReadStream"/>, and a <see cref="WavStreamReader"/> reading a wav stored behind arbitrary bytes
/// (video sound T1.2).
/// </summary>
public class WindowedReadStreamTests
{
    private static byte[] Sequence(int length)
    {
        var bytes = new byte[length];
        for (var i = 0; i < length; i++)
        {
            bytes[i] = (byte)i;
        }

        return bytes;
    }

    private static WindowedReadStream Window(byte[] content, long offset, long length, bool ownsInner = true)
        => new(new MemoryStream(content), offset, length, ownsInner);

    [Fact]
    public void Length_IsTheLengthOfTheRangeAndPositionStartsAtZero()
    {
        using var window = Window(Sequence(100), 30, 20);

        Assert.Equal(20, window.Length);
        Assert.Equal(0, window.Position);
        Assert.True(window.CanRead);
        Assert.True(window.CanSeek);
        Assert.False(window.CanWrite);
    }

    [Fact]
    public void Read_ReturnsTheBytesOfTheRangeOnly()
    {
        using var window = Window(Sequence(100), 30, 20);
        var buffer = new byte[100];

        var read = window.Read(buffer, 0, buffer.Length);

        Assert.Equal(20, read);
        Assert.Equal(Sequence(100)[30..50], buffer[..20]);
        Assert.Equal(20, window.Position);
        Assert.Equal(0, window.Read(buffer, 0, buffer.Length));
    }

    [Fact]
    public void Read_InSeveralPartsFollowsThePosition()
    {
        using var window = Window(Sequence(100), 10, 10);
        var buffer = new byte[4];

        Assert.Equal(4, window.Read(buffer, 0, 4));
        Assert.Equal(new byte[] { 10, 11, 12, 13 }, buffer);
        Assert.Equal(4, window.Read(buffer, 0, 4));
        Assert.Equal(new byte[] { 14, 15, 16, 17 }, buffer);
        Assert.Equal(2, window.Read(buffer, 0, 4));
        Assert.Equal(new byte[] { 18, 19 }, buffer[..2]);
    }

    [Fact]
    public void Read_IntoASpanWorksLikeTheArrayOverload()
    {
        using var window = Window(Sequence(100), 5, 6);
        Span<byte> buffer = stackalloc byte[10];

        var read = window.Read(buffer);

        Assert.Equal(6, read);
        Assert.Equal(new byte[] { 5, 6, 7, 8, 9, 10 }, buffer[..6].ToArray());
    }

    [Fact]
    public void Seek_StaysInsideTheRangeFromEveryOrigin()
    {
        using var window = Window(Sequence(100), 30, 20);
        var one = new byte[1];

        Assert.Equal(5, window.Seek(5, SeekOrigin.Begin));
        window.Read(one, 0, 1);
        Assert.Equal(35, one[0]);

        Assert.Equal(8, window.Seek(2, SeekOrigin.Current));
        window.Read(one, 0, 1);
        Assert.Equal(38, one[0]);

        Assert.Equal(19, window.Seek(-1, SeekOrigin.End));
        window.Read(one, 0, 1);
        Assert.Equal(49, one[0]);
    }

    [Fact]
    public void Seek_BeforeTheStartOfTheRangeThrows()
    {
        using var window = Window(Sequence(100), 30, 20);

        Assert.Throws<IOException>(() => window.Seek(-1, SeekOrigin.Begin));
        Assert.Throws<IOException>(() => window.Seek(-21, SeekOrigin.End));
        Assert.Throws<ArgumentOutOfRangeException>(() => window.Position = -1);
    }

    [Fact]
    public void Seek_PastTheEndIsAllowedAndReadsNothing()
    {
        using var window = Window(Sequence(100), 30, 20);
        var buffer = new byte[4];

        Assert.Equal(25, window.Seek(5, SeekOrigin.End));
        Assert.Equal(0, window.Read(buffer, 0, 4));

        // The bytes past the range exist in the inner stream; they must stay out of reach.
        window.Position = 20;
        Assert.Equal(0, window.Read(buffer, 0, 4));
    }

    [Fact]
    public void Read_RestoresTheRangeWhenTheInnerStreamWasMoved()
    {
        var inner = new MemoryStream(Sequence(100));
        using var window = new WindowedReadStream(inner, 30, 20, ownsInner: false);
        var buffer = new byte[2];

        window.Read(buffer, 0, 2);
        inner.Position = 90;
        window.Read(buffer, 0, 2);

        Assert.Equal(new byte[] { 32, 33 }, buffer);
    }

    [Fact]
    public void AnEmptyRangeIsValidAndReadsNothing()
    {
        using var window = Window(Sequence(10), 10, 0);

        Assert.Equal(0, window.Length);
        Assert.Equal(0, window.Read(new byte[4], 0, 4));
    }

    [Fact]
    public void Constructor_RejectsARangeOutsideTheInnerStream()
    {
        var content = Sequence(100);

        Assert.Throws<ArgumentOutOfRangeException>(() => Window(content, -1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => Window(content, 0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Window(content, 95, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => Window(content, 101, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Window(content, long.MaxValue, long.MaxValue));
        Assert.Throws<ArgumentNullException>(() => new WindowedReadStream(null, 0, 0));
    }

    [Fact]
    public void Constructor_RejectsAnInnerStreamThatCannotBeReadOrSeeked()
    {
        using var writeOnly = new WriteOnlyStream();
        using var forwardOnly = new ForwardOnlyStream(Sequence(10));

        Assert.Throws<ArgumentException>(() => new WindowedReadStream(writeOnly, 0, 0));
        Assert.Throws<ArgumentException>(() => new WindowedReadStream(forwardOnly, 0, 10));
    }

    [Fact]
    public void Write_AndSetLengthAreNotSupported()
    {
        using var window = Window(Sequence(10), 0, 10);

        Assert.Throws<NotSupportedException>(() => window.Write(new byte[1], 0, 1));
        Assert.Throws<NotSupportedException>(() => window.SetLength(5));
    }

    [Fact]
    public void Read_RejectsAnInvalidBufferRange()
    {
        using var window = Window(Sequence(10), 0, 10);

        Assert.Throws<ArgumentNullException>(() => window.Read(null, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => window.Read(new byte[4], 3, 4));
    }

    [Fact]
    public void Dispose_DisposesTheInnerStreamOnlyWhenItOwnsIt()
    {
        var owned = new MemoryStream(Sequence(10));
        var shared = new MemoryStream(Sequence(10));

        new WindowedReadStream(owned, 0, 10, ownsInner: true).Dispose();
        new WindowedReadStream(shared, 0, 10, ownsInner: false).Dispose();

        Assert.False(owned.CanRead);
        Assert.True(shared.CanRead);
    }

    [Fact]
    public void AnOperationAfterDisposeThrows()
    {
        var window = Window(Sequence(10), 0, 10);
        window.Dispose();

        Assert.Throws<ObjectDisposedException>(() => window.Read(new byte[1], 0, 1));
        Assert.Throws<ObjectDisposedException>(() => window.Seek(0, SeekOrigin.Begin));
        Assert.Throws<ObjectDisposedException>(() => window.Length);
    }

    [Fact]
    public void Read_DoesNotAllocate()
    {
        using var window = Window(Sequence(4096), 100, 2000);
        var buffer = new byte[256];
        window.Read(buffer, 0, buffer.Length);

        var before = AllocationWindow.Start();
        long total = 0;

        for (var i = 0; i < 1000; i++)
        {
            window.Position = 0;
            total += window.Read(buffer, 0, buffer.Length);
        }

        var after = GC.GetAllocatedBytesForCurrentThread();

        Assert.Equal(before, after);
        Assert.Equal(256_000, total);
    }

    [Fact]
    public void WavStreamReader_ReadsAWavStoredBehindArbitraryBytes()
    {
        var wav = WavBuilder.CreatePcm16(sampleRate: 11025, channelCount: 2, sampleCount: 50, formatChunkSize: 18);
        var container = new byte[37 + wav.Length + 91];
        for (var i = 0; i < container.Length; i++)
        {
            container[i] = 0xAB;
        }

        wav.CopyTo(container, 37);

        using var reader = new WavStreamReader(new WindowedReadStream(new MemoryStream(container), 37, wav.Length));

        Assert.Equal(11025, reader.Format.SampleRate);
        Assert.Equal(2, reader.Format.ChannelCount);
        Assert.Equal(50, reader.Format.SampleFrameCount);

        using var expected = new WavStreamReader(new MemoryStream(wav));
        var expectedBytes = new byte[200];
        var actualBytes = new byte[200];

        Assert.Equal(200, expected.Read(expectedBytes, 0, 200));
        Assert.Equal(200, reader.Read(actualBytes, 0, 200));
        Assert.Equal(expectedBytes, actualBytes);
        Assert.True(reader.IsEndOfStream);
        Assert.Equal(0, reader.Read(actualBytes, 0, 200));

        // Seeking back goes to the data of the wav, not to the data of the container.
        reader.SeekToSample(10);
        Assert.Equal(40, reader.Read(actualBytes, 0, 40));
        Assert.Equal(expectedBytes[40..80], actualBytes[..40]);
    }

    [Fact]
    public void WavStreamReader_RejectsAWindowThatIsNotAWav()
    {
        var wav = WavBuilder.CreatePcm16(sampleCount: 50);
        var container = new byte[wav.Length + 20];
        wav.CopyTo(container, 20);

        // The wav starts at 20: a window starting at 0 sees the leading bytes, which are not a RIFF header.
        Assert.Throws<InvalidDataException>(() => new WavStreamReader(new WindowedReadStream(new MemoryStream(container), 0, container.Length)));
    }

    [Fact]
    public void WavStreamReader_TreatsTheEndOfTheWindowAsTheEndOfTheData()
    {
        // The data size claimed by the header is larger than the window: the reader trusts the stream length.
        var wav = WavBuilder.CreatePcm16(sampleCount: 50);
        var container = new byte[wav.Length + 400];
        wav.CopyTo(container, 0);
        var truncated = wav.Length - 40;

        using var reader = new WavStreamReader(new WindowedReadStream(new MemoryStream(container), 0, truncated));

        Assert.Equal(40, reader.Format.SampleFrameCount);
    }

    private sealed class WriteOnlyStream : Stream
    {
        public override bool CanRead => false;

        public override bool CanSeek => true;

        public override bool CanWrite => true;

        public override long Length => 0;

        public override long Position { get; set; }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => 0;

        public override void SetLength(long value)
        {
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
        }
    }

    private sealed class ForwardOnlyStream : Stream
    {
        private readonly MemoryStream _inner;

        public ForwardOnlyStream(byte[] content) => _inner = new MemoryStream(content);

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => _inner.Length;

        public override long Position
        {
            get => _inner.Position;
            set => throw new NotSupportedException();
        }

        public override void Flush() => _inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
