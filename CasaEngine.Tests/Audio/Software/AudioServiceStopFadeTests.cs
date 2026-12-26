using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Backends;
using CasaEngine.Framework.Audio.Mixing;
using Xunit;

namespace CasaEngine.Tests.Audio.Software;

/// <summary>
/// What <see cref="AudioService.StopWithFade"/> renders on the software backend, in the order of a game frame: the world stops
/// the voice, the service is updated with the time of that same frame, then the audio thread renders it. The fade has the length
/// asked whatever the frame rate, so that a short one hides the cut of the voice.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class AudioServiceStopFadeTests
{
    private const int SampleRate = 48000;
    private const int Block = 480;
    private const float Level = 0.5f;
    private const float ShortFade = 0.01f;

    [Theory]
    [InlineData(30, 0.01f)]
    [InlineData(60, 0.01f)]
    [InlineData(144, 0.01f)]
    [InlineData(60, 0.1f)]
    [InlineData(60, 1f)]
    [InlineData(30, 1f)]
    public void AStopWithAFade_RendersTheWholeFade_AtAnyFrameRate(int framesPerSecond, float fadeSeconds)
    {
        using var rig = new Rig();
        AudioVoiceHandle voice = rig.PlayConstant();
        rig.Frames(framesPerSecond, 4);
        Assert.Equal(Level, rig.LastSample, 0.01f);

        rig.Service.StopWithFade(voice, fadeSeconds);
        rig.Rendered.Clear();
        rig.Frames(framesPerSecond, (int)(fadeSeconds * framesPerSecond) + 20);

        // A linear ramp: no step between two samples is larger than its slope, and the sound lasts as long as asked.
        int fadeFrames = (int)(fadeSeconds * SampleRate);
        Assert.InRange(rig.LargestStep(Level), 0f, 1.5f * Level / fadeFrames);
        Assert.InRange(rig.AudibleFrames(), fadeFrames - 2, fadeFrames + 2);
        Assert.False(rig.Service.IsAlive(voice));
    }

    [Theory]
    [InlineData(30, 0.01f)]
    [InlineData(60, 0.01f)]
    [InlineData(60, 1f)]
    public void AStreamStoppedWithAFade_RendersTheWholeFade(int framesPerSecond, float fadeSeconds)
    {
        // What the music player does: a queue of buffers, no longer fed once the service released the voice.
        using var rig = new Rig();
        AudioVoiceHandle voice = rig.Service.PlayStream(SampleRate, 2, AudioBusNames.Music, AudioVoiceParameters.Default);
        var pcm = new short[2 * SampleRate / 10];
        Array.Fill(pcm, (short)16384);
        var bytes = new byte[pcm.Length * sizeof(short)];
        Buffer.BlockCopy(pcm, 0, bytes, 0, bytes.Length);
        for (int buffer = 0; buffer < 16; buffer++)
        {
            rig.Service.SubmitStreamBuffer(voice, bytes, 0, bytes.Length);
        }

        rig.Service.StartVoice(voice);
        rig.Frames(framesPerSecond, 4);
        Assert.Equal(Level, rig.LastSample, 0.01f);

        rig.Service.StopWithFade(voice, fadeSeconds);
        rig.Rendered.Clear();
        rig.Frames(framesPerSecond, (int)(fadeSeconds * framesPerSecond) + 8);

        int fadeFrames = (int)(fadeSeconds * SampleRate);
        Assert.InRange(rig.LargestStep(Level), 0f, 1.5f * Level / fadeFrames);
        Assert.InRange(rig.AudibleFrames(), fadeFrames - 2, fadeFrames + 2);
        Assert.False(rig.Service.IsAlive(voice));
    }

    [Fact]
    public void TheServiceReleasesTheVoiceWithItsOwnClock_AndTheBackendGivesItsPlaceBackAfterTheFade()
    {
        using var rig = new Rig(voiceCapacity: 1);

        for (int round = 0; round < 5; round++)
        {
            AudioVoiceHandle voice = rig.PlayConstant();
            Assert.True(voice.IsValid);
            rig.Frames(60, 2);
            rig.Service.StopWithFade(voice, ShortFade);
            rig.Service.Update(1f / 60f);
            Assert.False(rig.Service.IsAlive(voice));
            Assert.Equal(0, rig.Backend.ActiveVoiceCount);

            rig.Frames(60, 3);
            Assert.Equal(0f, rig.LastSample);
        }
    }

    [Fact]
    public void AVoiceThatEndsItsFade_GivesItsPlaceUp_WhenNoOtherIsFree()
    {
        using var rig = new Rig(voiceCapacity: 1);
        AudioVoiceHandle first = rig.PlayConstant();
        rig.Frames(60, 2);
        rig.Service.StopWithFade(first, ShortFade);
        rig.Service.Update(1f / 60f);

        // Nothing was rendered since: the first voice still sounds.
        AudioVoiceHandle second = rig.PlayConstant();
        Assert.True(second.IsValid);
        rig.Frames(60, 4);

        Assert.True(rig.Service.IsAlive(second));
        Assert.False(rig.Service.IsAlive(first));
        Assert.Equal(1, rig.Backend.ActiveVoiceCount);
        Assert.Equal(Level, rig.LastSample, 0.01f);
    }

    [Theory]
    [InlineData(16, 0)]
    [InlineData(2, 0)]
    [InlineData(2, 1)]
    [InlineData(4, 3)]
    public void AnotherStart_DoesNotTakeThePlaceOfAFade_WhileOneIsFree(int voiceCapacity, int endedBefore)
    {
        // The places of the voices whose fade is over are the free ones, so they must come back first: whichever voice stops last.
        const short Quiet = 128;
        const float QuietLevel = Quiet / 32768f;
        int fadeFrames = (int)(ShortFade * SampleRate);

        for (int last = 0; last <= endedBefore; last++)
        {
            using var rig = new Rig(voiceCapacity);
            var voices = new List<AudioVoiceHandle>();
            for (int index = 0; index <= endedBefore; index++)
            {
                voices.Add(rig.PlayConstant(Quiet));
            }

            rig.Frames(60, 1);
            for (int index = 0; index <= endedBefore; index++)
            {
                if (index != last)
                {
                    rig.Service.StopWithFade(voices[index], ShortFade);
                }
            }

            rig.Frames(60, 3);
            Assert.Equal(QuietLevel, rig.LastSample, QuietLevel / 100f);

            // The service gives the voice up before the mixer rendered its fade, and a silent sound starts right then.
            rig.Service.StopWithFade(voices[last], ShortFade);
            rig.Service.Update(1f / 60f);
            Assert.True(rig.PlayConstant(0).IsValid);
            rig.Rendered.Clear();
            rig.Frames(60, 2);

            Assert.InRange(rig.LargestStep(QuietLevel), 0f, 1.5f * QuietLevel / fadeFrames);
            Assert.InRange(rig.AudibleFrames(), fadeFrames - 2, fadeFrames + 2);
        }
    }

    [Fact]
    public void StopAll_CutsAVoiceThatEndsItsFade_AndFreesItsPlace()
    {
        using var rig = new Rig(voiceCapacity: 1);
        AudioVoiceHandle voice = rig.PlayConstant();
        rig.Frames(60, 2);
        rig.Service.StopWithFade(voice, ShortFade);
        rig.Service.Update(1f / 60f);

        rig.Service.StopAll();
        rig.Rendered.Clear();
        rig.Frames(60, 1);
        Assert.Equal(0, rig.AudibleFrames());

        Assert.True(rig.PlayConstant().IsValid);
        rig.Frames(60, 2);
        Assert.Equal(Level, rig.LastSample, 0.01f);
    }

    [Fact]
    public void AVoicePausedDuringItsFade_EndsSilently_AndFreesItsPlace()
    {
        using var rig = new Rig(voiceCapacity: 1);
        AudioVoiceHandle voice = rig.PlayConstant();
        rig.Frames(60, 2);
        rig.Service.StopWithFade(voice, 0.1f);
        rig.Service.Pause(voice);
        rig.Rendered.Clear();
        rig.Frames(60, 12);

        Assert.Equal(0, rig.AudibleFrames());
        Assert.False(rig.Service.IsAlive(voice));
        Assert.True(rig.PlayConstant().IsValid);
    }

    private sealed class Rig : IDisposable
    {
        private readonly OfflineAudioOutput _output = new();
        private double _framesDue;

        public Rig(int voiceCapacity = 16)
        {
            Backend = new SoftwareAudioBackend(_output, voiceCapacity);
            Service = new AudioService(Backend);
        }

        public SoftwareAudioBackend Backend { get; }

        public AudioService Service { get; }

        /// <summary>The left channel of everything rendered since the last clear.</summary>
        public List<float> Rendered { get; } = [];

        public float LastSample => Rendered[^1];

        public AudioVoiceHandle PlayConstant(short value = 16384)
        {
            var samples = new short[2 * 10 * SampleRate];
            Array.Fill(samples, value);
            return Service.PlayClip(new PcmAudioClip(samples, SampleRate, 2), AudioBusNames.Sfx, AudioVoiceParameters.Default);
        }

        /// <summary>Game frames: the service, then the audio of the same time, in blocks of the output at most.</summary>
        public void Frames(int framesPerSecond, int count)
        {
            for (int frame = 0; frame < count; frame++)
            {
                Service.Update(1f / framesPerSecond);
                _framesDue += (double)SampleRate / framesPerSecond;

                while (_framesDue >= 1d)
                {
                    int frames = Math.Min(Block, (int)_framesDue);
                    _output.Pump(frames);
                    _framesDue -= frames;

                    for (int sample = 0; sample < frames; sample++)
                    {
                        Rendered.Add(_output.LastBlock[sample * 2]);
                    }
                }
            }
        }

        public float LargestStep(float previous)
        {
            float largest = 0f;
            foreach (float sample in Rendered)
            {
                largest = Math.Max(largest, Math.Abs(sample - previous));
                previous = sample;
            }

            return largest;
        }

        public int AudibleFrames() => Rendered.FindLastIndex(sample => sample != 0f) + 1;

        public void Dispose() => Service.Dispose();
    }
}
