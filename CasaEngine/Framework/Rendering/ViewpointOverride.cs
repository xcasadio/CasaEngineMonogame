using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Another viewpoint than the camera of a view, for the drawn picture only (the free camera of the debug tools): the camera
/// the game reads and sets does not move. See <see cref="RenderView.ViewpointOverride"/>.
/// </summary>
internal readonly record struct ViewpointOverride(Matrix View, Vector3 Eye)
{
    /// <summary>
    /// <paramref name="frame"/> seen from this viewpoint. The projection, the camera and the unshaken view stay those of the
    /// game, so the camera occluders give way as they would for the player; the shakes of the camera do not apply.
    /// </summary>
    public RenderFrame ApplyTo(in RenderFrame frame) => frame with
    {
        View = View,
        ViewProjection = View * frame.Projection,
        CameraPosition = Eye,
    };
}
