extern alias VorbisPizza;

using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio.Decoding;
using VorbisPizza::NVorbis;

namespace CasaEngine.Framework.Audio.Streaming;

/// <summary>
/// Reads an Ogg Vorbis file block by block as 16 bit PCM, without decoding it in memory first.
/// </summary>
/// <remarks>
/// Uses VorbisPizza, which allocates nothing once it is warmed up and seeks to the exact sample (ADR-0547).
/// <c>OggDecoder</c> stays on NVorbis for the sounds loaded at once. Managed code only: it reads the stream it
/// is given and opens no file. The samples are converted exactly like <c>OggDecoder</c> converts them.
/// The frame count is the one of the last page of the file, read by the reader itself: asking the decoder for it
/// makes it walk every page, several milliseconds on the game thread. The decoder says nothing of a damaged
/// passage, and may take it for the end of the file: the reader warns once when it gets fewer frames than
/// announced. A truncated file only looks shorter.
/// </remarks>
internal sealed class OggStreamReader : IMusicStreamReader
{
    private const int DecodeBufferLength = 4096;

    // An Ogg page is at most 65307 bytes: two of them always hold the start of the last one.
    private const int LastPageSearchLength = 2 * 65307;
    private const int PageHeaderLength = 27;

    private readonly Stream _stream;
    private readonly VorbisReader _decoder;
    private readonly string _name;
    private readonly float[] _samples = new float[DecodeBufferLength];

    private long _frame;
    private bool _hasWarnedMissingFrames;
    private bool _isDisposed;

    /// <param name="stream">A seekable stream holding the whole file; the reader disposes it.</param>
    /// <param name="name">Name of the music, quoted in messages.</param>
    /// <exception cref="InvalidDataException">The data is not a usable Ogg Vorbis file.</exception>
    /// <exception cref="NotSupportedException">The stream cannot seek, or the file has more than two channels.</exception>
    public OggStreamReader(Stream stream, string name)
    {
        ArgumentNullException.ThrowIfNull(stream);
        _stream = stream;
        _name = name;

        if (!stream.CanSeek)
        {
            throw new NotSupportedException("The Ogg stream must be seekable, looping needs to go back.");
        }

        try
        {
            SampleFrameCount = ReadLastPageFrameCount(stream);
            _decoder = new VorbisReader(stream, true);
            _decoder.Initialize();
            _decoder.ClipSamples = true;
            SampleRate = _decoder.SampleRate;
            ChannelCount = _decoder.Channels;
        }
        catch (Exception exception)
        {
            throw new InvalidDataException($"Not a valid Ogg Vorbis file. {exception.Message}", exception);
        }

        if (ChannelCount is not (1 or 2))
        {
            throw new NotSupportedException($"Only mono and stereo Ogg files can be streamed, this one has {ChannelCount} channels.");
        }

        if (SampleRate <= 0 || SampleFrameCount <= 0)
        {
            throw new InvalidDataException($"Invalid Ogg Vorbis file: sample rate {SampleRate}, {SampleFrameCount} frames.");
        }
    }

    public int SampleRate { get; }

    public int ChannelCount { get; }

    public long SampleFrameCount { get; }

    public long Position => _frame * ChannelCount * sizeof(short);

    /// <summary>
    /// Makes the decoder walk the pages of the whole file, so that it builds its page index now rather than bit by bit,
    /// allocating, while the music plays.
    /// </summary>
    public void Prepare()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        _ = _decoder.TotalSamples;
    }

    public int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        if (offset < 0 || count < 0 || offset + count > buffer.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(count), "The requested range is outside the buffer.");
        }

        var blockAlign = ChannelCount * sizeof(short);
        var wantedFrames = (int)Math.Min(count / blockAlign, SampleFrameCount - _frame);
        var written = offset;
        var readFrames = 0;

        while (readFrames < wantedFrames)
        {
            var length = Math.Min(_samples.Length, (wantedFrames - readFrames) * ChannelCount);
            var frames = _decoder.ReadSamples(_samples.AsSpan(0, length));

            if (frames <= 0)
            {
                break;
            }

            var sampleCount = frames * ChannelCount;
            for (var i = 0; i < sampleCount; i++)
            {
                var sample = PcmConversion.FloatToInt16(_samples[i]);
                buffer[written++] = (byte)sample;
                buffer[written++] = (byte)(sample >> 8);
            }

            readFrames += frames;
            _frame += frames;
        }

        if (readFrames < wantedFrames && !_hasWarnedMissingFrames)
        {
            _hasWarnedMissingFrames = true;
            Logs.WriteWarning(
                $"Audio: the Ogg file of music '{_name}' gives {_frame} of the {SampleFrameCount} frames it announces; it may be damaged.");
        }

        return readFrames * blockAlign;
    }

    public void SeekToSample(long frame)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);

        if (frame < 0 || frame >= SampleFrameCount)
        {
            throw new ArgumentOutOfRangeException(nameof(frame), frame, "The frame is outside the audio data.");
        }

        // VorbisPizza 1.4.2 never returns from a read that follows a seek into the last frames of a file it has already
        // read to the end. Going back to the start first clears that state, for a fraction of a millisecond.
        _decoder.SeekTo(0L);
        if (frame > 0)
        {
            _decoder.SeekTo(frame);
        }

        _frame = frame;
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _decoder.Dispose();
        _stream.Dispose();
    }

    /// <summary>
    /// The granule position of the last page of the stream, which for Vorbis is the frame count of the file; 0 when
    /// no page is found near the end. Leaves the stream at its start.
    /// </summary>
    private static long ReadLastPageFrameCount(Stream stream)
    {
        var tail = new byte[(int)Math.Min(stream.Length, LastPageSearchLength)];
        stream.Seek(-tail.Length, SeekOrigin.End);
        stream.ReadExactly(tail);
        stream.Seek(0, SeekOrigin.Begin);

        for (var i = tail.Length - PageHeaderLength; i >= 0; i--)
        {
            // Capture pattern, then stream structure version 0.
            if (tail.AsSpan(i, 4).SequenceEqual("OggS"u8) && tail[i + 4] == 0)
            {
                var granule = BitConverter.ToInt64(tail, i + 6);
                if (granule > 0)
                {
                    return granule;
                }
            }
        }

        return 0;
    }
}
