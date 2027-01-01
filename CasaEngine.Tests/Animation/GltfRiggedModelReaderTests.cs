using CasaEngine.Core.Logging;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Animation;

[Collection(ProjectEnvironmentCollection.Name)]
public class GltfRiggedModelReaderTests
{
    private sealed class CapturingLogger : ILogger
    {
        public List<string> Warnings { get; } = new();
        public List<string> Errors { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) => Errors.Add(msg);
    }

    // 1x1 transparent PNG, used only so material.FindChannel("BaseColor")?.Texture?.Sampler
    // resolves to a real texture/sampler pair; pixel content is irrelevant to these tests.
    private const string TinyPngDataUri =
        "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=";
    private const string TransparentRgbPngDataUri =
        "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP43+DAAAAGAQHAI93gwgAAAABJRU5ErkJggg==";
    private const string TinyWebpDataUri =
        "data:image/webp;base64,UklGRjwAAABXRUJQVlA4IDAAAADQAQCdASoBAAEAAUAmJaACdLoB+AADsAD+8ut//NgVzXPv9//S4P0uD9Lg/9KQAAA=";

    [Fact]
    public void IsFileSupported_AcceptsGltfAndGlbOnly()
    {
        var reader = new GltfRiggedModelReader();

        Assert.True(reader.IsFileSupported("rig.gltf"));
        Assert.True(reader.IsFileSupported("rig.GLB"));
        Assert.False(reader.IsFileSupported("rig.fbx"));
    }

    [Fact]
    public void LoadAsset_BoundsAMeshFarFromTheOriginWithoutTheOrigin()
    {
        string modelPath = CreateMinimalGltfProbe(CreateTriangleBuffer([10f, 10f, 10f, 12f, 10f, 11f, 10f, 12f, 12f]));

        try
        {
            var mesh = Assert.Single(new GltfRiggedModelReader().LoadAsset(modelPath).Meshes);

            Assert.Equal(new Vector3(10f), mesh.Min);
            Assert.Equal(new Vector3(12f), mesh.Max);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_BuildsRiggedModelAndRuntimeSkeletonFromUnskinnedGltf()
    {
        string modelPath = CreateMinimalGltfProbe();

        try
        {
            var reader = new GltfRiggedModelReader();
            var model = reader.LoadAsset(modelPath);

            Assert.NotNull(model);

            // Single top-level node ("MeshNode") becomes the model root directly; dummy bone only.
            Assert.Single(model.FlatListToAllNodes);
            Assert.Single(model.FlatListToBoneNodes);

            // The runtime skeleton is built from the flat node list by InitializeRuntimeAnimation().
            Assert.NotNull(model.SkeletonDefinition);
            Assert.Equal(model.FlatListToAllNodes.Count, model.SkeletonDefinition.Count);
            Assert.Empty(model.AnimationClips);

            // One primitive => one mesh; unskinned vertices bind fully to bone 0.
            var mesh = Assert.Single(model.Meshes);
            Assert.Equal(3, mesh.Vertices.Length);
            Assert.Equal(1f, mesh.Vertices[0].BlendWeights.X);

            // Triangle winding reversed (A,C,B) to match the legacy importer.
            Assert.Equal(new int[] { 0, 2, 1 }, mesh.Indices);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_GeneratesSmoothOutwardNormals_WhenNormalAttributeIsMissing()
    {
        // PSX-style exports often omit NORMAL entirely (matches the Aya-section18.glb case).
        string modelPath = CreateCubeGltfProbe(includeNormals: false);

        try
        {
            var reader = new GltfRiggedModelReader();
            var model = reader.LoadAsset(modelPath);

            var mesh = Assert.Single(model.Meshes);
            Assert.Equal(8, mesh.Vertices.Length);

            var centroid = Vector3.Zero; // the cube is centered on the origin.
            foreach (var vertex in mesh.Vertices)
            {
                float length = vertex.Normal.Length();
                Assert.InRange(length, 0.99f, 1.01f);

                float outwardDot = Vector3.Dot(vertex.Normal, vertex.Position - centroid);
                Assert.True(outwardDot > 0f, $"normal {vertex.Normal} should point away from the cube centroid at {vertex.Position}");
            }
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_PreservesExistingNormals_WhenNormalAttributeIsPresent()
    {
        // The authored normal (0,0,-1) deliberately disagrees with the geometric (0,0,1) normal
        // of this triangle, so a passing test proves the reader did not regenerate it.
        string modelPath = CreateTriangleWithExplicitNormalGltfProbe();

        try
        {
            var reader = new GltfRiggedModelReader();
            var model = reader.LoadAsset(modelPath);

            var mesh = Assert.Single(model.Meshes);
            Assert.All(mesh.Vertices, vertex => Assert.Equal(new Vector3(0f, 0f, -1f), vertex.Normal));
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_MapsMaterialFlags_DoubleSidedAlphaCutoffAndNearestFiltering()
    {
        string modelPath = CreateMaterialFlagsGltfProbe();

        try
        {
            var reader = new GltfRiggedModelReader();
            var model = reader.LoadAsset(modelPath);

            Assert.Equal(3, model.Meshes.Length);

            // Material 0: doubleSided + MASK cutoff 0.5 + NEAREST sampler (PSX-style material).
            var maskedDoubleSidedNearest = model.Meshes[0];
            Assert.True(maskedDoubleSidedNearest.IsDoubleSided);
            Assert.Equal(0.5f, maskedDoubleSidedNearest.AlphaCutoff);
            Assert.True(maskedDoubleSidedNearest.UseNearestFiltering);

            // Material 1: default OPAQUE, single-sided, no texture.
            var opaqueSingleSided = model.Meshes[1];
            Assert.False(opaqueSingleSided.IsDoubleSided);
            Assert.Equal(-1f, opaqueSingleSided.AlphaCutoff);
            Assert.False(opaqueSingleSided.UseNearestFiltering);

            // Material 2: OPAQUE with a LINEAR-filtered texture.
            var linearFiltered = model.Meshes[2];
            Assert.Equal(-1f, linearFiltered.AlphaCutoff);
            Assert.False(linearFiltered.UseNearestFiltering);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_RetainsPerMeshPbrFactorsAlphaModesAndDefaults()
    {
        string modelPath = CreatePbrMaterialGltfProbe();
        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);
            Assert.NotNull(model);
            Assert.Equal(5, model.Meshes.Length);

            var blend = model.Meshes[0].ImportedMaterial;
            Assert.Same(blend, model.Meshes[1].ImportedMaterial);
            Assert.Equal("PbrBlend", blend.Name);
            Assert.Equal(new Vector4(0.2f, 0.4f, 0.6f, 0.35f), blend.BaseColorFactor);
            Assert.Equal(0.75f, blend.MetallicFactor, 5);
            Assert.Equal(0.3f, blend.RoughnessFactor, 5);
            Assert.Equal(0.4f, blend.NormalScale, 5);
            Assert.Equal(0.65f, blend.OcclusionStrength, 5);
            Assert.Equal(new Vector3(0.125f, 0.5f, 0.75f), blend.EmissiveFactor);
            Assert.Equal(0.35f, blend.ClearCoatFactor, 5);
            Assert.Equal(0.2f, blend.ClearCoatRoughnessFactor, 5);
            Assert.Equal(RiggedMaterialAlphaMode.Blend, blend.AlphaMode);
            Assert.True(blend.DoubleSided);
            Assert.True(blend.HasSpecularExtension);
            Assert.Equal(0.6f, blend.SpecularFactor, 5);
            Assert.Equal(new Vector3(1.5f, 0.4f, 2.25f), blend.SpecularColorFactor);

            var defaults = model.Meshes[2].ImportedMaterial;
            Assert.Equal(RiggedMaterialAlphaMode.Opaque, defaults.AlphaMode);
            Assert.Equal(0.5f, defaults.AlphaCutoff);
            Assert.Equal(Vector4.One, defaults.BaseColorFactor);
            Assert.Equal(1.0f, defaults.MetallicFactor);
            Assert.Equal(1.0f, defaults.RoughnessFactor);
            Assert.Equal(1.0f, defaults.NormalScale);
            Assert.Equal(1.0f, defaults.OcclusionStrength);
            Assert.Equal(Vector3.Zero, defaults.EmissiveFactor);
            Assert.False(defaults.HasSpecularExtension);
            Assert.Equal(1.0f, defaults.SpecularFactor);
            Assert.Equal(Vector3.One, defaults.SpecularColorFactor);
            Assert.Null(defaults.BaseColorTexture);
            Assert.Null(model.Meshes[2].Texture);

            var masked = model.Meshes[3].ImportedMaterial;
            Assert.Equal(RiggedMaterialAlphaMode.Mask, masked.AlphaMode);
            Assert.Equal(0.25f, masked.AlphaCutoff);
            Assert.Equal(0.25f, model.Meshes[3].AlphaCutoff);
            Assert.True(masked.HasSpecularExtension);
            Assert.Equal(1.0f, masked.SpecularFactor);
            Assert.Equal(Vector3.One, masked.SpecularColorFactor);

            var noMaterial = model.Meshes[4].ImportedMaterial;
            Assert.Equal(RiggedMaterialAlphaMode.Opaque, noMaterial.AlphaMode);
            Assert.Equal(Vector4.One, noMaterial.BaseColorFactor);
            Assert.Equal(1.0f, noMaterial.MetallicFactor);
            Assert.Equal(1.0f, noMaterial.RoughnessFactor);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Theory]
    [InlineData("\"extras\": { \"blend_mode\": \"additive\" },", RiggedMaterialBlendMode.Additive)]
    [InlineData("\"extras\": { \"blend_mode\": \"subtractive\" },", RiggedMaterialBlendMode.Subtractive)]
    [InlineData("\"extras\": { \"blend_mode\": \"alpha\" },", RiggedMaterialBlendMode.Alpha)]
    [InlineData("\"extras\": { \"other\": 1 },", RiggedMaterialBlendMode.Alpha)]
    [InlineData("", RiggedMaterialBlendMode.Alpha)]
    public void LoadAsset_ReadsTheBlendModeOfABlendMaterial(string extras, RiggedMaterialBlendMode expected)
    {
        string modelPath = CreateBlendModeGltfProbe("BLEND", extras);
        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);
            Assert.NotNull(model);
            var material = model.Meshes[0].ImportedMaterial;
            Assert.Equal(RiggedMaterialAlphaMode.Blend, material.AlphaMode);
            Assert.Equal(expected, material.BlendMode);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_DefaultsTheBlendModeToAlpha()
    {
        string modelPath = CreatePbrMaterialGltfProbe();
        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);
            for (int i = 0; i < model.Meshes.Length; i++)
            {
                Assert.Equal(RiggedMaterialBlendMode.Alpha, model.Meshes[i].ImportedMaterial.BlendMode);
            }
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Theory]
    [InlineData("BLEND", "\"extras\": { \"blend_mode\": \"multiply\" },", "multiply")]
    [InlineData("BLEND", "\"extras\": { \"blend_mode\": 2 },", "blend_mode")]
    [InlineData("OPAQUE", "\"extras\": { \"blend_mode\": \"subtractive\" },", "BLEND")]
    [InlineData("MASK", "\"extras\": { \"blend_mode\": \"additive\" },", "BLEND")]
    [InlineData("OPAQUE", "\"extras\": { \"blend_mode\": \"alpha\" },", "BLEND")]
    public void LoadAsset_RejectsAnInvalidBlendMode(string alphaMode, string extras, string expectedText)
    {
        string modelPath = CreateBlendModeGltfProbe(alphaMode, extras);
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            Assert.Null(new GltfRiggedModelReader().LoadAsset(modelPath));
            string error = Assert.Single(logger.Errors);
            Assert.Contains(modelPath, error);
            Assert.Contains("BlendProbe", error);
            Assert.Contains(expectedText, error);
        }
        finally
        {
            Logs.RemoveLogger(logger);
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_RetainsTextureCoordinatesSamplersAndSpecularChannelsWithoutADevice()
    {
        string modelPath = CreatePbrMaterialGltfProbe();
        try
        {
            var material = new GltfRiggedModelReader().LoadAsset(modelPath).Meshes[0].ImportedMaterial;
            var baseColor = material.BaseColorTexture;
            Assert.NotNull(baseColor);
            Assert.Null(baseColor.Texture);
            Assert.Equal(0, baseColor.ImageIndex);
            Assert.Equal(1, baseColor.TextureCoordinate);
            Assert.Equal(TextureAddressMode.Clamp, baseColor.AddressU);
            Assert.Equal(TextureAddressMode.Mirror, baseColor.AddressV);
            Assert.Equal(RiggedTextureMinFilter.LinearMipmapLinear, baseColor.MinFilter);
            Assert.Equal(RiggedTextureMagFilter.Nearest, baseColor.MagFilter);

            var metallicRoughness = material.MetallicRoughnessTexture;
            Assert.Equal(0, metallicRoughness.ImageIndex);
            Assert.Equal(0, metallicRoughness.TextureCoordinate);
            Assert.Equal(TextureAddressMode.Wrap, metallicRoughness.AddressU);
            Assert.Equal(TextureAddressMode.Wrap, metallicRoughness.AddressV);
            Assert.Equal(RiggedTextureMinFilter.Nearest, metallicRoughness.MinFilter);
            Assert.Equal(RiggedTextureMagFilter.Linear, metallicRoughness.MagFilter);
            Assert.Equal(1, material.NormalTexture.ImageIndex);
            Assert.Equal(1, material.NormalTexture.TextureCoordinate);
            Assert.Equal(0, material.OcclusionTexture.TextureCoordinate);
            Assert.Equal(1, material.EmissiveTexture.TextureCoordinate);
            Assert.Equal(1, material.SpecularTexture.TextureCoordinate);
            Assert.Equal(0, material.SpecularColorTexture.TextureCoordinate);
            Assert.Equal(0, material.SpecularTexture.ImageIndex);
            Assert.Equal(0, material.SpecularColorTexture.ImageIndex);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_BoundsInvalidRoughnessAndReportsTheModelAndMaterial()
    {
        string modelPath = CreatePbrMaterialGltfProbe(roughness: "-0.05");
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);
            Assert.Equal(0.0f, model.Meshes[0].ImportedMaterial.RoughnessFactor);
            string warning = Assert.Single(logger.Warnings);
            Assert.Contains(modelPath, warning);
            Assert.Contains("PbrBlend", warning);
            Assert.Contains("roughnessFactor", warning);
        }
        finally
        {
            Logs.RemoveLogger(logger);
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_RejectsAnUnsupportedRequiredExtensionWithContext()
    {
        string modelPath = CreatePbrMaterialGltfProbe(requiredExtension: "KHR_texture_transform");
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            Assert.Null(new GltfRiggedModelReader().LoadAsset(modelPath));
            string error = Assert.Single(logger.Errors);
            Assert.Contains(modelPath, error);
            Assert.Contains("KHR_texture_transform", error);
        }
        finally
        {
            Logs.RemoveLogger(logger);
            DeleteProbeDirectory(modelPath);
        }
    }

    [Theory]
    [InlineData(99, 1, 1)]
    [InlineData(2, 99, 1)]
    [InlineData(2, 1, 99)]
    public void LoadAsset_RejectsAnInvalidTextureReferenceWithMaterialAndChannelContext(
        int textureIndex, int imageIndex, int samplerIndex)
    {
        string modelPath = CreatePbrMaterialGltfProbe(
            normalTextureIndex: textureIndex,
            normalImageIndex: imageIndex,
            normalSamplerIndex: samplerIndex);
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            Assert.Null(new GltfRiggedModelReader().LoadAsset(modelPath));
            string error = Assert.Single(logger.Errors);
            Assert.Contains(modelPath, error);
            Assert.Contains("PbrBlend", error);
            Assert.Contains("Normal", error);
        }
        finally
        {
            Logs.RemoveLogger(logger);
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_AcceptsRequiredMeshQuantizationAndReadsNormalizedAttributes()
    {
        string modelPath = CreateQuantizedGltfProbe();
        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);
            Assert.NotNull(model);
            var vertices = Assert.Single(model.Meshes).Vertices;
            Assert.Equal(new Vector3(1, 0, 0), vertices[1].Position);
            Assert.Equal(new Vector3(0, 1, 0), vertices[2].Position);
            Assert.Equal(Vector3.UnitZ, vertices[0].Normal);
            Assert.Equal(new Vector2(1, 0), vertices[1].TextureCoordinate);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoadAsset_ReportsUnsupportedClearCoatTexturesAndRejectsThemWhenRequired(bool required)
    {
        string modelPath = CreatePbrMaterialGltfProbe(
            requiredExtension: required ? "KHR_materials_clearcoat" : null,
            clearCoatTexture: true);
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);
            if (required)
            {
                Assert.Null(model);
            }
            else
            {
                Assert.NotNull(model);
                Assert.Equal(0.35f, model.Meshes[0].ImportedMaterial.ClearCoatFactor, 5);
            }

            string message = required ? Assert.Single(logger.Errors) : Assert.Single(logger.Warnings);
            Assert.Contains(modelPath, message);
            Assert.Contains("PbrBlend", message);
            Assert.Contains("ClearCoat", message);
        }
        finally
        {
            Logs.RemoveLogger(logger);
            DeleteProbeDirectory(modelPath);
        }
    }

    [GpuFact]
    public void LoadAsset_SharesEmbeddedImagesAndRetainsThemAcrossResetUntilDisposed()
    {
        string modelPath = CreatePbrMaterialGltfProbe(image0DataUri: TransparentRgbPngDataUri);
        try
        {
            var root = SharpGLTF.Schema2.ModelRoot.Load(modelPath, new SharpGLTF.Schema2.ReadSettings
            {
                Validation = SharpGLTF.Validation.ValidationMode.Skip,
            });
            string glbPath = Path.ChangeExtension(modelPath, ".glb");
            root.SaveGLB(glbPath);

            GpuDeviceHost.Instance.Invoke(() =>
            {
                var device = GpuDeviceHost.Instance.GraphicsDevice;
                var content = new AssetContentManager();
                content.Initialize(device);

                foreach (string path in new[] { modelPath, glbPath })
                {
                    var model = new GltfRiggedModelReader().LoadAsset(path, content);
                    Assert.NotNull(model);
                    try
                    {
                        var material = model.Meshes[0].ImportedMaterial;
                        var baseImage = material.BaseColorTexture.Texture;
                        var legacyImage = model.Meshes[0].Texture;
                        var normalImage = material.NormalTexture.Texture;
                        Assert.NotNull(baseImage);
                        Assert.NotNull(legacyImage);
                        Assert.NotNull(normalImage);
                        Assert.NotSame(baseImage, legacyImage);
                        Assert.Same(legacyImage, model.Meshes[1].Texture);
                        Assert.Same(baseImage, material.MetallicRoughnessTexture.Texture);
                        Assert.Same(baseImage, material.SpecularTexture.Texture);
                        Assert.Same(baseImage, material.SpecularColorTexture.Texture);
                        Assert.NotSame(baseImage, normalImage);

                        var pixel = new Color[1];
                        baseImage.GetData(pixel);
                        Assert.Equal(new Color(255, 128, 64, 0), pixel[0]);
                        legacyImage.GetData(pixel);
                        Assert.Equal(new Color(0, 0, 0, 0), pixel[0]);

                        // The shared GPU test host used Reach, which cannot create the model's 32-bit index buffers; it is HiDef
                        // since the lens flare occlusion, and the 16-bit buffers made here still work.
                        foreach (var mesh in model.Meshes)
                        {
                            mesh.Indices = Array.Empty<int>();
                        }

                        using var externalTexture = new Texture2D(device, 1, 1);
                        model.Meshes[2].Texture = legacyImage;
                        model.Meshes[3].Texture = normalImage;
                        model.Meshes[3].TextureNormalMap = baseImage;
                        model.Meshes[3].TextureHeightMap = legacyImage;
                        model.Meshes[3].TextureReflectionMap = normalImage;
                        model.Meshes[4].Texture = externalTexture;

                        var resetting = typeof(Microsoft.Xna.Framework.Graphics.Texture).GetMethod(
                            "GraphicsDeviceResetting",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        Assert.NotNull(resetting);
                        resetting.Invoke(baseImage, null);
                        resetting.Invoke(legacyImage, null);
                        resetting.Invoke(normalImage, null);
                        Assert.False(baseImage.IsDisposed);
                        Assert.False(legacyImage.IsDisposed);
                        Assert.False(normalImage.IsDisposed);

                        model.OnDeviceReset(device, content);
                        Assert.False(baseImage.IsDisposed);
                        Assert.False(legacyImage.IsDisposed);
                        Assert.False(normalImage.IsDisposed);
                        Assert.Same(baseImage, material.BaseColorTexture.Texture);
                        Assert.Same(material.BaseColorTexture.Texture, material.MetallicRoughnessTexture.Texture);
                        Assert.Same(model.Meshes[0].Texture, model.Meshes[1].Texture);
                        Assert.Same(model.Meshes[0].Texture, model.Meshes[2].Texture);
                        Assert.Same(material.NormalTexture.Texture, model.Meshes[3].Texture);
                        Assert.Same(material.BaseColorTexture.Texture, model.Meshes[3].TextureNormalMap);
                        Assert.Same(model.Meshes[0].Texture, model.Meshes[3].TextureHeightMap);
                        Assert.Same(material.NormalTexture.Texture, model.Meshes[3].TextureReflectionMap);
                        Assert.Same(externalTexture, model.Meshes[4].Texture);
                        Assert.False(externalTexture.IsDisposed);
                        material.BaseColorTexture.Texture.GetData(pixel);
                        Assert.Equal(new Color(255, 128, 64, 0), pixel[0]);
                        model.Meshes[0].Texture.GetData(pixel);
                        Assert.Equal(new Color(0, 0, 0, 0), pixel[0]);

                        model.Meshes[1].Texture = externalTexture;
                        model.OnDeviceReset(device, content);
                        Assert.Same(externalTexture, model.Meshes[1].Texture);
                        Assert.False(externalTexture.IsDisposed);

                        var restoredBase = material.BaseColorTexture.Texture;
                        var restoredLegacy = model.Meshes[0].Texture;
                        var restoredNormal = material.NormalTexture.Texture;
                        var updatedPixel = new Color(31, 32, 33, 34);
                        restoredLegacy.SetData(new[] { updatedPixel });
                        resetting.Invoke(restoredBase, null);
                        model.OnDeviceReset(device, content);
                        Assert.False(restoredBase.IsDisposed);
                        Assert.Same(restoredBase, material.BaseColorTexture.Texture);
                        Assert.Same(restoredLegacy, model.Meshes[0].Texture);
                        Assert.Same(restoredNormal, material.NormalTexture.Texture);
                        Assert.Same(material.BaseColorTexture.Texture, model.Meshes[3].TextureNormalMap);
                        restoredLegacy.GetData(pixel);
                        Assert.Equal(updatedPixel, pixel[0]);

                        restoredBase = material.BaseColorTexture.Texture;
                        restoredNormal.Dispose();
                        model.OnDeviceReset(device, content);
                        Assert.Same(restoredBase, material.BaseColorTexture.Texture);
                        Assert.Same(restoredLegacy, model.Meshes[0].Texture);
                        Assert.NotSame(restoredNormal, material.NormalTexture.Texture);
                        Assert.Same(material.NormalTexture.Texture, model.Meshes[3].Texture);
                        restoredNormal = material.NormalTexture.Texture;

                        model.Dispose();
                        Assert.True(restoredBase.IsDisposed);
                        Assert.True(restoredLegacy.IsDisposed);
                        Assert.True(restoredNormal.IsDisposed);
                        Assert.False(externalTexture.IsDisposed);
                    }
                    finally
                    {
                        model.Dispose();
                    }
                }
            });
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [GpuFact]
    public void LoadAsset_OrdinaryDeviceResetPreservesTexturesAndUpdatedPixels()
    {
        string modelPath = CreatePbrMaterialGltfProbe(image0DataUri: TransparentRgbPngDataUri);
        try
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                var device = GpuDeviceHost.Instance.GraphicsDevice;
                var content = new AssetContentManager();
                content.Initialize(device);
                var model = new GltfRiggedModelReader().LoadAsset(modelPath, content);
                Assert.NotNull(model);
                var handle = content.Register(Guid.NewGuid(), model);
                try
                {
                    foreach (var mesh in model.Meshes)
                    {
                        mesh.Indices = Array.Empty<int>();
                    }

                    var material = model.Meshes[0].ImportedMaterial;
                    var baseImage = material.BaseColorTexture.Texture;
                    var legacyImage = model.Meshes[0].Texture;
                    var normalImage = material.NormalTexture.Texture;
                    var expectedBase = new Color(1, 2, 3, 4);
                    var expectedLegacy = new Color(5, 6, 7, 8);
                    var expectedNormal = new Color(9, 10, 11, 12);
                    baseImage.SetData(new[] { expectedBase });
                    legacyImage.SetData(new[] { expectedLegacy });
                    normalImage.SetData(new[] { expectedNormal });

                    device.Reset();

                    Assert.Same(baseImage, material.BaseColorTexture.Texture);
                    Assert.Same(legacyImage, model.Meshes[0].Texture);
                    Assert.Same(normalImage, material.NormalTexture.Texture);
                    var pixel = new Color[1];
                    baseImage.GetData(pixel);
                    Assert.Equal(expectedBase, pixel[0]);
                    legacyImage.GetData(pixel);
                    Assert.Equal(expectedLegacy, pixel[0]);
                    normalImage.GetData(pixel);
                    Assert.Equal(expectedNormal, pixel[0]);
                }
                finally
                {
                    handle.Dispose();
                    content.CollectUnreferenced();
                }
            });
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [GpuFact]
    public void LoadAsset_DeviceLossPreservesTexturesSharedBetweenModels()
    {
        string modelPath = CreatePbrMaterialGltfProbe(image0DataUri: TransparentRgbPngDataUri);
        try
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                var device = GpuDeviceHost.Instance.GraphicsDevice;
                var content = new AssetContentManager();
                content.Initialize(device);
                var owner = new GltfRiggedModelReader().LoadAsset(modelPath, content);
                var consumer = new GltfRiggedModelReader().LoadAsset(modelPath, content);
                Assert.NotNull(owner);
                Assert.NotNull(consumer);
                var ownerHandle = content.Register(Guid.NewGuid(), owner);
                var consumerHandle = content.Register(Guid.NewGuid(), consumer);
                try
                {
                    foreach (var mesh in owner.Meshes.Concat(consumer.Meshes))
                    {
                        mesh.Indices = Array.Empty<int>();
                    }

                    var sourceMaterial = owner.Meshes[0].ImportedMaterial;
                    var raw = sourceMaterial.BaseColorTexture.Texture;
                    var legacy = owner.Meshes[0].Texture;
                    var normal = sourceMaterial.NormalTexture.Texture;
                    consumer.Meshes[2].Texture = legacy;
                    consumer.Meshes[2].TextureNormalMap = normal;
                    consumer.Meshes[2].TextureHeightMap = raw;
                    consumer.Meshes[2].TextureReflectionMap = legacy;

                    var resetting = typeof(Microsoft.Xna.Framework.Graphics.Texture).GetMethod(
                        "GraphicsDeviceResetting",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    Assert.NotNull(resetting);
                    resetting.Invoke(raw, null);
                    resetting.Invoke(legacy, null);
                    resetting.Invoke(normal, null);
                    content.OnDeviceReset(device, EventArgs.Empty);

                    Assert.Same(legacy, consumer.Meshes[2].Texture);
                    Assert.Same(normal, consumer.Meshes[2].TextureNormalMap);
                    Assert.Same(raw, consumer.Meshes[2].TextureHeightMap);
                    Assert.Same(legacy, consumer.Meshes[2].TextureReflectionMap);
                    Assert.False(raw.IsDisposed);
                    Assert.False(legacy.IsDisposed);
                    Assert.False(normal.IsDisposed);
                    var pixel = new Color[1];
                    raw.GetData(pixel);
                    Assert.Equal(new Color(255, 128, 64, 0), pixel[0]);
                    legacy.GetData(pixel);
                    Assert.Equal(new Color(0, 0, 0, 0), pixel[0]);
                }
                finally
                {
                    ownerHandle.Dispose();
                    consumerHandle.Dispose();
                    content.CollectUnreferenced();
                }
            });
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [GpuFact]
    public void LoadAsset_DeviceLossRestoresTextureBoundForDrawing()
    {
        string modelPath = CreatePbrMaterialGltfProbe(image0DataUri: TransparentRgbPngDataUri);
        try
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                var device = GpuDeviceHost.Instance.GraphicsDevice;
                var content = new AssetContentManager();
                content.Initialize(device);
                var model = new GltfRiggedModelReader().LoadAsset(modelPath, content);
                Assert.NotNull(model);
                try
                {
                    foreach (var mesh in model.Meshes)
                    {
                        mesh.Indices = Array.Empty<int>();
                    }

                    var texture = model.Meshes[0].ImportedMaterial.BaseColorTexture.Texture;
                    texture.SetData(new[] { Color.Blue });
                    using var target = new RenderTarget2D(device, 2, 1);
                    using var effect = new BasicEffect(device) { TextureEnabled = true, Texture = texture };
                    var vertices = new[]
                    {
                        new VertexPositionTexture(new Vector3(-1f, -1f, 0f), Vector2.Zero),
                        new VertexPositionTexture(new Vector3( 0f, -1f, 0f), Vector2.Zero),
                        new VertexPositionTexture(new Vector3( 0f,  1f, 0f), Vector2.Zero),
                        new VertexPositionTexture(new Vector3(-1f, -1f, 0f), Vector2.Zero),
                        new VertexPositionTexture(new Vector3( 0f,  1f, 0f), Vector2.Zero),
                        new VertexPositionTexture(new Vector3(-1f,  1f, 0f), Vector2.Zero),
                        new VertexPositionTexture(new Vector3( 0f, -1f, 0f), Vector2.Zero),
                        new VertexPositionTexture(new Vector3( 1f, -1f, 0f), Vector2.Zero),
                        new VertexPositionTexture(new Vector3( 1f,  1f, 0f), Vector2.Zero),
                        new VertexPositionTexture(new Vector3( 0f, -1f, 0f), Vector2.Zero),
                        new VertexPositionTexture(new Vector3( 1f,  1f, 0f), Vector2.Zero),
                        new VertexPositionTexture(new Vector3( 0f,  1f, 0f), Vector2.Zero),
                    };

                    // A render-target change would dirty MonoGame's texture cache and hide a stale binding.
                    device.SetRenderTarget(target);
                    try
                    {
                        device.Clear(Color.Black);
                        device.RasterizerState = RasterizerState.CullNone;
                        device.DepthStencilState = DepthStencilState.None;
                        device.BlendState = BlendState.Opaque;
                        device.SamplerStates[0] = SamplerState.PointClamp;
                        device.Textures[1] = texture;
                        device.Textures[15] = texture;
                        effect.CurrentTechnique.Passes[0].Apply();
                        device.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, 0, 2);

                        var resetting = typeof(Texture).GetMethod(
                            "GraphicsDeviceResetting",
                            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                        Assert.NotNull(resetting);
                        resetting.Invoke(texture, null);
                        model.OnDeviceReset(device, content);

                        Assert.Same(texture, model.Meshes[0].ImportedMaterial.BaseColorTexture.Texture);
                        Assert.Same(texture, device.Textures[1]);
                        Assert.Same(texture, device.Textures[15]);
                        long previousBindings = device.Metrics.TextureCount;
                        effect.CurrentTechnique.Passes[0].Apply();
                        device.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, 6, 2);
                        Assert.Equal(3L, device.Metrics.TextureCount - previousBindings);
                    }
                    finally
                    {
                        device.SetRenderTarget(null);
                        device.Textures[0] = null;
                        device.Textures[1] = null;
                        device.Textures[15] = null;
                    }

                    var pixels = new Color[2];
                    target.GetData(pixels);
                    Assert.Equal(Color.Blue, pixels[0]);
                    Assert.Equal(new Color(255, 128, 64, 0), pixels[1]);
                }
                finally
                {
                    model.Dispose();
                }
            });
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [GpuFact]
    public void LoadAsset_HeadlessImagesAcquireTexturesWhenDeviceIsAvailable()
    {
        string modelPath = CreatePbrMaterialGltfProbe();
        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);
            Assert.NotNull(model);
            try
            {
                Assert.Null(model.Meshes[0].Texture);
                Assert.Null(model.Meshes[0].ImportedMaterial.BaseColorTexture.Texture);
                foreach (var mesh in model.Meshes)
                {
                    mesh.Indices = Array.Empty<int>();
                }

                GpuDeviceHost.Instance.Invoke(() =>
                {
                    model.OnDeviceReset(GpuDeviceHost.Instance.GraphicsDevice, null);
                    Assert.NotNull(model.Meshes[0].Texture);
                    Assert.NotNull(model.Meshes[0].ImportedMaterial.BaseColorTexture.Texture);
                    Assert.Same(model.Meshes[0].Texture, model.Meshes[1].Texture);
                    Assert.Null(model.Meshes[2].Texture);
                });
            }
            finally
            {
                GpuDeviceHost.Instance.Invoke(model.Dispose);
            }
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [GpuFact]
    public void LoadAsset_TextureDecodingMatchesMonoGameForPngAndJpeg()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var source = new Texture2D(device, 2, 2);
            source.SetData(new[]
            {
                new Color(20, 40, 60), new Color(80, 100, 120),
                new Color(140, 160, 180), new Color(200, 220, 240),
            });
            using var jpeg = new MemoryStream();
            source.SaveAsJpeg(jpeg, 2, 2);
            var images = new[]
            {
                ("image/png", Convert.FromBase64String(TransparentRgbPngDataUri["data:image/png;base64,".Length..])),
                ("image/jpeg", jpeg.ToArray()),
            };

            var content = new AssetContentManager();
            content.Initialize(device);
            foreach (var (mimeType, bytes) in images)
            {
                string path = CreatePbrMaterialGltfProbe(
                    image0DataUri: $"data:{mimeType};base64,{Convert.ToBase64String(bytes)}");
                try
                {
                    using var rawStream = new MemoryStream(bytes, writable: false);
                    using var legacyStream = new MemoryStream(bytes, writable: false);
                    using var rawReference = Texture2D.FromStream(device, rawStream, null);
                    using var legacyReference = Texture2D.FromStream(device, legacyStream);
                    var model = new GltfRiggedModelReader().LoadAsset(path, content);
                    Assert.NotNull(model);
                    try
                    {
                        var actualRaw = model.Meshes[0].ImportedMaterial.BaseColorTexture.Texture;
                        var actualLegacy = model.Meshes[0].Texture;
                        Assert.Equal(rawReference.Width, actualRaw.Width);
                        Assert.Equal(rawReference.Height, actualRaw.Height);
                        var expected = new Color[rawReference.Width * rawReference.Height];
                        var actual = new Color[expected.Length];
                        rawReference.GetData(expected);
                        actualRaw.GetData(actual);
                        Assert.Equal(expected, actual);
                        legacyReference.GetData(expected);
                        actualLegacy.GetData(actual);
                        Assert.Equal(expected, actual);
                    }
                    finally
                    {
                        model.Dispose();
                    }
                }
                finally
                {
                    DeleteProbeDirectory(path);
                }
            }
        });
    }

    [Theory]
    [InlineData("kid_idle.glb")]
    [InlineData("kid_walk.glb")]
    [InlineData("kid_run.glb")]
    public void ShippedAnimatedModels_RetainSourceOpacityAndValidRoughness(string fileName)
    {
        string path = Path.Combine(
            CasaEngine.Tests.UI.DemoScreenXamlTests.RepositoryRoot(),
            "CasaEngine.Demos", "Content", "SkinnedMesh", fileName);
        // The shipped models have unrelated pre-existing strict-validation errors.
        var root = SharpGLTF.Schema2.ModelRoot.Load(path, new SharpGLTF.Schema2.ReadSettings
        {
            Validation = SharpGLTF.Validation.ValidationMode.Skip
        });
        var material = Assert.Single(root.LogicalMaterials, material => material.Name == "08 - eye_cover");
        var baseColor = Assert.NotNull(material.FindChannel("BaseColor"));
        var metallicRoughness = Assert.NotNull(material.FindChannel("MetallicRoughness"));

        Assert.Equal(SharpGLTF.Schema2.AlphaMode.BLEND, material.Alpha);
        Assert.Equal(0.0899999737739563f, baseColor.Color.W);
        Assert.Equal(0.0f, metallicRoughness.GetFactor("RoughnessFactor"));
        Assert.Null(baseColor.Texture);
    }

    [GpuFact]
    public void LoadAsset_LoadsTheShippedAnimatedModelsAndTheirTextures()
    {
        string directory = Path.Combine(
            CasaEngine.Tests.UI.DemoScreenXamlTests.RepositoryRoot(),
            "CasaEngine.Demos", "Content", "SkinnedMesh");

        GpuDeviceHost.Instance.Invoke(() =>
        {
            var content = new AssetContentManager();
            content.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
            foreach (string fileName in new[] { "kid_idle.glb", "kid_walk.glb", "kid_run.glb" })
            {
                var model = new GltfRiggedModelReader().LoadAsset(Path.Combine(directory, fileName), content);
                Assert.NotNull(model);
                try
                {
                    Assert.NotEmpty(model.Meshes);
                    Assert.NotEmpty(model.AnimationClips);
                    Assert.All(model.Meshes, mesh => Assert.NotNull(mesh.ImportedMaterial));
                    Assert.Contains(model.Meshes, mesh => mesh.Texture != null);
                }
                finally
                {
                    model.Dispose();
                }
            }
        });
    }

    [GpuFact]
    public void LoadAsset_UsesTheCorePngFallbackForAnOptionalUnsupportedWebpImage()
    {
        string modelPath = CreatePbrMaterialGltfProbe(useWebpFallback: true);
        try
        {
            GpuDeviceHost.Instance.Invoke(() =>
            {
                var content = new AssetContentManager();
                content.Initialize(GpuDeviceHost.Instance.GraphicsDevice);
                var model = new GltfRiggedModelReader().LoadAsset(modelPath, content);
                Assert.NotNull(model);
                try
                {
                    var material = model.Meshes[0].ImportedMaterial;
                    Assert.Equal(0, material.MetallicRoughnessTexture.ImageIndex);
                    Assert.Same(material.BaseColorTexture.Texture, material.MetallicRoughnessTexture.Texture);
                }
                finally
                {
                    model.Dispose();
                }
            });
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_RejectsAnUnsupportedImageWithoutACoreFallback()
    {
        string modelPath = CreatePbrMaterialGltfProbe(useWebpFallback: true, omitCoreFallback: true);
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            Assert.Null(new GltfRiggedModelReader().LoadAsset(modelPath));
            string error = Assert.Single(logger.Errors);
            Assert.Contains(modelPath, error);
            Assert.Contains("PbrBlend", error);
            Assert.Contains("MetallicRoughness", error);
        }
        finally
        {
            Logs.RemoveLogger(logger);
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_SingleBoneSkin_KeepsOneBonePerVertexAndFullWeight()
    {
        string modelPath = CreateRigidPartsSkinGltfProbe();

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);

            Assert.NotNull(model);
            Assert.Equal(2, model.Meshes.Length);

            // Palette slot 0 is the dummy bone; the bones then follow the node tree order, which is
            // the reverse of the skin's joint order (skin joints are [BoneB, BoneA]).
            int boneAPaletteIndex = FindBonePaletteIndex(model, "BoneA");
            int boneBPaletteIndex = FindBonePaletteIndex(model, "BoneB");
            Assert.Equal(1, boneAPaletteIndex);
            Assert.Equal(2, boneBPaletteIndex);

            var partA = model.Meshes[0];
            var partB = model.Meshes[1];

            Assert.All(partA.Vertices, vertex =>
            {
                Assert.Equal(boneAPaletteIndex, vertex.BlendIndices.X);
                Assert.Equal(new Vector4(1f, 0f, 0f, 0f), vertex.BlendWeights);
            });
            Assert.All(partB.Vertices, vertex =>
            {
                Assert.Equal(boneBPaletteIndex, vertex.BlendIndices.X);
                Assert.Equal(new Vector4(1f, 0f, 0f, 0f), vertex.BlendWeights);
            });
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_SingleBoneSkin_PaletteMovesOnlyThePartOfTheRotatedBone()
    {
        string modelPath = CreateRigidPartsSkinGltfProbe();

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);
            Assert.NotNull(model);

            var partA = model.Meshes[0];
            var partB = model.Meshes[1];
            var restPartAPositions = partA.Vertices.Select(vertex => vertex.Position).ToArray();

            // BoneB turns 180 degrees about Z over one second: half way is 90 degrees, about its own
            // origin (2, 0, 0).
            var runtime = new SkinnedMeshAnimationRuntime(model);
            runtime.PlayAnimation(0);
            runtime.Update(0.5f);

            for (int i = 0; i < partA.Vertices.Length; i++)
            {
                AssertVectorEqual(restPartAPositions[i], SkinPosition(partA.Vertices[i], runtime.SkinningPalette));
            }

            // PartB rest positions: (2,0,0), (3,0,0), (2,1,0), turned 90 degrees about (2,0,0).
            AssertVectorEqual(new Vector3(2f, 0f, 0f), SkinPosition(partB.Vertices[0], runtime.SkinningPalette));
            AssertVectorEqual(new Vector3(2f, 1f, 0f), SkinPosition(partB.Vertices[1], runtime.SkinningPalette));
            AssertVectorEqual(new Vector3(1f, 0f, 0f), SkinPosition(partB.Vertices[2], runtime.SkinningPalette));
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_VertexColorAsFloatVec4_EncodesTheLinearColourAsADisplayColour()
    {
        string modelPath = CreateVertexColorGltfProbe(
            componentType: 5126, accessorType: "VEC4", normalized: false,
            colorBytes: FloatBytes(
                1f, 0f, 0f, 1f,
                0f, 0.5f, 0f, 0.25f,
                0.5f, 0.5f, 1f, 0f));

        try
        {
            var mesh = Assert.Single(new GltfRiggedModelReader().LoadAsset(modelPath).Meshes);

            Assert.True(mesh.HasVertexColors);
            AssertColorEqual(new Vector4(1f, 0f, 0f, 1f), mesh.Vertices[0].Color);
            AssertColorEqual(new Vector4(0f, DisplayHalf, 0f, 0.25f), mesh.Vertices[1].Color);
            AssertColorEqual(new Vector4(DisplayHalf, DisplayHalf, 1f, 0f), mesh.Vertices[2].Color);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_VertexColorAsFloatVec3_EncodesTheColourAndKeepsAnOpaqueAlpha()
    {
        string modelPath = CreateVertexColorGltfProbe(
            componentType: 5126, accessorType: "VEC3", normalized: false,
            colorBytes: FloatBytes(
                1f, 0f, 0f,
                0f, 0.5f, 0f,
                0.5f, 0.5f, 1f));

        try
        {
            var mesh = Assert.Single(new GltfRiggedModelReader().LoadAsset(modelPath).Meshes);

            Assert.True(mesh.HasVertexColors);
            AssertColorEqual(new Vector4(1f, 0f, 0f, 1f), mesh.Vertices[0].Color);
            AssertColorEqual(new Vector4(0f, DisplayHalf, 0f, 1f), mesh.Vertices[1].Color);
            AssertColorEqual(new Vector4(DisplayHalf, DisplayHalf, 1f, 1f), mesh.Vertices[2].Color);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_LinearVertexColourOfOneHalf_IsStoredAsAboutZeroPointSevenThree_WithTheAlphaUnchanged()
    {
        string modelPath = CreateVertexColorGltfProbe(
            componentType: 5126, accessorType: "VEC4", normalized: false,
            colorBytes: FloatBytes(
                0.5f, 0.5f, 0.5f, 0.5f,
                0f, 0f, 0f, 0.5f,
                1f, 1f, 1f, 1f));

        try
        {
            var mesh = Assert.Single(new GltfRiggedModelReader().LoadAsset(modelPath).Meshes);

            // The glTF colour is linear; the engine's vertex colours are display colours (ADR-0106): c ^ (1 / 2.2).
            Assert.InRange(mesh.Vertices[0].Color.X, 0.729f, 0.731f);
            Assert.Equal(mesh.Vertices[0].Color.X, mesh.Vertices[0].Color.Y);
            Assert.Equal(mesh.Vertices[0].Color.X, mesh.Vertices[0].Color.Z);
            Assert.Equal(0.5f, mesh.Vertices[0].Color.W);
            AssertColorEqual(new Vector4(0f, 0f, 0f, 0.5f), mesh.Vertices[1].Color);
            AssertColorEqual(Vector4.One, mesh.Vertices[2].Color);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_VertexColorAsNormalizedBytesVec4_ConvertsToZeroOneRangeAndKeepsTheLinearEndpoints()
    {
        string modelPath = CreateVertexColorGltfProbe(
            componentType: 5121, accessorType: "VEC4", normalized: true,
            colorBytes:
            [
                255, 0, 0, 255,
                0, 255, 0, 51,
                0, 0, 255, 0,
            ]);

        try
        {
            var mesh = Assert.Single(new GltfRiggedModelReader().LoadAsset(modelPath).Meshes);

            Assert.True(mesh.HasVertexColors);
            AssertColorEqual(new Vector4(1f, 0f, 0f, 1f), mesh.Vertices[0].Color);
            AssertColorEqual(new Vector4(0f, 1f, 0f, 0.2f), mesh.Vertices[1].Color);
            AssertColorEqual(new Vector4(0f, 0f, 1f, 0f), mesh.Vertices[2].Color);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_MeshWithoutVertexColor_HasNoVertexColorsAndOpaqueWhiteVertices()
    {
        string modelPath = CreateMinimalGltfProbe();

        try
        {
            var mesh = Assert.Single(new GltfRiggedModelReader().LoadAsset(modelPath).Meshes);

            Assert.False(mesh.HasVertexColors);
            Assert.All(mesh.Vertices, vertex => Assert.Equal(Vector4.One, vertex.Color));
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_StepChannel_ReadsTheRawKeysOfTheChannel()
    {
        string modelPath = CreateStepOrCubicChannelGltfProbe(cubic: false);

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);

            var animation = Assert.Single(model.OriginalAnimations);
            Assert.Equal("StepMove", animation.AnimationName);
            var node = Assert.Single(animation.AnimatedNodes);

            Assert.Equal(new[] { 0.0, 1.0, 2.0 }, node.PositionTime.ToArray());
            Assert.Equal(3, node.Position.Count);
            AssertVectorEqual(new Vector3(0f, 0f, 0f), node.Position[0]);
            AssertVectorEqual(new Vector3(1f, 0f, 0f), node.Position[1]);
            AssertVectorEqual(new Vector3(3f, 0f, 0f), node.Position[2]);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_StepChannel_GivesAStepTrackOnTheClipAndLeavesTheOtherChannelsLinear()
    {
        string modelPath = CreateStepOrCubicChannelGltfProbe(cubic: false);

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);

            var node = Assert.Single(Assert.Single(model.OriginalAnimations).AnimatedNodes);
            Assert.Equal(AnimationInterpolationMode.Step, node.PositionInterpolation);
            Assert.Equal(AnimationInterpolationMode.Linear, node.RotationInterpolation);
            Assert.Equal(AnimationInterpolationMode.Linear, node.ScaleInterpolation);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_NamesTheNodesThatHaveNoName_AndBindsTheirAnimationChannels()
    {
        string modelPath = CreateUnnamedNodesGltfProbe();

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);

            // ADR-0291: node 0 has no name, node 1 is named "node-2", node 2 has no name and node 3 a name of spaces.
            Assert.NotNull(model);
            Assert.Equal(
                new[] { "node-0", "node-2", "node-2_1", "node-3" },
                model.FlatListToAllNodes.Select(node => node.Name).ToArray());

            var skeleton = model.SkeletonDefinition;
            Assert.NotNull(skeleton);
            Assert.True(skeleton.TryGetJointIndex("node-2", out int namedJoint));
            Assert.True(skeleton.TryGetJointIndex("node-2_1", out int unnamedJoint));
            Assert.NotEqual(namedJoint, unnamedJoint);

            // The channel targets node 2 by index: its track is on the joint with the generated name, and on no other joint.
            var clip = Assert.Single(model.AnimationClips);
            for (var jointIndex = 0; jointIndex < clip.Skeleton.Count; jointIndex++)
            {
                bool hasTranslation = clip.TryGetJointTrack(jointIndex, out var track) && track?.TranslationTrack != null;
                Assert.Equal(jointIndex == unnamedJoint, hasTranslation);
            }
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_LinearChannel_GivesALinearTrackOnTheClip()
    {
        string modelPath = CreateRigidPartsSkinGltfProbe();

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);

            var clip = Assert.Single(model.AnimationClips);
            var found = false;
            for (var jointIndex = 0; jointIndex < clip.Skeleton.Count; jointIndex++)
            {
                if (clip.TryGetJointTrack(jointIndex, out var track) && track?.RotationTrack != null)
                {
                    found = true;
                    Assert.Equal(AnimationInterpolationMode.Linear, track.RotationTrack.InterpolationMode);
                }
            }

            Assert.True(found);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_CubicSplineChannel_ReadsTheKeyValuesWithoutTangentsAsLinearAndWarnsOncePerLoad()
    {
        string modelPath = CreateStepOrCubicChannelGltfProbe(cubic: true);
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);

        try
        {
            RiggedModel model;
            try
            {
                model = new GltfRiggedModelReader().LoadAsset(modelPath);
            }
            finally
            {
                Logs.RemoveLogger(logger);
            }

            // The probe holds two CUBICSPLINE channels (one per animation): one warning for the load.
            var warning = Assert.Single(logger.Warnings);
            Assert.Contains("CUBICSPLINE", warning);
            Assert.Contains("CubicTurn", warning);
            Assert.Contains("rotation", warning);

            Assert.Equal(2, model.OriginalAnimations.Count);
            foreach (var animation in model.OriginalAnimations)
            {
                var node = Assert.Single(animation.AnimatedNodes);
                Assert.Equal(new[] { 0.0, 1.0 }, node.RotationTime.ToArray());
                Assert.Equal(2, node.Rotation.Count);
                Assert.Equal(new Quaternion(0f, 0f, 0f, 1f), node.Rotation[0]);
                Assert.Equal(new Quaternion(0f, 0f, 1f, 0f), node.Rotation[1]);
                Assert.Equal(AnimationInterpolationMode.Linear, node.RotationInterpolation);
            }
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    private static int FindBonePaletteIndex(RiggedModel model, string boneName)
    {
        var node = model.FlatListToBoneNodes.Single(bone => bone.Name == boneName);
        return node.BoneShaderFinalTransformIndex;
    }

    private static Vector3 SkinPosition(VertexPositionTextureNormalTangentWeights vertex, Matrix[] palette)
    {
        var result = Vector3.Zero;
        AddInfluence(ref result, vertex.Position, vertex.BlendIndices.X, vertex.BlendWeights.X, palette);
        AddInfluence(ref result, vertex.Position, vertex.BlendIndices.Y, vertex.BlendWeights.Y, palette);
        AddInfluence(ref result, vertex.Position, vertex.BlendIndices.Z, vertex.BlendWeights.Z, palette);
        AddInfluence(ref result, vertex.Position, vertex.BlendIndices.W, vertex.BlendWeights.W, palette);
        return result;
    }

    private static void AddInfluence(ref Vector3 result, Vector3 position, float index, float weight, Matrix[] palette)
    {
        if (weight != 0f)
        {
            result += Vector3.Transform(position, palette[(int)index]) * weight;
        }
    }

    private static void AssertVectorEqual(Vector3 expected, Vector3 actual)
    {
        Assert.True((expected - actual).Length() < 1e-4f, $"expected {expected} but was {actual}");
    }

    // 0.5 ^ (1 / 2.2): the display value of a linear 0.5.
    private static readonly float DisplayHalf = MathF.Pow(0.5f, 1.0f / 2.2f);

    private static void AssertColorEqual(Vector4 expected, Vector4 actual)
    {
        Assert.True((expected - actual).Length() < 1e-4f, $"expected {expected} but was {actual}");
    }

    private static byte[] FloatBytes(params float[] values)
    {
        var bytes = new byte[values.Length * sizeof(float)];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    /// <summary>
    /// One triangle with a COLOR_0 accessor of the given component type, to probe how the reader
    /// converts each colour encoding glTF allows.
    /// </summary>
    private static string CreateVertexColorGltfProbe(int componentType, string accessorType, bool normalized, byte[] colorBytes)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] positionBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f);
        byte[] indexBytes = [0, 0, 1, 0, 2, 0, 0, 0];

        var buffer = new MemoryStream();
        buffer.Write(positionBytes);
        int indexOffset = (int)buffer.Length;
        buffer.Write(indexBytes);
        int colorOffset = (int)buffer.Length;
        buffer.Write(colorBytes);
        string encodedBuffer = Convert.ToBase64String(buffer.ToArray());
        string normalizedJson = normalized ? "true" : "false";

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "ColourNode" } ],
          "meshes": [
            { "primitives": [ { "attributes": { "POSITION": 0, "COLOR_0": 2 }, "indices": 1 } ] }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": {{buffer.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": {{positionBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{indexOffset}}, "byteLength": 6, "target": 34963 },
            { "buffer": 0, "byteOffset": {{colorOffset}}, "byteLength": {{colorBytes.Length}}, "target": 34962 }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            { "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR", "max": [ 2 ], "min": [ 0 ] },
            { "bufferView": 2, "byteOffset": 0, "componentType": {{componentType}}, "normalized": {{normalizedJson}}, "count": 3, "type": "{{accessorType}}" }
          ]
        }
        """;

        string gltfPath = Path.Combine(directory, "vertex_colour.gltf");
        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    [Fact]
    public void LoadAsset_AnimationWithoutDurationExtras_KeepsTheTimeOfItsLastKey()
    {
        string modelPath = CreateLinearMoveGltfProbe(extrasJson: null);

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);

            Assert.NotNull(model);
            var clip = Assert.Single(model.AnimationClips);
            Assert.Equal(2f, clip.DurationSeconds, 5);
            Assert.Equal(2f, clip.LoopPeriodSeconds, 5);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_AnimationWithDurationExtras_LoopsTheLastKeyToTheFirstAndHoldsItWhenPlayedOnce()
    {
        // ADR-0350: keys at 0, 1 and 2 s (x = 0, 1, 3) and extras.duration_seconds = 3: three keys of a one-per-second clip.
        string modelPath = CreateLinearMoveGltfProbe(extrasJson: "{ \"duration_seconds\": 3.0 }");

        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);

            Assert.NotNull(model);
            var clip = Assert.Single(model.AnimationClips);
            Assert.Equal(3f, clip.DurationSeconds, 5);
            Assert.Equal(3f, clip.LoopPeriodSeconds, 5);
            Assert.True(clip.Skeleton.TryGetJointIndex("Mover", out int joint));

            var sampler = new AnimationClipSampler();
            var pose = clip.Skeleton.CreateLocalBindPose();

            sampler.Sample(clip, 2.5f, pose, loop: true);
            Assert.Equal(1.5f, pose.GetTransform(joint).Translation.X, 4);

            sampler.Sample(clip, 3.25f, pose, loop: true);
            Assert.Equal(0.25f, pose.GetTransform(joint).Translation.X, 4);

            sampler.Sample(clip, 2.5f, pose, loop: false);
            Assert.Equal(3f, pose.GetTransform(joint).Translation.X, 4);

            sampler.Sample(clip, 3f, pose, loop: false);
            Assert.Equal(3f, pose.GetTransform(joint).Translation.X, 4);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    [Theory]
    [InlineData("{ \"duration_seconds\": 1.5 }")]
    [InlineData("{ \"duration_seconds\": \"three\" }")]
    public void LoadAsset_AnimationWithAShorterOrInvalidDurationExtras_IsRefused(string extrasJson)
    {
        string modelPath = CreateLinearMoveGltfProbe(extrasJson);

        try
        {
            Assert.Null(new GltfRiggedModelReader().LoadAsset(modelPath));
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    /// <summary>
    /// The "StepMove" probe of <see cref="CreateStepOrCubicChannelGltfProbe"/> with a LINEAR channel and, when
    /// <paramref name="extrasJson"/> is given, those <c>extras</c> on the animation.
    /// </summary>
    private static string CreateLinearMoveGltfProbe(string extrasJson)
    {
        string gltfPath = CreateStepOrCubicChannelGltfProbe(cubic: false);
        string json = File.ReadAllText(gltfPath).Replace("\"interpolation\": \"STEP\"", "\"interpolation\": \"LINEAR\"");
        if (extrasJson != null)
        {
            json = json.Replace("\"name\": \"StepMove\",", "\"name\": \"StepMove\", \"extras\": " + extrasJson + ",");
        }

        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    /// <summary>
    /// One node "Mover" with a single animation: "StepMove" translates it with a STEP channel (keys
    /// at 0, 1 and 2 seconds, x = 0, 1, 3), or, when <paramref name="cubic"/> is set, "CubicTurn"
    /// rotates it with a CUBICSPLINE channel (keys at 0 and 1 second, with in and out tangents around
    /// each value, as glTF stores them).
    /// </summary>
    private static string CreateStepOrCubicChannelGltfProbe(bool cubic)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] positionBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f);
        byte[] indexBytes = [0, 0, 1, 0, 2, 0];
        byte[] stepTimeBytes = FloatBytes(0f, 1f, 2f);
        byte[] stepValueBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, 0f, 3f, 0f, 0f);
        byte[] cubicTimeBytes = FloatBytes(0f, 1f);
        // Per key: in tangent, value, out tangent. Key 0 is the identity, key 1 a half turn about Z.
        byte[] cubicValueBytes = FloatBytes(
            0f, 0f, 0f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0.5f, 0f,
            0f, 0f, 0.5f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 0f);

        var buffer = new MemoryStream();
        int positionOffset = AppendToBuffer(buffer, positionBytes);
        int indexOffset = AppendToBuffer(buffer, indexBytes);
        int stepTimeOffset = AppendToBuffer(buffer, stepTimeBytes);
        int stepValueOffset = AppendToBuffer(buffer, stepValueBytes);
        int cubicTimeOffset = AppendToBuffer(buffer, cubicTimeBytes);
        int cubicValueOffset = AppendToBuffer(buffer, cubicValueBytes);
        string encodedBuffer = Convert.ToBase64String(buffer.ToArray());

        string animation = cubic
            ? """
            {
              "name": "CubicTurn",
              "channels": [ { "sampler": 0, "target": { "node": 0, "path": "rotation" } } ],
              "samplers": [ { "input": 4, "output": 5, "interpolation": "CUBICSPLINE" } ]
            },
            {
              "name": "CubicTurnAgain",
              "channels": [ { "sampler": 0, "target": { "node": 0, "path": "rotation" } } ],
              "samplers": [ { "input": 4, "output": 5, "interpolation": "CUBICSPLINE" } ]
            }
            """
            : """
            {
              "name": "StepMove",
              "channels": [ { "sampler": 0, "target": { "node": 0, "path": "translation" } } ],
              "samplers": [ { "input": 2, "output": 3, "interpolation": "STEP" } ]
            }
            """;

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "Mover" } ],
          "meshes": [
            { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1 } ] }
          ],
          "animations": [ {{animation}} ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": {{buffer.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": {{positionOffset}}, "byteLength": {{positionBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{indexOffset}}, "byteLength": {{indexBytes.Length}}, "target": 34963 },
            { "buffer": 0, "byteOffset": {{stepTimeOffset}}, "byteLength": {{stepTimeBytes.Length}} },
            { "buffer": 0, "byteOffset": {{stepValueOffset}}, "byteLength": {{stepValueBytes.Length}} },
            { "buffer": 0, "byteOffset": {{cubicTimeOffset}}, "byteLength": {{cubicTimeBytes.Length}} },
            { "buffer": 0, "byteOffset": {{cubicValueOffset}}, "byteLength": {{cubicValueBytes.Length}} }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            { "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR", "max": [ 2 ], "min": [ 0 ] },
            { "bufferView": 2, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "SCALAR", "max": [ 2.0 ], "min": [ 0.0 ] },
            { "bufferView": 3, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3" },
            { "bufferView": 4, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "SCALAR", "max": [ 1.0 ], "min": [ 0.0 ] },
            { "bufferView": 5, "byteOffset": 0, "componentType": 5126, "count": 6, "type": "VEC4" }
          ]
        }
        """;

        string gltfPath = Path.Combine(directory, "step_or_cubic.gltf");
        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    /// <summary>
    /// Two bones (BoneA at the origin, BoneB at x = 2) and one mesh of two single-triangle parts:
    /// PartA is bound to BoneA only, PartB to BoneB only, each vertex with weight 1. The skin lists
    /// its joints as [BoneB, BoneA], the reverse of the node order, so the reader's joint to palette
    /// translation is exercised. The animation "TurnB" turns BoneB 180 degrees about Z in one second.
    /// </summary>
    private static string CreateRigidPartsSkinGltfProbe()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        // PartA: (0,0,0), (1,0,0), (0,1,0). PartB: (2,0,0), (3,0,0), (2,1,0).
        byte[] positionBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f, 2f, 0f, 0f, 3f, 0f, 0f, 2f, 1f, 0f);
        // Local joint indices into the skin joints [BoneB, BoneA]: PartA uses 1, PartB uses 0.
        byte[] jointBytes =
        [
            1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        ];
        float[] weights = new float[6 * 4];
        for (int vertex = 0; vertex < 6; vertex++)
        {
            weights[vertex * 4] = 1f;
        }

        byte[] indexBytes = [0, 0, 1, 0, 2, 0, 0, 0];
        // Inverse bind matrices in skin joint order: BoneB (translation -2 on X), BoneA (identity).
        byte[] inverseBindBytes = FloatBytes(
            1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, -2f, 0f, 0f, 1f,
            1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 0f, 1f);
        byte[] animationTimeBytes = FloatBytes(0f, 1f);
        // Rotation about Z: identity, then 180 degrees (0, 0, 1, 0).
        byte[] animationRotationBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, 0f, 1f, 0f);

        var buffer = new MemoryStream();
        int positionOffset = AppendToBuffer(buffer, positionBytes);
        int jointOffset = AppendToBuffer(buffer, jointBytes);
        int weightOffset = AppendToBuffer(buffer, FloatBytes(weights));
        int indexOffset = AppendToBuffer(buffer, indexBytes);
        int inverseBindOffset = AppendToBuffer(buffer, inverseBindBytes);
        int timeOffset = AppendToBuffer(buffer, animationTimeBytes);
        int rotationOffset = AppendToBuffer(buffer, animationRotationBytes);
        string encodedBuffer = Convert.ToBase64String(buffer.ToArray());

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0, 3 ] } ],
          "nodes": [
            { "name": "Root", "children": [ 1, 2 ] },
            { "name": "BoneA" },
            { "name": "BoneB", "translation": [ 2.0, 0.0, 0.0 ] },
            { "name": "SkinnedNode", "mesh": 0, "skin": 0 }
          ],
          "skins": [ { "joints": [ 2, 1 ], "inverseBindMatrices": 7 } ],
          "meshes": [
            {
              "name": "Parts",
              "primitives": [
                { "attributes": { "POSITION": 0, "JOINTS_0": 2, "WEIGHTS_0": 4 }, "indices": 6 },
                { "attributes": { "POSITION": 1, "JOINTS_0": 3, "WEIGHTS_0": 5 }, "indices": 6 }
              ]
            }
          ],
          "animations": [
            {
              "name": "TurnB",
              "channels": [ { "sampler": 0, "target": { "node": 2, "path": "rotation" } } ],
              "samplers": [ { "input": 8, "output": 9, "interpolation": "LINEAR" } ]
            }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": {{buffer.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": {{positionOffset}}, "byteLength": {{positionBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{jointOffset}}, "byteLength": {{jointBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{weightOffset}}, "byteLength": {{weights.Length * sizeof(float)}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{indexOffset}}, "byteLength": 6, "target": 34963 },
            { "buffer": 0, "byteOffset": {{inverseBindOffset}}, "byteLength": {{inverseBindBytes.Length}} },
            { "buffer": 0, "byteOffset": {{timeOffset}}, "byteLength": {{animationTimeBytes.Length}} },
            { "buffer": 0, "byteOffset": {{rotationOffset}}, "byteLength": {{animationRotationBytes.Length}} }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            {
              "bufferView": 0, "byteOffset": 36, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 3.0, 1.0, 0.0 ], "min": [ 2.0, 0.0, 0.0 ]
            },
            { "bufferView": 1, "byteOffset": 0, "componentType": 5121, "count": 3, "type": "VEC4" },
            { "bufferView": 1, "byteOffset": 12, "componentType": 5121, "count": 3, "type": "VEC4" },
            { "bufferView": 2, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC4" },
            { "bufferView": 2, "byteOffset": 48, "componentType": 5126, "count": 3, "type": "VEC4" },
            { "bufferView": 3, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR", "max": [ 2 ], "min": [ 0 ] },
            { "bufferView": 4, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "MAT4" },
            { "bufferView": 5, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "SCALAR", "max": [ 1.0 ], "min": [ 0.0 ] },
            { "bufferView": 6, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "VEC4" }
          ]
        }
        """;

        string gltfPath = Path.Combine(directory, "rigid_parts.gltf");
        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    /// <summary>
    /// ADR-0291: a triangle on node 0, which has no name, with three children: node 1 named "node-2" (the name node 2 would
    /// get), node 2 with no name and node 3 named with spaces only. The animation "MoveUnnamed" moves node 2 with a STEP
    /// translation channel.
    /// </summary>
    private static string CreateUnnamedNodesGltfProbe()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] positionBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f, 0f);
        byte[] indexBytes = [0, 0, 1, 0, 2, 0];
        byte[] timeBytes = FloatBytes(0f, 1f);
        byte[] valueBytes = FloatBytes(0f, 0f, 0f, 1f, 0f, 0f);

        var buffer = new MemoryStream();
        int positionOffset = AppendToBuffer(buffer, positionBytes);
        int indexOffset = AppendToBuffer(buffer, indexBytes);
        int timeOffset = AppendToBuffer(buffer, timeBytes);
        int valueOffset = AppendToBuffer(buffer, valueBytes);
        string encodedBuffer = Convert.ToBase64String(buffer.ToArray());

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [
            { "mesh": 0, "children": [ 1, 2, 3 ] },
            { "name": "node-2" },
            { },
            { "name": "   " }
          ],
          "meshes": [
            { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1 } ] }
          ],
          "animations": [
            {
              "name": "MoveUnnamed",
              "channels": [ { "sampler": 0, "target": { "node": 2, "path": "translation" } } ],
              "samplers": [ { "input": 2, "output": 3, "interpolation": "STEP" } ]
            }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": {{buffer.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": {{positionOffset}}, "byteLength": {{positionBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{indexOffset}}, "byteLength": {{indexBytes.Length}}, "target": 34963 },
            { "buffer": 0, "byteOffset": {{timeOffset}}, "byteLength": {{timeBytes.Length}} },
            { "buffer": 0, "byteOffset": {{valueOffset}}, "byteLength": {{valueBytes.Length}} }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            { "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR", "max": [ 2 ], "min": [ 0 ] },
            { "bufferView": 2, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "SCALAR", "max": [ 1.0 ], "min": [ 0.0 ] },
            { "bufferView": 3, "byteOffset": 0, "componentType": 5126, "count": 2, "type": "VEC3" }
          ]
        }
        """;

        string gltfPath = Path.Combine(directory, "unnamed_nodes.gltf");
        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    private static int AppendToBuffer(MemoryStream buffer, byte[] data)
    {
        while (buffer.Length % 4 != 0)
        {
            buffer.WriteByte(0);
        }

        int offset = (int)buffer.Length;
        buffer.Write(data);
        return offset;
    }

    [Fact]
    public void LoadAsset_WithMoreJointsThanThePalette_NamesTheFileTheCountAndTheLimit()
    {
        string modelPath = CreateJointChainGltfProbe(128);
        var logger = new CapturingLogger();
        Logs.AddLogger(logger);
        try
        {
            Assert.Null(new GltfRiggedModelReader().LoadAsset(modelPath));

            string error = Assert.Single(logger.Errors);
            Assert.Contains(modelPath, error);
            Assert.Contains("128 joints", error);
            Assert.Contains("127", error);
        }
        finally
        {
            Logs.RemoveLogger(logger);
            DeleteProbeDirectory(modelPath);
        }
    }

    [Fact]
    public void LoadAsset_WithAsManyJointsAsThePaletteHolds_Loads()
    {
        string modelPath = CreateJointChainGltfProbe(127);
        try
        {
            var model = new GltfRiggedModelReader().LoadAsset(modelPath);

            Assert.NotNull(model);
            Assert.Equal(128, model.FlatListToBoneNodes.Count);
        }
        finally
        {
            DeleteProbeDirectory(modelPath);
        }
    }

    // A chain of nodes, all joints of one skin.
    private static string CreateJointChainGltfProbe(int jointCount)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string gltfPath = Path.Combine(directory, "joints.gltf");

        var nodes = Enumerable.Range(0, jointCount).Select(index => index == jointCount - 1
            ? $$"""{ "name": "Joint{{index}}" }"""
            : $$"""{ "name": "Joint{{index}}", "children": [ {{index + 1}} ] }""");
        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ {{string.Join(",", nodes)}} ],
          "skins": [ { "joints": [ {{string.Join(",", Enumerable.Range(0, jointCount))}} ] } ]
        }
        """;

        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    private static void DeleteProbeDirectory(string modelPath)
    {
        string? directory = Path.GetDirectoryName(modelPath);
        if (!string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string CreateMinimalGltfProbe(byte[]? triangle = null)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] buffer = triangle ?? CreateTriangleBuffer();
        string encodedBuffer = Convert.ToBase64String(buffer);
        string gltfPath = Path.Combine(directory, "rig.gltf");

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "MeshNode" } ],
          "meshes": [
            {
              "primitives": [
                { "attributes": { "POSITION": 0 }, "indices": 1, "material": 0 }
              ]
            }
          ],
          "materials": [
            {
              "name": "Probe",
              "pbrMetallicRoughness": {
                "baseColorFactor": [ 1.0, 1.0, 1.0, 1.0 ],
                "roughnessFactor": 0.5
              }
            }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": 42 }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": 36, "target": 34962 },
            { "buffer": 0, "byteOffset": 36, "byteLength": 6, "target": 34963 }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            {
              "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR",
              "max": [ 2 ], "min": [ 0 ]
            }
          ]
        }
        """;

        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    private static string CreateBlendModeGltfProbe(string alphaMode, string extras)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        string encodedBuffer = Convert.ToBase64String(CreateTriangleBuffer());
        string gltfPath = Path.Combine(directory, "blend_mode.gltf");

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "MeshNode" } ],
          "meshes": [ { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 0 } ] } ],
          "materials": [ { {{extras}} "name": "BlendProbe", "alphaMode": "{{alphaMode}}" } ],
          "buffers": [ { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": 42 } ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": 36, "target": 34962 },
            { "buffer": 0, "byteOffset": 36, "byteLength": 6, "target": 34963 }
          ],
          "accessors": [
            {
              "bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            { "bufferView": 1, "componentType": 5123, "count": 3, "type": "SCALAR", "max": [ 2 ], "min": [ 0 ] }
          ]
        }
        """;

        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    private static byte[] CreateTriangleBuffer(float[]? corners = null)
    {
        byte[] buffer = new byte[42];
        float[] positions = corners ?? [0.0f, 0.0f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f, 1.0f, 0.0f];
        ushort[] indices = [0, 1, 2];

        for (int i = 0; i < positions.Length; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(positions[i]), 0, buffer, i * sizeof(float), sizeof(float));
        }

        for (int i = 0; i < indices.Length; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(indices[i]), 0, buffer, 36 + (i * sizeof(ushort)), sizeof(ushort));
        }

        return buffer;
    }

    /// <summary>
    /// A unit cube (8 shared vertices, 12 CCW/outward-winding glTF triangles) centered on the
    /// origin. Optionally omits NORMAL to probe the reader's generated-normal fallback.
    /// </summary>
    private static string CreateCubeGltfProbe(bool includeNormals)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] positionBytes = CreateCubePositionBytes();
        byte[] indexBytes = CreateCubeIndexBytes();
        byte[] buffer = new byte[positionBytes.Length + indexBytes.Length];
        Buffer.BlockCopy(positionBytes, 0, buffer, 0, positionBytes.Length);
        Buffer.BlockCopy(indexBytes, 0, buffer, positionBytes.Length, indexBytes.Length);

        string encodedBuffer = Convert.ToBase64String(buffer);
        string gltfPath = Path.Combine(directory, "cube.gltf");

        string normalAttribute = includeNormals ? ", \"NORMAL\": 2" : string.Empty;
        string normalAccessor = includeNormals
            ? """
            ,
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 8, "type": "VEC3"
            }
            """
            : string.Empty;

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "CubeNode" } ],
          "meshes": [
            {
              "primitives": [
                { "attributes": { "POSITION": 0{{normalAttribute}} }, "indices": 1 }
              ]
            }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": {{buffer.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": {{positionBytes.Length}}, "target": 34962 },
            { "buffer": 0, "byteOffset": {{positionBytes.Length}}, "byteLength": {{indexBytes.Length}}, "target": 34963 }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 8, "type": "VEC3",
              "max": [ 1.0, 1.0, 1.0 ], "min": [ -1.0, -1.0, -1.0 ]
            },
            {
              "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 36, "type": "SCALAR",
              "max": [ 7 ], "min": [ 0 ]
            }{{normalAccessor}}
          ]
        }
        """;

        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    private static byte[] CreateCubePositionBytes()
    {
        float[] positions =
        [
            -1f, -1f, -1f,
             1f, -1f, -1f,
             1f,  1f, -1f,
            -1f,  1f, -1f,
            -1f, -1f,  1f,
             1f, -1f,  1f,
             1f,  1f,  1f,
            -1f,  1f,  1f,
        ];

        byte[] buffer = new byte[positions.Length * sizeof(float)];
        for (int i = 0; i < positions.Length; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(positions[i]), 0, buffer, i * sizeof(float), sizeof(float));
        }

        return buffer;
    }

    private static byte[] CreateCubeIndexBytes()
    {
        // Outward-facing (CCW as seen from outside), matching glTF's default front-face winding.
        ushort[] indices =
        [
            0, 3, 2, 0, 2, 1, // -Z
            4, 5, 6, 4, 6, 7, // +Z
            0, 7, 3, 0, 4, 7, // -X
            1, 2, 6, 1, 6, 5, // +X
            0, 1, 5, 0, 5, 4, // -Y
            3, 6, 2, 3, 7, 6, // +Y
        ];

        byte[] buffer = new byte[indices.Length * sizeof(ushort)];
        for (int i = 0; i < indices.Length; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(indices[i]), 0, buffer, i * sizeof(ushort), sizeof(ushort));
        }

        return buffer;
    }

    private static string CreateTriangleWithExplicitNormalGltfProbe()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        float[] positions = [0.0f, 0.0f, 0.0f, 1.0f, 0.0f, 0.0f, 0.0f, 1.0f, 0.0f];
        ushort[] indices = [0, 1, 2];
        float[] normals = [0f, 0f, -1f, 0f, 0f, -1f, 0f, 0f, -1f];

        byte[] buffer = new byte[(positions.Length + normals.Length) * sizeof(float) + indices.Length * sizeof(ushort)];
        int offset = 0;
        foreach (var value in positions)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(value), 0, buffer, offset, sizeof(float));
            offset += sizeof(float);
        }
        int indicesOffset = offset;
        foreach (var value in indices)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(value), 0, buffer, offset, sizeof(ushort));
            offset += sizeof(ushort);
        }
        int normalsOffset = offset;
        foreach (var value in normals)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(value), 0, buffer, offset, sizeof(float));
            offset += sizeof(float);
        }

        string encodedBuffer = Convert.ToBase64String(buffer);
        string gltfPath = Path.Combine(directory, "triangle_with_normal.gltf");

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "MeshNode" } ],
          "meshes": [
            {
              "primitives": [
                { "attributes": { "POSITION": 0, "NORMAL": 2 }, "indices": 1 }
              ]
            }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": {{buffer.Length}} }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": 36, "target": 34962 },
            { "buffer": 0, "byteOffset": {{indicesOffset}}, "byteLength": 6, "target": 34963 },
            { "buffer": 0, "byteOffset": {{normalsOffset}}, "byteLength": 36, "target": 34962 }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            {
              "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR",
              "max": [ 2 ], "min": [ 0 ]
            },
            {
              "bufferView": 2, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 0.0, 0.0, -1.0 ], "min": [ 0.0, 0.0, -1.0 ]
            }
          ]
        }
        """;

        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    private static string CreateQuantizedGltfProbe()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] buffer = new byte[56];
        short[] positions = [0, 0, 0, 0, short.MaxValue, 0, 0, 0, 0, short.MaxValue, 0, 0];
        ushort[] indices = [0, 1, 2];
        byte[] normals = [0, 0, 127, 0, 0, 0, 127, 0, 0, 0, 127, 0];
        ushort[] coordinates = [0, 0, ushort.MaxValue, 0, 0, ushort.MaxValue];
        Buffer.BlockCopy(positions, 0, buffer, 0, 24);
        Buffer.BlockCopy(indices, 0, buffer, 24, 6);
        Buffer.BlockCopy(normals, 0, buffer, 32, 12);
        Buffer.BlockCopy(coordinates, 0, buffer, 44, 12);
        string encodedBuffer = Convert.ToBase64String(buffer);
        string modelPath = Path.Combine(directory, "quantized.gltf");
        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "extensionsUsed": [ "KHR_mesh_quantization" ],
          "extensionsRequired": [ "KHR_mesh_quantization" ],
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "Quantized" } ],
          "meshes": [ { "primitives": [
            { "attributes": { "POSITION": 0, "NORMAL": 2, "TEXCOORD_0": 3 }, "indices": 1 }
          ] } ],
          "buffers": [ { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": 56 } ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": 24, "byteStride": 8, "target": 34962 },
            { "buffer": 0, "byteOffset": 24, "byteLength": 6, "target": 34963 },
            { "buffer": 0, "byteOffset": 32, "byteLength": 12, "byteStride": 4, "target": 34962 },
            { "buffer": 0, "byteOffset": 44, "byteLength": 12, "target": 34962 }
          ],
          "accessors": [
            { "bufferView": 0, "componentType": 5122, "normalized": true, "count": 3, "type": "VEC3",
              "max": [ 32767, 32767, 0 ], "min": [ 0, 0, 0 ] },
            { "bufferView": 1, "componentType": 5123, "count": 3, "type": "SCALAR" },
            { "bufferView": 2, "componentType": 5120, "normalized": true, "count": 3, "type": "VEC3" },
            { "bufferView": 3, "componentType": 5123, "normalized": true, "count": 3, "type": "VEC2" }
          ]
        }
        """;
        File.WriteAllText(modelPath, json);
        return modelPath;
    }

    private static string CreatePbrMaterialGltfProbe(
        string roughness = "0.3",
        string requiredExtension = null,
        bool clearCoatTexture = false,
        int normalTextureIndex = 2,
        int normalImageIndex = 1,
        int normalSamplerIndex = 1,
        bool useWebpFallback = false,
        bool omitCoreFallback = false,
        string image0DataUri = null)
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] buffer = new byte[92];
        Buffer.BlockCopy(CreateTriangleBuffer(), 0, buffer, 0, 42);
        Buffer.BlockCopy(FloatBytes(0, 0, 1, 0, 0, 1), 0, buffer, 44, 24);
        Buffer.BlockCopy(FloatBytes(1, 0, 0, 0, 1, 1), 0, buffer, 68, 24);
        string encodedBuffer = Convert.ToBase64String(buffer);
        string gltfPath = Path.Combine(directory, "pbr_materials.gltf");
        string additionalExtension = requiredExtension is null or "KHR_materials_specular" or "KHR_materials_clearcoat"
            ? string.Empty
            : $", \"{requiredExtension}\"";
        if (useWebpFallback)
        {
            additionalExtension += ", \"EXT_texture_webp\"";
        }
        string requiredField = requiredExtension == null ? string.Empty : $"\"extensionsRequired\": [ \"{requiredExtension}\" ],";
        string extensionFields = $"\"extensionsUsed\": [ \"KHR_materials_specular\", \"KHR_materials_clearcoat\"{additionalExtension} ], {requiredField}";
        string clearCoatTextureField = clearCoatTexture ? ", \"clearcoatTexture\": { \"index\": 0 }" : string.Empty;
        string textureExtension = useWebpFallback ? ", \"extensions\": { \"EXT_texture_webp\": { \"source\": 2 } }" : string.Empty;
        string coreTextureSource = omitCoreFallback ? string.Empty : ", \"source\": 0";
        string webpImage = useWebpFallback ? $", {{ \"uri\": \"{TinyWebpDataUri}\" }}" : string.Empty;
        image0DataUri ??= TinyPngDataUri;

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          {{extensionFields}}
          "scene": 0,
          "scenes": [ { "nodes": [ 0 ] } ],
          "nodes": [ { "mesh": 0, "name": "PbrNode" } ],
          "meshes": [
            { "name": "PbrMesh", "primitives": [
              { "attributes": { "POSITION": 0, "TEXCOORD_0": 2, "TEXCOORD_1": 3 }, "indices": 1, "material": 0 },
              { "attributes": { "POSITION": 0, "TEXCOORD_0": 2, "TEXCOORD_1": 3 }, "indices": 1, "material": 0 },
              { "attributes": { "POSITION": 0 }, "indices": 1, "material": 1 },
              { "attributes": { "POSITION": 0 }, "indices": 1, "material": 2 },
              { "attributes": { "POSITION": 0 }, "indices": 1 }
            ] }
          ],
          "materials": [
            {
              "name": "PbrBlend",
              "alphaMode": "BLEND",
              "doubleSided": true,
              "pbrMetallicRoughness": {
                "baseColorFactor": [ 0.2, 0.4, 0.6, 0.35 ],
                "baseColorTexture": { "index": 0, "texCoord": 1 },
                "metallicFactor": 0.75,
                "roughnessFactor": {{roughness}},
                "metallicRoughnessTexture": { "index": 1, "texCoord": 0 }
              },
              "normalTexture": { "index": {{normalTextureIndex}}, "texCoord": 1, "scale": 0.4 },
              "occlusionTexture": { "index": 0, "texCoord": 0, "strength": 0.65 },
              "emissiveTexture": { "index": 0, "texCoord": 1 },
              "emissiveFactor": [ 0.125, 0.5, 0.75 ],
              "extensions": {
                "KHR_materials_specular": {
                  "specularFactor": 0.6,
                  "specularTexture": { "index": 1, "texCoord": 1 },
                  "specularColorFactor": [ 1.5, 0.4, 2.25 ],
                  "specularColorTexture": { "index": 0, "texCoord": 0 }
                },
                "KHR_materials_clearcoat": { "clearcoatFactor": 0.35, "clearcoatRoughnessFactor": 0.2{{clearCoatTextureField}} }
              }
            },
            { "name": "Default" },
            { "name": "Masked", "alphaMode": "MASK", "alphaCutoff": 0.25,
              "extensions": { "KHR_materials_specular": {} } }
          ],
          "textures": [
            { "sampler": 0, "source": 0 },
            { "sampler": 1{{coreTextureSource}}{{textureExtension}} },
            { "sampler": {{normalSamplerIndex}}, "source": {{normalImageIndex}} }
          ],
          "samplers": [
            { "magFilter": 9728, "minFilter": 9987, "wrapS": 33071, "wrapT": 33648 },
            { "magFilter": 9729, "minFilter": 9728 }
          ],
          "images": [
            { "uri": "{{image0DataUri}}" },
            { "uri": "{{TinyPngDataUri}}" }{{webpImage}}
          ],
          "buffers": [ { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": 92 } ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": 36, "target": 34962 },
            { "buffer": 0, "byteOffset": 36, "byteLength": 6, "target": 34963 },
            { "buffer": 0, "byteOffset": 44, "byteLength": 24, "target": 34962 },
            { "buffer": 0, "byteOffset": 68, "byteLength": 24, "target": 34962 }
          ],
          "accessors": [
            {
              "bufferView": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            { "bufferView": 1, "componentType": 5123, "count": 3, "type": "SCALAR" },
            { "bufferView": 2, "componentType": 5126, "count": 3, "type": "VEC2" },
            { "bufferView": 3, "componentType": 5126, "count": 3, "type": "VEC2" }
          ]
        }
        """;

        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }

    /// <summary>
    /// Three single-triangle meshes sharing one triangle buffer, each pointing at a different
    /// material so <see cref="Framework.Rendering.Models.RiggedModel.RiggedModelMesh.IsDoubleSided"/>,
    /// <c>AlphaCutoff</c> and <c>UseNearestFiltering</c> can be checked per combination.
    /// </summary>
    private static string CreateMaterialFlagsGltfProbe()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);

        byte[] buffer = CreateTriangleBuffer();
        string encodedBuffer = Convert.ToBase64String(buffer);
        string gltfPath = Path.Combine(directory, "material_flags.gltf");

        string json = $$"""
        {
          "asset": { "version": "2.0" },
          "scene": 0,
          "scenes": [ { "nodes": [ 0, 1, 2 ] } ],
          "nodes": [
            { "mesh": 0, "name": "MaskedDoubleSidedNearestNode" },
            { "mesh": 1, "name": "OpaqueSingleSidedNode" },
            { "mesh": 2, "name": "LinearFilteredNode" }
          ],
          "meshes": [
            { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 0 } ] },
            { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 1 } ] },
            { "primitives": [ { "attributes": { "POSITION": 0 }, "indices": 1, "material": 2 } ] }
          ],
          "materials": [
            {
              "name": "MaskedDoubleSidedNearest",
              "doubleSided": true,
              "alphaMode": "MASK",
              "alphaCutoff": 0.5,
              "pbrMetallicRoughness": { "baseColorTexture": { "index": 0 } }
            },
            {
              "name": "OpaqueSingleSided"
            },
            {
              "name": "LinearFiltered",
              "pbrMetallicRoughness": { "baseColorTexture": { "index": 1 } }
            }
          ],
          "textures": [
            { "sampler": 0, "source": 0 },
            { "sampler": 1, "source": 0 }
          ],
          "samplers": [
            { "magFilter": 9728, "minFilter": 9728 },
            { "magFilter": 9729, "minFilter": 9729 }
          ],
          "images": [
            { "uri": "{{TinyPngDataUri}}" }
          ],
          "buffers": [
            { "uri": "data:application/octet-stream;base64,{{encodedBuffer}}", "byteLength": 42 }
          ],
          "bufferViews": [
            { "buffer": 0, "byteOffset": 0, "byteLength": 36, "target": 34962 },
            { "buffer": 0, "byteOffset": 36, "byteLength": 6, "target": 34963 }
          ],
          "accessors": [
            {
              "bufferView": 0, "byteOffset": 0, "componentType": 5126, "count": 3, "type": "VEC3",
              "max": [ 1.0, 1.0, 0.0 ], "min": [ 0.0, 0.0, 0.0 ]
            },
            {
              "bufferView": 1, "byteOffset": 0, "componentType": 5123, "count": 3, "type": "SCALAR",
              "max": [ 2 ], "min": [ 0 ]
            }
          ]
        }
        """;

        File.WriteAllText(gltfPath, json);
        return gltfPath;
    }
}
