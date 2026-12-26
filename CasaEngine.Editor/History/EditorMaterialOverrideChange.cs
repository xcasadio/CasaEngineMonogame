using System;
using System.Linq;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Editor.History;

/// <summary>
/// A material chosen for a slot of a static model, as the two halves of a history entry. Undo puts the overrides back as they
/// were, with the settings (material_instance) that choosing the model's material drops with the override.
/// </summary>
internal static class EditorMaterialOverrideChange
{
    /// <summary>
    /// False when giving the slot <paramref name="materialAssetId"/> would change nothing. Asking for the material of the model
    /// on a slot that shows it still changes an override made of settings only, which it drops.
    /// </summary>
    public static bool Changes(StaticModelComponent model, StaticModelMaterialSlot slot, Guid materialAssetId)
        => model.GetMaterialOverrideAssetId(slot) != materialAssetId
           || (materialAssetId == Guid.Empty && model.MaterialOverrides.Any(materialOverride =>
               !materialOverride.MaterialInstanceData.IsEmpty
               && (materialOverride.SlotIndex == slot.SlotIndex
                   || (!string.IsNullOrWhiteSpace(materialOverride.SlotName)
                       && string.Equals(materialOverride.SlotName, slot.SlotName, StringComparison.OrdinalIgnoreCase)))));

    /// <summary>Taken before the change is applied: the overrides as they are now are what restore gives back.</summary>
    public static (Action Apply, Action Restore) Of(StaticModelComponent model, StaticModelMaterialSlot slot, Guid materialAssetId)
    {
        var previous = model.MaterialOverrides.Select(materialOverride => materialOverride.Clone()).ToArray();
        return (
            () => model.SetMaterialOverride(slot, materialAssetId),
            () => model.RestoreMaterialOverrides(previous));
    }
}
