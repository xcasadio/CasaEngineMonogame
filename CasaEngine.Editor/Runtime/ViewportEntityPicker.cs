using System.Collections.Generic;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Rendering;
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
    // the drawing at that distance. A marker is drawn by nothing.
    private readonly record struct Depth(bool Background, int Priority, float Distance, EditorDrawRank Rank, bool Marker);

    private readonly record struct Hit(Entity Entity, Depth Depth, int Order);

    private struct Search
    {
        public Ray Ray;
        public float MaxDistance;
        public Matrix? CameraRotation;
        public Vector3 CameraForward;
        public RenderFrame? ParallaxView;
        public Entity Entity;
        public int Order;
        public bool Draws;
        public int FirstOfEntity;
    }

    /// <summary>
    /// Fills <paramref name="results"/> with the entities and child entities of <paramref name="world"/> under
    /// <paramref name="ray"/>: nearest first, the background layer after everything else, and at the same distance as they are
    /// drawn, the last entity of the world first. The sprites that write no depth are listed among themselves as the renderer
    /// sorts them, ahead of the first opaque thing under the ray. An entity is listed once, by what it shows on top. With <paramref name="includeHiddenEntities"/> false, a hidden entity and
    /// everything under it are left out. A disabled entity and everything under it are always left out. Nothing farther than <paramref name="maxDistance"/> is met.
    /// <paramref name="cameraRotation"/> turns the sprites that face the camera. <paramref name="parallaxView"/> is the view the
    /// parallax layers follow, or null in a view that shows them at their place (ADR-0612).
    /// </summary>
    public static void Pick(
        World world,
        in Ray ray,
        bool includeHiddenEntities,
        List<Entity> results,
        float maxDistance = float.MaxValue,
        Matrix? cameraRotation = null,
        RenderFrame? parallaxView = null)
    {
        results.Clear();
        var search = new Search
        {
            Ray = ray,
            MaxDistance = maxDistance,
            ParallaxView = parallaxView,
            CameraRotation = cameraRotation,
            CameraForward = cameraRotation?.Forward ?? Vector3.Forward,
        };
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

        SortSpritesInFront(hits);

        var listed = new HashSet<Entity>(ReferenceEqualityComparer.Instance);
        for (int index = 0; index < hits.Count; index++)
        {
            if (listed.Add(hits[index].Entity))
            {
                results.Add(hits[index].Entity);
            }
        }
    }

    /// <summary>
    /// The distance along <paramref name="ray"/> of the nearest thing drawn under it, or null. The markers of what draws
    /// nothing and the background layer are no surface, nor is <paramref name="ignored"/>, a root entity of the world, with
    /// its children.
    /// </summary>
    public static float? NearestSurfaceDistance(
        World world, in Ray ray, bool includeHiddenEntities, Matrix? cameraRotation = null, RenderFrame? parallaxView = null,
        Entity ignored = null)
    {
        var search = new Search
        {
            Ray = ray,
            MaxDistance = float.MaxValue,
            ParallaxView = parallaxView,
            CameraRotation = cameraRotation,
            CameraForward = cameraRotation?.Forward ?? Vector3.Forward,
        };
        var hits = new List<Hit>();
        var entities = world.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            if (entities[index] != ignored)
            {
                PickEntity(entities[index], ref search, includeHiddenEntities, hits);
            }
        }

        float? nearest = null;
        for (int index = 0; index < hits.Count; index++)
        {
            var depth = hits[index].Depth;
            if (!depth.Marker && !depth.Background && !(depth.Distance >= nearest))
            {
                nearest = depth.Distance;
            }
        }

        return nearest;
    }

    // A translucent sprite writes no depth: the ones in front of the first opaque thing are seen over each other in the order
    // of the renderer, whatever their distances, and with them the opaque sprites at the distance of that thing. They exchange
    // their places in the list; the others keep theirs.
    private static void SortSpritesInFront(List<Hit> hits)
    {
        int end = 0;
        while (end < hits.Count && !hits[end].Depth.Background
            && (hits[end].Depth.Marker || hits[end].Depth.Rank.IsTranslucentSprite))
        {
            end++;
        }

        if (end < hits.Count && !hits[end].Depth.Background)
        {
            var opaque = hits[end].Depth;
            while (end < hits.Count && IsSameDistance(opaque, hits[end].Depth))
            {
                end++;
            }
        }

        var sprites = new List<Hit>();
        for (int index = 0; index < end; index++)
        {
            if (hits[index].Depth.Rank.IsSprite)
            {
                sprites.Add(hits[index]);
            }
        }

        sprites.Sort(TopFirst.Instance);
        for (int index = 0, next = 0; index < end; index++)
        {
            if (hits[index].Depth.Rank.IsSprite)
            {
                hits[index] = sprites[next++];
            }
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
        // A disabled entity is not drawn: it is chosen in the Hierarchy, never by a click in the view.
        if (!entity.IsEnabledInHierarchy || !includeHiddenEntities && !entity.IsVisible)
        {
            return;
        }

        search.Entity = entity;
        search.Draws = false;
        search.FirstOfEntity = hits.Count;
        if (entity.RootComponent is { } root)
        {
            Walk(root, null, ref search, hits);
        }

        // The scene components of the list that hang under no other one.
        if (entity.Components is IReadOnlyList<EntityComponent> components)
        {
            for (int index = 0; index < components.Count; index++)
            {
                if (components[index] is SceneComponent { Parent: null } component && component != entity.RootComponent)
                {
                    Walk(component, null, ref search, hits);
                }
            }
        }

        search.Order++;

        if (entity.Children is IReadOnlyList<Entity> children)
        {
            for (int index = 0; index < children.Count; index++)
            {
                PickEntity(children[index], ref search, includeHiddenEntities, hits);
            }
        }
    }

    // Until a component that draws is met, the hits of the entity are those of its markers; that component drops them.
    private static void Walk(SceneComponent component, StaticModelComponent owningModel, ref Search search, List<Hit> hits)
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
                hits.RemoveRange(search.FirstOfEntity, hits.Count - search.FirstOfEntity);
            }

            if (owningModel != null && component is StaticModelSubMeshComponent part)
            {
                float distance = StaticModelPartPicker.IntersectPart(owningModel, part, in search.Ray, float.MaxValue);
                Keep(in search, hits, distance, owningModel.RenderLayer, owningModel.BackgroundPriority, default);
            }
            else if (EditorDrawnBounds.Intersect(component, in search.Ray, search.CameraRotation, search.ParallaxView) is { } distance)
            {
                var skinned = component as SkinnedMeshComponent;
                Keep(
                    in search, hits, distance, skinned?.RenderLayer ?? MeshRenderLayer.Default, skinned?.BackgroundPriority ?? 0,
                    EditorDrawnBounds.RankOf(component, search.CameraForward, search.CameraRotation, search.ParallaxView));
            }
        }
        else if (!search.Draws && IntersectMarker(component, in search.Ray) is { } marker)
        {
            Keep(in search, hits, marker, MeshRenderLayer.Default, 0, default, marker: true);
        }

        var children = component.Children;
        for (int index = 0; index < children.Count; index++)
        {
            Walk(children[index], owningModel, ref search, hits);
        }
    }

    private static void Keep(
        in Search search, List<Hit> hits, float distance, MeshRenderLayer layer, int priority, in EditorDrawRank rank,
        bool marker = false)
    {
        if (distance == float.MaxValue || distance > search.MaxDistance)
        {
            return;
        }

        bool background = layer == MeshRenderLayer.Background;
        var met = new Depth(background, background ? priority : 0, distance, rank, marker);
        hits.Add(new Hit(search.Entity, met, search.Order));
    }

    private static float? IntersectMarker(SceneComponent component, in Ray ray)
    {
        BoundingBox box = component.BoundingBox;
        return box.Contains(ray.Position) == ContainmentType.Disjoint ? ray.Intersects(box) : null;
    }
}
