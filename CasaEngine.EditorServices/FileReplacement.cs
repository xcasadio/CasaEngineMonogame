using System.Security.Cryptography;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;

namespace CasaEngine.EditorServices;

/// <summary>The content a file of the project must take; a file that does not exist is added.</summary>
public sealed record FileContent(string Path, byte[] Content);

/// <summary>
/// Replaces a set of files of the project all or nothing, and takes it back exactly. The old and new contents are kept in <c>.editor-trash/reimport/</c>, so that neither undo nor redo
/// reads the source again. Each file is written beside the final one, then exchanged with it. The catalog and
/// <c>ImportSources.json</c> go last; when something else changed them since, only the entries of this replacement are
/// taken out of them or put back.
/// The folder of the kept copies ignores itself in git. <see cref="DeleteKeptCopies"/> deletes them once no history can use them.
/// </summary>
public sealed class FileReplacement
{
    private const string CatalogFileName = "AssetInfos.json";
    private const string ListFileName = "files.txt";

    // The replacements this editor made. Another editor open on the same project has its own, in its own memory.
    private static readonly List<FileReplacement> Applied = new();

    private readonly string _projectDirectory;
    private readonly string _trashDirectory;
    private readonly string _keepDirectory;
    private readonly List<Item> _files = new();
    private readonly List<AssetInfo> _addedEntries;
    private Item? _records;
    private Item? _catalog;
    private Guid _recordSourceId;
    private ImportSourceRecord? _previousRecord;
    private ImportSourceRecord? _newRecord;
    private bool _isApplied;
    // Set once a file of the project may hold a new content that only the copies can take back.
    private bool _copiesNeeded;
    // Set for good once a message gave the author the copies as the only way back.
    private bool _copiesLeftToTheAuthor;
    // Set from the first exchange until the files are all switched or all put back: an exception may leave some of each.
    private bool _isExchangeUnfinished;

    // Called with the path of each file before it is exchanged; a test throws there to stop as a killed editor would.
    [ThreadStatic] internal static Action<string>? BeforeExchange;

    private FileReplacement(string projectDirectory, IReadOnlyList<AssetInfo> addedEntries)
    {
        _projectDirectory = Path.GetFullPath(projectDirectory);
        _trashDirectory = Path.Combine(_projectDirectory, ".editor-trash");
        _keepDirectory = Path.Combine(_trashDirectory, "reimport", Guid.NewGuid().ToString("N"));
        _addedEntries = addedEntries.ToList();
    }

    /// <summary>Whether the last refused switch cannot succeed as the files are now: one changed or disappeared since.</summary>
    internal bool IsRefusedForGood { get; private set; }

    /// <summary>The folder of the kept contents, relative to the project.</summary>
    internal string KeptCopies => Path.GetRelativePath(_projectDirectory, _keepDirectory);

    /// <summary>Whether something was written; false when every content was already there.</summary>
    public bool HasChanges => _files.Count > 0 || _records != null || _catalog != null;

    /// <summary>
    /// Writes <paramref name="files"/> (full paths inside the project), registers <paramref name="addedEntries"/> in the
    /// catalog and saves it, and replaces the record of <paramref name="record"/> in <c>ImportSources.json</c>. When one of
    /// these cannot be done, everything is left as it was and <paramref name="error"/> says why.
    /// </summary>
    public static bool TryApply(string projectDirectory, IReadOnlyList<FileContent> files, IReadOnlyList<AssetInfo> addedEntries,
        ImportSourceRecord? record, out FileReplacement? replacement, out string? error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectDirectory);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(addedEntries);

        replacement = null;
        var candidate = new FileReplacement(projectDirectory, addedEntries);
        try
        {
            if (!candidate.TryPrepare(files, record, out error) || !candidate.TrySwitch(forward: true, out error))
            {
                candidate.DropCopies();
                return false;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            candidate.DropCopies();
            error = $"Nothing was changed: {exception.Message}";
            return false;
        }

        replacement = candidate;
        Applied.Add(candidate);
        return true;
    }

    /// <summary>Puts the previous contents back and removes what was added; refused when a file changed since.</summary>
    public bool TryUndo(out string? error) => TrySwitch(forward: false, out error);

    /// <summary>Writes the new contents again, from the copies kept; refused when a file changed since.</summary>
    public bool TryRedo(out string? error) => TrySwitch(forward: true, out error);

    /// <summary>
    /// Deletes the copies of the replacements of this editor, to call once its history is lost (ADR-0525). The copies of another
    /// editor, of an editor that stopped, and those an error message gave the author are left. What cannot be deleted is logged and
    /// left; nothing is deleted through a link.
    /// </summary>
    internal static void DeleteKeptCopies()
    {
        foreach (var replacement in Applied)
        {
            replacement.DeleteCopies();
        }

        Applied.Clear();
    }

    /// <summary>The copies hold what the author has to take back by hand: they are never deleted.</summary>
    internal void LeaveCopiesToTheAuthor() => _copiesLeftToTheAuthor = true;

    // File by file, and only the files written here: what else is in the folder is not of this replacement.
    private void DeleteCopies()
    {
        if (_copiesLeftToTheAuthor || _isExchangeUnfinished)
        {
            return;
        }

        try
        {
            if (!Directory.Exists(_keepDirectory))
            {
                return;
            }

            for (var folder = _keepDirectory; !string.Equals(folder, Path.GetDirectoryName(_trashDirectory), StringComparison.OrdinalIgnoreCase);
                 folder = Path.GetDirectoryName(folder)!)
            {
                if ((File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
                {
                    Logs.WriteWarning($"[Reimport] '{folder}' is a link: the kept copies are left.");
                    return;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logs.WriteWarning($"[Reimport] The kept copies of '{_keepDirectory}' are left: {exception.Message}");
            return;
        }

        // With each copy, the hash of what was written in it; the list of the copies has none.
        var copies = _files.Append(_records).Append(_catalog).OfType<Item>()
            .SelectMany(item => new (string? Path, string? Hash)[] { (item.Before, item.BeforeHash), (item.After, item.AfterHash) })
            .Append((Path.Combine(_keepDirectory, ListFileName), null));
        bool isComplete = true;
        foreach (var (copy, hash) in copies)
        {
            if (copy == null)
            {
                continue;
            }

            try
            {
                if (hash != null && File.Exists(copy) && Hash(File.ReadAllBytes(copy)) != hash)
                {
                    isComplete = false;
                    Logs.WriteWarning($"[Reimport] The kept copy '{copy}' was changed: it is left.");
                    continue;
                }

                File.Delete(copy);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                isComplete = false;
                Logs.WriteWarning($"[Reimport] The kept copy '{copy}' is left: {exception.Message}");
            }
        }

        if (!isComplete)
        {
            return;
        }

        try
        {
            // Not recursive: a folder that holds something else stays.
            Directory.Delete(_keepDirectory);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Logs.WriteWarning($"[Reimport] The folder '{_keepDirectory}' is left: {exception.Message}");
        }
    }

    // Keeps every old and new content on the disk of the project before anything is touched.
    private bool TryPrepare(IReadOnlyList<FileContent> files, ImportSourceRecord? record, out string? error)
    {
        error = null;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // The project directory may come with its separator, and the root of a drive keeps it.
        string prefix = Path.EndsInDirectorySeparator(_projectDirectory)
            ? _projectDirectory
            : _projectDirectory + Path.DirectorySeparatorChar;
        foreach (var file in files)
        {
            string path = Path.GetFullPath(file.Path);
            if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                || !seen.Add(path))
            {
                error = $"Nothing was changed: '{file.Path}' is outside the project or listed twice.";
                return false;
            }

            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(file.Content))
            {
                _files.Add(Keep(path, file.Content, $"{_files.Count}"));
            }
        }

        if (record != null)
        {
            if (!ImportSourceStore.TryBuildRecords(_projectDirectory, record.SourceId, record, out var content,
                    out var previous, out error))
            {
                error = $"Nothing was changed. {error}";
                return false;
            }

            _recordSourceId = record.SourceId;
            _newRecord = record;
            _previousRecord = previous;
            string path = ImportSourceStore.GetPath(_projectDirectory);
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(content))
            {
                _records = Keep(path, content, "records");
            }
        }

        if (_addedEntries.Count > 0)
        {
            foreach (var entry in _addedEntries)
            {
                if (AssetCatalog.Get(entry.Id) != null || AssetCatalog.GetByFileName(entry.FileName) != null)
                {
                    error = $"Nothing was changed: the catalog already has an entry for '{entry.FileName}'.";
                    return false;
                }
            }

            _catalog = Keep(Path.Combine(_projectDirectory, CatalogFileName), SerializeCatalog(forward: true), "catalog");
        }

        WriteList();
        return true;
    }

    // Which file each pair of copies is, for an author whose editor stopped between two exchanges. Nothing reads it back.
    private void WriteList()
    {
        var kept = _files.Append(_records).Append(_catalog).OfType<Item>()
            // "added": the file did not exist, there is no .old copy and putting it back means removing it.
            .Select(item => $"{Path.GetFileNameWithoutExtension(item.After)}\t{Path.GetRelativePath(_projectDirectory, item.Path)}{(item.Before == null ? "\tadded" : string.Empty)}")
            .ToList();
        if (kept.Count > 0)
        {
            File.WriteAllLines(Path.Combine(_keepDirectory, ListFileName), kept);
        }
    }

    // The copies of a replacement that changed nothing serve no one.
    private void DropCopies()
    {
        if (_copiesNeeded || !Directory.Exists(_keepDirectory))
        {
            return;
        }

        try
        {
            Directory.Delete(_keepDirectory, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Left behind: the refusal is what matters.
        }
    }

    private Item Keep(string path, byte[] newContent, string name)
    {
        Directory.CreateDirectory(_keepDirectory);
        // The copies are of this computer: git takes none of them, whatever the project ignores.
        string ignore = Path.Combine(Path.GetDirectoryName(_keepDirectory)!, ".gitignore");
        if (!File.Exists(ignore))
        {
            File.WriteAllText(ignore, "*\n");
        }

        string? before = null;
        string beforeHash = string.Empty;
        if (File.Exists(path))
        {
            byte[] content = File.ReadAllBytes(path);
            before = Path.Combine(_keepDirectory, name + ".old");
            File.WriteAllBytes(before, content);
            beforeHash = Hash(content);
        }

        string after = Path.Combine(_keepDirectory, name + ".new");
        File.WriteAllBytes(after, newContent);
        return new Item(path, before, beforeHash, after, Hash(newContent));
    }

    private bool TrySwitch(bool forward, out string? error)
    {
        IsRefusedForGood = false;
        if (forward == _isApplied)
        {
            error = "Nothing was changed: the replacement is already in that state.";
            return false;
        }

        List<Write> writes;
        try
        {
            if (!TryPlan(forward, out writes, out error))
            {
                return false;
            }

            Stage(writes);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error = $"Nothing was changed: {exception.Message}";
            return false;
        }

        int done = 0;
        _copiesNeeded = true;
        _isExchangeUnfinished = true;
        try
        {
            for (; done < writes.Count; done++)
            {
                BeforeExchange?.Invoke(writes[done].Path);
                Exchange(writes[done]);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            var stuck = Restore(writes, done);
            _copiesNeeded = stuck.Count > 0;
            _copiesLeftToTheAuthor |= stuck.Count > 0;
            _isExchangeUnfinished = stuck.Count > 0;
            error = $"Cannot write '{writes[done].Path}': {exception.Message}"
                    + (stuck.Count == 0 ? " Nothing was changed." : " These files could not be put back:\n" + string.Join("\n", stuck));
            return false;
        }
        finally
        {
            foreach (var write in writes)
            {
                if (write.Staged != null)
                {
                    File.Delete(write.Staged);
                }
            }
        }

        // Once the files are in place: a failure leaves the catalog in memory as it was.
        foreach (var entry in _addedEntries)
        {
            if (forward)
            {
                EditorAssetCatalogService.Add(entry);
            }
            else
            {
                EditorAssetCatalogService.TryRemoveEntry(entry.Id, out _);
            }
        }

        _isApplied = forward;
        _isExchangeUnfinished = false;
        error = null;
        return true;
    }

    // What to write, after checking that nothing of the author would be written over.
    private bool TryPlan(bool forward, out List<Write> writes, out string? error)
    {
        writes = new List<Write>();
        var changed = new List<string>();
        var lost = _files.Append(_records).Append(_catalog).OfType<Item>()
            .Where(item => (forward ? item.After : item.Before) is { } copy && !File.Exists(copy))
            .Select(item => $"'{item.Path}'")
            .ToList();
        if (lost.Count > 0)
        {
            IsRefusedForGood = true;
            error = $"Nothing was changed, the kept copy is gone of: {string.Join(", ", lost)}.";
            return false;
        }

        foreach (var item in _files)
        {
            byte[]? current = Read(item.Path);
            string expected = forward ? item.BeforeHash : item.AfterHash;
            if ((current == null ? string.Empty : Hash(current)) != expected)
            {
                changed.Add($"'{item.Path}'");
                continue;
            }

            writes.Add(new Write(item.Path, ReadKept(item, forward), current, forward ? item.Before : item.After));
        }

        if (!forward)
        {
            foreach (var entry in _addedEntries)
            {
                var current = AssetCatalog.Get(entry.Id);
                if (current == null || current.FileName != entry.FileName || current.Name != entry.Name)
                {
                    changed.Add($"the catalog entry of '{entry.FileName}'");
                }
            }
        }
        else if (_addedEntries.Any(entry => AssetCatalog.Get(entry.Id) != null || AssetCatalog.GetByFileName(entry.FileName) != null))
        {
            changed.Add($"'{CatalogFileName}'");
        }

        if (_records != null)
        {
            byte[]? current = Read(_records.Path);
            byte[]? target;
            if ((current == null ? string.Empty : Hash(current)) == (forward ? _records.BeforeHash : _records.AfterHash))
            {
                target = ReadKept(_records, forward);
            }
            else if (ImportSourceStore.TryBuildRecords(_projectDirectory, _recordSourceId, forward ? _newRecord : _previousRecord,
                         out var merged, out var recorded, out string? recordError))
            {
                // Other sources may have changed; this one must still say what the replacement left.
                if (!ImportSourceStore.IsSame(recorded, forward ? _previousRecord : _newRecord))
                {
                    changed.Add($"the record of the imported source in '{ImportSourceStore.FileName}'");
                }

                target = merged;
            }
            else
            {
                error = $"Nothing was changed. {recordError}";
                return false;
            }

            writes.Add(new Write(_records.Path, target, current, forward ? _records.Before : _records.After));
        }

        if (changed.Count > 0)
        {
            IsRefusedForGood = true;
            error = $"Nothing was changed, changed since: {string.Join(", ", changed)}.";
            return false;
        }

        if (_catalog != null)
        {
            byte[]? current = Read(_catalog.Path);
            byte[]? target;
            if ((current == null ? string.Empty : Hash(current)) == (forward ? _catalog.BeforeHash : _catalog.AfterHash))
            {
                target = ReadKept(_catalog, forward);
            }
            else
            {
                target = SerializeCatalog(forward);
            }

            writes.Add(new Write(_catalog.Path, target, current, forward ? _catalog.Before : _catalog.After));
        }

        // Numbers of parts that are about to leave the files are reserved first: an editor stopped before the records are
        // written must not give them again.
        if (forward && _records != null && _files.Count > 0 && _newRecord != null
            && _newRecord.NextSlotIndex > (_previousRecord?.NextSlotIndex ?? 0))
        {
            var reservation = (_previousRecord ?? new ImportSourceRecord(_recordSourceId, _newRecord.MaterialTemplate,
                Array.Empty<ImportSourceProduct>(), 0)) with { NextSlotIndex = _newRecord.NextSlotIndex };
            if (!ImportSourceStore.TryBuildRecords(_projectDirectory, _recordSourceId, reservation, out var reserved, out _,
                    out string? recordError))
            {
                error = $"Nothing was changed. {recordError}";
                return false;
            }

            writes.Insert(0, new Write(_records.Path, reserved, Read(_records.Path), _records.Before));
        }

        error = null;
        return true;
    }

    // Every new content is on the disk beside its file before the first file changes.
    private static void Stage(List<Write> writes)
    {
        try
        {
            foreach (var write in writes)
            {
                if (write.Content == null)
                {
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(write.Path)!);
                write.Staged = $"{write.Path}.{Guid.NewGuid():N}.reimport-tmp";
                File.WriteAllBytes(write.Staged, write.Content);
            }
        }
        catch
        {
            foreach (var write in writes)
            {
                if (write.Staged != null)
                {
                    File.Delete(write.Staged);
                }
            }

            throw;
        }
    }

    private static void Exchange(Write write)
    {
        if (write.Staged == null)
        {
            File.Delete(write.Path);
        }
        else
        {
            File.Move(write.Staged, write.Path, true);
        }
    }

    // In the reverse order; what cannot be put back is named with the copy that holds its content.
    private static List<string> Restore(List<Write> writes, int done)
    {
        var stuck = new List<string>();
        for (int i = done - 1; i >= 0; i--)
        {
            var write = writes[i];
            string? staged = null;
            try
            {
                if (write.Previous == null)
                {
                    File.Delete(write.Path);
                }
                else
                {
                    staged = $"{write.Path}.{Guid.NewGuid():N}.reimport-tmp";
                    File.WriteAllBytes(staged, write.Previous);
                    File.Move(staged, write.Path, true);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                stuck.Add(write.PreviousCopy == null
                    ? $"'{write.Path}' (added): {exception.Message}"
                    : $"'{write.Path}', saved as '{write.PreviousCopy}': {exception.Message}");
                // What could not take its place is not left beside the file: the kept copy holds it.
                if (staged != null)
                {
                    TryDelete(staged);
                }
            }
        }

        return stuck;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Left behind: the refusal already names the file.
        }
    }

    private static byte[]? ReadKept(Item item, bool forward)
    {
        string? kept = forward ? item.After : item.Before;
        if (kept == null)
        {
            return null;
        }

        byte[] content = File.ReadAllBytes(kept);
        return Hash(content) == (forward ? item.AfterHash : item.BeforeHash)
            ? content
            : throw new IOException($"The kept copy '{kept}' has changed.");
    }

    private byte[] SerializeCatalog(bool forward) => EditorAssetCatalogService.Serialize(
        forward ? _addedEntries : Array.Empty<AssetInfo>(),
        forward ? new HashSet<Guid>() : _addedEntries.Select(entry => entry.Id).ToHashSet());

    private static byte[]? Read(string path) => File.Exists(path) ? File.ReadAllBytes(path) : null;

    private static string Hash(byte[] content) => Convert.ToHexString(SHA256.HashData(content));

    // Before is null for a file the replacement adds.
    private sealed record Item(string Path, string? Before, string BeforeHash, string After, string AfterHash);

    private sealed class Write(string path, byte[]? content, byte[]? previous, string? previousCopy)
    {
        public string Path { get; } = path;

        /// <summary>Null: the file is removed.</summary>
        public byte[]? Content { get; } = content;

        public byte[]? Previous { get; } = previous;
        public string? PreviousCopy { get; } = previousCopy;
        public string? Staged { get; set; }
    }
}
