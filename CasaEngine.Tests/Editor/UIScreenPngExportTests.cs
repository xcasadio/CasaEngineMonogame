using CasaEngine.Editor.Controls;
using CasaEngine.Tests.UI.Backend;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

public sealed class UIScreenPngExportTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("casa-export-").FullName;
    private readonly List<string> _warnings = new();

    private string ExportPath => Path.Combine(_root, "screen.png");

    public void Dispose() => Directory.Delete(_root, true);

    [GpuFact]
    public void TheImageHoldsTheFrameWhereverItIsInTheWindow()
    {
        var frame = new Rectangle(20, 12, 8, 6);

        var (size, pixels) = Export(frame, new Point(8, 6));

        Assert.Equal(new Point(8, 6), size);
        Assert.All(pixels, pixel => Assert.Equal(Color.Red, pixel));
        Assert.Empty(_warnings);
    }

    [GpuFact]
    public void APartlyHiddenFrameGivesItsVisiblePartAndAWarning()
    {
        var (size, _) = Export(new Rectangle(20, 12, 8, 6), new Point(16, 6));

        Assert.Equal(new Point(8, 6), size);
        Assert.Contains("visible part", Assert.Single(_warnings));
    }

    [GpuFact]
    public void AHiddenFrameGivesNoFileAndAWarning()
    {
        Run(Rectangle.Empty, new Point(16, 6));

        Assert.False(File.Exists(ExportPath));
        Assert.Contains("hidden", Assert.Single(_warnings));
    }

    [GpuFact]
    public void ALongerFileIsReplaced()
    {
        const int Longer = 100_000;
        File.WriteAllBytes(ExportPath, new byte[Longer]);

        var (size, _) = Export(new Rectangle(20, 12, 8, 6), new Point(8, 6));

        Assert.Equal(new Point(8, 6), size);
        Assert.InRange(new FileInfo(ExportPath).Length, 1, Longer - 1);
    }

    private (Point Size, Color[] Pixels) Export(Rectangle visible, Point frameSize)
    {
        Run(visible, frameSize);

        Point size = default;
        Color[] pixels = null;
        GpuDeviceHost.Instance.Invoke(() =>
        {
            using var stream = File.OpenRead(ExportPath);
            using var image = Texture2D.FromStream(GpuDeviceHost.Instance.GraphicsDevice, stream);
            size = new Point(image.Width, image.Height);
            pixels = new Color[image.Width * image.Height];
            image.GetData(pixels);
        });
        return (size, pixels);
    }

    // The "desktop" is a red rectangle where the frame is, on a blue window.
    private void Run(Rectangle visible, Point frameSize)
        => GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            using var batch = new SpriteBatch(device);
            using var white = new Texture2D(device, 1, 1);
            white.SetData(new[] { Color.White });

            UIScreenPngExport.Export(device, () =>
            {
                batch.Begin();
                batch.Draw(white, device.Viewport.Bounds, Color.Blue);
                batch.Draw(white, visible, Color.Red);
                batch.End();
            }, frameSize, visible, ExportPath, _warnings.Add);
        });
}
