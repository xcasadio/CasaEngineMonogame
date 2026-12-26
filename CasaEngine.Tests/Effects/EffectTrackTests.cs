using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The keyed property tracks of the visual effects (pure logic, ADR-0351 P4 and P5).</summary>
public sealed class EffectTrackTests
{
    private const int Rate = 15;

    private static EffectTrack Numbers(EffectTrackInterpolation interpolation, params (double Time, float Value)[] keys)
    {
        var track = new EffectTrack(EffectTrackKind.Number, interpolation);
        foreach ((double time, float value) in keys)
        {
            track.AddNumberKey(time, value);
        }

        return track;
    }

    [Fact]
    public void BeforeFirstKey_HoldsFirstValue()
    {
        EffectTrack track = Numbers(EffectTrackInterpolation.Linear, (1.0, 4f), (2.0, 8f));
        Assert.Equal(4f, track.EvaluateNumber(0.0));
        Assert.Equal(4f, track.EvaluateNumber(-5.0));
    }

    [Fact]
    public void AfterLastKey_HoldsLastValue()
    {
        EffectTrack track = Numbers(EffectTrackInterpolation.Ease, (1.0, 4f), (2.0, 8f));
        Assert.Equal(8f, track.EvaluateNumber(2.0));
        Assert.Equal(8f, track.EvaluateNumber(99.0));
    }

    [Fact]
    public void Step_HoldsKeyValueUntilTheNextKey()
    {
        EffectTrack track = Numbers(EffectTrackInterpolation.Step, (0.0, 1f), (1.0, 2f), (2.0, 3f));
        Assert.Equal(1f, track.EvaluateNumber(0.0));
        Assert.Equal(1f, track.EvaluateNumber(0.999));
        Assert.Equal(2f, track.EvaluateNumber(1.0));
        Assert.Equal(2f, track.EvaluateNumber(1.999));
        Assert.Equal(3f, track.EvaluateNumber(2.0));
    }

    [Fact]
    public void Linear_InterpolatesAndIsExactOnKeys()
    {
        EffectTrack track = Numbers(EffectTrackInterpolation.Linear, (0.0, 0f), (2.0, 10f), (4.0, 0f));
        Assert.Equal(0f, track.EvaluateNumber(0.0));
        Assert.Equal(2.5f, track.EvaluateNumber(0.5), 5);
        Assert.Equal(10f, track.EvaluateNumber(2.0));
        Assert.Equal(5f, track.EvaluateNumber(3.0), 5);
        Assert.Equal(0f, track.EvaluateNumber(4.0));
    }

    [Fact]
    public void Ease_UsesTheHalfCosine()
    {
        EffectTrack track = Numbers(EffectTrackInterpolation.Ease, (0.0, 0f), (1.0, 10f));
        Assert.Equal(0f, track.EvaluateNumber(0.0));
        Assert.Equal(5f, track.EvaluateNumber(0.5), 4);
        Assert.True(track.EvaluateNumber(0.1) < 1f);
        Assert.True(track.EvaluateNumber(0.9) > 9f);
        Assert.Equal(10f, track.EvaluateNumber(1.0));
        Assert.Equal(0.0, EffectTrack.EaseWeight(0.0));
        Assert.Equal(1.0, EffectTrack.EaseWeight(1.0));
    }

    [Fact]
    public void Keys_AddedOutOfOrder_AreSorted()
    {
        EffectTrack track = Numbers(EffectTrackInterpolation.Step, (2.0, 3f), (0.0, 1f), (1.0, 2f));
        Assert.Equal(new[] { 0.0, 1.0, 2.0 }, track.Keys.Select(k => k.Time).ToArray());
        Assert.Equal(2.0, track.LastKeyTime);
    }

    [Fact]
    public void AddKey_RejectsDuplicateTimeAndNonFiniteData()
    {
        EffectTrack track = Numbers(EffectTrackInterpolation.Step, (1.0, 1f));
        Assert.Throws<ArgumentException>(() => track.AddNumberKey(1.0, 2f));
        Assert.Throws<ArgumentException>(() => track.AddNumberKey(double.NaN, 2f));
        Assert.Throws<ArgumentException>(() => track.AddNumberKey(2.0, float.PositiveInfinity));
        Assert.Equal(1, track.KeyCount);
    }

    [Fact]
    public void EmptyTrack_CannotBeEvaluated()
    {
        var track = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        Assert.Throws<InvalidOperationException>(() => track.Evaluate(0.0));
    }

    [Fact]
    public void Vector_InterpolatesEveryComponent()
    {
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0.0, new Vector3(0f, 2f, 4f));
        track.AddVectorKey(1.0, new Vector3(2f, 4f, 0f));
        Vector3 half = track.EvaluateVector3(0.5);
        Assert.Equal(new Vector3(1f, 3f, 2f), half);
    }

    [Fact]
    public void Color_Linear_BlendsRgb()
    {
        var track = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0.0, new Vector3(1f, 0f, 0f));
        track.AddVectorKey(1.0, new Vector3(0f, 0f, 1f));
        Assert.Equal(new Vector3(0.5f, 0f, 0.5f), track.EvaluateVector3(0.5));
    }

    [Fact]
    public void BooleanAndEnum_AreAlwaysSteps_EvenWhenLinear()
    {
        var flag = new EffectTrack(EffectTrackKind.Boolean, EffectTrackInterpolation.Linear);
        flag.AddBooleanKey(0.0, true);
        flag.AddBooleanKey(1.0, false);
        Assert.True(flag.EvaluateBoolean(0.99));
        Assert.False(flag.EvaluateBoolean(1.0));

        var blend = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Ease);
        blend.AddEnumKey(0.0, 0);
        blend.AddEnumKey(1.0, 2);
        Assert.Equal(0, blend.EvaluateEnum(0.5));
        Assert.Equal(2, blend.EvaluateEnum(1.0));
    }

    [Fact]
    public void Multiplier_ScalesTheValue_ThenBoundsApply()
    {
        EffectTrack track = Numbers(EffectTrackInterpolation.Step, (0.0, 4f));
        track.ScaleByParameter = "power";
        Assert.Equal(12f, track.EvaluateNumber(0.0, 3f));
        Assert.Equal(4f, track.EvaluateNumber(0.0));

        track.Max = 10f;
        Assert.Equal(10f, track.EvaluateNumber(0.0, 3f));
        Assert.Equal(8f, track.EvaluateNumber(0.0, 2f));

        track.Min = 1f;
        Assert.Equal(1f, track.EvaluateNumber(0.0, 0.1f));
    }

    [Fact]
    public void Bounds_AreAppliedAfterTheMultiplier_NotBefore()
    {
        // Value 4, multiplier 0.5, bounds [3, 10]: bounded before the multiplier would give 3 * 0.5 = 1.5.
        EffectTrack track = Numbers(EffectTrackInterpolation.Step, (0.0, 4f));
        track.Min = 3f;
        track.Max = 10f;
        Assert.Equal(3f, track.EvaluateNumber(0.0, 0.5f));
        Assert.Equal(10f, track.EvaluateNumber(0.0, 5f));
    }

    [Fact]
    public void Bounds_ApplyToEveryComponentOfAVectorAndAreIgnoredForBoolean()
    {
        var vector = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Step) { Min = 0f, Max = 1f };
        vector.AddVectorKey(0.0, new Vector3(-2f, 0.5f, 7f));
        Assert.Equal(new Vector3(0f, 0.5f, 1f), vector.EvaluateVector3(0.0));

        var flag = new EffectTrack(EffectTrackKind.Boolean, EffectTrackInterpolation.Step) { Min = 5f, Max = 6f };
        flag.AddBooleanKey(0.0, false);
        Assert.False(flag.EvaluateBoolean(0.0));
    }

    [Fact]
    public void EvaluateAtStep_KeyAtStepTime_IsReachedExactlyAtThatStep()
    {
        // Keys at k / 15 for k = 0, 3, 7, 14: written with a rounded decimal, as a file would.
        EffectTrack track = Numbers(EffectTrackInterpolation.Step, (0.0, 0f), (0.2, 1f), (0.466667, 2f), (14.0 / Rate, 3f));
        float[] expected = { 0f, 0f, 0f, 1f, 1f, 1f, 1f, 2f, 2f, 2f, 2f, 2f, 2f, 2f, 3f, 3f };
        for (int step = 0; step < expected.Length; step++)
        {
            Assert.Equal(expected[step], track.EvaluateAtStep(step, Rate).X);
        }
    }

    [Fact]
    public void EvaluateAtStep_KeyJustBeforeAStep_IsSnappedToIt_ButAKeyFartherIsNot()
    {
        // 7 / 15 = 0.46666...: a key 5e-7 s earlier is snapped, a key 2e-6 s earlier is not.
        double seven = 7.0 / Rate;
        EffectTrack snapped = Numbers(EffectTrackInterpolation.Step, (0.0, 0f), (seven - 5e-7, 1f));
        Assert.Equal(0f, snapped.EvaluateAtStep(6, Rate).X);
        Assert.Equal(1f, snapped.EvaluateAtStep(7, Rate).X);

        EffectTrack notSnapped = Numbers(EffectTrackInterpolation.Step, (0.0, 0f), (seven + 2e-6, 1f));
        Assert.Equal(0f, notSnapped.EvaluateAtStep(7, Rate).X);
        Assert.Equal(1f, notSnapped.EvaluateAtStep(8, Rate).X);
    }

    [Fact]
    public void EvaluateAtStep_Linear_IsExactOnKeyStepsAndProportionalBetween()
    {
        // 0 at step 0 to 15 at step 15 (1 s): the value at step k is k.
        EffectTrack track = Numbers(EffectTrackInterpolation.Linear, (0.0, 0f), (1.0, 15f));
        for (int step = 0; step <= 15; step++)
        {
            Assert.Equal(step, track.EvaluateAtStep(step, Rate).X, 4);
        }

        Assert.Equal(15f, track.EvaluateAtStep(15, Rate).X);
        Assert.Equal(15f, track.EvaluateAtStep(40, Rate).X);
    }

    [Fact]
    public void EvaluateAtStep_KeyAtLastStepOfAnElement_OnLinearRamp_ReachesItsValueExactly()
    {
        // A ramp from step 2 to step 14 reaches its end value exactly at step 14.
        EffectTrack track = Numbers(EffectTrackInterpolation.Linear, (2.0 / Rate, 1f), (14.0 / Rate, 3f));
        Assert.Equal(1f, track.EvaluateAtStep(2, Rate).X);
        Assert.Equal(2f, track.EvaluateAtStep(8, Rate).X, 5);
        Assert.Equal(3f, track.EvaluateAtStep(14, Rate).X);
    }

    [Fact]
    public void EvaluateAtStep_RejectsAClockWithoutSteps()
    {
        EffectTrack track = Numbers(EffectTrackInterpolation.Step, (0.0, 1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => track.EvaluateAtStep(0, 0));
    }

    [Theory]
    [InlineData(EffectTrackInterpolation.Step, 0f, 0f)]
    [InlineData(EffectTrackInterpolation.Linear, 2.5f, 5f)]
    [InlineData(EffectTrackInterpolation.Ease, 1.4644661f, 5f)]
    [InlineData(EffectTrackInterpolation.Accelerate, 0.625f, 2.5f)]
    [InlineData(EffectTrackInterpolation.Decelerate, 4.375f, 7.5f)]
    public void ACurveOnAKey_ReplacesTheOneOfTheTrack_OnItsSegmentOnly(EffectTrackInterpolation curve, float atAQuarter, float atTheMiddle)
    {
        var onTheKey = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        onTheKey.AddKey(0.0, Vector4.Zero, curve);
        onTheKey.AddNumberKey(1.0, 10f);
        onTheKey.AddNumberKey(2.0, 0f);
        EffectTrack onTheTrack = Numbers(curve, (0.0, 0f), (1.0, 10f));

        foreach (EffectTrack track in new[] { onTheKey, onTheTrack })
        {
            Assert.Equal(0f, track.EvaluateNumber(0.0));
            Assert.Equal(atAQuarter, track.EvaluateNumber(0.25), 5);
            Assert.Equal(atTheMiddle, track.EvaluateNumber(0.5), 5);
            Assert.Equal(10f, track.EvaluateNumber(1.0));
            Assert.Equal(atTheMiddle, track.EvaluateAtStep(1, 2).X, 5);
            Assert.Equal(10f, track.EvaluateAtStep(2, 2).X);
        }

        Assert.Equal(5f, onTheKey.EvaluateNumber(1.5), 5);
        Assert.Equal(0f, onTheKey.EvaluateNumber(2.0));
    }

    [Fact]
    public void AJump_UpWithDecelerateAndDownWithAccelerate_IsAParabola()
    {
        var height = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        height.AddKey(0.0, Vector4.Zero, EffectTrackInterpolation.Decelerate);
        height.AddKey(0.5, new Vector4(3f, 0f, 0f, 0f), EffectTrackInterpolation.Accelerate);
        height.AddNumberKey(1.0, 0f);

        for (int step = 0; step <= 20; step++)
        {
            double time = step / 20.0;
            Assert.Equal((float)(12.0 * time * (1.0 - time)), height.EvaluateNumber(time), 5);
        }

        Assert.Equal(0f, height.EvaluateNumber(1.0));
    }

    [Fact]
    public void AKeyOfBooleansOrChoices_RefusesACurve()
    {
        var flags = new EffectTrack(EffectTrackKind.Boolean, EffectTrackInterpolation.Step);
        var choices = new EffectTrack(EffectTrackKind.Enum, EffectTrackInterpolation.Step);

        Assert.Throws<ArgumentException>(() => flags.AddKey(0.0, Vector4.One, EffectTrackInterpolation.Step));
        Assert.Throws<ArgumentException>(() => choices.AddKey(0.0, Vector4.One, EffectTrackInterpolation.Linear));
        Assert.Equal(0, flags.KeyCount + choices.KeyCount);
    }

    [Fact]
    public void Evaluate_AllocatesNothing()
    {
        var number = Numbers(EffectTrackInterpolation.Ease, (0.0, 0f), (1.0, 10f), (2.0, 1f));
        var color = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Linear) { Min = 0f, Max = 1f };
        color.AddVectorKey(0.0, new Vector3(1f, 0f, 0f));
        color.AddKey(1.0, new Vector4(0f, 1f, 0f, 0f), EffectTrackInterpolation.Decelerate);
        color.AddVectorKey(2.0, new Vector3(0f, 0f, 1f));
        float sink = 0f;

        // Warm up so the JIT does not count.
        sink += number.EvaluateNumber(0.3) + color.EvaluateVector3(0.3).X + number.EvaluateAtStep(3, Rate, 2f).X;

        long before = AllocationWindow.Start();
        for (int step = 0; step < 100; step++)
        {
            sink += number.EvaluateNumber(step * 0.03, 2f);
            sink += color.EvaluateVector3(step * 0.02).X;
            sink += number.EvaluateAtStep(step, Rate).X;
        }

        long after = GC.GetAllocatedBytesForCurrentThread();
        Assert.Equal(0L, after - before);
        Assert.True(float.IsFinite(sink));
    }
}
