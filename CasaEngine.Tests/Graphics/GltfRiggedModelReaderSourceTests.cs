using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets.Animations;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.Graphics;

/// <summary>
/// What the glTF reader of the runtime keeps of the source file for the editor import (ADR-0298): source names, transforms,
/// tangents and indices, and, only when asked, the meshes no node uses and the materials no primitive uses.
/// </summary>
public class GltfRiggedModelReaderSourceTests
{
    private const string Body = """
        "nodes": [
          { "matrix": [ 0, 0, -2, 0, 0, 2, 0, 0, 2, 0, 0, 0, 1, 2, 3, 1 ], "children": [ 1 ] },
          { "name": "Child", "mesh": 1, "translation": [ 4, 5, 6 ] }
        ],
        "meshes": [
          { "name": "NoNode", "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 4, "material": 0 } ] },
          { "name": "Shown", "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1, "TEXCOORD_0": 2, "TANGENT": 3 }, "indices": 4, "material": 1 } ] }
        ],
        "materials": [
          { "name": "OnTheMeshWithoutNode" },
          { "name": "Used", "pbrMetallicRoughness": { "roughnessFactor": 0.5 } },
          { "name": "NeverUsed" },
          { "name": "NeverUsedAndRefused", "extras": { "blend_mode": "glow" } }
        ]
        """;

    // glTF forbids a node matrix without a TRS form, but the runtime read such a file through LocalMatrix before the static
    // import needed the TRS: it still does. The static import refuses it, as the former static reader did (it threw).
    private const string SkewedBody = """
        "nodes": [ { "name": "Sheared", "mesh": 0, "matrix": [ 1, 0, 0, 0, 0.5, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 ] } ],
        "meshes": [ { "name": "Quad", "primitives": [ { "attributes": { "POSITION": 0, "NORMAL": 1 }, "indices": 4 } ] } ]
        """;

    [Fact]
    public void LoadAsset_ReadsASkewedNodeMatrix_WithoutSourceTransform()
    {
        string directory = Path.Combine(Path.GetTempPath(), "casa-gltf-skewed-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string path = StaticModelImportOutputTests.WriteGltf(directory, "skewed", SkewedBody);
            foreach (bool importOptions in new[] { false, true })
            {
                var model = new GltfRiggedModelReader(null, null) { ReadUnplacedMeshes = importOptions, ReadUnusedMaterials = importOptions }.LoadAsset(path);

                Assert.NotNull(model);
                var node = model!.Meshes[0].NodeRefContainingAnimatedTransform;
                Assert.False(node.HasSourceTransform);
                Assert.Equal(0.5f, node.BindLocalTransformMg.M21);
            }

            Assert.Null(EditorAssetImportService.ReadStaticModelForImport(path, null));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void LoadAsset_ReadsOnlyWhatTheSceneUses_ByDefault()
    {
        WithProbe(path =>
        {
            var model = new GltfRiggedModelReader(null, null).LoadAsset(path);

            Assert.NotNull(model);
            var mesh = Assert.Single(model.Meshes);
            Assert.Equal("Shown", mesh.NameOfMesh);
            Assert.Empty(model.UnplacedMeshes);
            Assert.Empty(model.UnusedMaterials);
        });
    }

    [Fact]
    public void LoadAsset_ReadsTheUnplacedMeshesAndTheUnusedMaterials_WhenAsked()
    {
        WithProbe(path =>
        {
            var model = new GltfRiggedModelReader(null, null) { ReadUnplacedMeshes = true, ReadUnusedMaterials = true }.LoadAsset(path);

            Assert.NotNull(model);
            Assert.Single(model.Meshes);
            var unplaced = Assert.Single(model.UnplacedMeshes);
            Assert.Equal("NoNode", unplaced.NameOfMesh);
            Assert.Equal(0, unplaced.SourceMeshIndex);
            Assert.Equal(0, unplaced.ImportedMaterial.SourceIndex);

            // The material no primitive uses that the reader refuses is left out; the file stays readable, as without the option.
            var unused = Assert.Single(model.UnusedMaterials);
            Assert.Equal("NeverUsed", unused.Name);
            Assert.Equal(2, unused.SourceIndex);
        });
    }

    [Fact]
    public void LoadAsset_KeepsTheSourceNamesTransformsTangentsAndIndices()
    {
        WithProbe(path =>
        {
            var model = new GltfRiggedModelReader(null, null).LoadAsset(path);

            Assert.NotNull(model);
            var root = model.RootNodeOfTree;
            Assert.Equal(string.Empty, root.SourceName);
            Assert.StartsWith("node-", root.Name);
            Assert.Equal(new Vector3(1, 2, 3), root.SourceTranslation);
            Assert.Equal(new Vector3(2, 2, 2), root.SourceScale);

            var child = Assert.Single(root.Children);
            Assert.Equal("Child", child.SourceName);
            Assert.Equal(new Vector3(4, 5, 6), child.SourceTranslation);
            Assert.Equal(Quaternion.Identity, child.SourceRotation);
            Assert.Equal(Vector3.One, child.SourceScale);

            var mesh = Assert.Single(model.Meshes);
            Assert.Equal(1, mesh.SourceMeshIndex);
            Assert.Equal(0, mesh.SourcePrimitiveIndex);
            Assert.Equal(1, mesh.ImportedMaterial.SourceIndex);
            Assert.True(mesh.ImportedMaterial.HasMetallicRoughness);

            Assert.NotNull(mesh.SourceTangents);
            Assert.Equal(new[] { 1f, -1f, 1f, -1f }, mesh.SourceTangents.Select(tangent => tangent.W));
            Assert.Equal(new Vector4(2, 0, 0, 1), mesh.SourceTangents[2]);
        });
    }

    private static void WithProbe(Action<string> test)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineRiggedSource", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            test(StaticModelImportOutputTests.WriteGltf(directory, "probe", Body));
        }
        finally
        {
            try
            {
                Directory.Delete(directory, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
