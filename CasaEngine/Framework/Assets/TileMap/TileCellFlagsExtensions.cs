using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Assets.TileMap;

public static class TileCellFlagsExtensions
{
    /// <summary>The sprite flips of the horizontal and vertical flags of a tile cell.</summary>
    public static SpriteEffects ToSpriteEffects(this TileCellFlags flags)
    {
        var effects = SpriteEffects.None;
        if ((flags & TileCellFlags.FlipHorizontal) != 0)
        {
            effects |= SpriteEffects.FlipHorizontally;
        }

        if ((flags & TileCellFlags.FlipVertical) != 0)
        {
            effects |= SpriteEffects.FlipVertically;
        }

        return effects;
    }
}
