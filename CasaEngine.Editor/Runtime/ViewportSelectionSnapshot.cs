using System;
using System.Collections.Generic;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Transform;

namespace CasaEngine.Editor.Runtime;

/// <summary>The selection of a viewport before a drop, given back by its undo.</summary>
internal static class ViewportSelectionSnapshot
{
    /// <summary>
    /// What is selected now, as an action that selects it again: the entity, then its component, then the whole list of the
    /// gizmo when it holds more than one, last since selecting an entity or a component leaves one item in it.
    /// </summary>
    public static Action Capture(Entity entity, EntityComponent component, IReadOnlyList<ITransformableObject> gizmoSelection,
        Action<Entity> selectEntity, Action<EntityComponent> selectComponent, Action<IReadOnlyList<ITransformableObject>> selectAll)
    {
        ITransformableObject[] items = [.. gizmoSelection];
        return () =>
        {
            selectEntity(entity);
            if (component != null)
            {
                selectComponent(component);
            }

            if (items.Length > 1)
            {
                selectAll(items);
            }
        };
    }
}
