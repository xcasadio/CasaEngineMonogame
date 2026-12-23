using CasaEngine.Framework.Assets.Sprites;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Assets.Animations;

public static class Animation2dBoundsCalculator
{
    public static bool TryCalculateLocalBounds(
        Animation2dCompositionRuntimeState runtimeState,
        IReadOnlyDictionary<Guid, SpriteData> spriteDataById,
        out BoundingBox bounds)
    {
        ArgumentNullException.ThrowIfNull(runtimeState);
        ArgumentNullException.ThrowIfNull(spriteDataById);

        var min = new Vector3(float.MaxValue, float.MaxValue, 0f);
        var max = new Vector3(float.MinValue, float.MinValue, 0.1f);
        var hasVisibleSprite = false;

        for (var partIndex = 0; partIndex < runtimeState.Parts.Count; partIndex++)
        {
            var part = runtimeState.Parts[partIndex];
            if (!part.Visible || !spriteDataById.TryGetValue(part.SpriteId, out var spriteData))
            {
                continue;
            }

            Vector2 topLeft;
            Vector2 topRight;
            Vector2 bottomRight;
            Vector2 bottomLeft;
            if (part.HasCorners)
            {
                // ADR-0069: the corners of the free quad, offsets from the part position (rotation is ignored, as when drawing).
                topLeft = part.CornerTopLeft + part.Position;
                topRight = part.CornerTopRight + part.Position;
                bottomRight = part.CornerBottomRight + part.Position;
                bottomLeft = part.CornerBottomLeft + part.Position;
            }
            else
            {
                topLeft = RotateCorner(new Vector2(-spriteData.Origin.X, spriteData.Origin.Y), part.Rotation) + part.Position;
                topRight = RotateCorner(new Vector2(spriteData.PositionInTexture.Width - spriteData.Origin.X, spriteData.Origin.Y), part.Rotation) + part.Position;
                bottomRight = RotateCorner(new Vector2(spriteData.PositionInTexture.Width - spriteData.Origin.X, spriteData.Origin.Y - spriteData.PositionInTexture.Height), part.Rotation) + part.Position;
                bottomLeft = RotateCorner(new Vector2(-spriteData.Origin.X, spriteData.Origin.Y - spriteData.PositionInTexture.Height), part.Rotation) + part.Position;
            }

            min.X = MathF.Min(min.X, MathF.Min(MathF.Min(topLeft.X, topRight.X), MathF.Min(bottomRight.X, bottomLeft.X)));
            min.Y = MathF.Min(min.Y, MathF.Min(MathF.Min(topLeft.Y, topRight.Y), MathF.Min(bottomRight.Y, bottomLeft.Y)));
            max.X = MathF.Max(max.X, MathF.Max(MathF.Max(topLeft.X, topRight.X), MathF.Max(bottomRight.X, bottomLeft.X)));
            max.Y = MathF.Max(max.Y, MathF.Max(MathF.Max(topLeft.Y, topRight.Y), MathF.Max(bottomRight.Y, bottomLeft.Y)));
            hasVisibleSprite = true;
        }

        bounds = hasVisibleSprite ? new BoundingBox(min, max) : default;
        return hasVisibleSprite;
    }

    /// <summary>
    /// The distance from the origin of the sprite to the farthest corner drawn, once scaled: the radius of a sphere that holds
    /// the sprite however it is turned about its origin (ADR-0391). The corners are those the renderer draws: a rectangle turns
    /// about its centre.
    /// </summary>
    internal static bool TryCalculateRadius(
        Animation2dCompositionRuntimeState runtimeState,
        IReadOnlyDictionary<Guid, SpriteData> spriteDataById,
        Vector2 scale,
        out float radius)
    {
        var squaredRadius = 0f;
        var hasVisibleSprite = false;

        for (var partIndex = 0; partIndex < runtimeState.Parts.Count; partIndex++)
        {
            var part = runtimeState.Parts[partIndex];
            if (!part.Visible || !spriteDataById.TryGetValue(part.SpriteId, out var spriteData))
            {
                continue;
            }

            hasVisibleSprite = true;
            if (part.HasCorners)
            {
                Include(part.Position + part.CornerTopLeft);
                Include(part.Position + part.CornerTopRight);
                Include(part.Position + part.CornerBottomLeft);
                Include(part.Position + part.CornerBottomRight);
                continue;
            }

            var halfSize = new Vector2(spriteData.PositionInTexture.Width, spriteData.PositionInTexture.Height) * 0.5f;
            var centre = part.Position + new Vector2(halfSize.X - spriteData.Origin.X, spriteData.Origin.Y - halfSize.Y);
            var diagonal = RotateCorner(halfSize, part.Rotation);
            var otherDiagonal = RotateCorner(new Vector2(halfSize.X, -halfSize.Y), part.Rotation);
            Include(centre + diagonal);
            Include(centre - diagonal);
            Include(centre + otherDiagonal);
            Include(centre - otherDiagonal);
        }

        radius = MathF.Sqrt(squaredRadius);
        return hasVisibleSprite;

        void Include(Vector2 corner)
        {
            squaredRadius = MathF.Max(squaredRadius, (corner * scale).LengthSquared());
        }
    }

    /// <summary>
    /// The distance from the origin of the sprite to the farthest corner drawn by any direction at any time, before any scale; 0
    /// when nothing is drawn. The tracks are stepped, so the times of the keys are the only ones to look at. A mirror around the
    /// origin changes no distance.
    /// </summary>
    internal static float CalculateRadius(DirectionalAnimation2d directionalAnimation, IReadOnlyDictionary<Guid, SpriteData> spriteDataById)
    {
        var largestRadius = 0f;
        var times = new SortedSet<float>();
        foreach (var animation in directionalAnimation.Animations)
        {
            times.Clear();
            times.Add(0f);
            foreach (var track in animation.Tracks)
            {
                AddKeyTimes(track, times);
            }

            var sampler = new Animation2dCompositionSampler(Animation2dCompositionAdapter.Create(animation));
            foreach (var time in times)
            {
                sampler.Seek(time);
                if (TryCalculateRadius(sampler.RuntimeState, spriteDataById, Vector2.One, out var radius))
                {
                    largestRadius = MathF.Max(largestRadius, radius);
                }
            }
        }

        return largestRadius;
    }

    private static void AddKeyTimes(Animation2dTrackData track, SortedSet<float> times)
    {
        foreach (var key in track.SpriteKeyframes) times.Add(key.TimeSeconds);
        foreach (var key in track.PositionKeyframes) times.Add(key.TimeSeconds);
        foreach (var key in track.VisibleKeyframes) times.Add(key.TimeSeconds);
        foreach (var key in track.RotationKeyframes) times.Add(key.TimeSeconds);
        foreach (var key in track.CornerKeyframes) times.Add(key.TimeSeconds);
    }

    private static Vector2 RotateCorner(Vector2 corner, float rotation)
    {
        if (Math.Abs(rotation) < 0.0001f)
        {
            return corner;
        }

        float cos = MathF.Cos(rotation);
        float sin = MathF.Sin(rotation);
        return new Vector2(
            (corner.X * cos) - (corner.Y * sin),
            (corner.X * sin) + (corner.Y * cos));
    }
}