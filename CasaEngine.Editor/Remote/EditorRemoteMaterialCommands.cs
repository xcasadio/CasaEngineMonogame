using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using CasaEngine.Core.Serialization;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Materials;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Definitions;
using CasaEngine.Framework.Materials.Runtime;
using CasaEngine.Framework.Materials.Serialization;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using CasaEngine.Remote;
using static CasaEngine.Editor.Remote.EditorRemoteGuards;

namespace CasaEngine.Editor.Remote;

/// <summary>Material commands (ADR-0093, plan T2.2).</summary>
internal static class EditorRemoteMaterialCommands
{
    public const string DefaultDefinitionId = "lit-diffuse";
    public const string TextureAssetType = "texture";
    public const string CubeMapAssetType = "dds";

    private const string AssetArgument = "{\"type\":\"string\",\"description\":\"Material asset id (GUID) or project-relative .material file.\"}";

    public static void Register(RemoteCommandRegistry registry, IEditorRemoteHost host)
    {
        registry.Register(new RemoteCommand(
            "material.create",
            "Creates <folder>/<name>.material from a material definition (default 'lit-diffuse') and adds it to the asset catalog. Never overwrites a file or reuses a catalogued name.",
            "{\"type\":\"object\",\"properties\":{\"name\":{\"type\":\"string\"},\"folder\":{\"type\":\"string\",\"description\":\"Existing project folder, '' for the root.\"},\"definition\":{\"type\":\"string\",\"description\":\"Built-in definition id, or the asset id or project-relative file of a .matdef.\"}},\"required\":[\"name\",\"folder\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RemoteNewAssetFile file = EditorRemoteAssetCreation.Prepare(host.ProjectDirectory, call.GetString("folder", 260), call.GetString("name", 64), EditorRemoteAssetTypes.Material);
                string definitionId = ResolveDefinitionId(call.GetOptionalString("definition", 260) ?? DefaultDefinitionId);
                MaterialAsset material = ProjectMaterialCreation.Create(definitionId, file.Name, file.RelativeFile);
                EditorRemoteAssetCreation.Reserve(file.FullPath);
                try
                {
                    EditorAssetCatalogService.Add(material);
                    EditorAssetWriterService.SaveAsset(file.RelativeFile, material);
                    host.SaveAssetCatalog();
                }
                catch
                {
                    EditorAssetCatalogService.TryRemoveEntry(material.Id, out _);
                    File.Delete(file.FullPath);
                    throw;
                }
                call.Succeed(new { asset_id = material.Id, file = file.RelativeFile.Replace('\\', '/') });
            }));

        registry.Register(new RemoteCommand(
            "material.get",
            "Opens a material in its panel and reads its properties (key, type, effective value, whether it is set locally, bounds and enum options) and its render states (render_states: blend, depth-stencil, rasterizer and sampler state names, depth bias terms).",
            "{\"type\":\"object\",\"properties\":{\"asset\":" + AssetArgument + "},\"required\":[\"asset\"],\"additionalProperties\":false}",
            readOnly: true,
            destructive: false,
            call =>
            {
                RemoteAssetReference asset = OpenMaterial(call, host);
                call.Succeed(new
                {
                    asset_id = asset.Info.Id,
                    properties = host.GetMaterialProperties(asset.Info.Id),
                    render_states = ToResult(host.GetMaterialRenderStates(asset.Info.Id)),
                });
            }));

        registry.Register(new RemoteCommand(
            "material.set_property",
            "Sets a material property through the material panel's undo history (history.undo with context = the material id). Values: numbers, true/false, [r,g,b(,a)] colours, [x,y,z] vectors, texture asset ids (a .dds asset for the reflection cube map), enum option values, text. Bounds come from the material definition.",
            "{\"type\":\"object\",\"properties\":{\"asset\":" + AssetArgument + ",\"property\":{\"type\":\"string\"},\"value\":{}},\"required\":[\"asset\",\"property\",\"value\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RemoteAssetReference asset = OpenMaterial(call, host);
                string property = call.GetString("property", 128);
                string raw = ToRawValue(call.GetArgument("value"));
                if (!host.TrySetMaterialProperty(asset.Info.Id, property, raw, Validate, out string error))
                {
                    throw new RemoteArgumentException(error);
                }

                call.Succeed(new { asset_id = asset.Info.Id, property });
            }));

        registry.Register(new RemoteCommand(
            "material.set_render_states",
            "Sets render states of a material through the material panel's undo history, as one entry (history.undo with context = the material id): blend_state, depth_stencil_state, rasterizer_state, sampler_state (names of the material asset), depth_bias in [-1, 1] and slope_scale_depth_bias in [-100, 100] (a negative bias brings the surface closer to the camera; one unit depends on the graphics backend). At least one; the others keep their value. Nothing changes when one is refused.",
            "{\"type\":\"object\",\"properties\":{\"asset\":" + AssetArgument + ",\"blend_state\":{\"type\":\"string\"},\"depth_stencil_state\":{\"type\":\"string\"},\"rasterizer_state\":{\"type\":\"string\"},\"sampler_state\":{\"type\":\"string\"},\"depth_bias\":{\"type\":\"number\",\"minimum\":-1,\"maximum\":1},\"slope_scale_depth_bias\":{\"type\":\"number\",\"minimum\":-100,\"maximum\":100}},\"required\":[\"asset\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                MaterialAssetInspectorPanel.RenderStateSnapshot requested = ReadRenderStateArguments(call, out bool any);
                if (!any)
                {
                    throw new RemoteArgumentException("Give at least one render state.");
                }

                RefuseStatesSetByTheType(
                    EditorRemoteAssets.Resolve(host.ProjectDirectory, call.GetString("asset", 260), EditorRemoteAssetTypes.Material),
                    requested);
                RemoteAssetReference asset = OpenMaterial(call, host);
                MaterialAssetInspectorPanel.RenderStateSnapshot current = host.GetMaterialRenderStates(asset.Info.Id)
                    ?? throw new RemoteRefusedException(RemoteErrorReasons.Failed, $"'{asset.Info.FileName}' is not open: see logs.read.");
                MaterialAssetInspectorPanel.RenderStateSnapshot next = Merge(call, requested, current);
                if (!host.TrySetMaterialRenderStates(asset.Info.Id, next, out string error))
                {
                    throw new RemoteArgumentException(error);
                }

                call.Succeed(new { asset_id = asset.Info.Id, render_states = ToResult(host.GetMaterialRenderStates(asset.Info.Id)) });
            }));

        registry.Register(new RemoteCommand(
            "material.save",
            "Saves one material from its open panel.",
            "{\"type\":\"object\",\"properties\":{\"asset\":" + AssetArgument + "},\"required\":[\"asset\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                RemoteAssetReference asset = OpenMaterial(call, host);
                if (!host.TrySaveAsset(asset.Info.Id, out string error))
                {
                    throw new RemoteRefusedException(RemoteErrorReasons.Failed, error ?? "The material was not saved.");
                }

                call.Succeed(new { saved = true });
            }));

        registry.Register(new RemoteCommand(
            "component.material_override",
            "Sets the material of a static model slot (slot = index from 0), or clears it with material = null. Undoable in the world history.",
            "{\"type\":\"object\",\"properties\":{\"entity_id\":{\"type\":\"string\"},\"component_id\":{\"type\":\"string\"},\"slot\":{\"type\":\"integer\",\"minimum\":0},\"material\":{\"type\":[\"string\",\"null\"]}},\"required\":[\"entity_id\",\"component_id\",\"slot\"],\"additionalProperties\":false}",
            readOnly: false,
            destructive: false,
            call =>
            {
                RequireEditable(host);
                Entity entity = EditorRemoteReadCommands.RequireEntity(host, call.GetGuid("entity_id"));
                Guid componentId = call.GetGuid("component_id");
                if (RemoteWorldModel.FindComponent(entity, componentId) is not StaticModelComponent component)
                {
                    throw new RemoteArgumentException($"Component {componentId} is not a static model of entity {entity.Id}.");
                }

                IReadOnlyList<StaticModelMaterialSlot> slots = component.GetMaterialSlots();
                int slotIndex = call.GetOptionalInt("slot", -1, 0, int.MaxValue);
                if (slotIndex < 0 || slotIndex >= slots.Count)
                {
                    throw new RemoteArgumentException($"Slot {slotIndex} does not exist: the model has {slots.Count} material slot(s).");
                }

                Guid materialId = Guid.Empty;
                if (call.HasArgument("material"))
                {
                    materialId = EditorRemoteAssets.Resolve(host.ProjectDirectory, call.GetString("material", 260), EditorRemoteAssetTypes.Material).Info.Id;
                }

                bool changed = EditorWorldOperations.SetMaterialOverride(EditorRemoteEditCommands.WorldContext, component, slots[slotIndex], materialId);
                host.RefreshWorldViews();
                call.Succeed(new { changed });
            }));
    }

    private static string ResolveDefinitionId(string definition)
    {
        if (definition.EndsWith(Constants.FileNameExtensions.MaterialDefinition, StringComparison.OrdinalIgnoreCase))
        {
            string wanted = definition.Replace('\\', '/');
            foreach (AssetInfo info in AssetCatalog.AssetInfos)
            {
                if (string.Equals(info.FileName.Replace('\\', '/'), wanted, StringComparison.OrdinalIgnoreCase))
                {
                    definition = info.Id.ToString();
                    break;
                }
            }
        }

        try
        {
            return MaterialDefinitionRegistry.GetRequiredById(definition).Id;
        }
        catch (Exception exception) when (exception is KeyNotFoundException or InvalidDataException)
        {
            throw new RemoteArgumentException(
                exception is InvalidDataException ? exception.Message : $"'{definition}' is not a material definition.");
        }
    }

    // A .matdef that fixes how its surface is drawn wins over the .material: setting those states there would do nothing.
    private static void RefuseStatesSetByTheType(RemoteAssetReference asset, MaterialAssetInspectorPanel.RenderStateSnapshot requested)
    {
        string definitionId = File.Exists(asset.FullPath)
            ? JsonHelper.ParseObject(File.ReadAllText(asset.FullPath))["definition_id"]?.ToString()
            : null;
        if (string.IsNullOrWhiteSpace(definitionId)
            || !MaterialDefinitionRegistry.TryGetById(definitionId, out MaterialDefinition definition)
            || definition.Project is not { } project)
        {
            return;
        }

        bool surfaceRefused = project.Surface != null && (requested.BlendState != null || requested.DepthStencilState != null);
        bool facesRefused = (project.Surface != null || project.TwoSided != null) && requested.RasterizerState != null;
        if (surfaceRefused || facesRefused)
        {
            throw new RemoteArgumentException(
                $"The material type '{definition.DisplayName}' sets these states ('surface' and 'two_sided' of its .matdef file): change them there.");
        }
    }

    /// <summary>
    /// The value bounds of ADR-0093 P5 for a material property (security review S2-2): finite numbers inside the
    /// definition's <see cref="MaterialPropertyDefinition.MinValue"/> / <see cref="MaterialPropertyDefinition.MaxValue"/>,
    /// enum values among the options, catalogued texture assets, text of 4096 characters at most. Null when allowed.
    /// </summary>
    public static string Validate(MaterialPropertyDefinition definition, MaterialValue value)
    {
        switch (definition.ValueType)
        {
            case MaterialPropertyType.Float:
                return value.TryGetFloat(out float number) ? CheckNumber(definition, number) : "Expected a number.";
            case MaterialPropertyType.Integer:
                return value.TryGetInteger(out int integer) ? CheckNumber(definition, integer) : "Expected an integer.";
            case MaterialPropertyType.Vector2:
                return value.TryGetVector2(out Vector2 v2) && float.IsFinite(v2.X) && float.IsFinite(v2.Y) ? null : "Expected finite numbers.";
            case MaterialPropertyType.Vector3:
                return value.TryGetVector3(out Vector3 v3) && float.IsFinite(v3.X) && float.IsFinite(v3.Y) && float.IsFinite(v3.Z) ? null : "Expected finite numbers.";
            case MaterialPropertyType.Vector4:
                return value.TryGetVector4(out Vector4 v4) && float.IsFinite(v4.X) && float.IsFinite(v4.Y) && float.IsFinite(v4.Z) && float.IsFinite(v4.W) ? null : "Expected finite numbers.";
            case MaterialPropertyType.Texture:
                if (!value.TryGetTextureId(out Guid textureId))
                {
                    return "Expected a texture asset id.";
                }

                if (textureId == Guid.Empty)
                {
                    return null;
                }

                AssetInfo texture = AssetCatalog.Get(textureId);
                string assetType = texture == null ? null : AssetInfo.InferAssetType(texture.FileName);
                // The compiler loads a cube map for this property only.
                bool isCube = string.Equals(definition.Key, "reflection_texture", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(definition.AssetKind, CubeMapAssetType, StringComparison.OrdinalIgnoreCase);
                return assetType == TextureAssetType || (isCube && assetType == CubeMapAssetType)
                    ? null
                    : $"{textureId} is not a texture asset of the catalog.";
            case MaterialPropertyType.Enum:
                if (!value.TryGetEnum(out string option))
                {
                    return "Expected an option value.";
                }

                for (int i = 0; i < definition.Options.Count; i++)
                {
                    if (string.Equals(definition.Options[i].Value, option, StringComparison.Ordinal))
                    {
                        return null;
                    }
                }

                return $"'{option}' is not an option of '{definition.Key}'.";
            case MaterialPropertyType.String:
                return value.TryGetString(out string text) && (text?.Length ?? 0) <= EditorRemoteValidation.MaxPropertyTextLength
                    ? null
                    : $"Expected a text of {EditorRemoteValidation.MaxPropertyTextLength} characters at most.";
            default:
                return null;
        }
    }

    /// <summary>The text form the material parser reads, from a JSON value: numbers, true/false, arrays as "a,b,c", strings as is.</summary>
    public static string ToRawValue(JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Number:
                return value.GetRawText();
            case JsonValueKind.True:
                return "true";
            case JsonValueKind.False:
                return "false";
            case JsonValueKind.String:
                string text = value.GetString();
                return text.Length <= EditorRemoteValidation.MaxPropertyTextLength
                    ? text
                    : throw new RemoteArgumentException($"A value is limited to {EditorRemoteValidation.MaxPropertyTextLength} characters.");
            case JsonValueKind.Array when value.GetArrayLength() <= 4:
                var builder = new StringBuilder();
                foreach (JsonElement component in value.EnumerateArray())
                {
                    if (component.ValueKind != JsonValueKind.Number)
                    {
                        throw new RemoteArgumentException("Array values hold numbers only.");
                    }

                    builder.Append(builder.Length > 0 ? "," : string.Empty).Append(component.GetRawText());
                }

                return builder.ToString();
            default:
                throw new RemoteArgumentException("A value is a number, true/false, a string or an array of up to 4 numbers.");
        }
    }

    /// <summary>Bound of <c>depth_bias</c> (ADR-0331): one unit moves a surface by 0.5 to 2 of the window depth range on the backends measured.</summary>
    public const float MaxDepthBias = 1.0f;

    /// <summary>Bound of <c>slope_scale_depth_bias</c> (ADR-0331).</summary>
    public const float MaxSlopeScaleDepthBias = 100.0f;

    /// <summary>
    /// The render states given to <c>material.set_render_states</c>, checked (ADR-0331): names among the allowed names of
    /// <see cref="MaterialAsset"/>, bias terms finite and within their bounds. Missing states are left empty (null names, 0).
    /// </summary>
    internal static MaterialAssetInspectorPanel.RenderStateSnapshot ReadRenderStateArguments(RemoteCall call, out bool any)
    {
        string blend = ReadStateName(call, "blend_state", MaterialBase.BlendStateNames);
        string depthStencil = ReadStateName(call, "depth_stencil_state", MaterialBase.DepthStencilStateNames);
        string rasterizer = ReadStateName(call, "rasterizer_state", MaterialBase.RasterizerStateNames);
        string sampler = ReadStateName(call, "sampler_state", MaterialBase.SamplerStateNames);
        float depthBias = ReadBiasTerm(call, "depth_bias", MaxDepthBias);
        float slopeScale = ReadBiasTerm(call, "slope_scale_depth_bias", MaxSlopeScaleDepthBias);
        any = blend != null || depthStencil != null || rasterizer != null || sampler != null
            || call.HasArgument("depth_bias") || call.HasArgument("slope_scale_depth_bias");
        return new MaterialAssetInspectorPanel.RenderStateSnapshot(blend, depthStencil, rasterizer, sampler, depthBias, slopeScale);
    }

    private static MaterialAssetInspectorPanel.RenderStateSnapshot Merge(
        RemoteCall call,
        MaterialAssetInspectorPanel.RenderStateSnapshot requested,
        MaterialAssetInspectorPanel.RenderStateSnapshot current)
        => new(
            requested.BlendState ?? current.BlendState,
            requested.DepthStencilState ?? current.DepthStencilState,
            requested.RasterizerState ?? current.RasterizerState,
            requested.SamplerState ?? current.SamplerState,
            call.HasArgument("depth_bias") ? requested.DepthBias : current.DepthBias,
            call.HasArgument("slope_scale_depth_bias") ? requested.SlopeScaleDepthBias : current.SlopeScaleDepthBias);

    private static object ToResult(MaterialAssetInspectorPanel.RenderStateSnapshot? states)
        => states is not { } value
            ? null
            : new
            {
                blend_state = value.BlendState,
                depth_stencil_state = value.DepthStencilState,
                rasterizer_state = value.RasterizerState,
                sampler_state = value.SamplerState,
                depth_bias = value.DepthBias,
                slope_scale_depth_bias = value.SlopeScaleDepthBias,
            };

    private static string ReadStateName(RemoteCall call, string name, IReadOnlyList<string> allowed)
    {
        string value = call.GetOptionalString(name, 64);
        if (value == null)
        {
            return null;
        }

        for (int i = 0; i < allowed.Count; i++)
        {
            if (string.Equals(allowed[i], value, StringComparison.OrdinalIgnoreCase))
            {
                return allowed[i];
            }
        }

        throw new RemoteArgumentException($"'{value}' is not a value of '{name}'. Allowed values: {string.Join(", ", allowed)}.");
    }

    private static float ReadBiasTerm(RemoteCall call, string name, float bound)
    {
        if (!call.HasArgument(name))
        {
            return 0f;
        }

        JsonElement value = call.GetArgument(name);
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out double number) || !double.IsFinite(number))
        {
            throw new RemoteArgumentException($"Argument '{name}' must be a finite number.");
        }

        if (number < -bound || number > bound)
        {
            throw new RemoteArgumentException(string.Create(CultureInfo.InvariantCulture, $"'{name}' must be within [{-bound}, {bound}]."));
        }

        return (float)number;
    }

    private static string CheckNumber(MaterialPropertyDefinition definition, float number)
    {
        if (!float.IsFinite(number))
        {
            return "Expected a finite number.";
        }

        if ((definition.MinValue.HasValue && number < definition.MinValue.Value) || (definition.MaxValue.HasValue && number > definition.MaxValue.Value))
        {
            return string.Create(CultureInfo.InvariantCulture, $"'{definition.Key}' must be within [{definition.MinValue?.ToString(CultureInfo.InvariantCulture) ?? "-∞"}, {definition.MaxValue?.ToString(CultureInfo.InvariantCulture) ?? "∞"}].");
        }

        return null;
    }

    private static RemoteAssetReference OpenMaterial(RemoteCall call, IEditorRemoteHost host)
    {
        RemoteAssetReference asset = EditorRemoteAssets.Resolve(host.ProjectDirectory, call.GetString("asset", 260), EditorRemoteAssetTypes.Material);
        if (host.OpenAsset(asset.FullPath, asset.Type) == null)
        {
            throw new RemoteRefusedException(RemoteErrorReasons.Failed, $"'{asset.Info.FileName}' could not be opened: see logs.read.");
        }

        return asset;
    }
}
