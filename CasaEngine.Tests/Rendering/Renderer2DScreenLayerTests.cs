using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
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
    [InlineData(false, true, true, false, true)]
    [InlineData(true, true, true, false, false)]
    [InlineData(false, false, true, false, false)]
    [InlineData(false, true, false, false, false)]
    [InlineData(false, true, true, true, false)]
    public void AQueueThatNoViewDrew_IsReportedOnce_OnlyWhenAViewWasDrawnThisFrame(bool composed, bool queued, bool viewDrawn, bool reported, bool expected)
    {
        Assert.Equal(expected, Renderer2DComponent.ShouldReportUndrawnQueue(composed, queued, viewDrawn, reported));
    }

    [Fact]
    public void PrimitivesQueuedAfterTheComposition_AreDrawnByTheFallback_WithoutWarning()
    {
        var (game, renderer, view) = CreateGameWithView();

        // The pipeline registers the layer on the view and its composition draws the queue (empty here)...
        game.PrepareViewForRendering(view);
        ((IScreenLayer)renderer).Draw(null!, view, in ScreenEffectComponentBelowUICoverageTests.EmptyFrame);
        // ... then a component queues a sprite after the pipeline: the fallback draws it, as expected.
        QueueSprite(renderer);
        renderer.EndFrame();

        Assert.False(renderer.UndrawnQueueReported);
    }

    [Fact]
    public void AQueueThatTheDrawnViewDidNotCompose_IsReported()
    {
        var (game, renderer, view) = CreateGameWithView();

        QueueSprite(renderer);
        game.PrepareViewForRendering(view);
        renderer.EndFrame();

        Assert.True(renderer.UndrawnQueueReported);
    }

    [Fact]
    public void AViewThatIsNotDrawnThisFrame_DoesNotMakeTheFallbackReport()
    {
        // An on-demand view that is not invalidated is skipped by the pipeline: the game does not prepare it this frame.
        var (_, renderer, view) = CreateGameWithView();
        view.UpdateMode = ViewUpdateMode.OnDemand;

        QueueSprite(renderer);
        renderer.EndFrame();

        Assert.False(renderer.UndrawnQueueReported);
    }

    [Fact]
    public void TheGame_RegistersThe2dLayerOnEachViewBeforeItIsDrawn()
    {
        var (game, renderer, view) = CreateGameWithView();
        var second = CreateView();
        renderer.ScreenLayerOrder = 50;

        game.PrepareViewForRendering(view);
        game.PrepareViewForRendering(second);

        Assert.True(view.TryGetScreenLayerOrder(renderer, out var order));
        Assert.Equal(50, order);
        Assert.True(second.TryGetScreenLayerOrder(renderer, out order));
        Assert.Equal(50, order);
    }

    /// <summary>
    /// A game built without its constructor, with the components its before-view hook reaches (ADR-0391): the 2D layer, the
    /// screen effect overlay, and the physics debug and lens flare renderers left uninitialised (their hooks do nothing then).
    /// </summary>
    internal static (CasaEngineGame Game, Renderer2DComponent Renderer, RenderView View) CreateGameWithView()
    {
        var game = ScreenEffectComponentBelowUICoverageTests.CreateHeadlessGame();
        var view = CreateView();
        ScreenEffectComponentBelowUICoverageTests.SetGameManagerWithActiveView(game, view);
        var renderer = new Renderer2DComponent(game);
        SetBackingField(game, nameof(CasaEngineGame.Renderer2DComponent), renderer);
        SetBackingField(game, nameof(CasaEngineGame.ScreenEffectComponent), new ScreenEffectComponent(game));
        SetBackingField(game, nameof(CasaEngineGame.PhysicsDebugViewRendererComponent),
            RuntimeHelpers.GetUninitializedObject(typeof(PhysicsDebugViewRendererComponent)));
        SetBackingField(game, nameof(CasaEngineGame.LensFlareRendererComponent),
            RuntimeHelpers.GetUninitializedObject(typeof(LensFlareRendererComponent)));
        return (game, renderer, view);
    }

    internal static void SetBackingField(CasaEngineGame game, string property, object value)
    {
        var field = typeof(CasaEngineGame).GetField($"<{property}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(field);
        field!.SetValue(game, value);
    }

    private static void QueueSprite(Renderer2DComponent renderer)
        => renderer.DrawSprite(ScreenEffectComponentBelowUICoverageTests.CreateTexture(), new Rectangle(0, 0, 1, 1), Point.Zero,
            Vector2.Zero, 0f, Vector2.One, Color.White, 0f, SpriteEffects.None, Rectangle.Empty);
}
