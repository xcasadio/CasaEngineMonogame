using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio.Backends;

namespace CasaEngine.Framework.Audio.Streaming;

/// <summary>
/// Runs the Ogg decoder once in the background, so that the first Ogg music of a game does not pay for the compilation of
/// the decoder on the game thread (about 40 ms, ADR-0547).
/// </summary>
/// <remarks>
/// Decodes a tiny file embedded in the engine through <see cref="OggStreamReader"/>, several times: the runtime only
/// optimizes a method after it has been called a few dozen times, and only counts calls once it has had nothing new
/// to compile for about 100 ms, hence the pauses. It blocks nothing and nothing waits for it; a music started before it
/// ends plays as usual.
/// </remarks>
internal static class OggDecoderWarmUp
{
    private const string ResourceName = "CasaEngine.Audio.OggDecoderWarmUp.ogg";
    private const int PassCount = 40;
    private const int RuntimeSettleMilliseconds = 250;

    private static int _isStarted;

    /// <summary>False when the game has no sound: no device, a test backend, or a muted project.</summary>
    public static bool IsNeeded(IAudioBackend backend, bool isMuted)
    {
        return IsNeeded(backend is SoftwareAudioBackend or MonoGameAudioBackend, backend.IsAvailable, isMuted);
    }

    internal static bool IsNeeded(bool isRealBackend, bool isAvailable, bool isMuted) => isRealBackend && isAvailable && !isMuted;

    /// <summary>Starts the warm-up thread, once per process: null when it was already started.</summary>
    public static Thread Start()
    {
        if (Interlocked.Exchange(ref _isStarted, 1) != 0)
        {
            return null;
        }

        var thread = new Thread(() => Run(OpenEmbeddedFile))
        {
            IsBackground = true,
            Name = "CasaEngine Ogg warm-up",
            Priority = ThreadPriority.BelowNormal,
        };
        thread.Start();
        return thread;
    }

    /// <summary>The work of the warm-up thread. A failure is logged and changes nothing else.</summary>
    internal static void Run(Func<Stream> open)
    {
        try
        {
            var block = new byte[16384];
            DecodeOnce(open, block);

            // Call counting starts once the compilations of the first pass are over.
            Thread.Sleep(RuntimeSettleMilliseconds);
            for (var pass = 0; pass < PassCount; pass++)
            {
                DecodeOnce(open, block);
            }

            // Lets the background recompilation happen, then runs the optimized code once.
            Thread.Sleep(RuntimeSettleMilliseconds);
            DecodeOnce(open, block);
        }
        catch (Exception exception)
        {
            Logs.WriteWarning($"Audio: the warm-up of the Ogg decoder failed, the first Ogg music may start late. {exception.Message}");
        }
    }

    private static void DecodeOnce(Func<Stream> open, byte[] block)
    {
        using var reader = new OggStreamReader(open(), "warm-up");
        while (reader.Read(block, 0, block.Length) > 0)
        {
        }

        reader.SeekToSample(reader.SampleFrameCount / 2);
        reader.Read(block, 0, block.Length);
        reader.Prepare();
    }

    internal static Stream OpenEmbeddedFile()
    {
        return typeof(OggDecoderWarmUp).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"The embedded resource '{ResourceName}' is missing.");
    }
}
