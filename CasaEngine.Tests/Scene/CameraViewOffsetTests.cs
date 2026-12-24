using CasaEngine.Core.Math;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The offset a shake puts on the view of a camera (ADR-0417 D1, D5): the view and the eye of the frame move, the camera does not.
/// Runs in <see cref="ProjectEnvironmentCollection"/>: the asset catalogue is global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraViewOffsetTests : IDisposable
{
    private static readonly Rectangle Viewport = new(0, 0, 64, 64);
    private static readonly Vector3 Eye = new(3f, 4f, 5f);
    private static readonly Vector3 Target = new(0f, 1f, -2f);

    private readonly CameraTrackTestRig _rig = new(CameraTrackTestRig.TrackJson([0, 1]));
    private readonly PerspectiveCameraComponent _camera;

    public CameraViewOffsetTests()
    {
        _camera = CameraTrackTestRig.Camera(_rig.AddCamera(null, "Camera", string.Empty));
        _camera.SetPositionAndTarget(Eye, Target);
    }

    public void Dispose() => _rig.Dispose();

    [Fact]
    public void WithoutAnOffset_TheViewAndTheFrameAreBitIdentical()
    {
        Matrix before = _camera.ViewMatrix;
        RenderFrame plain = RenderFrameFactory.From(_camera, Viewport);
        CameraOffsetLayer layer = Offset(new Vector3(0.5f, 0f, 0f), Vector3.Zero);
        Assert.NotEqual(before, _camera.ViewMatrix);

        // An offset back to zero, then a camera without a layer.
        layer.Offset = default;
        AssertPlain(before, plain);
        _camera.RemoveOffset(layer);
        AssertPlain(before, plain);

        void AssertPlain(Matrix view, RenderFrame expected)
        {
            RenderFrame frame = RenderFrameFactory.From(_camera, Viewport);
            Assert.Equal(view, _camera.ViewMatrix);
            Assert.Equal(view, frame.View);
            Assert.Equal(expected.ViewProjection, frame.ViewProjection);
            Assert.Equal(_camera.Position, frame.CameraPosition);
            Assert.Equal(view, frame.UnshakenView);
            Assert.Equal(_camera.Position, frame.UnshakenCameraPosition);
        }
    }

    [Fact]
    public void AnOffset_IsInTheAxesOfTheCamera_AndTheFrameHasTheEyeOfItsView()
    {
        Matrix world = _camera.WorldMatrixNoScale;
        Matrix before = _camera.ViewMatrix;
        Offset(new Vector3(0.5f, -0.25f, 0.1f), new Vector3(2f, 3f, 10f));

        RenderFrame frame = RenderFrameFactory.From(_camera, Viewport);

        Vector3 eye = Eye + (world.Right * 0.5f) - (world.Up * 0.25f) + (world.Backward * 0.1f);
        AssertClose(eye, frame.CameraPosition);
        Assert.Equal(_camera.ViewMatrix, frame.View);
        AssertClose(eye, Matrix.Invert(frame.View).Translation);
        Assert.Equal(before, frame.UnshakenView);
        Assert.Equal(_camera.Position, frame.UnshakenCameraPosition);
    }

    // The particles that face the camera, stretch or trail turn to the picture that is drawn, so their view is the shaken one,
    // the eye and the axes alike.
    [Fact]
    public void TheViewOfTheParticles_IsTheShakenOne()
    {
        Offset(new Vector3(0.5f, -0.25f, 0.1f), new Vector3(8f, -12f, 25f));

        RenderFrame frame = RenderFrameFactory.From(_camera, Viewport);
        var particles = new ParticleView(in frame);

        Matrix shaken = Matrix.Invert(frame.View);
        AssertClose(shaken.Translation, particles.CameraPosition);
        AssertClose(shaken.Right, Vector3.Transform(Vector3.UnitX, particles.CameraRotation));
        AssertClose(shaken.Up, Vector3.Transform(Vector3.UnitY, particles.CameraRotation));
        AssertClose(shaken.Backward, Vector3.Transform(Vector3.UnitZ, particles.CameraRotation));
        Assert.True(Vector3.Distance(Matrix.Invert(frame.UnshakenView).Right, shaken.Right) > 0.1f);
    }

    [Fact]
    public void ATurn_PitchesUp_YawsLeftAndRollsLeft()
    {
        _camera.SetPositionAndTarget(Vector3.Zero, Vector3.Forward);
        CameraOffsetLayer layer = Offset(Vector3.Zero, new Vector3(10f, 0f, 0f));
        Assert.True(Drawn().Forward.Y > 0.1f);

        layer.Offset = new CameraShakeOffset(Vector3.Zero, new Vector3(0f, 10f, 0f));
        Assert.True(Drawn().Forward.X < -0.1f);

        layer.Offset = new CameraShakeOffset(Vector3.Zero, new Vector3(0f, 0f, 10f));
        Assert.True(Drawn().Up.X < -0.1f);

        Matrix Drawn() => Matrix.Invert(_camera.ViewMatrix);
    }

    [Fact]
    public void AnOffset_LeavesThePoseTheTargetAndThePlanesAlone()
    {
        Vector3 position = _camera.Position;
        Quaternion orientation = _camera.LocalOrientation;
        Matrix world = _camera.WorldMatrixNoScale;
        Matrix projection = _camera.ProjectionMatrix;
        Offset(Vector3.One, new Vector3(5f));

        _ = RenderFrameFactory.From(_camera, Viewport);

        Assert.Equal(position, _camera.Position);
        Assert.Equal(orientation, _camera.LocalOrientation);
        Assert.Equal(world, _camera.WorldMatrixNoScale);
        Assert.Equal(projection, _camera.ProjectionMatrix);
        Assert.Equal(Target, _camera.KeptTarget);
        Assert.Equal((CameraComponent.DefaultNearPlane, CameraComponent.DefaultFarPlane), (_camera.NearPlane, _camera.FarPlane));
    }

    [Fact]
    public void Offsets_AddUp()
    {
        Offset(new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 2f));
        CameraOffsetLayer second = Offset(new Vector3(0.5f, 2f, 0f), Vector3.Zero);
        Assert.Equal(new CameraShakeOffset(new Vector3(1.5f, 2f, 0f), new Vector3(0f, 0f, 2f)), _camera.ShakeOffset);

        _camera.RemoveOffset(second);
        Assert.Equal(new CameraShakeOffset(new Vector3(1f, 0f, 0f), new Vector3(0f, 0f, 2f)), _camera.ShakeOffset);
    }

    // The view ignores the scale of a parent, so the eye of the frame is that of the view and not Position (ADR-0432).
    [Fact]
    public void AChildCamera_ShakesInItsOwnAxes()
    {
        _camera.Parent = new TransformComponent
        {
            LocalPosition = new Vector3(10f, 0f, 0f),
            LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, 0.7f),
            LocalScale = new Vector3(3f),
        };
        Matrix world = _camera.WorldMatrixNoScale;
        Vector3 viewEye = Matrix.Invert(_camera.ViewMatrix).Translation;
        Offset(new Vector3(0.5f, 0f, 0f), Vector3.Zero);

        RenderFrame frame = RenderFrameFactory.From(_camera, Viewport);

        Vector3 shake = Vector3.Normalize(world.Right) * 0.5f;
        AssertClose(viewEye + shake, frame.CameraPosition);
        AssertClose(viewEye + shake, Matrix.Invert(frame.View).Translation);
        AssertClose(viewEye, frame.UnshakenCameraPosition);
    }

    [Fact]
    public void ThePicking_FollowsTheShakenPicture()
    {
        Offset(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 0f, 20f));
        var view = new RenderView(_rig.World, _camera, null);
        RenderFrame frame = RenderFrameFactory.From(_camera, Viewport);
        var point = new Vector3(0.3f, 0.8f, -1.5f);
        var viewport = new Microsoft.Xna.Framework.Graphics.Viewport(Viewport);
        Vector3 pixel = viewport.Project(point, frame.Projection, frame.View, Matrix.Identity);

        Ray ray = new ViewManager().ViewToWorldRay(view, new Vector2(pixel.X, pixel.Y));

        AssertClose(Vector3.Normalize(point - frame.CameraPosition), Vector3.Normalize(ray.Direction), 1e-3f);
    }

    [Fact]
    public void OnARenderClock_ThePoseAndTheOffsetAreDrawnBetweenTheirSteps()
    {
        var clock = new RenderInterpolationClock(1d);
        _camera.SetPositionAndTarget(Vector3.Zero, Vector3.Forward);
        _camera.AttachRenderInterpolation(clock);
        var layer = new CameraOffsetLayer();
        layer.Attach(clock);
        _camera.AddOffset(layer);
        clock.Commit();
        clock.Advance(1d);
        _camera.LocalPosition = new Vector3(4f, 0f, 0f);
        layer.Offset = new CameraShakeOffset(new Vector3(0f, 2f, 0f), Vector3.Zero);
        clock.Commit();

        AssertDrawn(0f, 0f);
        clock.Advance(0.25d);
        AssertDrawn(1f, 0.5f);
        clock.Advance(0.75d);
        AssertDrawn(4f, 2f);

        // A held clock keeps the last step.
        clock.Advance(5d);
        AssertDrawn(4f, 2f);

        // A second commit at the same instant keeps the step before the first one.
        layer.Offset = default;
        clock.Commit();
        AssertDrawn(4f, 2f);
        layer.Offset = new CameraShakeOffset(new Vector3(0f, 1f, 0f), Vector3.Zero);
        clock.Commit();
        clock.Advance(clock.IntervalSeconds / 2d);
        AssertDrawn(4f, 1.5f);

        // Outside the drawing, the state of the logic.
        Assert.Equal(1f, RenderFrameFactory.From(_camera, Viewport).CameraPosition.Y, 5);

        layer.Detach();
        Assert.Equal(1, clock.AttachedCount);

        void AssertDrawn(float x, float y)
        {
            clock.OpenRenderScope();
            RenderFrame frame = RenderFrameFactory.From(_camera, Viewport);
            clock.CloseRenderScope();
            AssertClose(new Vector3(x, y, 0f), frame.CameraPosition);
            AssertClose(new Vector3(x, 0f, 0f), frame.UnshakenCameraPosition);
            AssertClose(new Vector3(x, 0f, 0f), Matrix.Invert(frame.UnshakenView).Translation);
        }
    }

    [Fact]
    public void ReadingTheFrameOfAShakenCamera_AllocatesNothing()
    {
        Offset(Vector3.One, Vector3.One);
        _ = RenderFrameFactory.From(_camera, Viewport);
        long before = AllocationWindow.Start();
        for (int index = 0; index < 100; index++)
        {
            _ = RenderFrameFactory.From(_camera, Viewport);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private CameraOffsetLayer Offset(Vector3 position, Vector3 rotationDegrees)
    {
        var layer = new CameraOffsetLayer { Offset = new CameraShakeOffset(position, rotationDegrees) };
        _camera.AddOffset(layer);
        return layer;
    }

    private static void AssertClose(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
        => Assert.True(Vector3.Distance(expected, actual) < tolerance, $"expected {expected}, was {actual}");
}
