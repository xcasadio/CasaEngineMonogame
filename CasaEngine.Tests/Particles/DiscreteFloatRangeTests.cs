using CasaEngine.Framework.Particles.Authoring;
using Xunit;

namespace CasaEngine.Tests.Particles;

public sealed class DiscreteFloatRangeTests
{
    [Theory]
    [InlineData(4071982377u, 0, 1u)]
    [InlineData(3372760030u, 6, 7u)]
    [InlineData(3182258506u, 0, 8u)]
    [InlineData(1236431772u, 6, 4294967292u)]
    [InlineData(3137861301u, 5, 761949u)]
    [InlineData(1584200935u, 1, 253983u)]
    public void UniformIndexMapsExactResiduesAndRejectsTheUnevenTail(uint seed, int index, uint finalState)
    {
        // For seven residues, the last accepted raw value is 4,294,967,292. The last two seeds start in the rejected tail.
        var random = new ParticleRandom(seed);
        Assert.Equal(index, random.NextUniformIndex(7));
        Assert.Equal(finalState, random.State);
    }

    [Fact]
    public void FractionalSignedGridReachesEveryPointAndReplaysAtTheSameSeed()
    {
        var grid = new DiscreteFloatRange(-0.75f, 0.25f, 7);
        var first = new ParticleRandom(12345u);
        var replay = new ParticleRandom(12345u);
        var observed = new HashSet<float>();
        for (int draw = 0; draw < 100; draw++)
        {
            float value = grid.Sample(ref first);
            Assert.Equal(value, grid.Sample(ref replay));
            observed.Add(value);
        }

        Assert.Equal(new[] { -0.75f, -0.5f, -0.25f, 0f, 0.25f, 0.5f, 0.75f }, observed.Order());
    }

    [Fact]
    public void SingletonReturnsOriginWithoutDrawing()
    {
        var random = new ParticleRandom(83u);
        var grid = new DiscreteFloatRange(-2.5f, 0.25f, 1);
        Assert.Equal(-2.5f, grid.Sample(ref random));
        Assert.Equal(83u, random.State);
    }

    [Theory]
    [InlineData(float.NaN, 1f, 1)]
    [InlineData(float.PositiveInfinity, 1f, 1)]
    [InlineData(0f, float.PositiveInfinity, 2)]
    [InlineData(0f, 0f, 1)]
    [InlineData(0f, -1f, 3)]
    [InlineData(0f, 1f, 0)]
    [InlineData(0f, 1f, -1)]
    [InlineData(float.MaxValue, float.MaxValue, 2)]
    [InlineData(16777216f, 1f, 2)]
    [InlineData(16777215f, 2f, 5)]
    [InlineData(-16777216f, 1f, 33554434)]
    public void InvalidSupportIsRejected(float origin, float step, int count)
        => Assert.Throws<ArgumentOutOfRangeException>(() => new DiscreteFloatRange(origin, step, count));

    [Fact]
    public void DistinctGridsCrossRepresentableSpacingBoundaries()
    {
        // The middle value rounds at the boundary, but all three points remain distinct.
        var boundary = new DiscreteFloatRange(16777215f, 1.5f, 3);
        var random = new ParticleRandom(3182258506u); // First raw value is eight, selecting index one for three residues.
        Assert.Equal(16777216f, boundary.Sample(ref random));

        // All integer points in this symmetric interval are representable, including the two endpoints.
        var wide = new DiscreteFloatRange(-16777216f, 1f, 33554433);
        random = new ParticleRandom(4071982377u);
        Assert.Equal(-16777216f, wide.Sample(ref random));
    }
}
