using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.UI;

/// <summary>
/// Gives the position, on the desktop of a view, of a world point seen by a camera (ADR-0346): to put a label or a
/// dialogue box over a world object, the way <c>Camera.WorldToScreenPoint</c>, <c>Camera3D.unproject_position</c> or
/// <c>ProjectWorldToScreen</c> do.
/// <para/>
/// The desktop of a view is the rectangle the view is drawn into, local to it, and the 3D of the view is drawn there with
/// the view and projection matrices of its camera: a perspective camera's picture offset and scale are in its projection,
/// so the position follows the picture. That holds in every virtual resolution mode, the desktop having the size of the
/// target the view is drawn into. Allocation-free: meant to be called every frame.
/// </summary>
public static class UIWorldProjection
{
    /// <summary>
    /// Projects <paramref name="worldPoint"/> through <paramref name="view"/> and <paramref name="projection"/> onto
    /// <paramref name="uiBounds"/>, the rectangle of the desktop the view shows (<see cref="global::MGUI.Core.UI.MGDesktop.ValidScreenBounds"/>).
    /// </summary>
    /// <param name="uiPosition">The position on the desktop, y down; <see cref="Vector2.Zero"/> when there is none.</param>
    /// <returns>False when the point is behind the camera or outside its near and far planes.</returns>
    public static bool TryProject(in Matrix view, in Matrix projection, Rectangle uiBounds, Vector3 worldPoint, out Vector2 uiPosition)
    {
        Vector4 viewPoint = Vector4.Transform(new Vector4(worldPoint, 1f), view);
        Vector4 clip = Vector4.Transform(viewPoint, projection);

        // Behind the camera, on its plane, or not a number: no position.
        if (!(clip.W > 0f))
        {
            uiPosition = Vector2.Zero;
            return false;
        }

        float inverseW = 1f / clip.W;
        float depth = clip.Z * inverseW;
        if (!(depth >= 0f && depth <= 1f))
        {
            uiPosition = Vector2.Zero;
            return false;
        }

        float ndcX = clip.X * inverseW;
        float ndcY = clip.Y * inverseW;
        uiPosition = new Vector2(
            uiBounds.X + (ndcX + 1f) * 0.5f * uiBounds.Width,
            uiBounds.Y + (1f - ndcY) * 0.5f * uiBounds.Height);
        return true;
    }

    /// <summary>
    /// Projects <paramref name="worldPoint"/> through <paramref name="camera"/>'s view and projection matrices onto
    /// <paramref name="uiBounds"/>. See <see cref="TryProject(in Matrix, in Matrix, Rectangle, Vector3, out Vector2)"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="camera"/> is null.</exception>
    public static bool TryProject(CameraComponent camera, Rectangle uiBounds, Vector3 worldPoint, out Vector2 uiPosition)
    {
        ArgumentNullException.ThrowIfNull(camera);

        Matrix view = camera.ViewMatrix;
        Matrix projection = camera.ProjectionMatrix;
        return TryProject(in view, in projection, uiBounds, worldPoint, out uiPosition);
    }
}
