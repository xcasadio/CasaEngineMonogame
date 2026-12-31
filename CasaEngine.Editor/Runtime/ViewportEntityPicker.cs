using System.Collections.Generic;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// The entities under a ray, nearest first (ADR-0592). An entity is met by what it draws: the triangles of a static model,
/// the joint boxes of a skinned mesh, the box of anything else drawn (<see cref="EditorDrawnBounds"/>). An entity that draws
/// nothing is met by the marker box of each of its scene components. A box that holds the origin of the ray is ignored.
/// </summary>
internal static class ViewportEntityPicker
{
    private readonly record struct Hit(Entity Entity, float Distance, int Order);

    /// <summary>
    /// Fills <paramref name="results"/> with the entities and child entities of <paramref name="world"/> under
    /// <paramref name="ray"/>. At the same distance, the order of the world decides. With
    /// <paramref name="includeHiddenEntities"/> false, a hidden entity and everything under it are left out.
    /// </summary>
    public static void Pick(World world, in Ray ray, bool includeHiddenEntities, List<Entity> results)
    {
        results.Clear();
        var hits = new List<Hit>();
        var entities = world.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            PickEntity(entities[index], in ray, includeHiddenEntities, hits);
        }

        hits.Sort(static (left, right) => left.Distance != right.Distance
            ? left.Distance.CompareTo(right.Distance)
            : left.Order.CompareTo(right.Order));
        for (int index = 0; index < hits.Count; index++)
        {
            results.Add(hits[index].Entity);
        }
    }

    private static void PickEntity(Entity entity, in Ray ray, bool includeHiddenEntities, List<Hit> hits)
    {
        if (!includeHiddenEntities && !entity.IsVisible)
        {
            return;
        }

        bool draws = false;
        float nearest = float.MaxValue;
        if (entity.RootComponent is { } root)
        {
            Walk(root, null, in ray, ref draws, ref nearest);
        }

        // The scene components of the list that hang under no other one.
        if (entity.Components is IReadOnlyList<EntityComponent> components)
        {
            for (int index = 0; index < components.Count; index++)
            {
                if (components[index] is SceneComponent { Parent: null } component && component != entity.RootComponent)
                {
                    Walk(component, null, in ray, ref draws, ref nearest);
                }
            }
        }

        if (nearest < float.MaxValue)
        {
            hits.Add(new Hit(entity, nearest, hits.Count));
        }

        if (entity.Children is IReadOnlyList<Entity> children)
        {
            for (int index = 0; index < children.Count; index++)
            {
                PickEntity(children[index], in ray, includeHiddenEntities, hits);
            }
        }
    }

    // Until a component that draws is met, nearest is the distance of the markers; that component drops it.
    private static void Walk(SceneComponent component, StaticModelComponent owningModel, in Ray ray, ref bool draws, ref float nearest)
    {
        if (component is StaticModelComponent model)
        {
            owningModel = model;
        }

        if (EditorDrawnBounds.DrawsSomething(component))
        {
            if (!draws)
            {
                draws = true;
                nearest = float.MaxValue;
            }

            if (owningModel != null && component is StaticModelSubMeshComponent part)
            {
                nearest = StaticModelPartPicker.IntersectPart(owningModel, part, in ray, nearest);
            }
            else if (EditorDrawnBounds.Intersect(component, in ray) is { } distance && distance < nearest)
            {
                nearest = distance;
            }
        }
        else if (!draws && IntersectMarker(component, in ray) is { } marker && marker < nearest)
        {
            nearest = marker;
        }

        var children = component.Children;
        for (int index = 0; index < children.Count; index++)
        {
            Walk(children[index], owningModel, in ray, ref draws, ref nearest);
        }
    }

    private static float? IntersectMarker(SceneComponent component, in Ray ray)
    {
        BoundingBox box = component.BoundingBox;
        return box.Contains(ray.Position) == ContainmentType.Disjoint ? ray.Intersects(box) : null;
    }
}
