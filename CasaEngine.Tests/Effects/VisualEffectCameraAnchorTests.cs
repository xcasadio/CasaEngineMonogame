using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>An element anchored in the frame of the camera: its place in each view, and in no place of the world (ADR-0412).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static VisualEffectMeshElement CameraMesh(Fixture fixture, EffectCameraUnit unit, float distance, Vector3 offset = default)
    {
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.ModelAssetId = fixture.Add(MorphModels.Create(), "quad");
        mesh.Anchor = new EffectAnchorData { Camera = new EffectCameraAnchorData { Distance = distance, Unit = unit }, Offset = offset };
        return mesh;
    }

    // Where a point of the model is in the image of a view: -1 to 1 on both axes.
    private static Vector2 InImage(Vector3 point, Matrix drawn, in RenderFrame frame)
    {
        Vector4 clip = Vector4.Transform(new Vector4(point, 1f), drawn * frame.ViewProjection);
        return new Vector2(clip.X / clip.W, clip.Y / clip.W);
    }

    private static RenderFrame WithProjection(in RenderFrame frame, Matrix projection)
        => new(frame.View, projection, frame.CameraPosition, frame.ViewportRect);

    [Fact]
    public void AMovingCamera_KeepsTheElementAtItsPlaceInTheImage()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, CameraMesh(fixture, EffectCameraUnit.Meters, 5f, new Vector3(1f, -0.5f, 0.25f)))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        foreach ((Vector3 eye, Vector3 target) in new[]
        {
            (new Vector3(0f, 0f, 10f), Vector3.Zero),
            (new Vector3(-7f, 12f, 3f), new Vector3(1f, 2f, 3f)),
            (new Vector3(5000f, 20f, -5000f), new Vector3(4000f, 0f, -4990f)),
        })
        {
            RenderFrame frame = ViewFrom(eye, target, Vector3.Up);
            Matrix inView = DrawnIn(fixture, element, frame) * frame.View;

            // To the right, down, and a quarter of a metre nearer than the anchor.
            AssertNear(new Vector3(1f, -0.5f, -4.75f), inView.Translation, 2e-3f);
            AssertNear(Vector3.UnitX, inView.Right);
            AssertNear(Vector3.UnitY, inView.Up);
            AssertNear(Vector3.UnitZ, inView.Backward);
        }

        Assert.Equal(new Vector3(1f, -0.5f, 0.25f), element.RootComponent!.LocalPosition);
    }

    [Theory]
    [InlineData(4f / 3f, 0.6f)]
    [InlineData(21f / 9f, 1.4f)]
    public void APanelOfOneByOne_CoversTheImage_WhateverItsFormatAndItsFieldOfView(float aspect, float fieldOfView)
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, CameraMesh(fixture, EffectCameraUnit.View, 3f))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        RenderFrame view = ViewFrom(new Vector3(3f, 6f, 20f), Vector3.Zero, Vector3.Up);

        foreach (Matrix projection in new[]
        {
            Matrix.CreatePerspectiveFieldOfView(fieldOfView, aspect, 0.1f, 100f),
            Matrix.CreateOrthographic(8f * aspect, 8f, 0.1f, 100f),
        })
        {
            RenderFrame frame = WithProjection(view, projection);
            Matrix drawn = DrawnIn(fixture, element, frame);

            Vector2 corner = InImage(new Vector3(0.5f, 0.5f, 0f), drawn, frame);
            Vector2 opposite = InImage(new Vector3(-0.5f, -0.5f, 0f), drawn, frame);
            Assert.Equal(1f, corner.X, 4);
            Assert.Equal(1f, corner.Y, 4);
            Assert.Equal(-1f, opposite.X, 4);
            Assert.Equal(-1f, opposite.Y, 4);
        }
    }

    [Fact]
    public void InHeightsOfView_AShapeKeepsItsProportionsAndItsShareOfTheHeight()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, CameraMesh(fixture, EffectCameraUnit.ViewHeight, 3f, new Vector3(0f, 0.25f, 0f)))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        RenderFrame frame = WithProjection(ViewFrom(new Vector3(3f, 6f, 20f), Vector3.Zero, Vector3.Up), Matrix.CreatePerspectiveFieldOfView(0.9f, 2f, 0.1f, 100f));
        Matrix drawn = DrawnIn(fixture, element, frame);

        // The anchor is a quarter of the height above the centre, and half of the height is half of that of the width in 2:1.
        Vector2 centre = InImage(Vector3.Zero, drawn, frame);
        Vector2 side = InImage(new Vector3(0.5f, 0f, 0f), drawn, frame);
        Vector2 top = InImage(new Vector3(0f, 0.25f, 0f), drawn, frame);
        Assert.Equal(0.5f, centre.Y, 4);
        Assert.Equal(0.5f, side.X, 4);
        Assert.Equal(1f, top.Y, 4);
    }

    [Fact]
    public void TheParametersOfTheOffset_ApplyInTheFrameOfTheCamera()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = CameraMesh(fixture, EffectCameraUnit.Meters, 5f, Vector3.UnitX);
        mesh.Anchor!.OffsetTurnParameter = "turn";
        VisualEffectAsset effect = Effect(10.0, mesh);
        effect.Parameters.Add(new VisualEffectParameter { Name = "turn", DefaultValue = 90f });
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(effect) > 0, director.LastEffectFailure);

        // About the top of the camera: from its right to away from the eye.
        AssertNear(-Vector3.UnitZ, Assert.Single(fixture.Elements()).RootComponent!.LocalPosition);
    }

    [Fact]
    public void EveryView_DrawsItOnce_FarFromItsPose_AndUntilTheEndOfTheEffect()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(3.0 / Rate, CameraMesh(fixture, EffectCameraUnit.Meters, 5f))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        var probe = new DrawProbe();
        element.RootComponent!.AddChildComponent(probe);
        RenderFrame near = ViewFrom(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up);
        RenderFrame far = ViewFrom(new Vector3(5000f, 0f, 5000f), new Vector3(6000f, 0f, 5000f), Vector3.Up);

        for (int step = 0; step < 3; step++)
        {
            int draws = probe.DrawCount;
            fixture.World.Draw(near);
            fixture.World.Draw(far);
            Assert.Equal(draws + 2, probe.DrawCount);
            fixture.World.Update(1f / Rate);
            director.Step();
        }

        // It has no place in the world.
        var found = new List<Entity>();
        fixture.World.QueryEntities(new BoundingBox(new Vector3(-100f), new Vector3(100f)), found);
        Assert.DoesNotContain(element, found);

        int last = probe.DrawCount;
        fixture.World.Update(1f / Rate);
        fixture.World.Draw(near);
        Assert.Equal(last, probe.DrawCount);
        Assert.Empty(fixture.Elements());
    }

    [Fact]
    public void AnElementOfTheWorld_IsDrawnOnlyWhereItIsSeen()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.ModelAssetId = fixture.Add(MorphModels.Create(), "quad");
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);
        var probe = new DrawProbe();
        Assert.Single(fixture.Elements()).RootComponent!.AddChildComponent(probe);

        fixture.World.Draw(ViewFrom(new Vector3(5000f, 0f, 5000f), new Vector3(6000f, 0f, 5000f), Vector3.Up));
        Assert.Equal(0, probe.DrawCount);
        fixture.World.Draw(ViewFrom(new Vector3(0f, 0f, 10f), Vector3.Zero, Vector3.Up));
        Assert.Equal(1, probe.DrawCount);
    }

    [Fact]
    public void AChangeOfOrigin_DoesNotMoveIt()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0,
            CameraMesh(fixture, EffectCameraUnit.Meters, 5f, Vector3.UnitX),
            FacingMesh(fixture, CameraFacingMode.None, Vector3.UnitX))) > 0, director.LastEffectFailure);
        List<Entity> elements = fixture.Elements();

        fixture.World.ShiftEntities(elements, new Vector3(100f, 0f, 0f));

        Assert.Equal(Vector3.UnitX, elements[0].RootComponent!.LocalPosition);
        Assert.Equal(new Vector3(101f, 0f, 0f), elements[1].RootComponent!.LocalPosition);
    }

    [Fact]
    public void ACameraAnchorOfTheAction_IsCheckedWhenTheEffectStarts()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = CameraMesh(fixture, EffectCameraUnit.Meters, 5f);
        EffectAnchorData anchor = mesh.Anchor!;
        mesh.Anchor = null;
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, mesh), anchor) > 0, director.LastEffectFailure);

        anchor.GroundHeight = 1f;
        Assert.Equal(0, director.PlayEffect(Effect(10.0, mesh), anchor));
        Assert.Contains("ground_height is not supported with a camera anchor", director.LastEffectFailure, StringComparison.Ordinal);

        mesh.Facing = CameraFacingMode.CameraPlane;
        anchor.GroundHeight = null;
        Assert.Equal(0, director.PlayEffect(Effect(10.0, mesh), anchor));
        Assert.Contains("facing is exclusive with a camera anchor", director.LastEffectFailure, StringComparison.Ordinal);
    }

    [Fact]
    public void DrawingItInAView_AllocatesNothing()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, CameraMesh(fixture, EffectCameraUnit.View, 5f))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        StaticModelSubMeshComponent subMesh = SubMesh(element);
        var model = (StaticModelComponent)element.RootComponent!;
        fixture.World.SetCurrentRenderFrame(ViewFrom(new Vector3(3f, 6f, 20f), Vector3.Zero, Vector3.Up));
        subMesh.GetDrawnWorld(model);

        long before = AllocationWindow.Start();
        for (int draw = 0; draw < 200; draw++)
        {
            subMesh.GetDrawnWorld(model);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    private sealed class DrawProbe : SceneComponent
    {
        public DrawProbe()
        {
        }

        private DrawProbe(DrawProbe other) : base(other)
        {
        }

        public int DrawCount { get; private set; }

        public override void Draw(float elapsedTime)
        {
            DrawCount++;
            base.Draw(elapsedTime);
        }

        public int CasterCount { get; private set; }

        internal override void SubmitShadowCasters()
        {
            CasterCount++;
            base.SubmitShadowCasters();
        }

        public override DrawProbe Clone() => new(this);
    }
}

/// <summary>A camera anchor on a render clock: the pose in the frame of the camera is between the two last steps (ADR-0412, ADR-0378).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class VisualEffectCameraAnchorRenderClockTests
{
    [Fact]
    public void ThePositionTrack_IsInterpolatedInTheFrameOfTheCamera()
    {
        const double stepSeconds = 1d / 15d;
        var scene = new VisualEffectRenderClockTests.TrackedScene(directorHasClock: true);
        VisualEffectMeshElement mesh = scene.Mesh(0, end: null, new EffectAnchorData { Camera = new EffectCameraAnchorData { Distance = 4f } });
        var track = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        track.AddVectorKey(0.0, Vector3.Zero);
        track.AddVectorKey(10 * stepSeconds, new Vector3(10f, 0f, 0f));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, track));
        SceneComponent root = scene.PlayOne(mesh).RootComponent!;
        scene.Frame();
        scene.Frame();
        scene.Clock.Advance(stepSeconds / 2d);
        var view = Matrix.CreateLookAt(new Vector3(9f, 5f, 2f), Vector3.Zero, Vector3.Up);
        var frame = new RenderFrame(view, Matrix.CreatePerspectiveFieldOfView(1f, 1.5f, 0.1f, 100f), new Vector3(9f, 5f, 2f), new Rectangle(0, 0, 300, 200));

        scene.Drawn(() =>
        {
            Vector3 inView = (((StaticModelComponent)root).EffectDraw.ViewPlacement!.Apply(root.WorldMatrixWithScale, Vector3.Zero, frame) * view).Translation;
            Assert.True(Vector3.Distance(new Vector3(1.5f, 0f, -4f), inView) < 1e-4f, inView.ToString());
        });
    }
}
