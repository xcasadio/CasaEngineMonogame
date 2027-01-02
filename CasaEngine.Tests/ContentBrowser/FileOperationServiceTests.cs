using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ScreenEditor.Session;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.UI.MGUI;
using Newtonsoft.Json.Linq;
using CasaEngine.Tests;
using Xunit;

using System.Text.RegularExpressions;

namespace CasaEngine.Tests.ContentBrowser;

[Collection(ProjectEnvironmentCollection.Name)]
public sealed class FileOperationServiceTests : IDisposable
{
    private readonly string _rootPath;
    private readonly FileOperationService _service = new();

    public FileOperationServiceTests()
    {
        _rootPath = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame_ContentBrowserOps", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_rootPath);
    }

    [Theory]
    [InlineData("a.txt")]
    [InlineData("sub/a.txt")]
    public void Delete_OfACataloguedFile_AsksForNoRescan(string name)
    {
        WithProject(() =>
        {
            Directory.CreateDirectory(Path.Combine(_rootPath, "sub"));
            string path = CreateItem(name.Replace(Convert.ToChar(47), Path.DirectorySeparatorChar), false, "A");
            Register(path);
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));
            System.Threading.Thread.Sleep(300);
            _service.ConsumePendingExternalChanges();

            Assert.True(_service.TryDeleteOperation([path], out _));

            // The watcher raises its events on another thread: they are given the time to arrive.
            System.Threading.Thread.Sleep(500);
            Assert.False(_service.HasPendingExternalChanges);
        });
    }

    [Fact]
    public void Rename_ThatOnlyChangesTheCase_MovesTheFile_KeepsTheCatalogId_AndCanBeUndone()
    {
        WithProject(() =>
        {
            string path = CreateItem("hero.txt", false, "A");
            Guid id = Register(path);
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));

            Assert.True(_service.TryRenameOperation(path, "Hero.txt", out var rename));

            Assert.Equal("Hero.txt", Path.GetFileName(Assert.Single(Directory.GetFiles(_rootPath, "*.txt"))));
            Assert.Equal("Hero.txt", AssetCatalog.Get(id).FileName);

            Assert.True(rename.Undo(_service));
            Assert.Equal("hero.txt", Path.GetFileName(Assert.Single(Directory.GetFiles(_rootPath, "*.txt"))));
            Assert.Equal("hero.txt", AssetCatalog.Get(id).FileName);
        });
    }

    [Fact]
    public void Rename_OfAFolder_ThatOnlyChangesTheCase_MovesIt()
    {
        string folder = Path.Combine(_rootPath, "textures");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "a.txt"), "A");
        _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));

        Assert.True(_service.TryRenameOperation(folder, "Textures", out _));

        string renamed = Assert.Single(Directory.GetDirectories(_rootPath));
        Assert.Equal("Textures", Path.GetFileName(renamed));
        Assert.True(File.Exists(Path.Combine(renamed, "a.txt")));
    }

    [Fact]
    public void CreateDirectory_Rename_Move_And_Delete_UpdateDiskAndModel()
    {
        File.WriteAllText(Path.Combine(_rootPath, "hero.png"), "seed");
        var root = FileSystemScanner.ScanDirectory(_rootPath);
        _service.SetRoot(root);

        Assert.True(_service.CreateDirectory(_rootPath, "Textures"));
        var texturesFolder = Assert.Single(root.SubFolders);
        Assert.Equal("Textures", texturesFolder.Name);

        var heroFile = Assert.Single(root.Files);
        Assert.True(_service.Rename(heroFile, "hero-renamed.png"));
        var renamedFile = Assert.Single(root.Files);
        Assert.Equal("hero-renamed.png", renamedFile.Name);
        Assert.True(File.Exists(Path.Combine(_rootPath, "hero-renamed.png")));

        Assert.True(_service.Move(renamedFile, texturesFolder));
        Assert.Empty(root.Files);
        texturesFolder = Assert.Single(root.SubFolders);
        var movedFile = Assert.Single(texturesFolder.Files);
        Assert.Equal("hero-renamed.png", movedFile.Name);
        Assert.True(File.Exists(Path.Combine(texturesFolder.FullPath, "hero-renamed.png")));

        Assert.True(_service.Delete(movedFile));
        texturesFolder = Assert.Single(root.SubFolders);
        Assert.Empty(texturesFolder.Files);
        Assert.False(File.Exists(Path.Combine(texturesFolder.FullPath, "hero-renamed.png")));
    }

    [Fact]
    public void Import_TiledTmxReportsImporterWarnings()
    {
        string externalDirectory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame_ContentBrowserExternal", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(externalDirectory);
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = _rootPath;
            EditorAssetCatalogService.Clear();

            string imagePath = Path.Combine(externalDirectory, "tiles.png");
            File.WriteAllBytes(imagePath, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

            string tsxPath = Path.Combine(externalDirectory, "tiles.tsx");
            File.WriteAllText(tsxPath,
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <tileset version="1.10" tiledversion="1.10.2" name="tiles" tilewidth="16" tileheight="16" tilecount="1" columns="1">
                 <image source="tiles.png" width="16" height="16"/>
                </tileset>
                """);

            string tmxPath = Path.Combine(externalDirectory, "level.tmx");
            File.WriteAllText(tmxPath,
                """
                <?xml version="1.0" encoding="UTF-8"?>
                <map version="1.10" tiledversion="1.10.2" orientation="orthogonal" width="1" height="1" tilewidth="16" tileheight="16" infinite="0">
                 <tileset firstgid="1" source="tiles.tsx"/>
                 <layer id="1" name="Ground" width="1" height="1">
                  <data encoding="csv">2147483649</data>
                 </layer>
                </map>
                """);

            var root = FileSystemScanner.ScanDirectory(_rootPath);
            _service.SetRoot(root);
            string warning = string.Empty;
            _service.WarningOccurred += message => warning = message;

            Assert.True(_service.Import(new[] { tmxPath }, root));

            Assert.Contains("Tiled map", warning, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("flip", warning, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(Path.Combine(_rootPath, "level.tileMap")));
            Assert.True(File.Exists(Path.Combine(_rootPath, "level.tileset")));
            Assert.True(File.Exists(Path.Combine(_rootPath, "tiles.texture")));
            Assert.True(File.Exists(Path.Combine(_rootPath, "tiles.png")));
            Assert.False(Directory.Exists(Path.Combine(_rootPath, "level_Imported")));
            Assert.False(Directory.Exists(Path.Combine(_rootPath, "Textures")));
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(externalDirectory, true);
        }
    }

    [Fact]
    public void TryImportOperation_TiledTmjCreatesFlatAssetsAndUndoRemovesThem()
    {
        string externalDirectory = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame_ContentBrowserExternal", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(externalDirectory);
        string? previousProjectPath = EngineEnvironment.ProjectPath;

        try
        {
            EngineEnvironment.ProjectPath = _rootPath;
            EditorAssetCatalogService.Clear();

            string imagePath = Path.Combine(externalDirectory, "tiles.png");
            File.WriteAllBytes(imagePath, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

            string tmjPath = Path.Combine(externalDirectory, "level.tmj");
            File.WriteAllText(tmjPath,
                """
                {
                    "type": "map",
                    "orientation": "orthogonal",
                    "width": 1,
                    "height": 1,
                    "tilewidth": 16,
                    "tileheight": 16,
                    "infinite": false,
                    "tilesets": [
                        {
                            "firstgid": 1,
                            "name": "tiles",
                            "tilewidth": 16,
                            "tileheight": 16,
                            "tilecount": 1,
                            "columns": 1,
                            "image": "tiles.png",
                            "imagewidth": 16,
                            "imageheight": 16
                        }
                    ],
                    "layers": [
                        {
                            "id": 1,
                            "name": "Ground",
                            "type": "tilelayer",
                            "width": 1,
                            "height": 1,
                            "data": [1]
                        }
                    ]
                }
                """);

            var root = FileSystemScanner.ScanDirectory(_rootPath);
            _service.SetRoot(root);

            Assert.True(_service.TryImportOperation(new[] { tmjPath }, root.FullPath, out var operation));
            string importedMapPath = Path.Combine(_rootPath, "level.tmj");
            string tileMapPath = Path.Combine(_rootPath, "level.tileMap");
            string tileSetPath = Path.Combine(_rootPath, "level.tileset");
            string textureWrapperPath = Path.Combine(_rootPath, "tiles.texture");
            string texturePath = Path.Combine(_rootPath, "tiles.png");

            Assert.True(File.Exists(importedMapPath));
            Assert.True(File.Exists(tileMapPath));
            Assert.True(File.Exists(tileSetPath));
            Assert.True(File.Exists(textureWrapperPath));
            Assert.True(File.Exists(texturePath));
            Assert.False(Directory.Exists(Path.Combine(_rootPath, "level_Imported")));
            Assert.False(Directory.Exists(Path.Combine(_rootPath, "Textures")));

            Assert.True(operation.Undo(_service));
            Assert.False(File.Exists(importedMapPath));
            Assert.False(File.Exists(tileMapPath));
            Assert.False(File.Exists(tileSetPath));
            Assert.False(File.Exists(textureWrapperPath));
            Assert.False(File.Exists(texturePath));
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
            Directory.Delete(externalDirectory, true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UndoDelete_OntoRecreatedItem_RestoresUnderAFreeNameAndSaysSo(bool isDirectory)
    {
        WithProject(() =>
        {
            string name = isDirectory ? "hero" : "hero.txt";
            string restoredName = isDirectory ? "hero_2" : "hero_2.txt";
            string path = CreateItem(name, isDirectory, "old");
            string restoredPath = Path.Combine(_rootPath, restoredName);
            string warning = string.Empty;
            _service.WarningOccurred += message => warning = message;
            var history = DeleteWithHistory(path);
            CreateItem(name, isDirectory, "new");

            history.Undo();

            Assert.Equal("new", ReadItem(path, isDirectory));
            Assert.Equal("old", ReadItem(restoredPath, isDirectory));
            Assert.Contains(path, warning);
            Assert.Contains(restoredPath, warning);

            history.Redo();

            Assert.Equal("new", ReadItem(path, isDirectory));
            Assert.False(Directory.Exists(restoredPath) || File.Exists(restoredPath));
            Assert.Equal("old", ReadItem(Assert.Single(GetTrashedItems(name)), isDirectory));

            history.Undo();

            Assert.Equal("new", ReadItem(path, isDirectory));
            Assert.Equal("old", ReadItem(restoredPath, isDirectory));
        });
    }

    // A refused entry is not skipped: asking again must not undo the operation before it.
    [Fact]
    public void ARefusedUndo_KeepsItsEntry_AndUndoingAgainChangesNothingElse()
    {
        WithProject(() =>
        {
            Assert.True(_service.TryCreateDirectoryOperation(_rootPath, "older", out var create));
            var history = new EditorHistoryStack();
            history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("Create", _service, create, () => { }, () => { }));
            Assert.True(_service.TryRenameOperation(CreateItem("c.txt", false, "old"), "a.txt", out var rename));
            history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("Rename", _service, rename, () => { }, () => { }));
            string path = Path.Combine(_rootPath, "a.txt");
            Assert.True(_service.TryDeleteOperation([path], out var delete));
            history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("Delete", _service, delete, () => { }, () => { }));
            // Another file takes the name, so the deleted one comes back under another: the rename now names a stranger.
            CreateItem("a.txt", false, "new");
            Assert.True(history.TryUndo(out _));

            Assert.False(history.TryUndo(out string? refusal));
            Assert.False(history.TryUndo(out refusal));

            Assert.NotNull(refusal);
            Assert.Equal("Rename", history.UndoDescription);
            Assert.True(Directory.Exists(Path.Combine(_rootPath, "older")));
            Assert.Equal("new", File.ReadAllText(path));
        });
    }

    // The user renames the new file in the Content Browser before asking for the deleted one back.
    [Fact]
    public void UndoDelete_AfterRenamingTheNewFileInTheEditor_StillRestoresTheOldOne()
    {
        WithProject(() =>
        {
            string path = CreateItem("a.txt", false, "old");
            var history = DeleteWithHistory(path);
            CreateItem("a.txt", false, "new");
            Assert.True(_service.TryRenameOperation(path, "b.txt", out var rename));
            history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("Rename", _service, rename, () => { }, () => { }));

            history.Undo();
            history.Undo();

            Assert.Equal("new", File.ReadAllText(path));
            Assert.Equal("old", File.ReadAllText(Path.Combine(_rootPath, "a_2.txt")));
        });
    }

    [Fact]
    public void UndoDelete_OfSeveralItemsWithOneDestinationTaken_KeepsEveryCatalogId()
    {
        WithProject(() =>
        {
            string freePath = CreateItem("free.txt", false, "free");
            string takenPath = CreateItem("taken.txt", false, "old");
            // Also deleted: the free name of the taken file must not be this one.
            string numberedPath = CreateItem("taken_2.txt", false, "two");
            Guid freeId = Register(freePath);
            Guid takenId = Register(takenPath);
            Guid numberedId = Register(numberedPath);
            var history = DeleteWithHistory(takenPath, freePath, numberedPath);
            CreateItem("taken.txt", false, "new");

            history.Undo();

            Assert.Equal("new", File.ReadAllText(takenPath));
            Assert.Equal("free", File.ReadAllText(freePath));
            Assert.Equal("two", File.ReadAllText(numberedPath));
            Assert.Equal("old", File.ReadAllText(Path.Combine(_rootPath, "taken_3.txt")));
            Assert.Equal("taken_3.txt", AssetCatalog.Get(takenId)!.FileName);
            Assert.Equal("free.txt", AssetCatalog.Get(freeId)!.FileName);
            Assert.Equal("taken_2.txt", AssetCatalog.Get(numberedId)!.FileName);

            history.Redo();

            Assert.Equal("new", File.ReadAllText(takenPath));
            Assert.Null(AssetCatalog.Get(takenId));
            Assert.False(File.Exists(Path.Combine(_rootPath, "taken_3.txt")));

            File.Delete(takenPath);
            history.Undo();

            Assert.Equal("old", File.ReadAllText(takenPath));
            Assert.Equal("taken.txt", AssetCatalog.Get(takenId)!.FileName);
        });
    }

    [Fact]
    public void UndoDelete_OfAFolderOntoARecreatedOne_MovesItsCatalogEntriesWithIt()
    {
        WithProject(() =>
        {
            string path = CreateItem("hero", true, "old");
            Guid id = Register(Path.Combine(path, "content.txt"));
            var history = DeleteWithHistory(path);
            CreateItem("hero", true, "new");

            history.Undo();

            Assert.Equal(Path.Combine("hero_2", "content.txt"), AssetCatalog.Get(id)!.FileName);
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MoveOrCopy_OfSeveralItemsWithOneHeldOpen_ChangesNothingAndNamesIt(bool copy)
    {
        WithProject(() =>
        {
            string first = CreateItem("first.txt", false, "one");
            string held = CreateItem("held.txt", false, "two");
            string last = CreateItem("last.txt", false, "three");
            Guid firstId = Register(first);
            string target = CreateItem("target", true, "kept");
            // Already at the destination name: whatever happens, it stays.
            File.WriteAllText(Path.Combine(target, "first.txt"), "already there");
            var errors = CollectErrors();

            using (Lock(held))
            {
                var sources = new[] { first, held, last };
                bool done = copy
                    ? _service.TryCopyOperation(sources, target, out _)
                    : _service.TryMoveOperation(sources, target, out _);

                Assert.False(done);
            }

            Assert.Equal("one", File.ReadAllText(first));
            Assert.Equal("two", File.ReadAllText(held));
            Assert.Equal("three", File.ReadAllText(last));
            Assert.Equal(new[] { "content.txt", "first.txt" }, Directory.GetFileSystemEntries(target).Select(Path.GetFileName).Order().ToArray());
            Assert.Equal("already there", File.ReadAllText(Path.Combine(target, "first.txt")));
            Assert.Equal("first.txt", AssetCatalog.Get(firstId)!.FileName);
            Assert.Contains("held.txt", Assert.Single(errors));
        });
    }

    [Fact]
    public void CopyOfAFolder_InterruptedHalfway_RemovesWhatItCreated()
    {
        WithProject(() =>
        {
            string folder = CreateItem("source", true, "one");
            string held = Path.Combine(folder, "z-held.txt");
            File.WriteAllText(held, "two");
            string target = CreateItem("target", true, "kept");

            using (Lock(held))
            {
                Assert.False(_service.TryCopyOperation(new[] { folder }, target, out _));
            }

            Assert.False(Directory.Exists(Path.Combine(target, "source")));
        });
    }

    private const string OldXaml = "<Window xmlns=\"clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core\" Width=\"100\" />";
    private const string NewXaml = "<Window xmlns=\"clr-namespace:MGUI.Core.UI.XAML;assembly=MGUI.Core\" Width=\"200\" />";

    [Fact]
    public void UndoDelete_OfAScreenWhoseNamesAreTaken_SavingItLeavesTheNewXamlAlone()
    {
        WithProject(() =>
        {
            string screenPath = CreateItem("x.uiscreen", false, Envelope("x.xaml"));
            string xamlPath = CreateItem("x.xaml", false, OldXaml);
            var history = DeleteWithHistory(screenPath, xamlPath);
            CreateItem("x.uiscreen", false, Envelope("x.xaml"));
            CreateItem("x.xaml", false, NewXaml);
            byte[] newXamlBytes = File.ReadAllBytes(xamlPath);

            history.Undo();

            string restoredScreenPath = Path.Combine(_rootPath, "x_2.uiscreen");
            var asset = new UIScreenAsset();
            asset.Load(JObject.Parse(File.ReadAllText(restoredScreenPath)));
            var session = new UIScreenEditorSession();
            session.Open(asset, restoredScreenPath);
            Assert.NotNull(session.Document);
            session.Document!.Root!.SetProperty("Height", "50");
            session.MarkDirty();
            session.Save();

            Assert.Equal(newXamlBytes, File.ReadAllBytes(xamlPath));
            Assert.Contains("Height", File.ReadAllText(Path.Combine(_rootPath, "x_2.xaml")));
            Assert.Equal(Envelope("x_2.xaml"), File.ReadAllText(restoredScreenPath));
        });
    }

    [Fact]
    public void UndoRedoUndo_OfAScreen_KeepsItOnTheXamlRestoredWithIt()
    {
        WithProject(() =>
        {
            string screenPath = CreateItem("x.uiscreen", false, Envelope("x.xaml"));
            string xamlPath = CreateItem("x.xaml", false, OldXaml);
            var history = DeleteWithHistory(screenPath, xamlPath);
            // Only the XAML name is taken: the screen keeps its name and follows its XAML.
            CreateItem("x.xaml", false, NewXaml);

            history.Undo();
            Assert.Equal(Envelope("x_2.xaml"), File.ReadAllText(screenPath));

            history.Redo();
            history.Undo();
            Assert.Equal(Envelope("x_2.xaml"), File.ReadAllText(screenPath));

            history.Redo();
            File.Delete(xamlPath);
            history.Undo();

            Assert.Equal(Envelope("x.xaml"), File.ReadAllText(screenPath));
            Assert.Equal(OldXaml, File.ReadAllText(xamlPath));
        });
    }

    [Fact]
    public void UndoDelete_OfAFolderNamedFromTheProjectRoot_FollowsItsNewName()
    {
        WithProject(() =>
        {
            string folder = Path.Combine(_rootPath, "Screens");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "x.uiscreen"), Envelope("Screens/x.xaml"));
            File.WriteAllText(Path.Combine(folder, "x.xaml"), OldXaml);
            var history = DeleteWithHistory(folder);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "x.xaml"), NewXaml);

            history.Undo();

            Assert.Equal(Envelope("Screens_2/x.xaml"), File.ReadAllText(Path.Combine(_rootPath, "Screens_2", "x.uiscreen")));
        });
    }

    [Fact]
    public void UndoDelete_WhenTheScreenCannotBeRewritten_RestoresNothing()
    {
        WithProject(() =>
        {
            string screenPath = CreateItem("x.uiscreen", false, Envelope("x.xaml"));
            string xamlPath = CreateItem("x.xaml", false, OldXaml);
            File.SetAttributes(screenPath, FileAttributes.ReadOnly);
            var history = DeleteWithHistory(screenPath, xamlPath);
            CreateItem("x.xaml", false, NewXaml);

            history.Undo();

            string trashed = Assert.Single(GetTrashedItems("x.uiscreen"));
            File.SetAttributes(trashed, FileAttributes.Normal);
            Assert.False(File.Exists(screenPath));
            Assert.Equal(Envelope("x.xaml"), File.ReadAllText(trashed));
            Assert.Single(GetTrashedItems("x.xaml"));
            Assert.Equal(NewXaml, File.ReadAllText(xamlPath));
        });
    }

    private static string Envelope(string xamlFile)
        => "{\r\n  \"id\": \"6f1c1d0e-6a53-4c0e-9a4e-1f4d2a9b7c11\",\r\n  \"name\": \"x\",\r\n  \"source_xaml_file\": \"" + xamlFile
           + "\",\r\n  \"theme_name\": \"\",\r\n  \"preview_resolution\": { \"x\": 800, \"y\": 480 },\r\n  \"resource_files\": []\r\n}\r\n";

    [Fact]
    public void RedoDelete_WhenANewFileStopsThePutBack_NeverErasesTheTrashedOne()
    {
        WithProject(() =>
        {
            string first = CreateItem("a.txt", false, "old");
            string second = CreateItem("b.txt", false, "B");
            Register(first);
            Register(second);
            var history = DeleteWithHistory(first, second);
            history.Undo();
            // The catalog cannot be written, and a new file takes the place before the files are put back.
            string catalogPath = Path.Combine(_rootPath, "AssetInfos.json");
            File.SetAttributes(catalogPath, FileAttributes.ReadOnly);
            Action<string> takeThePlace = _ => File.WriteAllText(first, "new");
            _service.ErrorOccurred += takeThePlace;
            history.Redo();
            _service.ErrorOccurred -= takeThePlace;
            File.SetAttributes(catalogPath, FileAttributes.Normal);

            history.Undo();
            history.Redo();

            Assert.Equal("new", File.ReadAllText(first));
            Assert.Equal("old", File.ReadAllText(Assert.Single(GetTrashedItems("a.txt"))));
            Assert.False(File.Exists(second));

            history.Undo();

            Assert.Equal("new", File.ReadAllText(first));
            Assert.Equal("old", File.ReadAllText(Path.Combine(_rootPath, "a_2.txt")));
            Assert.Equal("B", File.ReadAllText(second));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UndoDelete_WhenTheTrashedCopyIsGone_LeavesTheNewItemInPlace(bool isDirectory)
    {
        WithProject(() =>
        {
            string path = CreateItem("a.txt", isDirectory, "old");
            var history = DeleteWithHistory(path);
            Directory.Delete(Path.Combine(_rootPath, ".editor-trash"), true);
            CreateItem("a.txt", isDirectory, "new");

            history.Undo();

            Assert.Equal("new", ReadItem(path, isDirectory));
            Assert.Empty(GetTrashedItems("a.txt"));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RedoDelete_OntoAnOccupiedTrashSlot_ErasesNothing(bool isDirectory)
    {
        WithProject(() =>
        {
            string path = CreateItem("a.txt", isDirectory, "old");
            var history = DeleteWithHistory(path);
            string slot = Assert.Single(GetTrashedItems("a.txt"));
            history.Undo();
            Directory.CreateDirectory(Path.GetDirectoryName(slot)!);
            CreateItem(Path.GetRelativePath(_rootPath, slot), isDirectory, "foreign");
            var errors = new List<string>();
            _service.ErrorOccurred += errors.Add;

            history.Redo();

            Assert.Equal("old", ReadItem(path, isDirectory));
            Assert.Equal("foreign", ReadItem(slot, isDirectory));
            Assert.Contains("already occupied", Assert.Single(errors));
        });
    }

    [Fact]
    public void UndoDelete_WhenAnItemCouldNotBePutBack_CanBeRetriedAtOnce()
    {
        WithProject(() =>
        {
            string first = CreateItem("a.txt", false, "A");
            string second = CreateItem("b.txt", false, "B");
            Guid firstId = Register(first);
            Register(second);
            var history = DeleteWithHistory(first, second);
            string catalogPath = Path.Combine(_rootPath, "AssetInfos.json");
            File.SetAttributes(catalogPath, FileAttributes.ReadOnly);
            FileStream? locked = null;
            Action<string> lockFirst = _ => locked ??= Lock(first);
            _service.ErrorOccurred += lockFirst;
            history.Undo();
            _service.ErrorOccurred -= lockFirst;
            locked!.Dispose();
            File.SetAttributes(catalogPath, FileAttributes.Normal);
            Assert.True(File.Exists(first));
            Assert.False(File.Exists(second));

            history.Redo();
            history.Undo();

            Assert.Equal("A", File.ReadAllText(first));
            Assert.Equal("B", File.ReadAllText(second));
            Assert.Equal("a.txt", AssetCatalog.Get(firstId)!.FileName);
        });
    }

    [Fact]
    public void RedoDelete_WhenTheRestoredScreenCannotMove_KeepsItOnItsXaml()
    {
        WithProject(() =>
        {
            string screenPath = CreateItem("x.uiscreen", false, Envelope("x.xaml"));
            string xamlPath = CreateItem("x.xaml", false, OldXaml);
            var history = DeleteWithHistory(screenPath, xamlPath);
            CreateItem("x.xaml", false, NewXaml);
            history.Undo();

            // The screen can be written but not moved.
            using (new FileStream(screenPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                history.Redo();
            }

            Assert.Equal(Envelope("x_2.xaml"), File.ReadAllText(screenPath));
        });
    }

    [Fact]
    public void UndoDelete_DoesNotTakeAFreeNameTheCatalogStillHolds()
    {
        WithProject(() =>
        {
            string stale = CreateItem("a_2.txt", false, "stale");
            Register(stale);
            File.Delete(stale);
            string path = CreateItem("a.txt", false, "old");
            Guid id = Register(path);
            var history = DeleteWithHistory(path);
            CreateItem("a.txt", false, "new");

            history.Undo();

            Assert.Equal("a_3.txt", AssetCatalog.Get(id)!.FileName);
            Assert.Equal("old", File.ReadAllText(Path.Combine(_rootPath, "a_3.txt")));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UndoRedoUndo_OfACopyOrImport_MovesFilesAndCatalogTogether(bool import)
    {
        WithProject(() =>
        {
            var (history, created) = CopyOrImportWithHistory(import);
            Guid id = AssetCatalog.GetByFileName(Path.GetFileName(created))!.Id;

            history.Undo();
            history.Redo();
            history.Undo();

            Assert.False(File.Exists(created));
            Assert.Null(AssetCatalog.Get(id));
            Assert.Single(GetTrashedItems(Path.GetFileName(created)));

            history.Redo();

            Assert.Equal("source", File.ReadAllText(created));
            Assert.Equal(Path.GetFileName(created), AssetCatalog.Get(id)!.FileName);
        });
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void UndoOfACopyOrImport_AfterAFailedOne_RemovesFilesAndCatalog(bool import, bool catalogFails)
    {
        WithProject(() =>
        {
            var (history, created) = CopyOrImportWithHistory(import);
            Guid id = AssetCatalog.GetByFileName(Path.GetFileName(created))!.Id;
            string catalogPath = Path.Combine(_rootPath, "AssetInfos.json");
            if (catalogFails)
            {
                File.SetAttributes(catalogPath, FileAttributes.ReadOnly);
                history.Undo();
                File.SetAttributes(catalogPath, FileAttributes.Normal);
            }
            else
            {
                using (Lock(created))
                {
                    history.Undo();
                }
            }

            Assert.True(File.Exists(created));
            Assert.NotNull(AssetCatalog.Get(id));

            history.Redo();
            history.Undo();

            Assert.False(File.Exists(created));
            Assert.Null(AssetCatalog.Get(id));
        });
    }

    // Copies 'a.txt' in place, or imports a file of that content from outside the project.
    private (EditorHistoryStack History, string Created) CopyOrImportWithHistory(bool import)
    {
        ReversibleFileOperation operation;
        string created;
        // A project always has its catalog file: without it, an import would count it among the files it created.
        EditorAssetCatalogService.Save();
        if (import)
        {
            string external = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(external, "source");
            try
            {
                Assert.True(_service.TryImportOperation(new[] { external }, _rootPath, out operation));
            }
            finally
            {
                File.Delete(external);
            }

            created = Path.Combine(_rootPath, Path.GetFileName(external));
        }
        else
        {
            string source = CreateItem("a.txt", false, "source");
            Assert.True(_service.TryCopyOperation(new[] { source }, _rootPath, out operation));
            created = Path.Combine(_rootPath, "a (1).txt");
        }

        var history = new EditorHistoryStack();
        history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("x", _service, operation, () => { }, () => { }));
        return (history, created);
    }

    // What an interrupted save leaves beside a file (ADR-0528) is not an asset; a .tmp file of the author is.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FolderCopyOrImport_LeavesTheRestOfAnInterruptedSaveBehind(bool import)
    {
        WithProject(() => WithExternalDirectory(external =>
        {
            string source = import ? Path.Combine(external, "pack") : Path.Combine(_rootPath, "pack");
            Directory.CreateDirectory(Path.Combine(source, "sub"));
            string leftover = "a.material." + Guid.NewGuid().ToString("N") + ".tmp";
            string[] names = { "a.material", leftover, "notes.tmp", Path.Combine("sub", leftover) };
            foreach (string name in names)
            {
                File.WriteAllText(Path.Combine(source, name), name);
            }

            string target = Path.Combine(_rootPath, "target");
            Directory.CreateDirectory(target);
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));

            Assert.True(import
                ? _service.TryImportOperation(new[] { source }, target, out _)
                : _service.TryCopyOperation(new[] { source }, target, out _));

            string copy = Path.Combine(target, "pack");
            Assert.Equal(new[] { "a.material", "notes.tmp" },
                Directory.GetFiles(copy, "*", SearchOption.AllDirectories).Select(Path.GetFileName).Order().ToArray());
            Assert.DoesNotContain(AssetCatalog.AssetInfos, info => info.FileName.EndsWith(leftover, StringComparison.Ordinal));
            Assert.False(EditorAssetImportService.EnsureFileAssetRegistered(Path.Combine(source, leftover)));
        }));
    }

    [Fact]
    public void ImportFile_OfAnIdenticalImage_ReusesItAndAddsNoEntry()
    {
        WithProject(() => WithExternalDirectory(external =>
        {
            string source = WriteExternal(external, "wood.png", "1");
            Assert.True(_service.TryImportOperation(new[] { source }, _rootPath, out _));
            var warnings = new List<string>();
            _service.WarningOccurred += warnings.Add;

            bool imported = _service.TryImportOperation(new[] { source }, _rootPath, out _);

            Assert.False(imported);
            Assert.Equal(new[] { "wood.png" }, GetImageNames());
            Assert.Contains(Path.Combine(_rootPath, "wood.png"), Assert.Single(warnings));
        }));
    }

    [Fact]
    public void ImportFile_OfADifferentImage_TakesANewNameThenIsReusedToo()
    {
        WithProject(() => WithExternalDirectory(external =>
        {
            string first = WriteExternal(external, "wood.png", "1");
            Assert.True(_service.TryImportOperation(new[] { first }, _rootPath, out _));
            File.WriteAllText(first, "2");

            Assert.True(_service.TryImportOperation(new[] { first }, _rootPath, out _));
            Assert.False(_service.TryImportOperation(new[] { first }, _rootPath, out _));

            Assert.Equal(new[] { "wood (1).png", "wood.png" }, GetImageNames());
            Assert.Equal("1", File.ReadAllText(Path.Combine(_rootPath, "wood.png")));
        }));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ImportFile_UndoKeepsTheReusedImage(bool catalogued)
    {
        WithProject(() => WithExternalDirectory(external =>
        {
            // A numbered copy, as a Tiled import names them.
            string existing = CreateItem("wood_2.png", false, "1");
            if (catalogued)
            {
                Register(existing);
            }

            EditorAssetCatalogService.Save();
            string image = WriteExternal(external, "wood.png", "1");
            string other = WriteExternal(external, "notes.txt", "n");
            CreateItem("wood.png", false, "other content");

            Assert.True(_service.TryImportOperation(new[] { image, other }, _rootPath, out var operation));
            var history = new EditorHistoryStack();
            history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("Import", _service, operation, () => { }, () => { }));
            Assert.Equal(new[] { "wood.png", "wood_2.png" }, GetImageNames());
            history.Undo();

            Assert.Equal(new[] { "wood.png", "wood_2.png" }, GetImageNames());
            Assert.False(File.Exists(Path.Combine(_rootPath, "notes.txt")));
            Assert.Equal(catalogued, AssetCatalog.GetByFileName("wood_2.png") != null);
        }));
    }

    // The import numbers or reuses (lot 3) and takes back only what it wrote (lot 1): a file it reused stays, both ways.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASecondImportThatReusesFiles_NeverRemovesThem_WhenItFailsOrIsUndone(bool fails)
    {
        WithProject(() => WithExternalDirectory(external =>
        {
            EditorAssetCatalogService.Save();
            string image = WriteExternal(external, "wood.png", "1");
            string other = WriteExternal(external, "stone.png", "2");
            string map = WriteExternal(external, "level.tmx",
                "<map version=\"1.10\" orientation=\"orthogonal\" width=\"1\" height=\"1\" tilewidth=\"16\" tileheight=\"16\" infinite=\"0\">"
                + "<tileset firstgid=\"1\" name=\"wood\" tilewidth=\"16\" tileheight=\"16\" tilecount=\"1\" columns=\"1\">"
                + $"<image source=\"{Path.GetFileName(image)}\" width=\"16\" height=\"16\"/></tileset>"
                + "<tileset firstgid=\"2\" name=\"stone\" tilewidth=\"16\" tileheight=\"16\" tilecount=\"1\" columns=\"1\">"
                + $"<image source=\"{Path.GetFileName(other)}\" width=\"16\" height=\"16\"/></tileset>"
                + "<layer id=\"1\" name=\"Ground\" width=\"1\" height=\"1\"><data encoding=\"csv\">1</data></layer></map>");
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));
            Assert.True(_service.TryImportOperation(new[] { map }, _rootPath, out _));
            Dictionary<string, string> before = ReadFiles();
            int entries = AssetCatalog.AssetInfos.Count();
            var history = new EditorHistoryStack();

            if (fails)
            {
                using (HoldTheCatalog())
                {
                    Assert.False(_service.TryImportOperation(new[] { map }, _rootPath, out _));
                }
            }
            else
            {
                Assert.True(_service.TryImportOperation(new[] { map }, _rootPath, out var operation));
                history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("Import", _service, operation, () => { }, () => { }));
                // The second map is new, its tilesets and images are those of the first.
                Assert.Equal(before.Keys.Count(name => name.EndsWith(".tileset", StringComparison.OrdinalIgnoreCase)),
                    Directory.GetFiles(_rootPath, "*.tileset").Length);
                history.Undo();
            }

            Dictionary<string, string> after = ReadFiles();
            after.Remove("AssetInfos.json");
            before.Remove("AssetInfos.json");
            Assert.Equal(before, after);
            Assert.Equal(entries, AssetCatalog.AssetInfos.Count());
        }));
    }

    [Fact]
    public void UndoOfAnImport_KeepsWhatTheAuthorPutInTheFolderWhileItRan()
    {
        WithProject(() => WithExternalDirectory(external =>
        {
            EditorAssetCatalogService.Save();
            string pack = Path.Combine(external, "pack");
            Directory.CreateDirectory(pack);
            File.WriteAllText(Path.Combine(pack, "inner.txt"), "in");
            string note = WriteExternal(external, "note.txt", "new");
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));
            string beside = Path.Combine(_rootPath, "mine.txt");
            string inside = Path.Combine(_rootPath, "pack", "mine.txt");

            // What another program does while the import runs.
            void OnAssetAdded(object? sender, AssetInfo info)
            {
                File.WriteAllText(beside, "mine");
                File.WriteAllText(inside, "mine");
            }

            ReversibleFileOperation operation;
            EditorAssetCatalogService.AssetAdded += OnAssetAdded;
            try
            {
                Assert.True(_service.TryImportOperation(new[] { pack, note }, _rootPath, out operation));
            }
            finally
            {
                EditorAssetCatalogService.AssetAdded -= OnAssetAdded;
            }

            var history = new EditorHistoryStack();
            history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("Import", _service, operation, () => { }, () => { }));
            history.Undo();

            Assert.Equal("mine", File.ReadAllText(beside));
            Assert.Equal("mine", File.ReadAllText(inside));
            Assert.False(File.Exists(Path.Combine(_rootPath, "note.txt")));
            Assert.False(File.Exists(Path.Combine(_rootPath, "pack", "inner.txt")));

            history.Redo();

            Assert.Equal("new", File.ReadAllText(Path.Combine(_rootPath, "note.txt")));
            Assert.Equal("in", File.ReadAllText(Path.Combine(_rootPath, "pack", "inner.txt")));
        }));
    }

    private Dictionary<string, string> ReadFiles()
        => Directory.GetFiles(_rootPath).ToDictionary(path => Path.GetFileName(path), path => Convert.ToBase64String(File.ReadAllBytes(path)));

    private static void WithExternalDirectory(Action<string> test)
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try
        {
            test(path);
        }
        finally
        {
            Directory.Delete(path, true);
        }
    }

    private static string WriteExternal(string directory, string name, string content)
    {
        string path = Path.Combine(directory, name);
        File.WriteAllText(path, content);
        return path;
    }

    private string[] GetImageNames()
        => Directory.GetFiles(_rootPath, "*.png").Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal).ToArray();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UndoRename_AfterAnotherFileTookThePlace_ChangesNothing(bool catalogued)
    {
        WithProject(() =>
        {
            string before = CreateItem("x.txt", false, "old");
            string path = Path.Combine(_rootPath, "a.txt");
            Guid id = catalogued ? Register(before) : Guid.Empty;
            var history = new EditorHistoryStack();
            Push(history, Rename(before, "a.txt"));
            Push(history, Delete(path));
            CreateItem("a.txt", false, "new");
            Guid newId = catalogued ? Register(path) : Guid.Empty;
            history.Undo();
            var errors = CollectErrors();

            history.Undo();

            Assert.Equal("new", File.ReadAllText(path));
            Assert.Equal("old", File.ReadAllText(Path.Combine(_rootPath, "a_2.txt")));
            Assert.False(File.Exists(before));
            Assert.Contains(path, Assert.Single(errors));
            if (catalogued)
            {
                Assert.Equal("a.txt", AssetCatalog.Get(newId)!.FileName);
                Assert.Equal("a_2.txt", AssetCatalog.Get(id)!.FileName);
            }
        });
    }

    [Fact]
    public void UndoCopy_AfterAnotherFileTookThePlaceOfTheCopy_LeavesIt()
    {
        WithProject(() =>
        {
            string source = CreateItem("a.txt", false, "source");
            string copy = Path.Combine(_rootPath, "a (1).txt");
            var history = new EditorHistoryStack();
            Push(history, Copy(source));
            Push(history, Delete(copy));
            CreateItem("a (1).txt", false, "new");
            history.Undo();
            var errors = CollectErrors();

            history.Undo();

            Assert.Equal("new", File.ReadAllText(copy));
            Assert.Contains(copy, Assert.Single(errors));
        });
    }

    [Fact]
    public void RedoRename_AfterAnotherFileTookThePlaceOfTheCopy_LeavesIt()
    {
        WithProject(() =>
        {
            string source = CreateItem("a.txt", false, "source");
            string copy = Path.Combine(_rootPath, "a (1).txt");
            var history = new EditorHistoryStack();
            Push(history, Copy(source));
            Push(history, Rename(copy, "c.txt"));
            history.Undo();
            history.Undo();
            CreateItem("a (1).txt", false, "new");
            history.Redo();
            var errors = CollectErrors();

            history.Redo();

            Assert.Equal("new", File.ReadAllText(copy));
            Assert.False(File.Exists(Path.Combine(_rootPath, "c.txt")));
            Assert.Contains(copy, Assert.Single(errors));
        });
    }

    [Fact]
    public void UndoRename_OfAFolderWhosePlaceWasTaken_LeavesTheNewFolder()
    {
        WithProject(() =>
        {
            string before = CreateItem("x", true, "old");
            string path = Path.Combine(_rootPath, "d");
            var history = new EditorHistoryStack();
            Push(history, Rename(before, "d"));
            Push(history, Delete(path));
            CreateItem("d", true, "new");
            history.Undo();

            history.Undo();

            Assert.Equal("new", ReadItem(path, true));
            Assert.False(Directory.Exists(before));
        });
    }

    [Fact]
    public void UndoRename_UnderAFolderWhosePlaceWasTaken_LeavesTheNewFolder()
    {
        WithProject(() =>
        {
            string folder = CreateItem("d", true, "content");
            string before = CreateItem(Path.Combine("d", "x.txt"), false, "old");
            string after = Path.Combine(folder, "y.txt");
            var history = new EditorHistoryStack();
            Push(history, Rename(before, "y.txt"));
            Push(history, Delete(folder));
            Directory.CreateDirectory(folder);
            File.WriteAllText(after, "new");
            history.Undo();

            history.Undo();

            Assert.Equal("new", File.ReadAllText(after));
            Assert.False(File.Exists(before));
        });
    }

    [Fact]
    public void ANewOperationOnTheNewFile_IsUndoneAndRedone()
    {
        WithProject(() =>
        {
            string path = CreateItem("a.txt", false, "old");
            string renamed = Path.Combine(_rootPath, "b.txt");
            var history = new EditorHistoryStack();
            Push(history, Delete(path));
            CreateItem("a.txt", false, "new");
            history.Undo();
            var errors = CollectErrors();

            Push(history, Rename(path, "b.txt"));
            history.Undo();
            Assert.Equal("new", File.ReadAllText(path));
            history.Redo();
            Assert.Equal("new", File.ReadAllText(renamed));
            history.Undo();
            Push(history, Delete(path));
            history.Undo();
            history.Redo();

            Assert.False(File.Exists(path));
            Assert.Empty(errors);
        });
    }

    [Fact]
    public void UndoRename_OnceTheOriginalItemIsBack_Works()
    {
        WithProject(() =>
        {
            string before = CreateItem("x.txt", false, "old");
            string path = Path.Combine(_rootPath, "a.txt");
            var history = new EditorHistoryStack();
            Push(history, Rename(before, "a.txt"));
            Push(history, Delete(path));
            CreateItem("a.txt", false, "new");
            history.Undo();
            history.Redo();
            File.Delete(path);
            history.Undo();

            history.Undo();

            Assert.Equal("old", File.ReadAllText(before));
        });
    }

    // The operation that restored an item still works on it, whatever name it came back under.
    [Fact]
    public void AnOperationThatPutItsItemBack_IsNotRefusedByAnOlderTakenPath()
    {
        WithProject(() =>
        {
            string path = CreateItem("a.txt", false, "first");
            var history = new EditorHistoryStack();
            Push(history, Delete(path));
            CreateItem("a.txt", false, "second");
            history.Undo();
            history.Redo();
            history.Undo();
            var errors = CollectErrors();

            history.Redo();

            Assert.False(File.Exists(Path.Combine(_rootPath, "a_2.txt")));
            Assert.Equal("second", File.ReadAllText(path));
            Assert.Empty(errors);
        });
    }

    // The restored item going back to the trash frees its original path for what was done on the new file.
    [Fact]
    public void RedoRename_OfTheNewFile_AfterTheRestoreWasRedone_Works()
    {
        WithProject(() =>
        {
            string path = CreateItem("a.txt", false, "old");
            string renamed = Path.Combine(_rootPath, "b.txt");
            var history = new EditorHistoryStack();
            Push(history, Delete(path));
            CreateItem("a.txt", false, "new");
            Push(history, Rename(path, "b.txt"));
            history.Undo();
            history.Undo();
            var errors = CollectErrors();

            history.Redo();
            history.Redo();

            Assert.Equal("new", File.ReadAllText(renamed));
            Assert.Empty(errors);
        });
    }

    private ReversibleFileOperation Rename(string path, string newName)
    {
        Assert.True(_service.TryRenameOperation(path, newName, out var operation));
        return operation;
    }

    private ReversibleFileOperation Delete(string path)
    {
        Assert.True(_service.TryDeleteOperation(new[] { path }, out var operation));
        return operation;
    }

    private ReversibleFileOperation Copy(string path)
    {
        Assert.True(_service.TryCopyOperation(new[] { path }, _rootPath, out var operation));
        return operation;
    }

    private void Push(EditorHistoryStack history, ReversibleFileOperation operation)
        => history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("x", _service, operation, () => { }, () => { }));

    private List<string> CollectErrors()
    {
        var errors = new List<string>();
        _service.ErrorOccurred += errors.Add;
        return errors;
    }

    [Fact]
    public void Import_ADroppedFolder_ImportsItsFiles()
    {
        string external = Path.Combine(Path.GetTempPath(), "CasaEngineMonogame_ContentBrowserExternal", Guid.NewGuid().ToString("N"));
        string pack = Path.Combine(external, "Pack");
        Directory.CreateDirectory(Path.Combine(pack, "sub"));
        File.WriteAllBytes(Path.Combine(pack, "sub", "hero.png"), new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        File.WriteAllText(Path.Combine(pack, "notes.dat"), "not an asset");
        File.WriteAllText(Path.Combine(pack, ".secret"), "hidden");

        try
        {
            WithProject(() =>
            {
                Directory.CreateDirectory(Path.Combine(_rootPath, "Pack"));
                var warnings = new List<string>();
                _service.WarningOccurred += warnings.Add;

                Assert.True(_service.TryImportOperation([pack], _rootPath, out var operation));

                string imported = Path.Combine("Pack (1)", "sub", "hero.png");
                Assert.True(File.Exists(Path.Combine(_rootPath, imported)));
                Assert.NotNull(AssetCatalog.GetByFileName(imported));
                Assert.True(File.Exists(Path.Combine(_rootPath, "Pack (1)", "notes.dat")));
                Assert.False(File.Exists(Path.Combine(_rootPath, "Pack (1)", ".secret")));
                Assert.Contains("Folder 'Pack': 1 imported, 1 copied without import (notes.dat), 0 refused.", warnings);

                Assert.True(operation.Undo(_service));
                Assert.False(Directory.Exists(Path.Combine(_rootPath, "Pack (1)")));
                Assert.Null(AssetCatalog.GetByFileName(imported));
            });
        }
        finally
        {
            Directory.Delete(external, true);
        }
    }

    private Guid Register(string path)
    {
        Assert.True(EditorAssetImportService.EnsureFileAssetRegistered(path));
        return AssetCatalog.GetByFileName(Path.GetRelativePath(_rootPath, path))!.Id;
    }

    [Fact]
    public void UndoDelete_FailingPartWay_LeavesEveryItemInTheTrashAndCanBeRetried()
    {
        WithProject(() =>
        {
            string first = CreateItem("a.txt", false, "A");
            string second = CreateItem("b.txt", false, "B");
            var history = DeleteWithHistory(first, second);

            using (Lock(Assert.Single(GetTrashedItems("b.txt"))))
            {
                history.Undo();
            }

            Assert.False(File.Exists(first));
            Assert.Single(GetTrashedItems("a.txt"));

            history.Redo();
            history.Undo();

            Assert.Equal("A", File.ReadAllText(first));
            Assert.Equal("B", File.ReadAllText(second));
        });
    }

    [Fact]
    public void RedoDelete_FailingPartWay_PutsEveryItemBackAndCanBeRetried()
    {
        WithProject(() =>
        {
            string first = CreateItem("a.txt", false, "A");
            string second = CreateItem("b.txt", false, "B");
            var history = DeleteWithHistory(first, second);
            history.Undo();

            using (Lock(second))
            {
                history.Redo();
            }

            Assert.Equal("A", File.ReadAllText(first));
            Assert.Equal("B", File.ReadAllText(second));

            history.Undo();
            history.Redo();

            Assert.False(File.Exists(first));
            Assert.False(File.Exists(second));
            Assert.Single(GetTrashedItems("a.txt"));
            Assert.Single(GetTrashedItems("b.txt"));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DeleteUndoOrRedo_WhenTheCatalogCannotBeWritten_ChangesNothingAndCanBeRetried(bool isRedo)
    {
        WithProject(() =>
        {
            string path = CreateItem("a.txt", false, "A");
            Assert.True(EditorAssetImportService.EnsureFileAssetRegistered(path));
            EditorAssetCatalogService.Save();
            Guid id = AssetCatalog.GetByFileName("a.txt")!.Id;
            string catalogPath = Path.Combine(_rootPath, "AssetInfos.json");
            var history = DeleteWithHistory(path);
            if (isRedo)
            {
                history.Undo();
            }

            File.SetAttributes(catalogPath, FileAttributes.ReadOnly);
            try
            {
                if (isRedo)
                {
                    history.Redo();
                }
                else
                {
                    history.Undo();
                }
            }
            finally
            {
                File.SetAttributes(catalogPath, FileAttributes.Normal);
            }

            Assert.Equal(isRedo, File.Exists(path));
            Assert.Equal(isRedo, AssetCatalog.Get(id) != null);

            if (isRedo)
            {
                history.Undo();
                history.Redo();
            }
            else
            {
                history.Redo();
                history.Undo();
            }

            Assert.Equal(!isRedo, File.Exists(path));
            Assert.Equal(!isRedo, File.ReadAllText(catalogPath).Contains(id.ToString(), StringComparison.OrdinalIgnoreCase));
        });
    }

    // A catalog may write its file names with '/', whatever the separator of the machine.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEntryWrittenWithSlashes_FollowsItsFolder(bool move)
    {
        WithProject(() =>
        {
            string folder = Path.Combine(_rootPath, "Meshes");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "field.collisionMesh"), "{}");
            var id = Guid.NewGuid();
            EditorAssetCatalogService.Add(id, "field", "Meshes/field.collisionMesh");
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));

            if (move)
            {
                string target = Path.Combine(_rootPath, "Other");
                Directory.CreateDirectory(target);
                Assert.True(_service.TryMoveOperation(new[] { folder }, target, out var operation));
                Assert.Equal(
                    Path.Combine("Other", "Meshes", "field.collisionMesh"),
                    AssetCatalog.Get(id).FileName);
            }
            else
            {
                DeleteWithHistory(folder);
                Assert.Null(AssetCatalog.Get(id));
            }
        });
    }

    [Fact]
    public void ARenameOfAFileWrittenWithSlashes_RenamesItsEntry()
    {
        WithProject(() =>
        {
            Directory.CreateDirectory(Path.Combine(_rootPath, "Meshes"));
            string file = Path.Combine(_rootPath, "Meshes", "field.collisionMesh");
            File.WriteAllText(file, "{}");
            var id = Guid.NewGuid();
            EditorAssetCatalogService.Add(id, "field", "Meshes/field.collisionMesh");
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));

            Assert.True(_service.TryRenameOperation(file, "ground.collisionMesh", out _));

            Assert.Equal("ground", AssetCatalog.Get(id).Name);
        });
    }

    // Every asset that carries its own id in its file: a copy is another asset, in the catalog and in its content.
    [Theory]
    [InlineData(".sprite")]
    [InlineData(".anim2d")]
    [InlineData(".sound")]
    [InlineData(".particle")]
    [InlineData(".material")]
    [InlineData(".texture")]
    [InlineData(".world")]
    [InlineData(".entity")]
    [InlineData(".vfx")]
    public void ACopiedAsset_CarriesItsOwnId(string extension)
    {
        WithProject(() =>
        {
            var id = Guid.NewGuid();
            var other = Guid.NewGuid();
            string original = $$"""
                { "id": "{{id}}", "name": "hero", "sheet": "{{other}}", "parts": [ { "id": "{{other}}" } ] }
                """;
            string path = Path.Combine(_rootPath, "hero" + extension);
            File.WriteAllText(path, original, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
            EditorAssetCatalogService.Add(id, "hero", "hero" + extension);
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));

            Assert.True(_service.TryCopyOperation(new[] { path }, _rootPath, out _));

            var copy = Assert.Single(AssetCatalog.AssetInfos, info => info.Id != id);
            byte[] bytes = File.ReadAllBytes(Path.Combine(_rootPath, copy.FileName));
            Assert.Equal(System.Text.Encoding.UTF8.Preamble.ToArray(), bytes.Take(3).ToArray());
            Assert.Equal(original.Replace(id.ToString(), copy.Id.ToString()), File.ReadAllText(Path.Combine(_rootPath, copy.FileName)));
            Assert.Equal(original, File.ReadAllText(path));
        });
    }

    [Fact]
    public void ACopiedMaterialGraph_NamesNoGeneratedFile_SoThatItCannotReplaceTheOnesOfTheOriginal()
    {
        WithProject(() =>
        {
            string folder = Path.Combine(_rootPath, "Effects");
            Directory.CreateDirectory(folder);
            string original = $$"""
                { "version": 1, "shader_asset_id": "{{Guid.NewGuid()}}", "definition_asset_id": "{{Guid.NewGuid()}}",
                  "comments": [ { "id": "c", "text": "a \"shader_asset_id\": \"kept\"", "position": [0, 0], "size": [1, 1] } ] }
                """;
            File.WriteAllText(Path.Combine(folder, "Shield.materialgraph"), original);
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));
            string target = Path.Combine(_rootPath, "Copies");
            Directory.CreateDirectory(target);

            Assert.True(_service.TryCopyOperation(new[] { folder }, target, out _));

            string copied = File.ReadAllText(Path.Combine(target, "Effects", "Shield.materialgraph"));
            Assert.Equal(
                Regex.Replace(original, "(_asset_id\": \")[0-9a-f-]{36}", "${1}" + Guid.Empty),
                copied);
            Assert.Equal(original, File.ReadAllText(Path.Combine(folder, "Shield.materialgraph")));
        });
    }

    [Fact]
    public void ADuplicatedFolder_GivesEachAssetItsOwnId_AndKeepsItsOtherFiles()
    {
        WithProject(() =>
        {
            var id = Guid.NewGuid();
            string folder = Path.Combine(_rootPath, "Hero");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "hero.sprite"), $$"""{ "id": "{{id}}" }""");
            File.WriteAllText(Path.Combine(folder, "notes.txt"), "{ not json");
            EditorAssetCatalogService.Add(id, "hero", Path.Combine("Hero", "hero.sprite"));
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));
            string target = Path.Combine(_rootPath, "Copies");
            Directory.CreateDirectory(target);

            Assert.True(_service.TryCopyOperation(new[] { folder }, target, out var operation));

            string copied = Path.Combine(target, "Hero");
            Assert.DoesNotContain(id.ToString(), File.ReadAllText(Path.Combine(copied, "hero.sprite")));
            Assert.Equal("{ not json", File.ReadAllText(Path.Combine(copied, "notes.txt")));
        });
    }

    [Fact]
    public void ACopyOfAJsonThatIsNotUtf8_HasTheBytesOfTheOriginal()
    {
        WithProject(() =>
        {
            var id = Guid.NewGuid();
            // Latin-1: the last letter of the name is the single byte E9, which UTF-8 does not accept.
            byte[] original = System.Text.Encoding.Latin1.GetBytes($$"""{ "id": "{{id}}", "name": "hé" }""");
            string path = Path.Combine(_rootPath, "hero.sprite");
            File.WriteAllBytes(path, original);
            EditorAssetCatalogService.Add(id, "hero", "hero.sprite");
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));

            Assert.True(_service.TryCopyOperation(new[] { path }, _rootPath, out _));

            var copy = Assert.Single(AssetCatalog.AssetInfos, info => info.Id != id);
            Assert.Equal(original, File.ReadAllBytes(Path.Combine(_rootPath, copy.FileName)));
        });
    }

    private string WriteFont(string name, params string[] pages)
    {
        var text = new System.Text.StringBuilder("info face=\"Test\" size=16\ncommon lineHeight=18\n");
        for (int i = 0; i < pages.Length; i++)
        {
            text.Append($"page id={i} file=\"{pages[i]}\"\n");
        }

        string path = Path.Combine(_rootPath, name);
        File.WriteAllText(path, text.ToString());
        return path;
    }

    [Fact]
    public void AMovedFont_TakesItsPagesAlong_AndAnUndoBringsThemBack()
    {
        WithProject(() =>
        {
            Directory.CreateDirectory(Path.Combine(_rootPath, "pages"));
            string font = WriteFont("ui.fnt", "ui_0.png", "pages/ui_1.png");
            File.WriteAllText(Path.Combine(_rootPath, "ui_0.png"), "first");
            File.WriteAllText(Path.Combine(_rootPath, "pages", "ui_1.png"), "second");
            var pageId = Guid.NewGuid();
            EditorAssetCatalogService.Add(pageId, "ui_1", Path.Combine("pages", "ui_1.png"));
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));
            string target = Path.Combine(_rootPath, "Fonts");
            Directory.CreateDirectory(target);

            Assert.True(_service.TryMoveOperation(new[] { font }, target, out var operation));

            Assert.True(File.Exists(Path.Combine(target, "ui.fnt")));
            Assert.Equal("first", File.ReadAllText(Path.Combine(target, "ui_0.png")));
            Assert.Equal("second", File.ReadAllText(Path.Combine(target, "pages", "ui_1.png")));
            Assert.False(File.Exists(Path.Combine(_rootPath, "ui_0.png")));
            Assert.Equal(Path.Combine("Fonts", "pages", "ui_1.png"), AssetCatalog.Get(pageId).FileName);

            var history = new EditorHistoryStack();
            history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("Move", _service, operation, () => { }, () => { }));
            history.Undo();

            Assert.True(File.Exists(Path.Combine(_rootPath, "ui_0.png")));
            Assert.True(File.Exists(Path.Combine(_rootPath, "pages", "ui_1.png")));
            Assert.Equal(Path.Combine("pages", "ui_1.png"), AssetCatalog.Get(pageId).FileName);
        });
    }

    [Fact]
    public void AMovedFont_WhosePageAnotherFontUses_IsRefused()
    {
        WithProject(() =>
        {
            string font = WriteFont("ui.fnt", "shared.png");
            WriteFont("other.fnt", "shared.png");
            File.WriteAllText(Path.Combine(_rootPath, "shared.png"), "shared");
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));
            string target = Path.Combine(_rootPath, "Fonts");
            Directory.CreateDirectory(target);
            var errors = new List<string>();
            _service.ErrorOccurred += errors.Add;

            Assert.False(_service.TryMoveOperation(new[] { font }, target, out _));

            Assert.True(File.Exists(font));
            Assert.True(File.Exists(Path.Combine(_rootPath, "shared.png")));
            Assert.False(File.Exists(Path.Combine(target, "ui.fnt")));
            var error = Assert.Single(errors);
            Assert.Contains("shared.png", error);
            Assert.Contains("other.fnt", error);
        });
    }

    [Fact]
    public void AMovedFont_WhosePageNameIsTakenInTheTarget_IsRefused()
    {
        WithProject(() =>
        {
            string font = WriteFont("ui.fnt", "ui_0.png");
            File.WriteAllText(Path.Combine(_rootPath, "ui_0.png"), "mine");
            string target = Path.Combine(_rootPath, "Fonts");
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(target, "ui_0.png"), "theirs");
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));

            Assert.False(_service.TryMoveOperation(new[] { font }, target, out _));

            Assert.True(File.Exists(font));
            Assert.Equal("theirs", File.ReadAllText(Path.Combine(target, "ui_0.png")));
        });
    }

    private EditorHistoryStack DeleteWithHistory(params string[] paths)
    {
        Assert.True(_service.TryDeleteOperation(paths, out var operation));
        var history = new EditorHistoryStack();
        history.Execute(new ContentBrowserPanel.ExecutedContentBrowserCommand("Delete", _service, operation, () => { }, () => { }));
        return history;
    }

    // A file opened without sharing cannot be moved.
    private static FileStream Lock(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.None);

    private void WithProject(Action test)
    {
        string? previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = _rootPath;
            EditorAssetCatalogService.Clear();
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));
            test();
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARenameWithTheCatalogHeldOpen_LeavesFileAndCatalogAsBefore(bool move)
    {
        WithHeroInTheCatalog((hero, assetId) =>
        {
            string folder = Path.Combine(_rootPath, "Sub");
            Directory.CreateDirectory(folder);
            var errors = new List<string>();
            _service.ErrorOccurred += errors.Add;
            using (HoldTheCatalog())
            {
                bool done = move
                    ? _service.TryMoveOperation(new[] { hero }, folder, out _)
                    : _service.TryRenameOperation(hero, "other.png", out _);
                Assert.False(done);
            }

            Assert.True(File.Exists(hero));
            Assert.Equal("hero.png", AssetCatalog.Get(assetId).FileName);
            Assert.Contains(errors, error => error.Contains("AssetInfos.json"));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnUndoOrRedoOfARenameWithTheCatalogHeldOpen_LeavesFileAndCatalogAsBefore(bool redo)
    {
        WithHeroInTheCatalog((hero, assetId) =>
        {
            string renamed = Path.Combine(_rootPath, "other.png");
            Assert.True(_service.TryRenameOperation(hero, "other.png", out var operation));
            if (redo)
            {
                Assert.True(operation.Undo(_service));
            }

            using (HoldTheCatalog())
            {
                Assert.False(redo ? operation.Redo(_service) : operation.Undo(_service));
            }

            Assert.True(File.Exists(redo ? hero : renamed));
            Assert.False(File.Exists(redo ? renamed : hero));
            Assert.Equal(redo ? "hero.png" : "other.png", AssetCatalog.Get(assetId).FileName);
            Assert.True(redo ? operation.Redo(_service) : operation.Undo(_service));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACopyOrImportWithTheCatalogHeldOpen_LeavesNothingBehind(bool import)
    {
        WithHeroInTheCatalog((hero, assetId) =>
        {
            string folder = Path.Combine(_rootPath, "Sub");
            Directory.CreateDirectory(folder);
            string external = CreateItem("external.bin", isDirectory: false, "outside");
            var errors = new List<string>();
            _service.ErrorOccurred += errors.Add;

            using (HoldTheCatalog())
            {
                bool done = import
                    ? _service.TryImportOperation(new[] { external }, folder, out _)
                    : _service.TryCopyOperation(new[] { hero }, folder, out _);
                Assert.False(done);
            }

            Assert.Empty(Directory.GetFileSystemEntries(folder));
            Assert.Equal(assetId, Assert.Single(AssetCatalog.AssetInfos).Id);
            Assert.NotEmpty(errors);
        });
    }

    [Fact]
    public void ARenameWithTheCatalogHeld_DoesNotClaimThatNothingChangedWhenTheFileCannotGoBack()
    {
        WithHeroInTheCatalog((path, _) =>
        {
            string renamed = Path.Combine(Path.GetDirectoryName(path)!, "other.png");
            var errors = new List<string>();
            FileStream? lockedFile = null;
            _service.ErrorOccurred += message =>
            {
                errors.Add(message);
                lockedFile ??= new FileStream(renamed, FileMode.Open, FileAccess.Read, FileShare.None);
            };
            try
            {
                using (HoldTheCatalog())
                {
                    Assert.False(_service.TryRenameOperation(path, "other.png", out ReversibleFileOperation _));
                }
            }
            finally
            {
                lockedFile?.Dispose();
            }

            Assert.True(File.Exists(renamed));
            Assert.DoesNotContain(errors, error => error.Contains("nothing is changed"));
        });
    }

    [Fact]
    public void AnAssetAddedWhileTheCatalogIsHeldOpen_LeavesNoEntry()
    {
        WithHeroInTheCatalog((_, assetId) =>
        {
            var sound = new SoundAsset { Name = "new", FileName = "new.sound" };

            using (HoldTheCatalog())
            {
                Assert.Throws<IOException>(() => EditorAssetCatalogService.AddAndSave(sound));
            }

            Assert.Equal(assetId, Assert.Single(AssetCatalog.AssetInfos).Id);
        });
    }

    [Theory]
    [InlineData("moved")]
    [InlineData("renamed")]
    [InlineData("subfolder")]
    [InlineData("insideImported")]
    [InlineData("modified")]
    public void ARefusedImport_KeepsWhatTheAuthorPutInTheFolderMeanwhile(string change)
    {
        WithHeroInTheCatalog((_, _) =>
        {
            string folder = Path.Combine(_rootPath, "Target");
            string outside = Path.Combine(_rootPath, "Outside");
            string sourceFolder = Path.Combine(_rootPath, "Source", "pack");
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory(outside);
            Directory.CreateDirectory(sourceFolder);
            File.WriteAllText(Path.Combine(folder, "old.txt"), "mine");
            File.WriteAllText(Path.Combine(outside, "moved.txt"), "mine");
            File.WriteAllText(Path.Combine(sourceFolder, "inner.txt"), "in");
            string source = Path.Combine(_rootPath, "Source", "note.txt");
            File.WriteAllText(source, "new");
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));
            string imported = Path.Combine(folder, "note.txt");
            string expected = change switch
            {
                "moved" => Path.Combine(folder, "moved.txt"),
                "renamed" => Path.Combine(folder, "new.txt"),
                "subfolder" => Path.Combine(folder, "sub", "moved.txt"),
                "insideImported" => Path.Combine(folder, "pack", "moved.txt"),
                _ => imported,
            };
            var errors = new List<string>();
            _service.ErrorOccurred += errors.Add;

            // What another program does while the import runs.
            void OnAssetAdded(object? sender, AssetInfo info)
            {
                // The files of the dropped folder come first: the other program acts once the file on its own is in.
                if (Path.GetFileName(info.FileName) != "note.txt")
                {
                    return;
                }

                if (change == "renamed")
                {
                    File.Move(Path.Combine(folder, "old.txt"), expected);
                }
                else if (change == "modified")
                {
                    File.WriteAllText(imported, "edited");
                }
                else
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(expected)!);
                    File.Move(Path.Combine(outside, "moved.txt"), expected);
                }
            }

            EditorAssetCatalogService.AssetAdded += OnAssetAdded;
            try
            {
                using (HoldTheCatalog())
                {
                    Assert.False(_service.Import(new[] { sourceFolder, source }, new ContentItem(folder, true)));
                }
            }
            finally
            {
                EditorAssetCatalogService.AssetAdded -= OnAssetAdded;
            }

            Assert.Equal(change == "modified" ? "edited" : "mine", File.ReadAllText(expected));
            Assert.False(File.Exists(Path.Combine(folder, "pack", "inner.txt")));
            Assert.Equal(change == "modified", File.Exists(imported));
            Assert.Equal(change == "modified", errors.Exists(error => error.Contains(imported)));
        });
    }

    [Fact]
    public void ADroppedFolderThatCannotBeListed_IsRefusedAlone()
    {
        string project = Directory.CreateTempSubdirectory("casa-drop-denied-").FullName;
        string outside = Directory.CreateTempSubdirectory("casa-drop-denied-source-").FullName;
        var locked = new DirectoryInfo(Path.Combine(outside, "locked"));
        locked.Create();
        string note = Path.Combine(outside, "note.txt");
        File.WriteAllText(note, "kept");
        var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ListDirectory,
            AccessControlType.Deny);
        var security = locked.GetAccessControl();
        security.AddAccessRule(rule);
        locked.SetAccessControl(security);
        string previous = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = project;
        try
        {
            Assert.True(_service.Import(new[] { note, locked.FullName }, new ContentItem(project, true)));

            Assert.True(File.Exists(Path.Combine(project, "note.txt")));
        }
        finally
        {
            EngineEnvironment.ProjectPath = previous;
            security.RemoveAccessRule(rule);
            locked.SetAccessControl(security);
            Directory.Delete(project, recursive: true);
            Directory.Delete(outside, recursive: true);
        }
    }

    [Fact]
    public void AFolderDroppedIntoItsOwnSubfolder_IsRefused()
    {
        string project = Directory.CreateTempSubdirectory("casa-drop-itself-").FullName;
        var assets = Directory.CreateDirectory(Path.Combine(project, "Assets"));
        var sub = assets.CreateSubdirectory("Sub");
        File.WriteAllText(Path.Combine(assets.FullName, "note.txt"), "kept");
        string previous = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = project;
        try
        {
            _service.Import(new[] { assets.FullName }, new ContentItem(sub.FullName, true));

            Assert.Empty(Directory.GetFileSystemEntries(sub.FullName));
        }
        finally
        {
            EngineEnvironment.ProjectPath = previous;
            Directory.Delete(project, recursive: true);
        }
    }

    [Fact]
    public void ALinkInADroppedFolder_IsNotFollowed_AndIsNamed()
    {
        WithJunction((outside, link) =>
        {
            Directory.CreateDirectory(Path.Combine(outside, "elsewhere"));
            File.WriteAllText(Path.Combine(outside, "elsewhere", "other.txt"), "other");
            link(Path.Combine(outside, "pack", "link"), Path.Combine(outside, "elsewhere"));
        }, (project, warnings) =>
        {
            Assert.True(File.Exists(Path.Combine(project, "pack", "note.txt")));
            Assert.False(Directory.Exists(Path.Combine(project, "pack", "link")));
            Assert.Contains(warnings, warning => warning.Contains("link"));
        });
    }

    [Fact]
    public void ALinkToAParentInADroppedFolder_ImportsTheFilesOnce()
    {
        WithJunction((outside, link) => link(Path.Combine(outside, "pack", "up"), outside),
            (project, _) => Assert.Single(Directory.GetFiles(project, "note.txt", SearchOption.AllDirectories)));
    }

    // "pack/note.txt" outside a project, with the junctions the arrangement makes, dropped at the root of the project.
    private void WithJunction(Action<string, Action<string, string>> arrange, Action<string, List<string>> assert)
    {
        string project = Directory.CreateTempSubdirectory("casa-drop-link-").FullName;
        string outside = Directory.CreateTempSubdirectory("casa-drop-link-source-").FullName;
        var links = new List<string>();
        var warnings = new List<string>();
        string previous = EngineEnvironment.ProjectPath;
        EngineEnvironment.ProjectPath = project;
        _service.WarningOccurred += warnings.Add;
        try
        {
            Directory.CreateDirectory(Path.Combine(outside, "pack"));
            File.WriteAllText(Path.Combine(outside, "pack", "note.txt"), "kept");
            arrange(outside, (link, target) =>
            {
                using var command = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "cmd.exe", $"/c mklink /J \"{link}\" \"{target}\"") { CreateNoWindow = true })!;
                Assert.True(command.WaitForExit(10000));
                Assert.Equal(0, command.ExitCode);
                links.Add(link);
            });

            Assert.True(_service.Import(new[] { Path.Combine(outside, "pack") }, new ContentItem(project, true)));

            assert(project, warnings);
        }
        finally
        {
            EngineEnvironment.ProjectPath = previous;
            links.ForEach(link => Directory.Delete(link));
            Directory.Delete(project, recursive: true);
            Directory.Delete(outside, recursive: true);
        }
    }

    [Fact]
    public void ARolledBackCopy_KeepsWhatTheAuthorPutInTheCopiedFolderMeanwhile()
    {
        WithHeroInTheCatalog((_, _) =>
        {
            string pack = CreateItem("pack", isDirectory: true, "one");
            string folder = Path.Combine(_rootPath, "Target");
            Directory.CreateDirectory(folder);
            string outside = CreateItem("moved.txt", isDirectory: false, "mine");
            string moved = Path.Combine(folder, "pack", "moved.txt");
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));
            void OnAssetAdded(object? sender, AssetInfo info)
            {
                if (File.Exists(outside))
                {
                    File.Move(outside, moved);
                }
            }

            EditorAssetCatalogService.AssetAdded += OnAssetAdded;
            try
            {
                using (HoldTheCatalog())
                {
                    Assert.False(_service.TryCopyOperation(new[] { pack }, folder, out _));
                }
            }
            finally
            {
                EditorAssetCatalogService.AssetAdded -= OnAssetAdded;
            }

            Assert.Equal("mine", File.ReadAllText(moved));
            Assert.Equal(new[] { moved }, Directory.GetFiles(folder, "*", SearchOption.AllDirectories));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARolledBackCopyOfAReadOnlyFile_IsRemoved_AndTheSourceStaysReadOnly(bool isDirectory)
    {
        string first = CreateItem("first", isDirectory, "one");
        string firstFile = isDirectory ? Path.Combine(first, "content.txt") : first;
        string second = CreateItem("second.txt", isDirectory: false, "two");
        string folder = Path.Combine(_rootPath, "Sub");
        Directory.CreateDirectory(folder);
        _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));
        File.SetAttributes(firstFile, FileAttributes.ReadOnly);
        try
        {
            using (new FileStream(second, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.False(_service.TryCopyOperation(new[] { first, second }, folder, out _));
            }

            Assert.Empty(Directory.GetFileSystemEntries(folder));
            Assert.True(File.GetAttributes(firstFile).HasFlag(FileAttributes.ReadOnly));
        }
        finally
        {
            foreach (string file in Directory.GetFiles(_rootPath, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }
    }

    private void WithHeroInTheCatalog(Action<string, Guid> test)
    {
        string previousProjectPath = EngineEnvironment.ProjectPath;
        try
        {
            EngineEnvironment.ProjectPath = _rootPath;
            EditorAssetCatalogService.Clear();
            string hero = CreateItem("hero.png", isDirectory: false, "seed");
            var assetId = Guid.NewGuid();
            EditorAssetCatalogService.Add(assetId, "hero", "hero.png");
            EditorAssetCatalogService.Save();
            _service.SetRoot(FileSystemScanner.ScanDirectory(_rootPath));
            test(hero, assetId);
        }
        finally
        {
            EditorAssetCatalogService.Clear();
            EngineEnvironment.ProjectPath = previousProjectPath;
        }
    }

    private FileStream HoldTheCatalog()
        => new(Path.Combine(_rootPath, "AssetInfos.json"), FileMode.Open, FileAccess.Read, FileShare.None);

    // A directory item carries its content in an inner file.
    private string CreateItem(string name, bool isDirectory, string content)
    {
        string path = Path.Combine(_rootPath, name);
        if (isDirectory)
        {
            Directory.CreateDirectory(path);
        }

        File.WriteAllText(isDirectory ? Path.Combine(path, "content.txt") : path, content);
        return path;
    }

    private static string ReadItem(string path, bool isDirectory)
        => File.ReadAllText(isDirectory ? Path.Combine(path, "content.txt") : path);

    private string[] GetTrashedItems(string name)
    {
        string trashPath = Path.Combine(_rootPath, ".editor-trash", "content-browser");
        return Directory.Exists(trashPath)
            ? Directory.GetDirectories(trashPath)
                .Select(directory => Path.Combine(directory, name))
                .Where(candidate => File.Exists(candidate) || Directory.Exists(candidate))
                .ToArray()
            : Array.Empty<string>();
    }

    public void Dispose()
    {
        _service.Dispose();
        if (Directory.Exists(_rootPath))
        {
            Directory.Delete(_rootPath, true);
        }
    }
}