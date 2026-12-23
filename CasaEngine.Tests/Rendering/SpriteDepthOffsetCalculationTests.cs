using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The change of the projection that brings a sprite nearer to the camera, and its near plane limit (ADR-0394).</summary>
public sealed class SpriteDepthOffsetCalculationTests
{
    private const float Near = 2f;
    private const float LocalRadius = 5f;

    private static readonly Matrix Perspective = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 16f / 9f, Near, 1000f);
    private static readonly Matrix OffCentre = Matrix.CreatePerspectiveOffCenter(-1f, 0.5f, -0.4f, 0.9f, Near, 1000f);
    private static readonly Matrix Orthographic = Matrix.CreateOrthographic(640f, 360f, Near, 1000f);
    private static readonly Matrix OrthographicBehind = Matrix.CreateOrthographicOffCenter(-300f, 340f, -100f, 260f, -500f, 1000f);

    //  A camera away from the origin of the world, turned about its three axes.
    private static readonly Matrix View = Matrix.Invert(Matrix.CreateFromYawPitchRoll(0.7f, -0.4f, 0.3f) * Matrix.CreateTranslation(300f, 120f, -80f));

    private static readonly Vector3[] Corners = [new(-4f, 3f, 0f), new(4f, 3f, 0f), new(4f, -3f, 0f), new(-4f, -3f, 0f)];

    public static TheoryData<string> Projections => new() { "perspective", "off centre", "orthographic", "orthographic from behind" };

    private static Matrix ProjectionOf(string name) => name switch
    {
        "perspective" => Perspective,
        "off centre" => OffCentre,
        "orthographic" => Orthographic,
        _ => OrthographicBehind,
    };

    //  The plane of a sprite at a depth, turned in front of the camera: 0 is parallel to the screen.
    private static Matrix PlaneAt(float depth, float turn)
    {
        return Matrix.CreateScale(2f, 3f, 1f) * Matrix.CreateRotationY(turn) * Matrix.CreateTranslation(0.1f * depth, -0.05f * depth, -depth)
            * Matrix.Invert(View);
    }

    private static Vector4 ClipOf(Vector3 local, in Matrix plane, in Matrix projection)
        => Vector4.Transform(new Vector4(Vector3.Transform(Vector3.Transform(local, plane), View), 1f), projection);

    //  The depth that the projection of the view gives the same value in the depth buffer.
    private static float DepthOf(Vector4 clip, in Matrix projection)
    {
        double value = (double)clip.Z / clip.W;
        return (float)(projection.M44 == 0f ? projection.M43 / (value + projection.M33) : (projection.M43 - value) / projection.M33);
    }

    [Theory]
    [MemberData(nameof(Projections))]
    public void TheNearPlane_IsReadInTheProjection(string projection)
    {
        Assert.Equal(projection == "orthographic from behind" ? -500f : Near, SpriteDepthOffset.GetNearPlane(ProjectionOf(projection)), 0.01f);
    }

    [Theory]
    [MemberData(nameof(Projections))]
    public void TheOriginComesNearerByTheOffset_AndThePositionOnTheScreenIsTheSameToTheLastBit(string name)
    {
        Matrix projection = ProjectionOf(name);
        foreach (float turn in new[] { 0f, 0.8f })
        {
            Matrix plane = PlaneAt(150f, turn);
            Matrix nearer = SpriteDepthOffset.Create(in plane, 40f, LocalRadius, 3, new ViewBasis(View), in projection).Apply(in projection);

            Assert.Equal(110f, DepthOf(ClipOf(Vector3.Zero, in plane, in nearer), in projection), 0.05f);
            foreach (Vector3 corner in Corners)
            {
                Vector4 before = ClipOf(corner, in plane, in projection);
                Vector4 after = ClipOf(corner, in plane, in nearer);

                Assert.Equal(before.X, after.X);
                Assert.Equal(before.Y, after.Y);
                Assert.Equal(before.W, after.W);
                //  Parallel to the screen, every point comes nearer by the offset; turned, by almost as much.
                Assert.Equal(40f, DepthOf(before, in projection) - DepthOf(after, in projection),
                    turn == 0f || projection.M44 != 0f ? 0.05f : 40f * 0.06f);
            }
        }
    }

    [Theory]
    [InlineData("perspective", 0f)]
    [InlineData("perspective", 0.8f)]
    [InlineData("off centre", 1.4f)]
    [InlineData("orthographic", 0f)]
    [InlineData("orthographic", 0.8f)]
    public void AnOffsetLargerThanTheRoom_LeavesEveryPartBehindTheNearPlane(string name, float turn)
    {
        Matrix projection = ProjectionOf(name);
        var view = new ViewBasis(View);
        Matrix plane = PlaneAt(30f, turn);
        Matrix last = new SpriteDepthStep(in view, in projection, plane.Translation).Apply(in plane, 5);
        foreach (float offset in new[] { 29f, 1000f, float.MaxValue })
        {
            Matrix nearer = SpriteDepthOffset.Create(in plane, offset, LocalRadius, 6, in view, in projection).Apply(in projection);

            Assert.True(DepthOf(ClipOf(Vector3.Zero, in plane, in nearer), in projection) < 20f, $"offset {offset}");
            Assert.All(Corners, corner => Assert.True(ClipOf(corner, in last, in nearer).Z > 0f, $"offset {offset}: {corner}"));
        }
    }

    /// <summary>Many parts, far from the origin of the world, brought as near as they can: the last one still shows.</summary>
    [Theory]
    [InlineData(true, 60)]
    [InlineData(false, 16)]
    [InlineData(false, 60)]
    public void TheLastOfManyParts_StaysJustBehindTheNearPlane(bool perspective, int parts)
    {
        Matrix cameraView = Matrix.CreateLookAt(new Vector3(1000f, 0f, -1000f), Vector3.Zero, Vector3.Up);
        var view = new ViewBasis(cameraView);
        Matrix projection = perspective ? Perspective : Matrix.CreateOrthographic(4000f, 4000f, 1f, 5000f);
        Matrix plane = Matrix.Invert(cameraView);
        plane.Translation = Vector3.Transform(new Vector3(0f, 0f, -1400f), Matrix.Invert(cameraView));
        Matrix last = new SpriteDepthStep(in view, in projection, plane.Translation).Apply(in plane, parts - 1);
        Matrix nearer = SpriteDepthOffset.Create(in plane, 1e6f, LocalRadius, parts, in view, in projection).Apply(in projection);

        foreach (Vector3 corner in Corners)
        {
            Vector4 clip = Vector4.Transform(new Vector4(Vector3.Transform(Vector3.Transform(corner, last), cameraView), 1f), nearer);
            float near = SpriteDepthOffset.GetNearPlane(in projection);
            Assert.InRange(DepthOf(clip, in projection), near, near * 1.02f);
        }
    }

    [Theory]
    [MemberData(nameof(Projections))]
    public void ASpriteThatReachesTheNearPlane_AndAnOffsetOfZero_ChangeNothing(string name)
    {
        Matrix projection = ProjectionOf(name);
        var view = new ViewBasis(View);
        float near = SpriteDepthOffset.GetNearPlane(in projection);
        foreach (float depth in new[] { 3f, -1f, -2f, -22f })
        {
            Matrix plane = PlaneAt(near + depth, 1f);

            Assert.True(SpriteDepthOffset.Create(in plane, 10f, LocalRadius, 1, in view, in projection).IsNone);
        }

        Matrix far = PlaneAt(150f, 0.8f);
        Assert.True(SpriteDepthOffset.Create(in far, 0f, LocalRadius, 1, in view, in projection).IsNone);
        Assert.Equal(projection, default(SpriteDepthOffset).Apply(in projection));
    }
}
