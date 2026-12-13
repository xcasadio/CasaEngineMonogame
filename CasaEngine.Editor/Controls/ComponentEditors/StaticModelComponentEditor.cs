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
            CreateProperty(
                    "Model Asset",
                    () => StaticModelComponent.StaticModelAssetId,
                    nextValue =>
                    {
                        StaticModelComponent.StaticModelAssetId = nextValue;
                        if (StaticModelComponent.Owner?.World is { } world)
                        {
                            StaticModelComponent.InitializeWithWorld(world);
                        }
                    },
                    RefreshRequested)
                .WithEditorKey(EditorInspectorOptions.AssetEditorKey),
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
            StaticModelMaterialSlot slot = slots[i];
            var group = category.Group($"Slot{i}", GetSlotLabel(slot));

            group.Property(
                "Material",
                CreateProperty(
                        GetSlotLabel(slot),
                        () => StaticModelComponent.GetMaterialOverrideAssetId(slot),
                        nextValue =>
                        {
                            if (nextValue == Guid.Empty)
                            {
                                StaticModelComponent.ClearMaterialOverride(slot);
                            }
                            else
                            {
                                StaticModelComponent.SetMaterialOverride(slot, nextValue);
                            }
                        },
                        RefreshRequested)
                    .WithEditorKey(EntityDetailsPanel.GetAssetEditorKey("material"))
                    .WithDefaultValue(Guid.Empty),
                "Override");
            group.Property("Summary", new InspectorProperty<string>(new SlotSummary(this, slot).Get), "Material");
        }

        string orphanOverrideMessage = BuildOrphanOverrideMessage();
        if (!string.IsNullOrWhiteSpace(orphanOverrideMessage))
        {
            category.CustomRow("Orphans", CreateMessage(orphanOverrideMessage), spansRow: true);
        }
    }

    /// <summary>What a slot shows: its default material, and the override when there is one. Formatted again only when the override changes (read at each refresh).</summary>
    private sealed class SlotSummary
    {
        private readonly StaticModelComponentEditor _editor;
        private readonly StaticModelMaterialSlot _slot;
        private Guid _shownOverride;
        private string _text;

        public SlotSummary(StaticModelComponentEditor editor, StaticModelMaterialSlot slot)
        {
            _editor = editor;
            _slot = slot;
        }

        public string Get()
        {
            Guid overrideAssetId = _editor.StaticModelComponent.GetMaterialOverrideAssetId(_slot);
            if (_text == null || overrideAssetId != _shownOverride)
            {
                _shownOverride = overrideAssetId;
                _text = GetSlotSummary(_slot, overrideAssetId);
            }

            return _text;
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

    private static string GetSlotLabel(StaticModelMaterialSlot slot)
        => string.IsNullOrWhiteSpace(slot.SlotName)
            ? $"Slot {slot.SlotIndex + 1}"
            : slot.SlotName;

    private static string GetSlotSummary(StaticModelMaterialSlot slot, Guid overrideAssetId)
    {
        string defaultLabel = GetDefaultMaterialLabel(slot);

        return overrideAssetId == Guid.Empty
            ? $"Default: {defaultLabel}"
            : $"Override: {FormatAssetReference(overrideAssetId)} | Default: {defaultLabel}";
    }

    private static string GetDefaultMaterialLabel(StaticModelMaterialSlot slot)
    {
        if (slot.SubMesh != null && slot.SubMesh.MaterialAssetId != Guid.Empty)
        {
            return $"{FormatAssetReference(slot.SubMesh.MaterialAssetId)} (slot default)";
        }

        if (slot.Mesh.MaterialAssetId != Guid.Empty)
        {
            return $"{FormatAssetReference(slot.Mesh.MaterialAssetId)} (mesh default)";
        }

        if (slot.Mesh.TextureAssetId != Guid.Empty)
        {
            return $"{FormatAssetReference(slot.Mesh.TextureAssetId)} (generated LitDiffuseMaterial)";
        }

        return "<missing material>";
    }
}
