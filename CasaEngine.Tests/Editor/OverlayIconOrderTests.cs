#nullable enable
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>From the back to the front: the wire overlays, the entity icons, the gizmo.</summary>
public sealed class OverlayIconOrderTests
{
    [Fact]
    public void TheWireOverlays_AreDrawnBeforeTheGizmo()
    {
        var drawn = Draw();

        Assert.True(drawn.IndexOf("wires") < drawn.IndexOf("gizmo"), string.Join(", ", drawn));
    }

    [Fact]
    public void TheWireOverlays_AreDrawnBeforeTheIcons()
    {
        var drawn = Draw();

        Assert.True(drawn.IndexOf("wires") < drawn.IndexOf("icons"), string.Join(", ", drawn));
    }

    [Fact]
    public void TheStages_AreDrawnInOrder()
    {
        Assert.Equal(["grid", "wires", "icons", "gizmo", "axis", "handles", "ui"], Draw());
    }

    private static List<string> Draw()
    {
        var drawn = new List<string>();
        var pipeline = new PipelineWithoutWorld
        {
            RenderGridAction = (_, _, _) => drawn.Add("grid"),
            RenderVectorOverlayAction = (_, _, _) => drawn.Add("wires"),
            RenderIconsAction = (_, _, _) => drawn.Add("icons"),
            RenderGizmosAction = (_, _, _) => drawn.Add("gizmo"),
            RenderAxisAction = (_, _, _) => drawn.Add("axis"),
            RenderHandlesAction = (_, _, _) => drawn.Add("handles"),
            RenderUIOverlayAction = (_, _, _) => drawn.Add("ui"),
        };
        var view = new RenderView(new World(), null!, null!) { UICompositionService = new NoComposition() };

        pipeline.RenderView(null!, view, default, Array.Empty<IViewFlushableRenderer>());
        return drawn;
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
