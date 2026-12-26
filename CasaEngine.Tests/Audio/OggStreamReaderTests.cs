using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio.Streaming;
using Xunit;

namespace CasaEngine.Tests.Audio;

public class OggStreamReaderTests
{
    private const string LongStereo22050 = "sweeps-stereo-22050-180s.ogg";
    private const string QualityTenStereo44100 = "sweep-noise-stereo-44100-q10.ogg";

    [Theory]
    [InlineData(AudioFixtures.MonoOgg22050, 1, 22050)]
    [InlineData(AudioFixtures.MonoOgg44100, 1, 44100)]
    [InlineData(AudioFixtures.StereoOgg44100, 2, 44100)]
    [InlineData(LongStereo22050, 2, 22050)]
    [InlineData(QualityTenStereo44100, 2, 44100)]
    public void Read_GivesTheAnnouncedFramesOfTheFile(string fileName, int channelCount, int sampleRate)
    {
        using var reader = Open(fileName);

        var audio = ReadToEnd(reader);

        Assert.Equal(channelCount, reader.ChannelCount);
        Assert.Equal(sampleRate, reader.SampleRate);
        Assert.True(reader.SampleFrameCount > 0);
        Assert.Equal(reader.SampleFrameCount * channelCount * sizeof(short), audio.Length);
        Assert.Equal(audio.Length, reader.Position);
        Assert.Contains(audio, value => value != 0);
    }

    [Theory]
    [InlineData(LongStereo22050, 4000)]
    [InlineData(QualityTenStereo44100, 500)]
    public void SeekToSample_BackwardsGivesExactlyTheSamplesOfASequentialRead(string fileName, int seekCount)
    {
        using var reader = Open(fileName);
        var whole = ReadToEnd(reader);
        var blockAlign = reader.ChannelCount * sizeof(short);
        var block = new byte[512 * blockAlign];
        var random = new Random(1234);
        var wrong = new List<long>();

        // Each seek lands before the end of the previous read: always backwards.
        var frame = reader.SampleFrameCount;
        for (var i = 0; i < seekCount; i++)
        {
            if (frame < 2048)
            {
                reader.SeekToSample(reader.SampleFrameCount - 1);
                reader.Read(block, 0, block.Length);
                frame = reader.SampleFrameCount - 1;
            }

            // Mostly long jumps over the whole file, some short ones, and the very last frames of the file at each
            // new start: the decoder does not come back from those without the reader's detour by the start.
            frame = frame == reader.SampleFrameCount - 1 || i % 4 == 0
                ? Math.Max(0, frame - 1 - random.Next(0, i % 8 == 0 ? 100 : 2000))
                : random.NextInt64(0, frame);

            reader.SeekToSample(frame);
            var read = reader.Read(block, 0, block.Length);

            if (read == 0 || !block.AsSpan(0, read).SequenceEqual(whole.AsSpan((int)(frame * blockAlign), read))
                || reader.Position != frame * blockAlign + read)
            {
                wrong.Add(frame);
            }
        }

        Assert.Empty(wrong);
    }

    [Fact]
    public void Prepare_BetweenTwoReads_DoesNotMoveTheReader()
    {
        using var reference = Open(LongStereo22050);
        using var reader = Open(LongStereo22050);
        var expected = new byte[32768];
        var actual = new byte[32768];
        reference.Read(expected, 0, expected.Length);
        reference.Read(expected, 0, expected.Length);

        reader.Read(actual, 0, actual.Length);
        reader.Prepare();
        reader.Read(actual, 0, actual.Length);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ReadAndSeek_AllocateNothingOnceWarmedUp()
    {
        using var reader = Open(LongStereo22050);
        var block = new byte[16384];
        for (var i = 0; i < 4; i++)
        {
            reader.Read(block, 0, block.Length);
        }

        reader.Prepare();
        reader.SeekToSample(reader.SampleFrameCount / 2);
        reader.Read(block, 0, block.Length);
        reader.SeekToSample(0);
        reader.Read(block, 0, block.Length);

        var before = AllocationWindow.Start();
        for (var turn = 0; turn < 20; turn++)
        {
            reader.SeekToSample(reader.SampleFrameCount - 30000);
            while (reader.Read(block, 0, block.Length) > 0)
            {
            }

            reader.SeekToSample(turn * 10007);
            for (var i = 0; i < 20; i++)
            {
                reader.Read(block, 0, block.Length);
            }
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Fact]
    public void SeekToSample_OutsideTheAudio_Throws()
    {
        using var reader = Open(AudioFixtures.MonoOgg22050);

        Assert.Throws<ArgumentOutOfRangeException>(() => reader.SeekToSample(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => reader.SeekToSample(reader.SampleFrameCount));
    }

    [Fact]
    public void Constructor_AFakeFile_IsInvalidData()
    {
        var bytes = new byte[4096];
        new Random(7).NextBytes(bytes);
        "OggS"u8.CopyTo(bytes);

        Assert.Throws<InvalidDataException>(() => new OggStreamReader(new MemoryStream(bytes), "fake"));
    }

    [Fact]
    public void Constructor_AStreamThatCannotSeek_IsRefused()
    {
        var stream = new ForwardOnlyStream(AudioFixtures.ReadBytes(AudioFixtures.MonoOgg22050));

        var exception = Assert.Throws<NotSupportedException>(() => new OggStreamReader(stream, "forward only"));

        Assert.Contains("seekable", exception.Message);
    }

    [Fact]
    public void Read_ADamagedFile_GivesFewerFramesAndWarnsOnce()
    {
        var bytes = AudioFixtures.ReadBytes(LongStereo22050);
        Array.Clear(bytes, bytes.Length / 2, 2000);
        var logger = new RecordingLogger();
        Logs.AddLogger(logger);
        using var reader = new OggStreamReader(new MemoryStream(bytes), "damaged-music");

        var audio = ReadToEnd(reader);
        reader.SeekToSample(audio.Length / (reader.ChannelCount * sizeof(short)) - 2);
        var block = new byte[1024];
        reader.Read(block, 0, block.Length);
        reader.SeekToSample(0);
        reader.Read(block, 0, block.Length);

        using var whole = Open(LongStereo22050);
        Assert.True(audio.Length > 0);
        Assert.True(audio.Length < whole.SampleFrameCount * whole.ChannelCount * sizeof(short));
        Assert.Single(logger.Warnings, warning => warning.Contains("damaged-music"));
    }

    [Fact]
    public void Read_ATruncatedFile_AnnouncesItsLastWholePageAndWarnsNothing()
    {
        var bytes = AudioFixtures.ReadBytes(LongStereo22050);
        var logger = new RecordingLogger();
        Logs.AddLogger(logger);
        using var whole = new OggStreamReader(new MemoryStream(bytes), "whole");
        using var reader = new OggStreamReader(new MemoryStream(bytes[..(bytes.Length / 2)]), "truncated");

        var audio = ReadToEnd(reader);

        Assert.True(reader.SampleFrameCount < whole.SampleFrameCount);
        Assert.Equal(reader.SampleFrameCount * reader.ChannelCount * sizeof(short), audio.Length);
        Assert.DoesNotContain(logger.Warnings, warning => warning.Contains("truncated"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SeekToSample_PastWhatADamagedFileGives_GoesBackToTheStart(bool damageTheFirstAudioPage)
    {
        var bytes = AudioFixtures.ReadBytes(QualityTenStereo44100);
        Array.Clear(bytes, damageTheFirstAudioPage ? FirstAudioPageBody(bytes) : 120_000, 100);
        using var reader = new OggStreamReader(new MemoryStream(bytes), "damaged-loop");
        var audio = ReadToEnd(reader);
        var loopStart = reader.SampleFrameCount - 1000;
        var block = new byte[16384];

        for (var turn = 0; turn < 3; turn++)
        {
            reader.SeekToSample(loopStart);
            var read = reader.Read(block, 0, block.Length);

            Assert.Equal(audio.Length == 0, read == 0);
            Assert.True(damageTheFirstAudioPage || audio.Length > 0);
            ReadToEnd(reader);
        }
    }

    private static int FirstAudioPageBody(byte[] bytes)
    {
        for (var i = 0; i + 27 < bytes.Length; i++)
        {
            if (bytes.AsSpan(i, 4).SequenceEqual("OggS"u8) && BitConverter.ToInt64(bytes, i + 6) > 0)
            {
                return i + 27 + bytes[i + 26];
            }
        }

        throw new InvalidOperationException("No audio page.");
    }

    [Fact]
    public void Dispose_ClosesTheStream()
    {
        var stream = new MemoryStream(AudioFixtures.ReadBytes(AudioFixtures.MonoOgg22050));
        var reader = new OggStreamReader(stream, "closed");

        reader.Dispose();

        Assert.False(stream.CanRead);
    }

    private static OggStreamReader Open(string fileName) => new(File.OpenRead(AudioFixtures.GetPath(fileName)), fileName);

    private static byte[] ReadToEnd(OggStreamReader reader)
    {
        var audio = new MemoryStream();
        var block = new byte[16384];
        int read;
        while ((read = reader.Read(block, 0, block.Length)) > 0)
        {
            audio.Write(block, 0, read);
        }

        return audio.ToArray();
    }

    private sealed class ForwardOnlyStream : MemoryStream
    {
        public ForwardOnlyStream(byte[] bytes)
            : base(bytes)
        {
        }

        public override bool CanSeek => false;
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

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
            lock (Warnings)
            {
                Warnings.Add(msg);
            }
        }

        public void WriteError(string msg)
        {
        }

        public void Close()
        {
        }
    }
}
