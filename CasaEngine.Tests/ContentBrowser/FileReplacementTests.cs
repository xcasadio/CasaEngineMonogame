using CasaEngine.Core.Logging;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using Xunit;

namespace CasaEngine.Tests.ContentBrowser;

/// <summary>A set of files is replaced all or nothing, and undone and redone byte for byte.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class FileReplacementTests : IDisposable
{
    private readonly string _project = Path.Combine(Path.GetTempPath(), "CasaEngineFileReplacement", Guid.NewGuid().ToString("N"));
    private readonly string? _previousProjectPath = EngineEnvironment.ProjectPath;

    public FileReplacementTests()
    {
        Directory.CreateDirectory(_project);
        EngineEnvironment.ProjectPath = _project;
        EditorAssetCatalogService.Clear();
        File.WriteAllText(Full("a.material"), "old a");
        File.WriteAllText(Full("b.material"), "old b");
        File.WriteAllText(Full("c.material"), "old c");
        EditorAssetImportService.EnsureFileAssetRegistered(Full("a.material"));
        EditorAssetCatalogService.Save();
    }

    public void Dispose()
    {
        EditorAssetCatalogService.Clear();
        EngineEnvironment.ProjectPath = _previousProjectPath;
        Directory.Delete(_project, true);
    }

    [Fact]
    public void Apply_WritesEveryFile_AddsTheEntryAndTheRecord()
    {
        var added = Added("new.material");
        var record = Record(added.Id);

        Assert.True(Apply(out var replacement, out var error, record, added), error);

        Assert.True(replacement!.HasChanges);
        Assert.Equal("new a", File.ReadAllText(Full("a.material")));
        Assert.Equal("added", File.ReadAllText(Full("new.material")));
        Assert.Contains("new.material", File.ReadAllText(Full("AssetInfos.json")));
        Assert.Equal(added.Id, Assert.Single(ImportSourceStore.FindRecords(_project, added.Id)).Products.Single().AssetId);
        Assert.Empty(Directory.GetFiles(_project, "*.reimport-tmp", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData("c.material")]
    [InlineData("AssetInfos.json")]
    public void Apply_WithAHeldFile_LeavesEveryFileAsItWas(string held)
    {
        var before = Snapshot();
        var added = Added("new.material");
        using (new FileStream(Full(held), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.False(Apply(out var replacement, out var error, Record(added.Id), added));

            Assert.Null(replacement);
            Assert.Contains(held, error);
        }

        Assert.Equal(before, Snapshot());
        Assert.Null(AssetCatalog.Get(added.Id));
        Assert.Empty(KeptFolders());
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"version\":1,\"sources\":[1]}")]
    [InlineData("{\"version\":1,\"sources\":[{\"id\":\"11111111-1111-1111-1111-111111111111\",\"material_template\":\"a\",\"products\":[]},"
        + "{\"id\":\"11111111-1111-1111-1111-111111111111\",\"material_template\":\"b\",\"products\":[]}]}")]
    public void Apply_WithAnUnreadableRecordFile_ChangesNothing(string content)
    {
        File.WriteAllText(ImportSourceStore.GetPath(_project), content);
        var before = Snapshot();

        Assert.False(Apply(out _, out var error, Record(Guid.NewGuid())));

        Assert.Contains(ImportSourceStore.FileName, error);
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void UndoThenRedo_RestoresEveryByte()
    {
        var before = Snapshot();
        var added = Added("new.material");
        Assert.True(Apply(out var replacement, out _, Record(added.Id), added));
        var after = Snapshot();

        Assert.True(replacement!.TryUndo(out var error), error);
        Assert.Equal(before, Snapshot());
        Assert.Null(AssetCatalog.Get(added.Id));

        Assert.True(replacement.TryRedo(out error), error);
        Assert.Equal(after, Snapshot());
        Assert.NotNull(AssetCatalog.Get(added.Id));
    }

    [Theory]
    [InlineData("b.material")]
    [InlineData("new.material")]
    public void Undo_AfterAFileChanged_IsRefusedAndNamesIt(string changed)
    {
        var added = Added("new.material");
        Assert.True(Apply(out var replacement, out _, Record(added.Id), added));
        File.WriteAllText(Full(changed), "saved since");
        var before = Snapshot();

        Assert.False(replacement!.TryUndo(out var error));

        Assert.Contains(changed, error);
        Assert.Equal(before, Snapshot());
        Assert.NotNull(AssetCatalog.Get(added.Id));
    }

    [Fact]
    public void Undo_AfterAnotherImport_KeepsItsCatalogEntryAndItsRecord()
    {
        var added = Added("new.material");
        Assert.True(Apply(out var replacement, out _, Record(added.Id), added));
        File.WriteAllText(Full("other.material"), "other");
        EditorAssetImportService.EnsureFileAssetRegistered(Full("other.material"));
        EditorAssetCatalogService.Save();
        var other = AssetCatalog.GetByFileName("other.material")!;
        ImportSourceStore.Save(_project, new[] { (Record(other.Id, other.Id), Full("other.material")) });

        Assert.True(replacement!.TryUndo(out var error), error);

        Assert.Null(AssetCatalog.Get(added.Id));
        Assert.Contains("other.material", File.ReadAllText(Full("AssetInfos.json")));
        Assert.DoesNotContain("new.material", File.ReadAllText(Full("AssetInfos.json")));
        Assert.Single(ImportSourceStore.FindRecords(_project, other.Id));
        Assert.Empty(ImportSourceStore.FindRecords(_project, added.Id));
    }

    [Fact]
    public void Apply_KeepsItsCopiesOutOfGit()
    {
        Assert.True(Apply(out _, out var error, Record(Guid.NewGuid())), error);

        Assert.Equal("*", File.ReadAllText(Full(Path.Combine(".editor-trash", "reimport", ".gitignore"))).Trim());
        Assert.False(File.Exists(Full(".gitignore")));
    }

    [Fact]
    public void Apply_ListsBesideTheCopiesTheFileEachOneIs()
    {
        var added = Added("new.material");

        Assert.True(Apply(out _, out var error, Record(added.Id), added), error);

        string folder = Assert.Single(KeptFolders());
        var listed = File.ReadAllLines(Path.Combine(folder, "files.txt")).Select(line => line.Split('\t')).ToList();
        Assert.Equal(new[] { "new.material", "a.material", "b.material", "c.material", "ImportSources.json", "AssetInfos.json" },
            listed.Select(line => line[1]));
        Assert.All(listed, line => Assert.True(File.Exists(Path.Combine(folder, line[0] + ".new"))));
    }

    [Fact]
    public void Undo_AfterTheRecordChanged_IsRefused()
    {
        var sourceId = Guid.NewGuid();
        var added = Added("new.material");
        Assert.True(Apply(out var replacement, out _, Record(added.Id, sourceId), added));
        ImportSourceStore.Save(_project, new[] { (Record(Guid.NewGuid(), sourceId), Full("a.material")) });
        var before = Snapshot();

        Assert.False(replacement!.TryUndo(out var error));

        Assert.Contains(ImportSourceStore.FileName, error);
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void Apply_WithASeparatorAfterTheProjectDirectory_AcceptsItsFiles()
    {
        Assert.True(FileReplacement.TryApply(_project + Path.DirectorySeparatorChar, new[] { Content("a.material", "new a") },
            Array.Empty<AssetInfo>(), null, out _, out var error), error);

        Assert.Equal("new a", File.ReadAllText(Full("a.material")));
    }

    [Fact]
    public void Apply_WithTheSameContents_HasNoChange()
    {
        Assert.True(FileReplacement.TryApply(_project, new[] { Content("a.material", "old a") }, Array.Empty<AssetInfo>(),
            null, out var replacement, out _));

        Assert.False(replacement!.HasChanges);
    }

    [Fact]
    public void TheListOfCopies_MarksTheAddedFiles()
    {
        var added = Added("new.material");

        Assert.True(Apply(out _, out var error, Record(added.Id), added), error);

        var lines = File.ReadAllLines(Path.Combine(Assert.Single(KeptFolders()), "files.txt"));
        Assert.EndsWith("\tadded", Assert.Single(lines, line => line.Contains("new.material")));
        Assert.DoesNotContain("added", Assert.Single(lines, line => line.Contains("a.material")));
    }

    [Fact]
    public void AFileThatCannotBePutBack_LeavesNoTemporaryBesideIt()
    {
        var held = new List<FileStream>();
        FileReplacement.BeforeExchange = path =>
        {
            // b.material comes after a.material: holding both makes its write and the putting back of a.material fail.
            if (Path.GetFileName(path) == "b.material")
            {
                held.Add(new FileStream(Full("a.material"), FileMode.Open, FileAccess.Read, FileShare.Read));
                held.Add(new FileStream(Full("b.material"), FileMode.Open, FileAccess.Read, FileShare.Read));
            }
        };
        try
        {
            Assert.False(Apply(out _, out var error, Record(Guid.NewGuid())));
            Assert.Contains("could not be put back", error);
        }
        finally
        {
            FileReplacement.BeforeExchange = null;
            held.ForEach(stream => stream.Dispose());
        }

        Assert.Empty(Directory.GetFiles(_project, "*.reimport-tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void DeleteKeptCopies_RemovesTheCopiesOfThisEditor_AndNothingElseOfTheTrash()
    {
        Assert.True(Apply(out var replacement, out var error, Record(Guid.NewGuid())), error);
        string mine = Assert.Single(KeptFolders());
        // Another editor open on the same project, or one that stopped before it closed.
        string other = Path.Combine(_project, ".editor-trash", "reimport", "other");
        string deleted = Path.Combine(_project, ".editor-trash", "content-browser", "item");
        Directory.CreateDirectory(other);
        Directory.CreateDirectory(deleted);
        File.WriteAllText(Path.Combine(other, "0.old"), "theirs");
        File.WriteAllText(Path.Combine(deleted, "gone.material"), "deleted");

        FileReplacement.DeleteKeptCopies();

        Assert.False(Directory.Exists(mine));
        Assert.True(File.Exists(Path.Combine(other, "0.old")));
        Assert.True(File.Exists(Path.Combine(deleted, "gone.material")));
        Assert.True(File.Exists(Path.Combine(_project, ".editor-trash", "reimport", ".gitignore")));
        Assert.False(replacement!.TryUndo(out _));
    }

    [Fact]
    public void DeleteKeptCopies_WithAHeldCopy_DeletesTheOthersAndWarns()
    {
        Assert.True(Apply(out _, out var error, Record(Guid.NewGuid())), error);
        string copy = Path.Combine(Assert.Single(KeptFolders()), "0.old");
        List<string> warnings;
        using (new FileStream(copy, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            warnings = WarningsOfDeletion();
        }

        Assert.Equal(copy, Assert.Single(Directory.GetFiles(Path.GetDirectoryName(copy)!)));
        Assert.Contains(warnings, warning => warning.Contains(copy));
    }

    [Fact]
    public void DeleteKeptCopies_LeavesACopyThatWasChanged_AndSaysSo()
    {
        Assert.True(Apply(out _, out var error, Record(Guid.NewGuid())), error);
        string copy = Path.Combine(Assert.Single(KeptFolders()), "0.old");
        File.WriteAllText(copy, "edited by the author");

        var warnings = WarningsOfDeletion();

        Assert.Equal("edited by the author", File.ReadAllText(Assert.Single(Directory.GetFiles(Path.GetDirectoryName(copy)!))));
        Assert.Contains(warnings, warning => warning.Contains(copy));
    }

    [Fact]
    public void DeleteKeptCopies_AfterAnExchangeThatDidNotEnd_KeepsEveryCopy()
    {
        Assert.True(Apply(out var replacement, out var error, Record(Guid.NewGuid())), error);
        string mine = Assert.Single(KeptFolders());
        int kept = Directory.GetFiles(mine).Length;
        FileReplacement.BeforeExchange = path =>
        {
            if (Path.GetFileName(path) == "b.material")
            {
                throw new InvalidOperationException("not an error of the disk");
            }
        };
        try
        {
            Assert.Throws<InvalidOperationException>(() => replacement!.TryUndo(out _));
        }
        finally
        {
            FileReplacement.BeforeExchange = null;
        }

        FileReplacement.DeleteKeptCopies();

        Assert.Equal(kept, Directory.GetFiles(mine).Length);
    }

    [Theory]
    [InlineData("copies")]
    [InlineData("reimport")]
    [InlineData(".editor-trash")]
    public void DeleteKeptCopies_ThroughALinkToAnotherFolder_DeletesNothingThere(string linked)
    {
        Assert.True(Apply(out _, out var error, Record(Guid.NewGuid())), error);
        string mine = Assert.Single(KeptFolders());
        string link = linked switch
        {
            "copies" => mine,
            "reimport" => Path.GetDirectoryName(mine)!,
            _ => Path.Combine(_project, ".editor-trash"),
        };
        string target = Path.Combine(_project, "elsewhere");
        Directory.Move(link, target);
        using (var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"")
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!)
        {
            process.WaitForExit();
            Assert.Equal(0, process.ExitCode);
        }

        int before = Directory.GetFiles(target, "*", SearchOption.AllDirectories).Length;
        try
        {
            FileReplacement.DeleteKeptCopies();

            Assert.Equal(before, Directory.GetFiles(target, "*", SearchOption.AllDirectories).Length);
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    [Fact]
    public void DeleteKeptCopies_KeepsTheOnlyCopyOfAFileThatCouldNotBePutBack()
    {
        Assert.True(Apply(out var replacement, out var error, Record(Guid.NewGuid())), error);
        var held = new List<FileStream>();
        FileReplacement.BeforeExchange = path =>
        {
            if (Path.GetFileName(path) == "b.material")
            {
                held.Add(new FileStream(Full("a.material"), FileMode.Open, FileAccess.Read, FileShare.Read));
                held.Add(new FileStream(Full("b.material"), FileMode.Open, FileAccess.Read, FileShare.Read));
            }
        };
        try
        {
            Assert.False(replacement!.TryUndo(out error));
            Assert.Contains("could not be put back", error);
        }
        finally
        {
            FileReplacement.BeforeExchange = null;
            held.ForEach(stream => stream.Dispose());
        }

        FileReplacement.DeleteKeptCopies();

        Assert.True(File.Exists(Path.Combine(Assert.Single(KeptFolders()), "0.old")));
    }

    // Changed or gone for good: the step can only be forgotten. A file another program holds is not.
    [Theory]
    [InlineData("changed", false, true)]
    [InlineData("deleted", false, true)]
    [InlineData("renamed", false, true)]
    [InlineData("changed", true, true)]
    [InlineData("deleted", true, true)]
    [InlineData("held", false, false)]
    [InlineData("held", true, false)]
    public void ARefusedSwitch_SaysWhetherItCanEverSucceed(string change, bool redo, bool forGood)
    {
        Assert.True(Apply(out var replacement, out var error, Record(Guid.NewGuid())), error);
        if (redo)
        {
            Assert.True(replacement!.TryUndo(out error), error);
        }

        FileStream? held = null;
        switch (change)
        {
            case "changed":
                File.WriteAllText(Full("a.material"), "saved by the author since");
                break;
            case "deleted":
                File.Delete(Full("a.material"));
                break;
            case "renamed":
                File.Move(Full("a.material"), Full("d.material"));
                break;
            default:
                held = new FileStream(Full("a.material"), FileMode.Open, FileAccess.Read, FileShare.None);
                break;
        }

        using (held)
        {
            Assert.False(redo ? replacement!.TryRedo(out error) : replacement!.TryUndo(out error));
        }

        Assert.Equal(forGood, replacement.IsRefusedForGood);
    }

    private bool Apply(out FileReplacement? replacement, out string? error, ImportSourceRecord record, AssetInfo? added = null)
    {
        var files = new List<FileContent>
        {
            Content("a.material", "new a"), Content("b.material", "new b"), Content("c.material", "new c"),
        };
        if (added != null)
        {
            files.Insert(0, Content(added.FileName, "added"));
        }

        return FileReplacement.TryApply(_project, files,
            added == null ? Array.Empty<AssetInfo>() : new[] { added }, record, out replacement, out error);
    }

    private static List<string> WarningsOfDeletion()
    {
        var logger = new WarningLogger();
        Logs.AddLogger(logger);
        try
        {
            FileReplacement.DeleteKeptCopies();
        }
        finally
        {
            Logs.RemoveLogger(logger);
        }

        return logger.Warnings;
    }

    private sealed class WarningLogger : ILogger
    {
        public List<string> Warnings { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) => Warnings.Add(msg);
        public void WriteError(string msg) { }
    }

    private string[] KeptFolders()
    {
        string root = Path.Combine(_project, ".editor-trash", "reimport");
        return Directory.Exists(root) ? Directory.GetDirectories(root) : Array.Empty<string>();
    }

    private string Full(string fileName) => Path.Combine(_project, fileName);

    private FileContent Content(string fileName, string text) => new(Full(fileName), System.Text.Encoding.UTF8.GetBytes(text));

    private static AssetInfo Added(string fileName) => new(Guid.NewGuid())
    {
        Name = Path.GetFileNameWithoutExtension(fileName),
        FileName = fileName,
        AssetType = AssetInfo.InferAssetType(fileName),
    };

    private static ImportSourceRecord Record(Guid productId, Guid? sourceId = null) => new(sourceId ?? Guid.NewGuid(), "LitDiffuse",
        new[] { new ImportSourceProduct(productId, ImportedProductRole.Material, "Paint", "hash", true) });

    // Every file of the project outside the trash, with its bytes.
    private SortedDictionary<string, string> Snapshot() => new(Directory
        .GetFiles(_project, "*", SearchOption.AllDirectories)
        .Where(path => !path.Contains(".editor-trash"))
        .ToDictionary(path => path, path => Convert.ToBase64String(File.ReadAllBytes(path))));
}
