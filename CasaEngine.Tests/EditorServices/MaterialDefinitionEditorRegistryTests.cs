using CasaEngine.EditorServices.Materials;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

public class MaterialDefinitionEditorRegistryTests
{
    [Fact]
    public void GetDescriptors_LitDiffuseDefinition_UsesSemanticGroupsAndControlHints()
    {
        var registry = MaterialDefinitionEditorRegistry.Default;

        var descriptors = registry.GetDescriptors("lit-diffuse");

        // 15 lit-diffuse properties, the three texture coordinate properties of ADR-0324 and the two corners of ADR-0325.
        Assert.Equal(21, descriptors.Count);

        var baseColor = GetDescriptor(descriptors, "base_color_texture");
        Assert.Equal("Surface", baseColor.Category);
        Assert.Equal("AssetPicker", baseColor.EditorControlHint);
        Assert.Equal(0, baseColor.DisplayOrder);

        var normalTexture = GetDescriptor(descriptors, "normal_texture");
        Assert.Equal("Normals", normalTexture.Category);
        Assert.Equal("AssetPicker", normalTexture.EditorControlHint);

        var reflectionTexture = GetDescriptor(descriptors, "reflection_texture");
        Assert.Equal("PBR", reflectionTexture.Category);
        Assert.Equal("AssetPicker", reflectionTexture.EditorControlHint);

        var diffuseColor = GetDescriptor(descriptors, "diffuse_color");
        Assert.Equal("Surface", diffuseColor.Category);
        Assert.Equal("ColorPicker", diffuseColor.EditorControlHint);

        var alphaCutoff = GetDescriptor(descriptors, "alpha_cutoff");
        Assert.Equal("Surface", alphaCutoff.Category);
        Assert.Equal("Slider", alphaCutoff.EditorControlHint);

        var emissiveColor = GetDescriptor(descriptors, "emissive_color");
        Assert.Equal("Emission", emissiveColor.Category);
        Assert.Equal("ColorPicker", emissiveColor.EditorControlHint);

    var ambientColor = GetDescriptor(descriptors, "ambient_color");
    Assert.Equal("Emission", ambientColor.Category);
    Assert.Equal("ColorPicker", ambientColor.EditorControlHint);

        var specularColor = GetDescriptor(descriptors, "specular_color");
        Assert.Equal("PBR", specularColor.Category);
        Assert.Equal("ColorPicker", specularColor.EditorControlHint);

        var specularPower = GetDescriptor(descriptors, "specular_power");
        Assert.Equal("PBR", specularPower.Category);
        Assert.Equal("Slider", specularPower.EditorControlHint);

        var sceneReflection = GetDescriptor(descriptors, "use_scene_reflection_cube");
        Assert.Equal("PBR", sceneReflection.Category);
        Assert.Equal("CheckBox", sceneReflection.EditorControlHint);

        foreach (var key in new[] { "reflection_add_amount", "reflection_multiply_base", "reflection_multiply_factor" })
        {
            Assert.Equal("PBR", GetDescriptor(descriptors, key).Category);
        }
    }

    [Fact]
    public void GetSections_LitDiffuseDefinition_ReturnsOrderedNonEmptySemanticSections()
    {
        var registry = MaterialDefinitionEditorRegistry.Default;

        var sections = registry.GetSections("lit-diffuse");

        Assert.Collection(
            sections,
            surface =>
            {
                Assert.Equal("Surface", surface.Key);
                Assert.Equal(new[] { "base_color_texture", "diffuse_color", "alpha_cutoff", "detail_texture", "detail_tiling" }, GetKeys(surface));
            },
            normals =>
            {
                Assert.Equal("Normals", normals.Key);
                Assert.Equal(new[] { "normal_texture" }, GetKeys(normals));
            },
            pbr =>
            {
                Assert.Equal("PBR", pbr.Key);
                Assert.Equal(new[] { "reflection_texture", "specular_color", "specular_power", "use_scene_reflection_cube", "reflection_add_amount", "reflection_multiply_base", "reflection_multiply_factor" }, GetKeys(pbr));
            },
            emission =>
            {
                Assert.Equal("Emission", emission.Key);
                Assert.Equal(new[] { "ambient_color", "emissive_color" }, GetKeys(emission));
            },
            uv =>
            {
                Assert.Equal("UV", uv.Key);
                Assert.Equal(new[] { "uv_offset", "uv_scale", "uv_scroll_velocity", "uv_wrap_rect_min", "uv_wrap_rect_max" }, GetKeys(uv));
            },
            advanced =>
            {
                Assert.Equal("Advanced", advanced.Key);
                Assert.Equal(new[] { "disable_fog" }, GetKeys(advanced));
            });
    }

    private static MaterialPropertyDescriptor GetDescriptor(
        IReadOnlyList<MaterialPropertyDescriptor> descriptors,
        string key)
    {
        for (int i = 0; i < descriptors.Count; i++)
        {
            if (string.Equals(descriptors[i].Key, key, StringComparison.Ordinal))
            {
                return descriptors[i];
            }
        }

        throw new Xunit.Sdk.XunitException($"Descriptor '{key}' was not found.");
    }

    private static string[] GetKeys(MaterialPropertySectionDescriptor section)
    {
        var keys = new string[section.Properties.Count];
        for (int i = 0; i < section.Properties.Count; i++)
        {
            keys[i] = section.Properties[i].Key;
        }

        return keys;
    }
}