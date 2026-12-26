using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices;

/// <summary>Where a ray meets what a component other than a static model draws, by its box: its pixels are not read.</summary>
internal static class EditorDrawnBounds
{
    /// <summary>
    /// Null when the ray misses, when the component draws nothing in the game (a light, a camera, a volume, a sound), when
    /// its box holds the origin of the ray, and for a static model, met by its triangles. A skinned mesh is met by its joint
    /// boxes.
    /// </summary>
    public static float? Intersect(SceneComponent component, in Ray ray)
    {
        if (!component.DrawsContent
            || component is StaticModelComponent or PhysicsBaseComponent or ChildActorComponent or UnresolvedComponent)
        {
            return null;
        }

        if (component is SkinnedMeshComponent skinned)
        {
            return skinned.IntersectDrawnBounds(in ray);
        }

        BoundingBox box = component.BoundingBox;
        return box.Contains(ray.Position) == ContainmentType.Disjoint ? ray.Intersects(box) : null;
    }
}
