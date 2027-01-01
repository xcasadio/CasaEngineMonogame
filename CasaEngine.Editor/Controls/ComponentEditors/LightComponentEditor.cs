using System;
using System.Collections.Generic;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

public sealed class LightComponentEditor : TransformComponentEditor
{
    private static readonly HashSet<string> AlwaysShownPropertyNames = new(StringComparer.Ordinal)
    {
        nameof(LightComponent.Type),
        nameof(LightComponent.Color),
        nameof(LightComponent.SpecularColor),
        nameof(LightComponent.Intensity),
        nameof(LightComponent.CastShadows),
        nameof(LightComponent.LightingLayers),
    };

    private LightComponent LightComponent => (LightComponent)Component;

    public LightComponentEditor(MGWindow window, LightComponent component, Action refreshRequested = null)
        : base(window, component, refreshRequested)
    {
    }

    /// <summary>The Light section: the range for point and spot lights, the cone angles for spot lights only.</summary>
    protected override void AddAdditionalSections(InspectorBuilder builder)
    {
        LightType type = LightComponent.Type;
        AddGenericSection(builder, LightComponent, "Light", includeProperty: property =>
            AlwaysShownPropertyNames.Contains(property.Name)
            || (property.Name == nameof(LightComponent.Range) && type != LightType.Directional)
            || (type == LightType.Spot
                && property.Name is nameof(LightComponent.InnerConeAngleDegrees) or nameof(LightComponent.OuterConeAngleDegrees)));
    }

    // The rows depend on the type: show them again when it changes (and when the change is undone or redone).
    protected override void OnPropertyApplied(string propertyName)
    {
        if (propertyName == nameof(LightComponent.Type))
        {
            RefreshRequested?.Invoke();
        }
    }
}
