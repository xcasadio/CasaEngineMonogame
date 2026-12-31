using CasaEngine.Core.Randomization;
using Xunit;

namespace CasaEngine.Tests.Core.Randomization;

/// <summary>The draws computed from a seed and a place (ADR-0544).</summary>
public sealed class SeededDrawTests
{
    // The values of the draw the screen transitions had before it was shared: a change would redraw every one of them.
    [Theory]
    [InlineData(0, 0, 0, 14819496)]
    [InlineData(1, 0, 0, 7239838)]
    [InlineData(5, 3, 1, 634253)]
    [InlineData(-1, 7, 2, 12876278)]
    [InlineData(int.MaxValue, 1000, 3, 10153556)]
    public void Unit_KeepsItsValues(int seed, int stream, int draw, int numerator)
    {
        Assert.Equal(numerator / (float)(1 << 24), SeededDraw.Unit(seed, stream, draw));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Unit_SpreadsOverTheWholeRange_AlongEachArgument(int argument)
    {
        var tenths = new int[10];
        for (int index = 0; index < 10_000; index++)
        {
            float unit = argument switch
            {
                0 => SeededDraw.Unit(index, 3, 4),
                1 => SeededDraw.Unit(3, index, 4),
                _ => SeededDraw.Unit(3, 4, index),
            };

            Assert.InRange(unit, 0f, 0.99999994f);
            tenths[(int)(unit * 10f)]++;
        }

        Assert.All(tenths, count => Assert.InRange(count, 850, 1150));
    }
}
