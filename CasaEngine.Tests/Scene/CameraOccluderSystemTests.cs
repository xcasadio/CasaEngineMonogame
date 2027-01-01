using System.Collections;
using System.Reflection;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.CameraOcclusion;
using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.RenderGroups;
using CasaEngine.Tests.Cutscenes;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Scene;

/// <summary>
/// The camera occluder system (ADR-0394 D3, D4, D9): the aimed point, the test of each view, the state per camera and its
/// time. Frames are built by hand, without a graphics device. Runs in <see cref="ProjectEnvironmentCollection"/>: the asset
/// catalogue and the log are global state.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class CameraOccluderSystemTests : IDisposable
{
    private const float FrameSeconds = 0.1f;

    // A horizontal plate at a height of 9, x from 0 to 1, z from 0 to 5: the top of a beam.
    private static readonly Vector3[] Plate = [new(0f, 9f, 0f), new(1f, 9f, 0f), new(1f, 9f, 5f), new(0f, 9f, 5f)];

    // From under the plate, aiming above it: the segment crosses the plate at (0.5, 9, 1.4).
    private static readonly Vector3 EyeBelow = new(0.5f, 7f, -3f);
    private static readonly Vector3 TargetAbove = new(0.5f, 12f, 8f);

    private static readonly Matrix Projection = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 1f, 0.1f, 1000f);

    private readonly CameraTrackTestRig _rig = new(CameraTrackTestRig.TrackJson([0, 1]));
    private readonly CapturingLogger _logger = new();

    public CameraOccluderSystemTests()
    {
        Logs.AddLogger(_logger);
    }

    public void Dispose()
    {
        Logs.RemoveLogger(_logger);
        _rig.Dispose();
    }

    private World World => _rig.World;

    private CameraOccluderSystem System => World.RuntimeSystems.CameraOccluders;

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public List<string> Infos { get; } = new();

        public void Close() { }

        public void WriteTrace(string msg) { }

        public void WriteDebug(string msg) { }

        public void WriteInfo(string msg) => Infos.Add(msg);

        public void WriteWarning(string msg) => Warnings.Add(msg);

        public void WriteError(string msg) { }
    }

    private static StaticModelMesh Quad(Vector3[] corners)
    {
        var mesh = new StaticModelMesh();
        mesh.SetData(
            new[]
            {
                Vertex(corners[0]), Vertex(corners[1]), Vertex(corners[2]), Vertex(corners[3]),
            },
            new uint[] { 0, 2, 1, 0, 3, 2 });
        return mesh;
    }

    private static VertexPositionNormalTexture Vertex(Vector3 position) => new(position, Vector3.Up, Vector2.Zero);

    private CameraOccluderComponent AddOccluder(string name, Vector3[] corners, Entity parent = null)
        => AddOccluder(name, Quad(corners), parent);

    private CameraOccluderComponent AddOccluder(string name, StaticModelMesh mesh, Entity parent = null)
    {
        var entity = new Entity { Name = name, RootComponent = new StaticModelSubMeshComponent { ModelMesh = mesh } };
        var marker = new CameraOccluderComponent();
        entity.AddComponent(marker);
        Enter(entity, parent);
        return marker;
    }

    private void Enter(Entity entity, Entity parent = null)
    {
        if (parent == null)
        {
            World.AddEntityReferenceImmediate(new EntityReference { Entity = entity }, entity);
        }
        else
        {
            parent.AddChild(entity);
        }
    }

    private PerspectiveCameraComponent AddCamera(string name = "Camera", string track = "")
        => CameraTrackTestRig.Camera(_rig.AddCamera(null, name, track));

    private static RenderFrame Frame(CameraComponent camera, Matrix? projection = null)
        => new(camera.ViewMatrix, projection ?? Projection, camera.Position, new Rectangle(0, 0, 64, 64)) { Camera = camera };

    // One view of a game frame: the frame begins, the view is tested, and the visibility it gave is returned.
    private float DrawOneView(CameraOccluderComponent marker, CameraComponent camera, float seconds = FrameSeconds)
    {
        System.BeginFrame(seconds);
        return View(marker, camera);
    }

    // A first picture in which the plate is out of the way, then the segment through it: the pair exists, and continuous
    // motion fades from there (a new pair takes its final visibility at once, ADR-0394 D11).
    private void FirstPictureFree(CameraOccluderComponent marker, PerspectiveCameraComponent camera)
    {
        camera.SetPositionAndTarget(EyeBelow, new Vector3(5f, 12f, 8f));
        Assert.Equal(1f, DrawOneView(marker, camera));
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
    }

    private float View(CameraOccluderComponent marker, CameraComponent camera, Matrix? projection = null, bool edit = false)
    {
        RenderFrame frame = Frame(camera, projection);
        System.BeginView(in frame, edit);
        float visibility = marker.CurrentViewVisibility;
        System.EndView();
        Assert.Equal(1f, marker.CurrentViewVisibility);
        return visibility;
    }

    [Fact]
    public void AMarker_RegistersWhileItsEntityIsActive()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);

        Assert.Same(marker, Assert.Single(System.Occluders));
        Assert.Same(marker, marker.Owner.CameraOccluder);

        marker.Owner.IsEnabled = false;
        Assert.Empty(System.Occluders);
        Assert.Null(marker.Owner.CameraOccluder);

        marker.Owner.IsEnabled = true;
        Assert.Same(marker, Assert.Single(System.Occluders));
    }

    [Fact]
    public void TheSegmentToTheKeptTarget_HidesTheBeam()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);

        Assert.Equal(0f, DrawOneView(marker, camera));
        Assert.Equal(1, System.LastViewOccludersHidden);

        // The same eye aiming beside the plate: the segment misses it, and the eye is far from it.
        camera.SetPositionAndTarget(EyeBelow, new Vector3(5f, 12f, 8f));
        Assert.Equal(1f, DrawOneView(marker, camera));
    }

    [Theory]
    [InlineData(-0.02f, 0f)]
    [InlineData(-0.02f, 1f)]
    [InlineData(1.02f, 0f)]
    [InlineData(1.02f, 1f)]
    public void AtTheLimit_AShakeOfTheCamera_ChangesNothing(float x, float offset)
    {
        // Straight segments just beside the plate, then just inside it: the shaken eye would cross the edge.
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        float inside = x < 0f ? x + 0.04f : x - 0.04f;
        camera.SetPositionAndTarget(new Vector3(x, 7f, -3f), new Vector3(x, 12f, 8f));
        var shake = new CameraOffsetLayer();
        camera.AddOffset(shake);
        for (int index = 0; index < 4; index++)
        {
            // The axes of the camera: its right is -X or +X of the world, so both signs are tried.
            float side = index % 2 == 0 ? 0.3f : -0.3f;
            shake.Offset = new CameraShakeOffset(new Vector3(side * offset, 0f, 0f), new Vector3(0f, 0f, 5f * offset));
            Assert.Equal(1f, DrawShaken());
        }

        camera.SetPositionAndTarget(new Vector3(inside, 7f, -3f), new Vector3(inside, 12f, 8f));
        System.BeginFrame(1000f);
        DrawShaken();
        for (int index = 0; index < 4; index++)
        {
            float side = index % 2 == 0 ? 0.3f : -0.3f;
            shake.Offset = new CameraShakeOffset(new Vector3(side * offset, 0f, 0f), new Vector3(0f, 0f, 5f * offset));
            System.BeginFrame(1000f);
            Assert.Equal(0f, DrawShaken());
        }

        float DrawShaken()
        {
            System.BeginFrame(FrameSeconds);
            RenderFrame frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, 64, 64)) with { Projection = Projection };
            System.BeginView(in frame, false);
            float visibility = marker.CurrentViewVisibility;
            System.EndView();
            return visibility;
        }
    }

    [Fact]
    public void AShakeThatTurnsTheCamera_KeepsTheAimedPoint()
    {
        // The turn is above the tolerance of the kept target: read in the shaken view, the camera would aim at nothing and the beam
        // in front of its target would show.
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        var shake = new CameraOffsetLayer { Offset = new CameraShakeOffset(Vector3.Zero, new Vector3(CameraOccluderSystem.KeptTargetToleranceDegrees + 3f, 0f, 0f)) };
        camera.AddOffset(shake);

        System.BeginFrame(FrameSeconds);
        RenderFrame frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, 64, 64)) with { Projection = Projection };
        System.BeginView(in frame, false);
        float visibility = marker.CurrentViewVisibility;
        System.EndView();

        Assert.NotEqual(frame.UnshakenView, frame.View);
        Assert.Equal(0f, visibility);
    }

    [Fact]
    public void WithoutAnAimedPoint_OnlyTheCameraVolumeCounts()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        camera.ClearKeptTarget();

        Assert.Equal(1f, DrawOneView(marker, camera));

        // The eye 0.05 under the plate: the near plane cuts it.
        camera.LocalPosition = new Vector3(0.5f, 8.95f, 2.5f);
        Assert.Null(camera.KeptTarget);
        Assert.Equal(0f, DrawOneView(marker, camera));
        Assert.Equal(CameraOcclusionHit.CameraVolume, LastHit(marker, camera));
    }

    [Fact]
    public void TheEyeInsideTheBox_HidesTheBeam()
    {
        var box = new Vector3[] { new(0f, 8f, 0f), new(1f, 8f, 0f), new(1f, 10f, 5f), new(0f, 10f, 5f) };
        CameraOccluderComponent marker = AddOccluder("Ramp", box);
        marker.Test = CameraOccluderTest.Bounds;
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(new Vector3(0.5f, 9.9f, 0.5f), new Vector3(0.5f, 9.9f, -20f));

        Assert.Equal(0f, DrawOneView(marker, camera));
        Assert.True((LastHit(marker, camera) & CameraOcclusionHit.CameraVolume) != 0);
    }

    [Fact]
    public void TheEyeInsideAClosedMesh_GivesWayAtOnce_WithOrWithoutAnAimedPoint()
    {
        var box = new BoxPrimitive(4f, 4f, 4f);
        var mesh = new StaticModelMesh();
        mesh.SetData(box.Vertices.ToArray(), box.Indices.ToArray());
        CameraOccluderComponent marker = AddOccluder("Room", mesh);
        marker.Response = CameraOccluderResponse.Dither;
        marker.FadeOutSeconds = 0.5f;
        Assert.Equal(CameraOccluderTest.Triangles, marker.Test);
        PerspectiveCameraComponent camera = AddCamera();

        // The eye at the centre, its faces 2 units away, the aimed point outside: hidden at once, no fade.
        camera.SetPositionAndTarget(Vector3.Zero, new Vector3(0f, 0f, -20f));
        Assert.NotNull(camera.KeptTarget);
        Assert.Equal(0f, DrawOneView(marker, camera));
        Assert.Equal(CameraOcclusionHit.CameraVolume | CameraOcclusionHit.Segment, LastHit(marker, camera));

        // Without an aimed point.
        camera.ClearKeptTarget();
        Assert.Equal(0f, DrawOneView(marker, camera));
        Assert.Equal(CameraOcclusionHit.CameraVolume, LastHit(marker, camera));
    }

    [Fact]
    public void TheTargetClearance_ShortensTheSegmentAtTheAimedPoint()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        Vector3 direction = Vector3.Normalize(TargetAbove - EyeBelow);
        float toPlate = (9f - EyeBelow.Y) / direction.Y;
        // The aimed point 0.3 past the plate along the segment.
        camera.SetPositionAndTarget(EyeBelow, EyeBelow + direction * (toPlate + 0.3f));

        Assert.Equal(1f, DrawOneView(marker, camera));

        marker.TargetClearance = 0.1f;
        Assert.Equal(0f, DrawOneView(marker, camera));
    }

    [Fact]
    public void TheKeptTargetOfACameraWithAParent_IsMovedIntoTheWorld()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        var parent = new Entity { Name = "Rig", RootComponent = new TransformComponent { LocalPosition = new Vector3(100f, 0f, 0f) } };
        Enter(parent);
        var cameraEntity = new Entity { Name = "Camera", RootComponent = new PerspectiveCameraComponent() };
        Enter(cameraEntity, parent);
        var camera = (PerspectiveCameraComponent)cameraEntity.RootComponent;
        var shift = new Vector3(100f, 0f, 0f);
        camera.SetPositionAndTarget(EyeBelow - shift, TargetAbove - shift);
        Assert.Equal(EyeBelow, camera.Position);

        Assert.True(CameraOccluderSystem.TryGetAimedPoint(camera, camera.Position, camera.ViewMatrix, out Vector3 point));
        Assert.True(Vector3.Distance(TargetAbove, point) < 1e-4f, point.ToString());
        Assert.Equal(0f, DrawOneView(marker, camera));
    }

    [Theory]
    [InlineData(90f)]
    [InlineData(180f)]
    [InlineData(6f)]
    public void AKeptTargetOffTheViewAxis_IsNoPoint(float degrees)
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);

        // A direct turn of the camera does not clear the kept target (ADR-0355): it is stale.
        camera.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(degrees)) * camera.LocalOrientation;
        Assert.NotNull(camera.KeptTarget);

        Assert.False(CameraOccluderSystem.TryGetAimedPoint(camera, camera.Position, camera.ViewMatrix, out _));
        Assert.Equal(1f, DrawOneView(marker, camera));
    }

    [Fact]
    public void AKeptTargetWithinTheTolerance_IsKept()
    {
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        camera.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.ToRadians(4f)) * camera.LocalOrientation;

        Assert.True(CameraOccluderSystem.TryGetAimedPoint(camera, camera.Position, camera.ViewMatrix, out _));
    }

    [Fact]
    public void ATargetComponent_ComesBeforeTheKeptTarget_AndIsUsedOffTheAxis()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, new Vector3(5f, 12f, 8f));
        Assert.Equal(1f, DrawOneView(marker, camera));

        // An entity above the plate, well off the view axis (more than 5 degrees), in front of the eye.
        var actor = new Entity { Name = "Actor", RootComponent = new TransformComponent { LocalPosition = TargetAbove - new Vector3(0f, 1f, 0f) } };
        Enter(actor);
        camera.Owner.AddComponent(new CameraOcclusionTargetComponent { TargetEntityName = "Actor", Offset = new Vector3(0f, 1f, 0f) });

        Assert.True(CameraOccluderSystem.TryGetAimedPoint(camera, camera.Position, camera.ViewMatrix, out Vector3 point));
        Assert.True(Vector3.Distance(TargetAbove, point) < 1e-4f, point.ToString());
        Assert.Equal(0f, DrawOneView(marker, camera));
    }

    [Fact]
    public void ATargetBehindTheEye_IsNoPoint()
    {
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        var actor = new Entity { Name = "Actor", RootComponent = new TransformComponent { LocalPosition = EyeBelow - new Vector3(0f, 0f, 10f) } };
        Enter(actor);
        camera.Owner.AddComponent(new CameraOcclusionTargetComponent { TargetEntityName = "Actor" });

        Assert.False(CameraOccluderSystem.TryGetAimedPoint(camera, camera.Position, camera.ViewMatrix, out _));
    }

    [Fact]
    public void ATargetBone_IsReadInThePoseOfItsMesh()
    {
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(new Vector3(0f, 0f, 10f), new Vector3(0f, 0f, -4f));
        SkinnedMeshComponent mesh = PlaySoundAtEntityCutsceneActionTests.AddSkinnedActor(World, "Actor", new Vector3(0f, 0f, -4f));
        Assert.True(mesh.PlayAnimation("Reach", false));
        mesh.Update(1f);
        camera.Owner.AddComponent(new CameraOcclusionTargetComponent { TargetEntityName = "Actor", Bone = "Hand" });

        Assert.True(CameraOccluderSystem.TryGetAimedPoint(camera, camera.Position, camera.ViewMatrix, out Vector3 point));
        Vector3 expected = Vector3.Transform(mesh.CurrentModelPose!.GetTransform(1).Translation, mesh.WorldMatrixWithScale);
        Assert.True(Vector3.Distance(expected, point) < 1e-4f, $"{expected} {point}");
        Assert.True(Vector3.Distance(new Vector3(4f, 0f, -4f), point) < 1e-3f, point.ToString());
    }

    [Theory]
    [InlineData("Nobody", "", "is not in the world")]
    [InlineData("Actor", "Tail", "has no SkinnedMeshComponent")]
    public void AMissingTarget_GivesOneWarningAndNoPoint(string entityName, string bone, string reason)
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        Enter(new Entity { Name = "Actor", RootComponent = new TransformComponent() });
        camera.Owner.AddComponent(new CameraOcclusionTargetComponent { TargetEntityName = entityName, Bone = bone });

        // The kept target would hide the beam: the target component comes first, and gives no point.
        for (int frame = 0; frame < 3; frame++)
        {
            Assert.Equal(1f, DrawOneView(marker, camera));
        }

        string warning = Assert.Single(_logger.Warnings, message => message.Contains(nameof(CameraOcclusionTargetComponent), StringComparison.Ordinal));
        Assert.Contains(reason, warning, StringComparison.Ordinal);
        Assert.Contains("ADR-0394", warning, StringComparison.Ordinal);
    }

    [Fact]
    public void ACutsceneShot_HidesTheScenery_BetweenTheEyeAndTheFocus()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        CutsceneDirector director = World.RuntimeSystems.CreateCutsceneDirector(30);
        var shot = new CameraShotCutsceneActionData
        {
            EntityName = "Camera",
            Eye = new CameraShotPointData { Position = EyeBelow },
            Focus = new CameraShotPointData { Position = TargetAbove },
            Wait = true,
        };
        shot.Eye.Transition.Curve = CameraShotCurve.Cut;
        shot.Focus.Transition.Curve = CameraShotCurve.Cut;
        director.Play(new CutsceneAsset { Name = "Shot", RootAction = shot });
        director.Step();
        Assert.Equal(TargetAbove, camera.KeptTarget);

        Assert.Equal(0f, DrawOneView(marker, camera));
    }

    [Fact]
    public void ACameraTrack_ClearsTheKeptTarget_AndOnlyTheVolumeCounts()
    {
        // A wall in front of the first key of the track: (10, 0, 0) looking down -Z.
        var wall = new Vector3[] { new(9f, -1f, -5f), new(11f, -1f, -5f), new(11f, 1f, -5f), new(9f, 1f, -5f) };
        CameraOccluderComponent marker = AddOccluder("Wall", wall);
        PerspectiveCameraComponent camera = AddCamera(track: CameraTrackTestRig.TrackName);
        camera.SetPositionAndTarget(new Vector3(10f, 0f, 0f), new Vector3(10f, 0f, -10f));
        Assert.Equal(0f, DrawOneView(marker, camera));

        CameraTrackTestRig.Track(camera.Owner).Play();

        Assert.Null(camera.KeptTarget);
        Assert.Equal(1f, DrawOneView(marker, camera));
    }

    [Fact]
    public void TwoCameras_OnlyTheOneWhoseSegmentCrossesHidesTheBeam()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent below = AddCamera("Below");
        below.SetPositionAndTarget(EyeBelow, TargetAbove);
        PerspectiveCameraComponent beside = AddCamera("Beside");
        beside.SetPositionAndTarget(new Vector3(5f, 7f, -3f), new Vector3(5f, 12f, 8f));

        System.BeginFrame(FrameSeconds);
        Assert.Equal(0f, View(marker, below));
        Assert.Equal(1f, View(marker, beside));
        Assert.Equal(0f, View(marker, below));
    }

    [Fact]
    public void TwoViewsOfOneCamera_ShareItsState_AndTheLargerVolume()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        // One unit under the plate, looking along it: the segment stays under the plate.
        camera.SetPositionAndTarget(new Vector3(0.5f, 8f, 2.5f), new Vector3(0.5f, 8f, 50f));
        Matrix deepNear = Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 1f, 1.5f, 1000f);

        // First frame: the view with the near plane at 0.1 is drawn first and does not touch the plate; the second one does.
        System.BeginFrame(FrameSeconds);
        Assert.Equal(1f, View(marker, camera));
        Assert.Equal(0f, View(marker, camera, deepNear));

        // From the next frame on, both views test the larger volume of the camera, so they agree.
        for (int frame = 0; frame < 3; frame++)
        {
            System.BeginFrame(FrameSeconds);
            Assert.Equal(0f, View(marker, camera));
            Assert.Equal(0f, View(marker, camera, deepNear));
        }

        // The deep view is gone: one frame later, the camera volume is its own again.
        System.BeginFrame(FrameSeconds);
        Assert.Equal(0f, View(marker, camera));
        System.BeginFrame(FrameSeconds);
        Assert.Equal(1f, View(marker, camera));
    }

    [Fact]
    public void TheShowDelay_CountsGameFramesOnce_WhateverTheNumberOfViews()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        marker.ShowDelaySeconds = 0.5f;
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        System.BeginFrame(0.2f);
        Assert.Equal(0f, View(marker, camera));

        camera.SetPositionAndTarget(EyeBelow, new Vector3(5f, 12f, 8f));
        float[] expected = [0f, 0f, 1f];
        for (int frame = 0; frame < expected.Length; frame++)
        {
            System.BeginFrame(0.2f);
            for (int view = 0; view < 3; view++)
            {
                Assert.Equal(expected[frame], View(marker, camera));
            }
        }
    }

    [Fact]
    public void WithoutShowDelay_TheBeamComesBackAtTheFirstFrameWithoutHit()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        Assert.Equal(0f, DrawOneView(marker, camera));

        camera.SetPositionAndTarget(EyeBelow, new Vector3(5f, 12f, 8f));
        Assert.Equal(1f, DrawOneView(marker, camera));
    }

    [Fact]
    public void ADitheredMarker_FadesOutLinearly_FrameByFrame_ToExactlyZero()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        marker.Response = CameraOccluderResponse.Dither;
        marker.FadeOutSeconds = 0.5f;
        PerspectiveCameraComponent camera = AddCamera();
        FirstPictureFree(marker, camera);

        // The segment alone crosses the plate: each frame counts its time.
        float[] expected = [0.8f, 0.6f, 0.4f, 0.2f, 0f, 0f];
        for (int frame = 0; frame < expected.Length; frame++)
        {
            float visibility = DrawOneView(marker, camera);
            Assert.Equal(expected[frame], visibility, 1e-5f);
            Assert.Equal(visibility, System.GetVisibility(marker, camera));
        }

        Assert.Equal(0f, System.GetVisibility(marker, camera));
        Assert.Equal(1, System.LastViewOccludersHidden);
        Assert.Equal(0, System.LastViewOccludersFaded);
    }

    [Fact]
    public void ADitheredMarker_FadesBackIn_FromItsCurrentValue_AndTurnsBackFromThere()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        marker.Response = CameraOccluderResponse.Dither;
        marker.FadeOutSeconds = 0.5f;
        marker.FadeInSeconds = 0.4f;
        PerspectiveCameraComponent camera = AddCamera();
        FirstPictureFree(marker, camera);
        Assert.Equal(0.8f, DrawOneView(marker, camera), 1e-5f);
        Assert.Equal(0.6f, DrawOneView(marker, camera), 1e-5f);
        Assert.Equal(1, System.LastViewOccludersFaded);
        Assert.Equal(0, System.LastViewOccludersHidden);

        // Out of the segment: up by 0.1 / 0.4 a frame, from 0.6.
        camera.SetPositionAndTarget(EyeBelow, new Vector3(5f, 12f, 8f));
        Assert.Equal(0.85f, DrawOneView(marker, camera), 1e-5f);

        // Back in the segment before the end of the fade: down again from 0.85.
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        Assert.Equal(0.65f, DrawOneView(marker, camera), 1e-5f);

        camera.SetPositionAndTarget(EyeBelow, new Vector3(5f, 12f, 8f));
        Assert.Equal(0.9f, DrawOneView(marker, camera), 1e-5f);
        Assert.Equal(1f, DrawOneView(marker, camera));
        Assert.Equal(0, System.LastViewOccludersFaded);
    }

    [Fact]
    public void TheCameraVolume_CutsAFadeShort()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        marker.Response = CameraOccluderResponse.Dither;
        marker.FadeOutSeconds = 0.5f;
        PerspectiveCameraComponent camera = AddCamera();
        FirstPictureFree(marker, camera);
        Assert.Equal(0.8f, DrawOneView(marker, camera), 1e-5f);

        // The eye 0.05 under the plate: the near plane touches it.
        camera.SetPositionAndTarget(new Vector3(0.5f, 8.95f, 2f), new Vector3(0.5f, 8.95f, 20f));
        Assert.Equal(0f, DrawOneView(marker, camera));
        Assert.True((LastHit(marker, camera) & CameraOcclusionHit.CameraVolume) != 0);
    }

    [Fact]
    public void AFadeTimeOfZero_IsImmediate()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        marker.Response = CameraOccluderResponse.Dither;
        marker.FadeOutSeconds = 0f;
        marker.FadeInSeconds = 0f;
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        Assert.Equal(0f, DrawOneView(marker, camera));

        camera.SetPositionAndTarget(EyeBelow, new Vector3(5f, 12f, 8f));
        Assert.Equal(1f, DrawOneView(marker, camera));
    }

    private static readonly Vector3 TargetBeside = new(5f, 12f, 8f);

    private CameraOccluderComponent AddDitheredBeam()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        marker.Response = CameraOccluderResponse.Dither;
        marker.FadeOutSeconds = 0.5f;
        marker.FadeInSeconds = 0.5f;
        return marker;
    }

    [Fact]
    public void ANewPair_TakesItsFinalVisibilityAtOnce_FirstPictureAndMarkerEnabledAgain()
    {
        CameraOccluderComponent marker = AddDitheredBeam();
        PerspectiveCameraComponent camera = AddCamera();

        // The first picture of the camera: no fade from 1.
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        Assert.Equal(0f, DrawOneView(marker, camera));

        // Enabled again in the middle of a fade in: the marker comes back whole.
        camera.SetPositionAndTarget(EyeBelow, TargetBeside);
        Assert.Equal(0.2f, DrawOneView(marker, camera), 1e-5f);
        marker.Owner.IsEnabled = false;
        marker.Owner.IsEnabled = true;
        Assert.Equal(1f, DrawOneView(marker, camera));

        // Enabled again in the middle of a fade out: hidden at once.
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        Assert.Equal(0.8f, DrawOneView(marker, camera), 1e-5f);
        marker.Owner.IsEnabled = false;
        marker.Owner.IsEnabled = true;
        Assert.Equal(0f, DrawOneView(marker, camera));
    }

    [Fact]
    public void ACut_TakesTheFinalVisibilityAtOnce_BothWays_AndContinuousMotionStillFades()
    {
        CameraOccluderComponent marker = AddDitheredBeam();
        marker.ShowDelaySeconds = 0.95f;
        PerspectiveCameraComponent camera = AddCamera();
        Assert.Null(camera.RenderInterpolationClock);
        FirstPictureFree(marker, camera);

        // Continuous motion into the way: a fade.
        Assert.Equal(0.8f, DrawOneView(marker, camera), 1e-5f);

        // A cut to a free view: whole at once, the hits of the earlier picture do not hold the beam for the show delay.
        camera.SetPositionAndTarget(EyeBelow, TargetBeside);
        camera.ResetInterpolation();
        Assert.Equal(1f, DrawOneView(marker, camera));

        // A cut to a blocked view: hidden at once, by the segment alone.
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        camera.ResetInterpolation();
        Assert.Equal(0f, DrawOneView(marker, camera));
        Assert.Equal(CameraOcclusionHit.Segment, LastHit(marker, camera));

        // Continuous motion out of the way: held for the show delay, then a fade in.
        camera.SetPositionAndTarget(EyeBelow, TargetBeside);
        for (int frame = 0; frame < 9; frame++)
        {
            Assert.Equal(0f, DrawOneView(marker, camera));
        }

        Assert.Equal(0.2f, DrawOneView(marker, camera), 1e-5f);
    }

    [Fact]
    public void ACutBetweenTwoViewsOfAFrame_SnapsTheViewsAfterIt()
    {
        CameraOccluderComponent marker = AddDitheredBeam();
        PerspectiveCameraComponent camera = AddCamera();
        FirstPictureFree(marker, camera);
        camera.SetPositionAndTarget(EyeBelow, TargetBeside);

        System.BeginFrame(FrameSeconds);
        Assert.Equal(1f, View(marker, camera));
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        camera.ResetInterpolation();
        Assert.Equal(0f, View(marker, camera));
        Assert.Equal(0f, View(marker, camera));
    }

    [Fact]
    public void TwoCameras_OnlyTheCutOneSnaps()
    {
        CameraOccluderComponent marker = AddDitheredBeam();
        PerspectiveCameraComponent first = AddCamera("First");
        PerspectiveCameraComponent second = AddCamera("Second");
        var secondEye = new Vector3(0.6f, 7f, -3f);
        var secondTarget = new Vector3(0.6f, 12f, 8f);
        first.SetPositionAndTarget(EyeBelow, TargetBeside);
        second.SetPositionAndTarget(secondEye, new Vector3(5.1f, 12f, 8f));
        System.BeginFrame(FrameSeconds);
        Assert.Equal(1f, View(marker, first));
        Assert.Equal(1f, View(marker, second));

        first.SetPositionAndTarget(EyeBelow, TargetAbove);
        second.SetPositionAndTarget(secondEye, secondTarget);
        foreach (float expected in new[] { 0.8f, 0.6f })
        {
            System.BeginFrame(FrameSeconds);
            Assert.Equal(expected, View(marker, first), 1e-5f);
            Assert.Equal(expected, View(marker, second), 1e-5f);
        }

        first.SetPositionAndTarget(EyeBelow, TargetBeside);
        first.ResetInterpolation();
        System.BeginFrame(FrameSeconds);
        Assert.Equal(1f, View(marker, first));
        Assert.Equal(0.4f, View(marker, second), 1e-5f);
    }

    [Fact]
    public void AViewSwitchedToAnotherCamera_TakesItsFinalVisibility_AndAReturnGoesOnFromTheTimeAway()
    {
        CameraOccluderComponent marker = AddDitheredBeam();
        PerspectiveCameraComponent first = AddCamera("First");
        PerspectiveCameraComponent second = AddCamera("Second");
        second.SetPositionAndTarget(new Vector3(0.6f, 7f, -3f), new Vector3(0.6f, 12f, 8f));
        FirstPictureFree(marker, first);
        Assert.Equal(0.8f, DrawOneView(marker, first), 1e-5f);

        // The view switches to the second camera, whose segment crosses the beam: its first picture, hidden at once.
        Assert.Equal(0f, DrawOneView(marker, second));

        // Back to the first camera, still in the way, after two frames away: its fade went on by the time away, 0.3 s of
        // 0.5, from 0.8.
        Assert.Equal(0f, DrawOneView(marker, second));
        Assert.Equal(0.2f, DrawOneView(marker, first), 1e-5f);

        // Out of the way, after an absence longer than the fade: the return is final.
        first.SetPositionAndTarget(EyeBelow, TargetBeside);
        for (int frame = 0; frame < 6; frame++)
        {
            DrawOneView(marker, second);
        }

        Assert.Equal(1f, DrawOneView(marker, first));
    }

    [Fact]
    public void ACutsceneShotCut_IsACutOfItsCamera_WithoutAClock()
    {
        CameraOccluderComponent marker = AddDitheredBeam();
        PerspectiveCameraComponent camera = AddCamera();
        FirstPictureFree(marker, camera);
        camera.SetPositionAndTarget(EyeBelow, TargetBeside);
        Assert.Equal(1f, DrawOneView(marker, camera));
        int cuts = camera.CutCount;

        CutsceneDirector director = World.RuntimeSystems.CreateCutsceneDirector(30);
        var shot = new CameraShotCutsceneActionData
        {
            EntityName = "Camera",
            Eye = new CameraShotPointData { Position = EyeBelow },
            Focus = new CameraShotPointData { Position = TargetAbove },
            Wait = true,
        };
        shot.Eye.Transition.Curve = CameraShotCurve.Cut;
        shot.Focus.Transition.Curve = CameraShotCurve.Cut;
        director.Play(new CutsceneAsset { Name = "Shot", RootAction = shot });
        director.Step();

        Assert.Null(camera.RenderInterpolationClock);
        Assert.Equal(cuts + 1, camera.CutCount);
        Assert.Equal(0f, DrawOneView(marker, camera));
    }

    [Fact]
    public void OnlyTheJumpPaths_CountACut()
    {
        PerspectiveCameraComponent camera = AddCamera();
        int cuts = camera.CutCount;

        // Moving the camera, and attaching it to a clock again, are no jumps.
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        var clock = new RenderInterpolationClock(0.25);
        camera.AttachRenderInterpolation(clock);
        camera.AttachRenderInterpolation(clock);
        Assert.Equal(cuts, camera.CutCount);

        camera.ResetInterpolation();
        Assert.Equal(cuts + 1, camera.CutCount);
        camera.DetachRenderInterpolation();
    }

    [Fact]
    public void AResetOfTheRoot_CutsTheCamerasUnderItsComponents_NotThoseOfChildEntities()
    {
        // S2 of the second verification: a camera that is a scene child of the root, or of a scene child of it, moves with the
        // root and is cut with it; the camera of a child entity is cut by a reset of its own root.
        var root = new TransformComponent();
        var rig = new Entity { Name = "Rig", RootComponent = root };
        var child = new PerspectiveCameraComponent();
        root.AddChildComponent(child);
        var arm = new TransformComponent();
        root.AddChildComponent(arm);
        var grandchild = new PerspectiveCameraComponent();
        arm.AddChildComponent(grandchild);
        var listed = new PerspectiveCameraComponent();
        rig.AddComponent(listed);
        var underListed = new PerspectiveCameraComponent();
        listed.AddChildComponent(underListed);
        var childEntity = new Entity { Name = "Drone", RootComponent = new PerspectiveCameraComponent() };
        rig.AddChild(childEntity);
        var other = (PerspectiveCameraComponent)childEntity.RootComponent;
        CameraComponent[] cut = [child, grandchild, listed, underListed];
        int[] before = cut.Select(camera => camera.CutCount).ToArray();
        int otherBefore = other.CutCount;

        root.ResetInterpolation();

        for (int index = 0; index < cut.Length; index++)
        {
            Assert.True(cut[index].CutCount > before[index], $"camera {index}");
        }

        Assert.Equal(otherBefore, other.CutCount);

        // A reset of a component that is not the root cuts only itself when it is a camera.
        before = cut.Select(camera => camera.CutCount).ToArray();
        arm.ResetInterpolation();
        Assert.Equal(before, cut.Select(camera => camera.CutCount).ToArray());
    }

    [Fact]
    public void ANewSkeleton_UnderASynchronousClock_IsNoCutOfTheRootCamera()
    {
        // S4 of the second verification (mutant n3): a skinned mesh that gets a new skeleton resets its root so that the
        // skeleton starts at a matching placement; it is no jump of the camera that is the root.
        var camera = new PerspectiveCameraComponent();
        var rig = new Entity { Name = "Rig", RootComponent = camera };
        var mesh = new SkinnedMeshComponent();
        camera.AddChildComponent(mesh);
        var clock = new RenderInterpolationClock(0.125d, captureSkinnedPosesSynchronously: true);
        camera.AttachRenderInterpolation(clock);
        clock.Commit();
        int cuts = camera.CutCount;

        mesh.SkinnedMesh = CasaEngine.Tests.Cutscenes.PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh();
        Assert.NotNull(CasaEngine.Tests.Animation.SkinnedMeshRenderPoseTests.GetRenderPose(mesh));
        mesh.SkinnedMesh = CasaEngine.Tests.Cutscenes.PlaySoundAtEntityCutsceneActionTests.CreateSkinnedMesh("Foot");
        Assert.Equal(cuts, camera.CutCount);

        camera.ResetInterpolation();
        Assert.Equal(cuts + 1, camera.CutCount);
        camera.DetachRenderInterpolation();
        Assert.Same(rig, camera.Owner);
    }

    [Fact]
    public void TheFade_AdvancesOncePerGameFrame_WhateverTheNumberOfViews()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        marker.Response = CameraOccluderResponse.Dither;
        marker.FadeOutSeconds = 0.5f;
        PerspectiveCameraComponent camera = AddCamera();
        FirstPictureFree(marker, camera);

        float[] expected = [0.8f, 0.6f, 0.4f];
        for (int frame = 0; frame < expected.Length; frame++)
        {
            System.BeginFrame(FrameSeconds);
            for (int view = 0; view < 3; view++)
            {
                Assert.Equal(expected[frame], View(marker, camera), 1e-5f);
            }
        }

        // A frame the camera is not drawn in counts at the next one: two frames of time, one step of 0.4.
        System.BeginFrame(FrameSeconds);
        System.BeginFrame(FrameSeconds);
        Assert.Equal(0f, View(marker, camera), 1e-5f);
    }

    [Theory]
    [InlineData(0.15f, 60)]
    [InlineData(0.3f, 60)]
    [InlineData(0.5f, 144)]
    public void StepVisibility_ReachesTheBoundsExactly_AfterTheFadeTime(float fadeSeconds, int framesPerSecond)
    {
        float seconds = 1f / framesPerSecond;
        int frames = (int)MathF.Round(fadeSeconds * framesPerSecond);
        float visibility = 1f;
        for (int frame = 0; frame < frames; frame++)
        {
            Assert.True(visibility > 0f, $"frame {frame}");
            visibility = CameraOccluderSystem.StepVisibility(visibility, true, false, CameraOccluderResponse.Dither, fadeSeconds, fadeSeconds, seconds);
        }

        Assert.Equal(0f, visibility);
        for (int frame = 0; frame < frames; frame++)
        {
            visibility = CameraOccluderSystem.StepVisibility(visibility, false, false, CameraOccluderResponse.Dither, fadeSeconds, fadeSeconds, seconds);
        }

        Assert.Equal(1f, visibility);
        Assert.Equal(0f, CameraOccluderSystem.StepVisibility(1f, true, false, CameraOccluderResponse.Hide, fadeSeconds, fadeSeconds, seconds));
        Assert.Equal(0f, CameraOccluderSystem.StepVisibility(1f, true, true, CameraOccluderResponse.Dither, fadeSeconds, fadeSeconds, seconds));
    }

    [Fact]
    public void GetVisibility_IsOne_ForACameraThatNeverTestedTheMarker()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        PerspectiveCameraComponent other = AddCamera("Other");
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        Assert.Equal(0f, DrawOneView(marker, camera));

        Assert.Equal(0f, System.GetVisibility(marker, camera));
        Assert.Equal(1f, System.GetVisibility(marker, other));
        Assert.Equal(1f, System.GetVisibility(null, camera));
    }

    [Fact]
    public void AnEditView_NeverHidesAnything()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);

        System.BeginFrame(FrameSeconds);
        Assert.Equal(1f, View(marker, camera, edit: true));
        Assert.Equal(0, System.LastViewOccludersTested);
    }

    [Fact]
    public void AFrameWithoutCamera_HidesNothing()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        System.BeginFrame(FrameSeconds);
        var frame = new RenderFrame(Matrix.CreateLookAt(EyeBelow, TargetAbove, Vector3.Up), Projection, EyeBelow, new Rectangle(0, 0, 64, 64));

        System.BeginView(in frame, false);
        Assert.Equal(1f, marker.CurrentViewVisibility);
        Assert.Equal(0, System.LastViewOccludersTested);
        System.EndView();
    }

    [Fact]
    public void AnEntityHiddenByTheGame_IsNotTested()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        marker.Owner.IsVisible = false;

        Assert.Equal(1f, DrawOneView(marker, camera));
        Assert.Equal(0, System.LastViewOccludersTested);
        Assert.False(marker.Owner.IsVisible);
    }

    [Fact]
    public void AnOccluderOfAHiddenRenderGroup_IsNotTested_UntilTheGroupIsShown()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        marker.Owner.AddComponent(new RenderGroupComponent { Group = "scenery" });
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);

        RenderGroupHideHandle hide = World.RuntimeSystems.RenderGroups.Hide("scenery");
        Assert.Equal(1f, DrawOneView(marker, camera));
        Assert.Equal(0, System.LastViewOccludersTested);

        World.RuntimeSystems.RenderGroups.Show(hide);
        Assert.Equal(0f, DrawOneView(marker, camera));
    }

    [Fact]
    public void TheBlockSwitches_TurnEachTestOff()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);

        marker.BlockSegment = false;
        Assert.Equal(1f, DrawOneView(marker, camera));

        marker.BlockSegment = true;
        marker.BlockCameraVolume = false;
        camera.SetPositionAndTarget(new Vector3(0.5f, 8.95f, 2.5f), new Vector3(0.5f, 8.95f, 50f));
        Assert.Equal(1f, DrawOneView(marker, camera));
        marker.BlockCameraVolume = true;
        Assert.Equal(0f, DrawOneView(marker, camera));
    }

    [Fact]
    public void TheCameraRadius_WidensTheVolume()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(new Vector3(0.5f, 8f, 2.5f), new Vector3(0.5f, 8f, 50f));
        Assert.Equal(1f, DrawOneView(marker, camera));

        marker.CameraRadius = 1f;
        Assert.Equal(0f, DrawOneView(marker, camera));
    }

    [Fact]
    public void AMarkedEntityWithMeshesOnlyInItsChildren_GetsOneNote()
    {
        var parent = new Entity { Name = "Scaffold", RootComponent = new TransformComponent() };
        var marker = new CameraOccluderComponent();
        parent.AddComponent(marker);
        Enter(parent);
        Enter(new Entity { Name = "Plank", RootComponent = new StaticModelSubMeshComponent { ModelMesh = Quad(Plate) } }, parent);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);

        for (int frame = 0; frame < 3; frame++)
        {
            Assert.Equal(1f, DrawOneView(marker, camera));
        }

        string note = Assert.Single(_logger.Infos, info => info.Contains("Scaffold", StringComparison.Ordinal));
        Assert.Contains("child entities", note, StringComparison.Ordinal);
    }

    [Fact]
    public void AFadingMeshWhoseShaderHasNoDither_GetsOneNote_NamingTheEntityAndTheMaterial()
    {
        CameraOccluderComponent marker = AddOccluder("Glasshouse", Plate);
        var material = new CasaEngine.Framework.Materials.Runtime.UnlitTextureMaterial { Name = "ProjectGlass" };

        for (int draw = 0; draw < 3; draw++)
        {
            marker.NoteMissingDither(material);
        }

        string note = Assert.Single(_logger.Infos, info => info.Contains("Glasshouse", StringComparison.Ordinal));
        Assert.Contains("'ProjectGlass'", note, StringComparison.Ordinal);
        Assert.Contains("hidden while it fades", note, StringComparison.Ordinal);
    }

    [Fact]
    public void AChildEntity_IsNotHiddenByTheMarkerOfItsParent()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        var child = new Entity { Name = "Lamp", RootComponent = new StaticModelSubMeshComponent { ModelMesh = Quad(Plate) } };
        Enter(child, marker.Owner);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);

        Assert.Equal(0f, DrawOneView(marker, camera));
        Assert.Null(child.CameraOccluder);
    }

    [Fact]
    public void TheWorldDraw_TestsTheView_AndGivesTheVisibilityBackAfterIt()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);

        System.BeginFrame(FrameSeconds);
        RenderFrame frame = Frame(camera);
        World.Draw(in frame);

        Assert.Equal(1, System.LastViewOccludersHidden);
        Assert.Equal(1f, marker.CurrentViewVisibility);
    }

    [Fact]
    public void ThePairOfAnUnseenCamera_GoesBackToThePool()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        DrawOneView(marker, camera);
        Assert.Single(marker.Pairs);

        for (int frame = 0; frame < 21; frame++)
        {
            System.BeginFrame(FrameSeconds);
        }

        Assert.Empty(marker.Pairs);
    }

    [Fact]
    public void TheTestOfAView_AllocatesNothing_InTheSteadyState()
    {
        // R5: the system is measured without World.Draw, whose own BoundingFrustum allocates before this chantier.
        CameraOccluderComponent hit = AddOccluder("Beam", Plate);
        CameraOccluderComponent miss = AddOccluder("Far", [new(50f, 9f, 0f), new(51f, 9f, 0f), new(51f, 9f, 5f), new(50f, 9f, 5f)]);
        PerspectiveCameraComponent byKept = AddCamera("ByKept");
        byKept.SetPositionAndTarget(EyeBelow, TargetAbove);
        PerspectiveCameraComponent byTarget = AddCamera("ByTarget");
        byTarget.SetPositionAndTarget(EyeBelow, TargetAbove);
        Enter(new Entity { Name = "Actor", RootComponent = new TransformComponent { LocalPosition = TargetAbove } });
        byTarget.Owner.AddComponent(new CameraOcclusionTargetComponent { TargetEntityName = "Actor" });
        RenderFrame keptFrame = Frame(byKept);
        RenderFrame targetFrame = Frame(byTarget);

        for (int warmUp = 0; warmUp < 3; warmUp++)
        {
            RunFrame(in keptFrame, in targetFrame);
        }

        long before = AllocationWindow.Start();
        for (int frame = 0; frame < 10; frame++)
        {
            RunFrame(in keptFrame, in targetFrame);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
        Assert.Equal(2, System.LastViewOccludersTested);
        Assert.Equal(1, System.LastViewOccludersHidden);
        Assert.NotNull(miss.Owner);
        Assert.Equal(1f, hit.CurrentViewVisibility);
    }

    [Fact]
    public void AFadeInProgress_AllocatesNothing()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        marker.Response = CameraOccluderResponse.Dither;
        marker.FadeOutSeconds = 100f;
        PerspectiveCameraComponent camera = AddCamera();
        FirstPictureFree(marker, camera);
        RenderFrame frame = Frame(camera);
        for (int warmUp = 0; warmUp < 3; warmUp++)
        {
            System.BeginFrame(FrameSeconds);
            System.BeginView(in frame, false);
            System.EndView();
        }

        long before = AllocationWindow.Start();
        for (int index = 0; index < 10; index++)
        {
            System.BeginFrame(FrameSeconds);
            System.BeginView(in frame, false);
            System.EndView();
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
        Assert.Equal(1, System.LastViewOccludersFaded);
        Assert.Equal(1f - 13 * FrameSeconds / 100f, System.GetVisibility(marker, camera), 1e-5f);
    }

    private void RunFrame(in RenderFrame first, in RenderFrame second)
    {
        System.BeginFrame(FrameSeconds);
        System.BeginView(in first, false);
        System.EndView();
        System.BeginView(in second, false);
        System.EndView();
    }

    private CameraOcclusionHit LastHit(CameraOccluderComponent marker, CameraComponent camera)
    {
        RenderFrame frame = Frame(camera);
        System.BeginView(in frame, false);
        CameraOcclusionHit hit = marker.CurrentViewHit;
        System.EndView();
        return hit;
    }

    [Fact]
    public void TheDebugDrawing_ShowsTheLastGameView_SegmentSphereAndTouchedBox()
    {
        CameraOccluderComponent marker = AddOccluder("Beam", Plate);
        PerspectiveCameraComponent camera = AddCamera();
        camera.SetPositionAndTarget(EyeBelow, TargetAbove);
        var lines = new Line3dRendererComponent(_rig.Harness.Game);

        // Nothing tested yet: nothing drawn.
        System.DebugDraw(lines);
        Assert.Equal(0, lines.PendingLineCount);

        // The segment, three circles of 24 lines, and the 12 edges of the box the segment crossed, in orange.
        DrawOneView(marker, camera);
        System.DebugDraw(lines);
        Assert.Equal(1 + 3 * 24 + 12, lines.PendingLineCount);
        Assert.Equal(1, CountLines(lines, Color.Yellow));
        Assert.Equal(72, CountLines(lines, Color.Cyan));
        Assert.Equal(12, CountLines(lines, Color.Orange));

        // An edit view tests nothing: the drawing still shows the last game view.
        System.BeginFrame(FrameSeconds);
        View(marker, camera, edit: true);
        ClearLines(lines);
        System.DebugDraw(lines);
        Assert.Equal(12, CountLines(lines, Color.Orange));

        // Aiming beside the plate: no box.
        camera.SetPositionAndTarget(EyeBelow, new Vector3(5f, 12f, 8f));
        DrawOneView(marker, camera);
        ClearLines(lines);
        System.DebugDraw(lines);
        Assert.Equal(1 + 3 * 24, lines.PendingLineCount);

        // The eye just under the plate: the camera volume touches it, in red.
        camera.LocalPosition = new Vector3(0.5f, 8.95f, 2.5f);
        DrawOneView(marker, camera);
        ClearLines(lines);
        System.DebugDraw(lines);
        Assert.Equal(12, CountLines(lines, Color.Red));
    }

    // The lines are dropped by the flush of a view; the test drops them without a graphics device.
    private static void ClearLines(Line3dRendererComponent lines)
        => typeof(Line3dRendererComponent).GetMethod("Clear", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(lines, null);

    private static int CountLines(Line3dRendererComponent lines, Color color)
    {
        var pending = (IList)typeof(Line3dRendererComponent)
            .GetField("_lines", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(lines)!;
        int count = 0;
        foreach (object line in pending)
        {
            if ((Color)line.GetType().GetProperty("Color")!.GetValue(line)! == color)
            {
                count++;
            }
        }

        return count;
    }
}
