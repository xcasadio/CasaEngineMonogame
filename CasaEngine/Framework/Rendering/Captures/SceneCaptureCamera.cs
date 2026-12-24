using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Captures;

/// <summary>
/// The orthographic camera of a scene capture (ADR-0413). Without rotation it looks towards -Z with +Y up; turned by -90 degrees
/// around X it looks down, and the top of the image is towards -Z. Distances are in world units.
/// </summary>
internal readonly record struct SceneCaptureCamera(
    Vector3 Position, Quaternion Rotation, float Width, float Height, float NearPlane, float FarPlane)
{
    public Matrix CreateView()
        => Matrix.CreateLookAt(
            Position,
            Position + Vector3.Transform(Vector3.Forward, Rotation),
            Vector3.Transform(Vector3.Up, Rotation));

    public Matrix CreateProjection() => Matrix.CreateOrthographic(Width, Height, NearPlane, FarPlane);
}
