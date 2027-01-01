using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// A component that moves the picture of the perspective camera of its entity without moving the camera (ADR-0609). The camera asks
/// it at each read of its projection, so the answer depends on no order of update; a read must change no state the next one sees.
/// </summary>
internal interface IPictureShift
{
    /// <summary>
    /// The offset to draw the picture of <paramref name="camera"/> with, in the units of
    /// <see cref="PerspectiveCameraComponent.PictureOffset"/>; <paramref name="pictureOffset"/>, the authored one, when nothing moves it.
    /// </summary>
    Vector2 ShiftPicture(PerspectiveCameraComponent camera, Vector2 pictureOffset);
}
