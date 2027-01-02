using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using CasaEngine.Core.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.AssetPreview;
using CasaEngine.EditorServices.Tiled;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Loaders;

namespace CasaEngine.Editor.ContentBrowser.Services;

public sealed class FileOperationService : IDisposable
{
    // The material option of an import from the Content Browser, which offers no choice of it.
    private static readonly string DefaultMaterialTemplate = new EditorAssetImportOptions().MaterialTemplate.ToString();

    private readonly ContentBrowserTrashService _trashService = new();
    private ContentItem _rootItem;
    private FileSystemWatcher _watcher;
    private int _suspendWatcherNotifications;
    private int _hasPendingExternalChanges;
    private static long _clock;
    // The original paths found taken when an item was restored under a free name, by the trash entry of that item.
    private readonly Dictionary<ContentBrowserTrashEntry, TakenPath> _takenPaths = new();

    public event Action<string> ErrorOccurred;
    public event Action<string> WarningOccurred;

    public bool HasPendingExternalChanges => Volatile.Read(ref _hasPendingExternalChanges) == 1;

    public void SetRoot(ContentItem rootItem)
    {
        if (!string.Equals(_rootItem?.FullPath, rootItem.FullPath, StringComparison.OrdinalIgnoreCase))
        {
            ForgetTakenPaths();
        }

        _rootItem = rootItem;
        ResetWatcher(rootItem.FullPath);
    }

    public void ClearRoot()
    {
        _rootItem = null;
        DisposeWatcher();
        ForgetTakenPaths();
        Interlocked.Exchange(ref _hasPendingExternalChanges, 0);
    }

    public bool ConsumePendingExternalChanges()
        => Interlocked.Exchange(ref _hasPendingExternalChanges, 0) == 1;

    public bool TryCreateDirectoryOperation(string parentPath, string name, out ReversibleFileOperation operation)
    {
        operation = null!;
        if (string.IsNullOrWhiteSpace(parentPath) || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string createdPath = Path.Combine(parentPath, name);
        if (!CreateDirectory(parentPath, name))
        {
            return false;
        }

        operation = new ReversibleFileOperation(
            service => service.TryCreateDirectoryExact(createdPath),
            service => service.TryDeleteEmptyDirectoryExact(createdPath),
            selectionAfterExecute: new[] { createdPath },
            selectionAfterUndo: Array.Empty<string>(),
            undoSources: () => new[] { createdPath });
        return true;
    }

    public bool TryDeleteOperation(IReadOnlyList<string> sourcePaths, out ReversibleFileOperation operation)
    {
        operation = null!;

        var normalizedPaths = GetTopLevelExistingPaths(sourcePaths);
        if (normalizedPaths.Count == 0)
        {
            return false;
        }

        var removedAssetEntries = CaptureAssetEntriesUnderPaths(normalizedPaths);
        if (!TryMovePathsToTrash(normalizedPaths, out var trashEntries))
        {
            return false;
        }

        if (!TryRemoveAssetEntries(removedAssetEntries))
        {
            ReportRollbackFailures(PutBackFromTrash(trashEntries));
            RefreshRootModel();
            return false;
        }

        RefreshRootModel();
        operation = new ReversibleFileOperation(
            service => service.TryRedoDeleteOperation(trashEntries, removedAssetEntries),
            service => service.TryUndoDeleteOperation(trashEntries, removedAssetEntries),
            selectionAfterExecute: Array.Empty<string>(),
            selectionAfterUndo: normalizedPaths,
            redoSources: () => PathsOutOfTrash(trashEntries));
        return true;
    }

    public bool TryRenameOperation(string sourcePath, string newName, out ReversibleFileOperation operation)
    {
        operation = null!;
        if (string.IsNullOrWhiteSpace(sourcePath) || string.IsNullOrWhiteSpace(newName) || !PathExists(sourcePath))
        {
            return false;
        }

        bool isDirectory = Directory.Exists(sourcePath);
        string targetPath = GetRenameTargetPath(sourcePath, isDirectory, newName);
        // A change of case alone is a rename: only the same name is not.
        if (string.Equals(sourcePath, targetPath, StringComparison.Ordinal))
        {
            return false;
        }

        var pathMoves = new List<PathMove> { new(sourcePath, targetPath, isDirectory) };
        var previousAssetEntries = CaptureAssetEntriesUnderPaths(new[] { sourcePath });
        var nextAssetEntries = BuildMovedAssetEntries(previousAssetEntries, pathMoves, renameTopLevelFile: !isDirectory);
        if (!TryApplyPathMoves(pathMoves))
        {
            return false;
        }

        if (!TryReplaceAssetEntries(previousAssetEntries, nextAssetEntries))
        {
            TryApplyPathMovesReverse(pathMoves);
            RefreshRootModel();
            return false;
        }

        RefreshRootModel();
        operation = new ReversibleFileOperation(
            service => service.TryRedoMoveOperation(pathMoves, previousAssetEntries, nextAssetEntries),
            service => service.TryUndoMoveOperation(pathMoves, previousAssetEntries, nextAssetEntries),
            selectionAfterExecute: new[] { targetPath },
            selectionAfterUndo: new[] { sourcePath },
            redoSources: () => new[] { sourcePath },
            undoSources: () => new[] { targetPath });
        return true;
    }

    public bool TryMoveOperation(IReadOnlyList<string> sourcePaths, string targetDirectoryPath, out ReversibleFileOperation operation)
    {
        operation = null!;
        if (string.IsNullOrWhiteSpace(targetDirectoryPath) || !Directory.Exists(targetDirectoryPath))
        {
            return false;
        }

        var normalizedPaths = GetTopLevelExistingPaths(sourcePaths);
        if (normalizedPaths.Count == 0)
        {
            return false;
        }

        var pathMoves = BuildPathMoves(normalizedPaths, targetDirectoryPath);
        var requestedDestinations = GetDestinationPaths(pathMoves);
        if (!TryAddFontPageMoves(pathMoves, out string refusal))
        {
            ReportError(refusal, null);
            return false;
        }

        // What moves: the items asked for, then the pages the fonts among them take along.
        var movedPaths = pathMoves.ConvertAll(move => move.SourcePath);
        var previousAssetEntries = CaptureAssetEntriesUnderPaths(movedPaths);
        var nextAssetEntries = BuildMovedAssetEntries(previousAssetEntries, pathMoves, renameTopLevelFile: false);
        if (!TryApplyPathMoves(pathMoves))
        {
            return false;
        }

        if (!TryReplaceAssetEntries(previousAssetEntries, nextAssetEntries))
        {
            TryApplyPathMovesReverse(pathMoves);
            RefreshRootModel();
            return false;
        }

        RefreshRootModel();
        operation = new ReversibleFileOperation(
            service => service.TryRedoMoveOperation(pathMoves, previousAssetEntries, nextAssetEntries),
            service => service.TryUndoMoveOperation(pathMoves, previousAssetEntries, nextAssetEntries),
            selectionAfterExecute: requestedDestinations,
            selectionAfterUndo: normalizedPaths,
            redoSources: () => movedPaths,
            undoSources: () => GetDestinationPaths(pathMoves));
        return true;
    }

    // A font names its pages relative to its own folder (ADR-0036), so they move with it, to the same place next to it.
    // Refused, with nothing moved, when a page also serves a font that stays or when its place in the target is taken.
    private static bool TryAddFontPageMoves(List<PathMove> pathMoves, out string refusal)
    {
        refusal = string.Empty;
        var fonts = new List<(string Source, string Destination)>();
        foreach (var move in pathMoves)
        {
            if (!move.IsDirectory)
            {
                if (IsFont(move.SourcePath))
                {
                    fonts.Add((move.SourcePath, move.DestinationPath));
                }

                continue;
            }

            foreach (string font in Directory.EnumerateFiles(move.SourcePath, "*.fnt", new EnumerationOptions { RecurseSubdirectories = true }))
            {
                fonts.Add((font, Path.Combine(move.DestinationPath, Path.GetRelativePath(move.SourcePath, font))));
            }
        }

        if (fonts.Count == 0)
        {
            return true;
        }

        var stayingPages = ReadPagesOfOtherFonts(fonts.ConvertAll(font => font.Source));
        var pageMoves = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        int requestedCount = pathMoves.Count;
        foreach (var (font, destination) in fonts)
        {
            foreach (var (page, writtenPath) in ReadPages(font))
            {
                if (stayingPages.TryGetValue(page, out string otherFont))
                {
                    refusal = $"Cannot move '{Path.GetFileName(font)}': its page '{writtenPath}' is also used by '{Path.GetFileName(otherFont)}'.";
                    return false;
                }

                // A page inside a moved folder travels with it.
                if (!File.Exists(page) || pathMoves.Take(requestedCount).Any(move => IsSamePathOrDescendant(page, move.SourcePath)))
                {
                    continue;
                }

                string pageDestination = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(destination)!, writtenPath));
                if (pageMoves.TryGetValue(page, out string planned))
                {
                    if (string.Equals(planned, pageDestination, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                }
                else if (!PathExists(pageDestination)
                    && IsSamePathOrDescendant(pageDestination, Path.GetFullPath(EngineEnvironment.ProjectPath)))
                {
                    pageMoves.Add(page, pageDestination);
                    pathMoves.Add(new PathMove(page, pageDestination, false));
                    continue;
                }

                refusal = $"Cannot move '{Path.GetFileName(font)}': its page '{writtenPath}' cannot go to '{pageDestination}'.";
                return false;
            }
        }

        return true;
    }

    private static bool IsFont(string path)
        => string.Equals(Path.GetExtension(path), ".fnt", StringComparison.OrdinalIgnoreCase);

    // Each page of a font: its full path, and the path as the font writes it.
    private static IEnumerable<(string FullPath, string WrittenPath)> ReadPages(string fontPath)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(fontPath))!;
        return AssetPreviewReader.Read(fontPath).PageFiles
            .Select(page => (Path.GetFullPath(Path.Combine(folder, page)), page));
    }

    // The pages of the fonts of the project that are not moving, each with one font that uses it. The folders whose name
    // starts with a dot hold the editor's own files (the trash), not fonts of the project.
    private static Dictionary<string, string> ReadPagesOfOtherFonts(List<string> movedFonts)
    {
        var moved = new HashSet<string>(movedFonts.Select(Path.GetFullPath), StringComparer.OrdinalIgnoreCase);
        var pages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string root = Path.GetFullPath(EngineEnvironment.ProjectPath);
        foreach (string font in Directory.EnumerateFiles(root, "*.fnt", new EnumerationOptions { RecurseSubdirectories = true }))
        {
            if (moved.Contains(font) || Path.GetRelativePath(root, font).Split(Path.DirectorySeparatorChar).Any(part => part.StartsWith('.')))
            {
                continue;
            }

            foreach (var (page, _) in ReadPages(font))
            {
                pages[page] = font;
            }
        }

        return pages;
    }

    public bool TryCopyOperation(IReadOnlyList<string> sourcePaths, string targetDirectoryPath, out ReversibleFileOperation operation)
    {
        operation = null!;
        if (string.IsNullOrWhiteSpace(targetDirectoryPath) || !Directory.Exists(targetDirectoryPath))
        {
            return false;
        }

        var normalizedPaths = GetTopLevelExistingPaths(sourcePaths);
        if (normalizedPaths.Count == 0)
        {
            return false;
        }

        var createdPaths = BuildCopyDestinationPaths(normalizedPaths, targetDirectoryPath);
        using var created = EditorCreatedPaths.Record();
        if (!TryApplyCopies(normalizedPaths, createdPaths, created))
        {
            return false;
        }

        var addedAssetEntries = new List<AssetInfo>();
        string failure = "Cannot copy: the asset catalog, AssetInfos.json, cannot be updated.";
        try
        {
            RegisterAssetsUnderPaths(createdPaths, addedAssetEntries);
            failure = "Cannot copy: a copied file cannot be given its own id.";
            using (SuspendWatcherNotifications())
            {
                GiveCopiesTheirOwnId(addedAssetEntries);
            }
        }
        catch (Exception ex)
        {
            var stuck = new List<string>();
            var modified = new List<string>();
            RemoveAddedEntries(addedAssetEntries);
            using (SuspendWatcherNotifications())
            {
                RemoveCreated(created, stuck, modified);
            }

            ReportError(DescribeRollback(failure, stuck, modified), ex);
            RefreshRootModel();
            return false;
        }

        RefreshRootModel();

        operation = CreateCopyLikeOperation(createdPaths, addedAssetEntries, selectionAfterUndo: normalizedPaths);
        return true;
    }

    public bool TryImportOperation(string[] externalPaths, string targetDirectoryPath, out ReversibleFileOperation operation)
    {
        operation = null!;
        if (externalPaths == null || externalPaths.Length == 0 || string.IsNullOrWhiteSpace(targetDirectoryPath) || !Directory.Exists(targetDirectoryPath))
        {
            return false;
        }

        var snapshotBeforeImport = CaptureDirectorySnapshot(targetDirectoryPath);
        var targetDirectory = new ContentItem(targetDirectoryPath, true);
        // What to take back is what the import wrote: a file another program put in the folder meanwhile is not ours.
        using var created = EditorCreatedPaths.Record();
        if (!Import(externalPaths, targetDirectory, created))
        {
            return false;
        }

        var snapshotAfterImport = CaptureDirectorySnapshot(targetDirectoryPath);
        var createdPaths = GetRecordedRootPaths(created);
        var addedAssetEntries = GetAddedAssetEntries(snapshotBeforeImport, snapshotAfterImport)
            .Where(entry => !IsNewFileNotWritten(entry, snapshotBeforeImport, created))
            .ToList();
        RefreshRootModel();

        // Everything chosen was already there: nothing to undo.
        if (createdPaths.Count == 0 && addedAssetEntries.Count == 0)
        {
            return false;
        }

        operation = CreateCopyLikeOperation(createdPaths, addedAssetEntries, selectionAfterUndo: Array.Empty<string>());
        return true;
    }

    /// <summary>Forgets the paths found taken: the history entries they protect against are gone.</summary>
    public void ForgetTakenPaths() => _takenPaths.Clear();

    /// <summary>
    /// Set by the step of a history entry that was refused and cannot succeed as the files are now; a locked file and any
    /// other passing refusal leave it false.
    /// </summary>
    internal bool IsRefusedForGood { get; set; }

    /// <summary>Reports the refusal of a history step that has its own reason.</summary>
    internal void ReportRefusal(string message, bool forGood)
    {
        IsRefusedForGood = forGood;
        ReportError(message, null);
    }

    internal static bool AnyMissing(IEnumerable<string> paths) => paths.Any(path => !PathExists(path));

    internal static long NextTick() => Interlocked.Increment(ref _clock);

    // A history entry that last ran before a path was taken would act on the item that took it, not on its own. An item
    // back at its original path lifts the refusal, and a path that is free holds nothing to protect.
    internal bool RefusesTakenPaths(IEnumerable<string> paths, long appliedAt)
    {
        var refused = paths
            .Where(path => PathExists(path) && _takenPaths.Any(taken =>
                taken.Value.TakenAt > appliedAt
                && !string.Equals(taken.Value.ItemPath, taken.Key.OriginalPath, StringComparison.OrdinalIgnoreCase)
                && IsSamePathOrDescendant(path, taken.Key.OriginalPath)))
            .ToList();
        if (refused.Count == 0)
        {
            return false;
        }

        IsRefusedForGood = true;
        ReportError($"Nothing was changed, another item took the place of the one this history entry worked on:\n{string.Join("\n", refused)}", null);
        return true;
    }

    private static List<string> PathsOutOfTrash(IReadOnlyList<ContentBrowserTrashEntry> trashEntries)
        => trashEntries.Where(entry => !entry.IsInTrash).Select(entry => entry.CurrentPath).ToList();

    private void RecordTakenPath(ContentBrowserTrashEntry entry)
    {
        if (entry.CurrentPath != entry.OriginalPath)
        {
            _takenPaths[entry] = new TakenPath(entry.CurrentPath, NextTick());
        }
        else
        {
            _takenPaths.Remove(entry);
        }
    }

    // Follows the items that could not come back, so that their return to the original path is seen.
    private void FollowTakenItems(string sourcePath, string destinationPath)
    {
        foreach (var taken in _takenPaths.Values)
        {
            if (IsSamePathOrDescendant(taken.ItemPath, sourcePath))
            {
                taken.ItemPath = destinationPath + taken.ItemPath[sourcePath.Length..];
            }
        }
    }

    public bool CreateDirectory(string path, string name)
    {
        try
        {
            using (SuspendWatcherNotifications())
            {
                Directory.CreateDirectory(Path.Combine(path, name));
            }

            RefreshRootModel();
            return true;
        }
        catch (Exception ex)
        {
            ReportError($"Cannot create directory '{name}'.", ex);
            return false;
        }
    }

    public bool Delete(ContentItem item)
    {
        try
        {
            using (SuspendWatcherNotifications())
            {
                if (item.IsDirectory)
                {
                    if (Directory.Exists(item.FullPath))
                    {
                        Directory.Delete(item.FullPath, true);
                    }
                }
                else if (File.Exists(item.FullPath))
                {
                    File.Delete(item.FullPath);
                }
            }

            RefreshRootModel();
            return true;
        }
        catch (Exception ex)
        {
            ReportError($"Cannot delete '{item.Name}'.", ex);
            return false;
        }
    }

    public bool Rename(ContentItem item, string newName)
    {
        try
        {
            string targetPath = GetRenameTargetPath(item, newName);
            using (SuspendWatcherNotifications())
            {
                if (item.IsDirectory)
                {
                    Directory.Move(item.FullPath, targetPath);
                }
                else
                {
                    File.Move(item.FullPath, targetPath);
                }
            }

            RefreshRootModel();
            return true;
        }
        catch (Exception ex)
        {
            ReportError($"Cannot rename '{item.Name}'.", ex);
            return false;
        }
    }

    public bool Move(ContentItem item, ContentItem targetDirectory)
    {
        try
        {
            string destinationPath = GetUniqueDestinationPath(targetDirectory.FullPath, item.Name, item.IsDirectory);
            using (SuspendWatcherNotifications())
            {
                if (item.IsDirectory)
                {
                    Directory.Move(item.FullPath, destinationPath);
                }
                else
                {
                    File.Move(item.FullPath, destinationPath);
                }
            }

            RefreshRootModel();
            return true;
        }
        catch (Exception ex)
        {
            ReportError($"Cannot move '{item.Name}'.", ex);
            return false;
        }
    }

    public bool Copy(ContentItem item, ContentItem targetDirectory)
    {
        try
        {
            string destinationPath = GetUniqueDestinationPath(targetDirectory.FullPath, item.Name, item.IsDirectory);
            using (SuspendWatcherNotifications())
            {
                if (item.IsDirectory)
                {
                    CopyDirectory(item.FullPath, destinationPath);
                }
                else
                {
                    File.Copy(item.FullPath, destinationPath);
                }
            }

            RefreshRootModel();
            return true;
        }
        catch (Exception ex)
        {
            ReportError($"Cannot copy '{item.Name}'.", ex);
            return false;
        }
    }

    public bool Import(string[] externalPaths, ContentItem targetDirectory)
    {
        if (externalPaths == null || externalPaths.Length == 0)
        {
            return false;
        }

        using var created = EditorCreatedPaths.Record();
        return Import(externalPaths, targetDirectory, created);
    }

    /// <summary>The reason shown for a file that is refused; names the missing file when the message does not.</summary>
    private static string DescribeImportFailure(Exception exception)
    {
        string reason = exception.Message.TrimEnd('.');
        if (exception is not FileNotFoundException { FileName: { Length: > 0 } missingPath })
        {
            return reason;
        }

        string missingName = Path.GetFileName(missingPath);
        return reason.Contains(missingName, StringComparison.OrdinalIgnoreCase) ? reason : $"{reason} ({missingName})";
    }

    // A failed import takes back the files it recorded in <paramref name="created"/>, and the catalog entries added since
    // the snapshot taken here.
    private bool Import(string[] externalPaths, ContentItem targetDirectory, EditorCreatedPaths created)
    {
        DirectorySnapshot snapshotBefore = null;
        // Outside the try: a refused file is still reported when another one fails the whole import.
        var refused = new List<string>();
        var stuck = new List<string>();
        var modified = new List<string>();
        try
        {
            snapshotBefore = CaptureDirectorySnapshot(targetDirectory.FullPath);
            bool assetCatalogChanged = false;
            var reused = new List<string>();
            var imported = new List<string>();
            var refusedNames = new List<string>();
            var sources = new List<(ImportSourceRecord Record, string OriginalPath)>();
            var skippedLinks = new List<string>();
            var warnings = new List<string>();
            using (SuspendWatcherNotifications())
            {
                foreach (string externalPath in externalPaths)
                {
                    if (string.IsNullOrWhiteSpace(externalPath))
                    {
                        continue;
                    }

                    if (Directory.Exists(externalPath))
                    {
                        string folderName = Path.GetFileName(Path.TrimEndingDirectorySeparator(externalPath));
                        // The copy would be found again by the walk of its own source. The dropped folder can be a link.
                        string walked = new DirectoryInfo(externalPath).ResolveLinkTarget(returnFinalTarget: true)?.FullName
                                        ?? externalPath;
                        if (IsSameOrInside(targetDirectory.FullPath, walked))
                        {
                            refused.Add($"Folder '{folderName}' is not imported: it holds the folder it is dropped into.");
                            refusedNames.Add(folderName);
                            continue;
                        }

                        var folderImported = new List<string>();
                        var folderCopied = new List<string>();
                        int refusedBefore = refused.Count;
                        skippedLinks.Clear();
                        ImportFolder(externalPath, GetUniqueDestinationPath(targetDirectory.FullPath, folderName, true), folderImported, folderCopied);
                        string copiedNames = folderCopied.Count == 0 ? string.Empty : $" ({string.Join(", ", folderCopied)})";
                        string links = skippedLinks.Count == 0 ? string.Empty : $" Links not followed: {string.Join(", ", skippedLinks)}.";
                        warnings.Add($"Folder '{folderName}': {folderImported.Count} imported, {folderCopied.Count} copied without import{copiedNames}, "
                                     + $"{refused.Count - refusedBefore} refused.{links}");
                    }
                    else if (File.Exists(externalPath))
                    {
                        ImportOne(externalPath, targetDirectory.FullPath);
                    }
                }
            }

            // Each file of a dropped folder goes through the import of a single dropped file. Hidden files are left out.
            void ImportFolder(string sourceDirectory, string destinationDirectory, List<string> done, List<string> copied)
            {
                string[] files;
                string[] directories;
                try
                {
                    // The rest of a stopped write is hidden in the browser too.
                    files = Directory.GetFiles(sourceDirectory)
                        .Where(path => !IsHidden(path) && !SafeFileWrite.IsLeftover(path))
                        .Order(StringComparer.OrdinalIgnoreCase).ToArray();
                    directories = Directory.GetDirectories(sourceDirectory)
                        .Where(path => !IsHidden(path))
                        .Order(StringComparer.OrdinalIgnoreCase).ToArray();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // One folder that cannot be listed fails alone, as one file does.
                    string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(sourceDirectory));
                    refused.Add($"Folder '{name}' is not imported: {DescribeImportFailure(ex)}.");
                    refusedNames.Add(name);
                    Logs.WriteError($"{refused[^1]}\n{ex}");
                    return;
                }

                EditorCreatedPaths.CreateDirectory(destinationDirectory);

                foreach (string filePath in files)
                {
                    // A file of a type the editor does not know is only copied: the author is told which ones.
                    if (ImportOne(filePath, destinationDirectory) is { } destinationFile)
                    {
                        (new ContentItem(destinationFile, false).Type == ContentItemType.Unknown ? copied : done)
                            .Add(Path.GetFileName(destinationFile));
                    }
                }

                foreach (string directoryPath in directories)
                {
                    // A junction or a symbolic link can lead back up, and the same files would be imported at each level. A
                    // cloud placeholder is a reparse point too, but it has no link target.
                    if (new DirectoryInfo(directoryPath).LinkTarget != null)
                    {
                        skippedLinks.Add(Path.GetFileName(directoryPath));
                        continue;
                    }

                    ImportFolder(directoryPath, Path.Combine(destinationDirectory, Path.GetFileName(directoryPath)), done, copied);
                }
            }

            // The file the import left in the project, null when it is refused.
            string ImportOne(string externalPath, string destinationDirectoryPath)
            {
                // One file fails alone: what it wrote goes, and the other files are still imported.
                var mark = MarkFileImport(created);
                string refusal = null;
                string destinationFile = null;
                try
                {
                    // An image the folder already holds is not copied again.
                    string identicalImage = Texture2DLoader.IsTextureFile(externalPath)
                        ? EditorAssetImportService.FindIdenticalImage(destinationDirectoryPath, externalPath)
                        : null;
                    if (identicalImage != null)
                    {
                        assetCatalogChanged |= EditorAssetImportService.EnsureFileAssetRegistered(identicalImage);
                        reused.Add($"'{externalPath}' -> '{identicalImage}'");
                        imported.Add(Path.GetFileName(externalPath));
                        return identicalImage;
                    }

                    destinationFile = GetUniqueDestinationPath(destinationDirectoryPath, Path.GetFileName(externalPath), false);
                    EditorCreatedPaths.Write(destinationFile, () => File.Copy(externalPath, destinationFile));
                    bool added = EditorAssetImportService.ImportFile(externalPath, destinationFile);
                    refusal = EditorAssetImportService.LastModelImportRefusal;
                    if (refusal == null)
                    {
                        assetCatalogChanged |= added;
                        // Now: a later file of this import may rewrite one of these.
                        if (ImportSourceStore.CreateRecord(EngineEnvironment.ProjectPath, destinationFile,
                                DefaultMaterialTemplate, EditorAssetImportService.LastImportProducts) is { } record)
                        {
                            sources.Add((record, externalPath));
                        }

                        if (EditorAssetImportService.LastModelImportWarning is { } warning)
                        {
                            warnings.Add(warning);
                        }

                        ReportTiledMapImportWarnings(EditorAssetImportService.LastTiledMapImportResult);
                    }
                }
                catch (Exception ex)
                {
                    refusal = $"'{Path.GetFileName(externalPath)}' is not imported: {DescribeImportFailure(ex)}.";
                    Logs.WriteError($"{refusal}\n{ex}");
                }

                if (refusal == null)
                {
                    imported.Add(Path.GetFileName(externalPath));
                    return destinationFile;
                }

                refused.Add(refusal);
                refusedNames.Add(Path.GetFileName(externalPath));
                // A step of the failed file may have saved the catalog with the entries it loses here.
                assetCatalogChanged |= DiscardFileImport(created, mark, targetDirectory.FullPath, stuck, modified);
                return null;
            }

            if (assetCatalogChanged)
            {
                SaveCatalog();
            }

            // Last, once the import is kept: a failed one leaves no record.
            IReadOnlyList<string> sourceWarnings;
            using (SuspendWatcherNotifications())
            {
                sourceWarnings = ImportSourceStore.Save(EngineEnvironment.ProjectPath, sources);
            }

            RefreshRootModel();
            if (sourceWarnings.Count > 0)
            {
                WarningOccurred?.Invoke(string.Join("\n", sourceWarnings));
            }

            if (reused.Count > 0)
            {
                WarningOccurred?.Invoke($"Identical image already imported, reused:\n{string.Join("\n", reused)}");
            }

            if (warnings.Count > 0)
            {
                WarningOccurred?.Invoke(string.Join("\n", warnings));
            }

            if (refused.Count > 0)
            {
                string summary = $"{string.Join("\n", refused)}\n\nImported: {(imported.Count == 0 ? "none" : string.Join(", ", imported))}\n"
                                 + $"Refused: {string.Join(", ", refusedNames)}";
                ReportError(DescribeRollback(summary, stuck, modified), null);
            }

            return true;
        }
        catch (Exception ex)
        {
            if (snapshotBefore != null)
            {
                DiscardImported(created, snapshotBefore, targetDirectory.FullPath, stuck, modified);
            }

            string message = string.Join("\n", refused.Append($"Cannot import into '{targetDirectory.Name}'."));
            ReportError(DescribeRollback(message, stuck, modified), ex);
            RefreshRootModel();
            return false;
        }
    }

    private static (HashSet<string> Files, HashSet<string> Directories, HashSet<Guid> Entries) MarkFileImport(EditorCreatedPaths created)
        => (new HashSet<string>(created.Files, StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(created.Directories, StringComparer.OrdinalIgnoreCase),
            AssetCatalog.AssetInfos.Select(entry => entry.Id).ToHashSet());

    // Takes back what one file of an import wrote since <paramref name="mark"/>, and nothing an earlier file made: what it reuses
    // stays. A file changed since it was written is kept, with its entry. True when a catalog entry was removed.
    private bool DiscardFileImport(EditorCreatedPaths created,
        (HashSet<string> Files, HashSet<string> Directories, HashSet<Guid> Entries) mark, string targetDirectoryPath,
        List<string> stuck, List<string> modified)
    {
        var files = created.Files.Where(file => !mark.Files.Contains(file)).ToList();
        var directories = created.Directories.Where(directory => !mark.Directories.Contains(directory)).ToList();
        int stuckBefore = stuck.Count;
        int modifiedBefore = modified.Count;
        RemoveCreated(created, files, directories, stuck, modified);

        var kept = modified.Skip(modifiedBefore)
            .Concat(files.Where(file => stuck.Count > stuckBefore && File.Exists(file)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var removed = AssetCatalog.AssetInfos
            .Where(entry => !mark.Entries.Contains(entry.Id))
            .Where(entry =>
            {
                string path = Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath, entry.FileName));
                return IsSamePathOrDescendant(path, targetDirectoryPath) && !kept.Contains(path);
            })
            .ToList();
        RemoveAddedEntries(removed);
        created.Forget(files.Concat(directories));
        return removed.Count > 0;
    }

    public void Dispose()
    {
        DisposeWatcher();
    }

    private void ReportTiledMapImportWarnings(TiledMapImportResult importResult)
    {
        if (importResult == null || importResult.Warnings.Count == 0)
        {
            return;
        }

        var message = new StringBuilder();
        message.AppendLine("Imported Tiled map with warnings:");
        for (var index = 0; index < importResult.Warnings.Count; index++)
        {
            message.Append("- ");
            message.Append(importResult.Warnings[index]);
            if (index + 1 < importResult.Warnings.Count)
            {
                message.AppendLine();
            }
        }

        WarningOccurred?.Invoke(message.ToString());
    }

    /// <summary>The reversible operation of an asset file just created with its catalog entry: undo takes both back.</summary>
    public ReversibleFileOperation CreateAssetOperation(string filePath, Guid assetId)
    {
        var entry = AssetCatalog.Get(assetId) ?? throw new InvalidOperationException($"The created asset {assetId} has no catalog entry.");
        RefreshRootModel();
        return CreateCopyLikeOperation(new[] { filePath }, new[] { entry }, selectionAfterUndo: Array.Empty<string>());
    }

    // The first undo moves what was created to the trash; redo and the next undos move those same entries.
    private static ReversibleFileOperation CreateCopyLikeOperation(
        IReadOnlyList<string> createdPaths,
        IReadOnlyList<AssetInfo> addedAssetEntries,
        IReadOnlyList<string> selectionAfterUndo)
    {
        List<ContentBrowserTrashEntry> trashEntries = null;
        return new ReversibleFileOperation(
            service => service.TryRedoCopyLikeOperation(trashEntries, addedAssetEntries, createdPaths),
            service => trashEntries == null
                ? service.TryFirstUndoCopyLikeOperation(createdPaths, addedAssetEntries, out trashEntries)
                : service.TryRedoDeleteOperation(trashEntries, addedAssetEntries),
            selectionAfterExecute: createdPaths,
            selectionAfterUndo: selectionAfterUndo,
            undoSources: () => trashEntries == null ? createdPaths : PathsOutOfTrash(trashEntries));
    }

    private bool TryFirstUndoCopyLikeOperation(
        IReadOnlyList<string> createdPaths,
        IReadOnlyList<AssetInfo> addedAssetEntries,
        out List<ContentBrowserTrashEntry> trashEntries)
    {
        if (!TryMovePathsToTrash(createdPaths, out trashEntries))
        {
            // Nothing is in the trash: the next undo starts again from the created paths.
            trashEntries = null;
            return false;
        }

        if (!TryRemoveAssetEntries(addedAssetEntries))
        {
            ReportRollbackFailures(PutBackFromTrash(trashEntries));
            RefreshRootModel();
            return false;
        }

        RefreshRootModel();
        return true;
    }

    private bool TryRedoCopyLikeOperation(
        List<ContentBrowserTrashEntry> trashEntries,
        IReadOnlyList<AssetInfo> assetEntries,
        IReadOnlyList<string> selectionAfterExecute)
    {
        if (trashEntries == null || !TryRestoreTrashEntries(trashEntries))
        {
            return false;
        }

        if (!TryRestoreAssetEntries(AtCurrentPaths(assetEntries, trashEntries)))
        {
            ReportRollbackFailures(PutBackIntoTrash(trashEntries));
            return false;
        }

        RefreshRootModel();
        return true;
    }

    private bool TryRedoDeleteOperation(IReadOnlyList<ContentBrowserTrashEntry> trashEntries, IReadOnlyList<AssetInfo> removedAssetEntries)
    {
        if (!TryMovePathsToTrash(trashEntries))
        {
            return false;
        }

        if (!TryRemoveAssetEntries(removedAssetEntries))
        {
            ReportRollbackFailures(PutBackFromTrash(trashEntries));
            return false;
        }

        // Back in the trash, the restored items protect nothing: their original paths are free for the newer entries.
        foreach (var entry in trashEntries)
        {
            _takenPaths.Remove(entry);
        }

        RefreshRootModel();
        return true;
    }

    private bool TryUndoDeleteOperation(IReadOnlyList<ContentBrowserTrashEntry> trashEntries, IReadOnlyList<AssetInfo> removedAssetEntries)
    {
        if (!TryRestoreTrashEntries(trashEntries))
        {
            return false;
        }

        if (!TryRestoreAssetEntries(AtCurrentPaths(removedAssetEntries, trashEntries)))
        {
            ReportRollbackFailures(PutBackIntoTrash(trashEntries));
            return false;
        }

        RefreshRootModel();
        return true;
    }

    private bool TryRedoMoveOperation(IReadOnlyList<PathMove> pathMoves, IReadOnlyList<AssetInfo> previousAssetEntries, IReadOnlyList<AssetInfo> nextAssetEntries)
    {
        if (!TryApplyPathMoves(pathMoves))
        {
            return false;
        }

        if (!TryReplaceAssetEntries(previousAssetEntries, nextAssetEntries))
        {
            TryApplyPathMovesReverse(pathMoves);
            RefreshRootModel();
            return false;
        }

        RefreshRootModel();
        return true;
    }

    private bool TryUndoMoveOperation(IReadOnlyList<PathMove> pathMoves, IReadOnlyList<AssetInfo> previousAssetEntries, IReadOnlyList<AssetInfo> nextAssetEntries)
    {
        if (!TryApplyPathMovesReverse(pathMoves))
        {
            return false;
        }

        if (!TryReplaceAssetEntries(nextAssetEntries, previousAssetEntries))
        {
            TryApplyPathMoves(pathMoves);
            RefreshRootModel();
            return false;
        }

        RefreshRootModel();
        return true;
    }

    private bool TryCreateDirectoryExact(string fullPath)
    {
        try
        {
            using (SuspendWatcherNotifications())
            {
                Directory.CreateDirectory(fullPath);
            }

            RefreshRootModel();
            return true;
        }
        catch (Exception ex)
        {
            ReportError($"Cannot create directory '{Path.GetFileName(fullPath)}'.", ex);
            return false;
        }
    }

    private bool TryDeleteEmptyDirectoryExact(string fullPath)
    {
        try
        {
            using (SuspendWatcherNotifications())
            {
                if (Directory.Exists(fullPath))
                {
                    Directory.Delete(fullPath, false);
                }
            }

            RefreshRootModel();
            return true;
        }
        catch (Exception ex)
        {
            ReportError($"Cannot remove directory '{Path.GetFileName(fullPath)}'.", ex);
            return false;
        }
    }

    private void RefreshRootModel()
    {
        if (_rootItem == null || !Directory.Exists(_rootItem.FullPath))
        {
            return;
        }

        FileSystemScanner.Refresh(_rootItem);
        _rootItem.RefreshFileSystemMetadata();
    }

    // The watcher is stopped, not only ignored: it raises its events later, on another thread, and those of a write made
    // here must not arrive after the suspension and ask for a rescan.
    private IDisposable SuspendWatcherNotifications()
    {
        if (Interlocked.Increment(ref _suspendWatcherNotifications) == 1 && _watcher != null)
        {
            _watcher.EnableRaisingEvents = false;
        }

        return new WatcherNotificationScope(this);
    }

    private void ResumeWatcherNotifications()
    {
        // The root may be gone when the operation removed or renamed it.
        if (Interlocked.Decrement(ref _suspendWatcherNotifications) == 0 && _watcher != null && Directory.Exists(_watcher.Path))
        {
            _watcher.EnableRaisingEvents = true;
        }
    }

    private void SaveCatalog()
    {
        using (SuspendWatcherNotifications())
        {
            EditorAssetCatalogService.Save();
        }
    }

    private void ResetWatcher(string rootPath)
    {
        DisposeWatcher();

        if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
        {
            return;
        }

        _watcher = new FileSystemWatcher(rootPath)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.DirectoryName | NotifyFilters.FileName | NotifyFilters.LastWrite,
            EnableRaisingEvents = true,
        };

        _watcher.Created += OnWatcherChanged;
        _watcher.Deleted += OnWatcherChanged;
        _watcher.Changed += OnWatcherChanged;
        _watcher.Renamed += OnWatcherRenamed;
        _watcher.Error += OnWatcherError;
    }

    private void DisposeWatcher()
    {
        if (_watcher == null)
        {
            return;
        }

        _watcher.Created -= OnWatcherChanged;
        _watcher.Deleted -= OnWatcherChanged;
        _watcher.Changed -= OnWatcherChanged;
        _watcher.Renamed -= OnWatcherRenamed;
        _watcher.Error -= OnWatcherError;
        _watcher.Dispose();
        _watcher = null;
    }

    private void OnWatcherChanged(object sender, FileSystemEventArgs e)
    {
        if (Volatile.Read(ref _suspendWatcherNotifications) > 0)
        {
            return;
        }

        // A folder "changed" when Windows writes its date, often late; what happened inside it has its own event.
        if (e.ChangeType == WatcherChangeTypes.Changed && Directory.Exists(e.FullPath))
        {
            return;
        }

        Interlocked.Exchange(ref _hasPendingExternalChanges, 1);
    }

    private void OnWatcherRenamed(object sender, RenamedEventArgs e)
    {
        OnWatcherChanged(sender, e);
    }

    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        ReportError("The content browser watcher encountered an error.", e.GetException());
    }

    private void ReportError(string message, Exception ex)
    {
#if DEBUG
        string fullMessage = ex == null ? message : $"{message}\n{ex}";
#else
        string fullMessage = ex == null ? message : $"{message}\n{ex.Message}";
#endif
        ErrorOccurred?.Invoke(fullMessage);
    }

    private static string GetRenameTargetPath(ContentItem item, string newName)
    {
        string sanitizedName = newName.Trim();
        if (!item.IsDirectory && string.IsNullOrEmpty(Path.GetExtension(sanitizedName)))
        {
            sanitizedName += item.Extension;
        }

        string parentDirectory = item.Parent != null
            ? item.Parent.FullPath
            : Path.GetDirectoryName(item.FullPath) ?? string.Empty;

        return Path.Combine(parentDirectory, sanitizedName);
    }

    private static string GetRenameTargetPath(string sourcePath, bool isDirectory, string newName)
    {
        string sanitizedName = newName.Trim();
        if (!isDirectory && string.IsNullOrEmpty(Path.GetExtension(sanitizedName)))
        {
            sanitizedName += Path.GetExtension(sourcePath);
        }

        string parentDirectory = Path.GetDirectoryName(sourcePath) ?? string.Empty;
        return Path.Combine(parentDirectory, sanitizedName);
    }

    private static string GetUniqueDestinationPath(string targetDirectory, string itemName, bool isDirectory)
    {
        string baseName = isDirectory ? itemName : Path.GetFileNameWithoutExtension(itemName);
        string extension = isDirectory ? string.Empty : Path.GetExtension(itemName);
        string candidate = Path.Combine(targetDirectory, itemName);
        int suffix = 1;

        while (Directory.Exists(candidate) || File.Exists(candidate))
        {
            string uniqueName = isDirectory
                ? $"{baseName} ({suffix++})"
                : $"{baseName} ({suffix++}){extension}";
            candidate = Path.Combine(targetDirectory, uniqueName);
        }

        return candidate;
    }

    private static string GetUniqueDestinationPath(string targetDirectory, string itemName, bool isDirectory, HashSet<string> reservedPaths)
    {
        string candidate = GetUniqueDestinationPath(targetDirectory, itemName, isDirectory);
        while (reservedPaths.Contains(candidate))
        {
            string baseName = isDirectory ? Path.GetFileName(candidate) : Path.GetFileNameWithoutExtension(candidate);
            string extension = isDirectory ? string.Empty : Path.GetExtension(candidate);
            candidate = Path.Combine(targetDirectory, isDirectory
                ? $"{baseName} Copy"
                : $"{baseName} Copy{extension}");
            candidate = GetUniqueDestinationPath(targetDirectory, Path.GetFileName(candidate), isDirectory);
        }

        reservedPaths.Add(candidate);
        return candidate;
    }

    private List<AssetInfo> CaptureAssetEntriesUnderPaths(IReadOnlyList<string> sourcePaths)
    {
        var assetEntries = new List<AssetInfo>();
        if (string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            return assetEntries;
        }

        foreach (var assetInfo in AssetCatalog.AssetInfos)
        {
            string assetFullPath = Path.Combine(EngineEnvironment.ProjectPath, assetInfo.FileName);
            for (int i = 0; i < sourcePaths.Count; i++)
            {
                if (!IsSamePathOrDescendant(assetFullPath, sourcePaths[i]))
                {
                    continue;
                }

                assetEntries.Add(CloneAssetInfo(assetInfo));
                break;
            }
        }

        return assetEntries;
    }

    private static List<AssetInfo> BuildMovedAssetEntries(IReadOnlyList<AssetInfo> previousAssetEntries, IReadOnlyList<PathMove> pathMoves, bool renameTopLevelFile)
    {
        var movedAssetEntries = new List<AssetInfo>(previousAssetEntries.Count);
        if (string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            return movedAssetEntries;
        }

        for (int i = 0; i < previousAssetEntries.Count; i++)
        {
            var movedAssetEntry = CloneAssetInfo(previousAssetEntries[i]);
            string assetFullPath = Path.Combine(EngineEnvironment.ProjectPath, movedAssetEntry.FileName);
            for (int j = 0; j < pathMoves.Count; j++)
            {
                var pathMove = pathMoves[j];
                if (!IsSamePathOrDescendant(assetFullPath, pathMove.SourcePath))
                {
                    continue;
                }

                string relativeSuffix = assetFullPath.Length == pathMove.SourcePath.Length
                    ? string.Empty
                    : assetFullPath[pathMove.SourcePath.Length..].TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string newFullPath = string.IsNullOrWhiteSpace(relativeSuffix)
                    ? pathMove.DestinationPath
                    : Path.Combine(pathMove.DestinationPath, relativeSuffix);
                movedAssetEntry.FileName = EditorAssetImportService.GetRelativeProjectPath(newFullPath);
                if (renameTopLevelFile && !pathMove.IsDirectory && relativeSuffix.Length == 0)
                {
                    movedAssetEntry.Name = Path.GetFileNameWithoutExtension(newFullPath);
                }

                break;
            }

            movedAssetEntries.Add(movedAssetEntry);
        }

        return movedAssetEntries;
    }

    private bool TryRemoveAssetEntries(IReadOnlyList<AssetInfo> assetEntries)
    {
        var removed = new List<AssetInfo>();
        try
        {
            for (int i = 0; i < assetEntries.Count; i++)
            {
                if (EditorAssetCatalogService.TryRemoveEntry(assetEntries[i].Id, out var assetInfo))
                {
                    removed.Add(assetInfo);
                }
            }

            if (removed.Count > 0)
            {
                SaveCatalog();
            }

            return true;
        }
        catch (Exception ex)
        {
            for (int i = 0; i < removed.Count; i++)
            {
                EditorAssetCatalogService.RestoreEntry(removed[i]);
            }

            ReportError("Cannot update the asset catalog.", ex);
            return false;
        }
    }

    private bool TryRestoreAssetEntries(IReadOnlyList<AssetInfo> assetEntries)
    {
        var added = new List<Guid>();
        try
        {
            for (int i = 0; i < assetEntries.Count; i++)
            {
                if (AssetCatalog.Get(assetEntries[i].Id) != null)
                {
                    continue;
                }

                EditorAssetCatalogService.RestoreEntry(CloneAssetInfo(assetEntries[i]));
                added.Add(assetEntries[i].Id);
            }

            if (added.Count > 0)
            {
                SaveCatalog();
            }

            return true;
        }
        catch (Exception ex)
        {
            for (int i = 0; i < added.Count; i++)
            {
                EditorAssetCatalogService.TryRemoveEntry(added[i], out _);
            }

            ReportError("Cannot restore the asset catalog.", ex);
            return false;
        }
    }

    private bool TryReplaceAssetEntries(IReadOnlyList<AssetInfo> previousAssetEntries, IReadOnlyList<AssetInfo> nextAssetEntries)
    {
        try
        {
            for (int i = 0; i < previousAssetEntries.Count; i++)
            {
                EditorAssetCatalogService.TryRemoveEntry(previousAssetEntries[i].Id, out _);
            }

            for (int i = 0; i < nextAssetEntries.Count; i++)
            {
                EditorAssetCatalogService.RestoreEntry(CloneAssetInfo(nextAssetEntries[i]));
            }

            if (previousAssetEntries.Count > 0 || nextAssetEntries.Count > 0)
            {
                SaveCatalog();
            }

            return true;
        }
        catch (Exception ex)
        {
            // The save failed, AssetInfos.json held by another program for one: the catalog in memory goes back too.
            for (int i = 0; i < nextAssetEntries.Count; i++)
            {
                EditorAssetCatalogService.TryRemoveEntry(nextAssetEntries[i].Id, out _);
            }

            for (int i = 0; i < previousAssetEntries.Count; i++)
            {
                EditorAssetCatalogService.RestoreEntry(CloneAssetInfo(previousAssetEntries[i]));
            }

            ReportError("Cannot save AssetInfos.json, the asset catalog is unchanged.", ex);
            return false;
        }
    }

    private static AssetInfo CloneAssetInfo(AssetInfo assetInfo)
    {
        return new AssetInfo(assetInfo.Id)
        {
            Name = assetInfo.Name,
            FileName = assetInfo.FileName,
            AssetType = assetInfo.AssetType,
        };
    }

    private bool TryMovePathsToTrash(IReadOnlyList<string> sourcePaths, out List<ContentBrowserTrashEntry> trashEntries)
    {
        trashEntries = new List<ContentBrowserTrashEntry>();
        try
        {
            using (SuspendWatcherNotifications())
            {
                for (int i = 0; i < sourcePaths.Count; i++)
                {
                    if (!_trashService.TryMoveToTrash(sourcePaths[i], out var trashEntry))
                    {
                        throw new IOException($"Failed to move '{sourcePaths[i]}' to trash.");
                    }

                    trashEntries.Add(trashEntry);
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            ReportError(DescribeRollback("Cannot move items to the editor trash.", PutBackFromTrash(trashEntries)), ex);
            return false;
        }
    }

    private bool TryMovePathsToTrash(IReadOnlyList<ContentBrowserTrashEntry> trashEntries)
    {
        var moved = new List<ContentBrowserTrashEntry>(trashEntries.Count);
        try
        {
            using (SuspendWatcherNotifications())
            {
                for (int i = 0; i < trashEntries.Count; i++)
                {
                    var entry = trashEntries[i];
                    // Already there: it could not be put back when an earlier attempt was rolled back.
                    if (entry.IsInTrash && PathExists(entry.StoragePath))
                    {
                        continue;
                    }

                    if (!_trashService.TryMoveToTrash(entry))
                    {
                        throw new IOException($"Failed to move '{entry.OriginalPath}' to trash.");
                    }

                    moved.Add(entry);
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            var stuck = PutBackFromTrash(moved);
            ReportError(DescribeRollback("Cannot move items to the editor trash.", stuck), ex);
            return false;
        }
    }

    // Restores every entry to its original path, or under a free name when that path is taken: nothing is replaced.
    private bool TryRestoreTrashEntries(IReadOnlyList<ContentBrowserTrashEntry> trashEntries)
    {
        var renamed = new List<string>();
        try
        {
            // The original paths are reserved first: a free name must not be one another entry goes back to.
            var reservedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < trashEntries.Count; i++)
            {
                reservedPaths.Add(trashEntries[i].OriginalPath);
                // A new restore chooses its names again.
                if (trashEntries[i].IsInTrash)
                {
                    trashEntries[i].ScreenReferenceEdits.Clear();
                }
            }

            using (SuspendWatcherNotifications())
            {
                for (int i = 0; i < trashEntries.Count; i++)
                {
                    var entry = trashEntries[i];
                    // Already out: it could not go back when an earlier attempt was rolled back.
                    if (!entry.IsInTrash && PathExists(entry.CurrentPath))
                    {
                        continue;
                    }

                    string destinationPath = PathExists(entry.OriginalPath)
                        ? GetFreeRestorePath(entry, reservedPaths)
                        : entry.OriginalPath;
                    if (!_trashService.TryRestore(entry, destinationPath))
                    {
                        IsRefusedForGood |= !PathExists(entry.StoragePath);
                        throw new IOException($"Failed to restore '{entry.OriginalPath}' from trash.");
                    }

                    RecordTakenPath(entry);
                    if (destinationPath != entry.OriginalPath)
                    {
                        renamed.Add($"'{entry.OriginalPath}' -> '{destinationPath}'");
                    }
                }

                if (renamed.Count > 0)
                {
                    RestoredScreenReferences.Retarget(trashEntries, EngineEnvironment.ProjectPath);
                }
            }
        }
        catch (Exception ex)
        {
            var stuck = PutBackIntoTrash(trashEntries);
            ReportError(DescribeRollback("Cannot restore items from the editor trash.", stuck), ex);
            return false;
        }

        if (renamed.Count > 0)
        {
            WarningOccurred?.Invoke($"Restored under a new name, the original one is taken:\n{string.Join("\n", renamed)}");
        }

        return true;
    }

    private static string GetFreeRestorePath(ContentBrowserTrashEntry entry, HashSet<string> reservedPaths)
    {
        string directory = Path.GetDirectoryName(entry.OriginalPath)!;
        string name = Path.GetFileName(entry.OriginalPath);
        string baseName = entry.IsDirectory ? name : Path.GetFileNameWithoutExtension(name);
        string extension = entry.IsDirectory ? string.Empty : Path.GetExtension(name);
        string candidate;
        int suffix = 2;
        do
        {
            candidate = Path.Combine(directory, $"{baseName}_{suffix++}{extension}");
        }
        while (PathExists(candidate) || IsHeldByCatalog(candidate) || !reservedPaths.Add(candidate));

        return candidate;
    }

    // An entry whose file was removed outside the editor still holds its path: two entries must not share one.
    private static bool IsHeldByCatalog(string path)
    {
        foreach (var assetInfo in AssetCatalog.AssetInfos)
        {
            if (IsSamePathOrDescendant(Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath, assetInfo.FileName)), path))
            {
                return true;
            }
        }

        return false;
    }

    // The catalog entries of the deleted items, under the names those items have now; same ids.
    private static List<AssetInfo> AtCurrentPaths(IReadOnlyList<AssetInfo> assetEntries, IReadOnlyList<ContentBrowserTrashEntry> trashEntries)
    {
        var moves = new List<PathMove>();
        for (int i = 0; i < trashEntries.Count; i++)
        {
            var entry = trashEntries[i];
            if (entry.CurrentPath != entry.OriginalPath)
            {
                moves.Add(new PathMove(entry.OriginalPath, entry.CurrentPath, entry.IsDirectory));
            }
        }

        return moves.Count == 0
            ? assetEntries.ToList()
            : BuildMovedAssetEntries(assetEntries, moves, renameTopLevelFile: true);
    }

    // Undoes a move to the trash, item by item: one that cannot be put back does not stop the others.
    private List<string> PutBackFromTrash(IReadOnlyList<ContentBrowserTrashEntry> trashEntries)
    {
        var stuck = new List<string>();
        using (SuspendWatcherNotifications())
        {
            for (int i = trashEntries.Count - 1; i >= 0; i--)
            {
                var entry = trashEntries[i];
                try
                {
                    // Back to where it was moved from.
                    if (!_trashService.TryRestore(entry, entry.CurrentPath))
                    {
                        stuck.Add($"'{entry.CurrentPath}' stays in '{entry.StoragePath}'.");
                    }
                }
                catch (Exception ex)
                {
                    stuck.Add($"'{entry.CurrentPath}' stays in '{entry.StoragePath}': {ex.Message}");
                }
            }
        }

        return stuck;
    }

    // Undoes a restore, whole or partial: only the items that left the trash go back.
    private List<string> PutBackIntoTrash(IReadOnlyList<ContentBrowserTrashEntry> trashEntries)
    {
        var stuck = new List<string>();
        using (SuspendWatcherNotifications())
        {
            for (int i = trashEntries.Count - 1; i >= 0; i--)
            {
                var entry = trashEntries[i];
                if (entry.IsInTrash || !PathExists(entry.CurrentPath))
                {
                    continue;
                }

                try
                {
                    _trashService.TryMoveToTrash(entry);
                }
                catch (Exception ex)
                {
                    stuck.Add($"'{entry.CurrentPath}' was restored and cannot go back to '{entry.StoragePath}': {ex.Message}");
                }
            }
        }

        return stuck;
    }

    private void ReportRollbackFailures(List<string> stuck)
    {
        if (stuck.Count > 0)
        {
            ReportError(DescribeRollback("The operation failed.", stuck), null);
        }
    }

    private static string DescribeRollback(string message, List<string> stuck)
        => stuck.Count == 0 ? message : $"{message}\nThese items could not be put back:\n{string.Join("\n", stuck)}";

    private static string DescribeRollback(string message, List<string> stuck, List<string> modified)
    {
        string described = DescribeRollback(message, stuck);
        return modified.Count == 0
            ? described
            : $"{described}\nThese files were changed after they were written, they are kept:\n{string.Join("\n", modified)}";
    }

    private static List<string> GetTopLevelExistingPaths(IReadOnlyList<string> sourcePaths)
    {
        var normalizedPaths = new List<string>();
        if (sourcePaths == null)
        {
            return normalizedPaths;
        }

        for (int i = 0; i < sourcePaths.Count; i++)
        {
            string sourcePath = sourcePaths[i];
            if (string.IsNullOrWhiteSpace(sourcePath) || !PathExists(sourcePath))
            {
                continue;
            }

            string normalizedPath = Path.GetFullPath(sourcePath);
            bool skipPath = false;
            for (int j = normalizedPaths.Count - 1; j >= 0; j--)
            {
                string existingPath = normalizedPaths[j];
                if (IsSamePathOrDescendant(normalizedPath, existingPath))
                {
                    skipPath = true;
                    break;
                }

                if (IsSamePathOrDescendant(existingPath, normalizedPath))
                {
                    normalizedPaths.RemoveAt(j);
                }
            }

            if (!skipPath)
            {
                normalizedPaths.Add(normalizedPath);
            }
        }

        return normalizedPaths;
    }

    private static bool PathExists(string path)
        => Directory.Exists(path) || File.Exists(path);

    private static bool IsSamePathOrDescendant(string path, string rootPath)
    {
        // A catalog may write '/' where the disk says '\'. The lengths stay the same, so callers can still cut by them.
        path = path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
        rootPath = rootPath.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);

        if (string.Equals(path, rootPath, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string normalizedRootPath = rootPath.EndsWith(Path.DirectorySeparatorChar) || rootPath.EndsWith(Path.AltDirectorySeparatorChar)
            ? rootPath
            : rootPath + Path.DirectorySeparatorChar;
        return path.StartsWith(normalizedRootPath, StringComparison.OrdinalIgnoreCase);
    }

    private static List<PathMove> BuildPathMoves(IReadOnlyList<string> sourcePaths, string targetDirectoryPath)
    {
        var pathMoves = new List<PathMove>(sourcePaths.Count);
        var reservedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < sourcePaths.Count; i++)
        {
            string sourcePath = sourcePaths[i];
            bool isDirectory = Directory.Exists(sourcePath);
            string destinationPath = GetUniqueDestinationPath(targetDirectoryPath, Path.GetFileName(sourcePath), isDirectory, reservedPaths);
            pathMoves.Add(new PathMove(sourcePath, destinationPath, isDirectory));
        }

        return pathMoves;
    }

    private static List<string> BuildCopyDestinationPaths(IReadOnlyList<string> sourcePaths, string targetDirectoryPath)
    {
        var destinationPaths = new List<string>(sourcePaths.Count);
        var reservedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < sourcePaths.Count; i++)
        {
            string sourcePath = sourcePaths[i];
            bool isDirectory = Directory.Exists(sourcePath);
            destinationPaths.Add(GetUniqueDestinationPath(targetDirectoryPath, Path.GetFileName(sourcePath), isDirectory, reservedPaths));
        }

        return destinationPaths;
    }

    private bool TryApplyPathMoves(IReadOnlyList<PathMove> pathMoves)
        => TryMoveAll(pathMoves, reverse: false, "Cannot move");

    private bool TryApplyPathMovesReverse(IReadOnlyList<PathMove> pathMoves)
        => TryMoveAll(pathMoves, reverse: true, "Cannot restore");

    // Every item moves or none: what already moved goes back, in reverse order.
    private bool TryMoveAll(IReadOnlyList<PathMove> pathMoves, bool reverse, string failure)
    {
        var moved = new List<(string From, string To, bool IsDirectory)>(pathMoves.Count);
        using (SuspendWatcherNotifications())
        {
            for (int i = 0; i < pathMoves.Count; i++)
            {
                var pathMove = pathMoves[reverse ? pathMoves.Count - 1 - i : i];
                string from = reverse ? pathMove.DestinationPath : pathMove.SourcePath;
                string to = reverse ? pathMove.SourcePath : pathMove.DestinationPath;
                try
                {
                    MovePathExact(from, to, pathMove.IsDirectory);
                }
                catch (Exception ex)
                {
                    // Gone, or its place taken by another item; a locked file is neither.
                    IsRefusedForGood |= !PathExists(from)
                        || PathExists(to) && !string.Equals(from, to, StringComparison.OrdinalIgnoreCase);
                    var stuck = MoveBack(moved);
                    ReportError(DescribeRollback($"{failure} '{from}'.", stuck), ex);
                    if (stuck.Count > 0)
                    {
                        RefreshRootModel();
                    }

                    return false;
                }

                FollowTakenItems(from, to);
                moved.Add((from, to, pathMove.IsDirectory));
            }
        }

        return true;
    }

    private List<string> MoveBack(List<(string From, string To, bool IsDirectory)> moved)
    {
        var stuck = new List<string>();
        for (int i = moved.Count - 1; i >= 0; i--)
        {
            var (from, to, isDirectory) = moved[i];
            try
            {
                MovePathExact(to, from, isDirectory);
                FollowTakenItems(to, from);
            }
            catch (Exception ex)
            {
                stuck.Add($"'{from}' stays in '{to}': {ex.Message}");
            }
        }

        return stuck;
    }

    private bool TryApplyCopies(IReadOnlyList<string> sourcePaths, IReadOnlyList<string> destinationPaths,
        EditorCreatedPaths created)
    {
        using (SuspendWatcherNotifications())
        {
            for (int i = 0; i < sourcePaths.Count; i++)
            {
                try
                {
                    CopyPathExact(sourcePaths[i], destinationPaths[i], Directory.Exists(sourcePaths[i]));
                }
                catch (Exception ex)
                {
                    var stuck = new List<string>();
                    var modified = new List<string>();
                    RemoveCreated(created, stuck, modified);
                    ReportError(DescribeRollback($"Cannot copy '{sourcePaths[i]}'.", stuck, modified), ex);
                    if (stuck.Count > 0)
                    {
                        RefreshRootModel();
                    }

                    return false;
                }
            }
        }

        return true;
    }

    private static void MovePathExact(string sourcePath, string destinationPath, bool isDirectory)
    {
        string destinationDirectory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(destinationDirectory))
        {
            Directory.CreateDirectory(destinationDirectory);
        }

        // Windows compares the two names without their case and may refuse the move: it goes through a free name.
        if (!string.Equals(sourcePath, destinationPath, StringComparison.Ordinal)
            && string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
        {
            string temporaryPath = sourcePath + "." + Guid.NewGuid().ToString("N") + ".renaming";
            MovePath(sourcePath, temporaryPath, isDirectory);
            try
            {
                MovePath(temporaryPath, destinationPath, isDirectory);
            }
            catch
            {
                MovePath(temporaryPath, sourcePath, isDirectory);
                throw;
            }

            return;
        }

        MovePath(sourcePath, destinationPath, isDirectory);
    }

    private static void MovePath(string sourcePath, string destinationPath, bool isDirectory)
    {
        if (isDirectory)
        {
            Directory.Move(sourcePath, destinationPath);
            return;
        }

        File.Move(sourcePath, destinationPath);
    }

    private static void CopyPathExact(string sourcePath, string destinationPath, bool isDirectory)
    {
        string destinationDirectory = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrWhiteSpace(destinationDirectory))
        {
            Directory.CreateDirectory(destinationDirectory);
        }

        if (isDirectory)
        {
            CopyDirectory(sourcePath, destinationPath);
            return;
        }

        EditorCreatedPaths.Write(destinationPath, () => File.Copy(sourcePath, destinationPath));
    }

    private void DiscardImported(EditorCreatedPaths created, DirectorySnapshot snapshotBefore, string directoryPath,
        List<string> stuck, List<string> modified)
    {
        var addedAssetEntries = GetAddedAssetEntries(snapshotBefore, CaptureDirectorySnapshot(directoryPath));
        RemoveAddedEntries(addedAssetEntries);
        using (SuspendWatcherNotifications())
        {
            RemoveCreated(created, stuck, modified);
        }

        if (addedAssetEntries.Count > 0)
        {
            // A step of the import may have saved the catalog before another one failed.
            try
            {
                SaveCatalog();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Logs.WriteWarning($"AssetInfos.json could not be saved after a failed import: {ex.Message}");
            }
        }
    }

    // Removes what was recorded and nothing else: a file that has changed since stays, a folder goes only when empty.
    private void RemoveCreated(EditorCreatedPaths created, List<string> stuck, List<string> modified)
        => RemoveCreated(created, created.Files, created.Directories, stuck, modified);

    private void RemoveCreated(EditorCreatedPaths created, IEnumerable<string> files, IEnumerable<string> directories,
        List<string> stuck, List<string> modified)
    {
        foreach (string file in files)
        {
            if (!File.Exists(file))
            {
                continue;
            }

            if (!created.IsUnchanged(file))
            {
                modified.Add(file);
                continue;
            }

            try
            {
                DiscardFile(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                stuck.Add($"'{file}': {ex.Message}");
            }
        }

        foreach (string directory in directories)
        {
            try
            {
                if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
                {
                    Directory.Delete(directory);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                stuck.Add($"'{directory}': {ex.Message}");
            }
        }
    }

    // To the editor trash when it can take the file, deleted otherwise.
    private void DiscardFile(string file)
    {
        try
        {
            if (_trashService.TryMoveToTrash(file, out _))
            {
                return;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Logs.WriteWarning($"'{file}' could not go to the editor trash, it is deleted: {ex.Message}");
        }

        // The copy of a read-only source is read-only itself.
        File.SetAttributes(file, File.GetAttributes(file) & ~FileAttributes.ReadOnly);
        File.Delete(file);
    }

    private static void RemoveAddedEntries(IReadOnlyList<AssetInfo> addedAssetEntries)
    {
        for (int i = 0; i < addedAssetEntries.Count; i++)
        {
            EditorAssetCatalogService.TryRemoveEntry(addedAssetEntries[i].Id, out _);
        }
    }

    // An asset file says which asset it is in its "id" (ADR-0577): a copy takes the id of its own catalog entry. Only the
    // id is rewritten, the rest of the file stays byte for byte.
    private static void GiveCopiesTheirOwnId(IReadOnlyList<AssetInfo> copies)
    {
        for (int i = 0; i < copies.Count; i++)
        {
            string path = Path.Combine(EngineEnvironment.ProjectPath, copies[i].FileName);
            if (string.Equals(Path.GetExtension(path), Constants.FileNameExtensions.MaterialGraph, StringComparison.OrdinalIgnoreCase))
            {
                ForgetGeneratedFiles(path);
                continue;
            }

            if (!TryReadOwnId(path, out string text, out string ownId))
            {
                continue;
            }

            string pattern = $"(\"id\"\\s*:\\s*\"){Regex.Escape(ownId)}\"";
            string rewritten = Regex.Replace(text, pattern, $"${{1}}{copies[i].Id}\"");
            EditorCreatedPaths.Write(path, () => File.WriteAllBytes(path, Encoding.UTF8.GetBytes(rewritten)));
        }
    }

    // A material graph names the files it generates (ADR-0659), and saving a copy that kept the names would replace those
    // of the original: the copy names none, and generates its own. Only the two ids are rewritten.
    private static void ForgetGeneratedFiles(string path)
    {
        string text;
        try
        {
            text = StrictUtf8.GetString(File.ReadAllBytes(path));
        }
        catch (DecoderFallbackException exception)
        {
            Logs.WriteWarning($"'{path}' is not UTF-8: the copy still names the generated files of the original. {exception.Message}");
            return;
        }

        string rewritten = Regex.Replace(text, "(\"(?:shader|definition)_asset_id\"\\s*:\\s*\")[^\"]*\"", $"${{1}}{Guid.Empty}\"");
        if (rewritten != text)
        {
            EditorCreatedPaths.Write(path, () => File.WriteAllBytes(path, Encoding.UTF8.GetBytes(rewritten)));
        }
    }

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    // False for a file that is not a UTF-8 JSON object with a GUID under "id": it carries no identity of its own.
    private static bool TryReadOwnId(string path, out string text, out string ownId)
    {
        text = string.Empty;
        ownId = string.Empty;
        using (var reader = new StreamReader(path))
        {
            int first;
            do
            {
                first = reader.Read();
            }
            while (first >= 0 && char.IsWhiteSpace((char)first));

            if (first != '{')
            {
                return false;
            }
        }

        // Decoded with its byte order mark, if any, so that writing the text back keeps it. Strictly: writing back a text
        // that replaced bytes it could not read would alter the copy.
        try
        {
            text = StrictUtf8.GetString(File.ReadAllBytes(path));
        }
        catch (DecoderFallbackException exception)
        {
            Logs.WriteWarning($"'{path}' is not UTF-8: the copy keeps the id of the original. {exception.Message}");
            return false;
        }

        try
        {
            var id = JsonHelper.ParseObject(text.TrimStart('\uFEFF'))["id"];
            if (id?.Type != JTokenType.String || !Guid.TryParse((string)id, out _))
            {
                return false;
            }

            ownId = (string)id;
            return true;
        }
        catch (JsonReaderException)
        {
            return false;
        }
    }

    private void RegisterAssetsUnderPaths(IReadOnlyList<string> createdPaths, List<AssetInfo> addedAssetEntries)
    {
        bool changed = false;
        for (int i = 0; i < createdPaths.Count; i++)
        {
            RegisterAssetsUnderPath(createdPaths[i], addedAssetEntries, ref changed);
        }

        if (changed)
        {
            SaveCatalog();
        }
    }

    private void RegisterAssetsUnderPath(string path, List<AssetInfo> addedAssetEntries, ref bool changed)
    {
        if (Directory.Exists(path))
        {
            foreach (string filePath in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
            {
                RegisterAssetFile(filePath, addedAssetEntries, ref changed);
            }

            return;
        }

        if (File.Exists(path))
        {
            RegisterAssetFile(path, addedAssetEntries, ref changed);
        }
    }

    private static void RegisterAssetFile(string filePath, List<AssetInfo> addedAssetEntries, ref bool changed)
    {
        bool catalogChanged = EditorAssetImportService.EnsureFileAssetRegistered(filePath);
        if (!catalogChanged)
        {
            return;
        }

        string relativeFilePath = EditorAssetImportService.GetRelativeProjectPath(filePath);
        var assetInfo = AssetCatalog.GetByFileName(relativeFilePath)
            ?? AssetCatalog.GetByFileName(relativeFilePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (assetInfo == null)
        {
            return;
        }

        addedAssetEntries.Add(CloneAssetInfo(assetInfo));
        changed = true;
    }

    private static DirectorySnapshot CaptureDirectorySnapshot(string directoryPath)
    {
        var snapshot = new DirectorySnapshot();
        if (!Directory.Exists(directoryPath))
        {
            return snapshot;
        }

        foreach (string childDirectory in Directory.GetDirectories(directoryPath, "*", SearchOption.AllDirectories))
        {
            snapshot.Paths.Add(childDirectory);
        }

        foreach (string childFile in Directory.GetFiles(directoryPath, "*", SearchOption.AllDirectories))
        {
            snapshot.Paths.Add(childFile);
        }

        if (!string.IsNullOrWhiteSpace(EngineEnvironment.ProjectPath))
        {
            foreach (var assetInfo in AssetCatalog.AssetInfos)
            {
                string assetFullPath = Path.Combine(EngineEnvironment.ProjectPath, assetInfo.FileName);
                if (IsSamePathOrDescendant(assetFullPath, directoryPath))
                {
                    snapshot.AssetEntriesById[assetInfo.Id] = CloneAssetInfo(assetInfo);
                }
            }
        }

        return snapshot;
    }

    private static List<string> GetCreatedRootPaths(DirectorySnapshot snapshotBefore, DirectorySnapshot snapshotAfter)
    {
        var createdPaths = new List<string>();
        foreach (string path in snapshotAfter.Paths)
        {
            if (snapshotBefore.Paths.Contains(path))
            {
                continue;
            }

            bool hasCreatedParent = false;
            for (int i = 0; i < createdPaths.Count; i++)
            {
                if (IsSamePathOrDescendant(path, createdPaths[i]))
                {
                    hasCreatedParent = true;
                    break;
                }
            }

            if (!hasCreatedParent)
            {
                createdPaths.Add(path);
            }
        }

        return createdPaths;
    }

    // The files and folders to take back for an undo. A folder the operation created is taken as a whole only when all it
    // holds was created by it; else its recorded content is taken one by one and the folder stays.
    private static List<string> GetRecordedRootPaths(EditorCreatedPaths created)
    {
        var recorded = new HashSet<string>(created.Files.Concat(created.Directories), StringComparer.OrdinalIgnoreCase);
        var roots = new List<string>();
        foreach (string path in created.Directories.Reverse().Concat(created.Files))
        {
            if (roots.Exists(root => IsSamePathOrDescendant(path, root)) || !PathExists(path))
            {
                continue;
            }

            if (!Directory.Exists(path)
                || Directory.EnumerateFileSystemEntries(path, "*", SearchOption.AllDirectories).All(recorded.Contains))
            {
                roots.Add(path);
            }
        }

        return roots;
    }

    // An entry for a file that appeared during the import and that the import did not write belongs to someone else.
    private static bool IsNewFileNotWritten(AssetInfo entry, DirectorySnapshot snapshotBefore, EditorCreatedPaths created)
    {
        string path = Path.GetFullPath(Path.Combine(EngineEnvironment.ProjectPath, entry.FileName));
        return !snapshotBefore.Paths.Contains(path) && File.Exists(path) && !created.Files.Contains(path);
    }

    private static List<AssetInfo> GetAddedAssetEntries(DirectorySnapshot snapshotBefore, DirectorySnapshot snapshotAfter)
    {
        var addedAssetEntries = new List<AssetInfo>();
        foreach (var pair in snapshotAfter.AssetEntriesById)
        {
            if (!snapshotBefore.AssetEntriesById.ContainsKey(pair.Key))
            {
                addedAssetEntries.Add(CloneAssetInfo(pair.Value));
            }
        }

        return addedAssetEntries;
    }

    private static List<string> GetDestinationPaths(IReadOnlyList<PathMove> pathMoves)
    {
        var destinationPaths = new List<string>(pathMoves.Count);
        for (int i = 0; i < pathMoves.Count; i++)
        {
            destinationPaths.Add(pathMoves[i].DestinationPath);
        }

        return destinationPaths;
    }

    private static bool IsSameOrInside(string path, string directory)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)) + Path.DirectorySeparatorChar;
        return (Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar)
            .StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsHidden(string path)
        => Path.GetFileName(path).StartsWith('.') || (File.GetAttributes(path) & FileAttributes.Hidden) != 0;

    private static void CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        EditorCreatedPaths.CreateDirectory(destinationDirectory);

        foreach (string filePath in Directory.GetFiles(sourceDirectory))
        {
            // The rest of a stopped write is hidden in the browser: the author would copy it without seeing it.
            if (SafeFileWrite.IsLeftover(filePath))
            {
                continue;
            }

            string destinationFilePath = Path.Combine(destinationDirectory, Path.GetFileName(filePath));
            EditorCreatedPaths.Write(destinationFilePath, () => File.Copy(filePath, destinationFilePath));
        }

        foreach (string directoryPath in Directory.GetDirectories(sourceDirectory))
        {
            string destinationChildPath = Path.Combine(destinationDirectory, Path.GetFileName(directoryPath));
            CopyDirectory(directoryPath, destinationChildPath);
        }
    }

    private sealed class WatcherNotificationScope : IDisposable
    {
        private readonly FileOperationService _owner;

        public WatcherNotificationScope(FileOperationService owner)
        {
            _owner = owner;
        }

        public void Dispose()
        {
            _owner.ResumeWatcherNotifications();
        }
    }

    private sealed class DirectorySnapshot
    {
        public HashSet<string> Paths { get; } = new(StringComparer.OrdinalIgnoreCase);

        public Dictionary<Guid, AssetInfo> AssetEntriesById { get; } = new();
    }

    private sealed class TakenPath(string itemPath, long takenAt)
    {
        public string ItemPath { get; set; } = itemPath;

        public long TakenAt { get; } = takenAt;
    }

    private sealed class PathMove
    {
        public PathMove(string sourcePath, string destinationPath, bool isDirectory)
        {
            SourcePath = sourcePath;
            DestinationPath = destinationPath;
            IsDirectory = isDirectory;
        }

        public string SourcePath { get; }

        public string DestinationPath { get; }

        public bool IsDirectory { get; }
    }
}