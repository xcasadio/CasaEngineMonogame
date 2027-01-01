using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.ScreenEffects;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;
using Coverage = CasaEngine.Tests.Rendering.ScreenEffects.ScreenEffectComponentBelowUICoverageTests;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Rendering.ScreenEffects;

/// <summary>
/// The independent screen veils drawn on a real device by the composition of their views (ADR-0434 D6): the three blends, the
/// orders, the main overlay and the interface around them, and the views they cover.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class ScreenVeilGpuTests
{
    private const int Width = 32;
    private const int Height = 16;
    private static readonly Color Background = new(100, 150, 200, 255);
    private static readonly Color Interface = new(20, 40, 60, 255);
    private static readonly Vector3 Red = Vector3.UnitX;
    private static readonly Vector3 Blue = Vector3.UnitZ;

    [GpuTheory]
    [InlineData(SpriteBlendMode.AlphaBlend, true, 178, 139, 113)]
    [InlineData(SpriteBlendMode.AlphaBlend, false, 178, 139, 113)]
    [InlineData(SpriteBlendMode.Additive, true, 228, 214, 213)]
    [InlineData(SpriteBlendMode.Additive, false, 228, 214, 213)]
    [InlineData(SpriteBlendMode.Subtractive, true, 0, 86, 187)]
    [InlineData(SpriteBlendMode.Subtractive, false, 0, 86, 187)]
    public void AVeil_IsWeighedByItsOpacity_InTheThreeBlends_UnderAnyCamera(SpriteBlendMode blend, bool camera2d, int r, int g, int b)
        => Draw(scene =>
        {
            var view = scene.AddView(scene.World, camera2d);
            Add(scene, new Vector3(1f, 0.5f, 0.1f), blend, 0.5f);
            Near(new Color(r, g, b), scene.Compose(view));
        });

    [GpuFact]
    public void AVeilWithoutOpacity_LeavesThePictureAsItWas()
        => Draw(scene =>
        {
            var view = scene.AddView(scene.World);
            Add(scene, Red, SpriteBlendMode.AlphaBlend, 0f);
            Assert.Equal(Background, scene.Compose(view));
        });

    [GpuFact]
    public void VeilsOfOneOrder_DrawInTheOrderTheyWereAdded_AndAHigherOrderDrawsLater()
        => Draw(scene =>
        {
            var view = scene.AddView(scene.World);
            var first = Add(scene, Red, SpriteBlendMode.AlphaBlend, 1f);
            var second = Add(scene, Blue, SpriteBlendMode.AlphaBlend, 1f);
            Near(Color.Blue, scene.Compose(view));

            first.SortOrder = 150;
            Near(Color.Red, scene.Compose(view));
            second.SortOrder = 151;
            Near(Color.Blue, scene.Compose(view));
        });

    [GpuFact]
    public void AFlashOverAHeldVeil_AddsToIt_ThenLeavesItUnchanged()
        => Draw(scene =>
        {
            var view = scene.AddView(scene.World);
            Add(scene, Vector3.Zero, SpriteBlendMode.AlphaBlend, 0.5f);
            var held = scene.Compose(view);
            Near(new Color(50, 75, 100), held);

            var flash = Add(scene, new Vector3(0.2f), SpriteBlendMode.Additive, 1f);
            Near(new Color(101, 126, 151), scene.Compose(view));
            flash.Opacity = 0f;
            Assert.Equal(held, scene.Compose(view));
        });

    [GpuTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AVeilOfTheOrderOfTheMainOverlay_DrawsAfterIt_WhicheverCameFirst(bool above)
        => Draw(scene =>
        {
            var view = scene.AddView(scene.World);
            var veil = Add(scene, Blue, SpriteBlendMode.AlphaBlend, 1f);
            var layer = above ? ScreenEffectLayer.AboveUI : ScreenEffectLayer.BelowUI;
            veil.Layer = layer;
            Near(Color.Blue, scene.Compose(view));

            scene.Service.Layer = layer;
            scene.Service.SetOverlay(255, 0, 0, SpriteBlendMode.AlphaBlend);
            Near(Color.Blue, scene.Compose(view));

            veil.Opacity = 0f;
            Near(Color.Red, scene.Compose(view));
            veil.Opacity = 1f;
            scene.Service.Clear();
            Near(Color.Blue, scene.Compose(view));
        });

    [GpuFact]
    public void AVeilUnderTheInterface_IsCoveredByIt_AndAVeilAboveIt_CoversIt()
        => Draw(scene =>
        {
            var view = scene.AddView(scene.World);
            view.UIView = FillingInterface.Create(scene.Device, Interface);
            var veil = Add(scene, Red, SpriteBlendMode.AlphaBlend, 1f);
            Assert.Equal(Interface, scene.Compose(view));

            veil.Layer = ScreenEffectLayer.AboveUI;
            Near(Color.Red, scene.Compose(view));
        });

    [GpuFact]
    public void AVeil_CoversTheViewsOfItsWorld_AndNoOther()
        => Draw(scene =>
        {
            var first = scene.AddView(scene.World);
            var second = scene.AddView(scene.World, camera2d: true);
            var other = scene.AddView(scene.Harness.NewWorld("Other"));
            Add(scene, Red, SpriteBlendMode.AlphaBlend, 1f);

            Near(Color.Red, scene.Compose(first));
            Near(Color.Red, scene.Compose(second));
            Assert.Equal(Background, scene.Compose(other));
        });

    [GpuFact]
    public void AVeil_CoversTheRectangleOfASplitView_AndNothingBesideIt()
        => Draw(scene =>
        {
            var view = scene.AddView(scene.World);
            Add(scene, Red, SpriteBlendMode.AlphaBlend, 1f);
            var right = new Rectangle(Width / 2, 0, Width / 2, Height);
            Near(Color.Red, scene.Compose(view, right, Width / 2));
            Near(Color.Red, scene.Compose(view, right, Width - 1));
            Assert.Equal(Background, scene.Compose(view, right, (Width / 2) - 1));
        });

    [GpuFact]
    public void DrawingVeils_DoesNotAllocate()
        => Draw(scene =>
        {
            var view = scene.AddView(scene.World);
            Add(scene, Red, SpriteBlendMode.AlphaBlend, 0.5f);
            Add(scene, Blue, SpriteBlendMode.Additive, 0.5f);
            scene.Compose(view);
            var layer = Assert.Single(view.ScreenLayers);
            var frame = Scene.Frame(new Rectangle(0, 0, Width, Height));
            using var target = new RenderTarget2D(scene.Device, Width, Height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            scene.Device.SetRenderTarget(target);
            for (int i = 0; i < 4; i++)
            {
                layer.Draw(scene.Device, view, in frame);
            }

            long before = AllocationWindow.Start();
            for (int i = 0; i < 50; i++)
            {
                layer.Draw(scene.Device, view, in frame);
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            scene.Device.SetRenderTarget(null);
            Assert.Equal(0, allocated);
        });

    private static ScreenVeil Add(Scene scene, Vector3 color, SpriteBlendMode blend, float opacity)
    {
        var veil = scene.Service.AddVeil(scene.World);
        veil.Color = color;
        veil.Blend = blend;
        veil.Opacity = opacity;
        return veil;
    }

    private static void Near(Color expected, Color actual)
    {
        Assert.True(
            Math.Abs(expected.R - actual.R) <= 1 && Math.Abs(expected.G - actual.G) <= 1 && Math.Abs(expected.B - actual.B) <= 1,
            $"Expected {expected}, got {actual}.");
    }

    private static void Draw(Action<Scene> test)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            using var scene = new Scene();
            test(scene);
        });

    /// <summary>A screen effect component whose views are composed on the real device, over a plain background.</summary>
    private sealed class Scene : IDisposable
    {
        private readonly Texture2D _pixel;
        private readonly ScreenEffectComponent _component;

        public Scene()
        {
            Device = GpuDeviceHost.Instance.GraphicsDevice;
            Harness = new WorldVideoHarness(null, Device);
            Harness.PrepareRendering(GpuDeviceHost.Instance.Game);
            Coverage.SetSpriteRendererComponent(Harness.Game, Harness.Renderer);
            _pixel = new Texture2D(Device, 1, 1, false, SurfaceFormat.Color);
            _pixel.SetData([Color.White]);
            _component = new ScreenEffectComponent(Harness.Game);
            Coverage.SetPixelTexture(_component, _pixel);
        }

        public GraphicsDevice Device { get; }

        public WorldVideoHarness Harness { get; }

        public World World => Harness.World;

        public ScreenEffectService Service => _component.Service;

        public static RenderFrame Frame(Rectangle viewport)
        {
            var eye = new Vector3(0f, 2f, 7f);
            return new RenderFrame(Matrix.CreateLookAt(eye, Vector3.Zero, Vector3.Up),
                Matrix.CreatePerspectiveFieldOfView(MathHelper.PiOver4, 1f, 0.1f, 100f), eye, viewport)
            {
                Environment = new ResolvedEnvironmentSettings() with { LinearColorActive = true },
                ComposedAfterTonemap = true,
            };
        }

        public RenderView AddView(World world, bool camera2d = false)
        {
            CameraComponent camera = camera2d ? new Camera2dComponent() : new PerspectiveCameraComponent();
            camera.OnScreenResized(Width, Height);
            var view = new RenderView(world, camera, new Coverage.StubRenderSurface());
            Harness.Game.GameManager.ViewManager.Add(view);
            return view;
        }

        /// <summary>Updates the component, composes <paramref name="view"/> over the background and gives one pixel of the target.</summary>
        public Color Compose(RenderView view, Rectangle? viewport = null, int x = Width / 2)
        {
            _component.Update(new GameTime());
            _component.Draw(new GameTime());
            var rectangle = viewport ?? new Rectangle(0, 0, Width, Height);
            var frame = Frame(rectangle);
            using var target = new RenderTarget2D(Device, Width, Height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            var previousTargets = Device.GetRenderTargets();
            Device.SetRenderTarget(target);
            Device.Viewport = new Viewport(rectangle);
            Device.ScissorRectangle = new Rectangle(0, 0, Width, Height);
            Device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Background, 1f, 0);
            DefaultUICompositionService.ComposeScreen(Device, view, in frame);
            Device.SetRenderTargets(previousTargets);
            var pixels = new Color[Width * Height];
            target.GetData(pixels);
            return pixels[(Height / 2 * Width) + x];
        }

        public void Dispose()
        {
            _component.Dispose();
            _pixel.Dispose();
        }
    }

    /// <summary>An interface that fills the target with one colour.</summary>
    public class FillingInterface : DispatchProxy
    {
        private GraphicsDevice _device;
        private Color _color;

        public static IUIViewRuntime Create(GraphicsDevice device, Color color)
        {
            var view = Create<IUIViewRuntime, FillingInterface>();
            var proxy = (FillingInterface)(object)view;
            proxy._device = device;
            proxy._color = color;
            return view;
        }

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            if (targetMethod!.Name == nameof(IUIViewRuntime.Draw))
            {
                _device.Clear(ClearOptions.Target, _color, 1f, 0);
            }

            var type = targetMethod.ReturnType;
            return type.IsValueType && type != typeof(void) ? Activator.CreateInstance(type) : null;
        }
    }
}
