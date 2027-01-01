using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The caster-only path: what an entity the camera does not see submits, which is its meshes and nothing else, into lists
/// that no colour pass reads.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed partial class ShadowCasterSubmissionTests
{
    // Stands for every component that draws something else than a mesh: sprites, particles, video, interface.
    private sealed class ColourOnlyComponent : SceneComponent
    {
        public ColourOnlyComponent()
        {
        }

        private ColourOnlyComponent(ColourOnlyComponent other) : base(other)
        {
        }

        public int DrawCount { get; private set; }

        public override void Draw(float elapsedTime)
        {
            DrawCount++;
            base.Draw(elapsedTime);
        }

        public override ColourOnlyComponent Clone() => new(this);
    }

    private sealed class Harness
    {
        public Harness()
        {
            Video = new WorldVideoHarness(null);
            typeof(Game).GetField("_services", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(Video.Game, new GameServiceContainer());
            Static = new StaticMeshRendererComponent(Video.Game);
        }

        public WorldVideoHarness Video { get; }

        public StaticMeshRendererComponent Static { get; }

        public IList DrawnMeshes => (IList)typeof(StaticMeshRendererComponent)
            .GetField("_meshInfos", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Static)!;

        public Entity Add(SceneComponent root)
        {
            var entity = new Entity { RootComponent = root };
            Video.AddToWorld(entity);
            return entity;
        }
    }

    private static StaticModelMesh CreateMesh()
    {
        var mesh = new StaticModelMesh();
        SetBuffer(mesh, nameof(StaticModelMesh.VertexBuffer), typeof(VertexBuffer));
        SetBuffer(mesh, nameof(StaticModelMesh.IndexBuffer), typeof(IndexBuffer));
        return mesh;
    }

    // A buffer that no device backs: the submission only asks whether there is one.
    private static void SetBuffer(StaticModelMesh mesh, string property, Type type)
    {
        object buffer = RuntimeHelpers.GetUninitializedObject(type);
        GC.SuppressFinalize(buffer);
        typeof(StaticModelMesh).GetProperty(property)!.GetSetMethod(true)!.Invoke(mesh, [buffer]);
    }

    private static StaticModelSubMeshComponent CreateSubMesh() => new() { ModelMesh = CreateMesh() };

    [Fact]
    public void AnEntityWithAMeshASpriteAndParticles_SubmitsOnlyTheMesh_AsACaster()
    {
        var harness = new Harness();
        var root = CreateSubMesh();
        var colourOnly = new ColourOnlyComponent();
        root.AddChildComponent(new StaticSpriteComponent());
        root.AddChildComponent(new ParticleSystemComponent());
        root.AddChildComponent(colourOnly);
        var entity = harness.Add(root);

        entity.SubmitShadowCasters(false);

        Assert.Equal(1, harness.Static.PendingShadowCasterCount);
        Assert.Empty(harness.DrawnMeshes);
        Assert.Empty(harness.Video.Queue);
        Assert.Equal(0, colourOnly.DrawCount);
    }

    [Fact]
    public void AChildEntity_SubmitsItsCasters_WithItsParent()
    {
        var harness = new Harness();
        var entity = new Entity { RootComponent = CreateSubMesh() };
        entity.AddChild(new Entity { RootComponent = CreateSubMesh() });
        harness.Video.AddToWorld(entity);

        entity.SubmitShadowCasters(false);

        Assert.Equal(2, harness.Static.PendingShadowCasterCount);
    }

    [Fact]
    public void AMeshThatCastsNoShadow_SubmitsNothing()
    {
        var harness = new Harness();
        var root = CreateSubMesh();
        root.CastShadows = false;
        var entity = harness.Add(root);

        entity.SubmitShadowCasters(false);

        Assert.Equal(0, harness.Static.PendingShadowCasterCount);
    }

    [Fact]
    public void ADisabledEntity_SubmitsNothing_AndAHiddenOneOnlyWhenTheViewAsksForIt()
    {
        var harness = new Harness();
        var disabled = harness.Add(CreateSubMesh());
        disabled.IsEnabled = false;
        var hidden = harness.Add(CreateSubMesh());
        hidden.IsVisible = false;

        disabled.SubmitShadowCasters(true);
        hidden.SubmitShadowCasters(false);
        Assert.Equal(0, harness.Static.PendingShadowCasterCount);

        hidden.SubmitShadowCasters(true);
        Assert.Equal(1, harness.Static.PendingShadowCasterCount);
    }

    [Fact]
    public void AModelOfTheBackgroundLayer_SubmitsNoCaster()
    {
        var harness = new Harness();
        var model = new StaticModelComponent { RenderLayer = MeshRenderLayer.Background };
        var subMesh = CreateSubMesh();
        subMesh.IsGeneratedFromModel = true;
        model.AddChildComponent(subMesh);
        var entity = harness.Add(model);

        entity.SubmitShadowCasters(false);

        Assert.Equal(0, harness.Static.PendingShadowCasterCount);
    }

    // Draw of a sprite does not draw its children, so a mesh under one has no shadow in view, nor out of it.
    [Fact]
    public void AMeshUnderAComponentThatDoesNotDrawItsChildren_SubmitsNoCaster()
    {
        var harness = new Harness();
        var sprite = new StaticSpriteComponent();
        sprite.AddChildComponent(CreateSubMesh());
        var entity = harness.Add(sprite);

        entity.SubmitShadowCasters(false);

        Assert.Equal(0, harness.Static.PendingShadowCasterCount);
    }

    [Fact]
    public void ACaster_TakesNoSubmissionNumber()
    {
        var harness = new Harness();
        var mesh = CreateMesh();
        harness.Static.AddMesh(mesh, Matrix.Identity, Matrix.Identity);
        harness.Static.AddShadowCaster(mesh, Matrix.Identity, null, null, 0d, null);
        harness.Static.AddMesh(mesh, Matrix.Identity, Matrix.Identity);

        object first = harness.DrawnMeshes[0]!;
        object second = harness.DrawnMeshes[1]!;
        var order = first.GetType().GetField("SubmissionOrder")!;

        Assert.Equal((long)order.GetValue(first)! + 1, (long)order.GetValue(second)!);
    }

    [Fact]
    public void TheStaticCasters_AreEmptied_WhenTheFlushThrows()
    {
        var harness = new Harness();
        harness.Static.AddShadowCaster(CreateMesh(), Matrix.Identity, null, null, 0d, null);
        RenderFrame frame = default;

        // The renderer has no effect loaded: the flush throws, as a failing draw would.
        Assert.ThrowsAny<Exception>(() => harness.Static.Flush(in frame));

        Assert.Equal(0, harness.Static.PendingShadowCasterCount);
    }

    private static (SkinnedMeshRendererComponent Renderer, SkinnedMeshComponent Mesh) CreateSkinned()
    {
        var harness = new Harness();
        var renderer = new SkinnedMeshRendererComponent((Game)harness.Video.Game);
        var mesh = SkinnedMeshRenderPoseTests.CreateRotatingJointActor();
        RenderInterpolationDrawPathTests.SetSubmissionRenderer(mesh, renderer);
        return (renderer, mesh);
    }

    private static int DrawnSkinnedCount(SkinnedMeshRendererComponent renderer)
        => ((ICollection)typeof(SkinnedMeshRendererComponent)
            .GetField("_meshInfos", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(renderer)!).Count;

    [Fact]
    public void ASkinnedMesh_SubmitsACaster_UnlessItCastsNoShadowOrIsInTheBackground()
    {
        var (renderer, mesh) = CreateSkinned();

        mesh.CastShadows = false;
        mesh.SubmitShadowCasters();
        mesh.CastShadows = true;
        mesh.RenderLayer = MeshRenderLayer.Background;
        mesh.SubmitShadowCasters();
        Assert.Equal(0, renderer.PendingShadowCasterCount);

        mesh.RenderLayer = MeshRenderLayer.Default;
        mesh.SubmitShadowCasters();
        Assert.Equal(1, renderer.PendingShadowCasterCount);
        Assert.Equal(0, DrawnSkinnedCount(renderer));
    }

    [Fact]
    public void TheSkinnedCasters_AreEmptied_AfterTheViewAndOnClearSubmissions()
    {
        var (renderer, mesh) = CreateSkinned();
        RenderFrame frame = default;

        mesh.SubmitShadowCasters();
        renderer.Flush(in frame);
        Assert.Equal(0, renderer.PendingShadowCasterCount);

        mesh.SubmitShadowCasters();
        renderer.ClearSubmissions();
        Assert.Equal(0, renderer.PendingShadowCasterCount);
    }

    // With a static renderer flushed after it, the casters wait for that flush; the end of the view gives them back.
    [Fact]
    public void TheSkinnedCasters_WaitForTheStaticFlush_WhenItComesAfter()
    {
        var (renderer, mesh) = CreateSkinned();
        var queue = new ViewTransparentQueue { RetainSkinnedShadowCasters = true };
        RenderFrame frame = default;

        mesh.SubmitShadowCasters();
        renderer.FlushForView(in frame, null, queue);
        Assert.Equal(1, renderer.PendingShadowCasterCount);

        queue.Clear();
        Assert.Equal(0, renderer.PendingShadowCasterCount);
    }

    // ---- World.Draw ----

    private const float Near = 1f;
    private const float Far = 100f;

    // The camera is at the origin and looks down -Z; the sun comes from behind it, so what stands behind casts in front.
    private static RenderFrame CreateFrame(
        ShadowSettings shadows,
        LightingContext lighting,
        in ResolvedEnvironmentSettings environment = default)
        => new(
            Matrix.CreateLookAt(Vector3.Zero, -Vector3.UnitZ, Vector3.Up),
            Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver2, 1f, Near, Far),
            Vector3.Zero,
            new Rectangle(0, 0, 64, 64),
            in environment,
            lighting,
            shadows);

    private static ShadowSettings Shadows(ShadowProjection projection = ShadowProjection.Orthographic)
        => new() { Enabled = true, MaxDistance = 50f, Projection = projection, LightDistance = 80f, ViewWidth = 100f, ViewHeight = 100f };

    private static LightingContext Sun(bool castShadows = true)
    {
        var lighting = new LightingContext();
        lighting.AddDirectionalLight(new CasaEngine.Framework.Rendering.DirectionalLight(new Vector3(0f, -1f, -1f), Vector3.One, Vector3.One, 1f, castShadows));
        return lighting;
    }

    private static StaticModelSubMeshComponent AddBox(Harness harness, Vector3 position)
    {
        var root = CreateSubMesh();
        root.ModelMesh.SetData(BoxCorners(), new uint[] { 0, 1, 2 });
        root.LocalPosition = position;
        EditorWorldEditingService.AddEntity(harness.Video.World, new Entity { Name = "box", RootComponent = root });
        return root;
    }

    private static VertexPositionNormalTexture[] BoxCorners()
    {
        var corners = new VertexPositionNormalTexture[8];
        for (int i = 0; i < corners.Length; i++)
        {
            corners[i].Position = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
        }

        return corners;
    }

    private static readonly Vector3 Behind = new(0f, 5f, 20f);
    private static readonly Vector3 Ahead = new(0f, 0f, -20f);

    [Theory]
    [InlineData(ShadowProjection.Orthographic)]
    [InlineData(ShadowProjection.Perspective)]
    public void AMeshBehindTheCamera_IsACaster_AndNotADrawnMesh(ShadowProjection projection)
    {
        var harness = new Harness();
        AddBox(harness, Behind);
        var frame = CreateFrame(Shadows(projection), Sun());

        harness.Video.World.Draw(in frame);

        Assert.Equal(1, harness.Static.PendingShadowCasterCount);
        Assert.Empty(harness.DrawnMeshes);
    }

    // The parent stands far outside the volume of the light: only the box of its child makes the world ask it (ADR-0575).
    [Fact]
    public void AChildBehindTheCamera_OfAParentOutOfReach_IsACaster()
    {
        var harness = new Harness();
        // Behind the camera too, so that the box of the two never meets the view.
        var far = new Vector3(0f, 0f, 1000f);
        var root = CreateSubMesh();
        root.ModelMesh.SetData(BoxCorners(), new uint[] { 0, 1, 2 });
        root.LocalPosition = far;
        var childRoot = CreateSubMesh();
        childRoot.ModelMesh.SetData(BoxCorners(), new uint[] { 0, 1, 2 });
        childRoot.LocalPosition = Behind - far;
        var parent = new Entity { Name = "parent", RootComponent = root };
        parent.AddChild(new Entity { Name = "child", RootComponent = childRoot });
        EditorWorldEditingService.AddEntity(harness.Video.World, parent);
        var frame = CreateFrame(Shadows(), Sun());

        harness.Video.World.Draw(in frame);

        Assert.Equal(2, harness.Static.PendingShadowCasterCount);
        Assert.Empty(harness.DrawnMeshes);
    }

    [Fact]
    public void AVisibleMesh_IsNotAlsoACaster()
    {
        var harness = new Harness();
        AddBox(harness, Ahead);
        var frame = CreateFrame(Shadows(), Sun());

        harness.Video.World.Draw(in frame);

        Assert.Single(harness.DrawnMeshes);
        Assert.Equal(0, harness.Static.PendingShadowCasterCount);
    }

    [Fact]
    public void WithoutActiveShadows_TheWorldIsQueriedOnlyOnce()
    {
        var harness = new Harness();
        AddBox(harness, Behind);
        var disabled = Shadows();
        disabled.Enabled = false;

        foreach (RenderFrame frame in new[]
        {
            CreateFrame(disabled, Sun()),
            CreateFrame(null, Sun()),
            CreateFrame(Shadows(), Sun(castShadows: false)),
            CreateFrame(Shadows(), null),
        })
        {
            RenderFrame current = frame;
            harness.Video.World.Draw(in current);
        }

        Assert.Equal(0, harness.Video.World.ShadowCasterQueryCount);
        Assert.Equal(0, harness.Static.PendingShadowCasterCount);
    }

    [Fact]
    public void AHiddenMeshBehindTheCamera_IsACaster_OnlyWhenTheViewShowsHiddenEntities()
    {
        var harness = new Harness();
        AddBox(harness, Behind).Owner.IsVisible = false;
        var frame = CreateFrame(Shadows(), Sun());

        harness.Video.World.Draw(in frame);
        Assert.Equal(0, harness.Static.PendingShadowCasterCount);

        harness.Video.World.Draw(in frame, true);
        Assert.Equal(1, harness.Static.PendingShadowCasterCount);
    }

    [Fact]
    public void WithTheDepthWarp_TheLightVolumeIsWidenedLikeTheCameraOne()
    {
        var harness = new Harness();
        // Stored far above the box of the light map, at the horizontal position of a caster.
        AddBox(harness, new Vector3(0f, 500f, 20f));
        var warped = new ResolvedEnvironmentSettings { DepthWarpEnabled = true, DepthWarpStrength = 0.01f };

        var frame = CreateFrame(Shadows(), Sun());
        harness.Video.World.Draw(in frame);
        Assert.Equal(0, harness.Static.PendingShadowCasterCount);

        frame = CreateFrame(Shadows(), Sun(), in warped);
        harness.Video.World.Draw(in frame);
        Assert.Equal(1, harness.Static.PendingShadowCasterCount);
    }

    private static List<SkinnedMeshRendererComponent.SkinnedMeshInfo> SkinnedSubmissions(
        SkinnedMeshRendererComponent renderer,
        string list)
        => (List<SkinnedMeshRendererComponent.SkinnedMeshInfo>)typeof(SkinnedMeshRendererComponent)
            .GetField(list, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(renderer)!;

    // The caster carries the placement and the pose that the colour submission of the same image would carry: the drawn
    // ones on a render clock, between two steps, and not the logic ones.
    [Fact]
    public void ASkinnedMesh_HandsItsLightingLayersToTheRenderer()
    {
        var (renderer, mesh) = CreateSkinned();
        mesh.LightingLayers = LightingLayers.Layer3;

        mesh.Draw(0f);

        Assert.Equal(LightingLayers.Layer3, Assert.Single(SkinnedSubmissions(renderer, "_meshInfos")).Lighting.Layers);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ASkinnedCaster_HasThePlacementAndThePoseOfTheDrawnMesh(bool interpolated)
    {
        var (renderer, _) = CreateSkinned();
        SkinnedMeshComponent mesh = RenderInterpolationDrawPathTests.CreatePlacementSource();
        RenderInterpolationDrawPathTests.SetSubmissionRenderer(mesh, renderer);
        RenderInterpolationClock clock = null;
        if (interpolated)
        {
            clock = RenderInterpolationDrawPathTests.StartPlacementSource(mesh);
            clock.Advance(0.25d);
        }
        else
        {
            mesh.PlayAnimation(0, false);
        }

        mesh.LocalPosition = new Vector3(4f, 0f, 0f);
        mesh.SeekAnimation(1f);
        clock?.Commit();
        clock?.Advance(0.125d);
        clock?.OpenRenderScope();
        try
        {
            mesh.Draw(0f);
            var drawn = Assert.Single(SkinnedSubmissions(renderer, "_meshInfos"));
            Matrix[] drawnPalette = (Matrix[])drawn.PoseProvider.SkinningPalette.Clone();

            mesh.SubmitShadowCasters();
            var caster = Assert.Single(SkinnedSubmissions(renderer, "_shadowOnlyCasters"));

            Assert.Equal(drawn.World, caster.World);
            Assert.Same(drawn.PoseProvider, caster.PoseProvider);
            Assert.Equal(drawnPalette, caster.PoseProvider.SkinningPalette);
            Assert.Equal(interpolated ? 2f : 4f, caster.World.Translation.X, 4);

            if (interpolated)
            {
                Assert.Same(SkinnedMeshRenderPoseTests.GetRenderPose(mesh), caster.PoseProvider);
                Assert.NotEqual(PaletteAtTheLatestStep(), caster.PoseProvider.SkinningPalette);
            }
        }
        finally
        {
            clock?.CloseRenderScope();
        }
    }

    // The pose that the same actor has at the end of the animation, where the logic of the interpolated one stands.
    private static Matrix[] PaletteAtTheLatestStep()
    {
        var (renderer, _) = CreateSkinned();
        SkinnedMeshComponent mesh = RenderInterpolationDrawPathTests.CreatePlacementSource();
        RenderInterpolationDrawPathTests.SetSubmissionRenderer(mesh, renderer);
        mesh.PlayAnimation(0, false);
        mesh.SeekAnimation(1f);
        mesh.SubmitShadowCasters();
        return (Matrix[])Assert.Single(SkinnedSubmissions(renderer, "_shadowOnlyCasters")).PoseProvider.SkinningPalette.Clone();
    }

    private static (SkinnedMeshRendererComponent Renderer, SkinnedMeshComponent Mesh) AddSkinned(Harness harness, Vector3 position)
    {
        var renderer = new SkinnedMeshRendererComponent((Game)harness.Video.Game);
        SkinnedMeshComponent mesh = SkinnedMeshRenderPoseTests.CreateRotatingJointActor();
        mesh.LocalPosition = position;
        EditorWorldEditingService.AddEntity(harness.Video.World, mesh.Owner);
        RenderInterpolationDrawPathTests.SetSubmissionRenderer(mesh, renderer);
        return (renderer, mesh);
    }

    [Fact]
    public void AStaticAndASkinnedMeshBehindTheCamera_ReachTheShadowOnlyLists_FromWorldDraw()
    {
        var harness = new Harness();
        AddBox(harness, Behind);
        var (skinned, _) = AddSkinned(harness, Behind);
        var frame = CreateFrame(Shadows(), Sun());

        harness.Video.World.Draw(in frame);

        Assert.Equal(1, harness.Static.PendingShadowCasterCount);
        Assert.Equal(1, skinned.PendingShadowCasterCount);
        Assert.Empty(harness.DrawnMeshes);
        Assert.Empty(SkinnedSubmissions(skinned, "_meshInfos"));
    }

    // The shadow of a texture flipbook region is cut by the frame it shows: the caster reads it from the component, as the drawn
    // mesh does (ADR-0462).
    [Fact]
    public void ASkinnedMesh_GivesItsTextureRegions_InViewAndBehindTheCamera()
    {
        var harness = new Harness();
        var (aheadRenderer, ahead) = AddSkinned(harness, Ahead);
        var (behindRenderer, behind) = AddSkinned(harness, Behind);
        var frame = CreateFrame(Shadows(), Sun());

        harness.Video.World.Draw(in frame);
        Assert.Null(Assert.Single(SkinnedSubmissions(aheadRenderer, "_meshInfos")).TextureRegions);
        Assert.Null(Assert.Single(SkinnedSubmissions(behindRenderer, "_shadowOnlyCasters")).TextureRegions);
        aheadRenderer.ClearSubmissions();
        behindRenderer.ClearSubmissions();

        ahead.AddTextureFlipbook(Blink());
        behind.AddTextureFlipbook(Blink());
        harness.Video.World.Draw(in frame);
        Assert.Same(ahead, Assert.Single(SkinnedSubmissions(aheadRenderer, "_meshInfos")).TextureRegions);
        Assert.Same(behind, Assert.Single(SkinnedSubmissions(behindRenderer, "_shadowOnlyCasters")).TextureRegions);
    }

    private static SkinnedMeshTextureFlipbook Blink() => new("Face", new Rectangle(0, 0, 1, 1),
        [new TextureFlipbookFrame(new Point(0, 0), 0.1f), new TextureFlipbookFrame(new Point(2, 0), 0.1f)]);

    // The query of the camera already allocates its frustum at each draw, so the same scene without shadows is the reference.
    // The flush of the static renderer needs an effect: its step that builds the caster items is called alone here, and
    // ShadowCasterGpuTests measures the draws.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheCasterSearch_AllocatesNothingPerFrame_OnceTheListsHaveTheirSize(bool depthWarp)
    {
        var harness = new Harness();
        for (int i = 0; i < 16; i++)
        {
            AddBox(harness, Behind + new Vector3(i - 8, 0f, 0f));
        }

        var (skinned, skinnedMesh) = AddSkinned(harness, Behind);
        skinnedMesh.AddTextureFlipbook(Blink());
        Action buildCasterItems = typeof(StaticMeshRendererComponent)
            .GetMethod("BuildShadowCasterItems", BindingFlags.Instance | BindingFlags.NonPublic)!
            .CreateDelegate<Action>(harness.Static);
        var environment = new ResolvedEnvironmentSettings { DepthWarpEnabled = depthWarp, DepthWarpStrength = 0.01f };

        var disabled = Shadows();
        disabled.Enabled = false;
        LightingContext sun = Sun();
        RenderFrame without = CreateFrame(disabled, sun, in environment);
        RenderFrame with = CreateFrame(Shadows(), sun, in environment);

        Measure(harness, skinned, buildCasterItems, in without);
        Measure(harness, skinned, buildCasterItems, in with);
        long reference = Measure(harness, skinned, buildCasterItems, in without);
        long measured = Measure(harness, skinned, buildCasterItems, in with);

        Assert.Equal(reference, measured);
        harness.Video.World.Draw(in with);
        Assert.Equal(16, harness.Static.PendingShadowCasterCount);
        Assert.Equal(1, skinned.PendingShadowCasterCount);
    }

    private static long Measure(
        Harness harness,
        SkinnedMeshRendererComponent skinned,
        Action buildCasterItems,
        in RenderFrame frame)
    {
        World world = harness.Video.World;
        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            world.Draw(in frame);
            buildCasterItems();
            skinned.Flush(in frame);
            harness.Static.ClearSubmissions();
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }
}
