using CasaEngine.EditorServices.Materials;
using CasaEngine.Core.Logging;
using CasaEngine.Editor;
using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Assets;
using CasaEngine.Tests.ContentBrowser;

using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Materials.Runtime;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

[Collection(ProjectEnvironmentCollection.Name)]
public class MaterialCompilerTests
{
    [Fact]
    public void Compile_AMissingTextureThenAMissingParent_WarnsOnceForEach()
    {
        Guid textureId = Guid.NewGuid();
        Guid parentId = Guid.NewGuid();
        var materialAsset = new MaterialAsset("unlit-texture") { Name = "Broken Asset", ParentMaterialAssetId = parentId };
        materialAsset.SetPropertyValue("base_color_texture", MaterialValue.FromTextureId(textureId));
        var compiler = new MaterialCompiler();
        var recorder = new WarningRecorder();
        Logs.AddLogger(recorder);
        try
        {
            for (int i = 0; i < 3; i++)
            {
                compiler.Compile(materialAsset, new AssetContentManager());
            }
        }
        finally
        {
            Logs.RemoveLogger(recorder);
        }

        string texture = Assert.Single(recorder.Warnings, warning => warning.Contains(textureId.ToString()));
        Assert.Contains("Broken Asset", texture);
        Assert.Contains("texture", texture);
        string parent = Assert.Single(recorder.Warnings, warning => warning.Contains(parentId.ToString()));
        Assert.Contains("Broken Asset", parent);
        Assert.Contains("parent", parent);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TryLoadMaterialAsset_ADamagedFile_SaysTheFileAndTheCause(bool inspector)
    {
        string path = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N") + ".material");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{ not json");
        var recorder = new WarningRecorder();
        Logs.AddLogger(recorder);
        try
        {
            Assert.False(inspector
                ? MaterialAssetInspectorPanel.TryLoadMaterialAsset(path, out _)
                : GameEditor.TryLoadMaterialAsset(path, out _));
        }
        finally
        {
            Logs.RemoveLogger(recorder);
            File.Delete(path);
        }

        string warning = Assert.Single(recorder.Warnings, message => message.Contains(path));
        Assert.Contains("line", warning);
    }

    [Fact]
    public void Compile_LitDiffuseMaterial_UsesDefaultsAndExplicitOverrides()
    {
        var materialAsset = new MaterialAsset("lit-diffuse")
        {
            Name = "Lit Asset",
            Queue = RenderQueue.AlphaTest,
            BlendStateName = "AlphaBlend",
        };
        materialAsset.SetPropertyValue("specular_power", MaterialValue.FromFloat(24.0f));
        materialAsset.SetPropertyValue("emissive_color", MaterialValue.FromVector3(new Vector3(0.25f, 0.5f, 0.75f)));
        materialAsset.SetPropertyValue("alpha_cutoff", MaterialValue.FromFloat(0.42f));

        var compiledMaterial = new MaterialCompiler().Compile(materialAsset, new AssetContentManager());

        Assert.Equal("lit-diffuse", compiledMaterial.DefinitionId);
        Assert.Equal(materialAsset.Id, compiledMaterial.SourceAssetId);
        Assert.Equal("Lit Asset", compiledMaterial.Name);
        Assert.Equal(EffectiveShaderResolver.LitForwardShaderId, compiledMaterial.EffectiveShader.ShaderId);
        Assert.Equal(
            ShaderFeature.Emissive |
            ShaderFeature.AlphaTest,
            compiledMaterial.Features);
        Assert.Same(BlendState.AlphaBlend, compiledMaterial.BlendState);
        Assert.True(compiledMaterial.TryGetPropertyValue("specular_power", out var specularPowerValue));
        Assert.True(specularPowerValue.TryGetFloat(out var specularPower));
        Assert.Equal(24.0f, specularPower);
        Assert.True(compiledMaterial.TryGetPropertyValue("alpha_cutoff", out var alphaCutoffValue));
        Assert.True(alphaCutoffValue.TryGetFloat(out var alphaCutoff));
        Assert.Equal(0.42f, alphaCutoff);
        Assert.True(compiledMaterial.TryGetPropertyValue("diffuse_color", out var diffuseColorValue));
        Assert.True(diffuseColorValue.TryGetColor(out var diffuseColor));
        Assert.Equal(Color.White, diffuseColor);
        Assert.True(compiledMaterial.TryGetTexture("base_color_texture", out var baseColorTexture));
        Assert.Null(baseColorTexture);
    }

    [Fact]
    public void Compile_UnlitTextureMaterial_CompilesTextureAndTransparencyFeatures()
    {
        var materialAsset = new MaterialAsset("unlit-texture")
        {
            Name = "Unlit Asset",
        };
        materialAsset.SetPropertyValue("base_color_texture", MaterialValue.FromTextureId(Guid.NewGuid()));
        materialAsset.SetPropertyValue("alpha", MaterialValue.FromFloat(0.5f));
        materialAsset.SetPropertyValue("tint_color", MaterialValue.FromColor(Color.CornflowerBlue));

        var compiledMaterial = new MaterialCompiler().Compile(materialAsset, new AssetContentManager());

        Assert.Equal(EffectiveShaderResolver.UnlitTextureShaderId, compiledMaterial.EffectiveShader.ShaderId);
        Assert.Equal(
            ShaderFeature.BasColorTexture |
            ShaderFeature.Transparent,
            compiledMaterial.Features);
        Assert.True(compiledMaterial.IsTransparent);
        Assert.Equal(RenderQueue.Transparent, compiledMaterial.Queue);
        Assert.Same(BlendState.AlphaBlend, compiledMaterial.BlendState);
        Assert.Same(DepthStencilState.DepthRead, compiledMaterial.DepthStencilState);
        Assert.True(compiledMaterial.TryGetPropertyValue("tint_color", out var tintValue));
        Assert.True(tintValue.TryGetColor(out var tintColor));
        Assert.Equal(Color.CornflowerBlue, tintColor);
        Assert.True(compiledMaterial.TryGetTexture("base_color_texture", out var baseColorTexture));
        Assert.Null(baseColorTexture);
    }

    [Fact]
    public void Compile_UnlitTextureMaterial_WithTintAlpha_InfersTransparentPipelineState()
    {
        var materialAsset = new MaterialAsset("unlit-texture")
        {
            Name = "Tint Transparent",
        };
        materialAsset.SetPropertyValue("tint_color", MaterialValue.FromColor(new Color(255, 255, 255, 96)));

        var compiledMaterial = new MaterialCompiler().Compile(materialAsset, new AssetContentManager());

        Assert.Equal(ShaderFeature.Transparent, compiledMaterial.Features);
        Assert.True(compiledMaterial.IsTransparent);
        Assert.Equal(RenderQueue.Transparent, compiledMaterial.Queue);
        Assert.Same(BlendState.AlphaBlend, compiledMaterial.BlendState);
        Assert.Same(DepthStencilState.DepthRead, compiledMaterial.DepthStencilState);
    }

    [Fact]
    public void Compile_LitDiffuseMaterial_WithDiffuseAlpha_InfersTransparentPipelineState()
    {
        var materialAsset = new MaterialAsset("lit-diffuse")
        {
            Name = "Lit Transparent",
        };
        materialAsset.SetPropertyValue("diffuse_color", MaterialValue.FromColor(new Color(255, 200, 180, 96)));

        var compiledMaterial = new MaterialCompiler().Compile(materialAsset, new AssetContentManager());

        Assert.Equal(ShaderFeature.Transparent, compiledMaterial.Features);
        Assert.True(compiledMaterial.IsTransparent);
        Assert.Equal(RenderQueue.Transparent, compiledMaterial.Queue);
        Assert.Same(BlendState.AlphaBlend, compiledMaterial.BlendState);
        Assert.Same(DepthStencilState.DepthRead, compiledMaterial.DepthStencilState);
    }

    [Fact]
    public void Compile_RemovedLegacyMultiTextureDefinition_Throws()
    {
        var exception = Assert.Throws<KeyNotFoundException>(() => new MaterialAsset("legacy-multi-texture"));
        Assert.Contains("legacy-multi-texture", exception.Message);
    }

    [Fact]
    public void CompileRuntimeMaterial_LitDiffuseMaterial_ReturnsCurrentRuntimeType()
    {
        var materialAsset = new MaterialAsset("lit-diffuse");
        materialAsset.SetPropertyValue("diffuse_color", MaterialValue.FromColor(Color.Orange));
        materialAsset.SetPropertyValue("specular_power", MaterialValue.FromFloat(12.0f));
        materialAsset.SetPropertyValue("alpha_cutoff", MaterialValue.FromFloat(0.38f));

        var runtimeMaterial = new MaterialCompiler().CompileRuntimeMaterial(materialAsset, new AssetContentManager());

        var litMaterial = Assert.IsType<LitDiffuseMaterial>(runtimeMaterial);
        Assert.Equal(Color.Orange, litMaterial.DiffuseColor);
        Assert.Equal(12.0f, litMaterial.SpecularPower);
        Assert.Equal(0.38f, litMaterial.AlphaCutoff);
    }

    [Fact]
    public void Compile_LitDiffuseMaterial_WithReflectionAndAmbient_EmitsReflectiveFeatures()
    {
        var reflectionTextureId = Guid.NewGuid();
        var materialAsset = new MaterialAsset("lit-diffuse")
        {
            Name = "Reflective Lit Asset",
        };
        materialAsset.SetPropertyValue("reflection_texture", MaterialValue.FromTextureId(reflectionTextureId));
        materialAsset.SetPropertyValue("ambient_color", MaterialValue.FromVector3(new Vector3(0.2f, 0.3f, 0.4f)));

        var compiledMaterial = new MaterialCompiler().Compile(materialAsset, new AssetContentManager());
        var runtimeMaterial = Assert.IsType<LitDiffuseMaterial>(new MaterialCompiler().CompileRuntimeMaterial(materialAsset, new AssetContentManager()));

        Assert.Equal(EffectiveShaderResolver.ReflectiveLitForwardShaderId, compiledMaterial.EffectiveShader.ShaderId);
        Assert.Equal(ShaderFeature.Reflection, compiledMaterial.Features);
        Assert.True(compiledMaterial.TryGetTexture("reflection_texture", out var reflectionTexture));
        Assert.Null(reflectionTexture);
        Assert.True(compiledMaterial.TryGetTextureBinding("reflection_texture", out var reflectionBinding));
        Assert.Equal(CompiledMaterialTextureBindingKind.TextureCube, reflectionBinding.Kind);
        Assert.Equal(reflectionTextureId, reflectionBinding.AssetId);
        Assert.Equal(new Vector3(0.2f, 0.3f, 0.4f), runtimeMaterial.AmbientColor);
        Assert.Equal(reflectionTextureId, runtimeMaterial.ReflectionCubeAssetId);
    }

    [Fact]
    public void Compile_UsesRegisteredRuntimeMaterialFactory_ForBuiltInDefinition()
    {
        var customShaderId = Guid.NewGuid();
        var materialAsset = new MaterialAsset("lit-diffuse");

        using var registration = MaterialCompiler.RegisterRuntimeMaterialFactory(
            "lit-diffuse",
            (asset, definition, effectiveValues, resolvedTextures, assetContentManager) => new LitDiffuseMaterial
            {
                Id = asset.Id,
                Name = asset.Name,
                ShaderAssetId = customShaderId,
            });

        var compiledMaterial = new MaterialCompiler().Compile(materialAsset, new AssetContentManager());

        Assert.Equal(customShaderId, compiledMaterial.EffectiveShader.ShaderId);
    }

    [Fact]
    public void Compile_LitDiffuseMaterial_ReflectionFactors_KeepTheRuntimeDefaults()
    {
        var material = (LitDiffuseMaterial)new MaterialCompiler().CompileRuntimeMaterial(new MaterialAsset("lit-diffuse"), new AssetContentManager());

        Assert.False(material.UseSceneReflectionCube);
        Assert.Equal(1.0f, material.ReflectionAddAmount);
        Assert.Equal(1.0f, material.ReflectionMultiplyBase);
        Assert.Equal(0.0f, material.ReflectionMultiplyFactor);
    }

    [Fact]
    public void Compile_LitDiffuseMaterial_ReadsTheAuthoredReflectionFactorsFromItsFile()
    {
        var node = Newtonsoft.Json.Linq.JObject.Parse("""
            {
              "id": "3e2d1c0b-9a8f-4e7d-8c6b-5a4f3e2d1c0b",
              "name": "Car Paint",
              "definition_id": "lit-diffuse",
              "properties": {
                "use_scene_reflection_cube": true,
                "reflection_add_amount": 0.0,
                "reflection_multiply_base": 0.85,
                "reflection_multiply_factor": 0.75
              }
            }
            """);
        var materialAsset = new MaterialAsset("lit-diffuse");
        CasaEngine.Framework.Materials.Serialization.MaterialAssetJsonSerializer.Load(materialAsset, node);

        var material = (LitDiffuseMaterial)new MaterialCompiler().CompileRuntimeMaterial(materialAsset, new AssetContentManager());

        Assert.True(material.UseSceneReflectionCube);
        Assert.Equal(0.0f, material.ReflectionAddAmount);
        Assert.Equal(0.85f, material.ReflectionMultiplyBase);
        Assert.Equal(0.75f, material.ReflectionMultiplyFactor);

        var saved = new Newtonsoft.Json.Linq.JObject();
        MaterialAssetJsonWriter.Save(materialAsset, saved);
        Assert.Equal(0.85f, saved["properties"]!["reflection_multiply_base"]!.Value<float>());
        Assert.True(saved["properties"]!["use_scene_reflection_cube"]!.Value<bool>());
    }
}
