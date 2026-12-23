using System.Globalization;
using System.Numerics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Xunit;

namespace CasaEngine.Tests.Video;

/// <summary>
/// Characterization, before camera track keys move to seconds, of the step or the update on which each key of a track keyed in
/// frames appears, and on which the track ends, against the exact rational rule that the seconds keys must keep:
/// <list type="bullet">
/// <item>on a director on a game-driven clock at S steps per second (ADR-0352), key f of a track at n / d frames per second
/// appears at step ceil(f d S / n), and a track whose last key is L ends at step ceil((L + 1) d S / n) - 1;</item>
/// <item>played on its own time with a fixed delta δ, key f appears at update ceil(f d / (n δ)), counted from 1, and the track
/// ends at update ceil((L + 1) d / (n δ)).</item>
/// </list>
/// The positions are read from the component itself, so the rule is compared with the real code, its double rounding
/// included. The key of each picture on the clock of a video is pinned by <see cref="CameraTrackComponentGpuTests"/>. Runs in
/// <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraTrackSecondsEquivalenceTests
{
    private const int DrivenKeyCount = 12;

    /// <summary>The frames of the keys of the tracks played on their own time: early keys, keys around a second, the last.</summary>
    private static readonly int[] StandaloneFrames = [0, 1, 7, 59, 60, 61, 449, 450, 899];

    public static TheoryData<uint, uint, int, string> DrivenCases()
    {
        var data = new TheoryData<uint, uint, int, string>();
        foreach (var (numerator, denominator) in new (uint, uint)[] { (15, 1), (24, 1), (30, 1), (60, 1), (30000, 1001) })
        {
            foreach (int stepsPerSecond in new[] { 15, 30, 60 })
            {
                foreach (string interpolation in new[] { "step", "linear", "hermite" })
                {
                    data.Add(numerator, denominator, stepsPerSecond, interpolation);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(DrivenCases))]
    public void OnADrivenDirector_EachKeyAppears_AndTheTrackEnds_OnTheStepsOfTheExactRule(
        uint numerator, uint denominator, int stepsPerSecond, string interpolation)
    {
        int lastFrame = DrivenKeyCount - 1;
        string json = TrackJson(Enumerable.Range(0, DrivenKeyCount).ToArray(), interpolation, numerator, denominator);
        using var rig = new CameraTrackTestRig(json);
        Entity entity = rig.AddCamera(null);
        CameraTrackComponent track = CameraTrackTestRig.Track(entity);
        CutsceneDirector director = rig.World.RuntimeSystems.CreateCutsceneDirector(stepsPerSecond);
        director.Play(new CutsceneAsset { Name = "Driven", RootAction = new PlayCameraTrackCutsceneActionData { EntityName = entity.Name } });

        long endStep = CeilingDivide((lastFrame + 1L) * denominator * stepsPerSecond, numerator) - 1;
        for (long step = 0; step <= endStep; step++)
        {
            director.Step();
            if (step < endStep)
            {
                Assert.True(track.IsPlaying, $"step {step} of {endStep}");
                double position = track.RenderTrackPosition;
                for (int frame = 0; frame <= lastFrame; frame++)
                {
                    bool appeared = CeilingDivide((long)frame * denominator * stepsPerSecond, numerator) <= step;
                    Assert.True(appeared == (position >= frame), $"step {step}: key {frame} at the position {position.ToString("R", CultureInfo.InvariantCulture)}");
                }
            }
        }

        Assert.False(track.IsPlaying);
        Assert.True(track.IsEnded);
    }

    public static TheoryData<uint, bool, string> StandaloneCases()
    {
        var data = new TheoryData<uint, bool, string>();
        foreach (uint numerator in new uint[] { 15, 24, 30, 60 })
        {
            foreach (bool tickDelta in new[] { true, false })
            {
                foreach (string interpolation in new[] { "step", "linear" })
                {
                    data.Add(numerator, tickDelta, interpolation);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(StandaloneCases))]
    public void OnItsOwnTime_EachKeyAppears_AndTheTrackEnds_OnTheUpdatesOfTheExactRule(uint numerator, bool tickDelta, string interpolation)
    {
        // The real fixed step (166 667 ticks) or the float 1/60: both are a little above 1/60.
        float delta = tickDelta ? (float)TimeSpan.FromTicks(DisplayRateSettings.ToTicks(60d)).TotalSeconds : 1f / 60f;
        int lastFrame = StandaloneFrames[^1];
        using var rig = new CameraTrackTestRig(TrackJson(StandaloneFrames, interpolation, numerator, 1));
        Entity entity = rig.AddCamera(null);
        CameraTrackComponent track = CameraTrackTestRig.Track(entity);
        track.Play();

        long endUpdate = UpdatesToReach(lastFrame + 1, numerator, 1, delta);
        for (long update = 1; update <= endUpdate; update++)
        {
            entity.Update(delta);
            Assert.Equal(update < endUpdate, track.IsPlaying);
            if (update < endUpdate)
            {
                double position = track.StandaloneTrackPosition;
                foreach (int frame in StandaloneFrames)
                {
                    bool appeared = UpdatesToReach(frame, numerator, 1, delta) <= update;
                    Assert.True(appeared == (position >= frame), $"update {update}: key {frame} at the position {position.ToString("R", CultureInfo.InvariantCulture)}");
                }
            }
        }

        Assert.True(track.IsEnded);
    }

    /// <summary>
    /// The pictures of a video at the rates of the tracks above have instants, written as doubles, that strictly increase and
    /// are more than a microsecond apart up to 216 000 pictures: a key and a picture of the same rate have the same instant.
    /// </summary>
    [Theory]
    [InlineData(15u, 1u)]
    [InlineData(24u, 1u)]
    [InlineData(30u, 1u)]
    [InlineData(60u, 1u)]
    [InlineData(30000u, 1001u)]
    public void ThePicturesOfAVideo_HaveInstantsMoreThanAMicrosecondApart(uint numerator, uint denominator)
    {
        double previous = -1d;
        for (long picture = 0; picture <= 216000; picture++)
        {
            double instant = picture * (double)denominator / numerator;
            Assert.True(instant - previous > 1e-6, $"picture {picture}");
            previous = instant;
        }
    }

    /// <summary>The first update, counted from 1, after which the time n δ / d · update of the track reaches the frame.</summary>
    private static long UpdatesToReach(long frame, uint numerator, uint denominator, float delta)
    {
        // δ = mantissa · 2^exponent exactly; update ≥ frame d / (n δ) = frame d 2^-exponent / (n mantissa).
        (BigInteger mantissa, int exponent) = Decompose(delta);
        BigInteger dividend = frame * (BigInteger)denominator * BigInteger.Pow(2, -exponent);
        BigInteger divisor = numerator * mantissa;
        BigInteger quotient = BigInteger.DivRem(dividend, divisor, out BigInteger remainder);
        return (long)(remainder.IsZero ? quotient : quotient + 1);
    }

    private static (BigInteger Mantissa, int Exponent) Decompose(float value)
    {
        int bits = BitConverter.SingleToInt32Bits(value);
        int exponent = ((bits >> 23) & 0xFF) - 127 - 23;
        BigInteger mantissa = (bits & 0x7FFFFF) | 0x800000;
        return (mantissa, exponent);
    }

    private static long CeilingDivide(long dividend, long divisor) => (dividend + divisor - 1) / divisor;

    /// <summary>One key per frame: the position (10 · (frame + 1), 0, 0), the field of view 0.5 + 0.001 · frame.</summary>
    private static string TrackJson(int[] frames, string interpolation, uint numerator, uint denominator)
    {
        var keys = string.Join(",", frames.Select(frame => FormattableString.Invariant(
            $"{{\"frame\": {frame}, \"position\": [{10 * (frame + 1)}, 0, 0], \"rotation\": [0, 0, 0, 1], \"field_of_view\": {0.5f + 0.001f * frame}}}")));
        return FormattableString.Invariant(
            $"{{\"frame_rate\": {{\"numerator\": {numerator}, \"denominator\": {denominator}}}, \"interpolation\": \"{interpolation}\", \"keys\": [{keys}]}}");
    }
}
