#nullable enable
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>The entity icons of the editor are drawn under the gizmo, and the editor overlays keep their order.</summary>
public sealed class OverlayIconOrderTests
{
    [Fact]
    public void TheIcons_AreDrawnBeforeTheGizmo()
    {
        var drawn = new List<string>();
        var pipeline = new PipelineWithoutWorld
        {
            RenderGridAction = (_, _, _) => drawn.Add("grid"),
            RenderIconsAction = (_, _, _) => drawn.Add("icons"),
            RenderGizmosAction = (_, _, _) => drawn.Add("gizmo"),
            RenderVectorOverlayAction = (_, _, _) => drawn.Add("wires"),
            RenderUIOverlayAction = (_, _, _) => drawn.Add("ui"),
        };
        var view = new RenderView(new World(), null!, null!) { UICompositionService = new NoComposition() };

        pipeline.RenderView(null!, view, default, Array.Empty<IViewFlushableRenderer>());

        Assert.Equal(["grid", "icons", "gizmo", "wires", "ui"], drawn);
    }

    private sealed class PipelineWithoutWorld : OverlayViewPipeline
    {
        protected override void RenderOpaque(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame,
            IReadOnlyList<IViewFlushableRenderer> renderers)
        {
        }
    }

    private sealed class NoComposition : IUICompositionService
    {
        public void Compose(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
        {
        }
    }
}
