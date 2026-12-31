using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices;

/// <summary>
/// What a sprite is drawn after, at the depth of another: its sort key of two dimensions, then whether it blends, then its draw
/// order (ADR-0571). Everything that is not a sprite has the default value and is drawn before them.
/// </summary>
internal readonly record struct EditorDrawRank(bool IsSprite, bool HasSortKey, RenderSortKey2D SortKey, bool Translucent, int DrawOrder)
{
    /// <summary>Negative when <paramref name="left"/> is drawn over <paramref name="right"/>.</summary>
    public static int CompareTopFirst(in EditorDrawRank left, in EditorDrawRank right)
    {
        int order = right.IsSprite.CompareTo(left.IsSprite);
        if (order == 0 && (left.HasSortKey || right.HasSortKey))
        {
            order = right.SortKey.CompareTo(left.SortKey);
        }

        if (order == 0)
        {
            order = right.Translucent.CompareTo(left.Translucent);
        }

        return order != 0 ? order : right.DrawOrder.CompareTo(left.DrawOrder);
    }
}

/// <summary>
/// Where a ray meets what a component other than a static model draws: the quad of a sprite, else its box. The pixels are not
/// read.
/// </summary>
internal static class EditorDrawnBounds
{
    /// <summary>
    /// Null when the ray misses, when the component draws nothing in the game (a light, a camera, a volume, a sound, a sprite,
    /// a tile map or particles without their asset, a film that is not a sprite of the world), for a lens flare, whose glow
    /// hides nothing and whose box may not even be where it shows, when
    /// its box holds the origin of the ray, and for a static model, met by its triangles. A skinned mesh is met by its joint
    /// boxes. A sprite is met on the plane it is drawn on, whatever its scale in depth. One turned to the camera is met on that
    /// plane when <paramref name="cameraRotation"/> is given, and by the cube around it otherwise.
    /// </summary>
    public static float? Intersect(SceneComponent component, in Ray ray, Matrix? cameraRotation = null)
    {
        if (!component.DrawsContent || HasNothingToDraw(component))
        {
            return null;
        }

        if (component is SkinnedMeshComponent skinned)
        {
            return skinned.IntersectDrawnBounds(in ray);
        }

        switch (component)
        {
            case StaticSpriteComponent { LoadedSpriteData: { } data } sprite:
            {
                var local = SpriteDataBoundsCalculator.CalculateLocalBounds(data);
                if (sprite.Billboard != SpriteBillboardMode.FaceCamera)
                {
                    return IntersectQuad(in local, sprite.WorldMatrixWithScale, in ray);
                }

                if (cameraRotation is { } rotation)
                {
                    return IntersectQuad(in local, FacingCamera(sprite, in rotation), in ray);
                }

                break;
            }

            case AnimatedSpriteComponent animated when animated.TryGetComposedLocalBounds(out var composed):
                return IntersectQuad(in composed, animated.WorldMatrixWithScale, in ray);
        }

        BoundingBox box = component.BoundingBox;
        return box.Contains(ray.Position) == ContainmentType.Disjoint ? ray.Intersects(box) : null;
    }

    /// <summary>The place of what the component draws among what is drawn at the same depth.</summary>
    public static EditorDrawRank RankOf(SceneComponent component)
    {
        if (component is VideoSpriteComponent video)
        {
            return new EditorDrawRank(true, false, default, false, video.DrawOrder);
        }

        if (component is not (StaticSpriteComponent or AnimatedSpriteComponent))
        {
            return default;
        }

        var sprite = component as StaticSpriteComponent;
        if (component.Owner?.GetComponent<DepthSortable2DComponent>() is { } sortable)
        {
            var key = sortable.BuildSortKey(component.Position, component.Owner.World?.CurrentRenderFrame);
            return new EditorDrawRank(true, true, key, sprite?.Translucent == true, 0);
        }

        // A blended sprite is translucent without having to say so.
        return sprite == null
            ? new EditorDrawRank(true, false, default, false, 0)
            : new EditorDrawRank(
                true, false, default, sprite.Translucent || sprite.BlendMode != SpriteBlendMode.Opaque, sprite.DrawOrder);
    }

    // As the renderer: the axes of the camera, the scale of the sprite and its mirrors kept, its own rotation left out.
    private static Matrix FacingCamera(StaticSpriteComponent sprite, in Matrix cameraRotation)
    {
        var world = sprite.WorldMatrixWithScale;
        sprite.GetScaleMirrors(out bool mirrorX, out bool mirrorY);
        float x = new Vector3(world.M11, world.M12, world.M13).Length() * (mirrorX ? -1f : 1f);
        float y = new Vector3(world.M21, world.M22, world.M23).Length() * (mirrorY ? -1f : 1f);
        var facing = Matrix.CreateScale(x, y, 1f) * cameraRotation;
        facing.Translation = world.Translation;
        return facing;
    }

    // The rectangle of the local plane z = 0, met from either side; null edge on.
    private static float? IntersectQuad(in BoundingBox local, Matrix world, in Ray ray)
    {
        var corner = Vector3.Transform(new Vector3(local.Min.X, local.Min.Y, 0f), world);
        var across = Vector3.Transform(new Vector3(local.Max.X, local.Min.Y, 0f), world) - corner;
        var up = Vector3.Transform(new Vector3(local.Min.X, local.Max.Y, 0f), world) - corner;

        var side = Vector3.Cross(ray.Direction, up);
        float determinant = Vector3.Dot(across, side);
        if (determinant == 0f)
        {
            return null;
        }

        var offset = ray.Position - corner;
        float u = Vector3.Dot(offset, side) / determinant;
        var cross = Vector3.Cross(offset, across);
        float v = Vector3.Dot(ray.Direction, cross) / determinant;
        float distance = Vector3.Dot(up, cross) / determinant;
        return u is >= 0f and <= 1f && v is >= 0f and <= 1f && distance >= 0f ? distance : null;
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
