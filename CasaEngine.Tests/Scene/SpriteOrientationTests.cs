using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using PhysicsWorld = CasaEngine.Framework.Application.Components.Physics.PhysicsWorld;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>The plane of a sprite that faces the camera of a view (ADR-0411): <see cref="SpriteOrientation"/> alone.</summary>
public sealed class SpriteOrientationTests
{
    private const float Tolerance = 1e-4f;

    private static readonly Vector3 SpritePosition = new(12f, -7f, 30f);

    public enum View
    {
        Front,
        Turned,
        Behind,
        Tilted,
        Rolled,
        StraightDown,
        StraightUp,
    }

    private static Quaternion OrientationOf(View view)
    {
        return view switch
        {
            View.Front => Quaternion.Identity,
            View.Turned => Quaternion.CreateFromYawPitchRoll(1.1f, 0f, 0f),
            View.Behind => Quaternion.CreateFromYawPitchRoll(MathF.PI, 0f, 0f),
            View.Tilted => Quaternion.CreateFromYawPitchRoll(0.4f, -MathF.PI / 6f, 0f),
            View.Rolled => Quaternion.CreateFromYawPitchRoll(-0.7f, -0.5f, 0.6f),
            View.StraightDown => Quaternion.CreateFromYawPitchRoll(0.4f, -MathHelper.PiOver2, 0f),
            _ => Quaternion.CreateFromYawPitchRoll(0.4f, MathHelper.PiOver2, 0f),
        };
    }

    private static Matrix ViewOf(Quaternion orientation, Vector3 position)
    {
        return Matrix.Invert(Matrix.CreateFromQuaternion(orientation) * Matrix.CreateTranslation(position));
    }

    private static void AssertVector(Vector3 expected, Vector3 actual, string what)
    {
        Assert.True((expected - actual).Length() <= Tolerance, $"{what}: expected {expected}, got {actual}");
    }

    private static Vector3 Axis(Matrix plane, Vector3 axis) => Vector3.TransformNormal(axis, plane);

    [Fact]
    public void TheBasisOfAView_IsTheAxesAndThePositionOfItsCamera()
    {
        Quaternion orientation = OrientationOf(View.Rolled);
        var position = new Vector3(100f, 40f, -25f);

        var basis = new ViewBasis(ViewOf(orientation, position));

        AssertVector(Vector3.Transform(Vector3.Right, orientation), basis.Right, "right");
        AssertVector(Vector3.Transform(Vector3.Up, orientation), basis.Up, "up");
        AssertVector(Vector3.Transform(Vector3.Backward, orientation), basis.Backward, "backward");
        AssertVector(position, basis.Position, "position");
    }

    [Theory]
    [InlineData(View.Front)]
    [InlineData(View.Turned)]
    [InlineData(View.Behind)]
    [InlineData(View.Tilted)]
    [InlineData(View.Rolled)]
    [InlineData(View.StraightDown)]
    [InlineData(View.StraightUp)]
    public void FaceCamera_IsParallelToTheScreen_WhereverTheSpriteIsInTheFrame(View view)
    {
        Matrix viewMatrix = ViewOf(OrientationOf(view), new Vector3(3f, 4f, 5f));

        Matrix plane = SpriteOrientation.ComputeFacingPlane(SpriteOrientationMode.FaceCamera, SpritePosition, new Vector3(2f, 3f, 1f),
            new ViewBasis(viewMatrix), Vector3.Up);

        Matrix inView = plane * viewMatrix;
        AssertVector(new Vector3(2f, 0f, 0f), Axis(inView, Vector3.UnitX), "x on the screen");
        AssertVector(new Vector3(0f, 3f, 0f), Axis(inView, Vector3.UnitY), "y on the screen");
        AssertVector(new Vector3(0f, 0f, 1f), Axis(inView, Vector3.UnitZ), "normal toward the viewer");
        Assert.Equal(SpritePosition, plane.Translation);
    }

    [Theory]
    [InlineData(View.Front, false)]
    [InlineData(View.Turned, false)]
    [InlineData(View.Behind, false)]
    [InlineData(View.Tilted, false)]
    [InlineData(View.Rolled, false)]
    [InlineData(View.Tilted, true)]
    [InlineData(View.Rolled, true)]
    public void FaceCameraUpright_StandsOnTheVerticalAxis_AndTurnsTowardTheCamera(View view, bool zUp)
    {
        //  A world whose vertical axis is +Z is the Y-up world tipped a quarter turn about x.
        Quaternion toWorld = zUp ? Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathHelper.PiOver2) : Quaternion.Identity;
        Vector3 vertical = zUp ? Vector3.UnitZ : Vector3.UnitY;
        Quaternion orientation = Quaternion.Concatenate(OrientationOf(view), toWorld);

        Matrix plane = SpriteOrientation.ComputeFacingPlane(SpriteOrientationMode.FaceCameraUpright, SpritePosition, new Vector3(2f, 3f, 1f),
            new ViewBasis(ViewOf(orientation, Vector3.Zero)), vertical);

        Vector3 backward = Vector3.Transform(Vector3.Backward, orientation);
        Vector3 expectedNormal = Vector3.Normalize(backward - vertical * Vector3.Dot(backward, vertical));
        AssertVector(vertical * 3f, Axis(plane, Vector3.UnitY), "up");
        AssertVector(expectedNormal, Axis(plane, Vector3.UnitZ), "normal");
        AssertVector(Vector3.Cross(vertical, expectedNormal) * 2f, Axis(plane, Vector3.UnitX), "right");
        Assert.Equal(SpritePosition, plane.Translation);
    }

    [Theory]
    [InlineData(View.StraightDown, -1f)]
    [InlineData(View.StraightUp, 1f)]
    public void FaceCameraUpright_UnderAVerticalCamera_IsTheLimitOfTheNearlyVerticalOne(View view, float sign)
    {
        var exact = new ViewBasis(ViewOf(OrientationOf(view), Vector3.Zero));
        var nearly = new ViewBasis(ViewOf(Quaternion.CreateFromYawPitchRoll(0.4f, sign * (MathHelper.PiOver2 - 0.001f), 0f), Vector3.Zero));

        Matrix plane = SpriteOrientation.ComputeFacingPlane(SpriteOrientationMode.FaceCameraUpright, SpritePosition, Vector3.One, in exact, Vector3.Up);
        Matrix limit = SpriteOrientation.ComputeFacingPlane(SpriteOrientationMode.FaceCameraUpright, SpritePosition, Vector3.One, in nearly, Vector3.Up);

        foreach (float term in Matrix.ToFloatArray(plane))
        {
            Assert.True(float.IsFinite(term));
        }

        Assert.True((Axis(plane, Vector3.UnitZ) - Axis(limit, Vector3.UnitZ)).Length() < 1e-3f, $"{Axis(plane, Vector3.UnitZ)} / {Axis(limit, Vector3.UnitZ)}");
        AssertVector(Vector3.UnitY, Axis(plane, Vector3.UnitY), "up");
    }

    [Fact]
    public void AHorizontalDirection_IsAUnitVector_EvenWithoutADirection()
    {
        var basis = new ViewBasis(ViewOf(OrientationOf(View.StraightDown), Vector3.Zero));

        foreach (Vector3 vertical in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
        {
            foreach (Vector3 toViewer in new[] { Vector3.Zero, vertical, -vertical, vertical * 500f })
            {
                Vector3 direction = basis.GetHorizontalDirection(toViewer, vertical);
                Assert.Equal(1f, direction.Length(), Tolerance);
                Assert.Equal(0f, Vector3.Dot(direction, vertical), Tolerance);
            }
        }
    }

    [Theory]
    [InlineData(SpriteOrientationMode.Planar)]
    [InlineData(SpriteOrientationMode.World)]
    public void AModeThatDoesNotFaceTheCamera_IsRefused(SpriteOrientationMode mode)
    {
        Assert.False(SpriteOrientation.FacesCamera(mode));
        Assert.Throws<ArgumentOutOfRangeException>(() => SpriteOrientation.ComputeFacingPlane(mode, Vector3.Zero, Vector3.One, default, Vector3.Up));
    }

    [Fact]
    public void TheVerticalAxisOfAWorld_IsTheOneOfItsSimulationSpace_OrYWithoutPhysics()
    {
        var world = new World();
        Assert.Equal(Vector3.UnitY, world.VerticalAxis);

        using var physics = new PhysicsWorld(useExternalViewManagement: false, spacePolicy: new Identity3dZUpSimulationSpacePolicy());
        typeof(World).GetProperty(nameof(World.PhysicsWorld))!.SetValue(world, physics);
        Assert.Equal(Vector3.UnitZ, world.VerticalAxis);
    }

    [Fact]
    public void ThePlane_AllocatesNothing()
    {
        Matrix view = ViewOf(OrientationOf(View.Rolled), Vector3.Zero);
        Matrix sum = SpriteOrientation.ComputeFacingPlane(SpriteOrientationMode.FaceCameraUpright, SpritePosition, Vector3.One, new ViewBasis(view), Vector3.Up);

        long before = AllocationWindow.Start();
        for (int index = 0; index < 200; index++)
        {
            var basis = new ViewBasis(view);
            sum += SpriteOrientation.ComputeFacingPlane(SpriteOrientationMode.FaceCamera, SpritePosition, Vector3.One, in basis, Vector3.Up);
            sum += SpriteOrientation.ComputeFacingPlane(SpriteOrientationMode.FaceCameraUpright, SpritePosition, Vector3.One, in basis, Vector3.Up);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.True(float.IsFinite(sum.M11));
    }
}
