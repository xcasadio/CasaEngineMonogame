using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.UI.Backend.MonoGame;
using MGUI.Shared.Input;
using MGUI.Shared.Rendering;
using MGUI.Shared.Rendering.Clipping;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;
using Xunit;

namespace CasaEngine.Tests.UI.Backend;

/// <summary>A rounded clip needs a stencil buffer: the targets the engine makes to draw a UI into have one, so that the clip cuts the corners.</summary>
[Collection(GpuDeviceCollection.Name)]
public class UiRoundedClipTargetGpuTests
{
    private const int Size = 100;

    private sealed class Host : IRenderHost, IRawInputSource
    {
        public GraphicsDevice GraphicsDevice => GpuDeviceHost.Instance.GraphicsDevice;
        public Rectangle GetBounds() => new(0, 0, Size, Size);
        public object GetService(Type serviceType) => GpuDeviceHost.Instance.Game.Services.GetService(serviceType);
        public MouseState GetMouseState() => default;
        public KeyboardState GetKeyboardState() => default;
        public event EventHandler<TimeSpan> PreviewUpdate { add { } remove { } }
        public event EventHandler<EventArgs> EndUpdate { add { } remove { } }
    }

    private sealed class ClippedFill : IUIViewRuntime
    {
        private readonly CasaDesktopRuntime _runtime = CasaMonoGameBackendBootstrap.Create(new Host()).Runtime;

        public bool IsPointerOverUI => false;
        public bool IsPointerCaptured => false;
        public bool IsKeyboardCaptured => false;
        public bool HasModalInput => false;
        public UIViewInputState InputState => default;
        public UIViewMetrics Metrics => default;
        public void Update(GameTime gameTime) { }
        public void UpdateMetrics(UIViewMetrics metrics) { }
        public void PushScreen(IUIScreen screen) { }
        public IUIScreen PopScreen() => null;
        public void RemoveScreen(IUIScreen screen) { }
        public void Dispose() { }

        public void Draw()
        {
            using IUIDrawTransaction dt = _runtime.BeginDrawTransaction(DrawSettings.Default, true);
            ClipGeometry geometry = new(
                new Vector2[] { new(30, 10), new(70, 10), new(90, 30), new(90, 70), new(70, 90), new(30, 90), new(10, 70), new(10, 30) },
                new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 6, 0, 6, 7 });
            using (dt.PushClipTemporary(ClipDefinition.RoundedRectangle(new Rectangle(10, 10, 80, 80), new ClipCornerRadius(20), geometry)))
            {
                dt.FillRectangle(Vector2.Zero, new RectangleF(0, 0, Size, Size), Color.Red);
            }
        }
    }

    [GpuFact]
    public void ARoundedClip_OnADefaultRenderTargetSurface_CutsTheCorners()
    {
        Color[] pixels = GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using RenderTargetSurface surface = new(device, Size, Size);
            using ClippedFill ui = new();
            Color[] result = new Color[Size * Size];
            try
            {
                surface.Apply(device);
                device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Color.Black, 1.0f, 0);
                ui.Draw();
            }
            finally
            {
                surface.Restore(device);
            }

            surface.RenderTarget.GetData(result);
            return result;
        });

        AssertRounded(pixels);
    }

    [GpuFact]
    public void ARoundedClip_InAWorldUiComponent_CutsTheCorners()
    {
        Color[] pixels = GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            using WorldUIComponent component = new(device, Size, Size);
            using ClippedFill ui = new();
            component.UIView = ui;
            component.ClearColor = Color.Black;
            component.DrawToTexture();

            Color[] result = new Color[Size * Size];
            component.RenderTarget.GetData(result);
            return result;
        });

        AssertRounded(pixels);
    }

    private static void AssertRounded(Color[] pixels)
    {
        Assert.Equal(Color.Red, pixels[50 * Size + 50]);
        //  Inside the bounds of the clip, outside its rounded corner, then outside the bounds.
        Assert.Equal(Color.Black, pixels[12 * Size + 12]);
        Assert.Equal(Color.Black, pixels[2 * Size + 2]);
    }
}
