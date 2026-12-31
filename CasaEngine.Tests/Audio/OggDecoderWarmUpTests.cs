using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio.Backends;
using CasaEngine.Framework.Audio.Streaming;
using Xunit;

namespace CasaEngine.Tests.Audio;

public class OggDecoderWarmUpTests
{
    [Fact]
    public void Run_DecodesTheEmbeddedFileWithoutAWarning()
    {
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            OggDecoderWarmUp.Run(OggDecoderWarmUp.OpenEmbeddedFile);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.DoesNotContain(logger.Warnings, warning => warning.Contains("warm-up"));
    }

    [Fact]
    public void Run_AFailure_IsLoggedOnceAndNotThrown()
    {
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            OggDecoderWarmUp.Run(() => new MemoryStream(new byte[16]));
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        Assert.Single(logger.Warnings, warning => warning.Contains("warm-up of the Ogg decoder failed"));
    }

    [Fact]
    public void IsNeeded_IsFalseWithoutRealSound()
    {
        Assert.False(OggDecoderWarmUp.IsNeeded(new FakeAudioBackend(), isMuted: false));
        Assert.False(OggDecoderWarmUp.IsNeeded(new NullAudioBackend(), isMuted: false));
        Assert.True(OggDecoderWarmUp.IsNeeded(isRealBackend: true, isAvailable: true, isMuted: false));
        Assert.False(OggDecoderWarmUp.IsNeeded(isRealBackend: true, isAvailable: true, isMuted: true));
        Assert.False(OggDecoderWarmUp.IsNeeded(isRealBackend: true, isAvailable: false, isMuted: false));
    }

    [Fact]
    public void Start_RunsOnlyOncePerProcess()
    {
        OggDecoderWarmUp.Start()?.Join();

        Assert.Null(OggDecoderWarmUp.Start());
    }

    private sealed class WarningLogger : ILogger
    {
        private readonly object _gate = new();
        private readonly List<string> _warnings = new();

        public string[] Warnings
        {
            get
            {
                lock (_gate)
                {
                    return _warnings.ToArray();
                }
            }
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
            lock (_gate)
            {
                _warnings.Add(msg);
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
