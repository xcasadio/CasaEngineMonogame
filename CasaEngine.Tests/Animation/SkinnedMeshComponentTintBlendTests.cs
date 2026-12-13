using CasaEngine.EditorServices;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// ADR-0295: the four runtime properties of <see cref="SkinnedMeshComponent"/> (tint colour, tint amount, blend mode override,
/// opacity) have neutral defaults, clamp their amounts, are copied by the copy constructor and are not serialized.
/// </summary>
public class SkinnedMeshComponentTintBlendTests
{
    [Fact]
    public void Defaults_AreNeutral()
    {
        var component = new SkinnedMeshComponent();

        Assert.Equal(Vector3.One, component.TintColor);
        Assert.Equal(0f, component.TintAmount);
        Assert.Null(component.BlendModeOverride);
        Assert.Equal(1f, component.Opacity);
    }

    [Theory]
    [InlineData(-0.5f, 0f)]
    [InlineData(0f, 0f)]
    [InlineData(0.25f, 0.25f)]
    [InlineData(1f, 1f)]
    [InlineData(3f, 1f)]
    public void TintAmountAndOpacity_AreClampedToZeroOne(float assigned, float expected)
    {
        var component = new SkinnedMeshComponent { TintAmount = assigned, Opacity = assigned };

        Assert.Equal(expected, component.TintAmount);
        Assert.Equal(expected, component.Opacity);
    }

    [Fact]
    public void CopyConstructor_CopiesTheFourProperties()
    {
        var source = new SkinnedMeshComponent
        {
            TintColor = new Vector3(1f, 0.5f, 0.25f),
            TintAmount = 0.75f,
            BlendModeOverride = RiggedMaterialBlendMode.Additive,
            Opacity = 0.5f,
        };

        var copy = source.Clone();

        Assert.Equal(source.TintColor, copy.TintColor);
        Assert.Equal(0.75f, copy.TintAmount);
        Assert.Equal(RiggedMaterialBlendMode.Additive, copy.BlendModeOverride);
        Assert.Equal(0.5f, copy.Opacity);
    }

    [Fact]
    public void EditorSerializer_WritesNothingForTheFourProperties()
    {
        var plain = SaveComponentNode(new SkinnedMeshComponent());
        var tinted = SaveComponentNode(new SkinnedMeshComponent
        {
            TintColor = new Vector3(1f, 0f, 0f),
            TintAmount = 1f,
            BlendModeOverride = RiggedMaterialBlendMode.Subtractive,
            Opacity = 0.25f,
        });

        Assert.Equal(PropertyNames(plain), PropertyNames(tinted));
        foreach (var name in PropertyNames(tinted))
        {
            Assert.DoesNotContain("tint", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("blend", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("opacity", name, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Load_OfAJsonWithoutTheKeys_LeavesTheDefaults()
    {
        var node = SaveComponentNode(new SkinnedMeshComponent());
        var component = new SkinnedMeshComponent();

        component.Load(node);

        Assert.Equal(Vector3.One, component.TintColor);
        Assert.Equal(0f, component.TintAmount);
        Assert.Null(component.BlendModeOverride);
        Assert.Equal(1f, component.Opacity);
    }

    [Fact]
    public void BlendLayering_DefaultsToAllLayers()
    {
        Assert.Equal(SkinnedBlendLayering.AllLayers, new SkinnedMeshComponent().BlendLayering);
    }

    [Fact]
    public void CopyConstructor_CopiesTheBlendLayering()
    {
        var source = new SkinnedMeshComponent { BlendLayering = SkinnedBlendLayering.NearestLayer };

        Assert.Equal(SkinnedBlendLayering.NearestLayer, source.Clone().BlendLayering);
    }

    [Fact]
    public void EditorSerializer_WritesNothingForTheBlendLayering()
    {
        var plain = SaveComponentNode(new SkinnedMeshComponent());
        var layered = SaveComponentNode(new SkinnedMeshComponent { BlendLayering = SkinnedBlendLayering.NearestLayer });

        Assert.Equal(PropertyNames(plain), PropertyNames(layered));
        foreach (var name in PropertyNames(layered))
        {
            Assert.DoesNotContain("layer", name, StringComparison.OrdinalIgnoreCase);
        }

        var loaded = new SkinnedMeshComponent();
        loaded.Load(layered);
        Assert.Equal(SkinnedBlendLayering.AllLayers, loaded.BlendLayering);
    }

    private static JObject SaveComponentNode(SkinnedMeshComponent component)
    {
        var entity = new Entity { Name = "Tinted", RootComponent = component };
        var entityNode = new JObject();
        EditorEntityJsonSerializer.SaveEntity(entity, entityNode);
        return (JObject)entityNode["root_component"];
    }

    private static List<string> PropertyNames(JObject node)
    {
        var names = new List<string>();
        foreach (var property in node.Properties())
        {
            names.Add(property.Name);
        }

        return names;
    }
}
