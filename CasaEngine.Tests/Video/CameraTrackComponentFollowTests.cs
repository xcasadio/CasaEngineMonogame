using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.Cutscenes;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Video;

/// <summary>
/// The camera track component that follows a world position (ADR-0320), without a graphics device: the position of a key
/// becomes an offset added to the source, in world axes, the orientation, the field of view and the depth range are the ones
/// of the key, a source that moves is followed in every update, a source that is lost is reported once. Runs in
/// <see cref="ProjectEnvironmentCollection"/>: the asset catalogue and the log seam are global state. The component clocked by a
/// video is tested in <see cref="CameraTrackComponentFollowGpuTests"/>.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraTrackComponentFollowTests
{
    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    internal sealed class MovingSource : ICameraTrackFollowSource
    {
        public Vector3 Position { get; set; }

        public bool IsReadable { get; set; } = true;

        public int Reads { get; private set; }

        public string Description => "moving source";

        public bool TryGetWorldPosition(out Vector3 position)
        {
            Reads++;
            position = Position;
            return IsReadable;
        }
    }

    private static readonly Vector3 SourcePosition = new(100f, 5f, -3f);

    [Fact]
    public void WithASource_ThePositionOfTheKeyIsAnOffsetFromTheSource_InWorldAxes()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);

        track.Play(new MovingSource { Position = SourcePosition });

        // The first picture already carries the follow: key 0 is (10, 0, 0).
        Assert.Equal(new Vector3(110f, 5f, -3f), camera.LocalPosition);
        entity.Update(0.11f);
        Assert.Equal(new Vector3(120f, 5f, -3f), camera.LocalPosition);
        entity.Update(0.1f);
        Assert.Equal(new Vector3(130f, 5f, -3f), camera.LocalPosition);
    }

    [Fact]
    public void WithASource_TheOrientationTheFieldOfViewAndTheDepthRangeAreTheOnesOfTheKey()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }, depthRange: true));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);

        track.Play(new MovingSource { Position = SourcePosition });
        entity.Update(0.11f);

        // The rotation of the key is the identity; a Hermite key may flip the sign of a quaternion, so the sign is not compared.
        Assert.Equal(1f, MathF.Abs(Quaternion.Dot(Quaternion.Identity, camera.LocalOrientation)), 5);
        Assert.Equal(0.51f, camera.FieldOfView, 4);
        Assert.Equal(1.5f, camera.NearPlane);
        Assert.Equal(200f, camera.FarPlane);
    }

    [Fact]
    public void ASourceThatMoves_IsFollowedInEveryUpdate_OnAStepTrackBetweenTwoPictures()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var source = new MovingSource { Position = new Vector3(0f, 0f, 0f) };
        track.Play(source);
        Assert.Equal(new Vector3(10f, 0f, 0f), camera.LocalPosition);

        // 0.01 s of a 0.1 s picture: the frame does not change, the camera still moves with the source.
        source.Position = new Vector3(1f, 2f, 3f);
        entity.Update(0.01f);
        Assert.Equal(new Vector3(11f, 2f, 3f), camera.LocalPosition);

        source.Position = new Vector3(4f, 5f, 6f);
        entity.Update(0.01f);
        Assert.Equal(new Vector3(14f, 5f, 6f), camera.LocalPosition);
    }

    [Fact]
    public void ASourceThatMoves_IsFollowedOnALinearTrack_AddedToTheSampledPosition()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }, "linear"));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var source = new MovingSource { Position = new Vector3(0f, 7f, 0f) };
        track.Play(source);

        entity.Update(0.05f);
        Assert.Equal(new Vector3(15f, 7f, 0f), camera.LocalPosition);

        source.Position = new Vector3(2f, 7f, 1f);
        entity.Update(0.05f);
        Assert.Equal(new Vector3(22f, 7f, 1f), camera.LocalPosition);
    }

    [Fact]
    public void TheSourceIsReadFreshForEachPoseWritten_AndOnceInAnUpdateThatPosesNothing()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var track = CameraTrackTestRig.Track(entity);
        var source = new MovingSource();
        track.Play(source);
        Assert.Equal(1, source.Reads);

        entity.Update(0.01f);
        Assert.Equal(2, source.Reads);

        // The update that changes the picture writes a new pose: one read, not two.
        entity.Update(0.1f);
        Assert.Equal(3, source.Reads);
    }

    [Fact]
    public void ASourceThatCannotBeReadAnyMore_KeepsTheLastOffset_TheTrackGoesOn_AndOneWarningIsLogged()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var source = new MovingSource { Position = new Vector3(100f, 0f, 0f) };
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            track.Play(source);
            source.Position = new Vector3(200f, 0f, 0f);
            entity.Update(0.01f);
            Assert.Equal(new Vector3(210f, 0f, 0f), camera.LocalPosition);

            source.IsReadable = false;
            source.Position = new Vector3(999f, 0f, 0f);
            entity.Update(0.01f);
            entity.Update(0.1f);
            entity.Update(0.1f);
        }
        finally
        {
            Logs.Close();
        }

        // The last offset added (200, 0, 0) stays; the keys go on: key 2 is (30, 0, 0).
        Assert.Equal(new Vector3(230f, 0f, 0f), camera.LocalPosition);
        Assert.True(track.IsPlaying);
        var warning = Assert.Single(logger.Warnings);
        Assert.Contains("moving source", warning);
        Assert.Contains(CameraTrackTestRig.TrackName, warning);
        Assert.Contains("Camera", warning);
    }

    [Fact]
    public void AfterPlayWithoutASource_TheTrackIsPlayedAsBefore_AndTheSourceIsNotRead()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var source = new MovingSource { Position = SourcePosition };
        track.Play(source);
        entity.Update(0.11f);
        var reads = source.Reads;

        track.Play();
        Assert.Equal(new Vector3(10f, 0f, 0f), camera.LocalPosition);
        entity.Update(0.11f);

        Assert.Equal(new Vector3(20f, 0f, 0f), camera.LocalPosition);
        Assert.Equal(reads, source.Reads);
    }

    [Fact]
    public void Stop_EndsTheFollow_TheCameraKeepsItsPose_AndTheSourceIsNotReadAgain()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var source = new MovingSource { Position = SourcePosition };
        track.Play(source);
        entity.Update(0.01f);
        var reads = source.Reads;

        track.Stop();
        source.Position = new Vector3(-50f, 0f, 0f);
        entity.Update(0.2f);

        Assert.Equal(new Vector3(110f, 5f, -3f), camera.LocalPosition);
        Assert.Equal(reads, source.Reads);
    }

    [Fact]
    public void WhenTheTrackEnds_TheLastKeyIsPosedWithTheSourceOfThatUpdate_AndTheFollowEnds()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var source = new MovingSource { Position = new Vector3(1f, 0f, 0f) };
        track.Play(source);

        entity.Update(0.25f);
        source.Position = new Vector3(2f, 0f, 0f);
        entity.Update(0.2f);
        Assert.True(track.IsEnded);
        Assert.Equal(new Vector3(32f, 0f, 0f), camera.LocalPosition);
        var reads = source.Reads;

        source.Position = new Vector3(3f, 0f, 0f);
        entity.Update(0.5f);

        Assert.Equal(new Vector3(32f, 0f, 0f), camera.LocalPosition);
        Assert.Equal(reads, source.Reads);
    }

    [Fact]
    public void ADisabledEntity_StopsTheFollow()
    {
        using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(new[] { 0, 1, 2 }));
        var entity = rig.AddCamera(null);
        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var source = new MovingSource { Position = SourcePosition };
        track.Play(source);
        var reads = source.Reads;

        entity.IsEnabled = false;
        entity.IsEnabled = true;
        entity.Update(0.2f);

        Assert.False(track.IsPlaying);
        Assert.Equal(reads, source.Reads);
        Assert.Equal(new Vector3(110f, 5f, -3f), camera.LocalPosition);
    }

    [Fact]
    public void WithASource_Update_AllocatesNothing_OnAStepTrackAndOnALinearTrack()
    {
        foreach (var interpolation in new[] { "step", "linear" })
        {
            using var rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(Enumerable.Range(0, 60).ToArray(), interpolation));
            var entity = rig.AddCamera(null);
            var track = CameraTrackTestRig.Track(entity);
            var source = new MovingSource();
            track.Play(source);
            track.Update(0.03f);

            var before = AllocationWindow.Start();
            for (var i = 0; i < 100; i++)
            {
                source.Position = new Vector3(i, 0f, 0f);
                track.Update(0.03f);
            }

            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.Equal(0, allocated);
            Assert.True(track.IsPlaying);
        }
    }

    [Fact]
    public void StepTrackWithoutANewKeyFollowsTheDrawnJointBeforeAndAfterReadingThePalette()
    {
        using var scene = new DrawnFollowScene();
        scene.Step(1f);
        Vector3 logic = scene.Camera.Position;
        var palette = SkinnedMeshRenderPoseTests.GetRenderPose(scene.Mesh);
        for (int quarter = 0; quarter <= 4; quarter++)
        {
            scene.Clock.OpenRenderScope();
            try
            {
                Vector3 eye = scene.Camera.Position;
                Matrix joint = Matrix.Invert(scene.Mesh.SkeletonDefinition.GetInverseBindMatrix(1)) * palette.SkinningPalette[1];
                Vector3 drawn = Vector3.Transform(joint.Translation, scene.Mesh.WorldMatrixWithScale);
                AssertNear(drawn + new Vector3(10f, 0f, 0f), eye);
                Assert.Equal(eye, scene.Camera.Position);
            }
            finally
            {
                scene.Clock.CloseRenderScope();
            }
            Assert.Equal(logic, scene.Camera.Position);
            scene.Clock.Advance(DrawnFollowScene.Interval / 4d);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EntityFollowKeepsTheKeyInWorldAxesWhenTheCameraHasARotatedParent(bool interpolated)
    {
        using var scene = new DrawnFollowScene();
        scene.Camera.Parent = new PerspectiveCameraComponent
        {
            LocalPosition = new Vector3(3f, 4f, 0f),
            LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathHelper.PiOver2),
        };
        if (!interpolated)
        {
            scene.Mesh.DetachRenderInterpolation();
        }

        Assert.True(CutsceneActionCoroutineFactory.TryGetCameraTrackFollow(scene.Rig.World, scene.Rig.World.CutsceneDirector,
            new PlayCameraTrackCutsceneActionData { FollowName = "Model" }, scene.Camera.Owner, out var follow, out var failure), failure);
        scene.Track.Play(follow);
        scene.Clock.Commit();
        scene.Mesh.LocalPosition = new Vector3(6f, 0f, 0f);
        scene.Step(0.5f);
        scene.Clock.Advance(DrawnFollowScene.Interval / 2d);

        scene.Clock.OpenRenderScope();
        try
        {
            AssertNear(new Vector3(interpolated ? 13f : 16f, 0f, 0f), scene.Camera.Position);
            AssertNear(scene.Camera.Position, Matrix.Invert(scene.Camera.ViewMatrix).Translation);
        }
        finally
        {
            scene.Clock.CloseRenderScope();
        }
    }

    [Theory]
    [InlineData("removed")]
    [InlineData("skeleton")]
    [InlineData("clock")]
    public void DrawnFollowFallsBackToTheLastLogicOffsetWithoutReadingAnUnavailableOrUnsynchronizedJoint(string loss)
    {
        using var scene = new DrawnFollowScene();
        scene.Step(0.5f);
        Vector3 lastEye = scene.Camera.LocalPosition;
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            if (loss == "removed")
            {
                scene.Rig.World.Entities.Remove(scene.Mesh.Owner);
            }
            else if (loss == "skeleton")
            {
                scene.Mesh.SkinnedMesh = PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh();
            }
            else
            {
                scene.Mesh.DetachRenderInterpolation();
                scene.Mesh.AttachRenderInterpolation(new RenderInterpolationClock(DrawnFollowScene.Interval));
                scene.Mesh.LocalPosition = new Vector3(3f, 0f, 0f);
            }

            scene.Clock.OpenRenderScope();
            try
            {
                Assert.Equal(lastEye, scene.Camera.Position);
            }
            finally
            {
                scene.Clock.CloseRenderScope();
            }
            Assert.Empty(logger.Warnings);

            scene.Track.Update(0.5f);
            scene.Track.Update(0.5f);
            Assert.Equal(loss != "clock" ? 1 : 0, logger.Warnings.Count);
        }
        finally
        {
            Logs.Close();
        }
    }

    [Fact]
    public void StandaloneDrawnFollowAllocatesNothingAcrossScopesStepsAndCuts()
    {
        using var scene = new DrawnFollowScene();
        Run();
        long before = AllocationWindow.Start();
        float checksum = Run();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, bytes);
        Assert.True(checksum > 0f);

        float Run()
        {
            float sum = 0f;
            for (int frame = 0; frame < 1200; frame++)
            {
                if (frame % 25 == 0)
                {
                    scene.Track.Play(scene.Follow);
                }

                if (frame % 5 == 0)
                {
                    scene.Step(frame % 10 == 0 ? 1f : 0f);
                }
                else
                {
                    scene.Clock.Advance(DrawnFollowScene.Interval / 4d);
                }

                scene.Clock.OpenRenderScope();
                var view = RenderFrameFactory.From(scene.Camera);
                sum += view.CameraPosition.X + scene.Camera.Position.X + scene.Camera.ProjectionMatrix.M11;
                scene.Clock.CloseRenderScope();
            }

            return sum;
        }
    }

    private static void AssertNear(Vector3 expected, Vector3 actual)
        => Assert.InRange(Vector3.Distance(expected, actual), 0f, 1e-5f);

    private sealed class DrawnFollowScene : IDisposable
    {
        public const double Interval = 0.125d;
        public readonly CameraTrackTestRig Rig = new(CameraTrackTestRig.TrackJson([0, 1, 2], rateNumerator: 2));
        public readonly RenderInterpolationClock Clock = new(Interval, captureSkinnedPosesSynchronously: true);
        public readonly SkinnedMeshComponent Mesh = SkinnedMeshRenderPoseTests.CreateRotatingJointActor();
        public readonly PerspectiveCameraComponent Camera;
        public readonly CameraTrackComponent Track;
        public readonly ICameraTrackFollowSource Follow;

        public DrawnFollowScene()
        {
            Mesh.Owner.Name = "Model";
            Rig.World.Entities.Add(Mesh.Owner);
            Mesh.PlayAnimation("Turn", false);
            Mesh.AttachRenderInterpolation(Clock);
            var cameraEntity = Rig.AddCamera(null);
            Camera = CameraTrackTestRig.Camera(cameraEntity);
            Camera.AttachRenderInterpolation(Clock);
            Camera.SampleCameraTrackAtRenderTime = true;
            Track = CameraTrackTestRig.Track(cameraEntity);
            Assert.True(CutsceneActionCoroutineFactory.TryGetCameraTrackFollow(Rig.World, Rig.World.CutsceneDirector,
                new PlayCameraTrackCutsceneActionData { FollowName = "Model", Bone = "Child" }, cameraEntity,
                out var follow, out var failure), failure);
            Follow = follow;
            Track.Play(Follow);
            Clock.Commit();
        }

        public void Step(float animationTime)
        {
            Clock.Advance(Interval);
            Mesh.SeekAnimation(animationTime);
            Track.Update((float)Interval);
            Clock.Commit();
        }

        public void Dispose() => Rig.Dispose();
    }
}
