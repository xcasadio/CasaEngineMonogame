using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.ScreenTransitions;

/// <summary>
/// Where the pieces of a <see cref="ScreenTransition"/> are at a moment. Every result depends only on its arguments, so a transition can be drawn at any moment, in any order.
/// </summary>
internal static class ScreenTransitionGeometry
{
    private const int JitterDraw = 0;
    private const int FirstMotionDraw = 1;
    private const int SecondMotionDraw = 2;
    private const int ThirdMotionDraw = 3;

    /// <summary>The place of a block before it leaves, in a view of <paramref name="width"/> by <paramref name="height"/> pixels.</summary>
    internal static Rectangle GetBlock(BlockTransition transition, int block, int width, int height)
    {
        var column = block % transition.Columns;
        var row = block / transition.Columns;
        return FromEdges(Edge(column, transition.Columns, width), Edge(row, transition.Rows, height),
            Edge(column + 1, transition.Columns, width), Edge(row + 1, transition.Rows, height));
    }

    /// <summary>The moment a block leaves its place.</summary>
    internal static float GetBlockStart(BlockTransition transition, int seed, int block)
        => transition.StartDelaySeconds + GetBlockOrderDelay(transition, block) + Draw(seed, block, JitterDraw) * transition.StartJitterSeconds;

    private static float GetBlockOrderDelay(BlockTransition transition, int block)
    {
        if (transition.Order == BlockOrder.AlternatingColumns)
        {
            var column = block % transition.Columns;
            var row = block / transition.Columns;
            var fromSide = Rank(Math.Min(column, transition.Columns - 1 - column), (transition.Columns + 1) / 2);
            var inColumn = Rank(column % 2 == 0 ? transition.Rows - 1 - row : row, transition.Rows);
            return fromSide * transition.ColumnSpreadSeconds + inColumn * transition.StartSpreadSeconds;
        }

        // The distance of the centre of the block to the centre of the view, as a part of the longest one.
        var x = Offset(block % transition.Columns, transition.Columns);
        var y = Offset(block / transition.Columns, transition.Rows);
        var longestX = Offset(0, transition.Columns);
        var longestY = Offset(0, transition.Rows);
        var longest = MathF.Sqrt(longestX * longestX + longestY * longestY);
        var distance = longest > 0f ? MathF.Sqrt(x * x + y * y) / longest : 0f;

        var rank = transition.Order == BlockOrder.CentreFirst ? distance * distance : 1f - distance;
        return rank * transition.StartSpreadSeconds;
    }

    /// <summary>
    /// The part of the image a block shows and the place it shows it at, at a moment. False once the block has left the view.
    /// </summary>
    internal static bool TryGetBlockPiece(
        BlockTransition transition, int seed, int block, float elapsedSeconds, int width, int height, out Rectangle source, out Rectangle destination)
    {
        source = GetBlock(transition, block, width, height);
        destination = source;
        var time = elapsedSeconds - GetBlockStart(transition, seed, block);
        if (time <= 0f)
        {
            return !source.IsEmpty;
        }

        switch (transition.Motion)
        {
            case GatherMotion gather:
                var flight = MathHelper.Lerp(gather.MinSeconds, gather.MaxSeconds, Draw(seed, block, FirstMotionDraw));
                var left = 1f - time / flight;
                if (!(left > 0f))
                {
                    return false;
                }

                var view = new Vector2(width, height);
                var target = gather.Target * view;
                var bend = Vector2.Lerp(gather.Target, new Vector2(Draw(seed, block, SecondMotionDraw), Draw(seed, block, ThirdMotionDraw)), gather.Scatter) * view;
                var home = new Vector2(source.X + source.Width / 2f, source.Y + source.Height / 2f);
                var centre = Vector2.Lerp(Vector2.Lerp(target, bend, left), home, left);

                var pieceWidth = (int)MathF.Round(source.Width * left);
                var pieceHeight = (int)MathF.Round(source.Height * left);
                source = new Rectangle(source.X + (source.Width - pieceWidth) / 2, source.Y + (source.Height - pieceHeight) / 2, pieceWidth, pieceHeight);
                destination = new Rectangle((int)MathF.Round(centre.X - pieceWidth / 2f), (int)MathF.Round(centre.Y - pieceHeight / 2f), pieceWidth, pieceHeight);
                return pieceWidth > 0 && pieceHeight > 0;

            case ShrinkMotion shrink:
                var kept = 1f - time / shrink.Seconds;
                var keptWidth = (int)MathF.Round(source.Width * kept);
                var keptHeight = (int)MathF.Round(source.Height * kept);
                source = new Rectangle(source.X + (source.Width - keptWidth) / 2, source.Y + (source.Height - keptHeight) / 2, keptWidth, keptHeight);
                destination = source;
                return keptWidth > 0 && keptHeight > 0;

            case FallMotion fall:
                var side = (2f * Draw(seed, block, FirstMotionDraw) - 1f) * fall.MaxSideSpeed * time;
                var jump = MathHelper.Lerp(fall.MinJumpSpeed, fall.MaxJumpSpeed, Draw(seed, block, SecondMotionDraw));
                var drop = (fall.Gravity * time / 2f - jump) * time;
                destination.Offset((int)MathF.Round(side * width), (int)MathF.Round(drop * height));
                return destination.Intersects(new Rectangle(0, 0, width, height));

            default:
                return false;
        }
    }

    /// <summary>The top and the height of a line, in a view of <paramref name="height"/> pixels.</summary>
    internal static (int Top, int Height) GetLine(LineShakeTransition transition, int line, int height)
    {
        var top = Edge(line, transition.Lines, height);
        return (top, Edge(line + 1, transition.Lines, height) - top);
    }

    /// <summary>The sideways shift of a line at a moment, in pixels of a view of <paramref name="width"/> pixels.</summary>
    internal static int GetLineShift(LineShakeTransition transition, int seed, int line, float elapsedSeconds, int width)
    {
        // The elapsed time is a sum of steps: a hair under a whole number of shakes counts as that number.
        var shake = (int)MathF.Floor(elapsedSeconds * transition.ShakesPerSecond + 0.001f);
        var reach = transition.MaxShift * transition.GetProgress(elapsedSeconds) * width;
        return (int)MathF.Round((2f * Draw(seed, line, shake) - 1f) * reach);
    }

    /// <summary>The bottom of the line of the front at a moment, in a view of <paramref name="height"/> pixels: everything from there on repeats the row of pixels just above.</summary>
    internal static int GetStretchFront(LineStretchTransition transition, float elapsedSeconds, int height)
    {
        var climbed = Math.Clamp(elapsedSeconds / (transition.StretchSeconds ?? transition.Seconds), 0f, 1f);
        var line = (int)MathF.Round((transition.Lines - 1) * (1f - climbed));
        return Math.Max(Edge(line + 1, transition.Lines, height), 1);
    }

    /// <summary>The rectangle through which the live view is seen at a moment.</summary>
    internal static Rectangle GetWindow(WindowTransition transition, float elapsedSeconds, int width, int height)
    {
        var size = Math.Clamp(MathHelper.Lerp(transition.FromSize, transition.ToSize, transition.GetProgress(elapsedSeconds)), 0f, 1f);
        var marginX = (int)MathF.Round(width * (1f - size) / 2f);
        var marginY = (int)MathF.Round(height * (1f - size) / 2f);
        return new Rectangle(marginX, marginY, width - 2 * marginX, height - 2 * marginY);
    }

    /// <summary>A number from 0 (included) to 1 (excluded) for each piece and each draw of a seed.</summary>
    internal static float Draw(int seed, int piece, int draw)
    {
        // The finalizer of SplitMix64: neighbouring pieces get unrelated numbers without any state.
        var value = unchecked((ulong)(uint)seed * 0x9E3779B97F4A7C15UL + (((ulong)(uint)piece << 32) | (uint)draw) + 0x9E3779B97F4A7C15UL);
        value = unchecked((value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL);
        value = unchecked((value ^ (value >> 27)) * 0x94D049BB133111EBUL);
        value ^= value >> 31;
        return (value >> 40) / (float)(1 << 24);
    }

    private static int Edge(int index, int count, int size) => (int)((long)index * size / count);

    // The place of an item among the others, from 0 for the first one to 1 for the last one.
    private static float Rank(int index, int count) => count > 1 ? index / (count - 1f) : 0f;

    private static float Offset(int index, int count) => (index + 0.5f) / count - 0.5f;

    private static Rectangle FromEdges(int left, int top, int right, int bottom) => new(left, top, right - left, bottom - top);
}
