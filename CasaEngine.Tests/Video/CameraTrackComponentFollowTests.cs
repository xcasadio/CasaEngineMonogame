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
/// The camera track component that follows a world position (ADR-0347), without a graphics device: the position of a key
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
            Logs.RemoveLogger(logger);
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
            Logs.RemoveLogger(logger);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TerminalFollowIsReleasedByTheClosingCommitWhetherOrNotAlphaOneWasDrawn(bool drawAtOne)
    {
        using var scene = new DrawnFollowScene("linear");
        var source = new CountedDrawnSource(scene.Follow);
        scene.StartDriven(source);
        scene.PoseTerminal();
        scene.Clock.Commit();
        Vector3 logicEye = scene.Camera.Position;
        int checks = source.AvailabilityChecks;
        Assert.Equal(1, checks);

        scene.Clock.Advance(DrawnFollowScene.Interval);
        if (drawAtOne)
        {
            AssertNear(logicEye, scene.ReadEye());
        }

        int drawnReads = source.DrawnReads;
        Assert.Equal(drawAtOne ? 1 : 0, drawnReads);
        scene.Clock.Commit();

        Assert.Equal(logicEye, scene.ReadEye());
        Assert.Equal(drawnReads, source.DrawnReads);
        Assert.Equal(checks, source.AvailabilityChecks);
    }

    [Theory]
    [InlineData("terminal", false)]
    [InlineData("same date", false)]
    [InlineData("same date", true)]
    [InlineData("between commits", false)]
    [InlineData("between commits", true)]
    public void OnlyACommitThatSeesTheLossDiscardsTerminalFollow(string loss, bool drawWhileLost)
    {
        using var scene = new DrawnFollowScene("linear");
        var source = new CountedDrawnSource(scene.Follow);
        scene.StartDriven(source);
        scene.PoseTerminal();
        Vector3 fallback = scene.Camera.Position - new Vector3(30f, 0f, 0f);
        if (loss != "terminal")
        {
            scene.Clock.Commit();
        }

        scene.Mesh.DetachRenderInterpolation();
        scene.Mesh.AttachRenderInterpolation(new RenderInterpolationClock(DrawnFollowScene.Interval));
        if (drawWhileLost)
        {
            AssertNear(new Vector3(20f, 0f, 0f) + fallback, scene.ReadEye());
        }

        bool lossCommitted = loss != "between commits";
        if (lossCommitted)
        {
            scene.Clock.Commit();
        }

        // The source is usable again and gives a different drawn position from the last logic offset.
        scene.Mesh.DetachRenderInterpolation();
        scene.Mesh.LocalPosition = new Vector3(8f, 3f, 0f);
        scene.Mesh.AttachRenderInterpolation(scene.Clock);
        scene.Clock.Advance(DrawnFollowScene.Interval / 2d);
        int reads = source.DrawnReads;
        Vector3 drawn = scene.ReadFollow();
        Assert.True(Vector3.Distance(drawn, fallback) > 1f);
        AssertNear(new Vector3(25f, 0f, 0f) + (lossCommitted ? fallback : drawn), scene.ReadEye());
        Assert.Equal(reads + (lossCommitted ? 0 : 1), source.DrawnReads);
        Assert.Equal(loss == "same date" ? 2 : 1, source.AvailabilityChecks);
        Assert.Equal(3, source.LogicReads);
    }

    [Fact]
    public void TerminalFollowCannotRearmAfterALogicLoss()
    {
        using var scene = new DrawnFollowScene();
        var source = new CountedDrawnSource(scene.Follow);
        scene.StartDriven(source);
        Vector3 lastOffset = scene.Camera.Position - new Vector3(20f, 0f, 0f);
        source.LogicReadable = false;
        scene.PoseTerminal();
        source.LogicReadable = true;
        scene.Clock.Commit();

        AssertNear(new Vector3(20f, 0f, 0f) + lastOffset, scene.ReadEye());
        Assert.Equal(0, source.AvailabilityChecks);
        Assert.Equal(0, source.DrawnReads);
    }

    [Fact]
    public void TerminalCommitLatchesAnUnreadableRigEvenWhenTheLogicPoseStillHasTheJoint()
    {
        using var scene = new DrawnFollowScene("linear");
        var source = new CountedDrawnSource(scene.Follow);
        scene.StartDriven(source);
        scene.PoseTerminal();
        scene.Clock.Commit();
        Vector3 fallback = scene.Camera.Position - new Vector3(30f, 0f, 0f);

        var mesh = scene.Mesh.SkinnedMesh;
        var originalRig = mesh.RiggedModel;
        var originalPose = scene.Mesh.CurrentModelPose;
        mesh.SetRiggedModel(PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh().RiggedModel);
        Assert.Same(originalPose, scene.Mesh.CurrentModelPose);
        scene.Clock.Commit();
        mesh.SetRiggedModel(originalRig);

        scene.Clock.Advance(DrawnFollowScene.Interval / 2d);
        Assert.True(Vector3.Distance(scene.ReadFollow(), fallback) > 0.1f);
        AssertNear(new Vector3(25f, 0f, 0f) + fallback, scene.ReadEye());
        Assert.Equal(2, source.AvailabilityChecks);
        Assert.Equal(0, source.DrawnReads);
    }

    [Fact]
    public void CutsToTheSameAssetUseOnlyTheIncomingSourceAndOptics()
    {
        using var scene = new DrawnFollowScene("linear", depthRange: true);
        var outgoing = new CountedDrawnSource(scene.Follow);
        scene.StartDriven(outgoing);
        scene.PoseTerminal();
        scene.Clock.Commit();
        Assert.True(scene.Track.IsEnded);
        int generation = scene.Track.PlayGeneration;

        Assert.True(CutsceneActionCoroutineFactory.TryGetCameraTrackFollow(scene.Rig.World, scene.Rig.World.CutsceneDirector,
            new PlayCameraTrackCutsceneActionData { FollowName = "Model" }, scene.Camera.Owner, out var rootFollow, out var failure), failure);
        var incoming = new CountedDrawnSource(rootFollow);
        Cut(incoming);
        AssertNear(new Vector3(10f, 0f, 0f) + scene.Mesh.Position, scene.ReadEye(out float fieldOfView, out float near, out float far));
        Assert.Equal((0.5f, 0.5f, 100f), (fieldOfView, near, far));
        Assert.Equal(1, incoming.DrawnReads);

        // Catch up all the way through the next terminal commit without reading its draw pose.
        scene.PoseNext();
        scene.PoseTerminal();
        scene.Clock.Commit();
        Cut(null);
        AssertNear(new Vector3(10f, 0f, 0f), scene.ReadEye(out fieldOfView, out near, out far));
        Assert.Equal((0.5f, 0.5f, 100f), (fieldOfView, near, far));
        Assert.Equal(generation + 2, scene.Track.PlayGeneration);
        Assert.Equal(0, outgoing.DrawnReads);
        Assert.Equal(1, incoming.DrawnReads);

        void Cut(ICameraTrackFollowSource follow)
        {
            scene.Clock.Advance(DrawnFollowScene.Interval);
            scene.PlayDriven(follow);
            scene.Clock.Commit();
            Assert.Equal(0f, scene.Clock.Alpha);
            Assert.False(scene.Track.IsEnded);
        }
    }

    [Theory]
    [InlineData("stop")]
    [InlineData("takeover")]
    [InlineData("camera clock")]
    public void LosingPresentationOwnershipDoesNotReadTheOutgoingTerminalSource(string reason)
    {
        using var scene = new DrawnFollowScene();
        var source = new CountedDrawnSource(scene.Follow);
        scene.StartDriven(source);
        scene.PoseTerminal();
        scene.Clock.Commit();
        scene.Clock.Advance(DrawnFollowScene.Interval / 2d);
        scene.ReadEye();
        Assert.Equal(1, source.DrawnReads);

        var clock = scene.Clock;
        switch (reason)
        {
            case "stop":
                scene.Track.Stop();
                break;
            case "takeover":
                // This is the ownership handoff used by CameraShot even if the track has already ended.
                scene.Camera.SetTrackRenderSource(null);
                break;
            case "camera clock":
                scene.Camera.DetachRenderInterpolation();
                clock = new RenderInterpolationClock(DrawnFollowScene.Interval);
                scene.Camera.AttachRenderInterpolation(clock);
                break;
        }

        clock.Commit();
        clock.OpenRenderScope();
        try
        {
            _ = RenderFrameFactory.From(scene.Camera);
        }
        finally
        {
            clock.CloseRenderScope();
        }
        Assert.Equal(1, source.DrawnReads);
        Assert.Equal(1, source.AvailabilityChecks);
    }

    [Fact]
    public void OneKeyPieceRetainsItsOwnTerminalFollowWhenItsCutResetsInterpolation()
    {
        using var scene = new DrawnFollowScene(singleKey: true);
        var source = new CountedDrawnSource(scene.Follow);
        scene.Clock.Advance(DrawnFollowScene.Interval);
        scene.Mesh.SeekAnimation(1f);
        scene.PlayDriven(source);
        Assert.True(scene.Track.IsEnded);
        scene.Clock.Commit();

        Vector3 drawnEye = new Vector3(10f, 0f, 0f) + scene.ReadFollow();
        Assert.True(Vector3.Distance(drawnEye, scene.Camera.Position) > 0.1f);
        AssertNear(drawnEye, scene.ReadEye());
        Assert.Equal(1, source.DrawnReads);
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

    private sealed class CountedDrawnSource(ICameraTrackFollowSource follow) : ICameraTrackFollowSource
    {
        public string Description => follow.Description;
        public bool LogicReadable { get; set; } = true;
        public int LogicReads { get; private set; }
        public int AvailabilityChecks { get; private set; }
        public int DrawnReads { get; private set; }

        public bool TryGetWorldPosition(out Vector3 position)
        {
            LogicReads++;
            position = default;
            return LogicReadable && follow.TryGetWorldPosition(out position);
        }

        public bool CanReadDrawnWorldPosition(RenderInterpolationClock clock)
        {
            AvailabilityChecks++;
            return follow.CanReadDrawnWorldPosition(clock);
        }

        public bool TryGetDrawnWorldPosition(RenderInterpolationClock clock, out Vector3 position)
        {
            DrawnReads++;
            return follow.TryGetDrawnWorldPosition(clock, out position);
        }
    }

    [Fact]
    public void AFollowedEntityPlacedByABoneAttachmentOnAnotherClock_HasNoReadableDrawnPosition()
    {
        // ADR-0547: the clocks compared are those of what places the entity, the attachment it names included. A child entity
        // is not listed by its world (ADR-0076), so it is listed here by hand, as this fixture lists its own entities.
        var scene = new DrawnFollowScene();
        var grip = new BoneAttachmentComponent { Name = "Grip", BoneName = "Child" };
        scene.Mesh.AddChildComponent(grip);
        grip.AttachRenderInterpolation(new RenderInterpolationClock(DrawnFollowScene.Interval, captureSkinnedPosesSynchronously: true));
        var held = new CasaEngine.Framework.Scene.Entities.Entity { Name = "Held", RootComponent = new TransformComponent(), ParentAttachmentName = "Grip" };
        scene.Mesh.Owner!.AddChild(held);
        typeof(CasaEngine.Framework.Scene.Entities.Entity).GetMethod("ResolveParentAttachment", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(held, null);
        scene.Rig.World.Entities.Add(held);
        Assert.True(CutsceneActionCoroutineFactory.TryGetCameraTrackFollow(scene.Rig.World, scene.Rig.World.CutsceneDirector,
            new PlayCameraTrackCutsceneActionData { FollowName = "Held" }, scene.Camera.Owner!, out var follow, out var failure), failure);

        Assert.False(follow.CanReadDrawnWorldPosition(scene.Clock));
    }

    private sealed class DrawnFollowScene : IDisposable
    {
        public const double Interval = 0.125d;
        public readonly CameraTrackTestRig Rig;
        public readonly RenderInterpolationClock Clock = new(Interval, captureSkinnedPosesSynchronously: true);
        public readonly SkinnedMeshComponent Mesh = SkinnedMeshRenderPoseTests.CreateRotatingJointActor();
        public readonly PerspectiveCameraComponent Camera;
        public readonly CameraTrackComponent Track;
        public readonly ICameraTrackFollowSource Follow;

        public DrawnFollowScene(string interpolation = "step", bool singleKey = false, bool depthRange = false)
        {
            Rig = new CameraTrackTestRig(CameraTrackTestRig.TrackJson(singleKey ? [0] : [0, 1, 2],
                interpolation, depthRange, rateNumerator: 2));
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

        public void PlayDriven(ICameraTrackFollowSource follow)
        {
            Track.PlayDriven(null, follow);
            Track.PoseDriven(0, 2);
            Track.ResetRenderInterpolation(Clock);
        }

        public void StartDriven(ICameraTrackFollowSource follow)
        {
            PlayDriven(follow);
            Clock.Commit();
            PoseNext();
            Clock.Commit();
        }

        public void PoseNext()
        {
            Clock.Advance(Interval);
            Mesh.SeekAnimation(0.5f);
            Track.PoseDriven(1, 2);
        }

        public void PoseTerminal()
        {
            Clock.Advance(Interval);
            Mesh.SeekAnimation(1f);
            Track.PoseDriven(2, 2);
        }

        public Vector3 ReadEye() => ReadEye(out _, out _, out _);

        public Vector3 ReadEye(out float fieldOfView, out float near, out float far)
        {
            Clock.OpenRenderScope();
            try
            {
                fieldOfView = Camera.FieldOfView;
                near = Camera.NearPlane;
                far = Camera.FarPlane;
                return RenderFrameFactory.From(Camera).CameraPosition;
            }
            finally
            {
                Clock.CloseRenderScope();
            }
        }

        public Vector3 ReadFollow()
        {
            Clock.OpenRenderScope();
            try
            {
                Assert.True(Follow.TryGetDrawnWorldPosition(Clock, out var position));
                return position;
            }
            finally
            {
                Clock.CloseRenderScope();
            }
        }

        public void Dispose() => Rig.Dispose();
    }
}
