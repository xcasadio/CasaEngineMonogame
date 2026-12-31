using System.Collections.Generic;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Rendering.Models;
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
    // Where the renderer puts what was met: the background layer behind everything else, then the distance, then the order of
    // the drawing at that distance.
    private readonly record struct Depth(bool Background, int Priority, float Distance, EditorDrawRank Rank);

    private readonly record struct Hit(Entity Entity, Depth Depth, int Order);

    private struct Search
    {
        public Ray Ray;
        public float MaxDistance;
        public Matrix? CameraRotation;
        public bool Draws;
        public Depth? Best;
    }

    /// <summary>
    /// Fills <paramref name="results"/> with the entities and child entities of <paramref name="world"/> under
    /// <paramref name="ray"/>: nearest first, the background layer after everything else, and at the same distance as they are
    /// drawn, the last entity of the world first. With <paramref name="includeHiddenEntities"/> false, a hidden entity and
    /// everything under it are left out. Nothing farther than <paramref name="maxDistance"/> is met.
    /// <paramref name="cameraRotation"/> turns the sprites that face the camera.
    /// </summary>
    public static void Pick(
        World world,
        in Ray ray,
        bool includeHiddenEntities,
        List<Entity> results,
        float maxDistance = float.MaxValue,
        Matrix? cameraRotation = null)
    {
        results.Clear();
        var search = new Search { Ray = ray, MaxDistance = maxDistance, CameraRotation = cameraRotation };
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

    private static int CompareByDistance(in Hit left, in Hit right)
    {
        var a = left.Depth;
        var b = right.Depth;
        int order = a.Background.CompareTo(b.Background);
        if (order == 0)
        {
            // A higher priority of the background is drawn later.
            order = b.Priority.CompareTo(a.Priority);
        }

        return order != 0 ? order : a.Distance.CompareTo(b.Distance);
    }

    private static bool IsSameDistance(in Depth nearer, in Depth farther)
        => nearer.Background == farther.Background && nearer.Priority == farther.Priority
            && farther.Distance - nearer.Distance <= 1e-5f + nearer.Distance * 1e-6f;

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
                Keep(ref search, distance, owningModel.RenderLayer, owningModel.BackgroundPriority, default);
            }
            else if (EditorDrawnBounds.Intersect(component, in search.Ray, search.CameraRotation) is { } distance)
            {
                var skinned = component as SkinnedMeshComponent;
                Keep(
                    ref search, distance, skinned?.RenderLayer ?? MeshRenderLayer.Default, skinned?.BackgroundPriority ?? 0,
                    EditorDrawnBounds.RankOf(component));
            }
        }
        else if (!search.Draws && IntersectMarker(component, in search.Ray) is { } marker)
        {
            Keep(ref search, marker, MeshRenderLayer.Default, 0, default);
        }

        var children = component.Children;
        for (int index = 0; index < children.Count; index++)
        {
            Walk(children[index], owningModel, ref search);
        }
    }

    private static void Keep(ref Search search, float distance, MeshRenderLayer layer, int priority, in EditorDrawRank rank)
    {
        if (distance == float.MaxValue || distance > search.MaxDistance)
        {
            return;
        }

        bool background = layer == MeshRenderLayer.Background;
        var met = new Depth(background, background ? priority : 0, distance, rank);
        if (search.Best is { } best && CompareByDistance(new Hit(null, best, 0), new Hit(null, met, 0)) <= 0)
        {
            return;
        }

        search.Best = met;
    }

    private static float? IntersectMarker(SceneComponent component, in Ray ray)
    {
        BoundingBox box = component.BoundingBox;
        return box.Contains(ray.Position) == ContainmentType.Disjoint ? ray.Intersects(box) : null;
    }
}
