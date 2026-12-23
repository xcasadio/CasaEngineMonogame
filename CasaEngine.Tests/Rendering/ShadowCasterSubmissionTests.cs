using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Animation;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The caster-only path: what an entity the camera does not see submits, which is its meshes and nothing else, into lists
/// that no colour pass reads.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ShadowCasterSubmissionTests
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
}
