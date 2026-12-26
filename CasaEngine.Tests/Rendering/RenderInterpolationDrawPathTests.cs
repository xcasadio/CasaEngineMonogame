using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Core.Math.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.Scene;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// ADR-0350: the draw paths that read a transform without going through the world matrices of a scene component follow the
/// drawn state too, the cameras recompute their view inside and outside the render scope, and an entity that places itself
/// from the logic position is refused.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class RenderInterpolationDrawPathTests
{
    private const double Step = 0.25d;

    private static void Drawn(RenderInterpolationClock clock, Action read)
    {
        clock.OpenRenderScope();
        try
        {
            read();
        }
        finally
        {
            clock.CloseRenderScope();
        }
    }

    private static RenderInterpolationClock MoveBetweenTwoSteps(SceneComponent root, Vector3 from, Vector3 to)
    {
        var clock = new RenderInterpolationClock(Step);
        root.LocalPosition = from;
        root.AttachRenderInterpolation(clock);
        clock.Commit();
        clock.Advance(Step);
        root.LocalPosition = to;
        clock.Commit();
        clock.Advance(Step / 2d);
        return clock;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SkinnedChild_SubmitsComposedDrawnJointXZ_WithoutChangingItsTransformReaders(bool entityChild)
    {
        var source = CreatePlacementSource();
        source.LocalPosition = new Vector3(10f, 0f, 0f);
        source.LocalScale = new Vector3(2f, 3f, 4f);
        var child = SkinnedMeshRenderPoseTests.CreateRotatingJointActor();
        child.LocalPosition = new Vector3(0f, 0.25f, 2f);
        child.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.4f);
        child.LocalScale = new Vector3(1.5f, 2f, 0.5f);
        if (entityChild)
        {
            source.Owner.AddChild(child.Owner);
        }
        else
        {
            child = child.Clone();
            source.AddChildComponent(child);
        }

        using var renderer = CreateSubmissionRenderer();
        SetSubmissionRenderer(source, renderer);
        SetSubmissionRenderer(child, renderer);

        var clock = StartPlacementSource(source);
        clock.Advance(Step);
        source.LocalPosition = new Vector3(14f, 0f, 0f);
        source.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.PiOver2);
        source.SeekAnimation(1f);
        clock.Commit();

        var ordinaryOutside = child.WorldMatrixWithScale;
        var boundsOutside = child.GetBoundingBox();
        Vector3 position = child.LocalPosition;
        float diagonal = MathF.Sqrt(2f);
        Vector3[] jointXZ = [new(2f, 0.25f, 0f), new(diagonal, 0.25f, diagonal), new(0f, 0.25f, 2f)];
        for (int i = 0; i < jointXZ.Length; i++)
        {
            var alpha = i / 2f;
            var expectedParent = Matrix.CreateScale(source.LocalScale) * Matrix.CreateRotationY(alpha * MathHelper.PiOver2);
            expectedParent.Translation = new Vector3(10f + 4f * alpha, 0f, 0f);
            var expectedLocal = Matrix.CreateScale(child.LocalScale) * Matrix.CreateFromQuaternion(child.LocalOrientation);
            expectedLocal.Translation = jointXZ[i];
            var expected = expectedLocal * expectedParent;
            if (i == 1)
            {
                AssertClose(new Vector3(18f, 0.75f, 2f), expected.Translation);
            }

            Drawn(clock, () =>
            {
                child.ClearDrawnJointXZ();
                var ordinaryInside = child.WorldMatrixWithScale;
                var boundsInside = child.GetBoundingBox();
                Assert.Equal(ordinaryInside, SubmitAndRead(child, renderer));

                child.BindDrawnJointXZ(source, 1);
                AssertClose(expectedParent, source.WorldMatrixWithScale);
                AssertClose(expected, SubmitAndRead(child, renderer));
                _ = SkinnedMeshRenderPoseTests.GetRenderPose(source).SkinningPalette;
                // A component child is drawn by the source too (ADR-0426), before the source's own submission.
                SubmitAll(source, renderer, entityChild ? 1 : 2);
                AssertClose(expected, SubmitAndRead(child, renderer));
                Assert.Equal(position, child.LocalPosition);
                Assert.Equal(ordinaryInside, child.WorldMatrixWithScale);
                Assert.Equal(boundsInside, child.GetBoundingBox());
            });

            Assert.Equal(ordinaryOutside, SubmitAndRead(child, renderer));
            Assert.Equal(boundsOutside, child.GetBoundingBox());
            clock.Advance(Step / 2d);
        }
    }

    [Fact]
    public void SkinnedChild_FallsBackWithoutAValidParentJointAndEnabledScope()
    {
        var source = CreatePlacementSource();
        var nonRoot = CreatePlacementSource().Clone();
        nonRoot.LocalPosition = new Vector3(7f, 0f, 0f);
        source.AddChildComponent(nonRoot);
        var child = CreatePlacementSource();
        source.Owner.AddChild(child.Owner);
        child.LocalPosition = new Vector3(0f, 0.25f, 2f);
        using var renderer = CreateSubmissionRenderer();
        SetSubmissionRenderer(child, renderer);
        var clock = StartPlacementSource(source);

        Assert.Throws<ArgumentException>(() => child.BindDrawnJointXZ(nonRoot, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => child.BindDrawnJointXZ(source, 2));
        Drawn(clock, CheckOrdinary);
        child.BindDrawnJointXZ(source, 1);
        Drawn(clock, () => AssertClose(new Vector3(2f, 0.25f, 0f), SubmitAndRead(child, renderer).Translation));
        CheckOrdinary();
        clock.IsEnabled = false;
        Drawn(clock, CheckOrdinary);
        clock.IsEnabled = true;

        source.SkinnedMesh = null;
        Drawn(clock, CheckOrdinary);
        source.SkinnedMesh = CreatePlacementSource().SkinnedMesh;
        Drawn(clock, CheckOrdinary);
        child.BindDrawnJointXZ(source, 1);
        Drawn(clock, () => AssertClose(new Vector3(2f, 0.25f, 0f), SubmitAndRead(child, renderer).Translation));

        source.Owner.RemoveChild(child.Owner);
        Drawn(clock, CheckOrdinary);

        void CheckOrdinary() => Assert.Equal(child.WorldMatrixWithScale, SubmitAndRead(child, renderer));
    }

    [Fact]
    public void ARootMeshOfAnEntityPlacedByABoneAttachmentOfTheSource_IsRefused_AndABindingMadeBeforeFallsBack()
    {
        // ADR-0544: the direct spatial parent of a root mesh is the parent space of its entity; an attachment of the source
        // is not the model space of the source, in which the joint is read.
        var source = CreatePlacementSource();
        source.AddChildComponent(new BoneAttachmentComponent { Name = "Grip", BoneName = "Child" });
        var child = CreatePlacementSource();
        source.Owner.AddChild(child.Owner);
        child.LocalPosition = new Vector3(0f, 0.25f, 2f);
        using var renderer = CreateSubmissionRenderer();
        SetSubmissionRenderer(child, renderer);
        var clock = StartPlacementSource(source);
        child.BindDrawnJointXZ(source, 1);

        child.Owner.ParentAttachmentName = "Grip";
        typeof(Entity).GetMethod("ResolveParentAttachment", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(child.Owner, null);

        Assert.Throws<ArgumentException>(() => child.BindDrawnJointXZ(source, 1));
        Drawn(clock, () => Assert.Equal(child.WorldMatrixWithScale, SubmitAndRead(child, renderer)));
    }

    internal static SkinnedMeshComponent CreatePlacementSource() =>
        SkinnedMeshRenderPoseTests.CreateRotatingJointActor(new Vector3(2f, 3f, 0f), Vector3.UnitY, -MathHelper.PiOver2);

    internal static RenderInterpolationClock StartPlacementSource(SkinnedMeshComponent source)
    {
        var clock = new RenderInterpolationClock(Step, captureSkinnedPosesSynchronously: true);
        source.PlayAnimation(0, false);
        source.AttachRenderInterpolation(clock);
        clock.Commit();
        return clock;
    }

    internal static void SetSubmissionRenderer(SkinnedMeshComponent mesh, SkinnedMeshRendererComponent renderer)
        => typeof(SkinnedMeshComponent).GetField("_skinnedMeshRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(mesh, renderer);

    private static SkinnedMeshRendererComponent CreateSubmissionRenderer()
    {
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        typeof(Game).GetField("_components", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameComponentCollection());
        typeof(Game).GetField("_services", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(game, new GameServiceContainer());
        return new SkinnedMeshRendererComponent(game);
    }

    private static void SubmitAll(SkinnedMeshComponent mesh, SkinnedMeshRendererComponent renderer, int expectedCount)
    {
        var queue = (List<SkinnedMeshRendererComponent.SkinnedMeshInfo>)typeof(SkinnedMeshRendererComponent)
            .GetField("_meshInfos", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(renderer)!;
        mesh.Draw(0f);
        Assert.Equal(expectedCount, queue.Count);
        var submitted = queue.ToArray();
        queue.Clear();
        foreach (var info in submitted)
        {
            renderer.RecycleSubmission(info);
        }
    }

    private static Matrix SubmitAndRead(SkinnedMeshComponent mesh, SkinnedMeshRendererComponent renderer)
    {
        var queue = (List<SkinnedMeshRendererComponent.SkinnedMeshInfo>)typeof(SkinnedMeshRendererComponent)
            .GetField("_meshInfos", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(renderer)!;
        mesh.Draw(0f);
        var info = Assert.Single(queue);
        var world = info.World;
        queue.Clear();
        renderer.RecycleSubmission(info);
        return world;
    }

    [Fact]
    public void ACamera_ViewsFromItsDrawnTransformInsideTheScope_AndFromItsLogicTransformOutside()
    {
        var camera = new PerspectiveCameraComponent();
        _ = new Entity { RootComponent = camera };
        var clock = MoveBetweenTwoSteps(camera, new Vector3(0f, 0f, 10f), new Vector3(8f, 0f, 10f));

        var logicView = camera.ViewMatrix;
        Assert.Equal(-8f, logicView.Translation.X, 4);

        Drawn(clock, () => Assert.Equal(-4f, camera.ViewMatrix.Translation.X, 4));

        Assert.Equal(-8f, camera.ViewMatrix.Translation.X, 4);
    }

    [Fact]
    public void A2dCamera_ViewsFromItsDrawnTransformInsideTheScope_AndFromItsLogicTransformOutside()
    {
        var camera = new Camera2dComponent();
        _ = new Entity { RootComponent = camera };
        var clock = MoveBetweenTwoSteps(camera, new Vector3(0f, 0f, 0f), new Vector3(8f, 0f, 0f));

        var logicView = camera.ViewMatrix;
        Matrix drawnView = default;
        Drawn(clock, () => drawnView = camera.ViewMatrix);
        var afterView = camera.ViewMatrix;

        Assert.Equal(logicView, afterView);
        Assert.NotEqual(logicView, drawnView);
        Assert.Equal(4f, (drawnView.Translation - logicView.Translation).Length(), 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StandaloneTrack_PresentsTwoDatedCommitsFromOneWorldUpdate(bool manual)
    {
        const string json = """
            {"frame_rate":{"numerator":8,"denominator":1},"interpolation":"linear","keys":[
                {"frame":0,"position":[10,0,0],"rotation":[0,0,0,1],"field_of_view":0.5,"near_plane":1,"far_plane":50},
                {"frame":4,"position":[50,0,0],"rotation":[0,0.38268343,0,0.92387953],"field_of_view":1,"near_plane":2,"far_plane":100}
            ]}
            """;
        const double step = 0.125d;
        using var rig = new CameraTrackTestRig(json);
        var clock = rig.World.RuntimeSystems.CreateRenderInterpolationClock(step);
        clock.AdvancesWithWorld = !manual;
        var (camera, track) = Start("Dated");
        var (controlCamera, controlTrack) = Start("Control");
        track.AlignPresentationClock(clock, 0d, 0d);

        rig.World.Update((float)step);
        if (manual)
        {
            clock.Advance(step);
        }

        clock.Commit();
        RenderInterpolationWorldTests.SetWorldUpdateScript(rig, () =>
        {
            if (manual)
            {
                clock.Advance(step);
                clock.Commit();
                clock.Advance(step);
            }
            else
            {
                clock.Commit(lateSeconds: step);
            }

            clock.Commit();
            clock.Commit();
            clock.Commit(lateSeconds: 2d * step);
        });
        rig.World.Update((float)(2d * step));

        Assert.Equal(5, clock.CommitCount);
        Assert.Equal(step, clock.IntervalSeconds);
        Assert.Equal(3d * step, track.StandaloneTimeSeconds);
        Assert.Equal(3d, track.StandaloneTimeSeconds * 8d);
        Assert.True(track.IsPlaying);
        Assert.Equal(40f, camera.LocalPosition.X);

        var curve = CameraTrackAsset.Parse(json, "dated-draw-path");
        float[] expectedX = [30f, 32.5f, 35f, 37.5f, 40f];
        for (int i = 0; i < expectedX.Length; i++)
        {
            Assert.Equal(i * 0.25f, clock.Alpha);
            Assert.True(curve.TrySampleFrame(2d + i * 0.25d, out var sample));
            Drawn(clock, () =>
            {
                var frame = RenderFrameFactory.From(camera);
                var world = Matrix.CreateFromQuaternion(sample.Rotation);
                world.Translation = sample.Position;
                Assert.Equal(expectedX[i], frame.CameraPosition.X);
                Assert.Equal(40f, controlCamera.Position.X);
                AssertClose(sample.Position, camera.Position);
                AssertClose(world.Forward, camera.Forward);
                AssertClose(Matrix.Invert(world), frame.View);
                AssertClose(frame.View, camera.ViewMatrix);
                Assert.Equal((sample.FieldOfView, sample.NearPlane, sample.FarPlane),
                    (camera.FieldOfView, camera.NearPlane, camera.FarPlane));
                AssertClose(Matrix.CreatePerspectiveFieldOfView(sample.FieldOfView, camera.Viewport.AspectRatio,
                    sample.NearPlane, sample.FarPlane), frame.Projection);
            });

            Assert.Equal((controlTrack.StandaloneTimeSeconds,
                    controlTrack.IsPlaying, controlTrack.IsEnded, controlTrack.HasPose, controlTrack.PlayGeneration),
                (track.StandaloneTimeSeconds, track.IsPlaying, track.IsEnded,
                    track.HasPose, track.PlayGeneration));
            Assert.Equal((controlCamera.LocalPosition, controlCamera.LocalOrientation, controlCamera.ViewMatrix,
                    controlCamera.ProjectionMatrix, controlCamera.FieldOfView, controlCamera.NearPlane, controlCamera.FarPlane),
                (camera.LocalPosition, camera.LocalOrientation, camera.ViewMatrix,
                    camera.ProjectionMatrix, camera.FieldOfView, camera.NearPlane, camera.FarPlane));
            clock.Advance(step * 0.25);
        }

        (PerspectiveCameraComponent Camera, CameraTrackComponent Track) Start(string name)
        {
            var entity = rig.AddCamera(null, name);
            entity.PolicySourceMode = EntityPolicySourceMode.Explicit;
            entity.TickPolicy = TickPolicy.EveryFrame;
            var camera = CameraTrackTestRig.Camera(entity);
            var track = CameraTrackTestRig.Track(entity);
            camera.AttachRenderInterpolation(clock);
            camera.SampleCameraTrackAtRenderTime = true;
            track.Play();
            return (camera, track);
        }
    }

    [Fact]
    public void StandaloneTrack_OneHermiteSampleFeedsTheFrameDirectReadsAndViewRay()
    {
        const string json = """
            {"frame_rate":{"numerator":8,"denominator":1},"interpolation":"hermite","keys":[
                {"frame":0,"position":[0,0,10],"rotation":[0,0,0,1],"field_of_view":0.5,"near_plane":1,"far_plane":50,
                 "position_out_tangent":[3,0,0],"rotation_out_tangent":[0,0,0.38268343,0.92387953],
                 "field_of_view_out_tangent":0.6,"near_plane_out_tangent":1,"far_plane_out_tangent":60},
                {"frame":2,"position":[2,0,10],"rotation":[0,0,0,1],"field_of_view":1,"near_plane":2,"far_plane":100,
                 "position_in_tangent":[0,0,0],"rotation_in_tangent":[0,0,0.38268343,0.92387953],
                 "field_of_view_in_tangent":0,"near_plane_in_tangent":0,"far_plane_in_tangent":0}
            ]}
            """;
        using var rig = new CameraTrackTestRig(json);
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var curve = CameraTrackAsset.Parse(json, "draw-path");
        var clock = new RenderInterpolationClock(Step);
        var parent = new TransformComponent
        {
            LocalPosition = new Vector3(2f, 3f, 0f),
            LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, 0.25f),
            LocalScale = new Vector3(3f),
        };
        camera.Parent = parent;
        parent.AttachRenderInterpolation(clock);
        camera.AttachRenderInterpolation(clock);
        camera.SampleCameraTrackAtRenderTime = true;
        camera.PictureOffset = new Vector2(0.125f, -0.25f);
        camera.PictureScale = new Vector2(1.25f, 0.75f);
        track.Play();
        clock.Commit();
        clock.Advance(Step);
        parent.LocalPosition += new Vector3(0f, 2f, 2f);
        track.Update((float)Step);
        clock.Commit();

        var views = new ViewManager();
        var view = new RenderView(rig.World, camera, null);
        var wide = new Rectangle(11, 17, 200, 100);
        var tall = new Rectangle(0, 0, 100, 200);
        var logicWorld = camera.WorldMatrixNoScale;
        var logicView = camera.ViewMatrix;
        var referenceCamera = new PerspectiveCameraComponent { PictureOffset = camera.PictureOffset, PictureScale = camera.PictureScale };
        var pixelOutside = new Vector2(80f, 60f);
        Assert.True(curve.TrySampleFrame(2, out var end));
        var logicProjection = ReferenceProjection(end, wide);
        for (int i = 0; i <= 4; i++)
        {
            Assert.True(curve.TrySampleFrame(i * 0.5, out var pose));
            if (i == 2)
            {
                Assert.NotEqual(1f, pose.Position.X);
                Assert.NotEqual(Quaternion.Identity, pose.Rotation);
                Assert.NotEqual(0.75f, pose.FieldOfView);
                Assert.NotEqual(1.5f, pose.NearPlane);
                Assert.NotEqual(75f, pose.FarPlane);
            }

            Drawn(clock, () =>
            {
                var local = Matrix.CreateFromQuaternion(pose.Rotation) * Matrix.CreateTranslation(pose.Position);
                var expectedWorld = local * parent.WorldMatrixNoScale;
                Vector3 worldPoint = Vector3.Transform(new Vector3(1f, -2f, -10f), expectedWorld);
                if (i % 2 == 0)
                {
                    camera.OnScreenResized(wide.Width, wide.Height);
                    AssertClose(ReferenceProjection(pose, wide), camera.ProjectionMatrix);
                }

                // The view ignores the scale of the parent, Position is where the camera is drawn (ADR-0432).
                AssertClose(expectedWorld.Translation, camera.EyePosition);
                AssertClose(Vector3.Transform(pose.Position, parent.WorldMatrixWithScale), camera.Position);
                AssertClose(expectedWorld.Forward, camera.Forward);
                AssertClose(expectedWorld, camera.WorldMatrixNoScale);
                Assert.Equal(pose.FieldOfView, camera.FieldOfView);
                Assert.Equal(pose.NearPlane, camera.NearPlane);
                Assert.Equal(pose.FarPlane, camera.FarPlane);

                foreach (var rect in new[] { wide, tall, wide })
                {
                    camera.OnScreenResized(rect.Width, rect.Height);
                    var frame = RenderFrameFactory.From(camera, rect);
                    AssertClose(Matrix.Invert(expectedWorld), frame.View);
                    AssertClose(ReferenceProjection(pose, rect), frame.Projection);
                    AssertClose(frame.View * frame.Projection, camera.ViewMatrix * camera.ProjectionMatrix);
                    AssertClose(expectedWorld.Translation, frame.CameraPosition);
                    Assert.Equal(rect, frame.ViewportRect);

                    // MonoGame viewport's w-depth convention is 0..1; the camera stores its clip planes there.
                    var viewport = camera.Viewport;
                    viewport.MinDepth = 0f;
                    viewport.MaxDepth = 1f;
                    var pixel = viewport.Project(worldPoint, frame.Projection, frame.View, Matrix.Identity);
                    var drawnRay = views.ViewToWorldRay(view, new Vector2(pixel.X, pixel.Y));
                    AssertClose(Vector3.Normalize(worldPoint - frame.CameraPosition), drawnRay.Direction);
                    Assert.InRange(Vector3.Transform(drawnRay.Position, frame.View).Z + pose.NearPlane, -1e-5f, 1e-5f);
                }
            });

            Assert.Equal(logicWorld, camera.WorldMatrixNoScale);
            Assert.Equal(logicView, camera.ViewMatrix);
            Assert.Equal((1f, 2f, 100f), (camera.FieldOfView, camera.NearPlane, camera.FarPlane));
            AssertClose(logicProjection, camera.ProjectionMatrix);
            var logicRay = views.ViewToWorldRay(view, pixelOutside);
            var expectedLogicRay = RayHelper.CalculateRayFromScreenCoordinate(
                pixelOutside, logicProjection, logicView, camera.Viewport);
            Assert.Equal(expectedLogicRay, logicRay);
            if (i < 4)
            {
                clock.Advance(Step * 0.25);
            }
        }

        Assert.Equal(2d, track.StandaloneTimeSeconds * 8d);
        Assert.True(track.IsPlaying);

        Matrix ReferenceProjection(in CameraTrackPose pose, Rectangle rect)
        {
            referenceCamera.FieldOfView = pose.FieldOfView;
            referenceCamera.FarPlane = pose.FarPlane;
            referenceCamera.NearPlane = pose.NearPlane;
            referenceCamera.OnScreenResized(rect.Width, rect.Height);
            return referenceCamera.ProjectionMatrix;
        }
    }

    [Fact]
    public void ScreenTexelGrid_UsesTheTrackViewEvenWhenTheOrdinaryTransformNearlyAgrees()
    {
        const string json = """
            {"frame_rate":{"numerator":8,"denominator":1},"keys":[
                {"frame":0,"position":[0,0,0.125],"rotation":[0,0,0,1],"field_of_view":0.5},
                {"frame":1,"position":[0.00015,0,0.125],"rotation":[0,0,0,1],"field_of_view":0.5}
            ]}
            """;
        using var rig = new CameraTrackTestRig(json);
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var clock = new RenderInterpolationClock(0.125);
        camera.NearPlane = 0.01f;
        camera.OnScreenResized(1600, 900);
        camera.AttachRenderInterpolation(clock);
        camera.SampleCameraTrackAtRenderTime = true;
        track.Play();
        clock.Commit();
        clock.Advance(0.125);
        track.Update(0.125f);
        clock.Commit();
        clock.Advance(0.0625);

        var quad = Matrix.CreateScale(0.02f, 0.02f, 1f);
        var sprite = new TransformComponent();
        Drawn(clock, () =>
        {
            var frame = RenderFrameFactory.From(camera);
            Assert.Equal(0f, frame.CameraPosition.X);
            Assert.True(ScreenTexelGrid.TryCompute(sprite, in quad, camera, frame.View, frame.Projection, 1600, 900, 16, 16,
                out var origin, out var texelSize));
            Assert.True(ScreenTexelGrid.TryCompute(sprite, in quad, null, frame.View, frame.Projection, 1600, 900, 16, 16,
                out var expectedOrigin, out var expectedTexelSize));
            Assert.Equal(expectedOrigin, origin);
            Assert.Equal(expectedTexelSize, texelSize);
        });
    }

    private static void AssertClose(Vector3 expected, Vector3 actual)
    {
        Assert.InRange(Vector3.Distance(expected, actual), 0f, 1e-5f);
    }

    private static void AssertClose(Matrix expected, Matrix actual)
    {
        for (int row = 0; row < 4; row++)
        {
            for (int column = 0; column < 4; column++)
            {
                Assert.InRange(actual[row, column] - expected[row, column], -1e-5f, 1e-5f);
            }
        }
    }

    [Fact]
    public void AScreenTexelGrid_UnderAnAttachedRoot_IsTheGridOfTheDrawnWorldMatrix()
    {
        var root = new TransformComponent();
        var sprite = new TransformComponent { LocalPosition = new Vector3(0.25f, 0f, 0f) };
        root.AddChildComponent(sprite);
        _ = new Entity { RootComponent = root };
        var clock = MoveBetweenTwoSteps(root, new Vector3(0f, 0f, 0f), new Vector3(16f, 8f, 0f));

        var quad = Matrix.CreateScale(16f, 16f, 1f);
        var view = Matrix.CreateLookAt(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up);
        var projection = Matrix.CreateOrthographic(320f, 240f, 0.1f, 100f);

        Vector2 drawnOrigin = default;
        Vector2 expectedOrigin = default;
        Drawn(clock, () =>
        {
            Assert.True(ScreenTexelGrid.TryCompute(sprite, in quad, null, in view, in projection, 320, 240, 16, 16, out drawnOrigin, out _));
            var world = quad * sprite.WorldMatrixWithScale;
            var viewProjection = view * projection;
            Assert.True(ScreenTexelGrid.TryCompute(in world, in viewProjection, 320, 240, 16, 16, out expectedOrigin, out _));
        });

        Assert.Equal(expectedOrigin.X, drawnOrigin.X, 3);
        Assert.Equal(expectedOrigin.Y, drawnOrigin.Y, 3);

        Assert.True(ScreenTexelGrid.TryCompute(sprite, in quad, null, in view, in projection, 320, 240, 16, 16, out var logicOrigin, out _));
        Assert.Equal(8f, logicOrigin.X - drawnOrigin.X, 3);
    }

    private static World CreateWorld(IPhysicsWorld physicsWorld)
    {
        var world = new World();
        var game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
        game.ExecutionPolicy = GameplayExecutionPolicies.Runtime;
        SetProperty(world, nameof(World.Game), game);
        SetProperty(world, nameof(World.PhysicsWorld), physicsWorld);
        return world;
    }

    private static void SetProperty(object target, string name, object value)
    {
        var property = target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        property.SetValue(target, value);
    }

    private static (TransformComponent Root, RenderProjectionComponent Projection) CreateEntityWithProjection(IPhysicsWorld physicsWorld, bool snapToPixel)
    {
        var entity = new Entity { Name = "Mover" };
        if (physicsWorld != null)
        {
            SetProperty(entity, nameof(Entity.World), CreateWorld(physicsWorld));
        }

        var root = new TransformComponent();
        entity.RootComponent = root;
        var projection = new RenderProjectionComponent { SnapToPixel = snapToPixel };
        root.AddChildComponent(projection);
        return (root, projection);
    }

    public static TheoryData<SimulationSpacePolicy, bool> MovingAwayProjections => new()
    {
        { new TopDownElevationSimulationSpacePolicy(), false },
        { new TopDownElevationSimulationSpacePolicy(), true },
        { new Identity3dSimulationSpacePolicy(), true },
    };

    [Theory]
    [MemberData(nameof(MovingAwayProjections))]
    public void AnEntityWhoseRenderProjectionDerivesOrSnaps_IsRefused_NamingTheEntity(SimulationSpacePolicy policy, bool snapToPixel)
    {
        using var physicsWorld = new PhysicsWorld(true, policy);
        var (root, _) = CreateEntityWithProjection(physicsWorld, snapToPixel);
        var clock = new RenderInterpolationClock(Step);

        var error = Assert.Throws<InvalidOperationException>(() => root.AttachRenderInterpolation(clock));
        Assert.Contains("'Mover'", error.Message);
        Assert.Null(root.RenderInterpolationClock);
        Assert.Equal(0, clock.AttachedCount);
    }

    [Fact]
    public void ARenderProjectionOnAChildEntity_IsRefusedToo()
    {
        using var physicsWorld = new PhysicsWorld(true, new TopDownElevationSimulationSpacePolicy());
        var parent = new Entity { Name = "Parent" };
        SetProperty(parent, nameof(Entity.World), CreateWorld(physicsWorld));
        var root = new TransformComponent();
        parent.RootComponent = root;
        var child = new Entity { Name = "Child" };
        var childRoot = new TransformComponent();
        child.RootComponent = childRoot;
        childRoot.AddChildComponent(new RenderProjectionComponent());
        parent.AddChild(child);
        var clock = new RenderInterpolationClock(Step);

        var error = Assert.Throws<InvalidOperationException>(() => root.AttachRenderInterpolation(clock));
        Assert.Contains("'Parent'", error.Message);
        Assert.Equal(0, clock.AttachedCount);
    }

    [Fact]
    public void ReplacingTheTransform_DoesNotRunTheRefusalAgain()
    {
        // Attached without a projection, then given one under a policy that refuses it: the attachment, already validated,
        // survives a new transform instead of throwing half way and leaving the root detached.
        using var physicsWorld = new PhysicsWorld(true, new TopDownElevationSimulationSpacePolicy());
        var entity = new Entity { Name = "Mover" };
        SetProperty(entity, nameof(Entity.World), CreateWorld(physicsWorld));
        var root = new CasaEngine.Tests.Scene.RenderInterpolationWorldTests.ReplaceableTransformComponent();
        entity.RootComponent = root;
        var clock = new RenderInterpolationClock(Step);
        root.AttachRenderInterpolation(clock);
        root.AddChildComponent(new RenderProjectionComponent());

        CasaEngine.Tests.Scene.RenderInterpolationWorldTests.AssertReplacingKeepsTheAttachment(clock, root);
    }

    [Fact]
    public void AnEntityWithARenderProjectionOutsideAWorld_IsRefused()
    {
        var (root, _) = CreateEntityWithProjection(null, false);
        var clock = new RenderInterpolationClock(Step);

        Assert.Throws<InvalidOperationException>(() => root.AttachRenderInterpolation(clock));
        Assert.Equal(0, clock.AttachedCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnderAnIdentityPolicy_TheRenderProjectionFollowsTheDrawnRoot(bool zUp)
    {
        using var physicsWorld = new PhysicsWorld(true, zUp ? new Identity3dZUpSimulationSpacePolicy() : new Identity3dSimulationSpacePolicy());
        var (root, projection) = CreateEntityWithProjection(physicsWorld, zUp);
        var clock = MoveBetweenTwoSteps(root, new Vector3(0f, 0f, 0f), new Vector3(10f, 36f, 16f));
        root.Update(0f);

        Drawn(clock, () => Assert.Equal(new Vector3(5f, 18f, 8f), projection.WorldMatrixNoScale.Translation));
        Assert.Equal(new Vector3(10f, 36f, 16f), projection.WorldMatrixNoScale.Translation);
    }
}
