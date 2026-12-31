using CasaEngine.Framework.DebugTools;
using System.Diagnostics;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering.Draw;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// The standard view render pipeline used by game and runtime views.
///
/// Render order:
/// <list type="number">
///   <item>Enqueue world draw commands (<c>World.Draw</c>).</item>
///   <item>Flush renderers in order. The transparent static and skinned meshes are sorted together and drawn at the slot of the
///   sprites, after the opaque ones (ADR-0570), in one order with the translucent ones (ADR-0571) and with the particle effects
///   (ADR-0590). The effects that come last in that order are drawn at the slot of the particles.</item>
///   <item>Compose the per-view UI phase through an <see cref="IUICompositionService"/>: the UI
///   itself, then any post-UI overlays registered on the view (<see cref="IPostUIOverlay"/>).</item>
/// </list>
///
/// Surface clearing and render target management are handled by
/// <see cref="RenderPipeline"/> before and after this pipeline is invoked.
/// </summary>
public sealed class DefaultViewPipeline : IViewRenderPipeline, IScenePhaseViewPipeline
{
    /// <summary>Singleton instance for shared usage.</summary>
    public static readonly DefaultViewPipeline Instance = new();

    /// <inheritdoc/>
    public void RenderView(
        GraphicsDevice                        graphicsDevice,
        RenderView                            view,
        in RenderFrame                        frame,
        IReadOnlyList<IViewFlushableRenderer> renderers)
    {
        RenderSceneCore(graphicsDevice, view, in frame, renderers, skipPostTonemapRenderers: false);

        // 3. Compose the UI phase on top of the 3D scene while the view's
        //    render target and viewport are still active.
        long uiComposeStartTimestamp = Stopwatch.GetTimestamp();

        FrameProfiler.Begin("ui");
        (view.UICompositionService ?? DefaultUICompositionService.Instance)
            .Compose(graphicsDevice, view, in frame);
        FrameProfiler.End();

        view.RenderStats.UiComposeCpuMilliseconds += GetElapsedMilliseconds(uiComposeStartTimestamp);
    }

    /// <summary>
    /// Steps 1 and 2 of <see cref="RenderView"/>: the world draw and the renderer flushes, without the UI phase
    /// (<see cref="IScenePhaseViewPipeline"/>). In a view that really draws through the HDR target the renderers that are
    /// <see cref="IPostTonemapRenderer"/> are not flushed here: <see cref="RenderPipeline"/> flushes them after the tonemapping
    /// (ADR-0107). Without that colour pipeline every renderer is flushed, in the order of the legacy pipeline.
    /// </summary>
    public void RenderScene(
        GraphicsDevice                        graphicsDevice,
        RenderView                            view,
        in RenderFrame                        frame,
        IReadOnlyList<IViewFlushableRenderer> renderers)
    {
        RenderSceneCore(graphicsDevice, view, in frame, renderers, skipPostTonemapRenderers: frame.Environment.LinearColorActive);
    }

    private static void RenderSceneCore(
        GraphicsDevice                        graphicsDevice,
        RenderView                            view,
        in RenderFrame                        frame,
        IReadOnlyList<IViewFlushableRenderer> renderers,
        bool                                  skipPostTonemapRenderers)
    {
        long worldDrawStartTimestamp = Stopwatch.GetTimestamp();

        // 1. Enqueue world geometry into renderer queues.
        FrameProfiler.Begin("world");
        try
        {
            view.World.Draw(in frame);
        }
        catch
        {
            ClearMeshSubmissions(renderers);
            throw;
        }

        view.World.RuntimeSystems.CameraOccluders.AddLastViewStats(view.RenderStats);

        view.RenderStats.WorldDrawCpuMilliseconds += GetElapsedMilliseconds(worldDrawStartTimestamp);
        FrameProfiler.End();

        // 2. Flush each renderer for this view's camera frame.
        long rendererFlushStartTimestamp = Stopwatch.GetTimestamp();

        FrameProfiler.Begin("scene");
        FlushRenderers(graphicsDevice, view, in frame, renderers, skipPostTonemapRenderers);
        FrameProfiler.End();

        view.RenderStats.RendererFlushCpuMilliseconds += GetElapsedMilliseconds(rendererFlushStartTimestamp);
    }

    /// <summary>
    /// Flushes a view's renderers in their supplied order, with a shared transparent pass for its static and skinned meshes. That
    /// pass is drawn at the slot of the first sprite renderer after the last mesh renderer, after its opaque entries (ADR-0570)
    /// and in one order with its translucent ones (ADR-0571) and with the effects of the first particle renderer that follows it
    /// (ADR-0590), or right after the last mesh renderer when no sprite renderer follows it.
    /// The caller must enqueue the world's draw commands first.
    /// </summary>
    public static void FlushRenderers(
        GraphicsDevice graphicsDevice,
        RenderView view,
        in RenderFrame frame,
        IReadOnlyList<IViewFlushableRenderer> renderers,
        bool skipPostTonemapRenderers = false)
        => FlushRenderers(graphicsDevice, view, in frame, renderers, skipPostTonemapRenderers, null);

    /// <summary>
    /// Flushes the renderers as usual, with an additional draw after the last mesh renderer's opaque draws
    /// and before the shared mesh transparency queue. If there are no mesh renderers, the draw runs at the end.
    /// </summary>
    public static void FlushRenderers(
        GraphicsDevice graphicsDevice,
        RenderView view,
        in RenderFrame frame,
        IReadOnlyList<IViewFlushableRenderer> renderers,
        bool skipPostTonemapRenderers,
        Action<GraphicsDevice, RenderView, RenderFrame> drawBeforeMeshTransparency)
    {
        var transparentQueue = view.TransparentQueue;
        transparentQueue.Clear();
        try
        {
            int lastMeshRenderer = -1;
            int lastStaticRenderer = -1;
            int transparencySprites = -1;
            BackgroundMeshPass backgroundPass = null;
            bool pictureDrawn = frame.ViewSkyDrawn;
            for (int i = 0; i < renderers.Count; i++)
            {
                var renderer = renderers[i];
                if ((!skipPostTonemapRenderers || renderer is not IPostTonemapRenderer)
                    && (renderer is StaticMeshRendererComponent || renderer is SkinnedMeshRendererComponent))
                {
                    lastMeshRenderer = i;
                    transparencySprites = -1;
                    if (renderer is StaticMeshRendererComponent)
                    {
                        lastStaticRenderer = i;
                    }

                    backgroundPass ??= renderer switch
                    {
                        StaticMeshRendererComponent { HasBackgroundMeshes: true } mesh => mesh.BackgroundPass,
                        SkinnedMeshRendererComponent { HasBackgroundMeshes: true } mesh => mesh.BackgroundPass,
                        _ => null,
                    };
                }
                else if (transparencySprites < 0 && lastMeshRenderer >= 0 && renderer is SpriteRendererComponent)
                {
                    transparencySprites = i;
                }
            }

            var sceneFrame = frame;
            bool picturesFlushedEarly = false;
            if (backgroundPass is not null)
            {
                backgroundPass.ValidateSurface(graphicsDevice, view.ClearDepthBuffer && !frame.PreserveSceneDepth);
            }

            for (int i = 0; i < renderers.Count; i++)
            {
                var renderer = renderers[i];
                if (skipPostTonemapRenderers && renderer is IPostTonemapRenderer)
                {
                    // The depth of the scene is bound only here: a renderer that measures it does so at its slot (ADR-0262).
                    if (renderer is ISceneDepthQueryRenderer depthQueryRenderer)
                    {
                        depthQueryRenderer.QuerySceneDepth(view, in frame);
                    }

                    continue;
                }

                if (backgroundPass is not null && renderer is (StaticMeshRendererComponent or SkinnedMeshRendererComponent))
                {
                    try
                    {
                        DrawBackgroundMeshes(graphicsDevice, view, in frame, renderers, backgroundPass, i, lastMeshRenderer,
                            lastStaticRenderer, pictureDrawn, skipPostTonemapRenderers);
                        picturesFlushedEarly = true;
                        sceneFrame = frame with { BackgroundMeshesComposited = true };
                    }
                    finally
                    {
                        backgroundPass.Clear();
                        backgroundPass = null;
                    }
                }

                if (renderer is StaticMeshRendererComponent staticRenderer)
                {
                    staticRenderer.ViewTransparentQueue = transparentQueue;
                    try
                    {
                        renderer.Flush(in sceneFrame, view.RenderStats);
                    }
                    finally
                    {
                        staticRenderer.ViewTransparentQueue = null;
                    }
                }
                else if (renderer is SkinnedMeshRendererComponent skinnedRenderer)
                {
                    skinnedRenderer.ViewTransparentQueue = transparentQueue;
                    transparentQueue.RetainSkinnedShadowCasters = i < lastStaticRenderer;
                    try
                    {
                        renderer.Flush(in frame, view.RenderStats);
                    }
                    finally
                    {
                        skinnedRenderer.ViewTransparentQueue = null;
                        transparentQueue.RetainSkinnedShadowCasters = false;
                    }
                }
                else if (renderer is ViewBackgroundRendererComponent picture)
                {
                    if (!picturesFlushedEarly)
                    {
                        renderer.Flush(in frame, view.RenderStats);
                        pictureDrawn |= picture.DrewBackground;
                    }
                }
                else if (i == transparencySprites)
                {
                    DrawTransparentMeshesAmongSprites(graphicsDevice, view, in frame, (SpriteRendererComponent)renderer,
                        FindParticles(renderers, i + 1));
                }
                else
                {
                    renderer.Flush(in frame, view.RenderStats);
                }

                if (i == lastMeshRenderer)
                {
                    drawBeforeMeshTransparency?.Invoke(graphicsDevice, view, frame);
                    if (transparencySprites < 0)
                    {
                        transparentQueue.Draw(graphicsDevice, in frame, view.RenderStats);
                    }
                }
            }

            if (lastMeshRenderer < 0)
            {
                drawBeforeMeshTransparency?.Invoke(graphicsDevice, view, frame);
            }
        }
        catch
        {
            ClearMeshSubmissions(renderers);
            throw;
        }
        finally
        {
            transparentQueue.Clear();
        }
    }

    // ADR-0570: a transparent mesh writes no depth, so the opaque sprites behind it are drawn before it. ADR-0571: the translucent
    // sprites that follow them are drawn in one order with the meshes. ADR-0590: so are the particle effects.
    private static void DrawTransparentMeshesAmongSprites(
        GraphicsDevice device, RenderView view, in RenderFrame frame, SpriteRendererComponent sprites, ParticleRendererComponent particles)
    {
        var transparentQueue = view.TransparentQueue;

        if (transparentQueue.Count == 0 && particles is not { HasSubmissions: true })
        {
            sprites.Flush(in frame, view.RenderStats);
            return;
        }

        int start = sprites.FlushOpaque(in frame);
        int end = sprites.GetSharedRunEnd(start);
        transparentQueue.Draw(device, in frame, view.RenderStats, sprites, start, end, particles);
        sprites.FlushFrom(in frame, end);
    }

    private static ParticleRendererComponent FindParticles(IReadOnlyList<IViewFlushableRenderer> renderers, int start)
    {
        for (int i = start; i < renderers.Count; i++)
        {
            if (renderers[i] is ParticleRendererComponent particles)
            {
                return particles;
            }
        }

        return null;
    }

    private static void DrawBackgroundMeshes(
        GraphicsDevice device, RenderView view, in RenderFrame frame, IReadOnlyList<IViewFlushableRenderer> renderers,
        BackgroundMeshPass pass, int firstMesh, int lastMesh, int lastStatic, bool pictureDrawn, bool skipPostTonemapRenderers)
    {
        for (int i = firstMesh; i <= lastMesh; i++)
        {
            var renderer = renderers[i];
            if (skipPostTonemapRenderers && renderer is IPostTonemapRenderer)
            {
                continue;
            }

            switch (renderer)
            {
                case StaticMeshRendererComponent { HasBackgroundMeshes: true } mesh:
                    mesh.CollectBackground(pass, in frame);
                    break;
                case SkinnedMeshRendererComponent { HasBackgroundMeshes: true } mesh:
                    mesh.CollectBackground(pass, in frame);
                    break;
            }
        }

        for (int i = firstMesh + 1; i < renderers.Count; i++)
        {
            if (renderers[i] is ViewBackgroundRendererComponent picture)
            {
                picture.Flush(in frame, view.RenderStats);
                pictureDrawn |= picture.DrewBackground;
            }
        }

        if (!pictureDrawn && lastStatic >= 0)
        {
            ((StaticMeshRendererComponent)renderers[lastStatic]).DrawBackgroundSky(in frame, view.RenderStats);
        }
        pass.Draw(device, in frame, view.RenderStats);
    }

    internal static void ClearMeshSubmissions(IReadOnlyList<IViewFlushableRenderer> renderers)
    {
        for (int i = 0; i < renderers.Count; i++)
        {
            switch (renderers[i])
            {
                case StaticMeshRendererComponent mesh:
                    mesh.ClearSubmissions();
                    break;
                case SkinnedMeshRendererComponent mesh:
                    mesh.ClearSubmissions();
                    break;
                case ViewBackgroundRendererComponent picture:
                    picture.ClearSubmission();
                    break;
                case ParticleRendererComponent particles:
                    particles.ClearSubmissions();
                    break;
            }
        }
    }

    private static double GetElapsedMilliseconds(long startTimestamp)
    {
        return (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;
    }
}

