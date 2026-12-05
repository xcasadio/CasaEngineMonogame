using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>
/// ADR-0286: the read-only preview of a glTF file reads it as the runtime does and draws it with the runtime component, in its bind
/// pose, with no material of its own; a file the runtime refuses gives no model.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class GltfModelPreviewTests
{
    [GpuFact]
    public void Load_GivesTheModelAGameLoadsThroughAModelThatNamesTheFile()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new GltfPreviewRuntimeScope(GpuDeviceHost.Instance.GraphicsDevice);

            RiggedModel preview = GltfModelPreview.Load(scope.GlbFullPath, scope.Content);
            using var skinnedMeshHandle = scope.Content.Acquire<SkinnedMesh>(GltfPreviewRuntimeScope.ModelId);
            skinnedMeshHandle.Asset.Initialize(scope.Content);
            RiggedModel runtime = skinnedMeshHandle.Asset.RiggedModel;

            try
            {
                Assert.NotNull(preview);
                Assert.NotNull(runtime);
                Assert.NotSame(runtime, preview);
                Assert.NotNull(preview.SkeletonDefinition);
                Assert.NotNull(runtime.SkeletonDefinition);
                Assert.Equal(runtime.SkeletonDefinition.Joints.Count, preview.SkeletonDefinition.Joints.Count);

                var previewMesh = Assert.Single(preview.Meshes);
                var runtimeMesh = Assert.Single(runtime.Meshes);

                // The colour of the vertices is read, and encoded as the engine's display colour (ADR-0157): not white, not gray.
                Assert.True(previewMesh.HasVertexColors);
                Assert.True(previewMesh.Vertices[0].Color.X > previewMesh.Vertices[0].Color.Y + 0.2f, $"vertex colour {previewMesh.Vertices[0].Color}");

                Assert.Equal(runtimeMesh.HasVertexColors, previewMesh.HasVertexColors);
                Assert.Equal(runtimeMesh.Vertices, previewMesh.Vertices);
                Assert.Equal(runtimeMesh.Indices, previewMesh.Indices);
                Assert.Equal(runtimeMesh.IsDoubleSided, previewMesh.IsDoubleSided);

                // The embedded image is the texture of the mesh, with the same pixels as the game's.
                Assert.NotNull(previewMesh.Texture);
                Assert.NotNull(runtimeMesh.Texture);
                Assert.Equal(Pixels(runtimeMesh.Texture), Pixels(previewMesh.Texture));
                Assert.Equal(new[] { GltfPreviewFixture.LeftTexel, GltfPreviewFixture.RightTexel }, Pixels(previewMesh.Texture));
            }
            finally
            {
                preview?.Dispose();
            }
        });
    }

    [GpuFact]
    public void CreateComponent_DrawsTheModelInItsBindPose_WithNoMaterialOfThePreview()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scope = new GltfPreviewRuntimeScope(GpuDeviceHost.Instance.GraphicsDevice);
            RiggedModel model = GltfModelPreview.Load(scope.GlbFullPath, scope.Content);
            try
            {
                SkinnedMeshComponent component = GltfModelPreview.CreateComponent(model);
                scope.Attach(component);
                component.Update(0.0f);

                Assert.Same(model, component.SkinnedMesh.RiggedModel);
                Assert.Equal(Guid.Empty, component.SkinnedMeshAssetId);
                Assert.Null(component.Material);
                Assert.Null(component.PbrMaterial);
                Assert.False(component.IsAnimationPlaying);

                BoundingBox bounds = component.GetBoundingBox();
                Assert.Equal(-1.0f, bounds.Min.X, 4);
                Assert.Equal(-1.0f, bounds.Min.Y, 4);
                Assert.Equal(1.0f, bounds.Max.X, 4);
                Assert.Equal(1.0f, bounds.Max.Y, 4);

                // The SkinnedMesh takes no handle: detaching the entity leaves the model to its owner, the preview.
                component.Detach();
                Assert.NotNull(model.Meshes[0].Texture);
                Assert.False(model.Meshes[0].Texture.IsDisposed);
            }
            finally
            {
                model?.Dispose();
            }
        });
    }

    [Fact]
    public void Load_GivesNoModel_ForAFileTheRuntimeLoaderRefuses()
    {
        string folder = GltfPreviewFixture.NewFolder();
        try
        {
            string path = Path.Combine(folder, "refused.gltf");
            File.WriteAllText(path, """
                {
                  "asset": { "version": "2.0" },
                  "extensionsUsed": [ "EXT_casa_unknown_test" ],
                  "extensionsRequired": [ "EXT_casa_unknown_test" ],
                  "scenes": [ { "nodes": [] } ],
                  "scene": 0
                }
                """);

            Assert.Null(GltfModelPreview.Load(path, new AssetContentManager()));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static Color[] Pixels(Texture2D texture)
    {
        var pixels = new Color[texture.Width * texture.Height];
        texture.GetData(pixels);
        return pixels;
    }
}
