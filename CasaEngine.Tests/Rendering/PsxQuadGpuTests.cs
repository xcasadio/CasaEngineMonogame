using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// The pixels of the free PSX quads on a real device (ADR-0068, amended by ADR-0455): a quad never shows a texel outside its
/// source window. The sheet holds an opaque image in the middle of a colour that no quad may show, so one wrong texel is seen.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class PsxQuadGpuTests
{
    private const int Width = 1280;
    private const int Height = 960;
    private const int TextureSize = 64;

    // The image of the sheet: 32 x 31 texels, each with its own colour; everything else is the outside colour.
    private static readonly Rectangle Image = new(8, 9, 32, 31);
    private static readonly Color Outside = new(255, 0, 255);

    /// <summary>Four quads of the same image, mirrored around a common centre, enlarged as an explosion that grows is.</summary>
    [GpuTheory]
    [InlineData(4f, 51, 49)]
    [InlineData(4f, 40, 33)]
    [InlineData(4f, 90, 75)]
    [InlineData(4f, 20, 9)]
    [InlineData(3f, 51, 49)]
    [InlineData(1f, 90, 75)]
    public void FourJoinedQuads_ShowNeitherABackgroundLineNorATexelOutsideTheirWindow(float scale, int quadWidth, int quadHeight)
    {
        Color[] pixels = Render(scale, draw =>
        {
            for (var mirrorY = 0; mirrorY < 2; mirrorY++)
            {
                for (var mirrorX = 0; mirrorX < 2; mirrorX++)
                {
                    // The outer corner of the image is the outer corner of the quad; the inner corner is the common centre.
                    float outerX = mirrorX == 0 ? -quadWidth : quadWidth;
                    float outerY = mirrorY == 0 ? quadHeight : -quadHeight;
                    draw(new Rectangle(Image.X - mirrorX, Image.Y - mirrorY, Image.Width, Image.Height),
                        new Vector2(outerX, outerY), new Vector2(0f, outerY), new Vector2(outerX, 0f), Vector2.Zero);
                }
            }
        });

        int halfWidth = (int)(quadWidth * scale);
        int halfHeight = (int)(quadHeight * scale);
        for (int y = Height / 2 - halfHeight; y < Height / 2 + halfHeight; y++)
        {
            for (int x = Width / 2 - halfWidth; x < Width / 2 + halfWidth; x++)
            {
                Color pixel = pixels[y * Width + x];
                Assert.True(pixel != Outside && pixel != Color.Black, $"The pixel ({x}, {y}) shows {pixel}, which is not a texel of the image.");
            }
        }
    }

    /// <summary>A quad at the size of its image, plain or mirrored, still shows each texel of the window once.</summary>
    [GpuTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void AQuadAtTheSizeOfItsImage_ShowsEachTexelOnce(bool mirrorX, bool mirrorY)
    {
        const int scale = 4;
        float left = mirrorX ? Image.Width : 0f;
        float right = mirrorX ? 0f : Image.Width;
        float top = mirrorY ? -Image.Height : 0f;
        float bottom = mirrorY ? 0f : -Image.Height;
        var window = new Rectangle(Image.X - (mirrorX ? 1 : 0), Image.Y - (mirrorY ? 1 : 0), Image.Width, Image.Height);

        Color[] pixels = Render(scale, draw => draw(window,
            new Vector2(left, top), new Vector2(right, top), new Vector2(left, bottom), new Vector2(right, bottom)));

        for (int y = 0; y < Image.Height * scale; y++)
        {
            for (int x = 0; x < Image.Width * scale; x++)
            {
                int column = mirrorX ? Image.Width - 1 - x / scale : x / scale;
                int row = mirrorY ? Image.Height - 1 - y / scale : y / scale;
                Assert.Equal(TexelColor(Image.X + column, Image.Y + row), pixels[(Height / 2 + y) * Width + Width / 2 + x]);
            }
        }
    }

    /// <summary>
    /// An upright quad of any size shows, in every screen pixel of a PS1 pixel, the texel the PS1 shows there: the picture at the
    /// factor 1. Two images that overlap on transparent columns therefore leave no gap between them.
    /// </summary>
    [GpuTheory]
    [InlineData(72, 103, false)]
    [InlineData(-72, 103, false)]
    [InlineData(51, -49, false)]
    [InlineData(-20, -9, false)]
    [InlineData(75, 40, true)]
    [InlineData(-33, 60, true)]
    public void AnUprightQuad_ShowsTheTexelsOfTheFactorOne_AtAnyFactor(int quadWidth, int quadHeight, bool quarterTurn)
    {
        var window = new Rectangle(Image.X - (!quarterTurn && quadWidth < 0 ? 1 : 0), Image.Y - (!quarterTurn && quadHeight < 0 ? 1 : 0), Image.Width, Image.Height);
        Vector2 across = quarterTurn ? new Vector2(0f, -quadHeight) : new Vector2(quadWidth, 0f);
        Vector2 down = quarterTurn ? new Vector2(quadWidth, 0f) : new Vector2(0f, -quadHeight);
        void Draw(DrawQuad draw) => draw(window, Vector2.Zero, across, down, across + down);

        Color[] one = Render(1f, Draw);
        foreach (int factor in new[] { 3, 4 })
        {
            Color[] pixels = Render(factor, Draw);
            for (int y = -110 * factor; y < 110 * factor; y++)
            {
                for (int x = -110 * factor; x < 110 * factor; x++)
                {
                    Color expected = one[(Height / 2 + (int)MathF.Floor((float)y / factor)) * Width + Width / 2 + (int)MathF.Floor((float)x / factor)];
                    Color pixel = pixels[(Height / 2 + y) * Width + Width / 2 + x];
                    Assert.True(expected == pixel, $"factor {factor}, pixel ({x}, {y}): {pixel} instead of {expected}");
                }
            }
        }
    }

    /// <summary>
    /// At a factor that is not a whole number, an upright quad follows the rule of the PS1, computed here: the screen pixel s is in
    /// the PS1 pixel p = floor(s / 3.2), which shows the texel floor(u(p) + 1/2), u the affine map of the corners.
    /// </summary>
    [GpuFact]
    public void AnUprightQuad_ShowsTheTexelsOfThePsxRule_AtAFactorThatIsNotWhole()
    {
        const int quadWidth = 75;
        const int quadHeight = 40;
        Color[] pixels = Render(3.2f, draw => draw(Image, Vector2.Zero, new Vector2(quadWidth, 0f), new Vector2(0f, -quadHeight),
            new Vector2(quadWidth, -quadHeight)));

        for (int y = 0; y < quadHeight * 16 / 5; y++)
        {
            for (int x = 0; x < quadWidth * 16 / 5; x++)
            {
                int column = (int)Math.Floor((double)(x * 5 / 16) * Image.Width / quadWidth + 0.5);
                int row = (int)Math.Floor((double)(y * 5 / 16) * Image.Height / quadHeight + 0.5);
                Color expected = TexelColor(Image.X + Math.Min(column, Image.Width - 1), Image.Y + Math.Min(row, Image.Height - 1));
                Color pixel = pixels[(Height / 2 + y) * Width + Width / 2 + x];
                Assert.True(expected == pixel, $"pixel ({x}, {y}): {pixel} instead of {expected}");
            }
        }
    }

    /// <summary>A quad turned by any angle keeps the other rule of ADR-0068, and still shows no texel outside its window.</summary>
    [GpuTheory]
    [InlineData(1f)]
    [InlineData(3.2f)]
    [InlineData(4f)]
    public void ATurnedQuad_ShowsNoTexelOutsideItsWindow(float scale)
    {
        var across = new Vector2(61f, 23f);
        var down = new Vector2(19f, -52f);
        Color[] pixels = Render(scale, draw => draw(Image, Vector2.Zero, across, down, across + down));

        Assert.DoesNotContain(Outside, pixels);
    }

    /// <summary>
    /// A quarter turn whose columns run up the screen, its window given unstepped as the producer of ADR-0068 gives it: the PS1
    /// reads the texels 1 to the width, the last one past the window. The quad stays in its window and shows its last column there.
    /// </summary>
    [GpuFact]
    public void AQuarterTurnRunningUp_FollowsThePsxRule_ButRepeatsTheLastColumnOfItsWindowInsteadOfReadingPastIt()
    {
        Color[] pixels = Render(1f, draw => draw(Image, Vector2.Zero, new Vector2(0f, Image.Width), new Vector2(Image.Height, 0f),
            new Vector2(Image.Height, Image.Width)));

        for (int y = -Image.Width; y < 0; y++)
        {
            for (int x = 0; x < Image.Height; x++)
            {
                int psxColumn = -y;
                Color expected = TexelColor(Image.X + Math.Min(psxColumn, Image.Width - 1), Image.Y + x);
                Color pixel = pixels[(Height / 2 + y) * Width + Width / 2 + x];
                Assert.True(expected == pixel, $"pixel ({x}, {y}): {pixel} instead of {expected}");
            }
        }
    }

    private delegate void DrawQuad(Rectangle window, Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft, Vector2 bottomRight);

    /// <summary>The picture of the quads, the world origin at the centre, <paramref name="scale"/> screen pixels per world unit.</summary>
    private static Color[] Render(float scale, Action<DrawQuad> drawQuads)
    {
        var pixels = new Color[Width * Height];
        GpuDeviceHost.Instance.Invoke(() =>
        {
            GraphicsDevice device = GpuDeviceHost.Instance.GraphicsDevice;
            var harness = new WorldVideoHarness(null, device);
            harness.PrepareRendering(GpuDeviceHost.Instance.Game);
            typeof(SpriteRendererComponent).GetField("_psxQuadEffect", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(harness.Renderer, GpuDeviceHost.Instance.Game.Content.Load<Effect>(SpriteRendererComponent.PsxQuadContentName));

            var camera = new Camera2dComponent { Zoom = scale, FarPlane = CameraComponent.DefaultFarPlane, NearPlane = CameraComponent.DefaultNearPlane };
            camera.OnScreenResized(Width, Height);
            _ = new Entity { Name = "camera", RootComponent = camera };
            var viewport = new Rectangle(0, 0, Width, Height);

            using Texture2D texture = CreateTexture(device);
            using var target = new RenderTarget2D(device, Width, Height, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            RenderTargetBinding[] previousTargets = device.GetRenderTargets();
            device.SetRenderTarget(target);
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer | ClearOptions.Stencil, Color.Black, 1f, 0);

            var order = 0;
            drawQuads((window, topLeft, topRight, bottomLeft, bottomRight) =>
            {
                var key = new RenderSortKey2D(0, 0, 0, 0, 0, 0, order++);
                harness.Renderer.DrawPsxQuad(texture, window, topLeft, topRight, bottomLeft, bottomRight, Color.White, 0f, in key,
                    SpritePsxSemiTransparency.None, viewport);
            });
            harness.Renderer.Flush(RenderFrameFactory.From(camera, viewport));

            device.SetRenderTargets(previousTargets);
            target.GetData(pixels);
        });
        Assert.Contains(pixels, pixel => pixel != Color.Black); // an empty picture would pass a comparison.
        return pixels;
    }

    private static Color TexelColor(int x, int y)
    {
        return Image.Contains(x, y) ? new Color(4 * x, 4 * y, 200) : Outside;
    }

    private static Texture2D CreateTexture(GraphicsDevice device)
    {
        var data = new Color[TextureSize * TextureSize];
        for (var i = 0; i < data.Length; i++)
        {
            data[i] = TexelColor(i % TextureSize, i / TextureSize);
        }

        var texture = new Texture2D(device, TextureSize, TextureSize, false, SurfaceFormat.Color);
        texture.SetData(data);
        return texture;
    }
}
