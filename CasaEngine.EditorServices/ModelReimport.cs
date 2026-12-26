using CasaEngine.Core.Logging;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;
using System.Text;

namespace CasaEngine.EditorServices;

/// <summary>What the reimport needs from the editor it runs in.</summary>
public sealed class ModelReimportHost
{
    /// <summary>Play or pause: the game holds the assets, nothing is reimported.</summary>
    public required Func<bool> IsPlaySessionActive { get; init; }

    /// <summary>The open documents with unsaved changes: their title and the file each one saves.</summary>
    public required Func<IEnumerable<(string Title, string FullPath)>> ModifiedDocuments { get; init; }

    /// <summary>Shows the changed assets in the worlds and documents; throws when a new file cannot be loaded.</summary>
    public required Action<IReadOnlyCollection<Guid>> ReloadAssets { get; init; }
}

/// <summary>A reimport that wrote something: the history entry of the editor takes it back and does it again.</summary>
public sealed class AppliedModelReimport
{
    private readonly FileReplacement _replacement;
    private readonly IReadOnlyList<string> _paths;
    private readonly IReadOnlyCollection<Guid> _changedIds;

    internal AppliedModelReimport(FileReplacement replacement, IReadOnlyList<string> paths, IReadOnlyCollection<Guid> changedIds)
    {
        _replacement = replacement;
        _paths = paths;
        _changedIds = changedIds;
    }

    /// <summary>The files written or added, full paths.</summary>
    public IReadOnlyList<string> Paths => _paths;

    /// <summary>Whether the last refused undo or redo cannot succeed as the files are now.</summary>
    public bool IsRefusedForGood { get; private set; }

    public bool TryUndo(ModelReimportHost host, out string? error) => TrySwitch(host, _replacement.TryUndo, out error);

    public bool TryRedo(ModelReimportHost host, out string? error) => TrySwitch(host, _replacement.TryRedo, out error);

    private delegate bool Switch(out string? error);

    private bool TrySwitch(ModelReimportHost host, Switch apply, out string? error)
    {
        IsRefusedForGood = false;
        if ((error = ModelReimport.Refusal(host, _paths)) != null)
        {
            return false;
        }

        if (!apply(out error))
        {
            IsRefusedForGood = _replacement.IsRefusedForGood;
            return false;
        }

        try
        {
            host.ReloadAssets(_changedIds);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // The files are where they were asked to be: only what is shown is behind.
            Logs.WriteException(exception);
            error = $"The files were changed, but the model cannot be loaded: {exception.Message}";
        }

        return true;
    }
}

/// <summary>Computes and writes the reimport of a model, and says what it did (ADR-0514, ADR-0515).</summary>
public static class ModelReimport
{
    private const int ListedNames = 10;

    /// <summary>Why nothing may be written now; null when it may.</summary>
    public static string? Refusal(ModelReimportHost host, IEnumerable<string> writtenPaths)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (host.IsPlaySessionActive())
        {
            return "Stop Play first: the game holds the assets of the model.";
        }

        var written = writtenPaths.Select(Path.GetFullPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unsaved = host.ModifiedDocuments()
            .Where(document => written.Contains(Path.GetFullPath(document.FullPath)))
            .Select(document => $"'{document.Title}'")
            .ToList();
        return unsaved.Count == 0
            ? null
            : $"Save or close these documents first, their files would be written over: {string.Join(", ", unsaved)}.";
    }

    /// <summary>Computes the reimport without writing anything. Null, with the reason, when nothing can be reimported.</summary>
    public static ModelReimportPlan? Plan(ModelReimportTarget target, string originalPath, out string? error)
    {
        ArgumentNullException.ThrowIfNull(target);
        error = target.Refusal;
        if (error != null)
        {
            return null;
        }

        return target.IsRigged
            ? EditorAssetImportService.PlanRiggedModelReimport(target.SourceId, originalPath, out error)
            : EditorAssetImportService.PlanStaticModelReimport(target.SourceId, originalPath, out error);
    }

    /// <summary>The new model the plan makes because the import did not make the one of before; null when the model is kept.</summary>
    public static AssetInfo? NewModel(ModelReimportTarget target, ModelReimportPlan plan)
    {
        var made = plan.Record.Products.FirstOrDefault(product => product.Role is ImportedProductRole.StaticModel or ImportedProductRole.Model);
        return made == null || made.AssetId == target.ModelId
            ? null
            : plan.AddedEntries.FirstOrDefault(entry => entry.Id == made.AssetId);
    }

    /// <summary>
    /// Writes a plan that was just computed: nothing may run between the two, the files are not checked again. False, with the
    /// reason, when everything is left as it was. <paramref name="applied"/> is null when no file of the project changed.
    /// True with <paramref name="applied"/> set also when the new model cannot be loaded and the former files cannot be put
    /// back; <paramref name="message"/> says so.
    /// </summary>
    public static bool TryApply(ModelReimportHost host, ModelReimportTarget target, ModelReimportPlan plan, string originalPath,
        out AppliedModelReimport? applied, out string message)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(plan);
        applied = null;
        string projectDirectory = EngineEnvironment.ProjectPath
            ?? throw new InvalidOperationException("Project path is not configured.");

        var paths = plan.Files.Select(file => file.Path).ToList();
        if (Refusal(host, paths) is { } refusal)
        {
            message = refusal;
            return false;
        }

        // Before the write: the entries of the files that exist.
        var changedIds = paths.Select(path => AssetCatalog.GetByFileName(Path.GetRelativePath(projectDirectory, path))?.Id)
            .OfType<Guid>()
            .Concat(plan.AddedEntries.Select(entry => entry.Id))
            .Append(target.ModelId)
            .ToHashSet();

        if (!FileReplacement.TryApply(projectDirectory, plan.Files, plan.AddedEntries, plan.Record, out var replacement, out var error))
        {
            message = error!;
            return false;
        }

        // A record that alone is renewed is nothing the author did: no history entry.
        if (replacement!.HasChanges && (plan.Files.Count > 0 || plan.AddedEntries.Count > 0))
        {
            try
            {
                host.ReloadAssets(changedIds);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                Logs.WriteException(exception);
                if (TryTakeBack(host, replacement, changedIds, exception.Message, out message))
                {
                    return false;
                }

                // The new files are in place: the history entry stays, so that an undo can try again.
                applied = new AppliedModelReimport(replacement, paths, changedIds);
                Logs.WriteError($"[Reimport] {message}");
                return true;
            }

            applied = new AppliedModelReimport(replacement, paths, changedIds);
        }

        message = Describe(target, plan, applied != null);
        // The copy the project keeps is not where the source comes from: the remembered file stays.
        bool isProjectCopy = AssetCatalog.Get(target.SourceId) is { } source && string.Equals(
            Path.GetFullPath(originalPath), Path.GetFullPath(Path.Combine(projectDirectory, source.FileName)),
            StringComparison.OrdinalIgnoreCase);
        var warnings = isProjectCopy
            ? Array.Empty<string>()
            : ImportSourceStore.SaveOriginalPath(projectDirectory, target.SourceId, originalPath);
        if (warnings.Count > 0)
        {
            message += Environment.NewLine + string.Join(Environment.NewLine, warnings);
        }

        return true;
    }

    // False when the former files could not be put back; the message then says where their copies are.
    private static bool TryTakeBack(ModelReimportHost host, FileReplacement replacement, IReadOnlyCollection<Guid> changedIds,
        string reason, out string message)
    {
        if (!replacement.TryUndo(out var error))
        {
            replacement.LeaveCopiesToTheAuthor();
            // What the replacement says of its own attempt is not true of the reimport, which did write.
            message = $"The new model cannot be loaded ({reason}), and the former files could not be put back: "
                      + $"{error!.Replace("Nothing was changed: ", string.Empty).Replace("Nothing was changed. ", string.Empty).Replace("Nothing was changed, ", string.Empty).Replace(" Nothing was changed.", string.Empty)}"
                      + $"\n\nThe reimport is in the history of the Content Browser: undoing it tries again. Both the former and the new files are kept in '{replacement.KeptCopies}'.";
            return false;
        }

        try
        {
            host.ReloadAssets(changedIds);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Logs.WriteException(exception);
        }

        message = $"The new model cannot be loaded, the files were put back: {reason}";
        return true;
    }

    /// <summary>The message of a reimport: every note and warning; long lists of files go on in the log.</summary>
    private static string Describe(ModelReimportTarget target, ModelReimportPlan plan, bool changed)
    {
        var text = new StringBuilder(changed ? "The model was reimported." : "Already up to date.");
        var report = plan.Report;
        AddList(text, "Updated", report.Updated);
        AddList(text, "Added", report.Added);
        AddList(text, "Kept", report.Kept);
        AddList(text, "Not used any more, kept", report.Unused);
        // Each note also goes in the log, where it stays once the message is closed.
        if (!target.HasRecord)
        {
            AddNote(text, "Nothing says what the import made: the materials and images that are there are kept.");
        }

        foreach (var note in report.Notes)
        {
            AddNote(text, note);
        }

        if (!string.IsNullOrWhiteSpace(plan.Warning))
        {
            text.AppendLine().AppendLine().Append(plan.Warning);
            Logs.WriteWarning($"[Reimport] {plan.Warning}");
        }

        return text.ToString();
    }

    private static void AddNote(StringBuilder text, string note)
    {
        text.AppendLine().AppendLine().Append(note);
        Logs.WriteInfo($"[Reimport] {note}");
    }

    private static void AddList(StringBuilder text, string title, IReadOnlyList<string> names)
    {
        if (names.Count == 0)
        {
            return;
        }

        text.AppendLine().AppendLine().Append(title).Append(": ").AppendJoin(", ", names.Take(ListedNames));
        if (names.Count > ListedNames)
        {
            text.Append($" and {names.Count - ListedNames} more (see the log)");
            Logs.WriteInfo($"[Reimport] {title}: {string.Join(", ", names)}");
        }
    }
}
