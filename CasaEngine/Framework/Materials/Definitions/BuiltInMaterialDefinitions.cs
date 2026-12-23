using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Materials.Definitions;

internal static class BuiltInMaterialDefinitions
{
    public static IReadOnlyList<MaterialDefinition> CreateAll()
        => new MaterialDefinition[]
        {
            CreateLitDiffuseDefinition(),
            CreateUnlitTextureDefinition(),
            CreateLitPbrDefinition(),
        };

    private static MaterialDefinition CreateLitDiffuseDefinition()
        => new(
            id: "lit-diffuse",
            displayName: "Lit Diffuse",
            runtimeMaterialType: typeof(LitDiffuseMaterial),
            description: "Lambert + specular material with optional base color, normal map and detail textures.",
            properties: new[]
            {
                new MaterialPropertyDefinition(
                    key: "base_color_texture",
                    displayName: "Base Color",
                    valueType: MaterialPropertyType.Texture,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.AssetReference | MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsShaderCompilation,
                    defaultValue: Guid.Empty,
                    description: "Texture asset used as the base color input.",
                    legacyAliases: new[] { "BasColor_asset_id", "albedo_asset_id" },
                    assetKind: "texture"),
                new MaterialPropertyDefinition(
                    key: "normal_texture",
                    displayName: "Normal Map",
                    valueType: MaterialPropertyType.Texture,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.AssetReference | MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsShaderCompilation,
                    defaultValue: Guid.Empty,
                    description: "Optional tangent-space normal map.",
                    legacyAliases: new[] { "normal_map_asset_id", "texture_normal_asset_id" },
                    assetKind: "texture"),
                new MaterialPropertyDefinition(
                    key: "reflection_texture",
                    displayName: "Reflection Cubemap",
                    valueType: MaterialPropertyType.Texture,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.AssetReference | MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsShaderCompilation,
                    defaultValue: Guid.Empty,
                    description: "Optional legacy reflection cubemap sampled by reflective static materials.",
                    legacyAliases: new[] { "texture_reflection_asset_id" },
                    assetKind: "dds"),
                new MaterialPropertyDefinition(
                    key: "diffuse_color",
                    displayName: "Diffuse Color",
                    valueType: MaterialPropertyType.Color,
                    group: MaterialPropertyGroup.Surface,
                    flags: MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsTransparency,
                    defaultValue: Color.White,
                    description: "Base diffuse tint multiplied with the material lighting response.",
                    editorControlHint: "ColorPicker"),
                new MaterialPropertyDefinition(
                    key: "alpha_cutoff",
                    displayName: "Alpha Cutoff",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Rendering,
                    defaultValue: 0.5f,
                    description: "Cutout threshold used when rendering in the alpha-test queue.",
                    minValue: 0.0f,
                    maxValue: 1.0f,
                    step: 0.01f),
                new MaterialPropertyDefinition(
                    key: "ambient_color",
                    displayName: "Ambient Color",
                    valueType: MaterialPropertyType.Vector3,
                    group: MaterialPropertyGroup.Lighting,
                    flags: MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: Vector3.Zero,
                    description: "Per-material ambient term kept for legacy imported materials.",
                    editorControlHint: "ColorPicker"),
                new MaterialPropertyDefinition(
                    key: "emissive_color",
                    displayName: "Emissive Color",
                    valueType: MaterialPropertyType.Vector3,
                    group: MaterialPropertyGroup.Lighting,
                    flags: MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsShaderCompilation,
                    defaultValue: Vector3.Zero,
                    description: "Self-illuminated color added on top of direct lighting.",
                    editorControlHint: "ColorPicker"),
                new MaterialPropertyDefinition(
                    key: "specular_color",
                    displayName: "Specular Color",
                    valueType: MaterialPropertyType.Vector3,
                    group: MaterialPropertyGroup.Lighting,
                    flags: MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: new Vector3(0.5f),
                    description: "Specular highlight tint.",
                    editorControlHint: "ColorPicker"),
                new MaterialPropertyDefinition(
                    key: "specular_power",
                    displayName: "Specular Power",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Lighting,
                    flags: MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: 16.0f,
                    description: "Controls the sharpness of the specular highlight.",
                    minValue: 0.0f,
                    maxValue: 128.0f,
                    step: 1.0f),
                new MaterialPropertyDefinition(
                    key: "detail_texture",
                    displayName: "Detail Texture",
                    valueType: MaterialPropertyType.Texture,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.AssetReference | MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: Guid.Empty,
                    description: "Optional detail texture multiplied with the base color as base * 2 * detail (mid grey leaves the base color unchanged). Not supported by skinned meshes.",
                    legacyAliases: new[] { "texture_detail_asset_id" },
                    assetKind: "texture"),
                new MaterialPropertyDefinition(
                    key: "detail_tiling",
                    displayName: "Detail Tiling",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: 1.0f,
                    description: "Number of times the detail texture repeats over the base texture coordinates. A value that is not finite or not above zero is read as 1.",
                    minValue: 0.0f),
                //  Reflection blend of legacy reflective materials (glass, car paint), applied by LitForward's reflection
                //  techniques. The defaults are the runtime defaults of LitDiffuseMaterial, so existing assets keep their look.
                new MaterialPropertyDefinition(
                    key: "use_scene_reflection_cube",
                    displayName: "Scene Reflection Cube",
                    valueType: MaterialPropertyType.Boolean,
                    group: MaterialPropertyGroup.Lighting,
                    flags: MaterialPropertyFlags.AffectsShaderCompilation,
                    defaultValue: false,
                    description: "Reflects the world's specular environment cubemap when no reflection cubemap is set."),
                new MaterialPropertyDefinition(
                    key: "reflection_add_amount",
                    displayName: "Reflection Add Amount",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Lighting,
                    defaultValue: 1.0f,
                    description: "Weight of the reflection added to the lit color.",
                    minValue: 0.0f,
                    maxValue: 2.0f,
                    step: 0.01f),
                new MaterialPropertyDefinition(
                    key: "reflection_multiply_base",
                    displayName: "Reflection Multiply Base",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Lighting,
                    defaultValue: 1.0f,
                    description: "Base of the factor that multiplies the lit color by the reflection.",
                    minValue: 0.0f,
                    maxValue: 2.0f,
                    step: 0.01f),
                new MaterialPropertyDefinition(
                    key: "reflection_multiply_factor",
                    displayName: "Reflection Multiply Factor",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Lighting,
                    defaultValue: 0.0f,
                    description: "Weight of the reflection in the factor that multiplies the lit color.",
                    minValue: 0.0f,
                    maxValue: 2.0f,
                    step: 0.01f),
            }.Concat(CreateUvTransformProperties()).Concat(CreateFogProperties()));

    private static MaterialDefinition CreateUnlitTextureDefinition()
        => new(
            id: "unlit-texture",
            displayName: "Unlit Texture",
            runtimeMaterialType: typeof(UnlitTextureMaterial),
            description: "Simple textured material with tint and opacity, without lighting.",
            properties: new[]
            {
                new MaterialPropertyDefinition(
                    key: "base_color_texture",
                    displayName: "Base Color",
                    valueType: MaterialPropertyType.Texture,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.AssetReference | MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsShaderCompilation,
                    defaultValue: Guid.Empty,
                    description: "Texture displayed by the unlit shader.",
                    legacyAliases: new[] { "BasColor_asset_id" },
                    assetKind: "texture"),
                new MaterialPropertyDefinition(
                    key: "tint_color",
                    displayName: "Tint Color",
                    valueType: MaterialPropertyType.Color,
                    group: MaterialPropertyGroup.Surface,
                    flags: MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsTransparency,
                    defaultValue: Color.White,
                    description: "Multiplicative tint applied on top of the base texture.",
                    editorControlHint: "ColorPicker"),
                new MaterialPropertyDefinition(
                    key: "alpha",
                    displayName: "Alpha",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Rendering,
                    flags: MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsTransparency,
                    defaultValue: 1.0f,
                    description: "Overall opacity from 0 (transparent) to 1 (opaque).",
                    minValue: 0.0f,
                    maxValue: 1.0f,
                    step: 0.01f),
                new MaterialPropertyDefinition(
                    key: "alpha_cutoff",
                    displayName: "Alpha Cutoff",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Rendering,
                    defaultValue: 0.5f,
                    description: "Cutout threshold used when rendering in the alpha-test queue.",
                    minValue: 0.0f,
                    maxValue: 1.0f,
                    step: 0.01f),
            }.Concat(CreateUvTransformProperties()).Concat(CreateFogProperties()));

    private static MaterialDefinition CreateLitPbrDefinition()
        => new(
            id: "lit-pbr",
            displayName: "Lit PBR",
            runtimeMaterialType: typeof(LitPbrMaterial),
            description: "Metallic-roughness PBR material (glTF conventions) with GGX direct lighting. Colors are display colors.",
            properties: new[]
            {
                new MaterialPropertyDefinition(
                    key: "base_color_texture",
                    displayName: "Base Color",
                    valueType: MaterialPropertyType.Texture,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.AssetReference | MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsShaderCompilation,
                    defaultValue: Guid.Empty,
                    description: "Optional base color texture (display colors, alpha = opacity), multiplied with the base color factor.",
                    assetKind: "texture"),
                new MaterialPropertyDefinition(
                    key: "normal_texture",
                    displayName: "Normal Map",
                    valueType: MaterialPropertyType.Texture,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.AssetReference | MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsShaderCompilation,
                    defaultValue: Guid.Empty,
                    description: "Optional tangent-space normal map. Needs a mesh with tangents; usable without a base color texture.",
                    assetKind: "texture"),
                new MaterialPropertyDefinition(
                    key: "metallic_roughness_texture",
                    displayName: "Metallic Roughness",
                    valueType: MaterialPropertyType.Texture,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.AssetReference | MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: Guid.Empty,
                    description: "Optional texture whose green channel is the roughness and whose blue channel is the metallic value (glTF), multiplied with the factors.",
                    assetKind: "texture"),
                new MaterialPropertyDefinition(
                    key: "occlusion_texture",
                    displayName: "Occlusion",
                    valueType: MaterialPropertyType.Texture,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.AssetReference | MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: Guid.Empty,
                    description: "Optional ambient occlusion texture, read from its red channel (glTF), weighted by the occlusion strength.",
                    assetKind: "texture"),
                new MaterialPropertyDefinition(
                    key: "emissive_texture",
                    displayName: "Emissive",
                    valueType: MaterialPropertyType.Texture,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.AssetReference | MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsShaderCompilation,
                    defaultValue: Guid.Empty,
                    description: "Optional emissive color texture (display colors), multiplied with the emissive color.",
                    assetKind: "texture"),
                new MaterialPropertyDefinition(
                    key: "detail_texture",
                    displayName: "Detail Texture",
                    valueType: MaterialPropertyType.Texture,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.AssetReference | MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: Guid.Empty,
                    description: "Optional detail texture (display colors) multiplied with the base color texture as base * 2 * detail (mid grey leaves the base color unchanged). Read only together with a base color texture. Not supported by skinned meshes.",
                    assetKind: "texture"),
                new MaterialPropertyDefinition(
                    key: "detail_tiling",
                    displayName: "Detail Tiling",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Textures,
                    flags: MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: 1.0f,
                    description: "Number of times the detail texture repeats over the base texture coordinates. A value that is not finite or not above zero is read as 1.",
                    minValue: 0.0f),
                new MaterialPropertyDefinition(
                    key: "base_color",
                    displayName: "Base Color Factor",
                    valueType: MaterialPropertyType.Color,
                    group: MaterialPropertyGroup.Surface,
                    flags: MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsTransparency,
                    defaultValue: Color.White,
                    description: "Base color (display color) and opacity, multiplied with the base color texture.",
                    editorControlHint: "ColorPicker"),
                new MaterialPropertyDefinition(
                    key: "metallic",
                    displayName: "Metallic",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Surface,
                    flags: MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: 0.0f,
                    description: "0 for a dielectric, 1 for a metal. Multiplied with the metallic-roughness texture.",
                    minValue: 0.0f,
                    maxValue: 1.0f,
                    step: 0.01f),
                new MaterialPropertyDefinition(
                    key: "roughness",
                    displayName: "Roughness",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Surface,
                    flags: MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: 0.5f,
                    description: "Perceptual roughness from 0 (mirror-like) to 1 (fully rough). Values under 0.045 render as 0.045. Multiplied with the metallic-roughness texture.",
                    minValue: 0.0f,
                    maxValue: 1.0f,
                    step: 0.01f),
                new MaterialPropertyDefinition(
                    key: "emissive_color",
                    displayName: "Emissive Color",
                    valueType: MaterialPropertyType.Vector3,
                    group: MaterialPropertyGroup.Lighting,
                    flags: MaterialPropertyFlags.SupportsOverrides | MaterialPropertyFlags.AffectsShaderCompilation,
                    defaultValue: Vector3.Zero,
                    description: "Self-illuminated color (display color) added on top of the lighting.",
                    editorControlHint: "ColorPicker"),
                new MaterialPropertyDefinition(
                    key: "emissive_shadow_factor",
                    displayName: "Emissive Shadow Factor",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Lighting,
                    defaultValue: 0.0f,
                    description: "How much the emissive color receives the shadow: 0 leaves it unshadowed, 1 shadows it like the rest of the pixel. Only a surface that receives shadows is affected.",
                    minValue: 0.0f,
                    maxValue: 1.0f,
                    step: 0.01f),
                new MaterialPropertyDefinition(
                    key: "ambient_color",
                    displayName: "Ambient Color",
                    valueType: MaterialPropertyType.Vector3,
                    group: MaterialPropertyGroup.Lighting,
                    defaultValue: Vector3.Zero,
                    description: "Flat ambient of the material (display color): adds base color x ambient_color to the pixel, detail texture included. Independent of the ambient of the world and of the occlusion of the material. (0, 0, 0) adds nothing.",
                    editorControlHint: "ColorPicker"),
                new MaterialPropertyDefinition(
                    key: "occlusion_strength",
                    displayName: "Occlusion Strength",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Lighting,
                    flags: MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: 1.0f,
                    description: "Weight of the occlusion texture: 0 ignores it, 1 applies it fully.",
                    minValue: 0.0f,
                    maxValue: 1.0f,
                    step: 0.01f),
                new MaterialPropertyDefinition(
                    key: "normal_scale",
                    displayName: "Normal Scale",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Lighting,
                    flags: MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: 1.0f,
                    description: "Scale applied to the x and y components of the tangent-space normal.",
                    minValue: 0.0f,
                    step: 0.01f),
                new MaterialPropertyDefinition(
                    key: "clear_coat",
                    displayName: "Clear Coat",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Lighting,
                    flags: MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: 0.0f,
                    description: "Weight of a clear varnish layer over the base (car paint): 0 for none, 1 for a full dielectric coat. The layer follows the geometric normal, not the normal map.",
                    minValue: 0.0f,
                    maxValue: 1.0f,
                    step: 0.01f),
                new MaterialPropertyDefinition(
                    key: "clear_coat_roughness",
                    displayName: "Clear Coat Roughness",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Lighting,
                    flags: MaterialPropertyFlags.SupportsOverrides,
                    defaultValue: 0.1f,
                    description: "Perceptual roughness of the clear coat from 0 (mirror-like) to 1. Values under 0.045 render as 0.045. Ignored while the clear coat is 0.",
                    minValue: 0.0f,
                    maxValue: 1.0f,
                    step: 0.01f),
                new MaterialPropertyDefinition(
                    key: "alpha_cutoff",
                    displayName: "Alpha Cutoff",
                    valueType: MaterialPropertyType.Float,
                    group: MaterialPropertyGroup.Rendering,
                    defaultValue: 0.5f,
                    description: "Cutout threshold used when rendering in the alpha-test queue.",
                    minValue: 0.0f,
                    maxValue: 1.0f,
                    step: 0.01f),
            }.Concat(CreateUvTransformProperties()).Concat(CreateFogProperties()));

    // Shared by the three built-in definitions, whose shaders apply the fog of the world. Not overridable per slot: an exempted
    // object uses its own material.
    private static IEnumerable<MaterialPropertyDefinition> CreateFogProperties()
    {
        yield return new MaterialPropertyDefinition(
            key: "disable_fog",
            displayName: "Disable Fog",
            valueType: MaterialPropertyType.Boolean,
            group: MaterialPropertyGroup.Rendering,
            defaultValue: false,
            description: "When true, the fog of the world does not affect this material, at any distance. For a distant backdrop painted in advance, for example.");
    }

    // ADR-0324: the texture coordinate transform shared by the three built-in definitions, with its wrap sub-rectangle (ADR-0325). Not overridable per slot: a slot
    // override reaches the colour pass only and cannot depend on time; the game overrides the offset through
    // StaticModelComponent.SetUvOffset.
    private static IEnumerable<MaterialPropertyDefinition> CreateUvTransformProperties()
    {
        yield return new MaterialPropertyDefinition(
            key: "uv_offset",
            displayName: "UV Offset",
            valueType: MaterialPropertyType.Vector2,
            group: MaterialPropertyGroup.Textures,
            defaultValue: Vector2.Zero,
            description: "Fixed offset added to the scaled texture coordinates of every texture of the material (uv * scale + offset). A component that is not finite is read as 0. Not supported by skinned meshes.");
        yield return new MaterialPropertyDefinition(
            key: "uv_scale",
            displayName: "UV Scale",
            valueType: MaterialPropertyType.Vector2,
            group: MaterialPropertyGroup.Textures,
            defaultValue: Vector2.One,
            description: "Scale of the texture coordinates of every texture of the material, applied before the offset. A component that is not finite is read as 1. Not supported by skinned meshes.");
        yield return new MaterialPropertyDefinition(
            key: "uv_scroll_velocity",
            displayName: "UV Scroll Velocity",
            valueType: MaterialPropertyType.Vector2,
            group: MaterialPropertyGroup.Textures,
            defaultValue: Vector2.Zero,
            description: "Scroll of the texture coordinates, in texture coordinates per second of the scaled time of the world (it stops when the game is paused). A component that is not finite is read as 0. Not supported by skinned meshes.");

        // ADR-0325: the sub-rectangle inside which the transformed coordinates wrap, off by default.
        yield return new MaterialPropertyDefinition(
            key: "uv_wrap_rect_min",
            displayName: "UV Wrap Rect Min",
            valueType: MaterialPropertyType.Vector2,
            group: MaterialPropertyGroup.Textures,
            defaultValue: Vector2.Zero,
            description: "Lower corner, in texture coordinates, of the sub-rectangle of the textures inside which the transformed coordinates wrap, per pixel. Active when UV Wrap Rect Max is greater on both axes. Draw a shared texture page without mipmaps: a seam line can appear with mipmaps or anisotropic filtering. Not supported by skinned meshes.");
        yield return new MaterialPropertyDefinition(
            key: "uv_wrap_rect_max",
            displayName: "UV Wrap Rect Max",
            valueType: MaterialPropertyType.Vector2,
            group: MaterialPropertyGroup.Textures,
            defaultValue: Vector2.Zero,
            description: "Upper corner, in texture coordinates, of the wrap sub-rectangle. Reads stay half a texel of the base texture inside the rectangle. (0, 0) with a (0, 0) minimum: no wrap.");
    }
}
