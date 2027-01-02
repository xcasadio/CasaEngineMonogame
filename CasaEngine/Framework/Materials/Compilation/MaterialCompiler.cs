using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using XnaTextureCube = Microsoft.Xna.Framework.Graphics.TextureCube;

namespace CasaEngine.Framework.Materials.Compilation;

public sealed class MaterialCompiler
{
    public delegate MaterialBase RuntimeMaterialFactory(
        MaterialAsset materialAsset,
        MaterialDefinition definition,
        IReadOnlyDictionary<string, MaterialValue> effectiveValues,
        IReadOnlyDictionary<string, Texture2D> resolvedTextures,
        AssetContentManager assetContentManager);

    // Declared before RuntimeMaterialFactories: static field initializers run in declaration order, and
    // CreateRuntimeMaterialFactories() below reads this field to seed the "lit-diffuse" entry.
    private static readonly RuntimeMaterialFactory LitDiffuseFactory =
        (materialAsset, definition, effectiveValues, resolvedTextures, assetContentManager) =>
            CreateLitDiffuseMaterial(materialAsset, definition, effectiveValues, resolvedTextures, assetContentManager, textureHolds: null, report: null);

    private static readonly RuntimeMaterialFactory LitPbrFactory =
        (materialAsset, definition, effectiveValues, resolvedTextures, assetContentManager) =>
            CreateLitPbrMaterial(materialAsset, definition, effectiveValues, resolvedTextures);

    private static readonly object RuntimeMaterialFactoryLock = new();
    private static readonly Dictionary<string, RuntimeMaterialFactory> RuntimeMaterialFactories =
        CreateRuntimeMaterialFactories();

    // The missing references already reported, by material and referenced asset: an editor preview compiles at each change.
    private readonly HashSet<(Guid Material, Guid Asset)> _reportedReferences = new();

    private delegate void MissingReference(string role, Guid assetId, string cause);

    public CompiledMaterial Compile(MaterialAsset materialAsset, AssetContentManager assetContentManager)
        => CompileBoth(materialAsset, assetContentManager).CompiledMaterial;

    public MaterialBase CompileRuntimeMaterial(MaterialAsset materialAsset, AssetContentManager assetContentManager)
        => CompileBoth(materialAsset, assetContentManager).RuntimeMaterial;

    /// <summary>
    /// Compiles <paramref name="materialAsset"/>. Every texture and cubemap it reads is acquired through
    /// <see cref="AssetContentManager.Acquire{T}"/> and returned as <c>TextureHolds</c> (ADR-0037): the caller
    /// owns those holds and must dispose them once the compiled material is no longer needed, or on failure
    /// of this call itself, to avoid leaking the acquired images. A caller that discards them (the public
    /// <see cref="Compile"/> and <see cref="CompileRuntimeMaterial"/> convenience wrappers) keeps every
    /// resolved image loaded for as long as the process runs, same as before this asset held a counted handle.
    /// </summary>
    internal (CompiledMaterial CompiledMaterial, MaterialBase RuntimeMaterial, IReadOnlyList<IDisposable> TextureHolds) CompileBoth(
        MaterialAsset materialAsset,
        AssetContentManager assetContentManager)
    {
        ArgumentNullException.ThrowIfNull(materialAsset);
        ArgumentNullException.ThrowIfNull(assetContentManager);

        var textureHolds = new List<IDisposable>();
        MissingReference report = (role, assetId, cause) => ReportMissingReference(materialAsset, role, assetId, cause);
        try
        {
            var definition = materialAsset.GetRequiredDefinition();
            var effectiveValues = BuildEffectiveValues(materialAsset, definition, assetContentManager, report);
            var resolvedTextures = BuildResolvedTextures(definition, effectiveValues, assetContentManager, textureHolds, report);
            var runtimeMaterial = CreateRuntimeMaterial(materialAsset, definition, effectiveValues, resolvedTextures, assetContentManager, textureHolds, report);
            var compiledTextureBindings = BuildCompiledTextureBindings(definition, effectiveValues, resolvedTextures, runtimeMaterial);

            var compiledMaterial = new CompiledMaterial(
                definitionId: definition.Id,
                effectiveShader: EffectiveShaderResolver.Resolve(runtimeMaterial),
                properties: BuildCompiledProperties(definition, effectiveValues),
                textures: resolvedTextures,
                textureBindings: compiledTextureBindings,
                sourceAssetId: materialAsset.Id,
                name: materialAsset.Name,
                features: RenderFeatureResolver.ResolveMaterialFeatures(runtimeMaterial),
                blendState: runtimeMaterial.BlendState,
                depthStencilState: runtimeMaterial.DepthStencilState,
                rasterizerState: runtimeMaterial.RasterizerState,
                samplerState: runtimeMaterial.SamplerState,
                isTransparent: runtimeMaterial.IsTransparent,
                queue: runtimeMaterial.Queue,
                castShadows: runtimeMaterial.CastShadows,
                receiveShadows: runtimeMaterial.ReceiveShadows,
                depthBiasedRasterizerState: runtimeMaterial.DepthBiasedRasterizerState);

            return (compiledMaterial, runtimeMaterial, textureHolds);
        }
        catch
        {
            foreach (var textureHold in textureHolds)
            {
                textureHold.Dispose();
            }

            throw;
        }
    }

    public static IDisposable RegisterRuntimeMaterialFactory(string definitionId, RuntimeMaterialFactory factory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(definitionId);
        ArgumentNullException.ThrowIfNull(factory);

        lock (RuntimeMaterialFactoryLock)
        {
            RuntimeMaterialFactories.TryGetValue(definitionId, out var previousFactory);
            RuntimeMaterialFactories[definitionId] = factory;

            return new ScopedRegistration(() =>
            {
                lock (RuntimeMaterialFactoryLock)
                {
                    if (previousFactory is null)
                    {
                        RuntimeMaterialFactories.Remove(definitionId);
                    }
                    else
                    {
                        RuntimeMaterialFactories[definitionId] = previousFactory;
                    }
                }
            });
        }
    }

    private void ReportMissingReference(MaterialAsset materialAsset, string role, Guid assetId, string cause)
    {
        Guid materialId = materialAsset.AssetId != Guid.Empty ? materialAsset.AssetId : materialAsset.Id;
        lock (_reportedReferences)
        {
            if (!_reportedReferences.Add((materialId, assetId)))
            {
                return;
            }
        }

        Logs.WriteWarning($"Material '{materialAsset.Name}': the {role} {assetId} cannot be loaded: {cause}");
    }

    private static IReadOnlyDictionary<string, MaterialValue> BuildEffectiveValues(
        MaterialAsset materialAsset,
        MaterialDefinition definition,
        AssetContentManager assetContentManager,
        MissingReference report)
    {
        var values = new Dictionary<string, MaterialValue>(StringComparer.OrdinalIgnoreCase);
        var resolvedParents = new Dictionary<Guid, MaterialAsset>();
        var authoringMaterialCache = assetContentManager.RuntimeContext?.MaterialAuthoringCache;

        MaterialAsset ResolveParent(Guid assetId)
        {
            if (resolvedParents.TryGetValue(assetId, out var cachedMaterial))
            {
                return cachedMaterial;
            }

            try
            {
                cachedMaterial = authoringMaterialCache != null
                    ? authoringMaterialCache.GetOrLoad(assetId, assetContentManager)
                    : assetContentManager.LoadCopy<MaterialAsset>(assetId);
                if (cachedMaterial == null)
                {
                    report("parent material", assetId, "no asset");
                }
            }
            catch (Exception exception)
            {
                report("parent material", assetId, exception.Message);
                cachedMaterial = null;
            }

            resolvedParents[assetId] = cachedMaterial;
            return cachedMaterial;
        }

        for (int i = 0; i < definition.Properties.Count; i++)
        {
            var propertyDefinition = definition.Properties[i];
            var value = materialAsset.GetPropertyValueOrDefault(propertyDefinition.Key, ResolveParent);
            if (value is null)
            {
                throw new InvalidOperationException(
                    $"Material asset '{materialAsset.Name}' is missing the required property '{propertyDefinition.Key}'.");
            }

            values.Add(propertyDefinition.Key, value);
        }

        return values;
    }

    private static Dictionary<string, Texture2D> BuildResolvedTextures(
        MaterialDefinition definition,
        IReadOnlyDictionary<string, MaterialValue> effectiveValues,
        AssetContentManager assetContentManager,
        List<IDisposable> textureHolds,
        MissingReference report)
    {
        var textures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < definition.Properties.Count; i++)
        {
            var propertyDefinition = definition.Properties[i];
            if (propertyDefinition.ValueType != MaterialPropertyType.Texture)
            {
                continue;
            }

            if (IsTextureCubeProperty(propertyDefinition))
            {
                textures.Add(propertyDefinition.Key, null);
                continue;
            }

            var textureAssetId = GetTextureId(effectiveValues[propertyDefinition.Key], propertyDefinition.Key);
            textures.Add(propertyDefinition.Key, ResolveTextureResource(textureAssetId, propertyDefinition.Key, assetContentManager, textureHolds, report));
        }

        return textures;
    }

    private static IEnumerable<KeyValuePair<string, CompiledMaterialTextureBinding>> BuildCompiledTextureBindings(
        MaterialDefinition definition,
        IReadOnlyDictionary<string, MaterialValue> effectiveValues,
        IReadOnlyDictionary<string, Texture2D> resolvedTextures,
        MaterialBase runtimeMaterial)
    {
        for (int i = 0; i < definition.Properties.Count; i++)
        {
            var propertyDefinition = definition.Properties[i];
            if (propertyDefinition.ValueType != MaterialPropertyType.Texture)
            {
                continue;
            }

            var textureAssetId = GetTextureId(effectiveValues[propertyDefinition.Key], propertyDefinition.Key);
            if (IsTextureCubeProperty(propertyDefinition))
            {
                var reflectionCube = runtimeMaterial is LitDiffuseMaterial litMaterial
                    ? litMaterial.ReflectionCube
                    : null;
                yield return new KeyValuePair<string, CompiledMaterialTextureBinding>(
                    propertyDefinition.Key,
                    new CompiledMaterialTextureBinding(
                        textureAssetId,
                        CompiledMaterialTextureBindingKind.TextureCube,
                        textureCube: reflectionCube));
                continue;
            }

            resolvedTextures.TryGetValue(propertyDefinition.Key, out var texture);
            yield return new KeyValuePair<string, CompiledMaterialTextureBinding>(
                propertyDefinition.Key,
                new CompiledMaterialTextureBinding(
                    textureAssetId,
                    CompiledMaterialTextureBindingKind.Texture2D,
                    texture: texture));
        }
    }

    private static IEnumerable<KeyValuePair<string, MaterialValue>> BuildCompiledProperties(
        MaterialDefinition definition,
        IReadOnlyDictionary<string, MaterialValue> effectiveValues)
    {
        for (int i = 0; i < definition.Properties.Count; i++)
        {
            var propertyDefinition = definition.Properties[i];
            if (propertyDefinition.ValueType == MaterialPropertyType.Texture)
            {
                continue;
            }

            yield return new KeyValuePair<string, MaterialValue>(propertyDefinition.Key, effectiveValues[propertyDefinition.Key]);
        }
    }

    private static MaterialBase CreateRuntimeMaterial(
        MaterialAsset materialAsset,
        MaterialDefinition definition,
        IReadOnlyDictionary<string, MaterialValue> effectiveValues,
        IReadOnlyDictionary<string, Texture2D> resolvedTextures,
        AssetContentManager assetContentManager,
        List<IDisposable> textureHolds,
        MissingReference report)
    {
        if (definition.Project != null)
        {
            return CreateParameterMaterial(materialAsset, definition, effectiveValues, resolvedTextures);
        }

        RuntimeMaterialFactory factory;
        lock (RuntimeMaterialFactoryLock)
        {
            if (!RuntimeMaterialFactories.TryGetValue(definition.Id, out factory!))
            {
                throw new NotSupportedException(
                    $"Material compiler does not support material definition '{definition.Id}' yet.");
            }
        }

        // The built-in factories resolve their own cubemap (not carried by resolvedTextures, a Texture2D
        // dictionary) through this compiler's texture handles, so they are called directly instead of through
        // the RuntimeMaterialFactory delegate, whose public shape a registered override must keep matching.
        // A registered override does not receive textureHolds: it resolves its own textures, exactly as the
        // built-in factories did before ADR-0037.
        if (ReferenceEquals(factory, LitDiffuseFactory))
        {
            return CreateLitDiffuseMaterial(materialAsset, definition, effectiveValues, resolvedTextures, assetContentManager, textureHolds, report);
        }


        return factory(materialAsset, definition, effectiveValues, resolvedTextures, assetContentManager);
    }

    private static Dictionary<string, RuntimeMaterialFactory> CreateRuntimeMaterialFactories()
        => new(StringComparer.OrdinalIgnoreCase)
        {
            ["lit-diffuse"] = LitDiffuseFactory,
            ["unlit-texture"] = CreateUnlitTextureMaterial,
            ["lit-pbr"] = LitPbrFactory,
        };

    private static MaterialBase CreateLitDiffuseMaterial(
        MaterialAsset materialAsset,
        MaterialDefinition definition,
        IReadOnlyDictionary<string, MaterialValue> effectiveValues,
        IReadOnlyDictionary<string, Texture2D> resolvedTextures,
        AssetContentManager assetContentManager,
        List<IDisposable> textureHolds,
        MissingReference report)
    {
        var material = new LitDiffuseMaterial();
        ApplyCommonSettings(materialAsset, material, definition, effectiveValues);

        material.BasColorAssetId = GetTextureId(effectiveValues["base_color_texture"], "base_color_texture");
        material.BasColor = resolvedTextures["base_color_texture"];
        material.NormalMapAssetId = GetTextureId(effectiveValues["normal_texture"], "normal_texture");
        material.NormalMap = resolvedTextures["normal_texture"];
        material.DetailTextureAssetId = GetTextureId(effectiveValues["detail_texture"], "detail_texture");
        material.DetailTexture = resolvedTextures["detail_texture"];
        material.DetailTiling = GetFloat(effectiveValues["detail_tiling"], "detail_tiling");
        material.ReflectionCubeAssetId = GetTextureId(effectiveValues["reflection_texture"], "reflection_texture");
        material.ReflectionCube = ResolveTextureCubeResource(material.ReflectionCubeAssetId, assetContentManager, textureHolds, report);
        material.DiffuseColor = GetColor(effectiveValues["diffuse_color"], "diffuse_color");
        material.AlphaCutoff = GetFloat(effectiveValues["alpha_cutoff"], "alpha_cutoff");
        material.AmbientColor = GetVector3(effectiveValues["ambient_color"], "ambient_color");
        material.EmissiveColor = GetVector3(effectiveValues["emissive_color"], "emissive_color");
        material.SpecularColor = GetVector3(effectiveValues["specular_color"], "specular_color");
        material.SpecularPower = GetFloat(effectiveValues["specular_power"], "specular_power");
        material.UseSceneReflectionCube = GetBoolean(effectiveValues["use_scene_reflection_cube"], "use_scene_reflection_cube");
        material.ReflectionAddAmount = GetFloat(effectiveValues["reflection_add_amount"], "reflection_add_amount");
        material.ReflectionMultiplyBase = GetFloat(effectiveValues["reflection_multiply_base"], "reflection_multiply_base");
        material.ReflectionMultiplyFactor = GetFloat(effectiveValues["reflection_multiply_factor"], "reflection_multiply_factor");

        return material;
    }

    // Every lit-pbr texture is a plain Texture2D already resolved, and held, by BuildResolvedTextures (ADR-0037): unlike the
    // lit-diffuse cubemap, nothing is left for the factory to acquire, so it needs neither the content manager nor the holds.
    private static LitPbrMaterial CreateLitPbrMaterial(
        MaterialAsset materialAsset,
        MaterialDefinition definition,
        IReadOnlyDictionary<string, MaterialValue> effectiveValues,
        IReadOnlyDictionary<string, Texture2D> resolvedTextures)
    {
        var material = new LitPbrMaterial();
        ApplyCommonSettings(materialAsset, material, definition, effectiveValues);

        material.BaseColorTextureAssetId = GetTextureId(effectiveValues["base_color_texture"], "base_color_texture");
        material.BaseColorTexture = resolvedTextures["base_color_texture"];
        material.NormalTextureAssetId = GetTextureId(effectiveValues["normal_texture"], "normal_texture");
        material.NormalTexture = resolvedTextures["normal_texture"];
        material.MetallicRoughnessTextureAssetId = GetTextureId(effectiveValues["metallic_roughness_texture"], "metallic_roughness_texture");
        material.MetallicRoughnessTexture = resolvedTextures["metallic_roughness_texture"];
        material.OcclusionTextureAssetId = GetTextureId(effectiveValues["occlusion_texture"], "occlusion_texture");
        material.OcclusionTexture = resolvedTextures["occlusion_texture"];
        material.EmissiveTextureAssetId = GetTextureId(effectiveValues["emissive_texture"], "emissive_texture");
        material.EmissiveTexture = resolvedTextures["emissive_texture"];
        material.DetailTextureAssetId = GetTextureId(effectiveValues["detail_texture"], "detail_texture");
        material.DetailTexture = resolvedTextures["detail_texture"];
        material.DetailTiling = GetFloat(effectiveValues["detail_tiling"], "detail_tiling");
        material.BaseColor = GetColor(effectiveValues["base_color"], "base_color");
        material.Metallic = GetFloat(effectiveValues["metallic"], "metallic");
        material.Roughness = GetFloat(effectiveValues["roughness"], "roughness");
        material.EmissiveColor = GetVector3(effectiveValues["emissive_color"], "emissive_color");
        material.EmissiveShadowFactor = GetFloat(effectiveValues["emissive_shadow_factor"], "emissive_shadow_factor");
        material.AmbientColor = GetVector3(effectiveValues["ambient_color"], "ambient_color");
        material.OcclusionStrength = GetFloat(effectiveValues["occlusion_strength"], "occlusion_strength");
        material.NormalScale = GetFloat(effectiveValues["normal_scale"], "normal_scale");
        material.ClearCoat = GetFloat(effectiveValues["clear_coat"], "clear_coat");
        material.ClearCoatRoughness = GetFloat(effectiveValues["clear_coat_roughness"], "clear_coat_roughness");
        material.AlphaCutoff = GetFloat(effectiveValues["alpha_cutoff"], "alpha_cutoff");

        return material;
    }

    private static ParameterMaterial CreateParameterMaterial(
        MaterialAsset materialAsset,
        MaterialDefinition definition,
        IReadOnlyDictionary<string, MaterialValue> effectiveValues,
        IReadOnlyDictionary<string, Texture2D> resolvedTextures)
    {
        var definitionAssetId = Guid.Parse(definition.Id);
        var material = new ParameterMaterial(
            definition.Project, definitionAssetId, AssetCatalog.Get(definitionAssetId)?.FileName ?? definition.DisplayName);
        ApplyCommonSettings(materialAsset, material, definition, effectiveValues);
        if (material.ShaderAssetId == Guid.Empty)
        {
            material.ShaderAssetId = definition.Project.ShaderAssetId;
        }

        for (int i = 0; i < definition.Properties.Count; i++)
        {
            var key = definition.Properties[i].Key;
            if (definition.Properties[i].ValueType == MaterialPropertyType.Texture)
            {
                material.SetTexture(i, resolvedTextures[key]);
            }
            else
            {
                var value = effectiveValues[key];
                // The type may have been read again, with narrower bounds, after the material was.
                if (!MaterialValueBounds.IsFinite(value))
                {
                    // Only code can give one: a file or an object that holds one is refused when it is read.
                    if (MaterialDefinitionRegistry.ShouldWarnIgnoredValue(materialAsset.Id, key))
                    {
                        Logs.WriteWarning(
                            $"Material '{materialAsset.Name}' ({materialAsset.Id}): the value of '{key}' is ignored, the default applies ({MaterialValueBounds.NotFiniteReason}).");
                    }

                    value = definition.Properties[i].GetDefaultMaterialValue();
                }
                else if (value.TryGetFloat(out float number))
                {
                    value = MaterialValue.FromFloat(MaterialValueBounds.Clamp(
                        definition.Properties[i], number, materialAsset.Id, materialAsset.Name, fromObject: false));
                }

                material.SetValue(i, value);
            }
        }

        return material;
    }

    // A material of a type that no file declares, for a preview: every value is the default, every texture is empty.
    internal static ParameterMaterial CreatePreviewMaterial(ProjectMaterialDefinition type, Guid effectId)
    {
        ArgumentNullException.ThrowIfNull(type);

        var definition = new MaterialDefinition(effectId.ToString(), type);
        var values = new Dictionary<string, MaterialValue>(StringComparer.OrdinalIgnoreCase);
        var textures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in definition.Properties)
        {
            if (property.ValueType == MaterialPropertyType.Texture)
            {
                textures.Add(property.Key, null);
            }
            else
            {
                values.Add(property.Key, property.GetDefaultMaterialValue());
            }
        }

        var asset = new MaterialAsset { Name = definition.DisplayName, ShaderAssetId = effectId };
        return CreateParameterMaterial(asset, definition, values, textures);
    }

    private static UnlitTextureMaterial CreateUnlitTextureMaterial(
        MaterialAsset materialAsset,
        MaterialDefinition definition,
        IReadOnlyDictionary<string, MaterialValue> effectiveValues,
        IReadOnlyDictionary<string, Texture2D> resolvedTextures,
        AssetContentManager assetContentManager)
    {
        var material = new UnlitTextureMaterial();
        ApplyCommonSettings(materialAsset, material, definition, effectiveValues);

        material.BasColorAssetId = GetTextureId(effectiveValues["base_color_texture"], "base_color_texture");
        material.BasColor = resolvedTextures["base_color_texture"];
        material.Tint = GetColor(effectiveValues["tint_color"], "tint_color");
        material.Alpha = GetFloat(effectiveValues["alpha"], "alpha");
        material.AlphaCutoff = GetFloat(effectiveValues["alpha_cutoff"], "alpha_cutoff");

        return material;
    }

    private static void ApplyCommonSettings(
        MaterialAsset materialAsset,
        MaterialBase material,
        MaterialDefinition definition,
        IReadOnlyDictionary<string, MaterialValue> effectiveValues)
    {
        var resolvedRenderState = MaterialRenderStateResolver.Resolve(materialAsset, definition, effectiveValues);

        material.Id = materialAsset.Id;
        material.Name = materialAsset.Name;
        material.ShaderAssetId = materialAsset.ShaderAssetId;
        material.IsTransparent = resolvedRenderState.IsTransparent;
        material.Queue = resolvedRenderState.Queue;
        material.CastShadows = materialAsset.CastShadows;
        material.ReceiveShadows = materialAsset.ReceiveShadows;
        material.SetBlendStateByName(resolvedRenderState.BlendStateName);
        material.SetDepthStateByName(resolvedRenderState.DepthStencilStateName);
        material.SetRasterizerStateByName(resolvedRenderState.RasterizerStateName ?? materialAsset.RasterizerStateName);
        material.DepthBias = materialAsset.DepthBias;
        material.SlopeScaleDepthBias = materialAsset.SlopeScaleDepthBias;
        material.SetSamplerStateByName(materialAsset.SamplerStateName);
        ApplyUvTransform(material, effectiveValues);
    }

    // ADR-0324: the texture coordinate transform of a built-in definition. A definition registered without these properties
    // (an override factory, an older custom definition) keeps the identity.
    private static void ApplyUvTransform(MaterialBase material, IReadOnlyDictionary<string, MaterialValue> effectiveValues)
    {
        if (effectiveValues.TryGetValue("uv_offset", out var offset))
        {
            material.UvOffset = GetVector2(offset, "uv_offset");
        }

        if (effectiveValues.TryGetValue("uv_scale", out var scale))
        {
            material.UvScale = GetVector2(scale, "uv_scale");
        }

        if (effectiveValues.TryGetValue("uv_scroll_velocity", out var scrollVelocity))
        {
            material.UvScrollVelocity = GetVector2(scrollVelocity, "uv_scroll_velocity");
        }

        if (effectiveValues.TryGetValue("uv_wrap_rect_min", out var wrapRectMin))
        {
            material.UvWrapRectMin = GetVector2(wrapRectMin, "uv_wrap_rect_min");
        }

        if (effectiveValues.TryGetValue("uv_wrap_rect_max", out var wrapRectMax))
        {
            material.UvWrapRectMax = GetVector2(wrapRectMax, "uv_wrap_rect_max");
        }
    }

    private static Texture2D ResolveTextureResource(
        Guid textureAssetId,
        string propertyKey,
        AssetContentManager assetContentManager,
        List<IDisposable> textureHolds,
        MissingReference report)
    {
        if (textureAssetId == Guid.Empty)
        {
            return null;
        }

        AssetHandle<Assets.Textures.Texture> textureHandle = null;
        try
        {
            textureHandle = assetContentManager.Acquire<Assets.Textures.Texture>(textureAssetId);
            var texture = textureHandle.Asset;
            texture.Load(assetContentManager);
            if (textureHolds != null)
            {
                textureHolds.Add(textureHandle);
            }
            else
            {
                // No caller tracks compiled-material texture holds (Compile/CompileRuntimeMaterial called
                // directly, outside MaterialCache): keep the hold for the life of the process, same as this
                // texture being pinned before ADR-0037.
                textureHandle = null;
            }

            return texture.Resource;
        }
        catch (Exception exception)
        {
            report?.Invoke($"texture '{propertyKey}'", textureAssetId, exception.Message);
            textureHandle?.Dispose();
            return null;
        }
    }

    private static XnaTextureCube ResolveTextureCubeResource(
        Guid textureAssetId,
        AssetContentManager assetContentManager,
        List<IDisposable> textureHolds,
        MissingReference report)
    {
        if (textureAssetId == Guid.Empty)
        {
            return null;
        }

        try
        {
            var textureCubeHandle = assetContentManager.Acquire<XnaTextureCube>(textureAssetId);
            if (textureHolds != null)
            {
                textureHolds.Add(textureCubeHandle);
            }

            return textureCubeHandle.Asset;
        }
        catch (Exception exception)
        {
            report?.Invoke("texture 'reflection_texture'", textureAssetId, exception.Message);
            return null;
        }
    }

    private static bool IsTextureCubeProperty(MaterialPropertyDefinition propertyDefinition)
        => string.Equals(propertyDefinition.Key, "reflection_texture", StringComparison.OrdinalIgnoreCase)
           && string.Equals(propertyDefinition.AssetKind, "dds", StringComparison.OrdinalIgnoreCase);

    private static Guid GetTextureId(MaterialValue value, string propertyKey)
    {
        if (value.TryGetTextureId(out var textureAssetId))
        {
            return textureAssetId;
        }

        throw new InvalidOperationException(
            $"Material value for '{propertyKey}' is not a texture asset id.");
    }

    private static Color GetColor(MaterialValue value, string propertyKey)
    {
        if (value.TryGetColor(out var color))
        {
            return color;
        }

        throw new InvalidOperationException(
            $"Material value for '{propertyKey}' is not a color.");
    }

    private static Vector2 GetVector2(MaterialValue value, string propertyKey)
    {
        if (value.TryGetVector2(out var vector))
        {
            return vector;
        }

        throw new InvalidOperationException(
            $"Material value for '{propertyKey}' is not a Vector2.");
    }

    private static Vector3 GetVector3(MaterialValue value, string propertyKey)
    {
        if (value.TryGetVector3(out var vector))
        {
            return vector;
        }

        throw new InvalidOperationException(
            $"Material value for '{propertyKey}' is not a Vector3.");
    }

    private static bool GetBoolean(MaterialValue value, string propertyKey)
    {
        if (value.TryGetBoolean(out var booleanValue))
        {
            return booleanValue;
        }

        throw new InvalidOperationException(
            $"Material value for '{propertyKey}' is not a boolean.");
    }

    private static float GetFloat(MaterialValue value, string propertyKey)
    {
        if (value.TryGetFloat(out var floatValue))
        {
            return floatValue;
        }

        throw new InvalidOperationException(
            $"Material value for '{propertyKey}' is not a float.");
    }
}