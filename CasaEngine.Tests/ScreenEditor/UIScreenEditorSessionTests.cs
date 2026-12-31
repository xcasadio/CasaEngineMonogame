using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Inspector;
using CasaEngine.EditorServices.ScreenEditor.Session;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests;
using CasaEngine.Tests.UI;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.ScreenEditor;

[Collection(ProjectEnvironmentCollection.Name)]
public class UIScreenEditorSessionTests
{
    [Fact]
    public void Save_WithoutLoadedDocument_ThrowsInvalidOperationException()
    {
        var session = new UIScreenEditorSession();

        var exception = Assert.Throws<InvalidOperationException>(() => session.Save());

        Assert.Equal("UIScreenEditorSession has no loaded document.", exception.Message);
    }

    [Fact]
    public void OpenSaveReload_PersistsDocumentChanges()
    {
        string tempDirectory = CreateTempDirectory();
        string assetPath = Path.Combine(tempDirectory, "MainScreen.uiscreen");
        string xamlPath = Path.Combine(tempDirectory, "MainScreen.xaml");
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            File.WriteAllText(xamlPath, """
<?xml version="1.0" encoding="utf-8"?>
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TitleText="InitialTitle">
  <TextBlock Name="Label" Text="Hello" />
</Window>
""");

            var asset = CreateAsset("MainScreen", "MainScreen.uiscreen", "MainScreen.xaml");
            WriteAsset(assetPath, asset);

            var session = new UIScreenEditorSession();
            session.Open(asset, assetPath);

            Assert.NotNull(session.Document);
            Assert.False(session.IsDirty);
            Assert.NotNull(session.PreviewMarkup);

            session.Document!.Root!.SetProperty("TitleText", "UpdatedTitle");
            session.MarkDirty();
            session.Save();

            Assert.False(session.IsDirty);
            Assert.Contains("UpdatedTitle", File.ReadAllText(xamlPath));

            session.Reload();

            Assert.NotNull(session.Document);
            Assert.Equal("UpdatedTitle", session.Document!.Root!.Properties["TitleText"].SerializedValue);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void OpenSaveReload_WithAssetRelativeSourceXaml_PersistsDocumentChanges()
    {
        string tempDirectory = CreateTempDirectory();
        string assetDirectory = Path.Combine(tempDirectory, "UI");
        string assetPath = Path.Combine(assetDirectory, "MainScreen.uiscreen");
        string xamlDirectory = Path.Combine(assetDirectory, "Views");
        string xamlPath = Path.Combine(xamlDirectory, "MainScreen.xaml");
        string projectRootXamlPath = Path.Combine(tempDirectory, "Views", "MainScreen.xaml");
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            Directory.CreateDirectory(xamlDirectory);
            File.WriteAllText(xamlPath, """
<?xml version="1.0" encoding="utf-8"?>
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TitleText="InitialTitle">
  <TextBlock Name="Label" Text="Hello" />
</Window>
""");

            var asset = CreateAsset("MainScreen", "UI/MainScreen.uiscreen", "Views/MainScreen.xaml");
            WriteAsset(assetPath, asset);

            var session = new UIScreenEditorSession();
            session.Open(asset, assetPath);

            Assert.Equal(Path.GetFullPath(xamlPath), session.SourceXamlFilePath);

            session.Document!.Root!.SetProperty("TitleText", "UpdatedRelativeTitle");
            session.MarkDirty();
            session.Save();

            Assert.False(session.IsDirty);
            Assert.Contains("UpdatedRelativeTitle", File.ReadAllText(xamlPath));
            Assert.False(File.Exists(projectRootXamlPath));

            session.Reload();

            Assert.NotNull(session.Document);
            Assert.Equal("UpdatedRelativeTitle", session.Document!.Root!.Properties["TitleText"].SerializedValue);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void SetSelection_RejectsUnknownNode()
    {
        string tempDirectory = CreateTempDirectory();
        string assetPath = Path.Combine(tempDirectory, "MainScreen.uiscreen");
        string xamlPath = Path.Combine(tempDirectory, "MainScreen.xaml");
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            File.WriteAllText(xamlPath, """
<?xml version="1.0" encoding="utf-8"?>
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" />
""");

            var asset = CreateAsset("MainScreen", "MainScreen.uiscreen", "MainScreen.xaml");
            WriteAsset(assetPath, asset);

            var session = new UIScreenEditorSession();
            session.Open(asset, assetPath);

            Assert.Throws<InvalidOperationException>(() => session.SetSelection(DocumentNodeId.NewId()));
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Open_InvalidXaml_CapturesErrorState()
    {
        string tempDirectory = CreateTempDirectory();
        string assetPath = Path.Combine(tempDirectory, "BrokenScreen.uiscreen");
        string xamlPath = Path.Combine(tempDirectory, "BrokenScreen.xaml");
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            File.WriteAllText(xamlPath, "<Window>");

            var asset = CreateAsset("BrokenScreen", "BrokenScreen.uiscreen", "BrokenScreen.xaml");
            WriteAsset(assetPath, asset);

            var session = new UIScreenEditorSession();
            session.Open(asset, assetPath);

            Assert.Null(session.Document);
            Assert.Null(session.PreviewMarkup);
            Assert.False(string.IsNullOrWhiteSpace(session.LastErrorMessage));
            Assert.Same(asset, session.CurrentAsset);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void TheButtonInspector_OffersAnEditableCommandName()
    {
        var descriptor = Assert.Single(
            UIPropertyRegistry.Default.GetDescriptors("Button"), candidate => candidate.Name == "CommandName");

        Assert.True(descriptor.IsEditable);
    }

    [Fact]
    public void OpenSaveReload_KeepsAButtonsCommandName()
    {
        string tempDirectory = CreateTempDirectory();
        string assetPath = Path.Combine(tempDirectory, "CommandScreen.uiscreen");
        string xamlPath = Path.Combine(tempDirectory, "CommandScreen.xaml");
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            File.WriteAllText(xamlPath, """
<?xml version="1.0" encoding="utf-8"?>
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <Button Name="btnPlay" CommandName="Play" Content="Play" />
</Window>
""");

            var asset = CreateAsset("CommandScreen", "CommandScreen.uiscreen", "CommandScreen.xaml");
            WriteAsset(assetPath, asset);

            var session = new UIScreenEditorSession();
            session.Open(asset, assetPath);

            var button = Assert.Single(session.Document!.Root!.Children);
            Assert.Equal("Play", button.Properties["CommandName"].SerializedValue);

            button.SetProperty("CommandName", "Quit");
            session.MarkDirty();
            session.Save();
            session.Reload();

            Assert.Equal("Quit", Assert.Single(session.Document!.Root!.Children).Properties["CommandName"].SerializedValue);
            Assert.Contains("CommandName=\"Quit\"", File.ReadAllText(xamlPath));
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void TheButtonInspector_OffersAnEditableFocusedBackground_AmongTheAppearanceRows()
    {
        var descriptor = Assert.Single(
            UIPropertyRegistry.Default.GetDescriptors("Button"), candidate => candidate.Name == "FocusedBackground");

        Assert.True(descriptor.IsEditable);
        Assert.Equal("Appearance", descriptor.Category);
    }

    [Theory]
    [InlineData("<Button Name=\"b\" Background=\"Maroon\" Content=\"Yes\" />", null)]
    [InlineData("<Button Name=\"b\" FocusedBackground=\"Orange\" Content=\"Yes\" />", "Orange")]
    [InlineData("<Button Name=\"b\" Content=\"Yes\"><Button.FocusedBackground><BorderedFillBrush BorderThickness=\"2\" BorderBrush=\"White\" FillBrush=\"Maroon\" /></Button.FocusedBackground></Button>", "BorderedFillBrush")]
    public void OpenSaveReload_KeepsTheFocusedBackgroundOfAButton_AsWrittenThenAsChanged(string buttonXaml, string? expected)
    {
        string tempDirectory = CreateTempDirectory();
        string assetPath = Path.Combine(tempDirectory, "FocusScreen.uiscreen");
        string xamlPath = Path.Combine(tempDirectory, "FocusScreen.xaml");
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = tempDirectory;
            File.WriteAllText(xamlPath, $"<Window xmlns=\"clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core\">{buttonXaml}</Window>");
            var asset = CreateAsset("FocusScreen", "FocusScreen.uiscreen", "FocusScreen.xaml");
            WriteAsset(assetPath, asset);
            var session = new UIScreenEditorSession();
            session.Open(asset, assetPath);
            var button = Assert.Single(session.Document!.Root!.Children);
            Assert.Equal(expected != null, button.Properties.ContainsKey("FocusedBackground"));

            button.SetProperty("Content", "No");
            session.MarkDirty();
            session.Save();
            Assert.Contains(expected ?? "Maroon", File.ReadAllText(xamlPath));

            button.SetProperty("FocusedBackground", "Gold");
            session.MarkDirty();
            session.Save();
            session.Reload();

            button = Assert.Single(session.Document!.Root!.Children);
            Assert.Equal("Gold", button.Properties["FocusedBackground"].SerializedValue);
            string saved = File.ReadAllText(xamlPath);
            Assert.Contains("FocusedBackground=\"Gold\"", saved);
            Assert.DoesNotContain("Button.FocusedBackground", saved);

            // What was saved is what the game loads.
            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            var loaded = MGUI.Core.UI.XAML.XAMLParser.LoadRootWindow(desktop, saved).GetElementByName<MGUI.Core.UI.MGButton>("b");
            Assert.Equal(Microsoft.Xna.Framework.Color.Gold,
                Assert.IsType<MGUI.Core.UI.Brushes.FillBrushes.MGSolidFillBrush>(loaded.BackgroundBrush.FocusedValue).Color);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    private static UIScreenAsset CreateAsset(string name, string fileName, string sourceXamlFile)
    {
        return new UIScreenAsset
        {
            Name = name,
            FileName = fileName,
            SourceXamlFile = sourceXamlFile,
        };
    }

    private static void WriteAsset(string assetPath, UIScreenAsset asset)
    {
        var document = new JObject
        {
            ["id"] = asset.Id.ToString(),
            ["name"] = asset.Name,
            ["source_xaml_file"] = asset.SourceXamlFile,
            ["theme_name"] = asset.ThemeName,
            ["preview_resolution"] = new JObject
            {
                ["x"] = asset.PreviewResolution.X,
                ["y"] = asset.PreviewResolution.Y,
            },
            ["resource_files"] = new JArray(),
        };

        File.WriteAllText(assetPath, document.ToString());
    }

    private static string CreateTempDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}