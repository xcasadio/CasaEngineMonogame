using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Effects;

/// <summary>The matrices each view draws a mesh element with when it faces the camera (ADR-0412).</summary>
public sealed partial class VisualEffectRuntimeTests
{
    private static RenderFrame ViewFrom(Vector3 eye, Vector3 target, Vector3 up)
        => new(Matrix.CreateLookAt(eye, target, up), Matrix.CreatePerspectiveFieldOfView(1f, 1.5f, 0.1f, 1000f), eye, new Rectangle(0, 0, 300, 200));

    private static VisualEffectMeshElement FacingMesh(Fixture fixture, CameraFacingMode facing, Vector3 position)
    {
        // A quad of two metres in the plane of X and Y.
        VisualEffectMeshElement mesh = Mesh(fixture, 0.0, null);
        mesh.ModelAssetId = fixture.Add(MorphModels.Create(), "quad");
        mesh.Facing = facing;
        mesh.Anchor = new EffectAnchorData { Position = position };
        return mesh;
    }

    private static StaticModelSubMeshComponent SubMesh(Entity element)
        => Assert.IsType<StaticModelSubMeshComponent>(Assert.Single(element.RootComponent!.Children));

    // The matrix the only sub-mesh of the element is drawn with in a view.
    private static Matrix DrawnIn(Fixture fixture, Entity element, in RenderFrame frame)
    {
        RenderFrame? previous = fixture.World.SetCurrentRenderFrame(frame);
        try
        {
            return SubMesh(element).GetDrawnWorld((StaticModelComponent)element.RootComponent!);
        }
        finally
        {
            fixture.World.SetCurrentRenderFrame(previous);
        }
    }

    private static void AssertNear(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
        => Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, was {actual}");

    [Fact]
    public void TwoViewsOfOneFrame_EachSeeTheFaceOfTheMesh()
    {
        var fixture = new Fixture();
        var origin = new Vector3(3f, 1f, -2f);
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, FacingMesh(fixture, CameraFacingMode.CameraPosition, origin))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        foreach (Vector3 eye in new[] { new Vector3(3f, 6f, 20f), new Vector3(-30f, 1f, -2f), new Vector3(3f, 1f, -40f) })
        {
            Matrix drawn = DrawnIn(fixture, element, ViewFrom(eye, Vector3.Zero, Vector3.Up));
            AssertNear(origin, drawn.Translation);
            AssertNear(Vector3.Normalize(eye - origin), Vector3.Normalize(drawn.Backward));
        }

        // The logic does not know the camera.
        Assert.Equal(Quaternion.Identity, element.RootComponent!.LocalOrientation);
    }

    [Fact]
    public void InTheCameraPlane_ARotationTrackTurnsTheMeshInThePlaneOfTheScreen()
    {
        var fixture = new Fixture();
        VisualEffectMeshElement mesh = FacingMesh(fixture, CameraFacingMode.CameraPlane, new Vector3(4f, 2f, 1f));
        mesh.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Rotation, PositionTrack((0.0, new Vector3(0f, 0f, 90f)))));
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, mesh)) > 0, director.LastEffectFailure);
        RenderFrame frame = ViewFrom(new Vector3(10f, 12f, 14f), Vector3.Zero, Vector3.Up);

        Matrix inView = DrawnIn(fixture, Assert.Single(fixture.Elements()), frame) * frame.View;

        AssertNear(Vector3.UnitY, Vector3.TransformNormal(Vector3.UnitX, inView));
        AssertNear(-Vector3.UnitX, Vector3.TransformNormal(Vector3.UnitY, inView));
        AssertNear(Vector3.UnitZ, Vector3.TransformNormal(Vector3.UnitZ, inView));
    }

    [Fact]
    public void WithAYaw_TheTopOfTheMeshStaysTheOneOfTheWorld()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, FacingMesh(fixture, CameraFacingMode.CameraYaw, Vector3.Zero))) > 0, director.LastEffectFailure);

        Matrix drawn = DrawnIn(fixture, Assert.Single(fixture.Elements()), ViewFrom(new Vector3(0f, 30f, -10f), Vector3.Zero, Vector3.Up));

        AssertNear(Vector3.Up, drawn.Up);
        AssertNear(-Vector3.UnitZ, drawn.Backward);
    }

    [Fact]
    public void WithTheEyeOnTheElement_ThePositionFacingIsThatOfThePlane()
    {
        var fixture = new Fixture();
        var origin = new Vector3(5f, 5f, 5f);
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0,
            FacingMesh(fixture, CameraFacingMode.CameraPosition, origin),
            FacingMesh(fixture, CameraFacingMode.CameraPlane, origin))) > 0, director.LastEffectFailure);
        List<Entity> elements = fixture.Elements();
        RenderFrame frame = ViewFrom(origin, Vector3.Zero, Vector3.Up);

        Assert.Equal(DrawnIn(fixture, elements[1], frame), DrawnIn(fixture, elements[0], frame));
    }

    [Fact]
    public void WithoutAFacing_TheMatrixIsTheOneOfTheEntity()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, FacingMesh(fixture, CameraFacingMode.None, new Vector3(1f, 2f, 3f)))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        Assert.Null(Draw(element).ViewPlacement);
        Assert.Equal(SubMesh(element).WorldMatrixWithScale, DrawnIn(fixture, element, ViewFrom(new Vector3(0f, 30f, -10f), Vector3.Zero, Vector3.Up)));
        BoundingBox bounds = element.GetBoundingBox();
        Assert.Equal(new Vector3(2f, 2f, 0f), bounds.Max - bounds.Min);
    }

    [Fact]
    public void TheBounds_HoldTheMeshInEveryOrientation()
    {
        var fixture = new Fixture();
        var origin = new Vector3(5f, 0f, 0f);
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, FacingMesh(fixture, CameraFacingMode.CameraPosition, origin))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());

        BoundingBox bounds = element.GetBoundingBox();

        var vertices = SubMesh(element).ModelMesh.GetVertices();
        foreach (Vector3 eye in new[] { new Vector3(3f, 6f, 20f), new Vector3(-30f, 1f, -2f), new Vector3(5f, 50f, 1f) })
        {
            Matrix drawn = DrawnIn(fixture, element, ViewFrom(eye, origin, Vector3.Up));
            Assert.All(vertices, vertex => Assert.NotEqual(ContainmentType.Disjoint, bounds.Contains(Vector3.Transform(vertex.Position, drawn))));
        }

        AssertNear(origin, (bounds.Min + bounds.Max) / 2f);
    }

    [Fact]
    public void AnAnchorOfTheAction_ThatGivesARotation_KeepsTheEffectFromStarting()
    {
        var fixture = new Fixture();
        Entity hero = fixture.EnterRoot("Hero", new StaticModelComponent());
        VisualEffectMeshElement mesh = FacingMesh(fixture, CameraFacingMode.CameraPlane, Vector3.Zero);
        mesh.Anchor = null;
        CutsceneDirector director = fixture.Director();

        Assert.Equal(0, director.PlayEffect(Effect(10.0, mesh), new EffectAnchorData { Target = hero.Name, InheritBoneRotation = true }));

        Assert.Contains("facing is exclusive with inherit_bone_rotation", director.LastEffectFailure, StringComparison.Ordinal);
    }

    [Fact]
    public void TheMatrixOfAView_AllocatesNothing()
    {
        var fixture = new Fixture();
        CutsceneDirector director = fixture.Director();
        Assert.True(director.PlayEffect(Effect(10.0, FacingMesh(fixture, CameraFacingMode.CameraYaw, Vector3.One))) > 0, director.LastEffectFailure);
        Entity element = Assert.Single(fixture.Elements());
        RenderFrame frame = ViewFrom(new Vector3(3f, 6f, 20f), Vector3.Zero, Vector3.Up);
        StaticModelSubMeshComponent subMesh = SubMesh(element);
        var model = (StaticModelComponent)element.RootComponent!;
        fixture.World.SetCurrentRenderFrame(frame);
        subMesh.GetDrawnWorld(model);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int draw = 0; draw < 200; draw++)
        {
            subMesh.GetDrawnWorld(model);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
