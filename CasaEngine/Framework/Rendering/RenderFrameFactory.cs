using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shadows;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Helper that builds a <see cref="RenderFrame"/> from a camera component.
/// </summary>
public static class RenderFrameFactory
{
    /// <summary>
    /// Creates a <see cref="RenderFrame"/> from <paramref name="camera"/> and an explicit viewport rectangle.
    /// </summary>
    public static RenderFrame From(CameraComponent camera, Rectangle viewportRect)
    {
        return new RenderFrame(
            camera.ViewMatrix,
            camera.ProjectionMatrix,
            camera.EyePosition,
            viewportRect) { Camera = camera };
    }

    /// <summary>
    /// Creates a <see cref="RenderFrame"/> from <paramref name="camera"/>, an explicit viewport rectangle,
    /// and resolved per-view environment data.
    /// </summary>
    public static RenderFrame From(CameraComponent camera, Rectangle viewportRect, in ResolvedEnvironmentSettings environment)
    {
        return new RenderFrame(
            camera.ViewMatrix,
            camera.ProjectionMatrix,
            camera.EyePosition,
            viewportRect,
            in environment,
            null) { Camera = camera };
    }

    /// <summary>
    /// Creates a <see cref="RenderFrame"/> from <paramref name="camera"/>, an explicit viewport rectangle,
    /// and resolved per-view environment and lighting data.
    /// </summary>
    public static RenderFrame From(
        CameraComponent camera,
        Rectangle viewportRect,
        in ResolvedEnvironmentSettings environment,
        LightingContext lighting)
        => From(camera, viewportRect, in environment, lighting, null);

    public static RenderFrame From(
        CameraComponent camera,
        Rectangle viewportRect,
        in ResolvedEnvironmentSettings environment,
        LightingContext lighting,
        ShadowSettings shadows)
    {
        return new RenderFrame(
            camera.ViewMatrix,
            camera.ProjectionMatrix,
            camera.EyePosition,
            viewportRect,
            in environment,
            lighting,
            shadows) { Camera = camera };
    }

    /// <summary>
    /// Creates a <see cref="RenderFrame"/> from <paramref name="camera"/> using its own viewport bounds.
    /// </summary>
    public static RenderFrame From(CameraComponent camera)
    {
        return From(camera, camera.Viewport.Bounds);
    }
}
