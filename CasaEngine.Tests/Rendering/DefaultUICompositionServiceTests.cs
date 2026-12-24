using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// Covers <see cref="DefaultUICompositionService.Compose"/>'s post-UI overlay hook (D2,
/// docs/tasks/archive/screen-effect-above-ui-tasks.md, T1.1): overlays registered on a
/// <see cref="RenderView"/> are drawn immediately after <c>view.UIView.Draw()</c>, in every pipeline
/// that goes through this service, and never left registered once removed.
/// </summary>
public class DefaultUICompositionServiceTests
{
    [Fact]
    public void Compose_WithUIViewAndOverlay_DrawsUIViewThenOverlay()
    {
        var recordedCalls = new List<string>();
        var view = CreateView(new RecordingUIViewRuntime(recordedCalls));
        var overlay = new RecordingPostUIOverlay(recordedCalls);
        view.RegisterPostUIOverlay(overlay);

        DefaultUICompositionService.Instance.Compose(null, view, in EmptyFrame);

        Assert.Equal(new[] { "UIView.Draw", "Overlay.Draw" }, recordedCalls);
    }

    [Fact]
    public void Compose_WithUIViewAndNoOverlay_DrawsOnlyUIView()
    {
        var recordedCalls = new List<string>();
        var view = CreateView(new RecordingUIViewRuntime(recordedCalls));

        DefaultUICompositionService.Instance.Compose(null, view, in EmptyFrame);

        Assert.Equal(new[] { "UIView.Draw" }, recordedCalls);
    }

    [Fact]
    public void Compose_WithNoUIViewAndAnOverlay_DrawsOnlyTheOverlay()
    {
        var recordedCalls = new List<string>();
        var view = CreateView(uiView: null);
        var overlay = new RecordingPostUIOverlay(recordedCalls);
        view.RegisterPostUIOverlay(overlay);

        DefaultUICompositionService.Instance.Compose(null, view, in EmptyFrame);

        Assert.Equal(new[] { "Overlay.Draw" }, recordedCalls);
    }

    [Fact]
    public void Compose_AfterOverlayIsUnregistered_NoLongerCallsIt()
    {
        var recordedCalls = new List<string>();
        var view = CreateView(new RecordingUIViewRuntime(recordedCalls));
        var overlay = new RecordingPostUIOverlay(recordedCalls);
        view.RegisterPostUIOverlay(overlay);
        view.UnregisterPostUIOverlay(overlay);

        DefaultUICompositionService.Instance.Compose(null, view, in EmptyFrame);

        Assert.Equal(new[] { "UIView.Draw" }, recordedCalls);
    }

    /// <summary>What the interface places on the world needs the camera of its view (ADR-0435).</summary>
    [Fact]
    public void Compose_GivesTheInterface_TheFrameOfTheView_BetweenTheLayersBelowAndAbove()
    {
        var recordedCalls = new List<string>();
        var runtime = new FrameRecordingUIViewRuntime(recordedCalls);
        var view = CreateView(runtime);
        view.RegisterScreenLayer(new RecordingScreenLayer(recordedCalls, "Below"), view.InterfaceOrder - 1);
        view.RegisterScreenLayer(new RecordingScreenLayer(recordedCalls, "Above"), view.InterfaceOrder + 1);
        view.RegisterPostUIOverlay(new RecordingPostUIOverlay(recordedCalls));
        var frame = new RenderFrame(Matrix.CreateTranslation(1f, 2f, 3f), Matrix.CreateScale(2f), new Vector3(4f, 5f, 6f), new Rectangle(7, 8, 9, 10));

        DefaultUICompositionService.Instance.Compose(null, view, in frame);

        Assert.Equal(new[] { "Below", "UIView.Draw(frame)", "Above", "Overlay.Draw" }, recordedCalls);
        Assert.Equal(frame.ViewProjection, runtime.Drawn.ViewProjection);
        Assert.Equal(frame.CameraPosition, runtime.Drawn.CameraPosition);
    }

    private static readonly RenderFrame EmptyFrame =
        new(Matrix.Identity, Matrix.Identity, Vector3.Zero, new Rectangle(0, 0, 1, 1));

    private static RenderView CreateView(IUIViewRuntime uiView)
    {
        return new RenderView(new CasaEngine.Framework.Scene.World.World(), new PerspectiveCameraComponent(), new StubRenderSurface())
        {
            UIView = uiView,
        };
    }

    private sealed class StubRenderSurface : IRenderSurface
    {
        public bool IsBackBuffer => false;

        public Rectangle ViewportRect => new(0, 0, 1, 1);

        public RenderTarget2D RenderTarget => null;

        public void Apply(GraphicsDevice graphicsDevice)
        {
        }

        public void Restore(GraphicsDevice graphicsDevice)
        {
        }
    }

    private sealed class RecordingScreenLayer(List<string> recordedCalls, string name) : IScreenLayer
    {
        public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame) => recordedCalls.Add(name);
    }

    private sealed class FrameRecordingUIViewRuntime(List<string> recordedCalls) : RecordingUIViewRuntime(recordedCalls), IUIViewRuntime
    {
        public RenderFrame Drawn { get; private set; }

        public void Draw(in RenderFrame frame)
        {
            recordedCalls.Add("UIView.Draw(frame)");
            Drawn = frame;
        }
    }

    /// <summary>Has no <c>Draw(in RenderFrame)</c>: the default one of the interface calls <see cref="Draw"/>.</summary>
    private class RecordingUIViewRuntime : IUIViewRuntime
    {
        private readonly List<string> _recordedCalls;

        public RecordingUIViewRuntime(List<string> recordedCalls)
        {
            _recordedCalls = recordedCalls;
        }

        public bool IsPointerOverUI => false;

        public bool IsPointerCaptured => false;

        public bool IsKeyboardCaptured => false;

        public UIViewInputState InputState => default;

        public bool HasModalInput => false;

        public UIViewMetrics Metrics { get; private set; } = new(new Point(1, 1), new Point(1, 1), 1.0f, Rectangle.Empty);

        public void Update(GameTime gameTime)
        {
        }

        public void Draw()
        {
            _recordedCalls.Add("UIView.Draw");
        }

        public void UpdateMetrics(UIViewMetrics metrics)
        {
            Metrics = metrics;
        }

        public void PushScreen(IUIScreen screen)
        {
        }

        public IUIScreen PopScreen() => null;

        public void RemoveScreen(IUIScreen screen)
        {
        }

        public void Dispose()
        {
        }
    }

    private sealed class RecordingPostUIOverlay : IPostUIOverlay
    {
        private readonly List<string> _recordedCalls;

        public RecordingPostUIOverlay(List<string> recordedCalls)
        {
            _recordedCalls = recordedCalls;
        }

        public void Draw(GraphicsDevice graphicsDevice, RenderView view, in RenderFrame frame)
        {
            _recordedCalls.Add("Overlay.Draw");
        }
    }
}
