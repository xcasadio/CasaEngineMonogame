using Microsoft.Xna.Framework;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.PostProcess;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Holds the camera data for a single render pass.
/// Passed to renderers when flushing per-view.
/// </summary>
public readonly struct RenderFrame
{
    public Matrix View { get; init; }
    public Matrix Projection { get; init; }
    public Matrix ViewProjection { get; init; }
    public Vector3 CameraPosition { get; init; }

    /// <summary>
    /// The view without the shakes of the camera (ADR-0417), at the drawn pose; <see cref="View"/> without a shake. For a decision
    /// that must not flicker while the picture shakes.
    /// </summary>
    internal Matrix UnshakenView { get; init; }

    /// <summary>
    /// The projection of the whole picture of the view; <see cref="Projection"/> but for a capture of a part of the view
    /// (ADR-0568). For what is placed from the middle of the picture (ADR-0612).
    /// </summary>
    internal Matrix PictureProjection { get; init; }

    /// <summary>The value of <see cref="RenderView.ShowsParallaxLayersInPlace"/> for the view being drawn.</summary>
    internal bool ShowsParallaxLayersInPlace { get; init; }

    /// <summary>The eye of <see cref="UnshakenView"/>; <see cref="CameraPosition"/> without a shake.</summary>
    internal Vector3 UnshakenCameraPosition { get; init; }

    /// <summary>The orientation of the camera in the world, read from <see cref="View"/>: its axes X, Y and Z are the right, the top and the back of the view.</summary>
    internal Quaternion CameraRotation
    {
        get
        {
            Matrix rotation = View;
            rotation.Translation = Vector3.Zero;
            return Quaternion.CreateFromRotationMatrix(Matrix.Transpose(rotation));
        }
    }

    /// <summary>Screen-space viewport rectangle (in pixels).</summary>
    public Rectangle ViewportRect { get; init; }

    /// <summary>Effective environment data for the current view.</summary>
    public ResolvedEnvironmentSettings Environment { get; init; }

    /// <summary>Effective lighting data for the current view.</summary>
    public LightingContext Lighting { get; init; }

    /// <summary>Effective forward shadow-map settings for the current view.</summary>
    public ShadowSettings Shadows { get; init; }

    /// <summary>Cache of the image-based-lighting textures, set by <see cref="RenderPipeline"/> (ADR-0110); null otherwise.</summary>
    public IblCache Ibl { get; init; }

    /// <summary>
    /// Host of the scene depth pre-pass (ADR-0116), set by <see cref="RenderPipeline"/>; null otherwise. It carries the state of the
    /// view being rendered: the renderers draw their depth only when <see cref="SceneDepthPrepass.IsActive"/>.
    /// </summary>
    public SceneDepthPrepass SceneDepth { get; init; }

    /// <summary>
    /// The camera the frame was built from, set by <see cref="RenderFrameFactory"/>; null otherwise. A renderer that needs the
    /// view in double precision rebuilds it from the camera's transforms (ADR-0301).
    /// </summary>
    public CameraComponent Camera { get; init; }

    /// <summary>What the debug tools change in the view being drawn (ADR-0508); null while they change nothing.</summary>
    internal RenderDebugState DebugState { get; init; }

    /// <summary>The volume the world is culled with instead of the one of this frame, while the debug tools freeze it.</summary>
    internal Matrix? CullingViewProjection { get; init; }

    internal bool ViewSkyDrawn { get; init; }
    internal bool BackgroundMeshesComposited { get; init; }
    internal bool PreserveSceneDepth { get; init; }

    /// <summary>
    /// True when the composition of the view runs after the tonemapping of the linear HDR pipeline, on a destination in display
    /// colours where the depth of the scene is not bound (ADR-0107, ADR-0391); false when it runs in the target the scene was
    /// drawn into (the legacy pipeline, and a view pipeline that renders everything in one go).
    /// </summary>
    internal bool ComposedAfterTonemap { get; init; }

    public RenderFrame(Matrix view, Matrix projection, Vector3 cameraPosition, Rectangle viewportRect)
        : this(view, projection, cameraPosition, viewportRect, default, null, null)
    {
    }

    public RenderFrame(
        Matrix view,
        Matrix projection,
        Vector3 cameraPosition,
        Rectangle viewportRect,
        in ResolvedEnvironmentSettings environment,
        LightingContext lighting)
        : this(view, projection, cameraPosition, viewportRect, in environment, lighting, null)
    {
    }

    public RenderFrame(
        Matrix view,
        Matrix projection,
        Vector3 cameraPosition,
        Rectangle viewportRect,
        in ResolvedEnvironmentSettings environment,
        LightingContext lighting,
        ShadowSettings shadows)
    {
        View = view;
        Projection = projection;
        PictureProjection = projection;
        ViewProjection = view * projection;
        CameraPosition = cameraPosition;
        UnshakenView = view;
        UnshakenCameraPosition = cameraPosition;
        ViewportRect = viewportRect;
        Environment = environment;
        Lighting = lighting;
        Shadows = shadows;
    }
}
