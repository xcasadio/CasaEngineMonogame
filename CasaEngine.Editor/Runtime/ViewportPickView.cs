using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime;

/// <summary>How the view was seen when it was clicked: what the handles and the icons are projected with.</summary>
internal readonly record struct ViewportPickView(Viewport Viewport, Matrix View, Matrix Projection, Vector3 Eye)
{
    public static ViewportPickView Of(CameraComponent camera, RenderTargetSurface surface) => new(
        new Viewport(0, 0, surface.ViewportRect.Width, surface.ViewportRect.Height),
        camera.ViewMatrix,
        camera.ProjectionMatrix,
        camera.WorldMatrixNoScale.Translation);
}
