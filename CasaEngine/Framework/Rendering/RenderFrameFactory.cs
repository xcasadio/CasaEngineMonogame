using CasaEngine.Framework.Scene.CameraShakes;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Shadows;
using Microsoft.Xna.Framework;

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
        return From(camera, viewportRect, default, null, null);
    }

    /// <summary>
    /// Creates a <see cref="RenderFrame"/> from <paramref name="camera"/>, an explicit viewport rectangle,
    /// and resolved per-view environment data.
    /// </summary>
    public static RenderFrame From(CameraComponent camera, Rectangle viewportRect, in ResolvedEnvironmentSettings environment)
    {
        return From(camera, viewportRect, in environment, null, null);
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
        Matrix unshakenView = camera.UnshakenViewMatrix;
        Vector3 position = camera.EyePosition;
        CameraShakeOffset shake = camera.ShakeOffset;
        if (shake.IsZero)
        {
            return new RenderFrame(unshakenView, camera.ProjectionMatrix, position, viewportRect, in environment, lighting, shadows)
            {
                Camera = camera,
            };
        }

        // The eye of the drawn picture is the shaken one (ADR-0417 D1): the fog, the reflections and the sorting follow it.
        Matrix view = unshakenView * shake.ToViewMatrix();
        Vector3 eye = position + Vector3.TransformNormal(shake.Position, Matrix.Invert(unshakenView));
        return new RenderFrame(view, camera.ProjectionMatrix, eye, viewportRect, in environment, lighting, shadows)
        {
            Camera = camera,
            UnshakenView = unshakenView,
            UnshakenCameraPosition = position,
        };
    }

    /// <summary>
    /// Creates a <see cref="RenderFrame"/> from <paramref name="camera"/> using its own viewport bounds.
    /// </summary>
    public static RenderFrame From(CameraComponent camera)
    {
        return From(camera, camera.Viewport.Bounds);
    }
}
