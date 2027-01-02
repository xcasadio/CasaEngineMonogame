using CasaEngine.Core.Logging;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Materials.Runtime;

/// <summary>
/// Builds runtime <see cref="MaterialPropertyBlock"/> values from authoring-time
/// <see cref="MaterialInstanceData"/> overrides.
///
/// Only overrides that are safe to apply without changing render states or shader
/// technique selection are emitted here. Compilation-affecting or render-state
/// changes remain the responsibility of the material asset/runtime material path.
/// </summary>
public static class MaterialInstancePropertyBlockMapper
{
    public delegate void OverrideMapper(
        MaterialPropertyBlock propertyBlock,
        MaterialAsset materialAsset,
        MaterialDefinition definition,
        MaterialInstanceData materialInstanceData,
        Func<Guid, MaterialAsset> parentResolver);

    private static readonly object OverrideMapperLock = new();
    private static readonly Dictionary<string, OverrideMapper> OverrideMappers = CreateOverrideMappers();

    public static MaterialPropertyBlock Create(
        MaterialAsset materialAsset,
        MaterialInstanceData materialInstanceData,
        Func<Guid, MaterialAsset> parentResolver = null)
    {
        var propertyBlock = new MaterialPropertyBlock();
        Apply(propertyBlock, materialAsset, materialInstanceData, parentResolver);
        return propertyBlock;
    }

    // The component that gives the values: a warning about one of them names it and its entity.
    internal static MaterialPropertyBlock Create(
        MaterialAsset materialAsset,
        MaterialInstanceData materialInstanceData,
        Func<Guid, MaterialAsset> parentResolver,
        EntityComponent owner)
    {
        var propertyBlock = new MaterialPropertyBlock();
        Apply(propertyBlock, materialAsset, materialInstanceData, parentResolver, owner);
        return propertyBlock;
    }

    public static void Apply(
        MaterialPropertyBlock propertyBlock,
        MaterialAsset materialAsset,
        MaterialInstanceData materialInstanceData,
        Func<Guid, MaterialAsset> parentResolver = null)
        => Apply(propertyBlock, materialAsset, materialInstanceData, parentResolver, null);

    private static void Apply(
        MaterialPropertyBlock propertyBlock,
        MaterialAsset materialAsset,
        MaterialInstanceData materialInstanceData,
        Func<Guid, MaterialAsset> parentResolver,
        EntityComponent owner)
    {
        ArgumentNullException.ThrowIfNull(propertyBlock);
        ArgumentNullException.ThrowIfNull(materialAsset);
        ArgumentNullException.ThrowIfNull(materialInstanceData);

        propertyBlock.Clear();
        if (materialInstanceData.IsEmpty)
        {
            return;
        }

        var definition = materialAsset.GetRequiredDefinition();
        if (definition.Project != null)
        {
            ApplyProjectOverrides(propertyBlock, materialAsset, definition, materialInstanceData, owner);
            return;
        }

        OverrideMapper mapper;
        lock (OverrideMapperLock)
        {
            if (!OverrideMappers.TryGetValue(definition.Id, out mapper!))
            {
                return;
            }
        }

        mapper(propertyBlock, materialAsset, definition, materialInstanceData, parentResolver);
    }

    public static IDisposable RegisterOverrideMapper(string definitionId, OverrideMapper mapper)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(definitionId);
        ArgumentNullException.ThrowIfNull(mapper);

        lock (OverrideMapperLock)
        {
            OverrideMappers.TryGetValue(definitionId, out var previousMapper);
            OverrideMappers[definitionId] = mapper;

            return new ScopedRegistration(() =>
            {
                lock (OverrideMapperLock)
                {
                    if (previousMapper is null)
                    {
                        OverrideMappers.Remove(definitionId);
                    }
                    else
                    {
                        OverrideMappers[definitionId] = previousMapper;
                    }
                }
            });
        }
    }

    private static Dictionary<string, OverrideMapper> CreateOverrideMappers()
        => new(StringComparer.OrdinalIgnoreCase)
        {
            ["lit-diffuse"] = static (propertyBlock, materialAsset, definition, materialInstanceData, parentResolver)
                => ApplyLitDiffuseOverrides(propertyBlock, definition, materialInstanceData),
            ["unlit-texture"] = ApplyUnlitTextureOverrides,
            ["lit-pbr"] = static (propertyBlock, materialAsset, definition, materialInstanceData, parentResolver)
                => ApplyLitPbrOverrides(propertyBlock, definition, materialInstanceData),
        };

    // Every parameter of a project type except its textures: none of them changes the surface mode.
    private static void ApplyProjectOverrides(
        MaterialPropertyBlock propertyBlock,
        MaterialAsset materialAsset,
        MaterialDefinition definition,
        MaterialInstanceData materialInstanceData,
        EntityComponent owner)
    {
        var parameters = definition.Project.Parameters;
        for (int i = 0; i < parameters.Count; i++)
        {
            var parameter = parameters[i];
            if (parameter.Type == MaterialPropertyType.Texture
                || !materialInstanceData.TryGetPropertyOverride(parameter.Key, out var value))
            {
                continue;
            }

            bool finite = MaterialValueBounds.IsFinite(value);
            if (finite && parameter.Type == MaterialPropertyType.Float && value.TryGetFloat(out var number))
            {
                propertyBlock.SetFloat(parameter.ShaderParameter, MaterialValueBounds.Clamp(
                    definition.Properties[i], number, materialAsset.Id, materialAsset.Name, fromObject: true, owner));
                continue;
            }

            string reason = MaterialValueBounds.NotFiniteReason;
            if (!finite || !definition.Properties[i].IsValueCompatible(value, out reason))
            {
                if (MaterialDefinitionRegistry.ShouldWarnIgnoredValue(materialAsset.Id, $"object:{owner?.Id}:{parameter.Key}"))
                {
                    Logs.WriteWarning(
                        $"Material '{materialAsset.Name}' ({materialAsset.Id}): the value {MaterialValueBounds.NameOfGiver(owner)} gives to '{parameter.Key}' is ignored, the value of the material applies ({reason}).");
                }

                continue;
            }

            if (value.TryGetBoolean(out var flag))
            {
                propertyBlock.SetBool(parameter.ShaderParameter, flag);
            }
            else if (value.TryGetColor(out var color))
            {
                propertyBlock.SetColor(parameter.ShaderParameter, color);
            }
            else if (value.TryGetVector2(out var vector2))
            {
                propertyBlock.SetVector2(parameter.ShaderParameter, vector2);
            }
            else if (value.TryGetVector3(out var vector3))
            {
                propertyBlock.SetVector3(parameter.ShaderParameter, vector3);
            }
            else if (value.TryGetVector4(out var vector4))
            {
                propertyBlock.SetVector4(parameter.ShaderParameter, vector4);
            }
        }
    }

    private static void ApplyLitDiffuseOverrides(
        MaterialPropertyBlock propertyBlock,
        MaterialDefinition definition,
        MaterialInstanceData materialInstanceData)
    {
        if (TryGetOverrideValue(definition, materialInstanceData, "diffuse_color", out var diffuseColorOverride)
            && diffuseColorOverride.TryGetColor(out var diffuseColor))
        {
            propertyBlock.SetColor(ShaderParameterNames.DiffuseColor, diffuseColor);
        }

        if (TryGetOverrideValue(definition, materialInstanceData, "specular_color", out var specularColorOverride)
            && specularColorOverride.TryGetVector3(out var specularColor))
        {
            propertyBlock.SetVector3(ShaderParameterNames.SpecularColor, specularColor);
        }

        if (TryGetOverrideValue(definition, materialInstanceData, "specular_power", out var specularPowerOverride)
            && specularPowerOverride.TryGetFloat(out var specularPower))
        {
            propertyBlock.SetFloat(ShaderParameterNames.SpecularPower, specularPower);
        }
    }

    // Colour, metal, roughness, emission and clear coat only: none of them changes the queue, the blend state or the technique, so they are
    // safe to push after Bind. The override replaces the whole constant, alpha of base_color included (the transparency of the
    // draw stays the one of the material).
    private static void ApplyLitPbrOverrides(
        MaterialPropertyBlock propertyBlock,
        MaterialDefinition definition,
        MaterialInstanceData materialInstanceData)
    {
        if (TryGetOverrideValue(definition, materialInstanceData, "base_color", out var baseColorOverride)
            && baseColorOverride.TryGetColor(out var baseColor))
        {
            propertyBlock.SetColor(ShaderParameterNames.BaseColor, baseColor);
        }

        if (TryGetOverrideValue(definition, materialInstanceData, "metallic", out var metallicOverride)
            && metallicOverride.TryGetFloat(out var metallic))
        {
            propertyBlock.SetFloat(ShaderParameterNames.Metallic, metallic);
        }

        if (TryGetOverrideValue(definition, materialInstanceData, "roughness", out var roughnessOverride)
            && roughnessOverride.TryGetFloat(out var roughness))
        {
            propertyBlock.SetFloat(ShaderParameterNames.Roughness, roughness);
        }

        if (TryGetOverrideValue(definition, materialInstanceData, "emissive_color", out var emissiveOverride)
            && emissiveOverride.TryGetVector3(out var emissiveColor))
        {
            propertyBlock.SetVector3(ShaderParameterNames.EmissiveColor, emissiveColor);
        }

        if (TryGetOverrideValue(definition, materialInstanceData, "clear_coat", out var clearCoatOverride)
            && clearCoatOverride.TryGetFloat(out var clearCoat))
        {
            propertyBlock.SetFloat(ShaderParameterNames.ClearCoat, clearCoat);
        }

        if (TryGetOverrideValue(definition, materialInstanceData, "clear_coat_roughness", out var clearCoatRoughnessOverride)
            && clearCoatRoughnessOverride.TryGetFloat(out var clearCoatRoughness))
        {
            propertyBlock.SetFloat(ShaderParameterNames.ClearCoatRoughness, clearCoatRoughness);
        }
    }

    private static void ApplyUnlitTextureOverrides(
        MaterialPropertyBlock propertyBlock,
        MaterialAsset materialAsset,
        MaterialDefinition definition,
        MaterialInstanceData materialInstanceData,
        Func<Guid, MaterialAsset> parentResolver)
    {
        Color tintColorOverride = default;
        bool hasTintOverride = TryGetOverrideValue(definition, materialInstanceData, "tint_color", out var tintOverride)
            && tintOverride.TryGetColor(out tintColorOverride);

        float alphaValueOverride = 1.0f;
        bool canApplyAlpha = CanApplyUnlitAlphaOverride(materialAsset, parentResolver);
        bool hasAlphaOverride = canApplyAlpha
            && TryGetOverrideValue(definition, materialInstanceData, "alpha", out var alphaOverride)
            && alphaOverride.TryGetFloat(out alphaValueOverride);

        if (!hasTintOverride && !hasAlphaOverride)
        {
            return;
        }

        Color tintColor = hasTintOverride
            ? tintColorOverride
            : GetEffectiveColor(materialAsset, "tint_color", Color.White, parentResolver);
        float alpha = hasAlphaOverride
            ? alphaValueOverride
            : GetEffectiveFloat(materialAsset, "alpha", 1.0f, parentResolver);

        propertyBlock.SetVector4(ShaderParameterNames.TintColor, tintColor.ToVector4());
        propertyBlock.SetFloat(ShaderParameterNames.Alpha, alpha);
    }

    private static bool TryGetOverrideValue(
        MaterialDefinition definition,
        MaterialInstanceData materialInstanceData,
        string propertyKey,
        out MaterialValue value)
    {
        if (materialInstanceData.TryGetPropertyOverride(propertyKey, out value!))
        {
            return true;
        }

        var propertyDefinition = definition.GetRequiredProperty(propertyKey);
        for (int i = 0; i < propertyDefinition.LegacyAliases.Count; i++)
        {
            if (materialInstanceData.TryGetPropertyOverride(propertyDefinition.LegacyAliases[i], out value!))
            {
                return true;
            }
        }

        value = null!;
        return false;
    }

    private static bool CanApplyUnlitAlphaOverride(
        MaterialAsset materialAsset,
        Func<Guid, MaterialAsset> parentResolver)
    {
        if (materialAsset.IsTransparent
            || materialAsset.Queue == RenderQueue.Transparent
            || string.Equals(materialAsset.BlendStateName, MaterialAsset.DefaultBlendStateName, StringComparison.OrdinalIgnoreCase) == false)
        {
            return true;
        }

        return GetEffectiveFloat(materialAsset, "alpha", 1.0f, parentResolver) < 0.999f;
    }

    private static Color GetEffectiveColor(
        MaterialAsset materialAsset,
        string propertyKey,
        Color fallback,
        Func<Guid, MaterialAsset> parentResolver)
    {
        var value = materialAsset.GetPropertyValueOrDefault(propertyKey, parentResolver);
        return value != null && value.TryGetColor(out var color)
            ? color
            : fallback;
    }

    private static float GetEffectiveFloat(
        MaterialAsset materialAsset,
        string propertyKey,
        float fallback,
        Func<Guid, MaterialAsset> parentResolver)
    {
        var value = materialAsset.GetPropertyValueOrDefault(propertyKey, parentResolver);
        return value != null && value.TryGetFloat(out var floatValue)
            ? floatValue
            : fallback;
    }
}