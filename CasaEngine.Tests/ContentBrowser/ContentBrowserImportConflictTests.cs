using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using MGUI.Core.UI;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>The question asked before a model that is already in the folder is imported again (D8 of add-model-reimport).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class ContentBrowserImportConflictTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "CasaEngineImportConflict", Guid.NewGuid().ToString("N"));
    private readonly string _source;
    private readonly string _project;
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
    private readonly FileOperationService _service = new();
    private readonly List<string> _errors = new();
    private readonly ContentBrowserViewTestHarness _harness = ContentBrowserViewTestHarness.Create(640, 480);
    private readonly EditorMessageBoxes _messageBoxes;
    private readonly ContentBrowserPanel _panel;
    private readonly List<string[]> _imports = new();
    private readonly List<string> _reimports = new();
    private int _clock;
    private bool _playing;

    public ContentBrowserImportConflictTests()
    {
        _source = Directory.CreateDirectory(Path.Combine(_root, "source")).FullName;
        _project = Directory.CreateDirectory(Path.Combine(_root, "project")).FullName;
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
        _service.SetRoot(FileSystemScanner.ScanDirectory(_project));
        _service.ErrorOccurred += _errors.Add;
        Assert.True(_service.TryImportOperation(new[] { WriteSource("crate", 1), WriteSource("barrel", 1) }, _project, out _),
            string.Join("|", _errors));

        _messageBoxes = new EditorMessageBoxes(_harness.Desktop);
        // The constructor needs the editor; the question only needs these two.
        _panel = (ContentBrowserPanel)RuntimeHelpers.GetUninitializedObject(typeof(ContentBrowserPanel));
        typeof(ContentBrowserPanel).GetField("_messageBoxes", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(_panel, _messageBoxes);
        _panel.ReimportHost = Host();
    }

    public void Dispose()
    {
        _service.Dispose();
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_root, true);
    }

    [Fact]
    public void Replace_ReimportsTheModel_AndCreatesNoSecondOne()
    {
        string dropped = WriteSource("crate", 3);
        byte[] before = File.ReadAllBytes(Full("crate.staticModel"));

        Import(dropped);
        Press("Replace");

        Assert.Empty(_imports);
        Assert.Equal(dropped, Assert.Single(_reimports));
        Assert.NotEqual(before, File.ReadAllBytes(Full("crate.staticModel")));
        Assert.False(File.Exists(Full("crate (1).obj")));
        Assert.Equal(dropped, ImportSourceStore.FindOriginalPath(_project, AssetCatalog.GetByFileName("crate.obj")!.Id));
    }

    // Windows takes CRATE.OBJ for crate.obj: the import would not write beside it, the question has to come.
    [Fact]
    public void AnotherCaseOfTheName_AsksToo_AndReplaceReimports()
    {
        string lower = WriteSource("crate", 3);
        string dropped = Path.Combine(Path.GetDirectoryName(lower)!, "CRATE.OBJ");
        File.Move(lower, lower + ".tmp");
        File.Move(lower + ".tmp", dropped);
        byte[] before = File.ReadAllBytes(Full("crate.staticModel"));

        Import(dropped);
        Press("Replace");

        Assert.Empty(_imports);
        Assert.Equal(dropped, Assert.Single(_reimports));
        Assert.NotEqual(before, File.ReadAllBytes(Full("crate.staticModel")));
        Assert.Equal(new[] { "crate.obj" }, Directory.EnumerateFiles(_project, "crate*.obj").Select(Path.GetFileName));
    }

    [Fact]
    public void TwoFilesOfTheSameName_AreBothNamed_AndReplaceIsRefusedForThatName()
    {
        string first = WriteSource("crate", 3);
        string second = Path.Combine(Path.GetDirectoryName(first)!, "other folder", "CRATE.obj");
        Directory.CreateDirectory(Path.GetDirectoryName(second)!);
        File.Copy(first, second);
        string barrel = WriteSource("barrel", 3);
        byte[] before = File.ReadAllBytes(Full("crate.staticModel"));

        Import(first, second, barrel);

        Assert.Contains(first, OpenText());
        Assert.Contains(second, OpenText());
        Press("Replace");
        Assert.Equal(barrel, Assert.Single(_reimports));
        Assert.Empty(_imports);
        Assert.Equal(before, File.ReadAllBytes(Full("crate.staticModel")));
        string refusal = OpenText();
        Assert.Contains(first, refusal);
        Assert.Contains(second, refusal);
        Press("OK");
    }

    [Fact]
    public void Replace_WithTheCopyOfTheProject_KeepsTheRememberedFile()
    {
        Guid source = AssetCatalog.GetByFileName("crate.obj")!.Id;
        string? remembered = ImportSourceStore.FindOriginalPath(_project, source);
        Assert.NotNull(remembered);

        Import(Full("crate.obj"));
        Press("Replace");

        Assert.Equal(Full("crate.obj"), Assert.Single(_reimports));
        Assert.Equal(remembered, ImportSourceStore.FindOriginalPath(_project, source));
    }

    [Fact]
    public void Enter_AnswersKeepBoth_WhichImportsASecondModel()
    {
        string dropped = WriteSource("crate", 3);
        byte[] before = File.ReadAllBytes(Full("crate.staticModel"));

        Import(dropped);
        PressKey(Keys.Enter);

        Assert.Equal(new[] { dropped }, Assert.Single(_imports));
        Assert.Empty(_reimports);
        Assert.Equal(before, File.ReadAllBytes(Full("crate.staticModel")));
        Assert.True(File.Exists(Full("crate (1).staticModel")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CancelAndEscape_ChangeNothing(bool escape)
    {
        string other = WriteSource("other", 1);
        string dropped = WriteSource("crate", 3);
        var before = Snapshot();

        Import(dropped, other);
        if (escape)
        {
            PressKey(Keys.Escape);
        }
        else
        {
            Press("Cancel");
        }

        Assert.False(_messageBoxes.HasPendingOrOpen);
        Assert.Empty(_imports);
        Assert.Empty(_reimports);
        Assert.Equal(before, Snapshot());
    }

    [Theory]
    [InlineData("Replace")]
    [InlineData("Keep Both")]
    public void ThreeFilesWithTwoInConflict_AskOneQuestionThatListsThem(string answer)
    {
        string crate = WriteSource("crate", 3);
        string barrel = WriteSource("barrel", 3);
        string other = WriteSource("other", 1);

        Import(crate, barrel, other);

        string question = OpenText();
        Assert.Contains("crate.obj", question);
        Assert.Contains("barrel.obj", question);
        Assert.DoesNotContain("other.obj", question);
        Press(answer);
        Assert.False(_messageBoxes.HasPendingOrOpen && OpenText().Contains("Keep Both"));
        if (answer == "Replace")
        {
            Assert.Equal(new[] { other }, Assert.Single(_imports));
            Assert.Equal(new[] { crate, barrel }, _reimports);
        }
        else
        {
            Assert.Equal(new[] { crate, barrel, other }, Assert.Single(_imports));
            Assert.Empty(_reimports);
        }

        Assert.True(File.Exists(Full("other.staticModel")));
    }

    [Fact]
    public void Replace_DuringPlay_IsRefused_AndTheOtherFilesAreImported()
    {
        string dropped = WriteSource("crate", 3);
        string other = WriteSource("other", 1);
        byte[] before = File.ReadAllBytes(Full("crate.staticModel"));
        _playing = true;

        Import(dropped, other);
        Press("Replace");

        Assert.Contains("Stop Play", OpenText());
        Assert.Equal(new[] { other }, Assert.Single(_imports));
        Assert.Empty(_reimports);
        Assert.Equal(before, File.ReadAllBytes(Full("crate.staticModel")));
        Assert.False(File.Exists(Full("crate (1).obj")));
    }

    [Fact]
    public void AFileThatIsNotYetThere_IsImportedWithoutAQuestion()
    {
        string other = WriteSource("other", 1);

        Import(other);

        Assert.False(_messageBoxes.HasPendingOrOpen);
        Assert.Equal(new[] { other }, Assert.Single(_imports));
    }

    [Fact]
    public void ASourceWhoseModelIsGone_IsImportedWithoutAQuestion()
    {
        File.Delete(Full("crate.staticModel"));
        string dropped = WriteSource("crate", 3);

        Import(dropped);

        Assert.False(_messageBoxes.HasPendingOrOpen);
        Assert.Single(_imports);
    }

    [Fact]
    public void ADroppedFile_GoesThroughTheQuestion()
    {
        // « Import File... » and the drop share ImportFiles; the file dialog itself cannot be driven here.
        string dropped = WriteSource("crate", 3);
        var folder = new ContentItem(_project, true);

        typeof(ContentBrowserPanel).GetMethod("ImportExternalDroppedFiles", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(_panel, new object[] { new[] { dropped }, folder });

        Assert.Contains("crate.obj", OpenText());
        Press("Cancel");
    }

    private void Import(params string[] paths)
        => ModelImportConflicts.Import(paths, _project, Host(), _messageBoxes,
            files =>
            {
                _imports.Add(files);
                Assert.True(_service.TryImportOperation(files, _project, out _), string.Join("|", _errors));
            },
            (target, path) =>
            {
                _reimports.Add(path);
                var plan = ModelReimport.Plan(target, path, out string? error);
                Assert.True(plan != null, error);
                Assert.True(ModelReimport.TryApply(Host(), target, plan!, path, out _, out string message), message);
            });

    private ModelReimportHost Host() => new()
    {
        IsPlaySessionActive = () => _playing,
        ModifiedDocuments = () => Array.Empty<(string, string)>(),
        ReloadAssets = _ => { },
    };

    private MGElement Open()
    {
        for (int frame = 0; frame < 3; frame++)
        {
            _harness.AdvanceFrame(_clock += 16);
        }

        return Assert.IsType<MGOverlay>(_harness.Desktop.OverlayHost.ActiveOverlay);
    }

    private string OpenText()
        => string.Join("\n", Open().TraverseVisualTree<MGTextBlock>().Select(block => block.Text));

    private void Press(string label)
    {
        MGButton button = Open().TraverseVisualTree<MGButton>()
            .Single(candidate => candidate.TraverseVisualTree<MGTextBlock>().Any(block => block.Text == label));
        _clock = _harness.Click(_clock + 16, button.ActualLayoutBounds.Center);
        _harness.AdvanceFrame(_clock += 16);
    }

    private void PressKey(Keys key)
    {
        Open();
        _harness.AdvanceFrame(_clock += 16, pressedKeys: new[] { key });
        _harness.AdvanceFrame(_clock += 16);
    }

    private Dictionary<string, string> Snapshot()
        => Directory.EnumerateFiles(_project, "*", SearchOption.AllDirectories)
            .ToDictionary(path => path, path => Convert.ToBase64String(File.ReadAllBytes(path)));

    // Each source is written in its own folder, so two heights of one name can exist.
    private string WriteSource(string name, int height)
    {
        string folder = Directory.CreateDirectory(Path.Combine(_source, height.ToString())).FullName;
        string path = Path.Combine(folder, name + ".obj");
        File.WriteAllText(path, $"v 0 0 0\nv 1 0 0\nv 0 {height} 0\nf 1 2 3\n");
        return path;
    }

    private string Full(string relative) => Path.Combine(_project, relative);
}
