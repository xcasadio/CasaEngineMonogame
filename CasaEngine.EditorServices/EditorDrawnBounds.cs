using CasaEngine.Core.Math.Geometry;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices;

/// <summary>
/// Where what was met stands in the drawing: a sprite by the sort of the renderer (<see cref="SpriteDrawSort"/>). Everything
/// else has the default value and is drawn before the sprites.
/// </summary>
internal readonly record struct EditorDrawRank(bool IsSprite, SpriteDrawSort Sort)
{
    /// <summary>A sprite that writes no depth: the depth of those behind it does not hide them from it.</summary>
    public bool IsTranslucentSprite => IsSprite && Sort.Translucent;

    /// <summary>Negative when <paramref name="left"/> is drawn over <paramref name="right"/>.</summary>
    public static int CompareTopFirst(in EditorDrawRank left, in EditorDrawRank right)
    {
        int order = right.IsSprite.CompareTo(left.IsSprite);
        if (order != 0 || !left.IsSprite)
        {
            return order;
        }

        var leftSort = left.Sort;
        var rightSort = right.Sort;
        return SpriteDrawSort.Compare(in rightSort, in leftSort);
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
    /// plane when <paramref name="cameraRotation"/> is given, and by the cube around it otherwise. A parallax layer is met by the
    /// copy its sprite places, where <paramref name="parallaxView"/> moves it, or at its place, its offset included, when that is
    /// null (ADR-0612); the other copies of a repeated layer are not met.
    /// </summary>
    public static float? Intersect(
        SceneComponent component, in Ray ray, Matrix? cameraRotation = null, RenderFrame? parallaxView = null)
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
                Matrix drawn;
                if (sprite.Billboard != SpriteBillboardMode.FaceCamera)
                {
                    drawn = sprite.WorldMatrixWithScale;
                }
                else if (cameraRotation is { } rotation)
                {
                    drawn = FacingCamera(sprite, in rotation);
                }
                else
                {
                    break;
                }

                if (!TryGetLayerShift(sprite, cameraRotation, in parallaxView, out var shift))
                {
                    return null;
                }

                drawn.Translation += shift;
                return IntersectQuad(in local, drawn, in ray);
            }

            case AnimatedSpriteComponent animated when animated.TryGetComposedLocalBounds(out var composed):
                return IntersectQuad(in composed, DrawnMatrix(animated), in ray);
        }

        BoundingBox box = component.BoundingBox;
        return box.Contains(ray.Position) == ContainmentType.Disjoint ? ray.Intersects(box) : null;
    }

    // The rotation of the camera, turned over, holds its right and its top where a view does.
    private static bool TryGetLayerShift(
        StaticSpriteComponent sprite, Matrix? cameraRotation, in RenderFrame? parallaxView, out Vector3 shift)
    {
        RenderFrame frame = parallaxView ?? new RenderFrame
        {
            UnshakenView = Matrix.Transpose(cameraRotation ?? Matrix.Identity),
            ShowsParallaxLayersInPlace = true,
        };
        return sprite.TryGetLayerShift(in frame, out shift);
    }

    /// <summary>
    /// The box around what the root component of <paramref name="entity"/>, what is attached under it and the child
    /// entities draw, false when they draw nothing that has a size: a marker (a light, a camera) has none, and neither have
    /// particles, whose box changes as they fly.
    /// </summary>
    public static bool TryGetSolidBounds(Entity entity, out BoundingBox bounds)
    {
        bounds = default;
        bool found = false;
        AddSolidBounds(entity, ref bounds, ref found);
        return found;
    }

    private static void AddSolidBounds(Entity entity, ref BoundingBox bounds, ref bool found)
    {
        if (entity.RootComponent is { } root)
        {
            AddSolidBounds(root, ref bounds, ref found);
        }

        // A scene component beside the root does not follow it: counted, it would move the root away from the surface.
        foreach (Entity child in entity.Children)
        {
            AddSolidBounds(child, ref bounds, ref found);
        }
    }

    private static void AddSolidBounds(SceneComponent component, ref BoundingBox bounds, ref bool found)
    {
        if (component is not ParticleSystemComponent && DrawsSomething(component))
        {
            BoundingBox own = component.BoundingBox;
            bounds = found ? BoundingBox.CreateMerged(bounds, own) : own;
            found = true;
        }

        foreach (SceneComponent child in component.Children)
        {
            AddSolidBounds(child, ref bounds, ref found);
        }
    }

    /// <summary>
    /// Where the component stands in the drawing, seen along <paramref name="cameraForward"/>. The two other arguments place a
    /// parallax layer, as in <see cref="Intersect"/>.
    /// </summary>
    public static EditorDrawRank RankOf(
        SceneComponent component, Vector3 cameraForward, Matrix? cameraRotation = null, RenderFrame? parallaxView = null)
    {
        var sprite = component as StaticSpriteComponent;
        if (component is VideoSpriteComponent video)
        {
            return Ranked(false, default, false, video.DrawOrder, component.Position, component.Position.Z);
        }

        if (sprite == null && component is not AnimatedSpriteComponent)
        {
            return default;
        }

        // The centre of the quad as it is drawn, the measure of the translucent sprites.
        var position = component.Position;
        var shift = Vector3.Zero;
        if (sprite != null && TryGetLayerShift(sprite, cameraRotation, in parallaxView, out shift))
        {
            position += shift;
        }

        var centre = position;
        if (sprite is { LoadedSpriteData: { } data })
        {
            var local = SpriteDataBoundsCalculator.CalculateLocalBounds(data);
            if (sprite.Billboard != SpriteBillboardMode.FaceCamera)
            {
                centre = Vector3.Transform((local.Min + local.Max) * 0.5f, sprite.WorldMatrixWithScale) + shift;
            }
        }
        else if (component is AnimatedSpriteComponent animated && animated.TryGetComposedLocalBounds(out var composed))
        {
            centre = Vector3.Transform((composed.Min + composed.Max) * 0.5f, DrawnMatrix(animated));
        }

        if (component.Owner?.GetComponent<DepthSortable2DComponent>() is { } sortable)
        {
            var key = sortable.BuildSortKey(position, component.Owner.World?.CurrentRenderFrame);
            return Ranked(true, key, sprite?.Translucent == true, 0, centre, position.Z);
        }

        // A blended sprite is translucent without having to say so.
        return sprite == null
            ? Ranked(false, default, false, 0, centre, position.Z)
            : Ranked(false, default, sprite.Translucent || sprite.BlendMode != SpriteBlendMode.Opaque, sprite.DrawOrder, centre, position.Z);

        EditorDrawRank Ranked(bool hasKey, RenderSortKey2D key, bool translucent, int drawOrder, Vector3 at, float z)
            => new(true, new SpriteDrawSort(
                hasKey, key, translucent, drawOrder, -Vector3.Dot(at, cameraForward), z));
    }

    // The renderer places the parts of an animated sprite in the plane XY, by the position and scale of the component: its
    // rotation is left out.
    private static Matrix DrawnMatrix(AnimatedSpriteComponent animated)
    {
        var scale = animated.Scale;
        var drawn = Matrix.CreateScale(scale.X, scale.Y, 1f);
        drawn.Translation = animated.Position;
        return drawn;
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
