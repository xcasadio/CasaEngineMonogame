using System.Security.Cryptography;
using CasaEngine.Framework.UI.Backend.MonoGame;
using CasaEngine.Framework.UI.Backend.MonoGame.Assets;
using FontStashSharp;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.FontStashSharp;
using MGUI.Shared.Input;
using MGUI.Shared.Rendering;
using MGUI.Shared.Rendering.Clipping;
using MGUI.Shared.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using MonoGame.Extended;
using Xunit;

namespace CasaEngine.Tests.UI.Backend;

/// <summary>
/// The pixels of a representative desktop, drawn in a view that does not start at the corner of its target: text, rounded borders, a scroll viewer
/// (rectangle clip), nested rectangle and stencil clips, textured triangles, an image, translucency, a transform, ellipses, rotated and flipped
/// textures, the blend modes (subtractive included), linear sampling, shadowed text, an effect and a temporary render target. It holds the picture still while the drawing
/// code of the engine changes. The mask clip is not drawn: the clip resolver only picks it when the device reports no stencil, which it never does.
/// See <see cref="ReferenceDesktopFramePixels"/> for the expected hashes.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public class UiRepresentativeDesktopPixelsGpuTests
{
    private const int TargetWidth = 800;
    private const int TargetHeight = 360;
    private static readonly Rectangle ViewBounds = new(64, 32, 660, 300);

    private sealed class TestRenderHost : IRenderHost, IRawInputSource
    {
        private readonly HeadlessGame _game;

        public TestRenderHost(HeadlessGame game)
        {
            _game = game;
        }

        public GraphicsDevice GraphicsDevice => _game.GraphicsDevice;
        public Rectangle GetBounds() => new(0, 0, ViewBounds.Width, ViewBounds.Height);
        public object GetService(Type serviceType) => _game.Services.GetService(serviceType);
        public MouseState GetMouseState() => default;
        public KeyboardState GetKeyboardState() => default;

        public event EventHandler<TimeSpan> PreviewUpdate;
        public event EventHandler<EventArgs> EndUpdate;

        public void RaiseFrameStart(TimeSpan elapsed) => PreviewUpdate?.Invoke(this, elapsed);
        public void RaiseFrameEnd() => EndUpdate?.Invoke(this, EventArgs.Empty);
    }

    [GpuFact]
    public void TheRepresentativeDesktop_DrawsTheReferencePixels()
    {
        string pixels = GpuDeviceHost.Instance.Invoke(Render);

        ReferenceDesktopFramePixels.AssertRepresentative(pixels);
    }

    private static string Render()
    {
        GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
        TestRenderHost host = new(GpuDeviceHost.Instance.Game);
        CasaDesktopRuntime runtime = CasaMonoGameBackendBootstrap.Create(host).Runtime;
        MGDesktop desktop = new(runtime);

        byte[] ttfData = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Content", "Fonts", "ttf", "LiberationSans-Regular.ttf"));
        FontStashSharpTextEngine engine = new();
        FontSystem fontSystem = new();
        fontSystem.AddFont(ttfData);
        engine.AddFontSystem(runtime.DefaultFontFamily, CustomFontStyles.Normal, fontSystem, ttfData);
        engine.MatchSpriteFontSizing(runtime.FontManager);
        desktop.TextEngine = engine;

        using Texture2D checker = new(device, 4, 4);
        Color[] texels = new Color[16];
        for (int i = 0; i < texels.Length; i++)
        {
            texels[i] = (i + i / 4) % 2 == 0 ? new Color(230, 180, 40) : new Color(40, 90, 200, 255);
        }

        checker.SetData(texels);
        CasaMonoGameImageResource image = new(checker);

        BuildDesktop(desktop, image);

        using RenderTarget2D target = new(device, TargetWidth, TargetHeight, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8,
            0, RenderTargetUsage.PreserveContents);
        using RenderTarget2D temporaryTarget = new(device, 100, 60, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
        using BasicEffect tint = new(device)
        {
            TextureEnabled = true,
            VertexColorEnabled = true,
            DiffuseColor = new Vector3(0.4f, 1f, 0.6f),
            Projection = Matrix.CreateOrthographicOffCenter(0, ViewBounds.Width, ViewBounds.Height, 0, 0, 1),
        };
        try
        {
            device.SetRenderTarget(target);
            device.Clear(ClearOptions.Target | ClearOptions.Stencil | ClearOptions.DepthBuffer, Color.CornflowerBlue, 1.0f, 0);
            device.Viewport = new Viewport(ViewBounds);

            for (int frame = 0; frame < 3; frame++)
            {
                host.RaiseFrameStart(TimeSpan.FromMilliseconds(16 * frame));
                desktop.Update();
                host.RaiseFrameEnd();
            }

            desktop.Draw();
            DrawShapes(runtime, image);
            DrawStates(runtime, image, tint, temporaryTarget);
        }
        finally
        {
            device.SetRenderTarget(null);
        }

        Color[] colors = new Color[TargetWidth * TargetHeight];
        target.GetData(colors);
        byte[] bytes = new byte[colors.Length * 4];
        for (int i = 0; i < colors.Length; i++)
        {
            bytes[i * 4] = colors[i].R;
            bytes[i * 4 + 1] = colors[i].G;
            bytes[i * 4 + 2] = colors[i].B;
            bytes[i * 4 + 3] = colors[i].A;
        }

        string path = Environment.GetEnvironmentVariable("CASA_UI_REFERENCE_PNG");
        if (!string.IsNullOrEmpty(path))
        {
            using FileStream stream = File.Create(path);
            target.SaveAsPng(stream, TargetWidth, TargetHeight);
        }

        return $"{bytes.Length}:{Convert.ToHexString(SHA256.HashData(bytes))}";
    }

    private static void BuildDesktop(MGDesktop desktop, CasaMonoGameImageResource image)
    {
        MGWindow window = new(desktop, 10, 10, 260, 270);
        desktop.Windows.Add(window);
        MGStackPanel panel = new(window, Orientation.Vertical) { Spacing = 4 };

        panel.TryAddChild(new MGTextBlock(window, "Representative desktop"));
        panel.TryAddChild(new MGTextBlock(window, "Half opacity text") { Opacity = 0.5f });
        panel.TryAddChild(new MGSlider(window, 0, 1, 0.35f));

        MGBorder border = new(window, new Thickness(3), new MGSolidFillBrush(Color.Yellow)) { CornerRadius = new(14), PreferredHeight = 60 };
        border.BackgroundBrush.NormalValue = new MGSolidFillBrush(new Color(120, 20, 20) * 0.8f);
        border.SetContent(new MGImage(window, image, Stretch: Stretch.Fill));
        panel.TryAddChild(border);

        MGScrollViewer scrollViewer = new(window) { PreferredHeight = 70 };
        MGStackPanel lines = new(window, Orientation.Vertical);
        for (int i = 0; i < 10; i++)
        {
            lines.TryAddChild(new MGTextBlock(window, $"Scrolled line {i}"));
        }

        scrollViewer.SetContent(lines);
        panel.TryAddChild(scrollViewer);
        panel.TryAddChild(new MGButton(window) { CornerRadius = new(8), PreferredHeight = 24 });
        window.SetContent(panel);
    }

    private static void DrawShapes(CasaDesktopRuntime runtime, CasaMonoGameImageResource image)
    {
        using IUIDrawTransaction dt = runtime.BeginDrawTransaction(DrawSettings.Default, deferBegin: true);
        ResolvedFont font = runtime.TextEngine.ResolveFont(FontSpec.Normal(runtime.DefaultFontFamily, 14));

        dt.FillRectangle(Vector2.Zero, new RectangleF(285, 10, 180, 70), new Color(30, 30, 30) * 0.6f);
        dt.StrokeRectangle(Vector2.Zero, new RectangleF(285, 10, 180, 70), Color.White, new Thickness(2));
        dt.FillCircle(new Vector2(310, 45), Color.Red, 18);
        dt.StrokeAndFillCircle(new Vector2(350, 45), Color.Black, Color.Green * 0.7f, 18, 3);
        dt.FillPolygon(Vector2.Zero, new Vector2[] { new(380, 20), new(450, 30), new(410, 45), new(440, 70), new(385, 65) }, Color.Purple);
        dt.StrokeAndFillPolygon(Vector2.Zero, new Vector2[] { new(455, 20), new(462, 60), new(420, 72) }, Color.Orange, Color.Teal * 0.5f, 2);
        dt.StrokeLineSegment(Vector2.Zero, new Vector2(285, 85), new Vector2(465, 92), Color.Lime, 3);
        dt.FillTriangle(Vector2.Zero, new Vector2(290, 100), Color.Red, new Vector2(350, 105), Color.Green, new Vector2(310, 145), Color.Blue);
        dt.FillQuadrilateralLinearClamp(Vector2.Zero, new Vector2(360, 100), Color.White, new Vector2(460, 104), Color.Black,
            new Vector2(455, 140), Color.Magenta * 0.6f, new Vector2(362, 145), Color.Cyan);

        Rectangle outer = new(285, 155, 110, 80);
        using (dt.PushRectangleClip(outer, true))
        {
            Vector2[] corners = { new(319, 160), new(401, 160), new(425, 184), new(425, 226), new(401, 250), new(319, 250), new(295, 226), new(295, 184) };
            ClipDefinition rounded = ClipDefinition.RoundedRectangle(new Rectangle(295, 160, 130, 90), new ClipCornerRadius(24),
                new ClipGeometry(corners, new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5, 0, 5, 6, 0, 6, 7 }));
            Assert.Equal(ClipStrategy.Stencil, dt.ResolveClip(rounded).Strategy);
            using (dt.PushClipTemporary(rounded))
            {
                dt.FillRectangle(Vector2.Zero, new RectangleF(280, 150, 170, 120), Color.DarkSlateBlue);
                Vector2[] diamond = { new(320, 155), new(400, 200), new(320, 260), new(240, 200) };
                ClipGeometry geometry = new(diamond, new[] { 0, 1, 2, 0, 2, 3 });
                using (dt.PushClipTemporary(ClipDefinition.ArbitraryGeometry(new Rectangle(240, 155, 160, 105), geometry)))
                {
                    dt.FillRectangle(Vector2.Zero, new RectangleF(280, 150, 170, 120), Color.Goldenrod * 0.8f);
                    dt.DrawTextViaEngine(font, "Clipped by three", new Vector2(292, 190), Color.Black, font.DrawOrigin, font.ExactScale);
                }

                dt.DrawTexturedTriangleList(Vector2.Zero, image,
                    new Vector2[] { new(330, 165), new(420, 170), new(415, 230), new(325, 220) },
                    new Vector2[] { new(0, 0), new(1, 0), new(1, 1), new(0, 1) },
                    new[] { 0, 1, 2, 0, 2, 3 }, Color.White * 0.75f);
            }
        }

        dt.DrawTexturedTriangleList(Vector2.Zero, image,
            new Vector2[] { new(405, 155), new(465, 160), new(430, 240) },
            new Vector2[] { new(0, 0), new(2, 0.25f), new(0.5f, 1.5f) },
            new[] { 0, 1, 2 }, new Color(255, 160, 160));
        dt.DrawTextureTo(image, new Rectangle(0, 0, 2, 2), new Rectangle(285, 245, 40, 40), Color.White * 0.5f);

        using (dt.SetTransformTemporary(Matrix.CreateScale(1.5f) * Matrix.CreateTranslation(-175, -130, 0)))
        {
            dt.FillRectangle(Vector2.Zero, new RectangleF(340, 260, 60, 20), Color.Navy);
            dt.DrawTextViaEngine(font, "Scaled", new Vector2(344, 262), Color.White, font.DrawOrigin, font.ExactScale);
        }
    }

    // The parts of the drawing the interface of a transaction does not offer, in the column right of the other shapes.
    private static void DrawStates(CasaDesktopRuntime runtime, CasaMonoGameImageResource image, Effect tint, RenderTarget2D temporaryTarget)
    {
        using CasaDrawTransaction dt = (CasaDrawTransaction)runtime.BeginDrawTransaction(DrawSettings.Default, deferBegin: true);
        ResolvedFont font = runtime.TextEngine.ResolveFont(FontSpec.Normal(runtime.DefaultFontFamily, 14));

        dt.FillEllipse(new Vector2(505, 30), 25, 14, Color.Tomato);
        dt.StrokeEllipse(new Vector2(565, 30), 25, 14, Color.Black, 3);
        dt.StrokeAndFillEllipse(new Vector2(622, 30), 14, 24, Color.White, Color.Indigo * 0.6f, 2);

        dt.DrawTextureTo(image, null, new Rectangle(505, 80, 32, 32), Color.White, new Vector2(2, 2), 0.6f, 0f, UIDrawFlip.None);
        dt.DrawTextureTo(image, new Rectangle(0, 0, 3, 2), new Rectangle(535, 65, 30, 20), Color.White, Vector2.Zero, 0f, 0f, UIDrawFlip.Horizontal);
        dt.DrawTextureAt(image, new Rectangle(0, 0, 3, 2), new Vector2(600, 90), Color.White, new Vector2(1, 1), -0.4f, 9, 11, 0f, UIDrawFlip.Vertical);

        BlendType[] blends = { BlendType.Additive, BlendType.NonPremultiplied, BlendType.Opaque, BlendType.Subtractive };
        for (int i = 0; i < blends.Length; i++)
        {
            using (dt.SetDrawSettingsTemporary(dt.CurrentSettings with { BlendType = blends[i] }))
            {
                dt.DrawTextureTo(image, null, new Rectangle(485 + 50 * i, 120, 36, 24), Color.White * 0.5f);
                dt.FillRectangle(Vector2.Zero, new RectangleF(497 + 50 * i, 130, 36, 24), Color.Orange * 0.5f);
            }
        }

        using (dt.SetDrawSettingsTemporary(dt.CurrentSettings with { SamplerType = SamplerType.LinearClamp }))
        {
            dt.DrawTextureTo(image, null, new Rectangle(485, 165, 48, 48), Color.White);
        }

        using (dt.SetDrawSettingsTemporary(dt.CurrentSettings with { SamplerType = SamplerType.LinearWrap }))
        {
            dt.DrawTextureTo(image, new Rectangle(0, 0, 8, 8), new Rectangle(540, 165, 48, 48), Color.White);
        }

        dt.DrawShadowedText(runtime.DefaultFontFamily, "Shadowed", new Vector2(485, 216), Color.White, Color.Black, 14, 2, 2);

        using (dt.SetEffectTemporary(tint))
        {
            dt.DrawTextureTo(image, null, new Rectangle(595, 165, 48, 48), Color.White);
        }

        // A change of target gives the whole target as viewport, so the view is set again and nothing else of the frame follows.
        using (dt.SetRenderTargetTemporary(temporaryTarget, Color.Maroon))
        {
            dt.FillCircle(new Vector2(30, 30), Color.Yellow, 22);
            dt.DrawTextViaEngine(font, "Temp".AsSpan(), new Vector2(52, 10), Color.White, font.DrawOrigin, font.ExactScale);
        }

        dt.GraphicsDevice.Viewport = new Viewport(ViewBounds);
        dt.DrawTextureTo(new CasaMonoGameImageResource(temporaryTarget), null, new Rectangle(485, 238, 100, 60), Color.White);
    }
}
