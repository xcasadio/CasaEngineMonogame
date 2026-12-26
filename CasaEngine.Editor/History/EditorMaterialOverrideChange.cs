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
    /// <summary>Taken before the change is applied: the overrides as they are now are what restore gives back.</summary>
    public static (Action Apply, Action Restore) Of(StaticModelComponent model, StaticModelMaterialSlot slot, Guid materialAssetId)
    {
        var previous = model.MaterialOverrides.Select(materialOverride => materialOverride.Clone()).ToArray();
        return (
            () => model.SetMaterialOverride(slot, materialAssetId),
            () => model.RestoreMaterialOverrides(previous));
    }
}
