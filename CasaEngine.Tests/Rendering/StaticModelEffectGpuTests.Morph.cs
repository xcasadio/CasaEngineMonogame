using System.Reflection;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Effects;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>The morph clip of a mesh element of an effect, drawn on a real device (ADR-0410).</summary>
public partial class StaticModelEffectGpuTests
{
    private static readonly Vector3 Lime = new(0f, 1f, 0f);

    // An element of the slider model in front of the camera: at X = 0 its quad covers the centre pixel, further along it does not.
    private static Entity PlaySlider(VisualEffectRenderClockTests.TrackedScene tracked, Scene scene, Guid modelId, string clip, double startSeconds,
        CameraFacingMode facing = CameraFacingMode.None)
    {
        Entity element = tracked.PlayOne(new VisualEffectMeshElement
        {
            ModelAssetId = modelId,
            Facing = facing,
            Anchor = new EffectAnchorData { Position = new Vector3(0f, 0f, -10f) },
            Morph = new VisualEffectMeshMorph { Clip = clip, StartSeconds = startSeconds },
        });
        foreach (StaticModelSubMeshComponent sub in SubMeshes(element))
        {
            typeof(StaticModelSubMeshComponent).GetField("_meshRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(sub, scene.Renderer);
        }

        return element;
    }

    private static IEnumerable<StaticModelSubMeshComponent> SubMeshes(Entity element) => element.RootComponent!.Children.OfType<StaticModelSubMeshComponent>();

    private static void DisposeBuffers(StaticModel model)
    {
        model.Meshes[0].VertexBuffer.Dispose();
        model.Meshes[0].IndexBuffer.Dispose();
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AMorphedMesh_IsDrawnWithItsShape_OncePerImage_AndTheModelKeepsItsOwn(bool vertexColors)
    {
        Run(scene =>
        {
            var tracked = new VisualEffectRenderClockTests.TrackedScene();
            StaticModel model = MorphModels.Create(scene.Device, vertexColors ? Color.Lime : null);
            Guid modelId = tracked.Fixture.Add(model, "slider");
            Vector3 drawn = vertexColors ? Lime : Vector3.One;

            // The base shape is on the centre pixel; the shape of the key at 1 s is ten units away.
            Entity here = PlaySlider(tracked, scene, modelId, MorphModels.Jump, 0.0);
            Entity away = PlaySlider(tracked, scene, modelId, MorphModels.Jump, 1.0);

            // Two views of one image.
            for (int view = 0; view < 2; view++)
            {
                AssertColor(drawn, scene.Submit(() => here.RootComponent!.Draw(0f), Black), $"base shape, view {view}");
                AssertColor(Vector3.Zero, scene.Submit(() => away.RootComponent!.Draw(0f), Black), $"shape at 1 s, view {view}");
            }

            StaticMorphMeshInstance instance = Assert.Single(((StaticModelComponent)away.RootComponent!).MorphInstances);
            Assert.Equal(1, instance.BlendCount);
            Assert.NotSame(model.Meshes[0].VertexBuffer, instance.Mesh.VertexBuffer);
            Assert.Same(model.Meshes[0].IndexBuffer, instance.Mesh.IndexBuffer);

            var positions = new VertexPositionNormalTexture[4];
            if (!vertexColors)
            {
                model.Meshes[0].VertexBuffer.GetData(positions);
                Assert.Equal(model.Meshes[0].GetVertices(), positions);
            }

            DisposeBuffers(model);
        });
    }

    // A caster the camera does not see is submitted by another path than the drawing (ADR-0429): it is the same mesh at the same place.
    [GpuFact]
    public void TheShadowCasterOfAnElement_HasTheShapeAndThePlacementOfItsDrawing()
    {
        Run(scene =>
        {
            var tracked = new VisualEffectRenderClockTests.TrackedScene();
            StaticModel model = MorphModels.Create(scene.Device);
            Entity element = PlaySlider(tracked, scene, tracked.Fixture.Add(model, "slider"), MorphModels.Jump, 1.0, CameraFacingMode.CameraPosition);
            StaticModelSubMeshComponent sub = Assert.Single(SubMeshes(element));
            var eye = new Vector3(20f, 5f, -10f);
            var frame = new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up),
                Matrix.CreatePerspectiveFieldOfView(1f, 1f, 0.1f, 100f), eye, new Rectangle(0, 0, 32, 32));
            RenderFrame? previous = tracked.Fixture.World.SetCurrentRenderFrame(frame);
            try
            {
                element.SubmitShadowCasters(false);

                var casters = (System.Collections.IList)scene.Renderer.GetType()
                    .GetField("_shadowCasters", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(scene.Renderer)!;
                object caster = Assert.Single(casters.Cast<object>());
                Matrix drawn = sub.GetDrawnWorld((StaticModelComponent)element.RootComponent!);
                Assert.NotEqual(sub.WorldMatrixWithScale, drawn);
                Assert.Equal(drawn, caster.GetType().GetProperty("World")!.GetValue(caster));
                Assert.Same(sub.MorphInstance!.Mesh, caster.GetType().GetProperty("Mesh")!.GetValue(caster));
                Assert.Equal(1, sub.MorphInstance.BlendCount);
            }
            finally
            {
                tracked.Fixture.World.SetCurrentRenderFrame(previous);
                scene.Renderer.ClearSubmissions();
            }

            DisposeBuffers(model);
        });
    }

    [GpuFact]
    public void TheBufferOfAMorphedMesh_IsFreedWithItsElement()
    {
        Run(scene =>
        {
            var tracked = new VisualEffectRenderClockTests.TrackedScene();
            StaticModel model = MorphModels.Create(scene.Device);
            Guid modelId = tracked.Fixture.Add(model, "slider");
            Entity element = PlaySlider(tracked, scene, modelId, MorphModels.Slide, 0.0);
            VertexBuffer buffer = Assert.Single(((StaticModelComponent)element.RootComponent!).MorphInstances).Mesh.VertexBuffer;
            Assert.False(buffer.IsDisposed);

            element.RootComponent!.Detach();

            Assert.True(buffer.IsDisposed);
            Assert.False(model.Meshes[0].IndexBuffer.IsDisposed);
            DisposeBuffers(model);
        });
    }

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SendingAShape_AllocatesNothing(bool vertexColors)
    {
        Run(scene =>
        {
            StaticModel model = MorphModels.Create(scene.Device, vertexColors ? Color.Lime : null);
            StaticMorphClip clip = model.MorphClips[0];
            using var instance = new StaticMorphMeshInstance(model.Meshes[0], clip, clip.Channels[0], default, loop: true);
            // The second send of the process allocates 88 bytes, once.
            for (int warmUp = 1; warmUp <= 3; warmUp++)
            {
                instance.Show(warmUp * 0.001);
            }

            long before = AllocationWindow.Start();
            for (int step = 1; step <= 200; step++)
            {
                instance.Show(step * 0.02);
            }

            Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
            Assert.True(instance.BlendCount > 190);
            DisposeBuffers(model);
        });
    }
}
