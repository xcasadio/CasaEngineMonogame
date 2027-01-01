using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices.AssetPreview;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Inspector of a read-only file preview shows the lines read from the file and the status as read-only properties of one
/// <see cref="MGInspector"/> (ADR-0315, plan T1.1, D5). A kind that keeps its details in its tab shows a note instead. No GPU is needed:
/// only the Inspector content is built, never the viewport.
/// </summary>
public sealed class AssetPreviewInspectorTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "casa-asset-preview-inspector-" + Guid.NewGuid().ToString("N"));

    public AssetPreviewInspectorTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // A temp folder left behind is harmless.
        }
    }

    private AssetPreviewPanel OpenPanel(string fileName, byte[] bytes)
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        string path = Path.Combine(_folder, fileName);
        File.WriteAllBytes(path, bytes);
        var device = (GraphicsDevice)RuntimeHelpers.GetUninitializedObject(typeof(GraphicsDevice));
        return new AssetPreviewPanel(window, device, null, AssetPreviewReader.Read(path));
    }

    private static byte[] CreatePngHeader(int width, int height)
    {
        var png = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(8), 13);
        Encoding.ASCII.GetBytes("IHDR").CopyTo(png, 12);
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(16), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(20), (uint)height);
        png[24] = 8;
        png[25] = 6;
        return png;
    }

    [Fact]
    public void A_File_Changed_By_Another_Program_Is_Read_Again_In_The_Same_Content()
    {
        AssetPreviewPanel panel = OpenPanel("changing.png", CreatePngHeader(640, 480));
        MGElement content = panel.CreateInspectorContent();
        string[] before = panel.Info.Lines.Select(line => line.Value).ToArray();

        Assert.False(panel.FollowExternalChange());
        File.WriteAllBytes(Path.Combine(_folder, "changing.png"), CreatePngHeader(32, 16));

        Assert.True(panel.FollowExternalChange());
        Assert.NotEqual(before, panel.Info.Lines.Select(line => line.Value).ToArray());
        Assert.Same(content, panel.CreateInspectorContent());
        Assert.Same(panel.Inspector, InspectorAdoptionAssert.SingleInspector(content));
        Assert.False(panel.FollowExternalChange());
    }

    [Fact]
    public void The_Lines_Of_The_File_Are_Read_Only_Properties_Of_An_Inspector_Control()
    {
        AssetPreviewPanel panel = OpenPanel("picture.png", CreatePngHeader(640, 480));
        Assert.True(panel.ShowsDetailsInInspector);

        MGElement content = panel.CreateInspectorContent();

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(content);
        Assert.Same(panel.Inspector, inspector);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(content);
        Assert.True(inspector.IsSearchBoxVisible);
        Assert.Equal(new[] { "file" }, InspectorAdoptionAssert.CategoryIds(inspector));

        for (int index = 0; index < panel.Info.Lines.Count; index++)
        {
            var property = InspectorAdoptionAssert.Property<string>(inspector, $"file/line{index}");
            Assert.True(property.IsReadOnly);
            Assert.Equal(panel.Info.Lines[index].Value, property.GetValue());
        }

        Assert.Contains(panel.Info.Lines, line => line.Label == "Dimensions" && line.Value == "640 x 480");
        Assert.True(InspectorAdoptionAssert.Property<string>(inspector, "file/status").IsReadOnly);
    }

    [Fact]
    public void A_Kind_That_Keeps_Its_Details_In_Its_Tab_Shows_A_Note_Instead()
    {
        AssetPreviewPanel panel = OpenPanel("notes.txt", Encoding.UTF8.GetBytes("hello"));
        Assert.False(panel.ShowsDetailsInInspector);

        MGElement content = panel.CreateInspectorContent();

        Assert.Null(panel.Inspector);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(content);
    }
}
