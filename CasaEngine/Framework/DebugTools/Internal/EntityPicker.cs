using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using GameWorld = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>The entity under a point of the window, by the boxes of what is drawn.</summary>
internal static class EntityPicker
{
    /// <summary>The nearest entity under a point of the window in the views of a game; null when there is none.</summary>
    public static Entity At(IReadOnlyList<RenderView> views, Point point)
    {
        // The last view is drawn over the others.
        for (int i = views.Count - 1; i >= 0; i--)
        {
            var view = views[i];
            if (view.World is { } world && view.Camera != null && view.Surface.ViewportRect.Contains(point))
            {
                return Nearest(world, RayThrough(view, point));
            }
        }

        return null;
    }

    /// <summary>The ray of a point of the window, from the viewpoint the view is drawn from, the free camera's included.</summary>
    public static Ray RayThrough(RenderView view, Point point)
        => RayHelper.CalculateRayFromScreenCoordinate(
            new Vector2(point.X, point.Y),
            view.Camera.ProjectionMatrix,
            view.ViewpointOverride?.View ?? view.Camera.ViewMatrix,
            new Viewport(view.Surface.ViewportRect));

    /// <summary>
    /// The visible entity whose box the ray enters first. A box that holds the origin of the ray (a room, a ground around the
    /// camera) is passed over, as is an entity that draws nothing.
    /// </summary>
    public static Entity Nearest(GameWorld world, Ray ray)
    {
        Entity nearest = null;
        float distance = float.MaxValue;
        for (int i = 0; i < world.Entities.Count; i++)
        {
            Visit(world.Entities[i], ray, ref nearest, ref distance);
        }

        return nearest;
    }

    private static void Visit(Entity entity, Ray ray, ref Entity nearest, ref float distance)
    {
        if (entity.ToBeRemoved || !entity.IsVisible)
        {
            return;
        }

        if (entity.RootComponent is { } root && root.HasDrawnContent())
        {
            var box = entity.GetBoundingBox();
            if (box.Contains(ray.Position) == ContainmentType.Disjoint && ray.Intersects(box) is { } hit && hit < distance)
            {
                nearest = entity;
                distance = hit;
            }
        }

        var children = entity.ChildList;
        for (int i = 0; i < children.Count; i++)
        {
            Visit(children[i], ray, ref nearest, ref distance);
        }
    }
}
