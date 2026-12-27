#nullable enable

using System.Collections;
using System.Reflection;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.AssetPreview;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Tests.UI;
using CasaEngine.Tests.UI.Backend;
using MGUI.Core.UI;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor;

/// <summary>An open image preview shows the file a reimport, its undo or its redo wrote, not the one it was opened on.</summary>
[Trait("Category", "Graphics")]
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ModelReimportImagePreviewGpuTests : IDisposable
{
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-reimport-image-" + Guid.NewGuid().ToString("N"));
    private readonly Guid _imageId = Guid.NewGuid();

    public ModelReimportImagePreviewGpuTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.AddInternal(new AssetInfo(_imageId) { Name = "wood", FileName = "wood.png" });
    }

    public void Dispose()
    {
        AssetCatalog.RemoveInternal(_imageId, out _);
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_projectDirectory, recursive: true);
    }

    private static void WriteImage(GraphicsDevice device, string path, int size)
    {
        using var image = new Texture2D(device, size, size);
        using var stream = File.Create(path);
        image.SaveAsPng(stream, size, size);
    }

    [GpuFact]
    public void The_Picture_Is_Read_Again_From_The_File()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.GraphicsDevice;
            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            var window = new MGWindow(desktop, 0, 0, 480, 640);
            desktop.Windows.Add(window);
            string path = Path.Combine(_projectDirectory, "wood.png");
            WriteImage(device, path, 2);
            var panel = new AssetPreviewPanel(window, device, null, AssetPreviewReader.Read(path));
            panel.CreateContent();
            WriteImage(device, path, 4);

            panel.ReloadImage([_imageId]);

            var textures = (IList)typeof(AssetPreviewPanel).GetField("_textures", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(panel)!;
            Assert.Equal(4, Assert.IsType<Texture2D>(Assert.Single(textures)).Width);
        });
    }
}
