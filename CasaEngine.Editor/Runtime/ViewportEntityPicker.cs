using System.Collections.Generic;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// The entities under a ray, the one seen on top first (ADR-0592). An entity is met by what it draws: the triangles of a
/// static model, the joint boxes of a skinned mesh, the quad of a sprite, the box of anything else drawn
/// (<see cref="EditorDrawnBounds"/>). An entity that draws nothing is met by the marker box of each of its scene components. A
/// box that holds the origin of the ray is ignored.
/// </summary>
internal static class ViewportEntityPicker
{
    // Where the renderer puts what was met: the distance, then the order of the drawing at that distance.
    private readonly record struct Depth(float Distance, EditorDrawRank Rank);

    private readonly record struct Hit(Entity Entity, Depth Depth, int Order);

    private struct Search
    {
        public Ray Ray;
        public bool Draws;
        public Depth? Best;
    }

    /// <summary>
    /// Fills <paramref name="results"/> with the entities and child entities of <paramref name="world"/> under
    /// <paramref name="ray"/>: nearest first, and at the same distance as they are drawn, the last entity of the world first.
    /// With <paramref name="includeHiddenEntities"/> false, a hidden entity and everything under it are left out.
    /// </summary>
    public static void Pick(World world, in Ray ray, bool includeHiddenEntities, List<Entity> results)
    {
        results.Clear();
        var search = new Search { Ray = ray };
        var hits = new List<Hit>();
        var entities = world.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            PickEntity(entities[index], ref search, includeHiddenEntities, hits);
        }

        hits.Sort(static (left, right) => CompareByDistance(left, right));
        // Distances that only the rounding tells apart are one distance: the drawing order decides among them.
        for (int first = 0; first < hits.Count;)
        {
            int end = first + 1;
            while (end < hits.Count && IsSameDistance(hits[first].Depth, hits[end].Depth))
            {
                end++;
            }

            if (end - first > 1)
            {
                hits.Sort(first, end - first, TopFirst.Instance);
            }

            first = end;
        }

        for (int index = 0; index < hits.Count; index++)
        {
            results.Add(hits[index].Entity);
        }
    }

    private static int CompareByDistance(in Hit left, in Hit right) => left.Depth.Distance.CompareTo(right.Depth.Distance);

    private static bool IsSameDistance(in Depth nearer, in Depth farther)
        => farther.Distance - nearer.Distance <= 1e-5f + nearer.Distance * 1e-6f;

    private sealed class TopFirst : IComparer<Hit>
    {
        public static readonly TopFirst Instance = new();

        public int Compare(Hit left, Hit right)
        {
            var leftRank = left.Depth.Rank;
            var rightRank = right.Depth.Rank;
            int order = EditorDrawRank.CompareTopFirst(in leftRank, in rightRank);
            return order != 0 ? order : right.Order.CompareTo(left.Order);
        }
    }

    private static void PickEntity(Entity entity, ref Search search, bool includeHiddenEntities, List<Hit> hits)
    {
        if (!includeHiddenEntities && !entity.IsVisible)
        {
            return;
        }

        search.Draws = false;
        search.Best = null;
        if (entity.RootComponent is { } root)
        {
            Walk(root, null, ref search);
        }

        // The scene components of the list that hang under no other one.
        if (entity.Components is IReadOnlyList<EntityComponent> components)
        {
            for (int index = 0; index < components.Count; index++)
            {
                if (components[index] is SceneComponent { Parent: null } component && component != entity.RootComponent)
                {
                    Walk(component, null, ref search);
                }
            }
        }

        if (search.Best is { } best)
        {
            hits.Add(new Hit(entity, best, hits.Count));
        }

        if (entity.Children is IReadOnlyList<Entity> children)
        {
            for (int index = 0; index < children.Count; index++)
            {
                PickEntity(children[index], ref search, includeHiddenEntities, hits);
            }
        }
    }

    // Until a component that draws is met, the best is that of the markers; that component drops it.
    private static void Walk(SceneComponent component, StaticModelComponent owningModel, ref Search search)
    {
        if (component is StaticModelComponent model)
        {
            owningModel = model;
        }

        if (EditorDrawnBounds.DrawsSomething(component))
        {
            if (!search.Draws)
            {
                search.Draws = true;
                search.Best = null;
            }

            if (owningModel != null && component is StaticModelSubMeshComponent part)
            {
                float distance = StaticModelPartPicker.IntersectPart(owningModel, part, in search.Ray, float.MaxValue);
                Keep(ref search, distance, default);
            }
            else if (EditorDrawnBounds.Intersect(component, in search.Ray) is { } distance)
            {
                Keep(ref search, distance, EditorDrawnBounds.RankOf(component));
            }
        }
        else if (!search.Draws && IntersectMarker(component, in search.Ray) is { } marker)
        {
            Keep(ref search, marker, default);
        }

        var children = component.Children;
        for (int index = 0; index < children.Count; index++)
        {
            Walk(children[index], owningModel, ref search);
        }
    }

    private static void Keep(ref Search search, float distance, in EditorDrawRank rank)
    {
        if (distance == float.MaxValue || search.Best is { } best && best.Distance <= distance)
        {
            return;
        }

        search.Best = new Depth(distance, rank);
    }

    private static float? IntersectMarker(SceneComponent component, in Ray ray)
    {
        BoundingBox box = component.BoundingBox;
        return box.Contains(ray.Position) == ContainmentType.Disjoint ? ray.Intersects(box) : null;
    }
}
