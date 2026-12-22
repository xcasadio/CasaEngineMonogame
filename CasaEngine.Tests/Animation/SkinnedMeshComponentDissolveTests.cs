using CasaEngine.EditorServices;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// ADR-0359: the five runtime dissolve properties of <see cref="SkinnedMeshComponent"/> have neutral defaults, bound their values (the
/// noise cells refuse an invalid value), are copied by the copy constructor, travel in the material values of the component and are not
/// serialized. <see cref="SkinnedDissolve"/> applies the same bounds and gives the noise constant of the shader.
/// </summary>
public class SkinnedMeshComponentDissolveTests
{
    [Fact]
    public void Defaults_AreNeutral()
    {
        var component = new SkinnedMeshComponent();

        Assert.Equal(0f, component.DissolveAmount);
        Assert.Equal(Vector3.One, component.DissolveEdgeColor);
        Assert.Equal(0f, component.DissolveEdgeWidth);
        Assert.Equal(8f, component.DissolveNoiseCells);
        Assert.Equal(0u, component.DissolveSeed);
        Assert.Equal(SkinnedDissolve.None, component.Dissolve);
    }

    [Theory]
    [InlineData(-0.5f, 0f)]
    [InlineData(0f, 0f)]
    [InlineData(0.25f, 0.25f)]
    [InlineData(1f, 1f)]
    [InlineData(3f, 1f)]
    [InlineData(float.PositiveInfinity, 1f)]
    [InlineData(float.NegativeInfinity, 0f)]
    [InlineData(float.NaN, 0f)]
    public void AmountAndEdgeWidth_AreClampedToZeroOne_AndANanBecomesZero(float assigned, float expected)
    {
        var component = new SkinnedMeshComponent { DissolveAmount = assigned, DissolveEdgeWidth = assigned };

        Assert.Equal(expected, component.DissolveAmount);
        Assert.Equal(expected, component.DissolveEdgeWidth);
    }

    [Fact]
    public void EdgeColor_KeepsAValueAboveOne_AndBringsANegativeOrNonFiniteComponentToZero()
    {
        var component = new SkinnedMeshComponent { DissolveEdgeColor = new Vector3(3f, 0.43f, 0.2f) };
        Assert.Equal(new Vector3(3f, 0.43f, 0.2f), component.DissolveEdgeColor);

        component.DissolveEdgeColor = new Vector3(-1f, float.NaN, float.PositiveInfinity);
        Assert.Equal(Vector3.Zero, component.DissolveEdgeColor);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void NoiseCells_RefusesAValueThatIsNotAFiniteNumberAboveZero(float assigned)
    {
        var component = new SkinnedMeshComponent { DissolveNoiseCells = 3f };

        Assert.Throws<ArgumentOutOfRangeException>(() => component.DissolveNoiseCells = assigned);
        Assert.Equal(3f, component.DissolveNoiseCells);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SkinnedDissolve(0.5f, Vector3.One, 0.1f, assigned, 0u));
    }

    [Fact]
    public void CopyConstructor_CopiesTheFiveProperties()
    {
        var source = new SkinnedMeshComponent
        {
            DissolveAmount = 0.4f,
            DissolveEdgeColor = new Vector3(2f, 0.5f, 0.25f),
            DissolveEdgeWidth = 0.09f,
            DissolveNoiseCells = 12f,
            DissolveSeed = 42u,
        };

        var copy = (SkinnedMeshComponent)source.Clone();

        Assert.Equal(source.Dissolve, copy.Dissolve);
        Assert.Equal(new SkinnedDissolve(0.4f, new Vector3(2f, 0.5f, 0.25f), 0.09f, 12f, 42u), copy.Dissolve);
    }

    [Fact]
    public void TheMaterialValues_CarryTheDissolve()
    {
        var component = new SkinnedMeshComponent { DissolveAmount = 0.5f, DissolveSeed = 3u };

        Assert.Equal(component.Dissolve, component.LogicMaterialValues.Dissolve);
        Assert.Equal(0.5f, component.LogicMaterialValues.Dissolve.Amount);
        Assert.Equal(3u, component.LogicMaterialValues.Dissolve.Seed);
    }

    [Fact]
    public void TheStruct_BoundsItsValues_LikeTheComponent()
    {
        var dissolve = new SkinnedDissolve(float.NaN, new Vector3(-1f, 2f, float.NaN), 5f, 4f, 9u);

        Assert.Equal(0f, dissolve.Amount);
        Assert.Equal(new Vector3(0f, 2f, 0f), dissolve.EdgeColor);
        Assert.Equal(1f, dissolve.EdgeWidth);
        Assert.Equal(4f, dissolve.NoiseCells);
        Assert.Equal(9u, dissolve.Seed);
        Assert.Equal(0f, SkinnedDissolve.None.Amount);
        Assert.Equal(SkinnedDissolve.DefaultNoiseCells, SkinnedDissolve.None.NoiseCells);
    }

    [Fact]
    public void TheShaderNoise_PutsTheCellsOnTheLargestDimension_AndTheSeedGivesTheOffset()
    {
        var dissolve = new SkinnedDissolve(0.5f, Vector3.One, 0.1f, 8f, 5u);
        Vector4 noise = dissolve.GetShaderNoise(2f);

        Assert.Equal(4f, noise.X);
        // The same seed gives the same offset, inside the span of 64 cells; another seed another offset.
        Assert.Equal(noise, new SkinnedDissolve(0.9f, Vector3.Zero, 0f, 8f, 5u).GetShaderNoise(2f));
        Assert.InRange(noise.Y, 0f, 64f);
        Assert.InRange(noise.Z, 0f, 64f);
        Assert.InRange(noise.W, 0f, 64f);
        Vector4 other = new SkinnedDissolve(0.5f, Vector3.One, 0.1f, 8f, 6u).GetShaderNoise(2f);
        Assert.NotEqual(new Vector3(noise.Y, noise.Z, noise.W), new Vector3(other.Y, other.Z, other.W));

        // A model without extent: one noise value for the whole body. The default struct falls back to the default cells.
        Assert.Equal(0f, dissolve.GetShaderNoise(0f).X);
        Assert.Equal(4f, default(SkinnedDissolve).GetShaderNoise(2f).X);
    }

    [Fact]
    public void EditorSerializer_WritesNothingForTheDissolve()
    {
        var plain = SaveComponentNode(new SkinnedMeshComponent());
        var dissolved = SaveComponentNode(new SkinnedMeshComponent
        {
            DissolveAmount = 0.5f,
            DissolveEdgeColor = new Vector3(2f, 0f, 0f),
            DissolveEdgeWidth = 0.1f,
            DissolveNoiseCells = 3f,
            DissolveSeed = 7u,
        });

        Assert.Equal(PropertyNames(plain), PropertyNames(dissolved));
        foreach (var name in PropertyNames(dissolved))
        {
            Assert.DoesNotContain("dissolve", name, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static JObject SaveComponentNode(SkinnedMeshComponent component)
    {
        var entity = new Entity { Name = "Dissolved", RootComponent = component };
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
