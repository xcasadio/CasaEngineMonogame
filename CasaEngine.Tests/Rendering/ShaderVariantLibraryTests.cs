
using System.Runtime.CompilerServices;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

[Collection(ProjectEnvironmentCollection.Name)]
public class ShaderVariantLibraryTests
{
    [Fact]
    public void AShaderThatFailsToLoad_IsSearchedAndReportedOnce_UntilItIsInvalidated()
    {
        var shaderId = Guid.Parse("c3000000-0000-4000-8000-000000000001");
        AssetCatalog.ClearInternal();
        AssetCatalog.AddInternal(new AssetInfo(shaderId) { Name = "broken", FileName = "broken.fx" });
        var loader = new BrokenEffectLoader();
        var assetContentManager = new AssetContentManager();
        assetContentManager.RegisterAssetLoader(typeof(Effect), loader);
        using var manager = new ShaderManager(assetContentManager);
        var library = new ShaderVariantLibrary(manager);
        var key = new ShaderVariantKey(shaderId, ShaderFeature.None);
        var logger = new ErrorLogger();
        Logs.AddLogger(logger);
        try
        {
            // What the selector does at each draw: the library first, then the manager (RenderShaderSelector.Resolve).
            for (int draw = 0; draw < 3; draw++)
            {
                Assert.Null(library.Get(key));
                Assert.Null(manager.GetShader(shaderId));
            }

            Assert.Equal(1, loader.Loads);
            Assert.Equal(1, logger.Errors);

            manager.Invalidate(shaderId);
            Assert.Null(manager.GetShader(shaderId));
            Assert.Equal(2, loader.Loads);

            manager.Clear();
            Assert.Null(manager.GetShader(shaderId));
            Assert.Equal(3, loader.Loads);
        }
        finally
        {
            Logs.Close();
            AssetCatalog.ClearInternal();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AShaderThatFailedToLoad_IsFoundAgain_OnceReplacedOrCatalogued(bool cataloguedWhenItFailed)
    {
        var shaderId = Guid.Parse("c3000000-0000-4000-8000-000000000002");
        AssetCatalog.ClearInternal();
        var info = new AssetInfo(shaderId) { Name = "late", FileName = "late.fx" };
        if (cataloguedWhenItFailed)
        {
            AssetCatalog.AddInternal(info);
        }

        var assetContentManager = new AssetContentManager();
        var loader = new RepairableEffectLoader();
        assetContentManager.RegisterAssetLoader(typeof(Effect), loader);
        using var manager = new ShaderManager(assetContentManager);
        try
        {
            Assert.Null(manager.GetShader(shaderId));

            var repaired = (Effect)RuntimeHelpers.GetUninitializedObject(typeof(Effect));
            GC.SuppressFinalize(repaired);
            if (cataloguedWhenItFailed)
            {
                // What ProjectEffectSet.Apply does after the author repaired the source.
                assetContentManager.Replace(shaderId, repaired);
            }
            else
            {
                loader.Result = repaired;
                AssetCatalog.AddInternal(info);
            }

            Assert.Same(repaired, manager.GetShader(shaderId)?.Effect);
        }
        finally
        {
            AssetCatalog.ClearInternal();
        }
    }

    private sealed class RepairableEffectLoader : IAssetLoader
    {
        public Effect? Result { get; set; }

        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
            => Result ?? throw new InvalidOperationException("broken effect");

        public bool IsFileSupported(string fileName) => true;
    }

    private sealed class BrokenEffectLoader : IAssetLoader
    {
        public int Loads { get; private set; }

        public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        {
            Loads++;
            throw new InvalidOperationException("broken effect");
        }

        public bool IsFileSupported(string fileName) => true;
    }

    private sealed class ErrorLogger : ILogger
    {
        public int Errors { get; private set; }

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors++;
    }

    private sealed class FakeShader
    {
        public string? CurrentTechnique { get; set; }
    }

    [Fact]
    public void GetOrResolve_ReappliesSelection_WhenCacheHitReusesSharedShader()
    {
        var sharedShader = new FakeShader();
        var resolved = new Dictionary<ShaderVariantKey, FakeShader?>();
        var baseShaderId = Guid.NewGuid();
        var opaqueKey = new ShaderVariantKey(baseShaderId, ShaderFeature.None);
        var texturedKey = new ShaderVariantKey(baseShaderId, ShaderFeature.BasColorTexture);

        static void ApplySelection(FakeShader shader, ShaderVariantKey key)
            => shader.CurrentTechnique = ShaderVariantLibrary.BuildTechniqueName(key.Features);

        FakeShader ResolveSharedShader(ShaderVariantKey _) => sharedShader;

        var first = ShaderVariantLibrary.GetOrResolve(opaqueKey, resolved, ResolveSharedShader, ApplySelection);
        Assert.Same(sharedShader, first);
        Assert.Equal("Opaque", sharedShader.CurrentTechnique);

        var second = ShaderVariantLibrary.GetOrResolve(texturedKey, resolved, ResolveSharedShader, ApplySelection);
        Assert.Same(sharedShader, second);
        Assert.Equal("Opaque_Textured", sharedShader.CurrentTechnique);

        var third = ShaderVariantLibrary.GetOrResolve(opaqueKey, resolved, ResolveSharedShader, ApplySelection);
        Assert.Same(sharedShader, third);
        Assert.Equal("Opaque", sharedShader.CurrentTechnique);
    }

    [Fact]
    public void RequiresMaterialTechniqueSelection_OnlyOverridesCanonicalLitVariantsWhenNeeded()
    {
        var material = new LitDiffuseMaterial();
        var defaultContext = default(RenderContext);

        Assert.False(material.RequiresMaterialTechniqueSelection(
            techniqueSelectedBySelector: true,
            in defaultContext,
            ShaderFeature.BasColorTexture | ShaderFeature.VertexColor));
        Assert.False(material.RequiresMaterialTechniqueSelection(
            techniqueSelectedBySelector: true,
            in defaultContext,
            ShaderFeature.BasColorTexture | ShaderFeature.Instanced));
        Assert.True(material.RequiresMaterialTechniqueSelection(
            techniqueSelectedBySelector: true,
            in defaultContext,
            ShaderFeature.BasColorTexture | ShaderFeature.NormalMap));
        Assert.True(material.RequiresMaterialTechniqueSelection(
            techniqueSelectedBySelector: true,
            in defaultContext,
            ShaderFeature.Reflection));

        var oneLightContext = new RenderContext
        {
            Lighting = new LightingContext
            {
                ActiveDirectionalLightCount = 1,
            },
        };

        Assert.True(material.RequiresMaterialTechniqueSelection(
            techniqueSelectedBySelector: true,
            in oneLightContext,
            ShaderFeature.BasColorTexture));
        Assert.True(material.RequiresMaterialTechniqueSelection(
            techniqueSelectedBySelector: false,
            in defaultContext,
            ShaderFeature.BasColorTexture));
    }

    [Theory]
    [InlineData(ShaderFeature.VertexColor, false, "LitForward_PixelLighting_VertexColor")]
    [InlineData(ShaderFeature.BasColorTexture | ShaderFeature.VertexColor, false, "LitForward_PixelLighting_Texture_VertexColor")]
    [InlineData(ShaderFeature.VertexColor, true, "LitForward_PixelLighting_OneLight_VertexColor")]
    [InlineData(ShaderFeature.BasColorTexture | ShaderFeature.VertexColor, true, "LitForward_PixelLighting_OneLight_Texture_VertexColor")]
    public void GetTechniqueName_PreservesVertexColorForCanonicalLitVariants(ShaderFeature features, bool oneLight, string expectedTechnique)
    {
        string techniqueName = LitDiffuseMaterial.GetTechniqueName(features, oneLight, hasReflection: false);

        Assert.Equal(expectedTechnique, techniqueName);
    }

    [Theory]
    [InlineData(ShaderFeature.BasColorTexture | ShaderFeature.NormalMap | ShaderFeature.VertexColor, false, "LitForward_PixelLighting_Texture_NormalMap_VertexColor")]
    [InlineData(ShaderFeature.BasColorTexture | ShaderFeature.Reflection | ShaderFeature.VertexColor, false, "LitForward_PixelLighting_Texture_Reflection_VertexColor")]
    [InlineData(ShaderFeature.Reflection | ShaderFeature.VertexColor, false, "LitForward_PixelLighting_Reflection_VertexColor")]
    [InlineData(ShaderFeature.BasColorTexture | ShaderFeature.NormalMap | ShaderFeature.Reflection | ShaderFeature.VertexColor, true, "LitForward_PixelLighting_Texture_NormalMap_Reflection_VertexColor")]
    [InlineData(ShaderFeature.BasColorTexture | ShaderFeature.NormalMap, false, "LitForward_PixelLighting_Texture_NormalMap")]
    [InlineData(ShaderFeature.BasColorTexture | ShaderFeature.Reflection, false, "LitForward_PixelLighting_Texture_Reflection")]
    public void GetTechniqueName_TakesTheVertexColorVariantOfMaterialSpecificTechniques(ShaderFeature features, bool oneLight, string expectedTechnique)
    {
        string techniqueName = LitDiffuseMaterial.GetTechniqueName(features, oneLight, (features & ShaderFeature.Reflection) != 0);

        Assert.Equal(expectedTechnique, techniqueName);
    }
}