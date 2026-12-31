using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices;

/// <summary>Where a ray meets what a component other than a static model draws, by its box: its pixels are not read.</summary>
internal static class EditorDrawnBounds
{
    /// <summary>
    /// Null when the ray misses, when the component draws nothing in the game (a light, a camera, a volume, a sound, a sprite,
    /// a tile map or particles without their asset, a film that is not a sprite of the world), for a lens flare, whose glow
    /// hides nothing and whose box may not even be where it shows, when
    /// its box holds the origin of the ray, and for a static model, met by its triangles. A skinned mesh is met by its joint
    /// boxes.
    /// </summary>
    public static float? Intersect(SceneComponent component, in Ray ray)
    {
        if (!component.DrawsContent || HasNothingToDraw(component))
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

    /// <summary>
    /// True when the component puts something on screen that a click can take. A static model is not drawn by itself: its
    /// parts are.
    /// </summary>
    public static bool DrawsSomething(SceneComponent component) => component.DrawsContent && component switch
    {
        StaticModelSubMeshComponent part => part.ModelMesh != null,
        SkinnedMeshComponent skinned => skinned.SkinnedMesh?.RiggedModel?.Meshes != null,
        _ => !HasNothingToDraw(component),
    };

    // A component without its asset has a box of one unit all the same.
    private static bool HasNothingToDraw(SceneComponent component) => component switch
    {
        StaticModelComponent or PhysicsBaseComponent or ChildActorComponent or UnresolvedComponent or LensFlareComponent => true,
        StaticSpriteComponent sprite => !sprite.HasSprite,
        AnimatedSpriteComponent animated => animated.CurrentAnimation == null,
        TileMapComponent tileMap => tileMap.TileMapData == null,
        ParticleSystemComponent particles => particles.ParticleEffectAsset == null,
        VideoSpriteComponent video => !video.DrawsSprite,
        _ => false,
    };
}
