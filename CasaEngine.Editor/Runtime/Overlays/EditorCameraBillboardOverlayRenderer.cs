using System;
using System.Collections.Generic;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>
/// Draws the camera icon of each camera of the world at a constant size on screen, without depth test
/// (ai-agent/tasks/editor-camera-gizmo-tasks.md, P1). Same rules as <see cref="EditorLightBillboardOverlayRenderer"/>.
/// </summary>
public sealed class EditorCameraBillboardOverlayRenderer : IDisposable
{
    public const int IconSizePixels = 26;
    public const string IconName = "icons/png-white/camera";

    private readonly SpriteBatch _spriteBatch;

    public EditorCameraBillboardOverlayRenderer(GraphicsDevice graphicsDevice)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        _spriteBatch = new SpriteBatch(graphicsDevice);
    }

    public int LastDrawnItemCount { get; internal set; }

    public void Draw(
        GraphicsDevice graphicsDevice,
        in RenderFrame frame,
        IReadOnlyList<EditorCameraOverlayItem> cameras)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(cameras);

        LastDrawnItemCount = 0;

        Texture2D texture = EditorIcons.Camera;
        if (cameras.Count == 0 || texture == null)
        {
            return;
        }

        using var guard = new GraphicsStateGuard(graphicsDevice);
        var viewport = new Viewport(frame.ViewportRect);

        _spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone);

        for (int index = 0; index < cameras.Count; index++)
        {
            if (DrawCameraIcon(viewport, in frame, texture, cameras[index]))
            {
                LastDrawnItemCount++;
            }
        }

        _spriteBatch.End();
    }

    public void Dispose()
    {
        _spriteBatch.Dispose();
    }

    private bool DrawCameraIcon(Viewport viewport, in RenderFrame frame, Texture2D texture, in EditorCameraOverlayItem camera)
    {
        Vector3 projected = viewport.Project(camera.Position, frame.Projection, frame.View, Matrix.Identity);
        if (projected.Z < 0.0f || projected.Z > 1.0f)
        {
            return false;
        }

        if (projected.X < viewport.X || projected.X > viewport.X + viewport.Width
            || projected.Y < viewport.Y || projected.Y > viewport.Y + viewport.Height)
        {
            return false;
        }

        const int halfSize = IconSizePixels / 2;
        var destination = new Rectangle(
            (int)MathF.Round(projected.X) - halfSize,
            (int)MathF.Round(projected.Y) - halfSize,
            IconSizePixels,
            IconSizePixels);

        _spriteBatch.Draw(texture, destination, Color.White);
        return true;
    }
}
