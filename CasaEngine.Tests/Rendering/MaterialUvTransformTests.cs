using CasaEngine.EditorServices.Materials;
using CasaEngine.Core.Time;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Serialization;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The animated texture coordinate transform of the static model materials (ADR-0324): its properties, its compilation, its
/// clock (the scaled time of the world), its reduction in double precision and the offsets set by the game per slot.
/// </summary>
public class MaterialUvTransformTests
{
    private static readonly string[] DefinitionIds = { "lit-diffuse", "unlit-texture", "lit-pbr" };

    [Theory]
    [InlineData("lit-diffuse")]
    [InlineData("unlit-texture")]
    [InlineData("lit-pbr")]
    public void Definition_DeclaresTheThreeVector2PropertiesWithIdentityDefaultsAndNoSlotOverride(string definitionId)
    {
        var definition = MaterialDefinitionRegistry.GetRequiredById(definitionId);

        AssertProperty(definition, "uv_offset", Vector2.Zero);
        AssertProperty(definition, "uv_scale", Vector2.One);
        AssertProperty(definition, "uv_scroll_velocity", Vector2.Zero);

        static void AssertProperty(MaterialDefinition definition, string key, Vector2 expectedDefault)
        {
            var property = definition.GetRequiredProperty(key);
            Assert.Equal(MaterialPropertyType.Vector2, property.ValueType);
            Assert.Equal(MaterialPropertyGroup.Textures, property.Group);
            Assert.Equal(expectedDefault, property.GetDefaultValue<Vector2>());
            Assert.False(property.Flags.HasFlag(MaterialPropertyFlags.SupportsOverrides));
        }
    }

    [Fact]
    public void Compile_WithoutTheProperties_GivesTheIdentityTransformForEveryDefinition()
    {
        foreach (var definitionId in DefinitionIds)
        {
            var material = new MaterialCompiler().CompileRuntimeMaterial(new MaterialAsset(definitionId), new AssetContentManager());

            Assert.Equal(Vector2.Zero, material.UvOffset);
            Assert.Equal(Vector2.One, material.UvScale);
            Assert.Equal(Vector2.Zero, material.UvScrollVelocity);
            Assert.Equal(MaterialUvTransform.IdentityScaleOffset, material.GetUvTransform(123.0).ScaleOffset);
        }
    }

    [Fact]
    public void Compile_ReadsTheThreePropertiesForEveryDefinition()
    {
        foreach (var definitionId in DefinitionIds)
        {
            var asset = new MaterialAsset(definitionId);
            asset.SetPropertyValue("uv_offset", MaterialValue.FromVector2(new Vector2(0.25f, -0.5f)));
            asset.SetPropertyValue("uv_scale", MaterialValue.FromVector2(new Vector2(2.0f, 3.0f)));
            asset.SetPropertyValue("uv_scroll_velocity", MaterialValue.FromVector2(new Vector2(0.1f, 0.0f)));

            var material = new MaterialCompiler().CompileRuntimeMaterial(asset, new AssetContentManager());

            Assert.Equal(new Vector2(0.25f, -0.5f), material.UvOffset);
            Assert.Equal(new Vector2(2.0f, 3.0f), material.UvScale);
            Assert.Equal(new Vector2(0.1f, 0.0f), material.UvScrollVelocity);
        }
    }

    [Fact]
    public void Save_OfAMaterialWithoutTheProperties_WritesNoUvKey_AndARoundTripKeepsThem()
    {
        var plain = new MaterialAsset("lit-diffuse");
        var plainNode = new JObject();
        MaterialAssetJsonWriter.Save(plain, plainNode);
        Assert.DoesNotContain("uv_", plainNode.ToString(), StringComparison.Ordinal);

        var scrolled = new MaterialAsset("lit-pbr");
        scrolled.SetPropertyValue("uv_scroll_velocity", MaterialValue.FromVector2(new Vector2(0.5f, -0.25f)));
        var node = new JObject();
        MaterialAssetJsonWriter.Save(scrolled, node);

        var loaded = new MaterialAsset("lit-pbr");
        MaterialAssetJsonSerializer.Load(loaded, node);
        var material = new MaterialCompiler().CompileRuntimeMaterial(loaded, new AssetContentManager());
        Assert.Equal(new Vector2(0.5f, -0.25f), material.UvScrollVelocity);
    }

    [Fact]
    public void Properties_ReplaceAComponentThatIsNotFiniteByItsDefault()
    {
        var material = new LitDiffuseMaterial
        {
            UvOffset = new Vector2(float.NaN, 0.5f),
            UvScale = new Vector2(2.0f, float.PositiveInfinity),
            UvScrollVelocity = new Vector2(float.NegativeInfinity, 0.25f),
        };

        Assert.Equal(new Vector2(0.0f, 0.5f), material.UvOffset);
        Assert.Equal(new Vector2(2.0f, 1.0f), material.UvScale);
        Assert.Equal(new Vector2(0.0f, 0.25f), material.UvScrollVelocity);
    }

    [Fact]
    public void Transform_IsScaleThenFixedOffsetPlusTheFractionOfTheScroll()
    {
        var material = new UnlitTextureMaterial
        {
            UvOffset = new Vector2(1.5f, -2.0f),
            UvScale = new Vector2(4.0f, 0.5f),
            UvScrollVelocity = new Vector2(0.25f, -0.25f),
        };

        // 0.25 * 7 = 1.75 -> 0.75 ; -0.25 * 7 = -1.75 -> 0.25. The fixed offset is not reduced.
        var transform = material.GetUvTransform(7.0);

        Assert.Equal(new Vector4(4.0f, 0.5f, 2.25f, -1.75f), transform.ScaleOffset);
    }

    [Fact]
    public void Scroll_IsReducedInDoublePrecisionOverAVeryLongSession()
    {
        // After about 116 days, a single-precision product would have lost every fractional digit.
        const double time = 10_000_000.125;
        var material = new LitPbrMaterial { UvScrollVelocity = new Vector2(1.0f, 0.5f) };

        var offset = material.GetUvTransform(time).Offset;

        Assert.Equal(0.125f, offset.X, 4);
        Assert.Equal(0.0625f, offset.Y, 4);
        Assert.InRange(offset.X, 0.0f, 0.99999994f);
    }

    [Theory]
    [InlineData(0.0f, 5.0, 0.0f)]
    [InlineData(1.0f, double.NaN, 0.0f)]
    [InlineData(1.0f, -0.25, 0.75f)]
    [InlineData(3.0f, 1.0, 0.0f)]
    public void ReduceScroll_StaysInTheHalfOpenUnitInterval(float velocity, double time, float expected)
    {
        Assert.Equal(expected, MaterialBase.ReduceScroll(velocity, time), 5);
    }

    [Fact]
    public void ReduceScroll_NeverReturnsOne()
    {
        // A fraction a hair under 1 rounds to 1 in single precision: it is the same place as 0.
        Assert.Equal(0.0f, MaterialBase.ReduceScroll(1.0f, 0.99999999999));
    }

    [Fact]
    public void DefaultTransform_IsTheIdentity()
    {
        Assert.Equal(MaterialUvTransform.IdentityScaleOffset, default(MaterialUvTransform).ScaleOffset);
        Assert.Equal(MaterialUvTransform.Identity, new MaterialUvTransform(Vector2.One, Vector2.Zero));
    }

    [Fact]
    public void World_AccumulatesItsScaledTime_AndStopsWhenTheTimeScaleIsZero()
    {
        var world = new World();
        Assert.Equal(0.0, world.ScaledTime);

        world.Update(FrameTime.FromElapsedTime(0.5f, 1));
        world.Update(FrameTime.FromElapsedTime(0.25f, 2));
        Assert.Equal(0.75, world.ScaledTime, 6);

        // Paused: the scaled delta is 0, the unscaled one is not.
        world.Update(new FrameTime(0.0f, 0.016f, 10.0f, 10.0f, 0.0f, 3));
        Assert.Equal(0.75, world.ScaledTime, 6);
    }

    [Fact]
    public void ResolveUvTransform_UsesTheWorldTime_UnlessTheGameSetTheOffsetOfTheSlot()
    {
        var material = new LitDiffuseMaterial { UvScale = new Vector2(2.0f, 2.0f), UvScrollVelocity = new Vector2(0.5f, 0.0f) };
        var overrides = new MaterialUvOffsetOverrides();
        overrides.Set(1, new Vector2(3.5f, -1.0f));

        var animated = StaticMeshRendererComponent.ResolveUvTransform(material, 1.5, overrides, slotIndex: 0);
        var overridden = StaticMeshRendererComponent.ResolveUvTransform(material, 1.5, overrides, slotIndex: 1);
        var withoutOverrides = StaticMeshRendererComponent.ResolveUvTransform(material, 1.5, null, slotIndex: 1);

        Assert.Equal(new Vector4(2.0f, 2.0f, 0.75f, 0.0f), animated.ScaleOffset);
        Assert.Equal(new Vector4(2.0f, 2.0f, 3.5f, -1.0f), overridden.ScaleOffset);
        Assert.Equal(animated, withoutOverrides);
    }

    [Fact]
    public void Overrides_SetClearAndGrowBySlot()
    {
        var overrides = new MaterialUvOffsetOverrides();

        Assert.False(overrides.TryGet(-1, out _));
        Assert.False(overrides.TryGet(3, out _));

        overrides.Set(3, new Vector2(0.5f, 0.5f));
        overrides.Set(0, new Vector2(1.0f, 2.0f));
        overrides.Set(3, new Vector2(0.75f, 0.5f));

        Assert.Equal(2, overrides.Count);
        Assert.True(overrides.TryGet(3, out var third));
        Assert.Equal(new Vector2(0.75f, 0.5f), third);
        Assert.True(overrides.Clear(0));
        Assert.False(overrides.Clear(0));
        Assert.False(overrides.TryGet(0, out _));
        Assert.Equal(1, overrides.Count);

        overrides.ClearAll();
        Assert.Equal(0, overrides.Count);
        Assert.False(overrides.TryGet(3, out _));
    }

    [Fact]
    public void Overrides_RejectANegativeSlotAndAnOffsetThatIsNotFinite()
    {
        var overrides = new MaterialUvOffsetOverrides();

        Assert.Throws<ArgumentOutOfRangeException>(() => overrides.Set(-1, Vector2.Zero));
        Assert.Throws<ArgumentException>(() => overrides.Set(0, new Vector2(float.NaN, 0.0f)));
    }

    [Fact]
    public void StaticModelComponent_SetsAndClearsTheOffsetOfASlot()
    {
        var component = new StaticModelComponent();

        component.SetUvOffset(2, new Vector2(0.25f, 0.0f));

        Assert.True(component.TryGetUvOffset(2, out var offset));
        Assert.Equal(new Vector2(0.25f, 0.0f), offset);
        Assert.True(component.ClearUvOffset(2));
        Assert.False(component.TryGetUvOffset(2, out _));
    }

    [Fact]
    public void Overrides_ReadingAnOffsetDoesNotAllocate()
    {
        var overrides = new MaterialUvOffsetOverrides();
        overrides.Set(4, new Vector2(0.5f, 0.5f));
        var material = new LitDiffuseMaterial { UvScrollVelocity = new Vector2(0.1f, 0.2f) };
        StaticMeshRendererComponent.ResolveUvTransform(material, 1.0, overrides, 4);
        StaticMeshRendererComponent.ResolveUvTransform(material, 1.0, overrides, 2);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 1000; i++)
        {
            StaticMeshRendererComponent.ResolveUvTransform(material, i * 0.016, overrides, i % 6);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
    }
}
