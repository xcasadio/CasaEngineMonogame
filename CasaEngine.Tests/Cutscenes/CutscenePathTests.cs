using System.Globalization;
using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>ADR-0638: the trajectory, the speed and the turn of a FollowPath.</summary>
public sealed class CutscenePathTests
{
    [Fact]
    public void ASmoothPath_IsExactlyOnEachPointAtItsTime()
    {
        FollowPathPoint[] points = Points((0f, 0, 0, 0), (0.7f, 1, 0, 0), (1f, 1.3f, 2, 1), (3f, -4, 2, 1), (3.5f, -4, 5, 0));
        CutscenePath path = Build(points, FollowPathShape.Smooth, FollowPathEase.InOut);

        foreach (FollowPathPoint point in points)
        {
            Assert.Equal(point.Position!.Value, path.PositionAt(point.Time!.Value));
        }

        Assert.Equal(points[0].Position!.Value, path.PositionAt(-1));
        Assert.Equal(points[^1].Position!.Value, path.PositionAt(99));
    }

    [Fact]
    public void ASmoothPath_MakesNoLoopBetweenTwoClosePointsBeforeAFarOne()
    {
        CutscenePath path = Build(Points((0f, 0, 0, 0), (1f, 10, 0, 0), (2f, 10, 0.2f, 0), (3f, 30, 10, 0)), FollowPathShape.Smooth);

        float previous = 0f;
        for (int step = 0; step <= 200; step++)
        {
            Vector3 position = path.PositionAt(1 + step / 200.0);

            Assert.InRange(position.Y, previous - 1e-4f, 0.2f + 1e-4f);
            Assert.InRange(position.X, 9f, 11f);
            previous = position.Y;
        }
    }

    [Fact]
    public void TheHeightOfASmoothPath_StaysBetweenThoseOfTheTwoPointsOfEachSegment()
    {
        FollowPathPoint[] points = Points((0f, 0, 0, 0), (1f, 2, 0, 0), (2f, 4, 1, 1), (3f, 6, 1, 1), (4f, 7, 4, 0.5f));
        CutscenePath path = Build(points, FollowPathShape.Smooth);

        for (int segment = 0; segment < points.Length - 1; segment++)
        {
            float a = points[segment].Position!.Value.Z;
            float b = points[segment + 1].Position!.Value.Z;
            for (int step = 0; step <= 100; step++)
            {
                float height = path.PositionAt(segment + step / 100.0).Z;

                Assert.InRange(height, MathF.Min(a, b) - 1e-5f, MathF.Max(a, b) + 1e-5f);
            }
        }
    }

    [Fact]
    public void ASmoothPathOfTwoPoints_IsTheStraightLine()
    {
        CutscenePath path = Build(Points((0f, 0, 0, 0), (2f, 4, 2, 1)), FollowPathShape.Smooth);

        for (int step = 0; step <= 20; step++)
        {
            Vector3 position = path.PositionAt(step / 10.0);

            AssertNear(new Vector3(4f, 2f, 1f) * (step / 20f), position, 1e-3f);
        }
    }

    [Theory]
    [InlineData(FollowPathShape.Linear, FollowPathEase.InOut)]
    [InlineData(FollowPathShape.Smooth, FollowPathEase.None)]
    [InlineData(FollowPathShape.Smooth, FollowPathEase.InOut)]
    public void TheEntity_NeverGoesBack_AndItsSpeedDoesNotJump(FollowPathShape shape, FollowPathEase ease)
    {
        // Along X only, with unequal speeds: the abscissa is the distance.
        CutscenePath path = Build(Points((0f, 0, 0, 0), (1f, 1, 0, 0), (1.5f, 5, 0, 0), (4f, 6, 0, 0)), shape, ease);

        const double step = 1e-3;
        float previous = path.PositionAt(0).X;
        double previousSpeed = double.NaN;
        for (double time = step; time <= 4; time += step)
        {
            float x = path.PositionAt(time).X;
            double speed = (x - previous) / step;

            Assert.True(speed >= -1e-3, $"goes back at {time}");
            if (!double.IsNaN(previousSpeed))
            {
                Assert.True(Math.Abs(speed - previousSpeed) < 0.2, $"speed jumps at {time}: {previousSpeed} to {speed}");
            }

            previous = x;
            previousSpeed = speed;
        }
    }

    [Theory]
    [InlineData(FollowPathShape.Linear)]
    [InlineData(FollowPathShape.Smooth)]
    public void TimesProportionalToTheDistances_GiveAConstantSpeed(FollowPathShape shape)
    {
        CutscenePath path = Build(Points((0f, 0, 0, 0), (1f, 2, 0, 0), (1.5f, 3, 0, 0), (4f, 8, 0, 0)), shape);

        for (int step = 0; step <= 40; step++)
        {
            Assert.Equal(step * 0.2f, path.PositionAt(step * 0.1).X, 2);
        }
    }

    [Theory]
    [InlineData(FollowPathEase.In, true, false)]
    [InlineData(FollowPathEase.Out, false, true)]
    [InlineData(FollowPathEase.InOut, true, true)]
    public void AnEasedEnd_IsAtRest(FollowPathEase ease, bool startsAtRest, bool endsAtRest)
    {
        CutscenePath path = Build(Points((0f, 0, 0, 0), (2f, 2, 0, 0)), FollowPathShape.Linear, ease);

        float start = path.PositionAt(0.01).X / 0.01f;
        float end = (2f - path.PositionAt(1.99).X) / 0.01f;

        Assert.Equal(startsAtRest, start < 0.1f);
        Assert.Equal(endsAtRest, end < 0.1f);
    }

    [Theory]
    [InlineData(FollowPathShape.Linear)]
    [InlineData(FollowPathShape.Smooth)]
    public void TwoPointsAtTheSamePlace_AreAWait(FollowPathShape shape)
    {
        var place = new Vector3(2f, 0f, 0f);
        CutscenePath path = Build(Points((0f, 0, 0, 0), (1f, 2, 0, 0), (2f, 2, 0, 0), (3f, 4, 2, 0)), shape, FollowPathEase.InOut);

        for (int step = 0; step <= 10; step++)
        {
            Assert.Equal(place, path.PositionAt(1 + step / 10.0));
        }

        Assert.NotEqual(place, path.PositionAt(2.5));
    }

    [Fact]
    public void OnePoint_AndPointsAllAtOnePlace_StayThere()
    {
        Assert.Equal(new Vector3(1f, 2f, 3f), Build(Points((1f, 1, 2, 3)), FollowPathShape.Smooth, FollowPathEase.InOut).PositionAt(5));
        CutscenePath still = Build(Points((0f, 1, 2, 3), (1f, 1, 2, 3)), FollowPathShape.Smooth);

        Assert.Equal(new Vector3(1f, 2f, 3f), still.PositionAt(0.5));
        Assert.False(still.TryGetHeading(0.5, out _));
    }

    [Fact]
    public void AVerticalSegment_IsClimbedStraight_AndKeepsTheHeading()
    {
        CutscenePath path = Build(Points((0f, 0, 0, 0), (1f, 2, 0, 0), (2f, 2, 0, 3), (3f, 4, 0, 3)), FollowPathShape.Smooth);

        Vector3 middle = path.PositionAt(1.5);

        Assert.Equal(2f, middle.X, 4);
        Assert.InRange(middle.Z, 0.1f, 2.9f);
        Assert.True(path.TryGetHeading(1.5, out Vector3 heading));
        AssertNear(Vector3.UnitX, heading, 1e-3f);
    }

    [Theory]
    [InlineData(0.75, 0f)]
    [InlineData(1.0, 45f)]
    [InlineData(1.25, 90f)]
    public void ARightAngle_TurnsOverTheTurnTime_CentredOnThePoint(double time, float degrees)
    {
        CutscenePath path = Build(Points((0f, 0, 0, 0), (1f, 1, 0, 0), (2f, 1, 1, 0)), turnSeconds: 0.5f);

        Assert.True(path.TryGetHeading(time, out Vector3 heading));

        Assert.Equal(degrees, MathHelper.ToDegrees(MathF.Atan2(heading.Y, heading.X)), 2);
    }

    [Fact]
    public void WithoutTurnTime_ALinearPathTurnsAtThePoint()
    {
        CutscenePath path = Build(Points((0f, 0, 0, 0), (1f, 1, 0, 0), (2f, 1, 1, 0)));

        Assert.True(path.TryGetHeading(0.999, out Vector3 before));
        Assert.True(path.TryGetHeading(1.001, out Vector3 after));

        AssertNear(Vector3.UnitX, before, 1e-4f);
        AssertNear(Vector3.UnitY, after, 1e-4f);
    }

    [Fact]
    public void BeyondTheEnds_TheHeadingIsThatOfTheEnds()
    {
        CutscenePath path = Build(Points((0f, 0, 0, 0), (1f, 1, 0, 0), (1.1f, 1, 1, 0)), turnSeconds: 0.5f);

        Assert.True(path.TryGetHeading(double.NegativeInfinity, out Vector3 start));
        Assert.True(path.TryGetHeading(double.PositiveInfinity, out Vector3 end));

        AssertNear(Vector3.UnitX, start, 1e-4f);
        AssertNear(Vector3.UnitY, end, 1e-4f);
    }

    [Fact]
    public void AnExactHalfTurn_TurnsTheSameWay_WhateverTheDirection()
    {
        foreach (var (x, y) in new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0.6f, 0.8f) })
        {
            CutscenePath path = Build(Points((0f, 0, 0, 0), (1f, x, y, 0), (2f, 0, 0, 0)), turnSeconds: 0.5f);

            Assert.True(path.TryGetHeading(1.0, out Vector3 heading));

            // Half way through: a quarter turn counter-clockwise seen from above.
            AssertNear(new Vector3(-y, x, 0f), heading, 1e-3f);
        }
    }

    [Fact]
    public void Reading_AllocatesNothing()
    {
        CutscenePath path = Build(
            Points((0f, 0, 0, 0), (1f, 2, 0, 0), (2f, 3, 2, 1), (3f, 0, 4, 1)), FollowPathShape.Smooth, FollowPathEase.InOut, 0.3f);
        Read(path);

        long before = AllocationWindow.Start();
        Read(path);
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private static void Read(CutscenePath path)
    {
        for (int step = 0; step <= 300; step++)
        {
            path.PositionAt(step / 100.0);
            path.TryGetHeading(step / 100.0, out _);
        }
    }

    private static CutscenePath Build(
        FollowPathPoint[] points,
        FollowPathShape shape = FollowPathShape.Linear,
        FollowPathEase ease = FollowPathEase.None,
        float turnSeconds = 0f)
    {
        var path = new CutscenePath();
        path.SetPoints(points, shape, ease, Vector3.UnitZ, turnSeconds);
        return path;
    }

    private static FollowPathPoint[] Points(params (float Time, float X, float Y, float Z)[] points)
        => points.Select(point => new FollowPathPoint { Time = point.Time, Position = new Vector3(point.X, point.Y, point.Z) }).ToArray();

    private static void AssertNear(Vector3 expected, Vector3 actual, float tolerance)
        => Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");

    // A file written by hand can hold any of these: the validator reports them, and reading the path must never throw.
    [Theory]
    [InlineData("0:0,1:1,1:1,2:2")]   // two points in a row at the same time and place
    [InlineData("0:0,1:1,1:3,2:4")]   // same time, two places
    [InlineData("0:0,0:0")]           // two points, no duration
    [InlineData("0:0,0:2")]
    [InlineData("1:0,1:1,1:2")]       // the whole path without duration
    [InlineData("0:0,1:0,2:0")]       // every point at the same place
    [InlineData("1:1,1:1,1:1")]
    [InlineData("2:0,1:1,0:2")]       // times going back
    [InlineData("1:5")]               // one point
    public void AMalformedOrDegeneratePath_IsReadWithoutAnException(string text)
    {
        var points = text.Split(',').Select(part => part.Split(':')).Select(part => new FollowPathPoint
        {
            Time = float.Parse(part[0], CultureInfo.InvariantCulture),
            Position = new Vector3(float.Parse(part[1], CultureInfo.InvariantCulture), 0f, 0f),
        }).ToList();
        foreach (FollowPathShape shape in Enum.GetValues<FollowPathShape>())
        {
            foreach (FollowPathEase ease in Enum.GetValues<FollowPathEase>())
            {
                foreach (float turnSeconds in new[] { 0f, 0.5f })
                {
                    var path = new CutscenePath();
                    path.SetPoints(points, shape, ease, Vector3.Up, turnSeconds);
                    for (int step = -5; step <= 25; step++)
                    {
                        Vector3 position = path.PositionAt(step / 10d);
                        Assert.True(float.IsFinite(position.X) && float.IsFinite(position.Y) && float.IsFinite(position.Z), $"{shape} {ease} at {step}: {position}");
                        if (path.TryGetHeading(step / 10d, out Vector3 heading))
                        {
                            Assert.True(float.IsFinite(heading.X) && float.IsFinite(heading.Z), $"{shape} {ease} heading at {step}");
                        }
                    }
                }
            }
        }
    }
}
