using CasaEngine.EditorServices.Materials;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Serialization;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The depth bias of materials (ADR-0329, D12 to D14, D28): the two fields of the material asset and their serialization, the
/// compiled states shared by equal materials, and the state each pass selects (biased for the colour pass and the scene depth
/// pre-pass, unbiased for the shadow pass and the skinned path).
/// </summary>
public class MaterialDepthBiasTests
{
    [Fact]
    public void Save_WithoutBias_WritesNeitherKey_AndAnExistingFileReadsAsNoBias()
    {
        var asset = new MaterialAsset("lit-diffuse");
        var node = new JObject();

        MaterialAssetJsonWriter.Save(asset, node);

        Assert.Null(node["depth_bias"]);
        Assert.Null(node["slope_scale_depth_bias"]);

        var reloaded = new MaterialAsset();
        MaterialAssetJsonSerializer.Load(reloaded, node);
        Assert.Equal(0f, reloaded.DepthBias);
        Assert.Equal(0f, reloaded.SlopeScaleDepthBias);

        // The serializer of the asset does not read the id and the name (the object base does): compare the rest.
        var second = new JObject();
        MaterialAssetJsonWriter.Save(reloaded, second);
        node.Remove("id");
        second.Remove("id");
        node.Remove("name");
        second.Remove("name");
        Assert.Equal(node.ToString(), second.ToString());
    }

    [Fact]
    public void SaveAndLoad_RoundTripTheTwoTerms_EachWrittenOnlyWhenNotZero()
    {
        var asset = new MaterialAsset("unlit-texture") { DepthBias = -1e-4f };
        var node = new JObject();
        MaterialAssetJsonWriter.Save(asset, node);

        Assert.Equal(-1e-4f, node["depth_bias"]!.Value<float>());
        Assert.Null(node["slope_scale_depth_bias"]);

        asset.DepthBias = 0f;
        asset.SlopeScaleDepthBias = -2f;
        node = new JObject();
        MaterialAssetJsonWriter.Save(asset, node);
        Assert.Null(node["depth_bias"]);
        Assert.Equal(-2f, node["slope_scale_depth_bias"]!.Value<float>());

        asset.DepthBias = 3e-5f;
        node = new JObject();
        MaterialAssetJsonWriter.Save(asset, node);
        var reloaded = new MaterialAsset();
        MaterialAssetJsonSerializer.Load(reloaded, node);
        Assert.Equal(3e-5f, reloaded.DepthBias);
        Assert.Equal(-2f, reloaded.SlopeScaleDepthBias);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void NonFiniteTerms_AreRefused(float value)
    {
        var asset = new MaterialAsset("lit-diffuse");
        Assert.Throws<ArgumentOutOfRangeException>(() => asset.DepthBias = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => asset.SlopeScaleDepthBias = value);

        var material = new LitDiffuseMaterial();
        Assert.Throws<ArgumentOutOfRangeException>(() => material.DepthBias = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => material.SlopeScaleDepthBias = value);
        Assert.Throws<ArgumentOutOfRangeException>(() => DepthBiasRasterizerStateCache.Get(RasterizerState.CullNone, value, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => DepthBiasRasterizerStateCache.Get(RasterizerState.CullNone, 0f, value));
    }

    [Fact]
    public void Compile_WithoutBias_KeepsThePresetForBothStates()
    {
        var asset = new MaterialAsset("lit-diffuse") { RasterizerStateName = "CullNone" };
        var compiled = new MaterialCompiler().CompileBoth(asset, new AssetContentManager());

        Assert.Same(RasterizerState.CullNone, compiled.CompiledMaterial.RasterizerState);
        Assert.Same(RasterizerState.CullNone, compiled.CompiledMaterial.DepthBiasedRasterizerState);
        Assert.Same(RasterizerState.CullNone, compiled.RuntimeMaterial.RasterizerState);
        Assert.Same(RasterizerState.CullNone, compiled.RuntimeMaterial.DepthBiasedRasterizerState);
    }

    [Fact]
    public void Compile_WithBias_GivesABiasedCopyOfThePreset_SharedByEqualMaterials()
    {
        var first = new MaterialAsset("lit-diffuse") { RasterizerStateName = "CullClockwise", DepthBias = -2.5e-5f, SlopeScaleDepthBias = -1.5f };
        var second = new MaterialAsset("lit-pbr") { RasterizerStateName = "CullClockwise", DepthBias = -2.5e-5f, SlopeScaleDepthBias = -1.5f };
        var other = new MaterialAsset("lit-diffuse") { RasterizerStateName = "CullClockwise", DepthBias = -5e-5f, SlopeScaleDepthBias = -1.5f };
        var compiler = new MaterialCompiler();

        var a = compiler.CompileBoth(first, new AssetContentManager());
        var b = compiler.CompileBoth(second, new AssetContentManager());
        var c = compiler.CompileBoth(other, new AssetContentManager());

        RasterizerState biased = a.CompiledMaterial.DepthBiasedRasterizerState;
        Assert.NotSame(RasterizerState.CullClockwise, biased);
        Assert.Equal(CullMode.CullClockwiseFace, biased.CullMode);
        Assert.Equal(RasterizerState.CullClockwise.FillMode, biased.FillMode);
        Assert.Equal(-2.5e-5f, biased.DepthBias);
        Assert.Equal(-1.5f, biased.SlopeScaleDepthBias);
        Assert.Same(biased, a.RuntimeMaterial.DepthBiasedRasterizerState);
        Assert.Same(biased, b.CompiledMaterial.DepthBiasedRasterizerState);
        Assert.NotSame(biased, c.CompiledMaterial.DepthBiasedRasterizerState);

        // The unbiased state stays the preset: the shadow pass, the skinned path and the runtime JSON name read it.
        Assert.Same(RasterizerState.CullClockwise, a.CompiledMaterial.RasterizerState);
        Assert.Same(RasterizerState.CullClockwise, a.RuntimeMaterial.RasterizerState);
        Assert.Equal("CullClockwise", a.RuntimeMaterial.GetRasterizerStateName());
    }

    [Fact]
    public void RuntimeMaterial_RecomputesItsBiasedState_WhenAStateOrATermChanges()
    {
        var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone };
        Assert.Same(RasterizerState.CullNone, material.DepthBiasedRasterizerState);

        material.DepthBias = -1e-4f;
        RasterizerState biased = material.DepthBiasedRasterizerState;
        Assert.Equal(CullMode.None, biased.CullMode);
        Assert.Equal(-1e-4f, biased.DepthBias);
        Assert.Same(biased, material.DepthBiasedRasterizerState);

        material.RasterizerState = RasterizerState.CullCounterClockwise;
        Assert.Equal(CullMode.CullCounterClockwiseFace, material.DepthBiasedRasterizerState.CullMode);

        material.DepthBias = 0f;
        Assert.Same(RasterizerState.CullCounterClockwise, material.DepthBiasedRasterizerState);

        material.RasterizerState = null;
        Assert.Same(RasterizerState.CullCounterClockwise, material.DepthBiasedRasterizerState);
    }

    [Fact]
    public void Passes_SelectTheBiasedStateForColourAndPrePass_AndTheUnbiasedOneForShadows()
    {
        var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, SlopeScaleDepthBias = -1f };
        RasterizerState biased = material.DepthBiasedRasterizerState;

        Assert.Same(biased, MaterialRasterizerStates.WithDepthBias(material, null));
        Assert.Same(RasterizerState.CullNone, MaterialRasterizerStates.WithoutDepthBias(material, null));

        var compiled = new MaterialCompiler().CompileBoth(
            new MaterialAsset("lit-diffuse") { RasterizerStateName = "CullNone", SlopeScaleDepthBias = -1f },
            new AssetContentManager()).CompiledMaterial;
        Assert.Same(compiled.DepthBiasedRasterizerState, MaterialRasterizerStates.WithDepthBias(material, compiled));
        Assert.Same(RasterizerState.CullNone, MaterialRasterizerStates.WithoutDepthBias(material, compiled));
        Assert.Same(RasterizerState.CullCounterClockwise, MaterialRasterizerStates.WithDepthBias(null, null));
    }

    [Fact]
    public void BiasedStateLookup_DoesNotAllocateOnceCreated()
    {
        var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, DepthBias = -3e-5f };
        _ = material.DepthBiasedRasterizerState;
        _ = DepthBiasRasterizerStateCache.Get(RasterizerState.CullNone, -3e-5f, 0f);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 1000; i++)
        {
            _ = MaterialRasterizerStates.WithDepthBias(material, null);
            _ = DepthBiasRasterizerStateCache.Get(RasterizerState.CullNone, -3e-5f, 0f);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}

/// <summary>The colour pass state cache on a device (ADR-0329): a render item gets the biased state, a material alone does not.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class MaterialDepthBiasGpuTests
{
    [GpuFact]
    public void RenderStateCache_AppliesTheBiasedStateToARenderItem_AndThePresetToAMaterialAlone()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            RasterizerState saved = device.RasterizerState;
            try
            {
                var material = new LitDiffuseMaterial { RasterizerState = RasterizerState.CullNone, DepthBias = -1e-4f };
                var cache = new RenderStateCache();

                cache.Apply(device, new RenderItem { Material = material });
                Assert.Same(material.DepthBiasedRasterizerState, device.RasterizerState);

                cache.ResetFrame();
                cache.Apply(device, material);
                Assert.Same(RasterizerState.CullNone, device.RasterizerState);
            }
            finally
            {
                device.RasterizerState = saved;
            }
        });
    }
}
