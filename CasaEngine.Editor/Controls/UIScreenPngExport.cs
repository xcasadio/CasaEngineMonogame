using System;
using System.IO;
using CasaEngine.Core.Logging;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Controls;

/// <summary>Writes the preview frame of the UI screen editor as a PNG file.</summary>
internal static class UIScreenPngExport
{
    /// <summary>
    /// Draws the desktop into a target of the window size and writes the part of it the frame covers.
    /// <paramref name="frameSize"/> is the whole frame, <paramref name="visibleFrame"/> the part of it on the window.
    /// A frame that is partly hidden gives its visible part and a warning; a hidden one gives no file.
    /// </summary>
    public static void Export(GraphicsDevice graphicsDevice, Action drawDesktop, Point frameSize,
        Rectangle visibleFrame, string path, Action<string> warn = null)
    {
        warn ??= Logs.WriteWarning;

        int width = Math.Max(1, graphicsDevice.PresentationParameters.BackBufferWidth);
        int height = Math.Max(1, graphicsDevice.PresentationParameters.BackBufferHeight);
        var visible = Rectangle.Intersect(visibleFrame, new Rectangle(0, 0, width, height));
        if (visible.Width <= 0 || visible.Height <= 0)
        {
            warn($"'{path}' was not written: the preview frame is hidden. Scroll or zoom out to show it.");
            return;
        }

        try
        {
            var pixels = new Color[visible.Width * visible.Height];
            using (var target = new RenderTarget2D(graphicsDevice, width, height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8))
            {
                var previousTargets = graphicsDevice.GetRenderTargets();
                graphicsDevice.SetRenderTarget(target);
                try
                {
                    graphicsDevice.Clear(Color.Transparent);
                    drawDesktop();
                }
                finally
                {
                    graphicsDevice.SetRenderTargets(previousTargets);
                }

                target.GetData(0, visible, pixels, 0, pixels.Length);
            }

            using var image = new Texture2D(graphicsDevice, visible.Width, visible.Height, false, SurfaceFormat.Color);
            image.SetData(pixels);
            using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
            image.SaveAsPng(stream, visible.Width, visible.Height);
        }
        catch (Exception exception)
        {
            warn($"'{path}' could not be written: {exception.Message}");
            return;
        }

        if (visible.Width < frameSize.X || visible.Height < frameSize.Y)
        {
            warn($"'{path}' holds only the visible part of the preview frame ({visible.Width}x{visible.Height} of " +
                 $"{frameSize.X}x{frameSize.Y}). Zoom out to export the whole frame.");
        }
    }
}
