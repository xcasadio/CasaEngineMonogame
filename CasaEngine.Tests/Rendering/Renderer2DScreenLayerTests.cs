using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering.ScreenEffects;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// <see cref="Renderer2DComponent"/> is a screen-space layer of every view, drawn at its order by the composition of the view,
/// no longer a renderer of the view (ADR-0391, docs/tasks/screen-effect-belowui-coverage-tasks.md, T1.2).
/// </summary>
public class Renderer2DScreenLayerTests
{
    private static RenderView CreateView()
        => new(new CasaEngine.Framework.Scene.World.World(), new PerspectiveCameraComponent(), new ScreenEffectComponentBelowUICoverageTests.StubRenderSurface());

    private static Renderer2DComponent CreateRenderer()
        => new(ScreenEffectComponentBelowUICoverageTests.CreateHeadlessGame());

    [Fact]
    public void TheScreen2dLayer_IsAScreenLayer_AndNoLongerARendererOfTheView()
    {
        Assert.True(typeof(IScreenLayer).IsAssignableFrom(typeof(Renderer2DComponent)));
        Assert.False(typeof(IViewFlushableRenderer).IsAssignableFrom(typeof(Renderer2DComponent)));
        Assert.False(typeof(IPostTonemapRenderer).IsAssignableFrom(typeof(Renderer2DComponent)));
    }

    [Fact]
    public void RegisterOn_PutsTheLayerOnEachViewAtItsOrder_AndMovesItWhenTheOrderChanges()
    {
        var renderer = CreateRenderer();
        var first = CreateView();
        var second = CreateView();

        Assert.Equal(ScreenLayerOrder.Screen2D, renderer.ScreenLayerOrder);
        renderer.RegisterOn(first);
        renderer.RegisterOn(second);
        renderer.RegisterOn(first);

        Assert.Single(first.ScreenLayers);
        Assert.True(first.TryGetScreenLayerOrder(renderer, out var order));
        Assert.Equal(ScreenLayerOrder.Screen2D, order);
        Assert.True(second.TryGetScreenLayerOrder(renderer, out order));
        Assert.Equal(ScreenLayerOrder.Screen2D, order);

        renderer.ScreenLayerOrder = 50;
        renderer.RegisterOn(first);

        Assert.Single(first.ScreenLayers);
        Assert.True(first.TryGetScreenLayerOrder(renderer, out order));
        Assert.Equal(50, order);
        Assert.Equal(50, first.LowestScreenLayerOrder);
        Assert.Equal(0, first.SharedScreenLayerOrderReports);
    }

    [Fact]
    public void RegisterOn_AViewThatAlreadyHasTheLayer_DoesNotAllocate()
    {
        var renderer = CreateRenderer();
        var view = CreateView();
        renderer.RegisterOn(view);

        long before = AllocationWindow.Start();
        for (int i = 0; i < 100; i++)
        {
            renderer.RegisterOn(view);
        }

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Theory]
    [InlineData(false, true, 1, false, true)]
    [InlineData(true, true, 1, false, false)]
    [InlineData(false, false, 1, false, false)]
    [InlineData(false, true, 0, false, false)]
    [InlineData(false, true, 1, true, false)]
    public void AQueueThatNoViewDrew_IsReportedOnce_OnlyWhenViewsWereDrawn(bool composed, bool queued, int views, bool reported, bool expected)
    {
        Assert.Equal(expected, Renderer2DComponent.ShouldReportUndrawnQueue(composed, queued, views, reported));
    }
}
