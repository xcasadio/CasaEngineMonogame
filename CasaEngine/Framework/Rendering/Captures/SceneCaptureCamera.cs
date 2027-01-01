using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.Captures;

/// <summary>
/// The camera of a scene capture (ADR-0568): an orthographic one, declared in full, or the camera of the source view
/// (<see cref="OfView"/>). Without rotation a declared camera looks towards -Z with +Y up; turned by -90 degrees around X it looks
/// down, and the top of the image is towards -Z. Distances are in world units.
/// </summary>
internal readonly record struct SceneCaptureCamera(
    Vector3 Position, Quaternion Rotation, float Width, float Height, float NearPlane, float FarPlane)
{
    /// <summary>
    /// True for the camera of the source view: <see cref="Position"/> is then the centre of the captured rectangle, and the
    /// rotation and the planes are those of the view.
    /// </summary>
    public bool UsesView { get; private init; }

    /// <summary>
    /// The camera of the source view, on a rectangle parallel to its image plane. The world position of
    /// <paramref name="center"/> is taken before the depth warp of the view.
    /// </summary>
    public static SceneCaptureCamera OfView(Vector3 center, float width, float height)
        => new(center, Quaternion.Identity, width, height, 0f, 0f) { UsesView = true };

    /// <summary>
    /// Resolves the camera. <paramref name="source"/> is the frame the source view is drawn with: its eye may be moved without its
    /// camera component. False when the centre of the rectangle is not between the near and far planes of the view.
    /// </summary>
    public bool TryCreateShot(in RenderFrame source, out SceneCaptureShot shot)
    {
        if (!UsesView)
        {
            var declared = Matrix.CreateLookAt(
                Position,
                Position + Vector3.Transform(Vector3.Forward, Rotation),
                Vector3.Transform(Vector3.Up, Rotation));
            var volume = Matrix.CreateOrthographic(Width, Height, NearPlane, FarPlane);
            shot = new SceneCaptureShot(declared, volume, Position, CreateFrame(in declared, Position), Position, declared, volume);
            return true;
        }

        Vector3 center = DepthWarp.Apply(Position, DepthWarpView.Create(in source));
        Matrix view = source.View;
        Vector3 inView = Vector3.Transform(center, view);
        Vector4 clip = Vector4.Transform(new Vector4(inView, 1f), source.Projection);
        if (!(clip.W > 0f && clip.Z >= 0f && clip.Z <= clip.W))
        {
            shot = default;
            return false;
        }

        // The rectangle is parallel to the image plane: it is a rectangle of the image too. The projection of the view, cropped to
        // it, keeps the eye and the depths, whether the view is in perspective or orthographic.
        var half = new Vector3(Width * 0.5f, Height * 0.5f, 0f);
        Vector2 min = ToImage(inView - half, source.Projection);
        Vector2 max = ToImage(inView + half, source.Projection);
        Matrix crop = Matrix.Identity;
        crop.M11 = 2f / (max.X - min.X);
        crop.M22 = 2f / (max.Y - min.Y);
        crop.M41 = -(max.X + min.X) / (max.X - min.X);
        crop.M42 = -(max.Y + min.Y) / (max.Y - min.Y);
        shot = new SceneCaptureShot(
            view, source.Projection * crop, source.CameraPosition, CreateFrame(in view, center), source.UnshakenCameraPosition,
            source.UnshakenView, source.PictureProjection, source.ShowsParallaxLayersInPlace);
        return true;
    }

    private static Vector2 ToImage(Vector3 inView, in Matrix projection)
    {
        Vector4 clip = Vector4.Transform(new Vector4(inView, 1f), projection);
        return new Vector2(clip.X, clip.Y) / clip.W;
    }

    // The axes of a view matrix are its columns.
    private static Matrix CreateFrame(in Matrix view, Vector3 center) => new(
        view.M11, view.M21, view.M31, 0f,
        view.M12, view.M22, view.M32, 0f,
        view.M13, view.M23, view.M33, 0f,
        center.X, center.Y, center.Z, 1f);
}
