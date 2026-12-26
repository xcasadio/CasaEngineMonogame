using System;
using System.Linq;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Editor.History;

/// <summary>
/// The two settings whose setter can refuse a value and keep the previous one (ADR-0533): the skinned mesh of a Skinned Mesh
/// and the model of a Static Model. A refused choice adds no history entry, so these are written before they are recorded.
/// </summary>
internal static class EditorAssetChoice
{
    public static bool IsRefusable(object target, string propertyName)
        => (target is SkinnedMeshComponent && propertyName == nameof(SkinnedMeshComponent.SkinnedMeshAssetId))
           || (target is StaticModelComponent && propertyName == nameof(StaticModelComponent.StaticModelAssetId));

    /// <summary>Why the component refused the last asset given to it.</summary>
    public static string Refusal(object target) => target switch
    {
        SkinnedMeshComponent mesh => mesh.AssetRefusal,
        StaticModelComponent model => model.AssetRefusal,
        _ => null,
    };

    /// <summary>
    /// The entry of a choice already applied: executing it the first time does nothing, a redo applies it again. Undo first
    /// puts back the material overrides of a static model as they were: a material edited after the choice writes on them the
    /// slot names of the chosen model, and the previous model would then show them on other parts.
    /// </summary>
    public static IEditorCommand Applied(string description, object target, Action redo, Action undo)
    {
        // Taken now: a choice alone leaves the overrides as they were.
        var model = target as StaticModelComponent;
        var overrides = model?.MaterialOverrides.Select(materialOverride => materialOverride.Clone()).ToArray();
        bool applied = true;
        return new EditorDelegateCommand(
            description,
            () =>
            {
                if (applied)
                {
                    applied = false;
                    return;
                }

                redo();
            },
            () =>
            {
                if (model != null)
                {
                    model.MaterialOverrides.Clear();
                    model.MaterialOverrides.AddRange(overrides.Select(materialOverride => materialOverride.Clone()));
                }

                undo();
            });
    }
}
