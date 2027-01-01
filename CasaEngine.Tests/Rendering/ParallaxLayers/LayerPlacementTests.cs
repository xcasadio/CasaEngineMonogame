using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.ParallaxLayers;
using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Rendering.ParallaxLayers;

/// <summary>
/// The place of a parallax layer in a view and the part of its plane the view sees (ADR-0612 D2, D4), without a graphics device.
/// Runs in <see cref="ProjectEnvironmentCollection"/>: the camera rig fills the asset catalogue, which is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class LayerPlacementTests : IDisposable
{
    private const float Width = 1280f;
    private const float Height = 720f;

    private static readonly Vector3 Place = new(20f, 10f, -5f);

    private readonly CameraTrackTestRig _rig = new(CameraTrackTestRig.TrackJson([0, 1]));
    private readonly PerspectiveCameraComponent _camera;

    public LayerPlacementTests()
    {
        _camera = CameraTrackTestRig.Camera(_rig.AddCamera(null, "Camera", string.Empty));
    }

    public void Dispose() => _rig.Dispose();

    public static TheoryData<float> Shares => new() { 0f, 0.3f, 1f, 1.5f, -0.5f };

    [Theory]
    [MemberData(nameof(Shares))]
    public void In2D_ALayerKeepsItsShareOfTheMovementOnTheScreen_AtAnyZoom(float share)
    {
        foreach (float zoom in new[] { 0.5f, 1f, 3f })
        {
            Matrix projection = Matrix.CreateOrthographic(Width / zoom, Height / zoom, 1f, 1000f);
            LayerPlane plane = Facing(Place);

            Vector2 over = Draw(in plane, Look(Place.X, Place.Y, 500f), in projection, share);
            Vector2 away = Draw(in plane, Look(Place.X + 100f, Place.Y - 40f, 500f), in projection, share);

            // The layer is at its place when the middle of the view is over it.
            AssertClose(new Vector2(Width / 2f, Height / 2f), over);
            AssertClose(new Vector2(-100f, -40f) * zoom * share, away - over);
        }
    }

    [Theory]
    [MemberData(nameof(Shares))]
    public void InPerspective_AMovingCameraGivesTheLayerItsShareOfTheMovementOfThePointsOfItsPlane(float share)
    {
        Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, Width / Height, 1f, 1000f);
        LayerPlane plane = Facing(Place);
        Matrix from = Look(Place.X, Place.Y, 300f);
        Matrix to = Look(Place.X + 50f, Place.Y + 25f, 300f);

        Vector2 ordinary = ToScreen(Place, in to, in projection) - ToScreen(Place, in from, in projection);
        Vector2 layer = Draw(in plane, in to, in projection, share) - Draw(in plane, in from, in projection, share);

        AssertClose(new Vector2(Width / 2f, Height / 2f), Draw(in plane, in from, in projection, share));
        AssertClose(ordinary * share, layer);
    }

    [Theory]
    [MemberData(nameof(Shares))]
    public void AShiftedPicture_MovesTheLayerByItsShareOfTheShift_AtAnyDistance(float share)
    {
        foreach (float distance in new[] { 10f, 100f, 800f })
        {
            _camera.SetPositionAndTarget(new Vector3(0f, 0f, distance), Vector3.Zero);
            _camera.PictureScale = new Vector2(1.4f, 0.8f);
            _camera.PictureOffset = Vector2.Zero;
            LayerPlane plane = Facing(Vector3.Zero);
            Vector2 before = Draw(in plane, _camera.ViewMatrix, _camera.ProjectionMatrix, share);

            _camera.PictureOffset = new Vector2(0.1f, -0.05f);
            Vector2 after = Draw(in plane, _camera.ViewMatrix, _camera.ProjectionMatrix, share);

            // A tenth of the width to the right, a twentieth of the height up.
            AssertClose(new Vector2(0.1f * Width, -0.05f * Height) * share, after - before);
        }
    }

    [Fact]
    public void ALayerTurnedWithItsCamera_IsFixedOnTheScreenAtShareZero()
    {
        Matrix turn = Matrix.CreateFromYawPitchRoll(0.7f, -0.4f, 0.25f);
        Assert.True(LayerPlane.TryCreate(Place, turn.Right, turn.Up, out LayerPlane plane));
        Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, Width / Height, 1f, 1000f);

        foreach (Vector3 eye in new[] { new Vector3(0f, 0f, 200f), new Vector3(80f, -35f, 200f), new Vector3(-500f, 260f, 200f) })
        {
            Matrix view = Matrix.Invert(turn * Matrix.CreateTranslation(Place + Vector3.Transform(eye, turn)));
            AssertClose(new Vector2(Width / 2f, Height / 2f), Draw(in plane, in view, in projection, 0f));
        }
    }

    [Fact]
    public void OnATiltedPlane_TheLayerStaysInItsPlane_AndFollowsTheFootOfTheCamera()
    {
        Matrix tilt = Matrix.CreateRotationX(-1.2f);
        Assert.True(LayerPlane.TryCreate(Place, tilt.Right, tilt.Up, out LayerPlane plane));
        Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, Width / Height, 1f, 1000f);
        var eye = new Vector3(70f, 60f, 90f);

        foreach (Vector3 target in new[] { Place, eye + Vector3.Forward, eye + tilt.Up, eye - tilt.Up })
        {
            Matrix view = Matrix.CreateLookAt(eye, target, Vector3.UnitY);
            Assert.True(LayerPlacement.TryGetShift(in plane, in view, in projection, Vector2.Zero, Vector2.Zero, out Vector3 shift));

            // Whatever the camera looks at, even along the plane.
            Vector3 foot = eye - plane.Normal * Vector3.Dot(eye - Place, plane.Normal);
            AssertClose(foot, Place + shift);
        }
    }

    [Fact]
    public void TheDisplacement_IsAlongTheAxesOfTheLayer_AndNotMultipliedByTheShare()
    {
        Matrix turn = Matrix.CreateRotationZ(MathHelper.PiOver2);
        Assert.True(LayerPlane.TryCreate(Place, turn.Right, turn.Up, out LayerPlane plane));
        Matrix projection = Matrix.CreateOrthographic(Width, Height, 1f, 1000f);
        Matrix view = Look(Place.X, Place.Y, 500f);

        Assert.True(LayerPlacement.TryGetShift(in plane, in view, in projection, new Vector2(0.3f), new Vector2(12f, 5f), out Vector3 shift));

        AssertClose(new Vector3(-5f, 12f, 0f), shift);
    }

    [Fact]
    public void AxesShearedByAParent_GiveTheSamePlaceAsTheirPlane()
    {
        Assert.True(LayerPlane.TryCreate(Place, Vector3.UnitX, new Vector3(1f, 1f, 0f), out LayerPlane plane));
        Matrix projection = Matrix.CreateOrthographic(Width, Height, 1f, 1000f);
        Matrix view = Look(300f, -80f, 500f);

        Assert.True(LayerPlacement.TryGetShift(in plane, in view, in projection, Vector2.Zero, Vector2.Zero, out Vector3 shift));

        AssertClose(new Vector3(300f, -80f, Place.Z), Place + shift);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.3f)]
    [InlineData(1f)]
    public void AShakenCamera_DoesNotMoveTheLayerInTheWorld_AndStillSeesItsWholePicture(float share)
    {
        _camera.SetPositionAndTarget(new Vector3(40f, -15f, 120f), new Vector3(40f, -15f, 0f));
        LayerPlane plane = Facing(Place);
        RenderFrame still = RenderFrameFactory.From(_camera, new Rectangle(0, 0, 64, 64));
        Assert.True(LayerPlacement.TryGetShift(in plane, still.UnshakenView, still.Projection, new Vector2(share), Vector2.Zero, out Vector3 expected));

        var shake = new CameraOffsetLayer();
        _camera.AddOffset(shake);
        foreach (var offset in new[]
                 {
                     new CameraShakeOffset(new Vector3(6f, -4f, 2f), Vector3.Zero),
                     new CameraShakeOffset(Vector3.Zero, new Vector3(5f, -7f, 20f)),
                 })
        {
            shake.Offset = offset;
            RenderFrame frame = RenderFrameFactory.From(_camera, new Rectangle(0, 0, 64, 64));
            Assert.NotEqual(frame.UnshakenView, frame.View);

            Assert.True(LayerPlacement.TryGetShift(in plane, frame.UnshakenView, frame.Projection, new Vector2(share), Vector2.Zero, out Vector3 shift));
            Assert.Equal(expected, shift);

            AssertCoversThePicture(plane.Move(shift), frame.View, frame.Projection);
        }
    }

    [Theory]
    [InlineData(2f)]
    [InlineData(150f)]
    [InlineData(90000f)]
    public void WithAnInfiniteFarPlane_ALayerSeenFromTheFrontIsCoveredWhole(float distance)
    {
        Matrix projection = Infinite(MathHelper.PiOver4, Width / Height);
        LayerPlane plane = Facing(Place);
        Matrix view = Look(Place.X + 7f, Place.Y - 3f, Place.Z + distance);

        LayerVisibleArea area = AssertCoversThePicture(in plane, in view, in projection);

        // From the front the rectangle is the picture itself.
        float halfHeight = distance * MathF.Tan(MathHelper.PiOver4 / 2f);
        Assert.Equal(2f * halfHeight, area.Max.Y - area.Min.Y, halfHeight * 1e-4f);
        Assert.Equal(2f * halfHeight * Width / Height, area.Max.X - area.Min.X, halfHeight * 1e-4f);
        AssertClose(new Vector2(7f, -3f), area.Nearest, distance * 1e-5f);
    }

    // The numbers of the design, for a picture that is not shifted.
    [Theory]
    [InlineData(3840f, 2160f, 45f, 4f)]
    [InlineData(1280f, 720f, 60f, 1f)]
    public void WithAnInfiniteFarPlane_ALayerSeenAtAnAngleStopsJustBelowItsHorizon(float width, float height, float fieldOfView, float strip)
    {
        Matrix projection = Infinite(MathHelper.ToRadians(fieldOfView), width / height);
        Assert.True(LayerPlane.TryCreate(Vector3.Zero, Vector3.UnitX, Vector3.Forward, out LayerPlane ground));
        foreach (float eyeHeight in new[] { 0.5f, 40f, 3000f })
        {
            Matrix view = Matrix.CreateLookAt(new Vector3(0f, eyeHeight, 0f), new Vector3(0f, eyeHeight, -1f), Vector3.UnitY);

            Assert.True(LayerPlacement.TryGetVisibleArea(in ground, in view, in projection, out LayerVisibleArea area));

            Assert.True(float.IsFinite((area.Max - area.Min).Length()));
            float horizon = height / 2f;
            float last = ToScreen(new Vector3(0f, 0f, -area.Max.Y), in view, in projection, width, height).Y;
            Assert.InRange(last - horizon, 0f, strip);

            // The point below the camera is not seen: the nearest one is at the bottom of the picture.
            float bottom = ToScreen(new Vector3(0f, 0f, -area.Nearest.Y), in view, in projection, width, height).Y;
            Assert.Equal(height, bottom, 0.1f);
        }
    }

    [Fact]
    public void AGrazingCamera_GivesAFiniteRectangle_AndACameraInThePlaneGivesNone()
    {
        Matrix projection = Infinite(MathHelper.PiOver4, Width / Height);
        Assert.True(LayerPlane.TryCreate(new Vector3(5000f, 0f, 5000f), Vector3.UnitX, Vector3.Forward, out LayerPlane ground));
        Matrix grazing = Matrix.CreateLookAt(new Vector3(4000f, 1f, 5200f), new Vector3(5000f, 1f, 4000f), Vector3.UnitY);
        Matrix inside = Matrix.CreateLookAt(new Vector3(4000f, 0f, 5200f), new Vector3(5000f, 0f, 4000f), Vector3.UnitY);

        Assert.True(LayerPlacement.TryGetVisibleArea(in ground, in grazing, in projection, out LayerVisibleArea area));
        Assert.True(float.IsFinite((area.Max - area.Min).Length()));
        Assert.False(LayerPlacement.TryGetVisibleArea(in ground, in inside, in projection, out _));
    }

    [Fact]
    public void AnOrthographicCamera_CutsATiltedLayer_AndGivesNoneEdgeOn()
    {
        Matrix projection = Matrix.CreateOrthographic(Width, Height, 1f, 100000f);
        Matrix view = Look(0f, 0f, 5000f);
        Matrix tilt = Matrix.CreateRotationX(MathHelper.ToRadians(60f));
        Assert.True(LayerPlane.TryCreate(Vector3.Zero, tilt.Right, tilt.Up, out LayerPlane tilted));
        Assert.True(LayerPlane.TryCreate(Vector3.Zero, Vector3.UnitX, Vector3.UnitZ, out LayerPlane edgeOn));

        LayerVisibleArea area = AssertCoversThePicture(in tilted, in view, in projection);

        // The height of the picture is twice as long on a plane tilted by 60 degrees.
        Assert.Equal(2f * Height, area.Max.Y - area.Min.Y, 0.01f);
        Assert.False(LayerPlacement.TryGetVisibleArea(in edgeOn, in view, in projection, out _));
    }

    [Fact]
    public void AShiftedPicture_ShowsTheShiftedPartOfThePlane()
    {
        _camera.SetPositionAndTarget(new Vector3(0f, 0f, 50f), Vector3.Zero);
        _camera.PictureOffset = new Vector2(0.4f, 0.25f);

        AssertCoversThePicture(Facing(Vector3.Zero), _camera.ViewMatrix, _camera.ProjectionMatrix);
    }

    [Fact]
    public void AViewThatDoesNotSeeThePlane_GivesNothing()
    {
        Matrix projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, Width / Height, 1f, 100f);
        LayerPlane plane = Facing(Vector3.Zero);

        Assert.True(LayerPlacement.TryGetVisibleArea(in plane, Look(0f, 0f, 99f), in projection, out _));
        Assert.False(LayerPlacement.TryGetVisibleArea(in plane, Look(0f, 0f, 101f), in projection, out _));
        Assert.False(LayerPlacement.TryGetVisibleArea(in plane, Look(0f, 0f, 0.5f), in projection, out _));
        Assert.False(LayerPlacement.TryGetVisibleArea(in plane, Look(0f, 0f, -20f), in projection, out _));
    }

    [Fact]
    public void AViewOrAPlaneThatIsNotFinite_GivesNothing()
    {
        LayerPlane plane = Facing(Vector3.Zero);
        Matrix projection = Matrix.CreateOrthographic(Width, Height, 1f, 1000f);
        Matrix broken = Look(float.NaN, 0f, 10f);

        Assert.False(LayerPlacement.TryGetShift(in plane, in broken, in projection, Vector2.Zero, Vector2.Zero, out _));
        Assert.False(LayerPlacement.TryGetVisibleArea(in plane, in broken, in projection, out _));
        Assert.False(LayerPlane.TryCreate(Vector3.Zero, Vector3.Zero, Vector3.UnitY, out _));
        Assert.False(LayerPlane.TryCreate(Vector3.Zero, Vector3.UnitY, Vector3.UnitY, out _));
        Assert.False(LayerPlane.TryCreate(new Vector3(float.NaN), Vector3.UnitX, Vector3.UnitY, out _));
    }

    [Fact]
    public void TheCalculation_AllocatesNothing()
    {
        Matrix projection = Infinite(MathHelper.PiOver4, Width / Height);
        Matrix view = Look(3f, 4f, 100f);
        LayerPlane plane = Facing(Place);
        Calculate();

        long before = AllocationWindow.Start();
        for (int index = 0; index < 100; index++)
        {
            Calculate();
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);

        void Calculate()
        {
            LayerPlacement.TryGetShift(in plane, in view, in projection, Vector2.Zero, Vector2.Zero, out Vector3 shift);
            LayerPlacement.TryGetVisibleArea(plane.Move(shift), in view, in projection, out _);
        }
    }

    private static LayerPlane Facing(Vector3 origin)
    {
        Assert.True(LayerPlane.TryCreate(origin, Vector3.UnitX, Vector3.UnitY, out LayerPlane plane));
        return plane;
    }

    private static Matrix Look(float x, float y, float z)
        => Matrix.CreateLookAt(new Vector3(x, y, z), new Vector3(x, y, z - 1f), Vector3.UnitY);

    private static Matrix Infinite(float fieldOfView, float aspect)
        => Matrix.CreatePerspectiveFieldOfView(fieldOfView, aspect, 0.1f, float.PositiveInfinity);

    // The place of the layer on the screen, in pixels.
    private static Vector2 Draw(in LayerPlane plane, in Matrix view, in Matrix projection, float share)
    {
        Assert.True(LayerPlacement.TryGetShift(in plane, in view, in projection, new Vector2(share), Vector2.Zero, out Vector3 shift));
        return ToScreen(plane.Origin + shift, in view, in projection);
    }

    private static Vector2 ToScreen(Vector3 point, in Matrix view, in Matrix projection, float width = Width, float height = Height)
    {
        Vector4 clip = Vector4.Transform(Vector4.Transform(new Vector4(point, 1f), view), projection);
        return new Vector2((clip.X / clip.W + 1f) * 0.5f * width, (1f - clip.Y / clip.W) * 0.5f * height);
    }

    // Each corner of the rectangle of the visible area is on or outside the picture, on both sides of each axis.
    private static LayerVisibleArea AssertCoversThePicture(in LayerPlane plane, in Matrix view, in Matrix projection)
    {
        Assert.True(LayerPlacement.TryGetVisibleArea(in plane, in view, in projection, out LayerVisibleArea area));
        Matrix inverse = Matrix.Invert(projection);
        Matrix world = Matrix.Invert(view);
        foreach ((float x, float y) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f), (0f, 0f) })
        {
            // The ray of this corner of the picture, cut by the plane.
            Vector3 near = Vector3.Transform(Unproject(x, y, 0f, in inverse), world);
            Vector3 further = Vector3.Transform(Unproject(x, y, 0.5f, in inverse), world);
            Vector3 direction = further - near;
            Vector3 hit = near + direction * (Vector3.Dot(plane.Origin - near, plane.Normal) / Vector3.Dot(direction, plane.Normal));
            float u = Vector3.Dot(hit - plane.Origin, plane.AxisX);
            float v = Vector3.Dot(hit - plane.Origin, plane.AxisY);
            float tolerance = 1e-3f * (1f + hit.Length());
            Assert.InRange(u, area.Min.X - tolerance, area.Max.X + tolerance);
            Assert.InRange(v, area.Min.Y - tolerance, area.Max.Y + tolerance);
        }

        return area;
    }

    private static Vector3 Unproject(float x, float y, float z, in Matrix inverseProjection)
    {
        Vector4 point = Vector4.Transform(new Vector4(x, y, z, 1f), inverseProjection);
        return new Vector3(point.X, point.Y, point.Z) / point.W;
    }

    private static void AssertClose(Vector2 expected, Vector2 actual, float tolerance = 0.02f)
        => Assert.True(Vector2.Distance(expected, actual) < tolerance, $"expected {expected}, was {actual}");

    private static void AssertClose(Vector3 expected, Vector3 actual, float tolerance = 1e-3f)
        => Assert.True(Vector3.Distance(expected, actual) < tolerance, $"expected {expected}, was {actual}");
}
