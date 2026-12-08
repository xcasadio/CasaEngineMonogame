using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Animation;

/// <summary>
/// ADR-0292: the two runtime base tint properties of <see cref="SkinnedMeshComponent"/> have neutral defaults, bound their values,
/// replace a non-finite value by 0, are copied by the copy constructor and are not serialized.
/// </summary>
public class SkinnedMeshComponentBaseTintTests
{
    [Fact]
    public void Defaults_AreNeutral()
    {
        var component = new SkinnedMeshComponent();

        Assert.Equal(Vector3.One, component.BaseTintColor);
        Assert.Equal(0f, component.BaseTintAmount);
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
    public void BaseTintAmount_IsClampedToZeroOne_AndANanBecomesZero(float assigned, float expected)
    {
        var component = new SkinnedMeshComponent { BaseTintAmount = assigned };

        Assert.Equal(expected, component.BaseTintAmount);
    }

    [Fact]
    public void BaseTintColor_KeepsAValueAboveOne()
    {
        var component = new SkinnedMeshComponent { BaseTintColor = new Vector3(3f, 1.5f, 0.25f) };

        Assert.Equal(new Vector3(3f, 1.5f, 0.25f), component.BaseTintColor);
    }

    [Fact]
    public void BaseTintColor_BringsANegativeComponentToZero()
    {
        var component = new SkinnedMeshComponent { BaseTintColor = new Vector3(-1f, 0.5f, -0.001f) };

        Assert.Equal(new Vector3(0f, 0.5f, 0f), component.BaseTintColor);
    }

    [Fact]
    public void BaseTintColor_ReplacesANonFiniteComponentByZero()
    {
        var component = new SkinnedMeshComponent
        {
            BaseTintColor = new Vector3(float.NaN, float.PositiveInfinity, float.NegativeInfinity),
        };

        Assert.Equal(Vector3.Zero, component.BaseTintColor);

        component.BaseTintColor = new Vector3(2f, float.NaN, 0.5f);

        Assert.Equal(new Vector3(2f, 0f, 0.5f), component.BaseTintColor);
    }

    [Fact]
    public void CopyConstructor_CopiesTheTwoProperties()
    {
        var source = new SkinnedMeshComponent
        {
            BaseTintColor = new Vector3(1.5f, 0.5f, 0.25f),
            BaseTintAmount = 0.75f,
        };

        var copy = source.Clone();

        Assert.Equal(source.BaseTintColor, copy.BaseTintColor);
        Assert.Equal(0.75f, copy.BaseTintAmount);
    }

    [Fact]
    public void BaseTintAndFinalTint_AreIndependent()
    {
        var component = new SkinnedMeshComponent
        {
            BaseTintColor = new Vector3(2f, 0f, 0f),
            BaseTintAmount = 0.5f,
        };

        Assert.Equal(Vector3.One, component.TintColor);
        Assert.Equal(0f, component.TintAmount);
    }

    [Fact]
    public void EditorSerializer_WritesNothingForTheTwoProperties()
    {
        var plain = SaveComponentNode(new SkinnedMeshComponent());
        var tinted = SaveComponentNode(new SkinnedMeshComponent
        {
            BaseTintColor = new Vector3(2f, 0f, 0f),
            BaseTintAmount = 1f,
        });

        Assert.Equal(PropertyNames(plain), PropertyNames(tinted));
        foreach (var name in PropertyNames(tinted))
        {
            Assert.DoesNotContain("tint", name, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Load_OfAJsonWithoutTheKeys_LeavesTheDefaults()
    {
        var node = SaveComponentNode(new SkinnedMeshComponent());
        var component = new SkinnedMeshComponent();

        component.Load(node);

        Assert.Equal(Vector3.One, component.BaseTintColor);
        Assert.Equal(0f, component.BaseTintAmount);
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
