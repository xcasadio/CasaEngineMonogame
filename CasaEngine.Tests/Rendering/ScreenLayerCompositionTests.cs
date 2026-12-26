using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering.ScreenEffects;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The screen-space layers of a view are drawn in their explicit order, the interface at <see cref="RenderView.InterfaceOrder"/>
/// among them, then the post-interface overlays (ADR-0391, docs/tasks/screen-effect-belowui-coverage-tasks.md, T1.1).
/// </summary>
public class ScreenLayerCompositionTests
{
    private sealed class RecordingLayer : IScreenLayer
    {
        private readonly List<string> _calls;
        private readonly string _name;

        public RecordingLayer(List<string> calls, string name)
        {
            _calls = calls;
            _name = name;
        }

        public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame) => _calls.Add(_name);
    }

    private sealed class CountingLayer : IScreenLayer
    {
        public int Draws { get; private set; }

        public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame) => Draws++;
    }

    private static RenderView CreateView(List<string> calls)
        => new(new CasaEngine.Framework.Scene.World.World(), new PerspectiveCameraComponent(), new ScreenEffectComponentBelowUICoverageTests.StubRenderSurface())
        {
            UIView = new ScreenEffectComponentBelowUICoverageTests.RecordingUIView(calls),
        };

    [Fact]
    public void TheNamedOrders_PutTheVeilUnderThe2dLayer_AndBothUnderTheInterface()
    {
        Assert.Equal(100, ScreenLayerOrder.Veil);
        Assert.Equal(200, ScreenLayerOrder.Screen2D);
        Assert.Equal(1000, ScreenLayerOrder.Interface);
        var view = CreateView(new List<string>());
        Assert.Equal(ScreenLayerOrder.Interface, view.InterfaceOrder);
        Assert.Empty(view.ScreenLayers);
        Assert.Equal(ScreenLayerOrder.Interface, view.LowestScreenLayerOrder);
    }

    [Fact]
    public void Compose_DrawsTheLayersBelowTheInterfaceOrder_ThenTheInterface_ThenTheOthers_ThenThePostUIOverlays()
    {
        var calls = new List<string>();
        var view = CreateView(calls);
        view.RegisterPostUIOverlay(new ScreenEffectComponentBelowUICoverageTests.RecordingOverlay(calls, "post"));
        view.RegisterScreenLayer(new RecordingLayer(calls, "1500"), 1500);
        view.RegisterScreenLayer(new RecordingLayer(calls, "200"), 200);
        view.RegisterScreenLayer(new RecordingLayer(calls, "100"), 100);

        DefaultUICompositionService.Instance.Compose(null!, view, in ScreenEffectComponentBelowUICoverageTests.EmptyFrame);

        Assert.Equal(new[] { "100", "200", "ui", "1500", "post" }, calls);
        Assert.Equal(100, view.LowestScreenLayerOrder);
        Assert.Equal(0, view.SharedScreenLayerOrderReports);
    }

    [Fact]
    public void Compose_PlacesTheInterfaceAtItsOrder()
    {
        var calls = new List<string>();
        var view = CreateView(calls);
        view.RegisterScreenLayer(new RecordingLayer(calls, "100"), 100);
        view.RegisterScreenLayer(new RecordingLayer(calls, "200"), 200);
        view.InterfaceOrder = 150;

        DefaultUICompositionService.ComposeScreen(null!, view, in ScreenEffectComponentBelowUICoverageTests.EmptyFrame);

        Assert.Equal(new[] { "100", "ui", "200" }, calls);

        calls.Clear();
        view.InterfaceOrder = 50;
        DefaultUICompositionService.ComposeScreen(null!, view, in ScreenEffectComponentBelowUICoverageTests.EmptyFrame);

        Assert.Equal(new[] { "ui", "100", "200" }, calls);
        Assert.Equal(50, view.LowestScreenLayerOrder);
    }

    [Fact]
    public void ASecondRegistration_IsIgnored_AndAnUnknownLayer_IsUnregisteredWithoutEffect()
    {
        var calls = new List<string>();
        var view = CreateView(calls);
        var layer = new RecordingLayer(calls, "a");
        view.RegisterScreenLayer(layer, 100);
        view.RegisterScreenLayer(layer, 300);
        view.UnregisterScreenLayer(new RecordingLayer(calls, "unknown"));

        Assert.Single(view.ScreenLayers);
        Assert.True(view.TryGetScreenLayerOrder(layer, out var order));
        Assert.Equal(100, order);

        view.UnregisterScreenLayer(layer);

        Assert.Empty(view.ScreenLayers);
        Assert.False(view.TryGetScreenLayerOrder(layer, out _));
    }

    [Fact]
    public void AnOrderAlreadyTaken_IsReportedOncePerOrder_TheInterfaceOrderIncluded()
    {
        var calls = new List<string>();
        var view = CreateView(calls);
        view.RegisterScreenLayer(new RecordingLayer(calls, "a"), 100);
        view.RegisterScreenLayer(new RecordingLayer(calls, "b"), 100);
        view.RegisterScreenLayer(new RecordingLayer(calls, "c"), 100);

        Assert.Equal(1, view.SharedScreenLayerOrderReports);

        view.RegisterScreenLayer(new RecordingLayer(calls, "d"), ScreenLayerOrder.Interface);

        Assert.Equal(2, view.SharedScreenLayerOrderReports);

        view.RegisterScreenLayer(new RecordingLayer(calls, "e"), 300);
        view.InterfaceOrder = 300;

        Assert.Equal(3, view.SharedScreenLayerOrderReports);
    }

    [Fact]
    public void Compose_WithLayersRegistered_DoesNotAllocate()
    {
        var calls = new List<string>();
        var view = CreateView(calls);
        var below = new CountingLayer();
        var above = new CountingLayer();
        view.RegisterScreenLayer(below, 100);
        view.RegisterScreenLayer(above, 1500);
        view.UIView = null;
        var frame = ScreenEffectComponentBelowUICoverageTests.EmptyFrame;
        DefaultUICompositionService.Instance.Compose(null!, view, in frame);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            DefaultUICompositionService.Instance.Compose(null!, view, in frame);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.Equal(101, below.Draws);
        Assert.Equal(101, above.Draws);
    }
}
