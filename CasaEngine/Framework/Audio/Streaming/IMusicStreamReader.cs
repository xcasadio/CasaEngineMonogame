namespace CasaEngine.Framework.Audio.Streaming;

/// <summary>
/// What <see cref="MusicPlayer"/> and <see cref="StreamingWorker"/> need from a streamed audio file: its format, and 16 bit
/// PCM read block by block, with a seek to a sample frame for the loop.
/// </summary>
internal interface IMusicStreamReader : IDisposable
{
    int SampleRate { get; }

    int ChannelCount { get; }

    /// <summary>Sample frames (one sample per channel) of the whole file.</summary>
    long SampleFrameCount { get; }

    /// <summary>Bytes of 16 bit PCM from the start of the audio to the next byte <see cref="Read"/> gives.</summary>
    long Position { get; }

    /// <summary>
    /// Does the work that would cost too much when the file is opened on the game thread. The streaming worker calls it
    /// once, on its own thread, before it reads further. Nothing to do by default.
    /// </summary>
    void Prepare()
    {
    }

    /// <summary>
    /// Fills <paramref name="buffer"/> with at most <paramref name="count"/> bytes of 16 bit PCM, in whole sample frames.
    /// Returns 0 at the end of the audio.
    /// </summary>
    int Read(byte[] buffer, int offset, int count);

    /// <summary>Moves to a sample frame, below <see cref="SampleFrameCount"/>.</summary>
    void SeekToSample(long frame);
}
