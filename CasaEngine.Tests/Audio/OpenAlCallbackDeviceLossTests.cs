using System.Diagnostics;
using System.Runtime.InteropServices;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using CasaEngine.Framework.Audio.Output;
using CasaEngine.Framework.Audio.Output.OpenAl;
using Xunit;

namespace CasaEngine.Tests.Audio;

/// <summary>
/// <see cref="IAudioOutput"/> with no device that plays what <see cref="OpenAlAudioOutput"/> does in callback mode
/// (ADR-0133) through <see cref="OpenAlCallbackFeeder"/>: a thread stands for OpenAL Soft's mixing thread and calls the
/// feeder. <see cref="Disconnect"/> stops these calls, as a device loss does, and the same thread then drains the mixer
/// as the audio thread of the real output does.
/// </summary>
internal sealed class CallbackModeAudioOutput : IAudioOutput
{
    private const int RequestFrames = 480;

    private readonly ManualResetEventSlim _stop = new(false);
    private OpenAlCallbackFeeder _feeder;
    private Thread _thread;
    private volatile bool _disconnected;
    private volatile bool _available;
    private int _callbackCount;
    private long _drainedFrames;

    public bool IsAvailable => _available;

    public int SampleRate => 48000;

    public int BufferFrames => 480;

    // Callback mode: nothing is queued.
    public int BufferCount => 0;

    public int UnderrunCount => _feeder?.UnderrunCount ?? 0;

    public int CallbackCount => Volatile.Read(ref _callbackCount);

    public long DrainedFrames => Interlocked.Read(ref _drainedFrames);

    public bool TryOpen()
    {
        _available = true;
        return true;
    }

    public void Start(AudioRenderCallback callback)
    {
        _feeder = new OpenAlCallbackFeeder(callback, SampleRate, BufferFrames, Stopwatch.Frequency, Stopwatch.GetTimestamp);
        _thread = new Thread(Run) { IsBackground = true, Name = "Callback mode test output" };
        _thread.Start();
    }

    /// <summary>Simulates the device loss: no callback arrives any more, the drain takes over.</summary>
    public void Disconnect()
    {
        _disconnected = true;
    }

    public void Dispose()
    {
        _available = false;
        _stop.Set();
        _thread?.Join(10_000);
    }

    private void Run()
    {
        var memory = Marshal.AllocHGlobal(RequestFrames * OpenAlCallbackFeeder.BytesPerFrame);
        try
        {
            var draining = false;
            while (!_stop.IsSet)
            {
                if (!_disconnected)
                {
                    _feeder.Fill(memory, RequestFrames * OpenAlCallbackFeeder.BytesPerFrame);
                    Interlocked.Increment(ref _callbackCount);
                    _stop.Wait(10);
                    continue;
                }

                if (!draining)
                {
                    draining = true;
                    _feeder.StartDrain(Stopwatch.GetTimestamp());
                }

                Interlocked.Add(ref _drainedFrames, _feeder.Drain());
                // Passes much closer together than the 2 ms of the real thread, so a call of the game that finds the
                // ring full never waits for the drain on a coarse timer.
                Thread.Yield();
            }
        }
        finally
        {
            Marshal.FreeHGlobal(memory);
        }
    }
}

/// <summary>
/// <see cref="IAudioOutput"/> with no device and no thread, on a clock of the test. A command of the game that finds
/// the command ring full reads <see cref="IsAvailable"/> before it tries again: once the device is lost, that read plays
/// one drain pass of <see cref="OpenAlCallbackFeeder"/>, as the audio thread of the real output does. Nothing here
/// depends on how Windows schedules the threads.
/// </summary>
internal sealed class DrainOnAvailabilityReadOutput : IAudioOutput
{
    // 0.1 s at the device rate: each pass has frames due.
    private const long TicksPerPass = 4800;

    private OpenAlCallbackFeeder _feeder;
    private long _ticks;
    private bool _lost;
    private bool _available;

    public bool IsAvailable
    {
        get
        {
            AvailabilityReads++;
            if (_lost)
            {
                _ticks += TicksPerPass;
                DrainedFrames += _feeder.Drain();
            }

            return _available;
        }
    }

    public int AvailabilityReads { get; private set; }

    public long DrainedFrames { get; private set; }

    public int SampleRate => 48000;

    public int BufferFrames => 480;

    public int BufferCount => 0;

    public int UnderrunCount => 0;

    public bool TryOpen()
    {
        _available = true;
        return true;
    }

    public void Start(AudioRenderCallback callback)
    {
        _feeder = new OpenAlCallbackFeeder(callback, SampleRate, BufferFrames, SampleRate, () => _ticks);
    }

    /// <summary>Simulates the device loss: the drain starts.</summary>
    public void Disconnect()
    {
        _lost = true;
        _feeder.StartDrain(_ticks);
    }

    public void Dispose()
    {
        _available = false;
    }
}

[Collection(ProjectEnvironmentCollection.Name)]
public class OpenAlCallbackDeviceLossTests
{
    private const int RingCapacity = 4096;

    // Records the report of a dropped command, when it is written by the thread of the test.
    private sealed class DroppedCommandLogger : ILogger
    {
        private readonly int _threadId = Environment.CurrentManagedThreadId;

        public bool Dropped { get; private set; }

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }

        public void WriteError(string msg)
        {
            if (Environment.CurrentManagedThreadId == _threadId && msg.Contains("command ring stayed full"))
            {
                Dropped = true;
            }
        }
    }

    private static void WaitUntil(Func<bool> condition)
    {
        var deadline = Stopwatch.GetTimestamp() + 20 * Stopwatch.Frequency;
        while (!condition())
        {
            Assert.True(Stopwatch.GetTimestamp() < deadline, "The condition was not met within 20 s.");
            Thread.Sleep(5);
        }
    }

    private static AudioVoiceHandle PlayLongVoice(SoftwareAudioBackend backend)
    {
        var clip = new PcmAudioClip(new short[48000 * 30], 48000, 1);
        var voice = backend.Play(clip, AudioVoiceParameters.Default);
        Assert.NotEqual(AudioVoiceHandle.None, voice);
        return voice;
    }

    [Fact]
    public void After_the_device_is_lost_a_command_that_finds_the_ring_full_passes_after_one_drain()
    {
        var logger = new DroppedCommandLogger();
        Logs.AddLogger(logger);
        try
        {
            var output = new DrainOnAvailabilityReadOutput();
            using var backend = new SoftwareAudioBackend(output, 16);
            Assert.True(backend.IsAvailable);
            Assert.Equal(0, backend.LeadMilliseconds);
            var voice = PlayLongVoice(backend);

            output.Disconnect();

            var retried = 0;
            var parameters = AudioVoiceParameters.Default;
            for (var i = 0; i < 3 * RingCapacity; i++)
            {
                var reads = output.AvailabilityReads;
                backend.SetParameters(voice, in parameters);
                reads = output.AvailabilityReads - reads;

                // One read is one drain pass and one new attempt: a second one means the first did not make room.
                Assert.True(reads <= 1, $"Command {i} needed {reads} new attempts.");
                retried += reads;
            }

            Assert.True(retried >= 2, $"The ring was full {retried} times.");
            Assert.True(output.DrainedFrames > 0);
            Assert.False(logger.Dropped);
            Assert.True(backend.IsAvailable);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }
    }

    [Fact]
    public void After_the_device_is_lost_every_command_passes_with_the_drain_on_a_second_thread()
    {
        var logger = new DroppedCommandLogger();
        Logs.AddLogger(logger);
        try
        {
            var output = new CallbackModeAudioOutput();
            using var backend = new SoftwareAudioBackend(output, 16);
            Assert.True(backend.IsAvailable);
            var voice = PlayLongVoice(backend);
            WaitUntil(() => output.CallbackCount >= 3);

            output.Disconnect();
            WaitUntil(() => output.DrainedFrames > 0);

            var parameters = AudioVoiceParameters.Default;
            for (var i = 0; i < 3 * RingCapacity; i++)
            {
                backend.SetParameters(voice, in parameters);
            }

            Assert.False(logger.Dropped);
            Assert.True(backend.IsAvailable);
            Assert.True(output.IsAvailable);
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }
    }
}
