using System;
using System.Collections.Generic;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The Inspector of a static model component: the model asset, then one group per material slot of the loaded model (the material
/// override, and what the slot shows). Every change is one history entry, and rebuilds the details.
/// </summary>
public sealed class StaticModelComponentEditor : TransformComponentEditor
{
    private static readonly HashSet<string> StaticModelExcludedPropertyNames = new(TransformExcludedPropertyNames, StringComparer.OrdinalIgnoreCase)
    {
        nameof(StaticModelComponent.StaticModelAssetId),
        nameof(StaticModelComponent.MaterialOverrides),
    };

    private StaticModelComponent StaticModelComponent => (StaticModelComponent)Component;

    public StaticModelComponentEditor(MGWindow window, StaticModelComponent component, Action refreshRequested = null)
        : base(window, component, refreshRequested)
    {
    }

    protected override void AddAdditionalSections(InspectorBuilder builder)
    {
        AddModelCategory(builder);
        AddMaterialsCategory(builder);
        AddGenericSection(builder, StaticModelComponent, "Properties", StaticModelExcludedPropertyNames);
    }

    private void AddModelCategory(InspectorBuilder builder)
    {
        var category = builder.Category("Model");
        category.Property(
            "ModelAsset",
            CreateAssetChoiceProperty(
                    "Model Asset",
                    () => StaticModelComponent.StaticModelAssetId,
                    nextValue => StaticModelComponent.StaticModelAssetId = nextValue,
                    RefreshRequested)
                .WithEditorKey(EntityDetailsPanel.GetAssetEditorKey("staticmodel")),
            "Model Asset");
    }

    private void AddMaterialsCategory(InspectorBuilder builder)
    {
        var category = builder.Category("Materials").ExpandedByDefault(false);
        if (StaticModelComponent.StaticModel == null)
        {
            category.CustomRow("Message", CreateMessage("Mesh and material metadata become available once the static model is loaded in the world."), spansRow: true);
            return;
        }

        var slots = StaticModelComponent.GetMaterialSlots();
        if (slots.Count == 0)
        {
            category.CustomRow("Message", CreateMessage("This static model does not expose any material slot."), spansRow: true);
            return;
        }

        for (int i = 0; i < slots.Count; i++)
        {
            AddMaterialSlotGroup(category, $"Slot{i}", StaticModelComponent, slots[i], RefreshRequested);
        }

        string orphanOverrideMessage = BuildOrphanOverrideMessage();
        if (!string.IsNullOrWhiteSpace(orphanOverrideMessage))
        {
            category.CustomRow("Orphans", CreateMessage(orphanOverrideMessage), spansRow: true);
        }
    }

    private string BuildOrphanOverrideMessage()
    {
        var orphanOverrides = StaticModelComponent.GetOrphanMaterialOverrides();
        if (orphanOverrides.Count == 0)
        {
            return string.Empty;
        }

        var slotNames = new List<string>();
        for (int i = 0; i < orphanOverrides.Count; i++)
        {
            var slotName = orphanOverrides[i].SlotName;
            if (string.IsNullOrWhiteSpace(slotName))
            {
                slotName = $"slot #{orphanOverrides[i].SlotIndex + 1}";
            }

            slotNames.Add(slotName);
        }

        return $"Stored overrides without a matching slot are kept for reimport compatibility: {string.Join(", ", slotNames)}.";
    }
}
