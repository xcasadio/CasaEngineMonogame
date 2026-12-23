using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The step between the parts of a sprite when its origin is beside the camera or on it (ADR-0391).</summary>
public sealed class SpriteDepthStepTests
{
    private const int Ranks = 10;

    [Theory]
    [InlineData(0f, -5f, 0f)]
    [InlineData(0f, -5f, -0.01f)]
    [InlineData(0f, -5f, 0.01f)]
    [InlineData(1000f, -5f, 0f)]
    [InlineData(1000f, -5f, -0.01f)]
    [InlineData(0f, 0f, 0f)]
    public void ASpriteWhoseOriginIsInThePlaneOfTheCamera_KeepsItsPartsApart_ByASmallStep(float cameraX, float side, float forward)
    {
        var camera = new Vector3(cameraX, 2f, 0f);
        var view = new ViewBasis(Matrix.CreateLookAt(camera, camera + Vector3.Forward, Vector3.Up));
        Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 16f / 9f, 1f, 1000f);

        //  A panel beside the camera, turned a quarter of a turn: its local x runs along the line of sight.
        Matrix plane = Matrix.CreateRotationY(MathHelper.PiOver2) * Matrix.CreateTranslation(camera + new Vector3(side, 0f, forward));
        var step = new SpriteDepthStep(in view, in projection, plane.Translation);

        //  A point of the panel that the camera sees.
        var point = new Vector3(20f, 0f, 0f);
        float full = Vector3.Distance(camera, Vector3.Transform(point, plane));
        float previous = float.PositiveInfinity;
        for (int rank = 0; rank < Ranks; rank++)
        {
            float distance = Vector3.Distance(camera, Vector3.Transform(point, step.Apply(in plane, rank)));
            Assert.True(float.IsFinite(distance), $"rank {rank}: {distance}");
            Assert.True(distance < previous, $"rank {rank}: {distance} after {previous}");
            Assert.True(distance > full * 0.98f, $"rank {rank}: {distance} of {full}");
            previous = distance;
        }
    }

    private const float Near = 2f;

    private static readonly Matrix Perspective = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 16f / 9f, Near, 1000f);
    private static readonly Matrix OffCentre = Matrix.CreatePerspectiveOffCenter(-1f, 0.5f, -0.4f, 0.9f, Near, 1000f);
    private static readonly Matrix Orthographic = Matrix.CreateOrthographic(640f, 360f, Near, 1000f);
    private static readonly Matrix OrthographicBehind = Matrix.CreateOrthographicOffCenter(-300f, 340f, -100f, 260f, -500f, 1000f);

    public static TheoryData<string> Projections => new() { "perspective", "off centre", "orthographic", "orthographic from behind" };

    private static Matrix ProjectionOf(string name) => name switch
    {
        "perspective" => Perspective,
        "off centre" => OffCentre,
        "orthographic" => Orthographic,
        _ => OrthographicBehind,
    };

    //  A camera away from the origin of the world, turned about its three axes.
    private static readonly Vector3 Viewer = new(300f, 120f, -80f);
    private static readonly Quaternion ViewerOrientation = Quaternion.CreateFromYawPitchRoll(0.7f, -0.4f, 0.3f);
    private static readonly Matrix View = Matrix.Invert(Matrix.CreateFromQuaternion(ViewerOrientation) * Matrix.CreateTranslation(Viewer));

    //  The plane of a sprite at a depth, turned in front of the camera: 0 is parallel to the screen.
    private static Matrix PlaneAt(float depth, float turn)
    {
        return Matrix.CreateScale(2f, 3f, 1f) * Matrix.CreateRotationY(turn) * Matrix.CreateTranslation(0.1f * depth, -0.05f * depth, -depth)
            * Matrix.Invert(View);
    }

    private static readonly Vector3[] Corners = [new(-4f, 3f, 0f), new(4f, 3f, 0f), new(4f, -3f, 0f), new(-4f, -3f, 0f)];
    private const float LocalRadius = 5f;

    private static float DepthOf(Vector3 local, in Matrix plane) => -Vector3.Transform(Vector3.Transform(local, plane), View).Z;

    private static Vector2 ScreenOf(Vector3 local, in Matrix plane, in Matrix projection)
    {
        Vector4 clip = Vector4.Transform(new Vector4(Vector3.Transform(local, plane), 1f), View * projection);
        return new Vector2(clip.X, clip.Y) / clip.W;
    }

    [Theory]
    [MemberData(nameof(Projections))]
    public void TheNearPlane_IsReadInTheProjection(string projection)
    {
        Assert.Equal(projection == "orthographic from behind" ? -500f : Near, SpriteDepthStep.GetNearPlane(ProjectionOf(projection)), 0.01f);
    }

    [Theory]
    [MemberData(nameof(Projections))]
    public void ASpriteBroughtNearer_KeepsItsPicture_AndItsOriginComesNearerByTheOffset(string name)
    {
        Matrix projection = ProjectionOf(name);
        var view = new ViewBasis(View);
        foreach (float turn in new[] { 0f, 0.8f })
        {
            Matrix plane = PlaneAt(150f, turn);
            Matrix nearer = SpriteDepthStep.BringNearer(in plane, 40f, LocalRadius, 3, in view, in projection);

            Assert.Equal(DepthOf(Vector3.Zero, in plane) - 40f, DepthOf(Vector3.Zero, in nearer), 0.01f);
            foreach (Vector3 corner in Corners)
            {
                Assert.True((ScreenOf(corner, in plane, in projection) - ScreenOf(corner, in nearer, in projection)).Length() < 1e-4f, $"turn {turn}");
                //  Parallel to the screen, every point comes nearer by the offset; turned, by almost as much.
                float moved = DepthOf(corner, in plane) - DepthOf(corner, in nearer);
                Assert.Equal(40f, moved, turn == 0f || projection.M44 != 0f ? 0.01f : 40f * 0.06f);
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
        foreach (float offset in new[] { 29f, 1000f, float.MaxValue })
        {
            Matrix nearer = SpriteDepthStep.BringNearer(in plane, offset, LocalRadius, 6, in view, in projection);
            var step = new SpriteDepthStep(in view, in projection, nearer.Translation);
            Matrix last = step.Apply(in nearer, 5);

            Assert.True(DepthOf(Vector3.Zero, in nearer) < 20f, $"offset {offset}: {DepthOf(Vector3.Zero, in nearer)}");
            foreach (Vector3 corner in Corners)
            {
                Assert.True(DepthOf(corner, in last) > Near, $"offset {offset}: {DepthOf(corner, in last)}");
                Assert.True((ScreenOf(corner, in plane, in projection) - ScreenOf(corner, in last, in projection)).Length() < 1e-3f);
            }
        }
    }

    [Fact]
    public void ALongSpriteThatLeansTowardTheCamera_KeepsItsSixtyPartsBehindTheNearPlane()
    {
        //  Its near side starts a tenth of a unit behind the near plane and its origin is far, on the other side of the origin of
        //  the world: the steps of its parts are the largest for the coordinates they have.
        const int parts = 60;
        float depth = LocalRadius * 60f * MathF.Sin(1.4f) + Near + 0.1f;
        Vector3 forward = Vector3.Normalize(Vector3.One);
        Matrix cameraView = Matrix.CreateLookAt(forward * (-depth * 0.5f), Vector3.Zero, Vector3.Up);
        var view = new ViewBasis(cameraView);
        Matrix projection = Perspective;
        Matrix plane = Matrix.CreateScale(60f, 60f, 1f) * Matrix.CreateRotationY(1.4f) * Matrix.CreateTranslation(0f, 0f, -depth)
            * Matrix.Invert(cameraView);

        Matrix nearer = SpriteDepthStep.BringNearer(in plane, 1000f, LocalRadius, parts, in view, in projection);
        Matrix last = new SpriteDepthStep(in view, in projection, nearer.Translation).Apply(in nearer, parts - 1);

        float nearest = float.PositiveInfinity;
        foreach (float x in new[] { -LocalRadius, LocalRadius })
        {
            nearest = MathF.Min(nearest, -Vector3.Transform(Vector3.Transform(new Vector3(x, 0f, 0f), last), cameraView).Z);
        }

        Assert.InRange(nearest, Near, Near * 1.01f);
    }

    [Theory]
    [InlineData("perspective")]
    [InlineData("orthographic")]
    public void ASpriteThatReachesTheNearPlane_IsNotMoved(string name)
    {
        Matrix projection = ProjectionOf(name);
        var view = new ViewBasis(View);
        foreach (float depth in new[] { 5f, 1f, 0f, -20f })
        {
            Matrix plane = PlaneAt(depth, 1f);

            Assert.Equal(plane, SpriteDepthStep.BringNearer(in plane, 10f, LocalRadius, 1, in view, in projection));
        }
    }

    [Theory]
    [MemberData(nameof(Projections))]
    public void AnOffsetOfZero_ChangesNothing(string name)
    {
        Matrix projection = ProjectionOf(name);
        var view = new ViewBasis(View);
        Matrix plane = PlaneAt(150f, 0.8f);

        Assert.Equal(plane, SpriteDepthStep.BringNearer(in plane, 0f, LocalRadius, 1, in view, in projection));
    }
}
