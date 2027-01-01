using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.Textures;
using CasaEngine.Engine.Environment;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Inspector of a <c>.texture</c> document shows the image and the sampler fields in one <see cref="MGInspector"/> (ADR-0315, plan
/// T1.2), and a sampler edit is an entry of the editor history: undo and redo put the sampler back and the modified state follows.
/// The project path and the editor history are global state, hence the serialized collection.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class TextureAssetDocumentPanelTests : IDisposable
{
    private const string HistoryId = "texture-panel-tests";
    private static readonly EditorHistoryContext Context = new(EditorHistoryContextKind.Texture, HistoryId);

    private const string TextureJson = """
        {
          "id": "0e470a8a-1582-5839-9a0c-96d2adc604eb",
          "name": "Ui.Menu.ButtonsTexture",
          "texture_asset_id": "a4f6260f-45cc-58b4-9d69-de59ac8e43ef",
          "sampler_state": {
            "texture_filter": "Linear",
            "address_u": "Clamp",
            "address_v": "Clamp",
            "address_w": "Clamp",
            "border_color": { "r": 10, "g": 20, "b": 30, "a": 255 },
            "max_anisotropy": 4,
            "max_mip_level": 3,
            "mip_map_level_of_detail_bias": 0.5,
            "comparison_function": "Less",
            "filter_mode": "Comparison"
          }
        }
        """;

    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Path.Combine(Path.GetTempPath(), "casa-texture-panel-" + Guid.NewGuid().ToString("N"));

    public TextureAssetDocumentPanelTests()
    {
        Directory.CreateDirectory(_projectDirectory);
        EngineEnvironment.ProjectPath = _projectDirectory;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
    }

    public void Dispose()
    {
        EngineEnvironment.ProjectPath = _previousProjectPath;
        EditorHistoryService.Current.Remove(Context);
        EditorDirtyStateService.Current.Remove(Context);
        EditorHistoryService.Current.Deactivate();
        if (Directory.Exists(_projectDirectory))
        {
            Directory.Delete(_projectDirectory, recursive: true);
        }
    }

    private (TextureAssetDocumentPanel Panel, MGElement Content) OpenTexture()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        string path = Path.Combine(_projectDirectory, "buttons.texture");
        File.WriteAllText(path, TextureJson);
        Assert.True(TextureAssetDocumentPanel.TryLoadAsset(path, out TextureAssetDocument document, out string error), error);

        var panel = new TextureAssetDocumentPanel(window, null);
        panel.SetHistoryContextId(HistoryId);
        MGElement content = panel.CreateInspectorContent();
        panel.LoadAsset(document, path);
        return (panel, content);
    }

    [Fact]
    public void The_Inspector_Shows_The_Image_And_The_Sampler_In_An_Inspector_Control()
    {
        var (panel, content) = OpenTexture();

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(content);
        Assert.Same(panel.Inspector, inspector);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(content);
        Assert.True(inspector.IsSearchBoxVisible);
        Assert.Equal(new[] { "image", "sampler" }, InspectorAdoptionAssert.CategoryIds(inspector));

        Assert.True(InspectorAdoptionAssert.Property<string>(inspector, "image/image").IsReadOnly);
        Assert.Equal(TextureFilter.Linear, InspectorAdoptionAssert.Property<TextureFilter>(inspector, "sampler/texture_filter").GetValue());
        Assert.Equal(TextureAddressMode.Clamp, InspectorAdoptionAssert.Property<TextureAddressMode>(inspector, "sampler/address_u").GetValue());
        Assert.Equal(TextureAddressMode.Clamp, InspectorAdoptionAssert.Property<TextureAddressMode>(inspector, "sampler/address_v").GetValue());
        Assert.Equal(TextureAddressMode.Clamp, InspectorAdoptionAssert.Property<TextureAddressMode>(inspector, "sampler/address_w").GetValue());
        var anisotropy = InspectorAdoptionAssert.Property<int>(inspector, "sampler/max_anisotropy");
        Assert.Equal(4, anisotropy.GetValue());
        Assert.Equal(1d, anisotropy.Metadata.Minimum);
        Assert.Equal(16d, anisotropy.Metadata.Maximum);
    }

    [Fact]
    public void An_Edit_Is_One_History_Entry_That_Undo_And_Redo_Put_Back()
    {
        var (panel, _) = OpenTexture();
        var filter = InspectorAdoptionAssert.Property<TextureFilter>(panel.Inspector, "sampler/texture_filter");
        Assert.False(panel.IsModified);

        Assert.True(filter.TrySetValue(TextureFilter.Point));
        Assert.Equal(TextureFilter.Point, panel.Document.Sampler.Filter);
        Assert.True(panel.IsModified);
        Assert.False(panel.IsDirty);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(TextureFilter.Linear, panel.Document.Sampler.Filter);
        Assert.False(panel.IsModified);
        Assert.Equal(TextureFilter.Linear, InspectorAdoptionAssert.Property<TextureFilter>(panel.Inspector, "sampler/texture_filter").GetValue());

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal(TextureFilter.Point, panel.Document.Sampler.Filter);
        Assert.True(panel.IsModified);
    }

    private static string Status(TextureAssetDocumentPanel panel)
        => (string)typeof(TextureAssetDocumentPanel)
            .GetField("_statusMessage", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(panel)!;

    [Fact]
    public void The_Status_Line_Follows_An_Undo_And_A_Redo()
    {
        var (panel, _) = OpenTexture();
        Assert.True(InspectorAdoptionAssert.Property<TextureFilter>(panel.Inspector, "sampler/texture_filter").TrySetValue(TextureFilter.Point));
        EditorHistoryService.Current.SetActiveContext(Context);

        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal("Sampler is as saved", Status(panel));

        Assert.True(EditorHistoryService.Current.Redo());
        Assert.Equal("Sampler changed (not saved)", Status(panel));
    }

    [Fact]
    public void The_Same_Value_Adds_No_Entry_And_Does_Not_Mark_The_Document()
    {
        var (panel, _) = OpenTexture();

        Assert.True(InspectorAdoptionAssert.Property<TextureFilter>(panel.Inspector, "sampler/texture_filter").TrySetValue(TextureFilter.Linear));

        Assert.False(panel.IsModified);
        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.False(EditorHistoryService.Current.Undo());
    }

    [Fact]
    public void The_Anisotropy_Is_Written_Through_The_History_Too()
    {
        var (panel, _) = OpenTexture();

        Assert.True(InspectorAdoptionAssert.Property<int>(panel.Inspector, "sampler/max_anisotropy").TrySetValue(8));
        Assert.Equal(8, panel.Document.Sampler.MaxAnisotropy);

        EditorHistoryService.Current.SetActiveContext(Context);
        Assert.True(EditorHistoryService.Current.Undo());
        Assert.Equal(4, panel.Document.Sampler.MaxAnisotropy);
    }
}
