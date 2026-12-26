using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.ScreenTransitions;

/// <summary>Draws a <see cref="ScreenTransition"/> over the current render target. It restores the states of the device that it changes.</summary>
internal static class ScreenTransitionRenderer
{
    /// <summary>The time between two marks of a moving block.</summary>
    internal const float TrailStepSeconds = 0.04f;

    /// <summary>What is left of a mark after <see cref="BlockTransition.TrailSeconds"/>; it is dropped then.</summary>
    private const float TrailRemainder = 0.02f;

    /// <param name="image">The kept image, or null when there is none.</param>
    /// <param name="pixel">A white texture of one pixel.</param>
    /// <param name="width">The width of the view, whose top left corner is the origin.</param>
    /// <param name="height">Its height.</param>
    internal static void Draw(SpriteBatch spriteBatch, Texture2D image, Texture2D pixel, ScreenTransition transition, float elapsedSeconds, int seed, int width, int height)
    {
        var device = spriteBatch.GraphicsDevice;
        var blend = device.BlendState;
        var depth = device.DepthStencilState;
        var rasterizer = device.RasterizerState;
        var sampler = device.SamplerStates[0];

        switch (transition)
        {
            case BlockTransition blocks when image != null || elapsedSeconds >= blocks.Seconds:
                DrawBlocks(spriteBatch, image, pixel, blocks, elapsedSeconds, seed, width, height);
                break;
            case LineShakeTransition lines when image != null:
                DrawLines(spriteBatch, image, lines, elapsedSeconds, seed, width, height);
                break;
            case LineStretchTransition stretch when image != null:
                DrawStretched(spriteBatch, image, stretch, elapsedSeconds, width, height);
                break;
            case WindowTransition window:
                DrawAroundWindow(spriteBatch, pixel, window, elapsedSeconds, width, height);
                break;
        }

        device.BlendState = blend;
        device.DepthStencilState = depth;
        device.RasterizerState = rasterizer;
        device.SamplerStates[0] = sampler;
    }

    private static void DrawBlocks(SpriteBatch spriteBatch, Texture2D image, Texture2D pixel, BlockTransition transition, float elapsedSeconds, int seed, int width, int height)
    {
        var backdrop = transition.GetBackdrop(elapsedSeconds);
        Begin(spriteBatch, BlendState.Opaque);
        spriteBatch.Draw(pixel, new Rectangle(0, 0, width, height), backdrop);
        spriteBatch.End();

        if (elapsedSeconds >= transition.Seconds)
        {
            return;
        }

        // The marks, from the oldest to the newest. Each one is drawn whole, then everything drawn so far fades by one step into the backdrop.
        if (transition.TrailSeconds > 0f)
        {
            var newest = (int)(elapsedSeconds / TrailStepSeconds);
            var oldest = Math.Max(newest - (int)MathF.Ceiling(transition.TrailSeconds / TrailStepSeconds), 0);
            for (var mark = oldest; mark <= newest; mark++)
            {
                var time = mark * TrailStepSeconds;
                Begin(spriteBatch, BlendState.Opaque);
                DrawMovingBlocks(spriteBatch, image, transition, time, elapsedSeconds, seed, width, height);
                spriteBatch.End();

                var faded = 1f - MathF.Pow(TrailRemainder, Math.Min(elapsedSeconds - time, TrailStepSeconds) / transition.TrailSeconds);
                Begin(spriteBatch, BlendState.AlphaBlend);
                spriteBatch.Draw(pixel, new Rectangle(0, 0, width, height), backdrop * faded);
                spriteBatch.End();
            }
        }

        Begin(spriteBatch, BlendState.Opaque);
        for (var block = 0; block < transition.Columns * transition.Rows; block++)
        {
            DrawBlock(spriteBatch, image, transition, block, elapsedSeconds, seed, width, height);
        }

        spriteBatch.End();
    }

    // The blocks that have left their place by now, where they were at an earlier moment. The last mark of a block at rest is the one just before it left.
    private static void DrawMovingBlocks(SpriteBatch spriteBatch, Texture2D image, BlockTransition transition, float time, float elapsedSeconds, int seed, int width, int height)
    {
        for (var block = 0; block < transition.Columns * transition.Rows; block++)
        {
            var start = ScreenTransitionGeometry.GetBlockStart(transition, seed, block);
            if (start < elapsedSeconds && start < time + TrailStepSeconds)
            {
                DrawBlock(spriteBatch, image, transition, block, time, seed, width, height);
            }
        }
    }

    private static void DrawBlock(SpriteBatch spriteBatch, Texture2D image, BlockTransition transition, int block, float elapsedSeconds, int seed, int width, int height)
    {
        if (ScreenTransitionGeometry.TryGetBlockPiece(transition, seed, block, elapsedSeconds, width, height, out var source, out var destination))
        {
            spriteBatch.Draw(image, destination, ToImage(source, image, width, height), Color.White);
        }
    }

    private static void DrawLines(SpriteBatch spriteBatch, Texture2D image, LineShakeTransition transition, float elapsedSeconds, int seed, int width, int height)
    {
        Begin(spriteBatch, BlendState.Opaque);
        spriteBatch.Draw(image, new Rectangle(0, 0, width, height), Color.White);
        for (var line = 0; line < transition.Lines; line++)
        {
            var (top, lineHeight) = ScreenTransitionGeometry.GetLine(transition, line, height);
            var shift = ScreenTransitionGeometry.GetLineShift(transition, seed, line, elapsedSeconds, width);
            if (shift != 0 && lineHeight > 0)
            {
                spriteBatch.Draw(image, new Rectangle(shift, top, width, lineHeight), ToImage(new Rectangle(0, top, width, lineHeight), image, width, height), Color.White);
            }
        }

        spriteBatch.End();
    }

    private static void DrawStretched(SpriteBatch spriteBatch, Texture2D image, LineStretchTransition transition, float elapsedSeconds, int width, int height)
    {
        var front = ScreenTransitionGeometry.GetStretchFront(transition, elapsedSeconds, height);
        Begin(spriteBatch, BlendState.Opaque);
        spriteBatch.Draw(image, new Rectangle(0, 0, width, height), Color.White);
        if (front < height)
        {
            spriteBatch.Draw(image, new Rectangle(0, front, width, height - front), ToImage(new Rectangle(0, front - 1, width, 1), image, width, height), Color.White);
        }

        spriteBatch.End();
    }

    private static void DrawAroundWindow(SpriteBatch spriteBatch, Texture2D pixel, WindowTransition transition, float elapsedSeconds, int width, int height)
    {
        var window = ScreenTransitionGeometry.GetWindow(transition, elapsedSeconds, width, height);
        var backdrop = transition.GetBackdrop(elapsedSeconds);
        Begin(spriteBatch, BlendState.Opaque);
        spriteBatch.Draw(pixel, new Rectangle(0, 0, width, window.Top), backdrop);
        spriteBatch.Draw(pixel, new Rectangle(0, window.Bottom, width, height - window.Bottom), backdrop);
        spriteBatch.Draw(pixel, new Rectangle(0, window.Top, window.Left, window.Height), backdrop);
        spriteBatch.Draw(pixel, new Rectangle(window.Right, window.Top, width - window.Right, window.Height), backdrop);
        spriteBatch.End();
    }

    private static void Begin(SpriteBatch spriteBatch, BlendState blend)
        => spriteBatch.Begin(SpriteSortMode.Deferred, blend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone);

    // An image kept at another size than the view, after a resize, is stretched to it.
    private static Rectangle ToImage(Rectangle area, Texture2D image, int width, int height)
    {
        if (image.Width == width && image.Height == height)
        {
            return area;
        }

        var left = area.Left * image.Width / width;
        var top = area.Top * image.Height / height;
        return new Rectangle(left, top, Math.Max(area.Right * image.Width / width - left, 1), Math.Max(area.Bottom * image.Height / height - top, 1));
    }
}
