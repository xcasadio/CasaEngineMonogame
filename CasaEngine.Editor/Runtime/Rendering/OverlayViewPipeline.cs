using System;
using System.Collections.Generic;
using CasaEngine.EditorServices.Rendering;
using CasaEngine.Framework.Application.Components;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Editor-specific view render pipeline.
/// Extends <see cref="DefaultViewPipeline"/> with additional editor overlay passes:
/// grid, gizmos, selection outline, and ui overlays.
///
/// Each overlay step is a virtual method so derived classes can selectively
/// override individual stages.
///
/// Active under the EDITOR compilation symbol only.
/// The pipeline itself is always compiled but the editor-only components
/// (GridComponent, GizmoComponent, AxisComponent) are invoked indirectly via
/// the injected action delegates so this assembly does not depend on them.
/// </summary>
public class OverlayViewPipeline : IViewRenderPipeline
{
    /// <summary>
    /// When true, the opaque pass draws the entities whose <c>IsVisible</c> is false, without changing them. False by
    /// default: only a view that edits its world asks for it.
    /// </summary>
    public bool DrawsHiddenEntities { get; set; }

    // ---- Overlay delegates (injected by the editor host) ----

    /// <summary>
    /// Called after the main world flush to render the editor grid.
    /// Signature: (graphicsDevice, view, frame).
    /// </summary>
    public Action<GraphicsDevice, RenderView, RenderFrame> RenderGridAction { get; set; }

    internal Action<GraphicsDevice, RenderView, RenderFrame> RenderGroundGridAction { get; set; }

    /// <summary>
    /// Called to render the icons that stand for entities (lights, cameras), over the wire overlays and under the gizmo.
    /// </summary>
    public Action<GraphicsDevice, RenderView, RenderFrame> RenderIconsAction { get; set; }

    /// <summary>
    /// Called to render gizmos (translation/rotation/scale handles).
    /// </summary>
    public Action<GraphicsDevice, RenderView, RenderFrame> RenderGizmosAction { get; set; }

    /// <summary>
    /// Called to render the axis orientation indicator (corner XYZ icon).
    /// </summary>
    public Action<GraphicsDevice, RenderView, RenderFrame> RenderAxisAction { get; set; }

    /// <summary>
    /// Called to render the editor-only wire overlays (camera frustum, light arrows, joints...), under the icons and the gizmo.
    /// </summary>
    public Action<GraphicsDevice, RenderView, RenderFrame> RenderVectorOverlayAction { get; set; }

    /// <summary>
    /// Called to render the handles of a component that the pointer drags, over the gizmo.
    /// </summary>
    public Action<GraphicsDevice, RenderView, RenderFrame> RenderHandlesAction { get; set; }

    /// <summary>
    /// Called to render the selection outline around selected entities.
    /// </summary>
    public Action<GraphicsDevice, RenderView, RenderFrame> RenderSelectionOutlineAction { get; set; }

    /// <summary>
    /// Called last to render any 2D editor UI overlay (labels, handles, etc.).
    /// </summary>
    public Action<GraphicsDevice, RenderView, RenderFrame> RenderUIOverlayAction { get; set; }

    /// <inheritdoc/>
    public virtual void RenderView(
        GraphicsDevice                        graphicsDevice,
        RenderView                            view,
        in RenderFrame                        frame,
        IReadOnlyList<IViewFlushableRenderer> renderers)
    {
        // --- Pass 1: World geometry, with the ground grid before mesh transparency ---
        RenderOpaque(graphicsDevice, view, in frame, renderers);

        // --- Pass 2: Additional transparent draws ---
        RenderTransparent(graphicsDevice, view, in frame, renderers);

        // --- Pass 3: 2D grid overlay ---
        RenderGrid(graphicsDevice, view, in frame);

        // --- Pass 4: Wire overlays, under the icons and the gizmo ---
        RenderVectorOverlay(graphicsDevice, view, in frame);

        // --- Pass 5: Entity icons, under the gizmo ---
        RenderIcons(graphicsDevice, view, in frame);

        // --- Pass 6: Gizmos ---
        RenderGizmos(graphicsDevice, view, in frame);

        // --- Pass 7: Axis orientation indicator ---
        RenderAxis(graphicsDevice, view, in frame);

        // --- Pass 8: Component handles ---
        RenderHandles(graphicsDevice, view, in frame);

        // --- Pass 9: Selection outline ---
        RenderSelectionOutline(graphicsDevice, view, in frame);

        // --- Pass 10: 2D UI overlay (labels, debug info) ---
        RenderUIOverlay(graphicsDevice, view, in frame);
    }

    // ---- Overridable stages ----

    /// <summary>
    /// Enqueue world draw commands and flush renderers.
    /// Override to add custom opaque passes.
    /// </summary>
    protected virtual void RenderOpaque(
        GraphicsDevice                        graphicsDevice,
        RenderView                            view,
        in RenderFrame                        frame,
        IReadOnlyList<IViewFlushableRenderer> renderers)
    {
        try
        {
            if (DrawsHiddenEntities)
            {
                view.World.Draw(in frame, true);
            }
            else
            {
                view.World.Draw(in frame);
            }
        }
        catch
        {
            // Meshes left queued would be drawn by the next view, and would pile up from frame to frame.
            EditorViewSubmissionService.DiscardMeshes(renderers);
            throw;
        }

        DefaultViewPipeline.FlushRenderers(graphicsDevice, view, in frame, renderers,
            skipPostTonemapRenderers: false, drawBeforeMeshTransparency: RenderGroundGridAction);
    }

    /// <summary>
    /// Override for additional transparent draws after the standard renderer flush.
    /// Base implementation is a no-op — transparent objects have already been drawn by
    /// <see cref="RenderOpaque"/>.
    /// </summary>
    protected virtual void RenderTransparent(
        GraphicsDevice                        graphicsDevice,
        RenderView                            view,
        in RenderFrame                        frame,
        IReadOnlyList<IViewFlushableRenderer> renderers)
    {
        // No-op in base. Override to add transparency passes.
    }

    /// <summary>Renders the post-world grid overlay. Calls <see cref="RenderGridAction"/> if set.</summary>
    protected virtual void RenderGrid(GraphicsDevice gd, RenderView view, in RenderFrame frame)
        => RenderGridAction?.Invoke(gd, view, frame);

    /// <summary>Renders the entity icons. Calls <see cref="RenderIconsAction"/> if set.</summary>
    protected virtual void RenderIcons(GraphicsDevice gd, RenderView view, in RenderFrame frame)
        => RenderIconsAction?.Invoke(gd, view, frame);

    /// <summary>Renders transform gizmos. Calls <see cref="RenderGizmosAction"/> if set.</summary>
    protected virtual void RenderGizmos(GraphicsDevice gd, RenderView view, in RenderFrame frame)
        => RenderGizmosAction?.Invoke(gd, view, frame);

    /// <summary>Renders the axis orientation indicator. Calls <see cref="RenderAxisAction"/> if set.</summary>
    protected virtual void RenderAxis(GraphicsDevice gd, RenderView view, in RenderFrame frame)
        => RenderAxisAction?.Invoke(gd, view, frame);

    /// <summary>Renders the editor-only wire overlays. Calls <see cref="RenderVectorOverlayAction"/> if set.</summary>
    protected virtual void RenderVectorOverlay(GraphicsDevice gd, RenderView view, in RenderFrame frame)
        => RenderVectorOverlayAction?.Invoke(gd, view, frame);

    /// <summary>Renders the component handles. Calls <see cref="RenderHandlesAction"/> if set.</summary>
    protected virtual void RenderHandles(GraphicsDevice gd, RenderView view, in RenderFrame frame)
        => RenderHandlesAction?.Invoke(gd, view, frame);

    /// <summary>Renders the selection outline. Calls <see cref="RenderSelectionOutlineAction"/> if set.</summary>
    protected virtual void RenderSelectionOutline(GraphicsDevice gd, RenderView view, in RenderFrame frame)
        => RenderSelectionOutlineAction?.Invoke(gd, view, frame);

    /// <summary>Renders 2D editor overlays. Calls <see cref="RenderUIOverlayAction"/> if set,
    /// then composes the per-view UI phase via <see cref="IUICompositionService"/>.</summary>
    protected virtual void RenderUIOverlay(GraphicsDevice gd, RenderView view, in RenderFrame frame)
    {
        RenderUIOverlayAction?.Invoke(gd, view, frame);
        (view.UICompositionService ?? DefaultUICompositionService.Instance)
            .Compose(gd, view, in frame);
    }
}
