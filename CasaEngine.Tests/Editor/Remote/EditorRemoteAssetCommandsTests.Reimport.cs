using System.Text.Json;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Xunit;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>add-model-reimport, task 3.4: asset.reimport and the Content Browser history.</summary>
public sealed partial class EditorRemoteAssetCommandsTests
{
    [Fact]
    public void Reimport_WritesTheModel_AndSaysWhatWithIds()
    {
        using var project = new ImportedProject(this);
        project.WriteSource(3);

        JsonElement result = Ok(Call("asset.reimport", new { asset = "crate.staticModel" }));

        Assert.True(result.GetProperty("changed").GetBoolean());
        Guid modelId = AssetCatalog.GetByFileName("crate.staticModel")!.Id;
        Assert.Equal(modelId, result.GetProperty("asset_id").GetGuid());
        Assert.Contains(result.GetProperty("updated").EnumerateArray(), entry => entry.GetProperty("file").GetString() == "crate.staticModel"
            && entry.GetProperty("id").GetGuid() == modelId);
        foreach (string list in new[] { "added", "kept", "unused", "notes" })
        {
            Assert.Equal(JsonValueKind.Array, result.GetProperty(list).ValueKind);
        }

        project.AssertNoPersonalPath(result.GetRawText());
    }

    [Fact]
    public void Reimport_OfAnUnchangedSource_LeavesNoHistory()
    {
        using var project = new ImportedProject(this);

        JsonElement result = Ok(Call("asset.reimport", new { asset = "crate.obj" }));

        Assert.False(result.GetProperty("changed").GetBoolean());
        Assert.Null(_host.ReimportEntry);
    }

    [Fact]
    public void Reimport_IsUndoneAndRedoneWithTheContentBrowserContext()
    {
        using var project = new ImportedProject(this);
        byte[] before = project.Model();
        project.WriteSource(3);
        Ok(Call("asset.reimport", new { asset = "crate.staticModel" }));
        byte[] after = project.Model();

        Assert.True(Ok(Call("history.undo", new { context = "content_browser" })).GetProperty("done").GetBoolean());
        Assert.Equal(before, project.Model());
        Assert.True(Ok(Call("history.redo", new { context = "content_browser" })).GetProperty("done").GetBoolean());
        Assert.Equal(after, project.Model());
    }

    [Fact]
    public void Reimport_UndoneOrRedoneOverAnUnsavedDocument_IsNotDoneAndStaysInTheHistory()
    {
        using var project = new ImportedProject(this);
        byte[] before = project.Model();
        project.WriteSource(3);
        Ok(Call("asset.reimport", new { asset = "crate.staticModel" }));
        byte[] after = project.Model();

        AssertRefusedStep("history.undo", project, after);
        Assert.True(Ok(Call("history.undo", new { context = "content_browser" })).GetProperty("done").GetBoolean());
        Assert.Equal(before, project.Model());

        AssertRefusedStep("history.redo", project, before);
        Assert.True(Ok(Call("history.redo", new { context = "content_browser" })).GetProperty("done").GetBoolean());
        Assert.Equal(after, project.Model());
    }

    [Fact]
    public void Reimport_UndoneOverAFileChangedSince_StaysAndSaysToUseTheEditor()
    {
        using var project = new ImportedProject(this);
        project.WriteSource(3);
        Ok(Call("asset.reimport", new { asset = "crate.staticModel" }));
        File.AppendAllText(project.Full("crate.staticModel"), " ");
        byte[] saved = project.Model();

        JsonElement result = Ok(Call("history.undo", new { context = "content_browser" }));

        Assert.False(result.GetProperty("done").GetBoolean());
        string reason = result.GetProperty("reason").GetString()!;
        Assert.Contains("Use the editor", reason);
        project.AssertNoPersonalPath(reason);
        Assert.Equal(saved, project.Model());
        Assert.Equal("Reimport", EditorHistoryService.Current.GetOrCreate(EditorHistoryContext.ContentBrowser).UndoDescription);
    }

    // The step over an unsaved document is not done, says why without a path, and can be asked again once it is saved.
    private void AssertRefusedStep(string command, ImportedProject project, byte[] model)
    {
        _host.ModifiedReimportDocuments.Add(("Crate", project.Full("crate.staticModel")));

        JsonElement result = Ok(Call(command, new { context = "content_browser" }));

        Assert.False(result.GetProperty("done").GetBoolean());
        string reason = result.GetProperty("reason").GetString()!;
        Assert.Contains("'Crate'", reason);
        project.AssertNoPersonalPath(reason);
        Assert.Equal(model, project.Model());
        _host.ModifiedReimportDocuments.Clear();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reimport_DuringPlay_OrOverAnUnsavedDocument_IsRefused(bool playing)
    {
        using var project = new ImportedProject(this);
        byte[] before = project.Model();
        project.WriteSource(3);
        _host.IsPlaySessionActive = playing;
        if (!playing)
        {
            _host.ModifiedReimportDocuments.Add(("Crate", project.Full("crate.staticModel")));
        }

        RemoteError error = Call("asset.reimport", new { asset = "crate.staticModel" }).Error!;

        Assert.Equal(playing ? RemoteErrorReasons.PlayModeActive : RemoteErrorReasons.UnsavedChanges, error.Data!.Reason);
        Assert.Equal(before, project.Model());
        Assert.Null(_host.ReimportEntry);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Reimport_OfAnUnknownSource_SaysToUseTheEditor(bool forgotten)
    {
        using var project = new ImportedProject(this);
        if (forgotten)
        {
            File.Delete(ImportSourceStore.GetLocalPath(project.Directory));
        }
        else
        {
            File.Delete(project.Original);
        }

        RemoteError error = Call("asset.reimport", new { asset = "crate.staticModel" }).Error!;

        Assert.Equal(RemoteErrorReasons.NotFound, error.Data!.Reason);
        Assert.Contains("from the editor", error.Message);
        project.AssertNoPersonalPath(error.Message);
    }

    [Fact]
    public void Reimport_OfASourceThatCannotBeRead_GivesNoPath()
    {
        using var project = new ImportedProject(this);
        File.WriteAllText(project.Original, "");

        RemoteError error = Call("asset.reimport", new { asset = "crate.staticModel" }).Error!;

        Assert.Equal(RemoteErrorReasons.Failed, error.Data!.Reason);
        project.AssertNoPersonalPath(error.Message);
    }

    [Theory]
    [InlineData("Cannot read 'C:\\Users\\someone\\Temp\\a b\\x.glb'.", "Cannot read 'x.glb'.")]
    [InlineData("C:/Users/someone/art/hero.bin is missing", "hero.bin is missing")]
    [InlineData("\\\\server\\share\\hero.obj: empty", "hero.obj: empty")]
    [InlineData("Updated: materials/Paint.material", "Updated: materials/Paint.material")]
    public void HidePaths_KeepsNoFolderOfThisComputer(string text, string expected)
    {
        Assert.Equal(expected, CasaEngine.Editor.Remote.EditorRemoteReimportCommands.HidePaths(text, _host.ProjectDirectory!, null));
    }

    [Fact]
    public void Reimport_ThatWouldMakeANewModel_IsRefusedAndWritesNothing()
    {
        using var project = new ImportedProject(this);
        // The import did not make the model: the plan makes another one beside it.
        string records = ImportSourceStore.GetPath(project.Directory);
        File.WriteAllText(records, File.ReadAllText(records).Replace("\"created\": true", "\"created\": false"));
        project.WriteSource(3);
        byte[] before = project.Model();
        int files = System.IO.Directory.GetFiles(project.Directory, "*", SearchOption.AllDirectories).Length;

        RemoteError error = Call("asset.reimport", new { asset = "crate.staticModel" }).Error!;

        Assert.Contains("from the editor", error.Message);
        Assert.Contains("new model", error.Message);
        Assert.Equal(before, project.Model());
        Assert.Equal(files, System.IO.Directory.GetFiles(project.Directory, "*", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public void Reimport_OfAFileThatIsNoModel_IsRefused()
    {
        using var project = new ImportedProject(this);
        string material = System.IO.Directory.GetFiles(project.Directory, "*.material", SearchOption.AllDirectories)[0];

        RemoteError error = Call("asset.reimport", new { asset = Path.GetRelativePath(project.Directory, material) }).Error!;

        Assert.Equal(RemoteErrorCodes.InvalidParams, error.Code);
    }

    // A project with an imported model, its source outside the project.
    private sealed class ImportedProject : IDisposable
    {
        private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;
        private readonly EditorRemoteAssetCommandsTests _tests;

        public ImportedProject(EditorRemoteAssetCommandsTests tests)
        {
            _tests = tests;
            Directory = tests._host.ProjectDirectory!;
            string source = System.IO.Directory.CreateDirectory(Path.Combine(tests._directory, "source")).FullName;
            Original = Path.Combine(source, "crate.obj");
            EngineEnvironment.ProjectPath = Directory;
            EditorAssetCatalogService.Clear();
            EditorHistoryService.Current.Remove(EditorHistoryContext.ContentBrowser);
            EditorHistoryService.Current.IsSuspended = false;
            WriteSource(1);
            using var service = new FileOperationService();
            service.SetRoot(FileSystemScanner.ScanDirectory(Directory));
            Assert.True(service.TryImportOperation(new[] { Original }, Directory, out _));
        }

        public string Directory { get; }

        public string Original { get; }

        public string Full(string fileName) => Path.Combine(Directory, fileName);

        public byte[] Model() => File.ReadAllBytes(Full("crate.staticModel"));

        public void WriteSource(int size) => File.WriteAllText(Original,
            $"v 0 0 0\nv {size} 0 0\nv 0 {size} 0\nf 1 2 3\n");

        public void AssertNoPersonalPath(string text)
        {
            string marker = Path.GetFileName(_tests._directory);
            Assert.DoesNotContain(marker, text);
        }

        public void Dispose()
        {
            EditorHistoryService.Current.Remove(EditorHistoryContext.ContentBrowser);
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = _previousProjectPath;
        }
    }
}
