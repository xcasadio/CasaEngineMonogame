using System;
using System.ComponentModel;
using System.Reflection;
using CasaEngine.Core.Inspection;
using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Editor.Runtime;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// How the editor shows the properties of components and assets in an <see cref="MGInspector"/> (ADR-0308): the same
/// properties as the remote commands (<see cref="EditorPropertyRules"/>), the runtime attributes of
/// <see cref="CasaEngine.Core.Inspection"/> read into ranges, steps and the "Advanced" group, an asset picker for the
/// <c>...AssetId</c> ids and a color picker for the color-like <see cref="Vector3"/> values.
/// </summary>
public static class EditorInspectorOptions
{
    /// <summary>Editor key of the asset picker (<see cref="EditorAssetValueEditor"/>).</summary>
    public const string AssetEditorKey = "asset";

    /// <summary>Editor key of the slider (<see cref="EditorSliderValueEditor{T}"/>) for a <see cref="float"/> or <see cref="int"/> that carries a range (D6 of the inspector adoption plan).</summary>
    public const string SliderEditorKey = "slider";

    /// <summary>
    /// Editor key of the HDR colour picker with an intensity (<see cref="EditorHdrColorValueEditor"/>) for a <see cref="Vector3"/>
    /// colour whose components may go above 1 (ADR-0397).
    /// </summary>
    public const string HdrColorEditorKey = "hdr_color";

    /// <summary>Editor key of the loop override of a particle component: From effect, Loop or Once (ADR-0584).</summary>
    public const string LoopOverrideEditorKey = "loop_override";

    /// <summary>
    /// Options for one inspector. Keep the instance: it caches what it reads per type, so <paramref name="include"/> must give the
    /// same answer for a property every time.
    /// </summary>
    public static InspectorReflectionOptions Create(IInspectorValueWriter writer, Func<PropertyInfo, bool> include = null)
    {
        return new InspectorReflectionOptions
        {
            Writer = writer,
            Include = property => IsEditable(property) && (include?.Invoke(property) ?? true),
            IsAdvanced = property => property.GetCustomAttribute<InspectorAdvancedAttribute>() != null,
            MetadataResolver = GetMetadata,
            EditorKeyResolver = GetEditorKey,
        };
    }

    /// <summary>
    /// The editor's filter, as <see cref="EditorPropertyRules.CanEditProperty"/> and <see cref="EditorPropertyRules.IsSupportedType"/>:
    /// a public setter, not read-only, not one of the properties never edited, and a value type the editor knows.
    /// </summary>
    public static bool IsEditable(PropertyInfo property)
    {
        ArgumentNullException.ThrowIfNull(property);
        if (property.SetMethod is not { IsPublic: true } || property.GetCustomAttribute<ReadOnlyAttribute>()?.IsReadOnly == true)
        {
            return false;
        }

        return !EditorPropertyRules.UnsupportedPropertyNames.Contains(property.Name)
            && EditorPropertyRules.IsSupportedType(property.PropertyType);
    }

    /// <summary>The range and step of <see cref="InspectorRangeAttribute"/> and <see cref="InspectorStepAttribute"/>, or null without them.</summary>
    public static InspectorPropertyMetadata GetMetadata(PropertyInfo property)
    {
        ArgumentNullException.ThrowIfNull(property);
        var range = property.GetCustomAttribute<InspectorRangeAttribute>();
        var step = property.GetCustomAttribute<InspectorStepAttribute>();
        if (range == null && step == null)
        {
            return null;
        }

        return new InspectorPropertyMetadata
        {
            Minimum = range?.Minimum,
            Maximum = range?.Maximum,
            Step = step?.Step,
        };
    }

    /// <summary><see cref="AssetEditorKey"/> for a <see cref="Guid"/> named <c>...AssetId</c>, the color key for a color-like <see cref="Vector3"/>, else null.</summary>
    public static string GetEditorKey(PropertyInfo property)
    {
        ArgumentNullException.ThrowIfNull(property);
        Type valueType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        if (property.DeclaringType == typeof(SkinnedMeshComponent) && property.Name == nameof(SkinnedMeshComponent.SkinnedMeshAssetId))
        {
            return EntityDetailsPanel.GetAssetEditorKey("model");
        }

        if (property.DeclaringType == typeof(ParticleSystemComponent) && property.Name == nameof(ParticleSystemComponent.LoopingOverride))
        {
            return LoopOverrideEditorKey;
        }

        if (valueType == typeof(Guid) && property.Name.EndsWith("AssetId", StringComparison.OrdinalIgnoreCase))
        {
            return AssetEditorKey;
        }

        if (valueType == typeof(Vector3)
            && (HasColorIndicator(property.Name) || HasColorIndicator(property.GetCustomAttribute<DisplayNameAttribute>()?.DisplayName)))
        {
            return InspectorEditorRegistry.ColorEditorKey;
        }

        return null;
    }

    /// <summary>The default editors of MGUI and the editor's own (the asset picker).</summary>
    public static InspectorEditorRegistry CreateEditorRegistry()
    {
        InspectorEditorRegistry registry = InspectorEditorRegistry.CreateDefault();
        RegisterColorEditor<Color>(registry, null);
        RegisterColorEditor<Color>(registry, InspectorEditorRegistry.ColorEditorKey);
        RegisterColorEditor<Vector3>(registry, InspectorEditorRegistry.ColorEditorKey);
        RegisterColorEditor<Vector4>(registry, InspectorEditorRegistry.ColorEditorKey);
        RegisterColorEditor<System.Numerics.Vector3>(registry, InspectorEditorRegistry.ColorEditorKey);
        RegisterColorEditor<System.Numerics.Vector4>(registry, InspectorEditorRegistry.ColorEditorKey);
        registry.Register<Guid>(AssetEditorKey, EditorAssetValueEditor.Create);
        registry.Register<float>(SliderEditorKey, window => new EditorSliderValueEditor<float>(window));
        registry.Register<int>(SliderEditorKey, window => new EditorSliderValueEditor<int>(window));
        registry.Register<Vector3>(HdrColorEditorKey, window => new EditorHdrColorValueEditor(window));
        registry.Register<bool?>(LoopOverrideEditorKey, window => new LoopOverrideValueEditor(window));
        registry.Register<LightingLayers>(window => new LightingLayersValueEditor(window));
        registry.Register<Color?>(window => new EditorOptionalColorValueEditor(window));
        registry.Register<float?>(window => new EditorOptionalNumberValueEditor<float>(window));
        registry.Register<int?>(window => new EditorOptionalNumberValueEditor<int>(window));
        registry.Register<byte?>(window => new EditorOptionalNumberValueEditor<byte>(window));
        return registry;
    }

    // The colour editor of MGUI, with its field made a colour field of the editor.
    private static void RegisterColorEditor<T>(InspectorEditorRegistry registry, string editorKey)
        => registry.Register(typeof(T), editorKey, window =>
        {
            var editor = new InspectorColorEditor<T>(window);
            EditorColorPicks.Configure((MGColorField)editor.Element);
            return editor;
        });

    // Same rule as ComponentEditorBase.IsColorLikeProperty.
    private static bool HasColorIndicator(string value)
        => !string.IsNullOrWhiteSpace(value)
           && (value.Contains("color", StringComparison.OrdinalIgnoreCase) || value.Contains("tint", StringComparison.OrdinalIgnoreCase));
}
