using CasaEngine.Framework.Application;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scripting.Coroutines;
using Xunit;

namespace CasaEngine.Tests.Scripting.Coroutines;

/// <summary>
/// A wait in seconds and a screen fade ramp in seconds, at a fixed step (the real 166 667 ticks, or the float 1/60), keep
/// their elapsed time in double precision and end within a microsecond of their duration (ADR-0392 D8): a duration of N
/// sixtieths of a second, stored as a float, ends on the N-th update, at least the first.
/// </summary>
public sealed class SecondsPrecisionTests
{
    private static readonly float TickDelta = (float)TimeSpan.FromTicks(DisplayRateSettings.ToTicks(60d)).TotalSeconds;
    private static readonly float FloatDelta = 1f / 60f;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EveryWaitOfNSixtieths_UpTo3600_EndsOnTheNthUpdate(bool tickDelta)
    {
        var durations = new List<int>();
        for (int frames = 0; frames <= 3600; frames++)
        {
            durations.Add(frames);
        }

        AssertWaitsEndOnTheirUpdate(durations, tickDelta ? TickDelta : FloatDelta);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WaitsOfNSixtieths_UpTo216000_EndOnTheNthUpdate(bool tickDelta)
    {
        var durations = new List<int>();
        for (int frames = 3600; frames < 216000; frames += 997)
        {
            durations.Add(frames);
        }

        durations.Add(215999);
        durations.Add(216000);
        AssertWaitsEndOnTheirUpdate(durations, tickDelta ? TickDelta : FloatDelta);
    }

    [Fact]
    public void AWaitTooLongForAFloatToCountDown_StillEnds()
    {
        // 600 000 s: the ulp of a float there (1/16 s) is larger than the delta, a float countdown would stay put.
        var wait = new WaitForSeconds(600000f);
        var context = new CoroutineUpdateContext(FloatDelta, FloatDelta, 1f, 0);
        long updates = 0;
        while (!wait.IsCompleted(context))
        {
            updates++;
            Assert.True(updates < 36001000L, "The wait did not end.");
        }

        Assert.InRange(updates + 1, 35999000L, 36000001L);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EveryFadeRampOfNSixtieths_UpTo3600_EndsOnTheNthUpdate(bool tickDelta)
    {
        float delta = tickDelta ? TickDelta : FloatDelta;
        for (int frames = 1; frames <= 3600; frames++)
        {
            var service = new ScreenEffectService();
            service.StartFade(0, 0, 0, 255, 0, 0, 0, 0, (float)(frames / 60d), SpriteBlendMode.AlphaBlend);
            int updates = 0;
            while (service.IsFading && updates <= frames + 1)
            {
                service.Update(delta);
                updates++;
            }

            Assert.False(service.IsFading, $"{frames} sixtieths: the ramp did not end.");
            Assert.Equal(frames, updates);
            Assert.Equal(0, service.A);
        }
    }

    // Runs one wait per duration through the same updates and checks that each ends on the update of its duration.
    private static void AssertWaitsEndOnTheirUpdate(List<int> frames, float delta)
    {
        var waits = new WaitForSeconds[frames.Count];
        var ended = new int[frames.Count];
        for (int index = 0; index < frames.Count; index++)
        {
            waits[index] = new WaitForSeconds((float)(frames[index] / 60d));
        }

        var context = new CoroutineUpdateContext(delta, delta, 1f, 0);
        int remaining = frames.Count;
        int last = frames[^1] + 2;
        for (int update = 1; update <= last && remaining > 0; update++)
        {
            for (int index = 0; index < waits.Length; index++)
            {
                if (ended[index] == 0 && waits[index].IsCompleted(context))
                {
                    ended[index] = update;
                    remaining--;
                }
            }
        }

        for (int index = 0; index < frames.Count; index++)
        {
            Assert.True(Math.Max(frames[index], 1) == ended[index], $"{frames[index]} sixtieths at {delta}: ended on update {ended[index]}.");
        }
    }
}
