using CasaEngine.Core.Math.Geometry;
using System.Collections.Generic;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>
/// Collects the bounds of the entities the game would not draw (<see cref="Entity.IsVisible"/> false on the entity or on
/// one of its ancestors), so that the editor can mark them while it draws them. Reuses its list: nothing is allocated
/// once the list has grown to the size of the world.
/// </summary>
public sealed class EditorHiddenEntityOverlayCollector
{
    private readonly List<BoundingBox> _bounds = [];

    public IReadOnlyList<BoundingBox> Bounds => _bounds;

    public IReadOnlyList<BoundingBox> Collect(World world)
    {
        _bounds.Clear();

        if (world == null)
        {
            return _bounds;
        }

        var entities = world.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            CollectEntity(entities[index], false);
        }

        return _bounds;
    }

    private void CollectEntity(Entity entity, bool parentIsHidden)
    {
        if (entity.ToBeRemoved)
        {
            return;
        }

        bool isHidden = parentIsHidden || !entity.IsVisible;
        if (isHidden)
        {
            BoundingBox bounds = entity.GetBoundingBox();
            if (bounds.Valid())
            {
                _bounds.Add(bounds);
            }
        }

        if (entity.Children is IReadOnlyList<Entity> children)
        {
            for (int index = 0; index < children.Count; index++)
            {
                CollectEntity(children[index], isHidden);
            }

            return;
        }

        foreach (Entity child in entity.Children)
        {
            CollectEntity(child, isHidden);
        }
    }
}
