using System.Threading;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.ScreenEditor.Commands;
using CasaEngine.Framework.UI.MGUI;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using Xunit;

namespace CasaEngine.Tests.Controls;

/// <summary>T4.4 (D13): "File &gt; Save" writes modified screen documents through
/// <see cref="CasaEngine.EditorServices.ScreenEditor.Session.UIScreenDocumentFileWriter"/>. Covers
/// <see cref="UIScreenPreviewPanel.ShouldReload"/> directly (pure decision) and, through a headless
/// <see cref="MGWindow"/>, <see cref="UIScreenPreviewPanel.TrySaveDocument"/> and the reload-skip it
/// enables.</summary>
public class UIScreenPreviewPanelTests
{
    [Fact]
    public void ShouldReload_IdenticalXamlAndAssetBytes_ReturnsFalse()
    {
        var xaml = new byte[] { 1, 2, 3 };
        var asset = new byte[] { 4, 5, 6 };

        Assert.False(UIScreenPreviewPanel.ShouldReload(xaml, (byte[])xaml.Clone(), asset, (byte[])asset.Clone()));
    }

    [Fact]
    public void ShouldReload_DifferentXaml_ReturnsTrue()
    {
        var asset = new byte[] { 4, 5, 6 };

        Assert.True(UIScreenPreviewPanel.ShouldReload(new byte[] { 1, 2, 3 }, new byte[] { 1, 2, 9 }, asset, (byte[])asset.Clone()));
    }

    [Fact]
    public void ShouldReload_DifferentAsset_ReturnsTrue()
    {
        var xaml = new byte[] { 1, 2, 3 };

        Assert.True(UIScreenPreviewPanel.ShouldReload(xaml, (byte[])xaml.Clone(), new byte[] { 4, 5, 6 }, new byte[] { 4, 5, 9 }));
    }

    [Theory]
    [InlineData(true, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, false, false, true)]
    public void ShouldReload_AnyNullArgument_ReturnsTrue(bool nullXamlOnDisk, bool nullDocumentBytes, bool nullAssetOnDisk, bool nullLoadedAssetBytes)
    {
        var bytes = new byte[] { 1 };

        Assert.True(UIScreenPreviewPanel.ShouldReload(
            nullXamlOnDisk ? null : bytes,
            nullDocumentBytes ? null : bytes,
            nullAssetOnDisk ? null : bytes,
            nullLoadedAssetBytes ? null : bytes));
    }

    [Fact]
    public void TrySaveDocument_WritesModifiedDocument_AndReloadSkipsSameInstance()
    {
        string tempDirectory = CreateTempDirectory();
        string assetPath = Path.Combine(tempDirectory, "MainScreen.uiscreen");
        string xamlPath = Path.Combine(tempDirectory, "MainScreen.xaml");

        try
        {
            File.WriteAllText(xamlPath, """
<?xml version="1.0" encoding="utf-8"?>
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TitleText="InitialTitle">
  <TextBlock Name="Label" Text="Hello" />
</Window>
""");

            var asset = new UIScreenAsset
            {
                Name = "MainScreen",
                FileName = "MainScreen.uiscreen",
                SourceXamlFile = xamlPath,
            };
            File.WriteAllText(assetPath, $$"""
{
  "id": "{{Guid.NewGuid()}}",
  "name": "MainScreen",
  "source_xaml_file": {{System.Text.Json.JsonSerializer.Serialize(xamlPath)}},
  "theme_name": "",
  "preview_resolution": { "x": 1920, "y": 1080 },
  "resource_files": []
}
""");

            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            var window = new MGWindow(desktop, 0, 0, 400, 300);
            desktop.Windows.Add(window);

            var panel = new UIScreenPreviewPanel(window);
            panel.LoadAsset(asset, assetPath);

            var documentBeforeSave = panel.CurrentDocument;
            Assert.NotNull(documentBeforeSave);

            documentBeforeSave!.Root!.SetProperty("TitleText", "UpdatedTitle");

            Assert.True(panel.TrySaveDocument(out string errorMessage));
            Assert.Null(errorMessage);
            Assert.Contains("UpdatedTitle", File.ReadAllText(xamlPath));

            // The FileSystemWatcher this panel set up in LoadAsset fires on its own background thread for
            // the write TrySaveDocument just performed -- the same watcher event a real external edit
            // would raise. Poll Update() for a bit to give that event a chance to arrive and be picked up:
            // whether or not it does, ShouldReload must see the file as unchanged and skip the reload, so
            // the document instance never changes either way.
            var deadline = DateTime.UtcNow.AddSeconds(2);
            while (DateTime.UtcNow < deadline)
            {
                panel.Update();
                Assert.Same(documentBeforeSave, panel.CurrentDocument);
                Thread.Sleep(20);
            }
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void LoadAsset_ShowsAScreenWithoutAWindowRoot_AndSaysTheGameCannotOpenIt()
    {
        string tempDirectory = CreateTempDirectory();
        string assetPath = Path.Combine(tempDirectory, "Popup.uiscreen");
        string xamlPath = Path.Combine(tempDirectory, "Popup.xaml");

        try
        {
            File.WriteAllText(xamlPath, """
<Border xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core">
  <TextBlock Name="Label" Text="Hello" />
</Border>
""");
            File.WriteAllText(assetPath, "{}");
            var asset = new UIScreenAsset { Name = "Popup", FileName = "Popup.uiscreen", SourceXamlFile = xamlPath };
            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            var window = new MGWindow(desktop, 0, 0, 400, 300);
            desktop.Windows.Add(window);
            var panel = new UIScreenPreviewPanel(window);

            panel.LoadAsset(asset, assetPath);

            Assert.NotNull(panel.ShownPreviewWindowForTests);
            Assert.Contains("Border", panel.StatusTextForTests);
            Assert.Contains("Window", panel.StatusTextForTests);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void LoadAsset_SaysNothingAboutTheRoot_ForATypeOfWindow()
    {
        string tempDirectory = CreateTempDirectory();
        string assetPath = Path.Combine(tempDirectory, "Tip.uiscreen");
        string xamlPath = Path.Combine(tempDirectory, "Tip.xaml");

        try
        {
            // A ToolTip is a Window: the game loads it as a screen.
            File.WriteAllText(xamlPath, """
<ToolTip xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core">
  <TextBlock Name="Label" Text="Hello" />
</ToolTip>
""");
            File.WriteAllText(assetPath, "{}");
            var asset = new UIScreenAsset { Name = "Tip", FileName = "Tip.uiscreen", SourceXamlFile = xamlPath };
            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            var window = new MGWindow(desktop, 0, 0, 400, 300);
            desktop.Windows.Add(window);
            var panel = new UIScreenPreviewPanel(window);

            panel.LoadAsset(asset, assetPath);

            Assert.DoesNotContain("The root is", panel.StatusTextForTests);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void LoadAsset_WarnsOfAnAbsoluteXamlPath()
    {
        string tempDirectory = CreateTempDirectory();
        string assetPath = Path.Combine(tempDirectory, "Absolute.uiscreen");
        string xamlPath = Path.Combine(tempDirectory, "Absolute.xaml");
        var logger = new WarningLogger();
        Logs.AddLogger(logger);

        try
        {
            File.WriteAllText(xamlPath, """
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core">
  <TextBlock Name="Label" Text="Hello" />
</Window>
""");
            File.WriteAllText(assetPath, "{}");
            var asset = new UIScreenAsset { Name = "Absolute", FileName = "Absolute.uiscreen", SourceXamlFile = xamlPath };
            var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
            var window = new MGWindow(desktop, 0, 0, 400, 300);
            desktop.Windows.Add(window);
            var panel = new UIScreenPreviewPanel(window);

            panel.LoadAsset(asset, assetPath);

            Assert.NotNull(panel.CurrentDocument);
            string warning = Assert.Single(logger.Warnings, message => message.Contains(tempDirectory));
            Assert.Contains("by an absolute path", warning);
            Assert.Contains(xamlPath, warning);
        }
        finally
        {
            Logs.RemoveLogger(logger);
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    private sealed class WarningLogger : ILogger
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Enqueue(msg);
        public void WriteError(string msg) { }
    }

    // ── a change made by another program ────────────────────────────────────

    [Theory]
    [InlineData(1, 1, false, 0, "None")]
    [InlineData(2, 1, false, 0, "Reload")]
    [InlineData(2, 1, true, 0, "KeepAndWarn")]
    [InlineData(2, 1, true, 2, "Keep")]
    [InlineData(3, 1, true, 2, "KeepAndWarn")]
    [InlineData(0, 1, false, 0, "Keep")]
    [InlineData(0, 1, true, 0, "Keep")]
    public void DecideExternalChange_KeepsAModifiedScreen_AndAnnouncesEachVersionOnce(
        int onDisk, int loaded, bool isModified, int announced, string expected)
    {
        // 0 stands for a file that could not be read, or for nothing announced yet.
        static byte[] Bytes(int value) => value == 0 ? null : new[] { (byte)value };

        var change = UIScreenPreviewPanel.DecideExternalChange(
            Bytes(onDisk), Bytes(loaded), Bytes(7), Bytes(7), isModified, Bytes(announced), announced == 0 ? null : Bytes(7));

        Assert.Equal(expected, change.ToString());
    }

    [Fact]
    public void ReloadFromDisk_OfAModifiedScreen_KeepsTheEdits_AndAnnouncesTheChangeOnce()
    {
        var (panel, _, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            var document = panel.CurrentDocument!;
            var announced = new List<string>();
            panel.ExternalChangeKept += announced.Add;
            panel.IsModifiedSource = () => true;
            File.WriteAllText(panel.LoadedSourceXamlPath, FixedWindowXaml.Replace("Hello", "Outside"));

            panel.ReloadFromDisk("test");
            panel.ReloadFromDisk("test");

            Assert.Same(document, panel.CurrentDocument);
            Assert.Single(announced);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void ReloadFromDisk_OfAnUnmodifiedScreen_TakesTheFile()
    {
        var (panel, _, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            var document = panel.CurrentDocument!;
            int reloads = 0;
            panel.ReloadedFromDisk += () => reloads++;
            File.WriteAllText(panel.LoadedSourceXamlPath, FixedWindowXaml.Replace("Hello", "Outside"));

            panel.ReloadFromDisk("test");

            Assert.NotSame(document, panel.CurrentDocument);
            Assert.Equal(1, reloads);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void LoadAsset_OfAScreenAlreadyShown_SaysItsNodesWereReplaced_SoTheHistoryIsForgotten()
    {
        var (panel, assetPath, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            var document = panel.CurrentDocument!;
            int reloads = 0;
            panel.ReloadedFromDisk += () => reloads++;

            // What GameEditor does when an open, unmodified screen is opened again.
            var asset = new UIScreenAsset { Name = "FixedScreen", FileName = "FixedScreen.uiscreen", SourceXamlFile = panel.LoadedSourceXamlPath };
            panel.LoadAsset(asset, assetPath);

            Assert.NotSame(document, panel.CurrentDocument);
            Assert.Equal(1, reloads);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void ReloadFromDisk_OfAFileThatCannotBeParsed_KeepsTheDocument()
    {
        var (panel, _, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            var document = panel.CurrentDocument!;
            File.WriteAllText(panel.LoadedSourceXamlPath, "<Window");

            panel.ReloadFromDisk("test");

            Assert.Same(document, panel.CurrentDocument);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Theory]
    [InlineData(1, 1, 0, false)]
    [InlineData(2, 1, 0, true)]
    [InlineData(2, 1, 2, false)]
    [InlineData(3, 1, 2, true)]
    [InlineData(0, 1, 0, false)]
    public void IsExternalConflict_ComparesBothFiles_WithWhatWasLoadedOrAccepted(int onDisk, int loaded, int accepted, bool expected)
    {
        // 0 stands for a file that is not there, or for nothing accepted.
        static byte[] Bytes(int value) => value == 0 ? null : new[] { (byte)value };

        Assert.Equal(expected, UIScreenPreviewPanel.IsExternalConflict(
            Bytes(onDisk), Bytes(loaded), Bytes(7), Bytes(7), Bytes(accepted), null));
        Assert.Equal(expected, UIScreenPreviewPanel.IsExternalConflict(
            Bytes(7), Bytes(7), Bytes(onDisk), Bytes(loaded), null, Bytes(accepted)));
    }

    [Fact]
    public void TrySaveDocument_AfterAnExternalChange_WritesOnlyOnceThatVersionIsAccepted()
    {
        var (panel, _, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            panel.CurrentDocument!.Root!.Children[0].SetProperty("Text", "Mine");
            string xamlPath = panel.LoadedSourceXamlPath;
            string outside = FixedWindowXaml.Replace("Hello", "Outside");
            File.WriteAllText(xamlPath, outside);

            Assert.False(panel.TrySaveDocument(out string error));
            Assert.Contains("FixedScreen.xaml", error);
            Assert.Equal(outside, File.ReadAllText(xamlPath));

            // The file changes while the question about "Outside" is on screen.
            var asked = panel.ReadExternalVersion();
            File.WriteAllText(xamlPath, FixedWindowXaml.Replace("Hello", "Outside again"));
            panel.AcceptExternalVersion(asked);
            Assert.False(panel.TrySaveDocument(out _));

            panel.AcceptExternalVersion(panel.ReadExternalVersion());
            Assert.True(panel.TrySaveDocument(out error), error);
            Assert.Contains("Mine", File.ReadAllText(xamlPath));
            Assert.True(panel.TrySaveDocument(out error), error);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void TrySaveDocument_WhenTheFileCannotBeRead_WritesNothing()
    {
        var (panel, _, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            panel.CurrentDocument!.Root!.Children[0].SetProperty("Text", "Mine");
            string xamlPath = panel.LoadedSourceXamlPath;
            string outside = FixedWindowXaml.Replace("Hello", "Outside");
            File.WriteAllText(xamlPath, outside);

            // Held so that another open can write the file but not read it.
            using (new FileStream(xamlPath, FileMode.Open, FileAccess.Read, FileShare.Write))
            {
                Assert.False(panel.TrySaveDocument(out string error));
                Assert.Contains("cannot be read", error);
            }

            Assert.Equal(outside, File.ReadAllText(xamlPath));
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void OverwriteQuestion_AnsweredNo_CancelsTheCloseThatNeededTheSave()
    {
        var (panel, _, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            panel.CurrentDocument!.Root!.Children[0].SetProperty("Text", "Mine");
            string outside = FixedWindowXaml.Replace("Hello", "Outside");
            File.WriteAllText(panel.LoadedSourceXamlPath, outside);
            ModifiedScreenCloseDecision.Result? result = null;

            ScreenOverwriteQuestions.Run(new[] { "screen" }, _ => panel.HasExternalConflict(),
                (_, answered) => answered(false),
                () => result = ModifiedScreenCloseDecision.ApplyAnswer(ModifiedScreenCloseDecision.Answer.Yes,
                    () => panel.TrySaveDocument(out _)));

            Assert.False(result!.Value.ShouldProceed);
            Assert.True(result.Value.SaveAttempted);
            Assert.Equal(outside, File.ReadAllText(panel.LoadedSourceXamlPath));
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void ExternalChange_NamesTheFilesThatChanged(bool changeXaml, bool changeAsset)
    {
        var (panel, assetPath, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            panel.IsModifiedSource = () => true;
            string warning = string.Empty;
            panel.ExternalChangeKept += message => warning = message;
            if (changeXaml)
            {
                File.AppendAllText(panel.LoadedSourceXamlPath, "\n");
            }

            if (changeAsset)
            {
                File.AppendAllText(assetPath, "\n");
            }

            panel.ReloadFromDisk("test");
            string question = panel.DescribeChangedFiles(panel.ReadExternalVersion());

            foreach (string text in new[] { question, warning })
            {
                Assert.Equal(changeXaml, text.Contains("FixedScreen.xaml"));
                Assert.Equal(changeAsset, text.Contains(Path.GetFileName(assetPath)));
            }
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void ExternalChange_ComingBackAfterASave_IsAnnouncedAgain()
    {
        var (panel, _, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            panel.IsModifiedSource = () => true;
            int warnings = 0;
            panel.ExternalChangeKept += _ => warnings++;
            panel.CurrentDocument!.Root!.Children[0].SetProperty("Text", "Mine");
            string outside = FixedWindowXaml.Replace("Hello", "Outside");

            File.WriteAllText(panel.LoadedSourceXamlPath, outside);
            panel.ReloadFromDisk("test");
            panel.AcceptExternalVersion(panel.ReadExternalVersion());
            Assert.True(panel.TrySaveDocument(out string error), error);
            File.WriteAllText(panel.LoadedSourceXamlPath, outside);
            panel.ReloadFromDisk("test");

            Assert.Equal(2, warnings);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    // ── a preview that fails does not own the document ──────────────────────

    [Fact]
    public void LoadDocumentDirectly_WhenThePreviewFails_KeepsTheDocument_AndItSaves()
    {
        var (panel, _, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            var document = panel.CurrentDocument!;
            document.Root!.SetProperty("Width", "not-a-number");

            panel.LoadDocumentDirectly(document);

            Assert.Same(document, panel.CurrentDocument);
            Assert.True(panel.TrySaveDocument(out string errorMessage), errorMessage);
            Assert.Contains("not-a-number", File.ReadAllText(panel.LoadedSourceXamlPath));
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void LoadAsset_WhenOnlyThePreviewFails_KeepsTheParsedDocument()
    {
        var (panel, assetPath, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            string xamlPath = panel.LoadedSourceXamlPath;
            File.WriteAllText(xamlPath, FixedWindowXaml.Replace("Width=\"368\"", "Width=\"not-a-number\""));
            var asset = new UIScreenAsset { Name = "FixedScreen", FileName = "FixedScreen.uiscreen", SourceXamlFile = xamlPath };

            panel.LoadAsset(asset, assetPath);

            Assert.NotNull(panel.CurrentDocument);
            Assert.True(panel.TrySaveDocument(out string errorMessage), errorMessage);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void TrySaveDocument_WithoutRootNode_ReportsAFailureWithoutThrowing()
    {
        var (panel, _, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            panel.CurrentDocument!.ClearRoot();

            Assert.False(panel.TrySaveDocument(out string errorMessage));

            Assert.Contains(panel.LoadedSourceXamlPath, errorMessage);
            Assert.Equal(FixedWindowXaml, File.ReadAllText(panel.LoadedSourceXamlPath));
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    // ── ADR-0277: resolution, design scale and zoom of the preview ──────────

    private const string FixedWindowXaml = """
<?xml version="1.0" encoding="utf-8"?>
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="368" Height="240" WindowStyle="None">
  <TextBlock Name="Label" Text="Hello" />
</Window>
""";

    private static (UIScreenPreviewPanel Panel, string AssetPath, string TempDirectory) LoadFixedWindowScreen(
        int previewWidth, int previewHeight, CasaEngine.Framework.Configuration.Project.VirtualResolutionSettings virtualResolution)
    {
        string tempDirectory = CreateTempDirectory();
        string assetPath = Path.Combine(tempDirectory, "FixedScreen.uiscreen");
        string xamlPath = Path.Combine(tempDirectory, "FixedScreen.xaml");
        File.WriteAllText(xamlPath, FixedWindowXaml);
        File.WriteAllText(assetPath, $$"""
{
  "id": "{{Guid.NewGuid()}}",
  "name": "FixedScreen",
  "source_xaml_file": {{System.Text.Json.JsonSerializer.Serialize(xamlPath)}},
  "theme_name": "",
  "preview_resolution": { "x": {{previewWidth}}, "y": {{previewHeight}} },
  "resource_files": []
}
""");

        var asset = new UIScreenAsset
        {
            Name = "FixedScreen",
            FileName = "FixedScreen.uiscreen",
            SourceXamlFile = xamlPath,
            PreviewResolution = new Microsoft.Xna.Framework.Point(previewWidth, previewHeight),
        };

        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 400, 300);
        desktop.Windows.Add(window);

        var panel = new UIScreenPreviewPanel(window) { VirtualResolutionSource = () => virtualResolution };
        panel.LoadAsset(asset, assetPath);
        return (panel, assetPath, tempDirectory);
    }

    private static CasaEngine.Framework.Configuration.Project.VirtualResolutionSettings ScaleUIDesign()
        => new() { Width = 364, Height = 240, ScaleUI = true };

    [Fact]
    public void LoadAsset_StartsAtTheAssetPreviewResolution()
    {
        var (panel, _, tempDirectory) = LoadFixedWindowScreen(368, 240, ScaleUIDesign());
        try
        {
            Assert.NotNull(panel.CurrentDocument);
            Assert.Equal(new Microsoft.Xna.Framework.Point(368, 240), panel.PreviewResolution);
            Assert.Equal(1, panel.Layout.DesignScale);
            Assert.Equal(368, panel.Layout.FrameWidth);
            Assert.Equal(240, panel.Layout.FrameHeight);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void SetPreviewResolution_WindowRoot_AppliesTheDesignScaleWithoutRebuildingOrWritingTheAsset()
    {
        var (panel, assetPath, tempDirectory) = LoadFixedWindowScreen(368, 240, ScaleUIDesign());
        try
        {
            var documentBefore = panel.CurrentDocument;
            var assetBytesBefore = File.ReadAllBytes(assetPath);

            panel.SetPreviewResolutionForTests(1920, 1080);

            Assert.Equal(new Microsoft.Xna.Framework.Point(1920, 1080), panel.PreviewResolution);
            Assert.Equal(4, panel.Layout.DesignScale);
            Assert.Equal(1920, panel.Layout.FrameWidth);
            Assert.Equal(1080, panel.Layout.FrameHeight);
            Assert.Equal(480, panel.Layout.ScreenWidth);
            Assert.Same(documentBefore, panel.CurrentDocument);
            Assert.Equal(assetBytesBefore, File.ReadAllBytes(assetPath));

            panel.SetPreviewResolutionForTests(375, 667);

            Assert.Equal(1, panel.Layout.DesignScale);
            Assert.Equal(375, panel.Layout.FrameWidth);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void SetPreviewResolution_WithoutScaleUI_KeepsScaleOne()
    {
        var (panel, _, tempDirectory) = LoadFixedWindowScreen(368, 240, null);
        try
        {
            panel.SetPreviewResolutionForTests(1920, 1080);

            Assert.Equal(1, panel.Layout.DesignScale);
            Assert.Equal(1920, panel.Layout.FrameWidth);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void SetZoom_ScalesTheFrameAndTheDrawnScreen()
    {
        var (panel, _, tempDirectory) = LoadFixedWindowScreen(1920, 1080, ScaleUIDesign());
        try
        {
            panel.SetZoomForTests(0.5f);

            Assert.Equal(960, panel.Layout.FrameWidth);
            Assert.Equal(540, panel.Layout.FrameHeight);
            Assert.Equal(2f, panel.Layout.DrawScale);
            Assert.Equal(new Microsoft.Xna.Framework.Point(1920, 1080), panel.PreviewResolution);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    private sealed record BoxScreen(
        UIScreenPreviewPanel Panel,
        MGDesktop Desktop,
        HeadlessUiTestHarness.HeadlessRuntime Runtime,
        CasaEngine.EditorServices.ScreenEditor.DocumentModel.DocumentNodeId BoxId,
        string TempDirectory);

    /// <summary>A fixed Window of <paramref name="windowWidth"/> by <paramref name="windowHeight"/> with a 40x20 box at
    /// the given margin, loaded in a panel hosted in a large editor window and laid out.</summary>
    private static BoxScreen LoadBoxScreen(int windowWidth, int windowHeight, int marginLeft, int marginTop,
        int previewWidth, int previewHeight, CasaEngine.Framework.Configuration.Project.VirtualResolutionSettings virtualResolution)
    {
        string tempDirectory = CreateTempDirectory();
        string assetPath = Path.Combine(tempDirectory, "BoxScreen.uiscreen");
        string xamlPath = Path.Combine(tempDirectory, "BoxScreen.xaml");
        File.WriteAllText(xamlPath, $"""
<?xml version="1.0" encoding="utf-8"?>
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="0" Top="0" Width="{windowWidth}" Height="{windowHeight}" WindowStyle="None" Padding="0">
  <Border Name="Box" Width="40" Height="20" Margin="{marginLeft},{marginTop},0,0" HorizontalAlignment="Left" VerticalAlignment="Top" />
</Window>
""");
        File.WriteAllText(assetPath, "{}");
        var asset = new UIScreenAsset
        {
            Name = "BoxScreen",
            FileName = "BoxScreen.uiscreen",
            SourceXamlFile = xamlPath,
            PreviewResolution = new Microsoft.Xna.Framework.Point(previewWidth, previewHeight),
        };

        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop(3000, 2000);
        var window = new MGWindow(desktop, 0, 0, 3000, 2000);
        desktop.Windows.Add(window);
        var panel = new UIScreenPreviewPanel(window) { VirtualResolutionSource = () => virtualResolution };
        window.SetContent(panel.CreateContent());
        panel.LoadAsset(asset, assetPath);
        var screen = new BoxScreen(panel, desktop, runtime, panel.CurrentDocument!.Root!.Children[0].Id, tempDirectory);
        Settle(screen);
        return screen;
    }

    private static int _frameTime;

    private static void Settle(BoxScreen screen)
    {
        HeadlessUiTestHarness.AdvanceFrame(screen.Runtime, screen.Desktop, _frameTime += 16);
        HeadlessUiTestHarness.AdvanceFrame(screen.Runtime, screen.Desktop, _frameTime += 16);
    }

    /// <summary>Where the box's top-left corner is, relative to the pivot of the screen scale.</summary>
    private static Microsoft.Xna.Framework.Point BoxOffsetFromPivot(BoxScreen screen)
    {
        var bounds = screen.Panel.GetElementBounds(screen.BoxId);
        Assert.NotNull(bounds);
        return bounds!.Value.Location - screen.Panel.ScreenPivotForTests;
    }

    [Fact]
    public void GetElementBounds_FollowsTheDesignScale_AndDesignSizeStaysUnscaled()
    {
        var screen = LoadBoxScreen(368, 240, 10, 6, 368, 240, ScaleUIDesign());
        try
        {
            var panel = screen.Panel;
            var pivotAtOne = panel.ScreenPivotForTests;
            var boundsAtOne = panel.GetElementBounds(screen.BoxId)!.Value;
            var offsetAtOne = BoxOffsetFromPivot(screen);
            Assert.Equal(40, boundsAtOne.Width);
            Assert.Equal(20, boundsAtOne.Height);
            Assert.InRange(offsetAtOne.X, 10, 20);
            Assert.InRange(offsetAtOne.Y, 6, 16);

            panel.SetPreviewResolutionForTests(1920, 1080);
            Settle(screen);

            var boundsAtFour = panel.GetElementBounds(screen.BoxId)!.Value;
            Assert.Equal(pivotAtOne, panel.ScreenPivotForTests);
            Assert.Equal(160, boundsAtFour.Width);
            Assert.Equal(80, boundsAtFour.Height);
            Assert.Equal(new Microsoft.Xna.Framework.Point(offsetAtOne.X * 4, offsetAtOne.Y * 4), BoxOffsetFromPivot(screen));
            Assert.Equal(new Microsoft.Xna.Framework.Point(40, 20), panel.GetElementDesignSize(screen.BoxId));
        }
        finally
        {
            Directory.Delete(screen.TempDirectory, recursive: true);
        }
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(0.25f)]
    public void Zoom_BelowOne_KeepsTheWholeScreenLaidOut_AndBoundsFollowTheScale(float zoom)
    {
        // No ScaleUI: k = 1, so the draw scale is the zoom, below 1. The box is near the bottom-right corner of the screen.
        var screen = LoadBoxScreen(1280, 720, 1000, 600, 1280, 720, null);
        try
        {
            var panel = screen.Panel;
            var offsetAtOne = BoxOffsetFromPivot(screen);

            panel.SetZoomForTests(zoom);
            Settle(screen);

            Assert.Equal(new Microsoft.Xna.Framework.Point(1280, 720), panel.ScreenCanvasLayoutBoundsForTests.Size);
            Assert.Equal((int)(1280 * zoom), panel.Layout.FrameWidth);
            var bounds = panel.GetElementBounds(screen.BoxId)!.Value;
            Assert.Equal((int)(40 * zoom), bounds.Width);
            Assert.Equal((int)(20 * zoom), bounds.Height);
            Assert.Equal(new Microsoft.Xna.Framework.Point((int)(offsetAtOne.X * zoom), (int)(offsetAtOne.Y * zoom)), BoxOffsetFromPivot(screen));
        }
        finally
        {
            Directory.Delete(screen.TempDirectory, recursive: true);
        }
    }

    // ADR-0278: a screen that fills the view is previewed as the game shows it in a window of the preview resolution.
    private static BoxScreen LoadFillViewScreen(bool fillView, int previewWidth, int previewHeight)
    {
        string tempDirectory = CreateTempDirectory();
        string assetPath = Path.Combine(tempDirectory, "FillScreen.uiscreen");
        string xamlPath = Path.Combine(tempDirectory, "FillScreen.xaml");
        File.WriteAllText(xamlPath, """
<?xml version="1.0" encoding="utf-8"?>
<Window xmlns="clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core" Left="7" Top="5" Width="100" Height="60" WindowStyle="None" Padding="0" BorderThickness="0" MaxWidth="100">
  <Canvas>
    <Border Name="Box" Width="40" Height="20" CanvasRight="0" CanvasBottom="0" BorderThickness="0" />
  </Canvas>
</Window>
""");
        File.WriteAllText(assetPath, "{}");
        var asset = new UIScreenAsset
        {
            Name = "FillScreen",
            FileName = "FillScreen.uiscreen",
            SourceXamlFile = xamlPath,
            PreviewResolution = new Microsoft.Xna.Framework.Point(previewWidth, previewHeight),
            FillView = fillView,
        };

        var (desktop, runtime) = HeadlessUiTestHarness.NewDesktop(3000, 2000);
        var window = new MGWindow(desktop, 0, 0, 3000, 2000);
        desktop.Windows.Add(window);
        var design = new CasaEngine.Framework.Configuration.Project.VirtualResolutionSettings { Width = 320, Height = 180, ScaleUI = true };
        var panel = new UIScreenPreviewPanel(window) { VirtualResolutionSource = () => design };
        window.SetContent(panel.CreateContent());
        panel.LoadAsset(asset, assetPath);
        var screen = new BoxScreen(panel, desktop, runtime, panel.CurrentDocument!.Root!.Children[0].Children[0].Id, tempDirectory);
        Settle(screen);
        return screen;
    }

    [Theory]
    [InlineData(960, 540, 3, 320, 180)]
    [InlineData(1280, 720, 4, 320, 180)]
    [InlineData(1000, 600, 3, 333, 200)]
    [InlineData(375, 667, 1, 375, 667)]
    public void FillView_TheRootWindowTakesTheViewOfThePreviewResolution_AndAnAnchoredBoxSitsInItsCorner(
        int previewWidth, int previewHeight, int scale, int designWidth, int designHeight)
    {
        var screen = LoadFillViewScreen(true, previewWidth, previewHeight);
        try
        {
            var window = screen.Panel.ShownPreviewWindowForTests;
            Assert.Equal(scale, screen.Panel.Layout.DesignScale);
            Assert.Equal(designWidth, window.WindowWidth);
            Assert.Equal(designHeight, window.WindowHeight);
            Assert.Equal(
                new Microsoft.Xna.Framework.Point((designWidth - 40) * scale, (designHeight - 20) * scale),
                BoxOffsetFromPivot(screen));
        }
        finally
        {
            Directory.Delete(screen.TempDirectory, recursive: true);
        }
    }

    [Fact]
    public void FillView_FollowsAChangeOfPreviewResolution()
    {
        var screen = LoadFillViewScreen(true, 960, 540);
        try
        {
            screen.Panel.SetPreviewResolutionForTests(1000, 600);
            Settle(screen);

            var window = screen.Panel.ShownPreviewWindowForTests;
            Assert.Equal(new Microsoft.Xna.Framework.Point(333, 200), new Microsoft.Xna.Framework.Point(window.WindowWidth, window.WindowHeight));
            Assert.Equal(new Microsoft.Xna.Framework.Point(293 * 3, 180 * 3), BoxOffsetFromPivot(screen));
        }
        finally
        {
            Directory.Delete(screen.TempDirectory, recursive: true);
        }
    }

    [Fact]
    public void WithoutFillView_TheRootWindowKeepsItsXamlSize()
    {
        var screen = LoadFillViewScreen(false, 1280, 720);
        try
        {
            var window = screen.Panel.ShownPreviewWindowForTests;
            Assert.Equal(100, window.WindowWidth);
            Assert.Equal(60, window.WindowHeight);
        }
        finally
        {
            Directory.Delete(screen.TempDirectory, recursive: true);
        }
    }

    // ADR-0279: the preview holds the bitmap fonts a screen declares, as the game does.
    private sealed class FontLedger
    {
        public readonly List<string> Events = new();
        public readonly Dictionary<string, int> Holders = new();

        public CasaEngine.EditorServices.ScreenEditor.Preview.UIScreenPreviewFonts NewFonts()
            => new(name => name == "missing" ? throw new InvalidOperationException($"No bitmap font asset '{name}' is registered in this project.") : NameToId(name), Acquire);

        private static Guid NameToId(string name) => new(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(name)));

        private IDisposable Acquire(Guid id)
        {
            string key = id.ToString();
            Holders[key] = Holders.GetValueOrDefault(key) + 1;
            Events.Add("hold");
            return new Release(() => { Holders[key]--; Events.Add("release"); });
        }

        public int HoldersOf(string name) => Holders.GetValueOrDefault(NameToId(name).ToString());

        private sealed class Release(Action onRelease) : IDisposable
        {
            private Action _onRelease = onRelease;

            public void Dispose()
            {
                _onRelease?.Invoke();
                _onRelease = null;
            }
        }
    }

    private static (UIScreenPreviewPanel Panel, string TempDirectory) LoadScreenWithFonts(FontLedger ledger, params string[][] fontsPerLoad)
    {
        string tempDirectory = CreateTempDirectory();
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 400, 300);
        desktop.Windows.Add(window);
        var panel = new UIScreenPreviewPanel(window) { VirtualResolutionSource = () => null, PreviewFonts = ledger.NewFonts() };

        for (int i = 0; i < fontsPerLoad.Length; i++)
        {
            string assetPath = Path.Combine(tempDirectory, $"FontScreen{i}.uiscreen");
            string xamlPath = Path.Combine(tempDirectory, $"FontScreen{i}.xaml");
            File.WriteAllText(xamlPath, FixedWindowXaml);
            File.WriteAllText(assetPath, "{}");
            var asset = new UIScreenAsset
            {
                Name = $"FontScreen{i}",
                FileName = $"FontScreen{i}.uiscreen",
                SourceXamlFile = xamlPath,
                PreviewResolution = new Microsoft.Xna.Framework.Point(320, 180),
            };
            asset.Fonts.AddRange(fontsPerLoad[i]);
            panel.LoadAsset(asset, assetPath);
        }

        return (panel, tempDirectory);
    }

    [Fact]
    public void LoadAsset_HoldsTheFontsTheScreenDeclares()
    {
        var ledger = new FontLedger();
        var (panel, tempDirectory) = LoadScreenWithFonts(ledger, new[] { "pixel-a", "pixel-b" });
        try
        {
            Assert.Equal(1, ledger.HoldersOf("pixel-a"));
            Assert.Equal(1, ledger.HoldersOf("pixel-b"));
            Assert.NotNull(panel.CurrentDocument);
            Assert.DoesNotContain("Fonts:", panel.StatusTextForTests);
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void LoadAsset_OfAnotherScreen_GivesTheFormerFontsBack_AndClosingGivesTheRestBack()
    {
        var ledger = new FontLedger();
        var (panel, tempDirectory) = LoadScreenWithFonts(ledger, new[] { "pixel-a", "pixel-b" }, new[] { "pixel-b" });
        try
        {
            Assert.Equal(0, ledger.HoldersOf("pixel-a"));
            Assert.Equal(1, ledger.HoldersOf("pixel-b"));

            panel.ReleaseFonts();

            Assert.Equal(0, ledger.HoldersOf("pixel-b"));
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void AFontThatCannotBeHeld_IsOnTheStatusLine_AndThePreviewIsStillBuilt()
    {
        var ledger = new FontLedger();
        var (panel, tempDirectory) = LoadScreenWithFonts(ledger, new[] { "missing", "pixel-a" });
        try
        {
            Assert.NotNull(panel.CurrentDocument);
            Assert.NotNull(panel.ShownPreviewWindowForTests);
            Assert.Contains("Fonts:", panel.StatusTextForTests);
            Assert.Contains("missing", panel.StatusTextForTests);
            Assert.Equal(1, ledger.HoldersOf("pixel-a"));
        }
        finally
        {
            Directory.Delete(tempDirectory, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
