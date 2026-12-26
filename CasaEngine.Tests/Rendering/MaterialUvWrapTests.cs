using CasaEngine.EditorServices.Materials;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Serialization;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The wrap of the texture coordinates inside a sub-rectangle of the textures (ADR-0325): its properties, its activation, its
/// bounds half a texel inside, the reduction of the scroll modulo its size and the transform it gives (the shader side is in
/// <see cref="SceneDepthPrepassGpuTests"/>).
/// </summary>
public class MaterialUvWrapTests
{
    private static readonly string[] DefinitionIds = { "lit-diffuse", "unlit-texture", "lit-pbr" };

    [Theory]
    [InlineData("lit-diffuse")]
    [InlineData("unlit-texture")]
    [InlineData("lit-pbr")]
    public void Definition_DeclaresTheTwoCornersWithAZeroDefaultAndNoSlotOverride(string definitionId)
    {
        var definition = MaterialDefinitionRegistry.GetRequiredById(definitionId);

        foreach (var key in new[] { "uv_wrap_rect_min", "uv_wrap_rect_max" })
        {
            var property = definition.GetRequiredProperty(key);
            Assert.Equal(MaterialPropertyType.Vector2, property.ValueType);
            Assert.Equal(MaterialPropertyGroup.Textures, property.Group);
            Assert.Equal(Vector2.Zero, property.GetDefaultValue<Vector2>());
            Assert.False(property.Flags.HasFlag(MaterialPropertyFlags.SupportsOverrides));
        }
    }

    [Fact]
    public void Compile_WithoutTheCorners_DoesNotWrap_AndReadsThemWhenPresent()
    {
        foreach (var definitionId in DefinitionIds)
        {
            var plain = new MaterialCompiler().CompileRuntimeMaterial(new MaterialAsset(definitionId), new AssetContentManager());
            Assert.False(plain.HasUvWrapRect);
            Assert.False(plain.GetUvTransform(12.0).Wraps);
            Assert.Equal(Vector4.Zero, plain.GetUvTransform(12.0).WrapRect);

            var asset = new MaterialAsset(definitionId);
            asset.SetPropertyValue("uv_wrap_rect_min", MaterialValue.FromVector2(new Vector2(0.5f, 0.25f)));
            asset.SetPropertyValue("uv_wrap_rect_max", MaterialValue.FromVector2(new Vector2(0.75f, 0.5f)));
            var material = new MaterialCompiler().CompileRuntimeMaterial(asset, new AssetContentManager());

            Assert.Equal(new Vector2(0.5f, 0.25f), material.UvWrapRectMin);
            Assert.Equal(new Vector2(0.75f, 0.5f), material.UvWrapRectMax);
            Assert.True(material.HasUvWrapRect);
        }
    }

    [Fact]
    public void Save_OfAMaterialWithoutTheCorners_WritesNoWrapKey_AndARoundTripKeepsThem()
    {
        var plainNode = new JObject();
        MaterialAssetJsonWriter.Save(new MaterialAsset("lit-diffuse"), plainNode);
        Assert.DoesNotContain("uv_wrap", plainNode.ToString(), StringComparison.Ordinal);

        var asset = new MaterialAsset("unlit-texture");
        asset.SetPropertyValue("uv_wrap_rect_max", MaterialValue.FromVector2(new Vector2(0.5f, 1.0f)));
        var node = new JObject();
        MaterialAssetJsonWriter.Save(asset, node);

        var loaded = new MaterialAsset("unlit-texture");
        MaterialAssetJsonSerializer.Load(loaded, node);
        var material = new MaterialCompiler().CompileRuntimeMaterial(loaded, new AssetContentManager());
        Assert.Equal(new Vector2(0.5f, 1.0f), material.UvWrapRectMax);
        Assert.True(material.HasUvWrapRect);
    }

    [Theory]
    [InlineData(0.0f, 0.0f, 0.0f, 0.0f, false)]
    [InlineData(0.25f, 0.25f, 0.25f, 0.75f, false)]
    [InlineData(0.25f, 0.25f, 0.75f, 0.25f, false)]
    [InlineData(0.75f, 0.0f, 0.25f, 1.0f, false)]
    [InlineData(0.0f, 0.0f, 0.5f, 1.0f, true)]
    public void TheRectangle_IsActiveOnlyWhenTheMaximumIsGreaterOnBothAxes(float minX, float minY, float maxX, float maxY, bool active)
    {
        var material = new LitDiffuseMaterial
        {
            UvWrapRectMin = new Vector2(minX, minY),
            UvWrapRectMax = new Vector2(maxX, maxY),
        };

        Assert.Equal(active, material.HasUvWrapRect);
        Assert.Equal(active, material.GetUvTransform(1.0).Wraps);
        Assert.Equal(active, material.GetUvTransform(new Vector2(0.1f, 0.2f)).Wraps);
    }

    [Fact]
    public void Corners_ReplaceAComponentThatIsNotFiniteByZero()
    {
        var material = new LitDiffuseMaterial
        {
            UvWrapRectMin = new Vector2(float.NaN, 0.25f),
            UvWrapRectMax = new Vector2(0.5f, float.PositiveInfinity),
        };

        Assert.Equal(new Vector2(0.0f, 0.25f), material.UvWrapRectMin);
        Assert.Equal(new Vector2(0.5f, 0.0f), material.UvWrapRectMax);
        Assert.False(material.HasUvWrapRect);
    }

    [Fact]
    public void Transform_CarriesTheRectangleAndBounds_WithoutAHalfTexelWhenThereIsNoBaseTexture()
    {
        var material = new UnlitTextureMaterial
        {
            UvScale = new Vector2(2.0f, 1.0f),
            UvOffset = new Vector2(0.125f, 0.0f),
            UvWrapRectMin = new Vector2(0.5f, 0.25f),
            UvWrapRectMax = new Vector2(0.75f, 0.5f),
        };

        var transform = material.GetUvTransform(0.0);

        Assert.Equal(new Vector4(2.0f, 1.0f, 0.125f, 0.0f), transform.ScaleOffset);
        Assert.Equal(new Vector4(0.5f, 0.25f, 0.25f, 0.25f), transform.WrapRect);
        Assert.Equal(new Vector4(0.5f, 0.25f, 0.75f, 0.5f), transform.WrapClamp);
    }

    [Fact]
    public void Bounds_AreHalfATexelInside_AndAnAxisNarrowerThanOneTexelClampsToItsCentre()
    {
        var halfTexel = new Vector2(0.5f / 64.0f, 0.5f / 32.0f);

        var bounds = MaterialBase.CreateWrapClamp(new Vector2(0.5f, 0.0f), new Vector2(1.0f, 0.5f), halfTexel);
        Assert.Equal(new Vector4(0.5f + halfTexel.X, halfTexel.Y, 1.0f - halfTexel.X, 0.5f - halfTexel.Y), bounds);

        var narrow = MaterialBase.CreateWrapClamp(new Vector2(0.5f, 0.0f), new Vector2(0.5f + 0.5f / 64.0f, 0.5f), halfTexel);
        Assert.Equal(narrow.X, narrow.Z);
        Assert.Equal(0.5f + 0.25f / 64.0f, narrow.X, 6);
    }

    [Fact]
    public void Scroll_IsReducedModuloTheSizeOfTheRectangle_InDoublePrecision()
    {
        var material = new LitDiffuseMaterial
        {
            UvScrollVelocity = new Vector2(0.1f, -0.3f),
            UvWrapRectMin = new Vector2(0.5f, 0.0f),
            UvWrapRectMax = new Vector2(0.75f, 0.5f),
        };
        const double time = 1.0e7 + 0.37;

        var offset = material.GetUvTransform(time).Offset;

        double expectedX = Remainder((double)0.1f * time, 0.25);
        double expectedY = Remainder((double)-0.3f * time, 0.5);
        Assert.InRange(offset.X, 0.0f, 0.25f);
        Assert.InRange(offset.Y, 0.0f, 0.5f);
        Assert.True(offset.X < 0.25f && offset.Y < 0.5f);
        Assert.Equal(expectedX, offset.X, 4);
        Assert.Equal(expectedY, offset.Y, 4);

        static double Remainder(double value, double period) => value - Math.Floor(value / period) * period;
    }

    [Theory]
    [InlineData(1.0f, 0.3, 0.25f, 0.05f)]
    [InlineData(-1.0f, 0.1, 0.25f, 0.15f)]
    [InlineData(0.0f, 5.0, 0.25f, 0.0f)]
    [InlineData(1.0f, double.PositiveInfinity, 0.25f, 0.0f)]
    public void ReduceScroll_WithAPeriod_StaysInTheHalfOpenPeriod(float velocity, double time, float period, float expected)
    {
        float reduced = MaterialBase.ReduceScroll(velocity, time, period);

        Assert.Equal(expected, reduced, 5);
        Assert.True(reduced >= 0.0f && reduced < period);
    }

    [Fact]
    public void AnOffsetSetByTheGame_KeepsTheRectangleOfTheMaterial()
    {
        var material = new LitPbrMaterial
        {
            UvWrapRectMin = new Vector2(0.0f, 0.5f),
            UvWrapRectMax = new Vector2(0.5f, 1.0f),
        };
        var overrides = new MaterialUvOffsetOverrides();
        overrides.Set(1, new Vector2(3.25f, 0.0f));

        var transform = StaticMeshRendererComponent.ResolveUvTransform(material, 10.0, overrides, 1);

        Assert.Equal(new Vector2(3.25f, 0.0f), transform.Offset);
        Assert.Equal(new Vector4(0.0f, 0.5f, 0.5f, 0.5f), transform.WrapRect);
    }

    [Fact]
    public void Transforms_ThatDifferOnlyByTheirRectangle_AreNotEqual()
    {
        var plain = new MaterialUvTransform(Vector2.One, Vector2.Zero);
        var wrapped = new MaterialUvTransform(Vector2.One, Vector2.Zero, new Vector4(0.0f, 0.0f, 0.5f, 1.0f), new Vector4(0.1f, 0.1f, 0.4f, 0.9f));
        var emptyRect = new MaterialUvTransform(Vector2.One, Vector2.Zero, new Vector4(0.25f, 0.0f, 0.0f, 1.0f), new Vector4(1.0f));

        Assert.NotEqual(plain, wrapped);
        Assert.False(MaterialUvTransform.Identity.Wraps);
        Assert.Equal(Vector4.Zero, MaterialUvTransform.Identity.WrapRect);
        Assert.Equal(plain, emptyRect);
        Assert.False(emptyRect.Wraps);
    }

    [Fact]
    public void AWrappedTransform_DoesNotAllocate()
    {
        var material = new LitDiffuseMaterial
        {
            UvScrollVelocity = new Vector2(0.1f, 0.2f),
            UvWrapRectMin = new Vector2(0.5f, 0.0f),
            UvWrapRectMax = new Vector2(1.0f, 0.5f),
        };
        material.GetUvTransform(1.0);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 1000; i++)
        {
            material.GetUvTransform(i * 0.016);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}
