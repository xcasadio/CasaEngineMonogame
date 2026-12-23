using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Xunit;
using TestSceneComponent = CasaEngine.Tests.Animation.BoneAttachmentTestRig.TestSceneComponent;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// ADR-0404 while a render-time pose is presented: a perspective camera that samples its track at render time, at the root
/// of a child entity under a turned parent. Its orientation reads the presented pose composed with the parent while the
/// render scope is open, and the logic pose once it is closed.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class SceneComponentPresentedOrientationTests
{
    private static readonly Quaternion QuarterTurnAboutY = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.PiOver2);
    private static readonly Quaternion TiltAboutX = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.6f);
    private static readonly Quaternion Written = Quaternion.Normalize(Quaternion.CreateFromYawPitchRoll(0.4f, -0.9f, 1.3f));

    [Fact]
    public void UnderAParent_ReadsThePresentedPoseComposedWithTheParent()
    {
        using var rig = new CameraTrackTestRig(TurningTrackJson());
        var (camera, clock) = AddPresentedCameraUnderTurnedParent(rig);
        var logic = camera.Orientation;
        var logicLocal = camera.LocalOrientation;

        clock.OpenRenderScope();
        try
        {
            Assert.True(camera.TryGetPresentedLocalMatrix(out var presented));
            // The presented pose is not the logic one: the read below follows the pose that is drawn.
            Assert.True(MathF.Abs(Quaternion.Dot(Quaternion.CreateFromRotationMatrix(presented), logicLocal)) < 0.9999f);
            var expected = Quaternion.Concatenate(Quaternion.CreateFromRotationMatrix(presented), QuarterTurnAboutY);
            SceneComponentWorldOrientationTests.AssertSameRotation(expected, camera.Orientation);
        }
        finally
        {
            clock.CloseRenderScope();
        }

        Assert.False(camera.TryGetPresentedLocalMatrix(out _));
        SceneComponentWorldOrientationTests.AssertSameRotation(logic, camera.Orientation);
    }

    /// <summary>
    /// Writing a transform while the world is drawn is a developer error (ADR-0350): in <c>DEBUG</c> the write throws. In other
    /// builds it goes through, and the frame of the write is the parent frame: it does not depend on the logic local
    /// orientation the presented pose replaces.
    /// </summary>
    [Fact]
    public void UnderAParent_AWriteWhileThePoseIsPresented_IsRelativeToTheParentFrame()
    {
        using var rig = new CameraTrackTestRig(TurningTrackJson());
        var (camera, clock) = AddPresentedCameraUnderTurnedParent(rig);
        // A logic local orientation other than the track's, committed and drawn halfway: inside the scope the local matrix
        // read is that drawn one, which is not the presented pose.
        camera.LocalOrientation = TiltAboutX;
        clock.Commit();
        clock.Advance(0.0625d);

        clock.OpenRenderScope();
        try
        {
            Assert.True(camera.TryGetPresentedLocalMatrix(out var presented));
            Assert.True(MathF.Abs(Quaternion.Dot(Quaternion.CreateFromRotationMatrix(presented), camera.LocalOrientation)) < 0.9999f);
#if DEBUG
            Assert.Throws<InvalidOperationException>(() => camera.Orientation = Written);
            return;
#else
            camera.Orientation = Written;
#endif
        }
        finally
        {
            clock.CloseRenderScope();
        }

#if !DEBUG
        Assert.False(camera.TryGetPresentedLocalMatrix(out _));
        SceneComponentWorldOrientationTests.AssertSameRotation(Written, camera.Orientation);
        SceneComponentWorldOrientationTests.AssertSameRotation(
            Quaternion.Concatenate(Written, Quaternion.Inverse(QuarterTurnAboutY)), camera.LocalOrientation);
#endif
    }

    /// <summary>Five linear keys, 8 per second, that move along X and turn about X by 0.3 radians each.</summary>
    private static string TurningTrackJson()
    {
        var keys = string.Join(",", Enumerable.Range(0, 5).Select(frame =>
        {
            float half = 0.15f * frame;
            return FormattableString.Invariant(
                $"{{\"frame\": {frame}, \"position\": [{10 * (frame + 1)}, 0, 0], \"rotation\": [{MathF.Sin(half)}, 0, 0, {MathF.Cos(half)}], \"field_of_view\": 0.5}}");
        }));
        return $"{{\"frame_rate\": {{\"numerator\": 8, \"denominator\": 1}}, \"interpolation\": \"linear\", \"keys\": [{keys}]}}";
    }

    private static (PerspectiveCameraComponent Camera, RenderInterpolationClock Clock) AddPresentedCameraUnderTurnedParent(
        CameraTrackTestRig rig)
    {
        var parent = new Entity { Name = "Parent", RootComponent = new TestSceneComponent { LocalOrientation = QuarterTurnAboutY } };
        var entity = new Entity { Name = "Camera", RootComponent = new PerspectiveCameraComponent() };
        entity.AddComponent(new CameraTrackComponent { Track = CameraTrackTestRig.TrackName, Clock = string.Empty });
        parent.AddChild(entity);
        rig.World.AddEntityReferenceImmediate(new EntityReference { Entity = parent }, parent);

        var camera = CameraTrackTestRig.Camera(entity);
        var track = CameraTrackTestRig.Track(entity);
        var clock = rig.World.RuntimeSystems.CreateRenderInterpolationClock(0.125d);
        entity.PolicySourceMode = EntityPolicySourceMode.Explicit;
        entity.TickPolicy = TickPolicy.EveryFrame;
        camera.AttachRenderInterpolation(clock);
        camera.SampleCameraTrackAtRenderTime = true;
        track.Play();
        track.AlignPresentationClock(clock, 0d, 0d);
        clock.Commit();
        rig.World.Update(0.125f);
        clock.Commit();
        return (camera, clock);
    }
}
