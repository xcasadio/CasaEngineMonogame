using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Import;
using CasaEngine.Framework.Assets.Loaders;
using System.Numerics;
using SharpGLTF.Schema2;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>
/// Validates the AssimpNetter -> glb -> SharpGLTF conversion pipeline used by the editor import
/// flow (non-glTF sources are normalised to a self-contained binary glTF before the SharpGLTF
/// readers build the engine assets).
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public class AssimpToGltfConverterTests
{
    [Fact]
    public void GetSupportedExportFormats_IncludesBinaryGltf2()
    {
        using var context = new Assimp.AssimpContext();
        Assert.Contains(
            context.GetSupportedExportFormats(),
            format => string.Equals(format.FormatId, "glb2", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void RequiresConversion_IsTrueForNonGltf_AndFalseForGltf()
    {
        Assert.True(AssimpToGltfConverter.RequiresConversion("model.obj"));
        Assert.True(AssimpToGltfConverter.RequiresConversion("model.fbx"));
        Assert.False(AssimpToGltfConverter.RequiresConversion("model.gltf"));
        Assert.False(AssimpToGltfConverter.RequiresConversion("model.glb"));
    }

    [Fact]
    public void Convert_ObjStaticMesh_ProducesReadableSelfContainedGlb()
    {
        string tempDirectory = Path.Combine(Path.GetTempPath(), "CasaEngineConvObj", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);
        try
        {
            string objPath = Path.Combine(tempDirectory, "tri.obj");
            File.WriteAllText(objPath, "o Tri\nv 0 0 0\nv 1 0 0\nv 0 1 0\nvn 0 0 1\nf 1//1 2//1 3//1\n");

            string glbPath = Path.Combine(tempDirectory, "tri.glb");
            AssimpToGltfConverter.Convert(objPath, glbPath);
            Assert.True(File.Exists(glbPath), "Converter did not produce a glb.");

            var model = new CasaEngine.Framework.Assets.Animations.GltfRiggedModelReader(null, null).LoadAsset(glbPath);
            Assert.NotNull(model);
            var mesh = Assert.Single(model.Meshes);
            Assert.Equal(3, mesh.Vertices.Length);
            Assert.Equal(3, mesh.Indices.Length);
        }
        finally
        {
            DeleteTemporaryDirectory(tempDirectory);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Convert_ObjWithExternalTexture_EmbedsTheTexture(bool absoluteTexturePath)
    {
        const string OnePixelPng = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";
        string tempDirectory = Path.Combine(Path.GetTempPath(), "CasaEngineConvObj", Guid.NewGuid().ToString("N"));
        string sourceDirectory = Path.Combine(tempDirectory, "source");
        Directory.CreateDirectory(sourceDirectory);
        try
        {
            string objPath = Path.Combine(sourceDirectory, "quad.obj");
            File.WriteAllText(objPath,
                "mtllib quad.mtl\no Quad\nv 0 0 0\nv 1 0 0\nv 1 1 0\nv 0 1 0\n"
                + "vt 0 0\nvt 1 0\nvt 1 1\nvt 0 1\nvn 0 0 1\nusemtl Mat\nf 1/1/1 2/2/1 3/3/1 4/4/1\n");
            byte[] png = Convert.FromBase64String(OnePixelPng);
            string texturePath;
            if (absoluteTexturePath)
            {
                // An absolute path outside the source directory, as DCC tools often write.
                string textureDirectory = Path.Combine(tempDirectory, "elsewhere");
                Directory.CreateDirectory(textureDirectory);
                texturePath = Path.Combine(textureDirectory, "tex.png");
                File.WriteAllBytes(texturePath, png);
            }
            else
            {
                // A sub-path that does not exist on disk: the texture sits next to the source file.
                texturePath = "textures/tex.png";
                File.WriteAllBytes(Path.Combine(sourceDirectory, "tex.png"), png);
            }

            File.WriteAllText(Path.Combine(sourceDirectory, "quad.mtl"), $"newmtl Mat\nKd 1 1 1\nKs 0.4 0.3 0.2\nd 0.25\nmap_Kd {texturePath}\n");

            // Written away from the source so the glb cannot find the texture next to it.
            string glbPath = Path.Combine(tempDirectory, "output", "quad.glb");
            AssimpToGltfConverter.Convert(objPath, glbPath);

            var model = ModelRoot.Load(glbPath);
            var image = Assert.Single(model.LogicalImages);
            Assert.True(image.Content.IsPng);
            Assert.Equal(png, image.Content.Content.ToArray());
            AssertMaterial(model, "Mat", AlphaMode.BLEND, 1f, 1f, 1f, 0.25f);
            Assert.NotNull(Assert.Single(model.LogicalMaterials, material => material.Name == "Mat").FindChannel("SpecularColor"));
        }
        finally
        {
            DeleteTemporaryDirectory(tempDirectory);
        }
    }

    [Fact]
    public void Convert_ObjWithMissingTexture_StillProducesAGlbWithAPlaceholder()
    {
        string tempDirectory = Path.Combine(Path.GetTempPath(), "CasaEngineConvObj", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDirectory);
        try
        {
            string objPath = Path.Combine(tempDirectory, "quad.obj");
            File.WriteAllText(objPath,
                "mtllib quad.mtl\no Quad\nv 0 0 0\nv 1 0 0\nv 1 1 0\nv 0 1 0\n"
                + "vt 0 0\nvt 1 0\nvt 1 1\nvt 0 1\nvn 0 0 1\nusemtl Mat\nf 1/1/1 2/2/1 3/3/1 4/4/1\n");
            File.WriteAllText(Path.Combine(tempDirectory, "quad.mtl"), "newmtl Mat\nKd 1 1 1\nmap_Kd nowhere.png\n");

            string glbPath = Path.Combine(tempDirectory, "output", "quad.glb");
            AssimpToGltfConverter.Convert(objPath, glbPath);

            var model = SharpGLTF.Schema2.ModelRoot.Load(glbPath);
            var image = Assert.Single(model.LogicalImages);
            Assert.True(image.Content.IsPng);
            Assert.Single(model.LogicalMeshes);
        }
        finally
        {
            DeleteTemporaryDirectory(tempDirectory);
        }
    }

    [Fact]
    public void Convert_ObjMaterials_PreservesOpacityAndBaseColor()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineConvObj", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string sourcePath = WriteMaterialProbe(directory, "0.4", "0.2", "0.6");
            using (var context = new Assimp.AssimpContext())
            {
                var scene = context.ImportFile(sourcePath, Assimp.PostProcessSteps.Triangulate);
                var glass = Assert.Single(scene.Materials, material => material.Name == "Glass");
                Assert.True(glass.HasOpacity);
                Assert.Equal(0.09f, glass.Opacity, 5);
            }

            string glbPath = Path.Combine(directory, "materials.glb");
            AssimpToGltfConverter.Convert(sourcePath, glbPath);
            var model = ModelRoot.Load(glbPath);

            AssertMaterial(model, "Glass", AlphaMode.BLEND, 0.2f, 0.4f, 0.6f, 0.09f);
            AssertMaterial(model, "Matte", AlphaMode.BLEND, 0.7f, 0.5f, 0.3f, 0.5f);
            AssertMaterial(model, "Opaque", AlphaMode.OPAQUE, 0.8f, 0.6f, 0.4f, 1f);
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    [Fact]
    public void Convert_ObjMaterials_ClampsInvalidRoughnessAndReportsEachMaterial()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineConvObj", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            string sourcePath = WriteMaterialProbe(directory, "-0.5", "0.2", "1.25");
            string glbPath = Path.Combine(directory, "materials.glb");
            AssimpToGltfConverter.Convert(sourcePath, glbPath);
            var model = ModelRoot.Load(glbPath);

            AssertRoughness(model, "Glass", 0f);
            AssertRoughness(model, "Matte", 0.2f);
            AssertRoughness(model, "Opaque", 1f);
            Assert.Contains(logger.Warnings, warning => warning.Contains(sourcePath) && warning.Contains("Glass") && warning.Contains("roughness", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(logger.Warnings, warning => warning.Contains(sourcePath) && warning.Contains("Opaque") && warning.Contains("roughness", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(logger.Warnings, warning => warning.Contains("Glass") && warning.Contains("-0.5"));
            Assert.Contains(logger.Warnings, warning => warning.Contains("Opaque") && warning.Contains("1.25"));
            Assert.DoesNotContain(logger.Warnings, warning => warning.Contains("Matte") && warning.Contains("roughness", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Logs.RemoveLogger(logger);
            DeleteTemporaryDirectory(directory);
        }
    }

    [Fact]
    public void Convert_GltfMaterials_PreservesExplicitAlphaModesWithoutApplyingAlphaTwice()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineConvGltf", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string sourcePath = GltfImportProbe.Write(directory);
            var source = ModelRoot.Load(sourcePath);
            var opaque = Assert.Single(source.LogicalMaterials, material => material.Name == "Opaque");
            var masked = Assert.Single(source.LogicalMaterials, material => material.Name == "Masked");
            var blended = Assert.Single(source.LogicalMaterials, material => material.Name == "Blended");
            var opaqueColor = Assert.NotNull(opaque.FindChannel("BaseColor"));
            var maskedColor = Assert.NotNull(masked.FindChannel("BaseColor"));
            var blendedColor = Assert.NotNull(blended.FindChannel("BaseColor"));
            opaqueColor.Color = new Vector4(0.5f, 0.5f, 0.5f, 0.3f);
            maskedColor.Color = new Vector4(0.2f, 0.3f, 0.4f, 0.4f);
            blendedColor.Color = new Vector4(0.5f, 0.6f, 0.7f, 0.7f);
            source.SaveGLTF(sourcePath);

            using (var context = new Assimp.AssimpContext())
            {
                var scene = context.ImportFile(sourcePath, Assimp.PostProcessSteps.Triangulate);
                var material = Assert.Single(scene.Materials, candidate => candidate.Name == "Masked");
                Assert.Equal(0.4f, material.Opacity, 5);
                var baseColorProperty = material.GetNonTextureProperty("$clr.base");
                Assert.NotNull(baseColorProperty);
                var baseColor = baseColorProperty.GetFloatArrayValue();
                Assert.Equal(4, baseColor.Length);
                Assert.Equal(0.4f, baseColor[3], 5);
                var alphaModeProperty = material.GetNonTextureProperty("$mat.gltf.alphaMode");
                Assert.NotNull(alphaModeProperty);
                Assert.Equal("MASK", alphaModeProperty.GetStringValue());
            }

            string glbPath = Path.Combine(directory, "materials.glb");
            AssimpToGltfConverter.Convert(sourcePath, glbPath);
            var converted = ModelRoot.Load(glbPath);
            AssertMaterial(converted, "Opaque", AlphaMode.OPAQUE, 0.5f, 0.5f, 0.5f, 0.3f);
            AssertMaterial(converted, "Masked", AlphaMode.MASK, 0.2f, 0.3f, 0.4f, 0.4f);
            AssertMaterial(converted, "Blended", AlphaMode.BLEND, 0.5f, 0.6f, 0.7f, 0.7f);
            var convertedOpaque = Assert.Single(converted.LogicalMaterials, material => material.Name == "Opaque");
            Assert.NotNull(Assert.NotNull(convertedOpaque.FindChannel("BaseColor")).Texture);
            Assert.Equal(0.35f, Assert.Single(converted.LogicalMaterials, material => material.Name == "Masked").AlphaCutoff, 5);
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    [Fact]
    public void Convert_AssimpBinaryMaterials_PreservesBaseColorWithDuplicateNames()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineConvAssbin", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var baseColor = new Assimp.MaterialProperty("$clr.base", new[] { 0.25f, 0.35f, 0.45f, 1f });
            string sourcePath = WriteAssimpMaterialProbe(directory, baseColor, duplicateNames: true);

            using (var context = new Assimp.AssimpContext())
            {
                var scene = context.ImportFile(sourcePath, Assimp.PostProcessSteps.Triangulate);
                Assert.Equal(2, scene.Materials.Count(material => material.Name == "Shared"));
            }

            string glbPath = Path.Combine(directory, "materials.glb");
            AssimpToGltfConverter.Convert(sourcePath, glbPath);
            var model = ModelRoot.Load(glbPath);
            var glassNode = Assert.Single(model.LogicalNodes, node => node.Name == "GlassObject");
            var matteNode = Assert.Single(model.LogicalNodes, node => node.Name == "MatteObject");
            var glassMaterial = Assert.Single(glassNode.Mesh.Primitives).Material;
            var matteMaterial = Assert.Single(matteNode.Mesh.Primitives).Material;
            AssertMaterial(glassMaterial, AlphaMode.BLEND, 0.25f, 0.35f, 0.45f, 0.09f);
            AssertMaterial(matteMaterial, AlphaMode.BLEND, 0.7f, 0.5f, 0.3f, 0.5f);
            Assert.NotNull(glassMaterial.FindChannel("SpecularColor"));
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("OPAQUE")]
    public void Convert_AssimpBinaryMaterials_RejectsAmbiguousAlphaAndPreservesExistingOutput(string alphaMode)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineConvAssbin", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var baseColor = new Assimp.MaterialProperty("$clr.base", new[] { 0.25f, 0.35f, 0.45f, 0.8f });
            string sourcePath = WriteAssimpMaterialProbe(directory, baseColor, duplicateNames: false, alphaMode: alphaMode);
            using (var context = new Assimp.AssimpContext())
            {
                var scene = context.ImportFile(sourcePath, Assimp.PostProcessSteps.Triangulate);
                var glass = Assert.Single(scene.Materials, material => material.Name == "Glass");
                Assert.Equal(0.8f, glass.GetNonTextureProperty("$clr.base").GetVector4Value().W, 5);
                Assert.Equal(0.09f, glass.Opacity, 5);
            }

            string glbPath = Path.Combine(directory, "materials.glb");
            byte[] previousOutput = [1, 2, 3];
            File.WriteAllBytes(glbPath, previousOutput);
            var error = Assert.Throws<InvalidDataException>(() => AssimpToGltfConverter.Convert(sourcePath, glbPath));
            Assert.Contains(sourcePath, error.Message);
            Assert.Contains("Glass", error.Message);
            Assert.Contains("alpha", error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("opacity", error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(previousOutput, File.ReadAllBytes(glbPath));
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    [Theory]
    [InlineData("red", 1.01f)]
    [InlineData("alpha", float.NaN)]
    [InlineData("opacity", -0.01f)]
    public void Convert_AssimpBinaryMaterials_RejectsInvalidColorAndOpacity(string property, float value)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineConvAssbin", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            float red = property == "red" ? value : 0.25f;
            float alpha = property == "alpha" ? value : 1f;
            float opacity = property == "opacity" ? value : 1f;
            var baseColor = new Assimp.MaterialProperty("$clr.base", new[] { red, 0.35f, 0.45f, alpha });
            string sourcePath = WriteAssimpMaterialProbe(directory, baseColor, duplicateNames: false, opacity: opacity);
            string glbPath = Path.Combine(directory, "materials.glb");

            var error = Assert.Throws<InvalidDataException>(() => AssimpToGltfConverter.Convert(sourcePath, glbPath));
            Assert.Contains(sourcePath, error.Message);
            Assert.Contains("Glass", error.Message);
            Assert.Contains(property, error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.False(File.Exists(glbPath));
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    [Theory]
    [InlineData("float3")]
    [InlineData("integer3")]
    [InlineData("double4")]
    [InlineData("string4")]
    [InlineData("diffuseString4")]
    public void Convert_AssimpBinaryMaterials_ReadsNumericColorProperties(string colorType)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineConvAssbin", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            Assimp.MaterialProperty baseColor;
            if (colorType == "integer3")
            {
                baseColor = new Assimp.MaterialProperty("$clr.base", new[] { 1, 0, 1 });
            }
            else if (colorType == "double4")
            {
                baseColor = new Assimp.MaterialProperty("$clr.base", new byte[4 * sizeof(double)])
                {
                    PropertyType = Assimp.PropertyType.Double
                };
                Assert.True(baseColor.SetDoubleArrayValue([0.25, 0.35, 0.45, 1.0]));
            }
            else if (colorType == "string4")
            {
                baseColor = new Assimp.MaterialProperty("$clr.base", "0.25 0.35 0.45 1");
            }
            else
            {
                baseColor = new Assimp.MaterialProperty("$clr.base", new[] { 0.25f, 0.35f, 0.45f });
            }

            string sourcePath = WriteAssimpMaterialProbe(
                directory, baseColor, duplicateNames: false, diffuseColorString: colorType == "diffuseString4");
            string glbPath = Path.Combine(directory, "materials.glb");
            AssimpToGltfConverter.Convert(sourcePath, glbPath);
            var model = ModelRoot.Load(glbPath);

            if (colorType == "integer3")
            {
                AssertMaterial(model, "Glass", AlphaMode.BLEND, 1f, 0f, 1f, 0.09f);
            }
            else
            {
                AssertMaterial(model, "Glass", AlphaMode.BLEND, 0.25f, 0.35f, 0.45f, 0.09f);
            }
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    [Theory]
    [InlineData(0f, null, AlphaMode.BLEND)]
    [InlineData(0.25f, "OPAQUE", AlphaMode.OPAQUE)]
    [InlineData(0.25f, "MASK", AlphaMode.MASK)]
    public void Convert_AssimpBinaryMaterials_UsesExplicitModeOrImplicitBlend(
        float alpha, string explicitMode, AlphaMode expectedMode)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineConvAssbin", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var baseColor = new Assimp.MaterialProperty("$clr.base", new[] { 0.25f, 0.35f, 0.45f, alpha });
            string sourcePath = WriteAssimpMaterialProbe(
                directory, baseColor, duplicateNames: false, opacity: 1f, alphaMode: explicitMode);
            string glbPath = Path.Combine(directory, "materials.glb");
            AssimpToGltfConverter.Convert(sourcePath, glbPath);
            AssertMaterial(ModelRoot.Load(glbPath), "Glass", expectedMode, 0.25f, 0.35f, 0.45f, alpha);
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    [Fact]
    public void Convert_AssimpBinaryMaterial_RejectsNonFiniteRoughnessWithContext()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineConvAssbin", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var baseColor = new Assimp.MaterialProperty("$clr.base", new[] { 0.25f, 0.35f, 0.45f, 1f });
            string sourcePath = WriteAssimpMaterialProbe(directory, baseColor, duplicateNames: false, roughness: float.NaN);
            string glbPath = Path.Combine(directory, "materials.glb");
            var error = Assert.Throws<InvalidDataException>(() => AssimpToGltfConverter.Convert(sourcePath, glbPath));
            Assert.Contains(sourcePath, error.Message);
            Assert.Contains("Glass", error.Message);
            Assert.Contains("roughness", error.Message, StringComparison.OrdinalIgnoreCase);
            Assert.False(File.Exists(glbPath));
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    [Fact]
    public void Convert_AssimpMaterialWithoutExportedPbrBlock_KeepsSpecularExtension()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineConvAssbin", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string objPath = WriteMaterialProbe(directory, "1", "0.2", "0.6");
            string sourcePath = Path.Combine(directory, "materials.assbin");
            using (var context = new Assimp.AssimpContext())
            {
                var scene = context.ImportFile(objPath, Assimp.PostProcessSteps.Triangulate);
                var glass = Assert.Single(scene.Materials, material => material.Name == "Glass");
                glass.ColorDiffuse = Vector4.One;
                glass.Opacity = 1f;
                Assert.True(glass.AddProperty(new Assimp.MaterialProperty("$clr.base", new[] { 0.25f, 0.35f, 0.45f, 1f })));
                Assert.True(glass.AddProperty(new Assimp.MaterialProperty("$mat.metallicFactor", 1f)));
                Assert.True(context.ExportFile(scene, sourcePath, "assbin"));
            }

            using (var context = new Assimp.AssimpContext())
            {
                var scene = context.ImportFile(sourcePath, Assimp.PostProcessSteps.Triangulate);
                var blob = context.ExportToBlob(scene, "glb2");
                int jsonLength = BitConverter.ToInt32(blob.Data, 12);
                using var json = System.Text.Json.JsonDocument.Parse(blob.Data.AsMemory(20, jsonLength));
                var exportedGlass = json.RootElement.GetProperty("materials").EnumerateArray()
                    .Single(material => material.GetProperty("name").GetString() == "Glass");
                Assert.False(exportedGlass.TryGetProperty("pbrMetallicRoughness", out _));
                Assert.True(exportedGlass.GetProperty("extensions").TryGetProperty("KHR_materials_specular", out _));
            }

            string glbPath = Path.Combine(directory, "materials.glb");
            AssimpToGltfConverter.Convert(sourcePath, glbPath);
            var model = ModelRoot.Load(glbPath);
            var material = Assert.Single(model.LogicalMaterials, candidate => candidate.Name == "Glass");
            AssertMaterial(material, AlphaMode.OPAQUE, 0.25f, 0.35f, 0.45f, 1f);
            var specular = Assert.NotNull(material.FindChannel("SpecularColor")).Color;
            Assert.Equal(0.4f, specular.X, 5);
            Assert.Equal(0.3f, specular.Y, 5);
            Assert.Equal(0.2f, specular.Z, 5);
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    [Fact]
    public void Convert_XMaterialWithDiffuseAlpha_PreservesTransparency()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineConvX", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string sourcePath = Path.Combine(directory, "alpha.x");
            File.WriteAllText(sourcePath, """
                xof 0303txt 0032
                Mesh Triangle {
                  3;
                  0.0;0.0;0.0;,
                  1.0;0.0;0.0;,
                  0.0;1.0;0.0;;
                  1;
                  3;0,1,2;;
                  MeshMaterialList {
                    1;
                    1;
                    0;;
                    Material Alpha {
                      0.2;0.4;0.6;0.4;;
                      10.0;
                      0.4;0.3;0.2;;
                      0.0;0.0;0.0;;
                    }
                  }
                }
                """);

            using (var context = new Assimp.AssimpContext())
            {
                var scene = context.ImportFile(sourcePath, Assimp.PostProcessSteps.Triangulate);
                var material = Assert.Single(scene.Materials, candidate => candidate.Name == "Alpha");
                Assert.False(material.HasOpacity);
                Assert.Equal(0.4f, material.ColorDiffuse.W, 5);
            }

            string glbPath = Path.Combine(directory, "alpha.glb");
            AssimpToGltfConverter.Convert(sourcePath, glbPath);
            var model = ModelRoot.Load(glbPath);
            AssertMaterial(model, "Alpha", AlphaMode.BLEND, 0.2f, 0.4f, 0.6f, 0.4f);
        }
        finally
        {
            DeleteTemporaryDirectory(directory);
        }
    }

    private static string WriteMaterialProbe(string directory, string glassRoughness, string matteRoughness, string opaqueRoughness)
    {
        string objPath = Path.Combine(directory, "materials.obj");
        File.WriteAllText(objPath,
            "mtllib materials.mtl\n"
            + "v 0 0 0\nv 1 0 0\nv 0 1 0\n"
            + "v 2 0 0\nv 3 0 0\nv 2 1 0\n"
            + "v 4 0 0\nv 5 0 0\nv 4 1 0\n"
            + "o GlassObject\nusemtl Glass\nf 1 2 3\n"
            + "o MatteObject\nusemtl Matte\nf 4 5 6\n"
            + "o OpaqueObject\nusemtl Opaque\nf 7 8 9\n");
        File.WriteAllText(Path.Combine(directory, "materials.mtl"),
            $"newmtl Glass\nKd 0.2 0.4 0.6\nKs 0.4 0.3 0.2\nd 0.09\nPr {glassRoughness}\n"
            + $"newmtl Matte\nKd 0.7 0.5 0.3\nKs 0 0 0\nd 0.5\nPr {matteRoughness}\n"
            + $"newmtl Opaque\nKd 0.8 0.6 0.4\nKs 0.2 0.2 0.2\nd 1\nPr {opaqueRoughness}\n");
        return objPath;
    }

    private static string WriteAssimpMaterialProbe(
        string directory,
        Assimp.MaterialProperty baseColor,
        bool duplicateNames,
        float? opacity = null,
        string alphaMode = null,
        float? roughness = null,
        bool diffuseColorString = false)
    {
        string objPath = WriteMaterialProbe(directory, "0.4", "0.2", "0.6");
        string sourcePath = Path.Combine(directory, "materials.assbin");
        using var context = new Assimp.AssimpContext();
        var scene = context.ImportFile(objPath, Assimp.PostProcessSteps.Triangulate);
        var glass = Assert.Single(scene.Materials, material => material.Name == "Glass");
        Assert.True(glass.AddProperty(baseColor));
        if (opacity.HasValue)
        {
            glass.Opacity = opacity.Value;
        }

        if (alphaMode != null)
        {
            Assert.True(glass.AddProperty(new Assimp.MaterialProperty("$mat.gltf.alphaMode", alphaMode)));
        }

        if (roughness.HasValue)
        {
            Assert.True(glass.GetNonTextureProperty("$mat.roughnessFactor").SetFloatValue(roughness.Value));
        }

        if (diffuseColorString)
        {
            var diffuseColor = glass.GetNonTextureProperty("$clr.diffuse");
            diffuseColor.PropertyType = Assimp.PropertyType.String;
            Assert.True(diffuseColor.SetStringValue("0.2 0.4 0.6 1"));
        }

        if (duplicateNames)
        {
            var matte = Assert.Single(scene.Materials, material => material.Name == "Matte");
            glass.GetNonTextureProperty("?mat.name").SetStringValue("Shared");
            matte.GetNonTextureProperty("?mat.name").SetStringValue("Shared");
        }

        Assert.True(context.ExportFile(scene, sourcePath, "assbin"));
        return sourcePath;
    }

    private static void AssertMaterial(ModelRoot model, string name, AlphaMode alphaMode, float red, float green, float blue, float alpha)
    {
        var material = Assert.Single(model.LogicalMaterials, candidate => candidate.Name == name);
        AssertMaterial(material, alphaMode, red, green, blue, alpha);
    }

    private static void AssertMaterial(Material material, AlphaMode alphaMode, float red, float green, float blue, float alpha)
    {
        var color = Assert.NotNull(material.FindChannel("BaseColor")).Color;
        Assert.Equal(alphaMode, material.Alpha);
        Assert.Equal(red, color.X, 5);
        Assert.Equal(green, color.Y, 5);
        Assert.Equal(blue, color.Z, 5);
        Assert.Equal(alpha, color.W, 5);
    }

    private static void AssertRoughness(ModelRoot model, string name, float roughness)
    {
        var material = Assert.Single(model.LogicalMaterials, candidate => candidate.Name == name);
        var channel = Assert.NotNull(material.FindChannel("MetallicRoughness"));
        Assert.Equal(roughness, channel.GetFactor("RoughnessFactor"), 5);
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    /// <summary>
    /// Best-effort cleanup: the native importer reads the source file through an inheritable
    /// handle, so a child process started meanwhile by another test (a <c>dotnet build</c>) can
    /// keep it undeletable for a while, and a cleanup failure must not fail a test whose
    /// assertions already passed. A few short retries cover the usual delay.
    /// </summary>
    private static void DeleteTemporaryDirectory(string directory)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }

                return;
            }
            catch (IOException) when (attempt < 4)
            {
                Thread.Sleep(50);
            }
            catch (UnauthorizedAccessException) when (attempt < 4)
            {
                Thread.Sleep(50);
            }
            catch (IOException)
            {
                return;
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }
        }
    }
}
