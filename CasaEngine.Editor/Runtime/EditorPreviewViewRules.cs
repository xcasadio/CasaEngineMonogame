using System;
using System.Collections.Generic;
using CasaEngine.Framework.Scene.Entities;

namespace CasaEngine.Editor.Runtime;

/// <summary>What a world viewport does with its gizmo and with a click when it shows an asset preview world.</summary>
internal static class EditorPreviewViewRules
{
    /// <summary>
    /// True when the view draws and drives its gizmo: always on the edited world, and on a preview world only when the
    /// preview enables it. A preview without a gizmo still has a selection, which F frames.
    /// </summary>
    public static bool ShouldShowGizmo(bool hasWorldOverride, bool enablePreviewGizmo)
    {
        return !hasWorldOverride || enablePreviewGizmo;
    }

    /// <summary>True when a click in the view selects the shown object: a preview with a selection and no gizmo.</summary>
    public static bool ShouldClickSelectPreview(bool enablePreviewSelection, bool enablePreviewGizmo)
    {
        return enablePreviewSelection && !enablePreviewGizmo;
    }

    /// <summary>
    /// The entity a click selects in a preview world: the preview subject when the view has one, else the first entity of
    /// the world. Null when the world is empty or the subject is not there.
    /// </summary>
    public static Entity ResolveClickTarget(IList<Entity> previewEntities, Func<Entity> previewSubject)
    {
        ArgumentNullException.ThrowIfNull(previewEntities);

        if (previewEntities.Count == 0)
        {
            return null;
        }

        return previewSubject != null ? previewSubject() : previewEntities[0];
    }
}
