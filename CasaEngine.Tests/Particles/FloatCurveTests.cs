using CasaEngine.Framework.Particles.Authoring;
using Xunit;

namespace CasaEngine.Tests.Particles;

public class FloatCurveTests
{
    [Fact]
    public void Evaluate_WithNoKeys_ReturnsZero()
    {
        var curve = new FloatCurve();

        Assert.Equal(0.0f, curve.Evaluate(0.5f));
    }

    [Fact]
    public void Average_OfAConstantCurve_IsExactlyItsValue()
    {
        var curve = FloatCurve.Constant(0.1f);
        for (int step = 0; step < 100; step++)
        {
            Assert.Equal(0.1f, curve.Average(step / 100f, (step + 1) / 100f));
        }
    }

    [Theory]
    [InlineData(0f, 1f, 3f)]
    [InlineData(0f, 0.5f, 2f)]
    [InlineData(0.25f, 0.75f, 3f)]
    [InlineData(-1f, 0f, 1f)]
    [InlineData(-1f, 1f, 2f)]
    [InlineData(1f, 2f, 5f)]
    [InlineData(0.5f, 0.5f, 3f)]
    [InlineData(0.5f, 0.25f, 3f)]
    public void Average_OfALinearCurve_HoldsTheEndValuesOutsideTheKeys(float from, float to, float expected)
    {
        var curve = new FloatCurve();
        curve.AddKey(0f, 1f);
        curve.AddKey(1f, 5f);
        Assert.Equal(expected, curve.Average(from, to), 6);
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(0.05f, 0.1f)]
    [InlineData(0.15f, 0.65f)]
    [InlineData(0.45f, 0.55f)]
    [InlineData(0.85f, 0.95f)]
    public void RampAverage_IsTheMeanUnderARamp_AcrossKeysStepsAndHeldEnds(float from, float to)
    {
        var curve = new FloatCurve();
        curve.AddKey(0.1f, 2f);
        curve.AddKey(0.5f, -1f);
        curve.AddKey(0.5f, 3f);
        curve.AddKey(0.9f, 0.5f);
        double sum = 0d;
        const int parts = 100000;
        for (int part = 0; part < parts; part++)
        {
            double ramp = (part + 0.5) / parts;
            sum += ramp * curve.Evaluate((float)(from + (to - from) * ramp));
        }
        Assert.Equal(sum / parts, curve.RampAverage(from, to), 4);
        Assert.Equal(0.35f, FloatCurve.Constant(0.7f).RampAverage(from, to), 6);
        Assert.Equal(1f, curve.RampAverage(0.1f, 0.1f));
        Assert.Equal(0f, new FloatCurve().RampAverage(from, to));
    }

    [Fact]
    public void Average_OfAnEmptyCurve_IsZero() => Assert.Equal(0f, new FloatCurve().Average(0f, 1f));

    [Fact]
    public void Average_OfSeveralKeysAndAStep_IsTheAreaUnderThem()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.2f, 1f);
        curve.AddKey(0.4f, 3f);
        curve.AddKey(0.4f, -1f);
        curve.AddKey(0.8f, 1f);

        // 0.2 * 1 + 0.2 * 2 + 0.4 * 0 + 0.2 * 1
        Assert.Equal(0.8f, curve.Average(0f, 1f), 6);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(15)]
    [InlineData(60)]
    public void Average_OfThePartsOfAnInterval_GivesTheAverageOfTheWhole(int parts)
    {
        FloatCurve curve = FloatCurve.Pop();
        double sum = 0;
        for (int part = 0; part < parts; part++)
        {
            sum += curve.Average((float)part / parts, (float)(part + 1) / parts);
        }
        Assert.Equal(curve.Average(0f, 1f), (float)(sum / parts), 5);
    }

    [Fact]
    public void AddKey_InsertsKeysInTimeOrder()
    {
        var curve = new FloatCurve();
        curve.AddKey(1.0f, 3.0f);
        curve.AddKey(0.0f, 1.0f);
        curve.AddKey(0.5f, 2.0f);

        Assert.Equal(0.0f, curve.Keys[0].Time);
        Assert.Equal(0.5f, curve.Keys[1].Time);
        Assert.Equal(1.0f, curve.Keys[2].Time);
    }

    [Fact]
    public void Evaluate_InterpolatesLinearlyBetweenKeys()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.0f, 2.0f);
        curve.AddKey(1.0f, 6.0f);

        Assert.Equal(4.0f, curve.Evaluate(0.5f));
    }

    [Fact]
    public void Evaluate_ClampsOutsideNormalizedTime()
    {
        var curve = new FloatCurve();
        curve.AddKey(0.25f, 2.0f);
        curve.AddKey(0.75f, 6.0f);

        Assert.Equal(2.0f, curve.Evaluate(-1.0f));
        Assert.Equal(6.0f, curve.Evaluate(2.0f));
    }

    [Fact]
    public void Presets_ReturnExpectedValues()
    {
        Assert.Equal(3.0f, FloatCurve.Constant(3.0f).Evaluate(0.35f));
        Assert.Equal(0.5f, FloatCurve.FadeIn().Evaluate(0.5f));
        Assert.Equal(0.5f, FloatCurve.FadeOut().Evaluate(0.5f));
        Assert.Equal(1.0f, FloatCurve.Bell().Evaluate(0.5f));
        Assert.Equal(1.0f, FloatCurve.Pulse().Evaluate(0.5f));
    }
}