using CasaEngine.Editor.Controls;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>An open UI screen is saved to the files its asset has now. The catalog and the project path are global state.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class OpenScreenPathFollowTests : IDisposable
{
    private readonly string _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly string _projectDirectory = Directory.CreateTempSubdirectory("casa-open-screen-path-").FullName;
    private readonly Guid _assetId = Guid.NewGuid();
    private readonly UIScreenPreviewPanel _panel;

    public OpenScreenPathFollowTests()
    {
        EngineEnvironment.ProjectPath = _projectDirectory;
        AssetCatalog.ClearInternal();
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 800, 600);
        desktop.Windows.Add(window);
        _panel = new UIScreenPreviewPanel(window);
        window.SetContent(_panel.CreateContent());
        Open();
    }

    public void Dispose()
    {
        AssetCatalog.ClearInternal();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_projectDirectory, recursive: true);
    }

    [Fact]
    public void ARenamedScreen_IsSavedToItsNewFile()
    {
        File.Move(PathOf("Hud.uiscreen"), PathOf("Menu.uiscreen"));
        Catalog("Menu.uiscreen");
        MoveTheAttachment();

        Assert.True(_panel.TrySaveDocument(out string error), error);

        Assert.False(File.Exists(PathOf("Hud.uiscreen")));
        Assert.Equal(3f, (float)JObject.Parse(File.ReadAllText(PathOf("Menu.uiscreen")))["world_attachments"]![0]!["offset"]![0]!);
    }

    [Fact]
    public void AScreenMovedWithItsXaml_IsSavedInItsNewFolder()
    {
        Directory.CreateDirectory(PathOf("Sub"));
        File.Move(PathOf("Hud.uiscreen"), PathOf("Sub/Hud.uiscreen"));
        File.Move(PathOf("Hud.xaml"), PathOf("Sub/Hud.xaml"));
        Catalog("Sub/Hud.uiscreen");
        MoveTheAttachment();

        Assert.True(_panel.TrySaveDocument(out string error), error);

        Assert.False(File.Exists(PathOf("Hud.uiscreen")));
        Assert.False(File.Exists(PathOf("Hud.xaml")));
    }

    [Fact]
    public void AScreenMovedWithItsXaml_IsNotSavedInItsOldFolder_WhenACopyIsPutBackThere()
    {
        Directory.CreateDirectory(PathOf("Sub"));
        File.Move(PathOf("Hud.uiscreen"), PathOf("Sub/Hud.uiscreen"));
        File.Move(PathOf("Hud.xaml"), PathOf("Sub/Hud.xaml"));
        File.Copy(PathOf("Sub/Hud.xaml"), PathOf("Hud.xaml"));
        Catalog("Sub/Hud.uiscreen");
        MoveTheAttachment();

        Assert.True(_panel.TrySaveDocument(out string error), error);

        Assert.Equal(Path.GetFullPath(PathOf("Sub/Hud.xaml")), _panel.LoadedSourceXamlPath);
    }

    [Fact]
    public void ADeletedScreen_IsNotWrittenBack_AndStaysOpen()
    {
        File.Delete(PathOf("Hud.uiscreen"));
        File.Delete(PathOf("Hud.xaml"));
        AssetCatalog.RemoveInternal(_assetId, out _);
        MoveTheAttachment();

        Assert.False(_panel.TrySaveDocument(out string error));

        Assert.Contains("no longer in the project", error);
        Assert.False(File.Exists(PathOf("Hud.uiscreen")));
        Assert.False(File.Exists(PathOf("Hud.xaml")));
        Assert.NotNull(_panel.CurrentDocument);
    }

    [Fact]
    public void AScreenThatDidNotOpen_MovedWithItsXaml_IsReadAtItsNewPlace()
    {
        string xaml = File.ReadAllText(PathOf("Hud.xaml"));
        File.WriteAllText(PathOf("Hud.xaml"), "<Window");
        Reopen();
        Assert.Null(_panel.CurrentDocument);
        Directory.CreateDirectory(PathOf("Sub"));
        File.Move(PathOf("Hud.uiscreen"), PathOf("Sub/Hud.uiscreen"));
        File.Move(PathOf("Hud.xaml"), PathOf("Sub/Hud.xaml"));
        Catalog("Sub/Hud.uiscreen");
        File.WriteAllText(PathOf("Sub/Hud.xaml"), xaml.Replace("120", "121"));

        _panel.ReloadFromDisk("repaired");

        Assert.NotNull(_panel.CurrentDocument);
        Assert.Equal(Path.GetFullPath(PathOf("Sub/Hud.xaml")), _panel.LoadedSourceXamlPath);
    }

    private string PathOf(string relativePath) => Path.Combine(_projectDirectory, relativePath);

    private void Catalog(string relativePath)
    {
        AssetCatalog.RemoveInternal(_assetId, out _);
        AssetCatalog.AddInternal(_assetId, "Hud", relativePath);
    }

    private void Open()
    {
        File.WriteAllText(PathOf("Hud.xaml"), """
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Width="200" Height="120">
  <Canvas>
    <TextBlock Name="Badge" Text="12" Visibility="Hidden" />
  </Canvas>
</Window>
""");
        File.WriteAllText(PathOf("Hud.uiscreen"), $$"""
{
  "id": "{{_assetId}}",
  "name": "Hud",
  "source_xaml_file": "Hud.xaml",
  "theme_name": "",
  "world_attachments": [ { "element": "Badge", "pivot": [ 0.5, 1 ], "offset": [ 0, -4 ] } ]
}
""");
        Catalog("Hud.uiscreen");
        Reopen();
    }

    private void Reopen()
    {
        var asset = new UIScreenAsset();
        asset.Load(JObject.Parse(File.ReadAllText(PathOf("Hud.uiscreen"))));
        asset.FileName = "Hud.uiscreen";
        _panel.LoadAsset(asset, PathOf("Hud.uiscreen"));
    }

    private void MoveTheAttachment()
    {
        var changed = _panel.CurrentDocument!.WorldAttachments[0].Clone();
        changed.Settings = changed.Settings with { Offset = new Vector2(3, -4) };
        _panel.CurrentDocument.SetWorldAttachments([changed]);
    }
}
