using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The law of the path of an effect element, as pure functions (ADR-0411).</summary>
public sealed class EffectPathTests
{
    private static readonly Vector3 From = new(1f, 2f, 3f);
    private static readonly Vector3 To = new(7f, 2f, 3f);

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, was {actual}");

    private static EffectPathFrame Frame(Vector3 from, Vector3 to, Vector3 up)
    {
        Assert.True(EffectPath.TryGetFrame(from, to, up, out EffectPathFrame frame));
        return frame;
    }

    [Theory]
    [InlineData(0f, 1f)]
    [InlineData(0.25f, 2.5f)]
    [InlineData(1f, 7f)]
    [InlineData(1.5f, 10f)]
    public void OnTheLine_TheProgressGoesFromOneAnchorToTheOther_AndPastIt(float progress, float x)
        => AssertNear(new Vector3(x, 2f, 3f), EffectPath.Position(From, To, progress, Frame(From, To, Vector3.Up), Vector2.Zero, Vector2.Zero));

    [Fact]
    public void AtItsEnds_AnArcIsExactlyOnTheAnchors()
    {
        var from = new Vector3(0.1f, 0.7f, -1234.5f);
        var to = new Vector3(33.3f, -0.3f, 777.7f);
        EffectPathFrame frame = Frame(from, to, Vector3.Up);

        Assert.Equal(from, EffectPath.Position(from, to, 0f, frame, new Vector2(3f, 5f), Vector2.Zero));
        Assert.Equal(to, EffectPath.Position(from, to, 1f, frame, new Vector2(3f, 5f), Vector2.Zero));
    }

    [Fact]
    public void TheTopOfAnArc_IsAtItsValuesFromTheLine_TheSideToTheRightOfTheArrival()
    {
        EffectPathFrame frame = Frame(From, To, Vector3.Up);

        AssertNear(new Vector3(4f, 4f, 3f), EffectPath.Position(From, To, 0.5f, frame, new Vector2(0f, 2f), Vector2.Zero));
        // Looking along +X with Y up, the right is +Z.
        AssertNear(new Vector3(4f, 2f, 4f), EffectPath.Position(From, To, 0.5f, frame, new Vector2(1f, 0f), Vector2.Zero));
        AssertNear(new Vector3(2.5f, 3.5f, 3f), EffectPath.Position(From, To, 0.25f, frame, new Vector2(0f, 2f), Vector2.Zero));
    }

    [Fact]
    public void InAWorldWhoseUpIsZ_AnArcRisesAlongZ()
        => AssertNear(new Vector3(4f, 2f, 5f), EffectPath.Position(From, To, 0.5f, Frame(From, To, Vector3.UnitZ), new Vector2(0f, 2f), Vector2.Zero));

    [Theory]
    [InlineData(0.0, 0f, 0f)]
    [InlineData(0.125, 0f, 1f)]
    [InlineData(0.375, 0f, -1f)]
    [InlineData(0.0, 90f, 1f)]
    [InlineData(1000.125, 0f, 1f)]
    public void AnOscillation_IsASineOfTheAge(double age, float phase, float expected)
        => Assert.Equal(expected, EffectPath.Oscillation(age, 2f, phase), 4);

    [Fact]
    public void AVerticalOrEmptyPath_HasNoFrame_AndTheOneOfTheWorldIsFinite()
    {
        Assert.False(EffectPath.TryGetFrame(From, From, Vector3.Up, out _));
        Assert.False(EffectPath.TryGetFrame(From, From + Vector3.Up, Vector3.Up, out _));
        Assert.False(EffectPath.TryGetFrame(From, new Vector3(float.NaN), Vector3.Up, out _));

        Assert.Equal(new EffectPathFrame(Vector3.Forward, Vector3.Right, Vector3.Up), EffectPath.WorldFrame(Vector3.Up));
        EffectPathFrame zUp = EffectPath.WorldFrame(Vector3.UnitZ);
        AssertNear(Vector3.UnitY, zUp.Forward);
        AssertNear(Vector3.UnitX, zUp.Side);
        AssertNear(Vector3.UnitZ, zUp.Up);
    }

    [Fact]
    public void AProjectileInAnArc_PointsUpThenLevelThenDown()
    {
        EffectPathFrame frame = Frame(From, To, Vector3.Up);
        var arc = new Vector2(0f, 2f);

        Assert.True(Forward(0f).Y > 0.7f);
        AssertNear(Vector3.UnitX, Forward(0.5f));
        Assert.True(Forward(1f).Y < -0.7f);
        Assert.All(new[] { 0f, 0.5f, 1f }, progress => Assert.True(Up(progress).Y > 0.5f));

        Vector3 Forward(float progress) => Vector3.Transform(Vector3.Forward, Orientation(progress));
        Vector3 Up(float progress) => Vector3.Transform(Vector3.Up, Orientation(progress));
        Quaternion Orientation(float progress)
        {
            Assert.True(EffectPath.TryGetOrientation(EffectPath.Tangent(From, To, progress, frame, arc), Vector3.Up, frame, out Quaternion orientation));
            return orientation;
        }
    }

    [Fact]
    public void AVerticalTangent_IsFollowed_AndAnEmptyOneIsRefused()
    {
        EffectPathFrame frame = EffectPath.WorldFrame(Vector3.Up);
        Assert.True(EffectPath.TryGetOrientation(Vector3.Up * 3f, Vector3.Up, frame, out Quaternion orientation));
        AssertNear(Vector3.Up, Vector3.Transform(Vector3.Forward, orientation));
        Assert.False(EffectPath.TryGetOrientation(Vector3.Zero, Vector3.Up, frame, out _));
    }

    [Fact]
    public void TheDuration_IsTheDistanceOverTheSpeed()
    {
        Assert.Equal(0.5, EffectPath.Duration(From, To, 12f), 6);
        Assert.Equal(0.0, EffectPath.Duration(From, From, 12f));
    }
}
