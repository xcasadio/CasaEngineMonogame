using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>The angle from the forward of an entity to the camera, and the direction shown for it.</summary>
public class DirectionalSpriteViewTests
{
    private static readonly Vector3 Position = new(12f, 3f, -7f);
    private static readonly Matrix Perspective = Matrix.CreatePerspectiveFieldOfView(0.8f, 16f / 9f, 0.1f, 1000f);
    private static readonly Matrix Orthographic = Matrix.CreateOrthographic(100f, 60f, 0.1f, 1000f);

    private static ViewBasis Camera(Vector3 from, Vector3 target, Vector3 up) => new(Matrix.CreateLookAt(from, target, up));

    private static float Angle(Matrix pose, Vector3 cameraOffset, Vector3? verticalAxis = null)
    {
        var up = verticalAxis ?? Vector3.Up;
        var camera = Camera(Position + cameraOffset, Position, up);
        return DirectionalSpriteView.ComputeAngleDegrees(in pose, Position, in camera, in Perspective, up);
    }

    private static void AssertAngle(float expected, float actual)
    {
        Assert.InRange(actual, 0f, 359.99999f);
        Assert.True(DirectionalAnimation2dAngles.Distance(expected, actual) < 0.01f, $"expected {expected}, got {actual}");
    }

    private static List<DirectionalAnimation2dDirection> Directions(params float[] angles)
        => angles.Select(angle => new DirectionalAnimation2dDirection { AngleDegrees = angle }).ToList();

    [Theory]
    [InlineData(0f, 0f, -20f, 0f)]
    [InlineData(-20f, 0f, 0f, 90f)]
    [InlineData(0f, 0f, 20f, 180f)]
    [InlineData(20f, 0f, 0f, 270f)]
    [InlineData(-20f, 35f, -20f, 45f)]
    [InlineData(20f, -8f, -20f, 315f)]
    public void TheAngle_GoesFromTheFrontToTheLeft_WhateverTheHeight(float x, float y, float z, float expected)
        => AssertAngle(expected, Angle(Matrix.Identity, new Vector3(x, y, z)));

    [Theory]
    [InlineData(180f, 180f)]
    [InlineData(90f, 270f)]
    [InlineData(-30f, 30f)]
    public void AnEntityThatTurns_ChangesTheAngle(float yawDegrees, float expected)
        => AssertAngle(expected, Angle(Matrix.CreateRotationY(MathHelper.ToRadians(yawDegrees)), new Vector3(0f, 0f, -20f)));

    [Fact]
    public void APitchedOrRolledEntity_KeepsItsHeading()
    {
        var pose = Matrix.CreateRotationZ(0.7f) * Matrix.CreateRotationX(-0.9f) * Matrix.CreateRotationY(MathHelper.PiOver2);

        AssertAngle(270f, Angle(pose, new Vector3(0f, 5f, -20f)));
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void ACameraExactlyAboveOrBelow_UsesItsTop_AsTheLimitOfACameraThatTips(float side)
    {
        //  The limit of a camera in front of the entity that climbs, or goes down, to the vertical.
        var top = new Vector3(0f, 0f, side);
        var camera = Camera(Position + new Vector3(0f, 30f * side, 0f), Position, top);

        AssertAngle(0f, DirectionalSpriteView.ComputeAngleDegrees(Matrix.Identity, Position, in camera, in Perspective, Vector3.Up));
        AssertAngle(0f, Angle(Matrix.Identity, new Vector3(0f, 30f * side, -0.01f)));
    }

    [Fact]
    public void ACameraOnTheEntity_GivesAFiniteAngle()
    {
        var camera = Camera(Position, Position + Vector3.Forward, Vector3.Up);

        Assert.InRange(DirectionalSpriteView.ComputeAngleDegrees(Matrix.Identity, Position, in camera, in Perspective, Vector3.Up), 0f, 360f);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void AnEntityThatLooksStraightUpOrDown_KeepsTheHeadingOfItsPose(float pitchSign)
    {
        //  Pitched a quarter turn: the angle is the one of the same pose a hair before the vertical.
        var pose = Matrix.CreateRotationX(MathHelper.PiOver2 * pitchSign);
        var almost = Matrix.CreateRotationX((MathHelper.PiOver2 - 0.01f) * pitchSign);
        var camera = new Vector3(0f, 0f, -20f);

        AssertAngle(Angle(almost, camera), Angle(pose, camera));
        AssertAngle(0f, Angle(pose, camera));
    }

    [Fact]
    public void APerspectiveCamera_UsesItsPosition_AndAnOrthographicOneItsLook()
    {
        //  Looks along +Z, but stands to the left of the entity.
        var camera = Camera(Position + new Vector3(-20f, 0f, -20f), Position + new Vector3(-20f, 0f, 0f), Vector3.Up);

        AssertAngle(45f, DirectionalSpriteView.ComputeAngleDegrees(Matrix.Identity, Position, in camera, in Perspective, Vector3.Up));
        AssertAngle(0f, DirectionalSpriteView.ComputeAngleDegrees(Matrix.Identity, Position, in camera, in Orthographic, Vector3.Up));
    }

    [Fact]
    public void AVerticalAxisZ_MeasuresAroundIt()
    {
        //  Stands on +Z and faces +Y; its left is then -X.
        var pose = Matrix.CreateWorld(Vector3.Zero, Vector3.UnitY, Vector3.UnitZ);

        AssertAngle(0f, Angle(pose, new Vector3(0f, 20f, 9f), Vector3.UnitZ));
        AssertAngle(90f, Angle(pose, new Vector3(-20f, 0f, 9f), Vector3.UnitZ));
        AssertAngle(0f, Angle(Matrix.Identity, new Vector3(0f, 20f, 9f), Vector3.UnitZ));
    }

    [Theory]
    [InlineData(1, 200f, 0)]
    [InlineData(4, 44f, 0)]
    [InlineData(4, 46f, 1)]
    [InlineData(4, 314f, 3)]
    [InlineData(4, 316f, 0)]
    [InlineData(5, 37f, 1)]
    [InlineData(5, 325f, 0)]
    [InlineData(5, 320f, 4)]
    [InlineData(8, 350f, 0)]
    [InlineData(8, 337f, 7)]
    [InlineData(8, 180f, 4)]
    public void TheNearestDirection_IsShown_AcrossTheTurn(int count, float angle, int expected)
        => Assert.Equal(expected, DirectionalAnimation2dAngles.FindNearest(
            Directions(Enumerable.Range(0, count).Select(index => index * 360f / count).ToArray()), angle));

    [Theory]
    [InlineData(45f)]
    [InlineData(45.0001f)]
    [InlineData(44.9999f)]
    public void ATie_GivesTheFirstOfTheList(float angle)
    {
        Assert.Equal(0, DirectionalAnimation2dAngles.FindNearest(Directions(0f, 90f), angle));
        Assert.Equal(0, DirectionalAnimation2dAngles.FindNearest(Directions(90f, 0f), angle));
        Assert.Equal(0, DirectionalAnimation2dAngles.FindNearest(Directions(-90f, 90f), 180f));
    }

    [Fact]
    public void AnEmptyList_HasNoDirection() => Assert.Equal(-1, DirectionalAnimation2dAngles.FindNearest(Directions(), 10f));

    [Fact]
    public void MeasuringAndSelecting_AllocateNothing()
    {
        var directions = Directions(0f, 72f, 144f, 216f, 288f);
        var camera = Camera(Position + new Vector3(4f, 5f, 6f), Position, Vector3.Up);
        var sum = 0;
        for (var index = 0; index < 100; index++)
        {
            sum += DirectionalAnimation2dAngles.FindNearest(directions, index);
        }

        long before = AllocationWindow.Start();
        for (var index = 0; index < 1000; index++)
        {
            var angle = DirectionalSpriteView.ComputeAngleDegrees(Matrix.Identity, Position, in camera, in Perspective, Vector3.Up);
            sum += DirectionalAnimation2dAngles.FindNearest(directions, angle + index);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(sum > 0);
    }
}
