using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CasaEngine.Editor.Controls;
using CasaEngine.EditorServices;
using CasaEngine.Engine.Environment;
using CasaEngine.Framework.Assets;

namespace CasaEngine.Editor.ContentBrowser.Services;

/// <summary>
/// Asks, before an import, what to do with the files whose name is already that of a source in the folder that made a
/// model: reimport that model, import a second one, or nothing at all (D8 of add-model-reimport). One question for all
/// the files of the import.
/// </summary>
internal static class ModelImportConflicts
{
    private const int Replace = 0;
    private const int KeepBoth = 1;
    private const int Cancel = 2;
    private static readonly string[] Labels = ["Replace", "Keep Both", "Cancel"];

    /// <summary>
    /// Calls <paramref name="import"/> and <paramref name="reimport"/> at once when nothing is in conflict, otherwise once
    /// the question is answered; neither is called for Cancel.
    /// </summary>
    public static void Import(IReadOnlyList<string> paths, string folderPath, ModelReimportHost host,
        EditorMessageBoxes messageBoxes, Action<string[]> import, Action<ModelReimportTarget, string> reimport)
    {
        var all = paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var conflicts = host == null ? [] : all.Where(path => FindModel(path, folderPath) != null).ToList();
        if (conflicts.Count == 0)
        {
            import(all);
            return;
        }

        string names = string.Join(", ", conflicts.Select(path => $"'{Path.GetFileName(path)}'").Distinct(StringComparer.OrdinalIgnoreCase));
        string message = $"Already in this folder, with the model made of it: {names}."
            + "\n\nReplace reimports the model from the file you chose. Keep Both imports it as a new model.";

        // Several files of one name would reimport the same model one after the other, the last one winning.
        var ambiguous = conflicts.GroupBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .SelectMany(group => group)
            .ToList();
        string ambiguousList = string.Join("\n", ambiguous);
        if (ambiguous.Count > 0)
        {
            message += $"\n\nThese files have the same name, so Replace does nothing for them:\n{ambiguousList}";
        }

        messageBoxes.Show("Import", message, Labels, KeepBoth, Cancel, answer =>
        {
            if (answer == KeepBoth)
            {
                import(all);
            }
            else if (answer == Replace)
            {
                ReplaceModels(all.Except(conflicts).ToArray(), conflicts.Except(ambiguous).ToList(), folderPath, host,
                    messageBoxes, import, reimport);
                if (ambiguous.Count > 0)
                {
                    messageBoxes.ShowMessage("Reimport",
                        $"Not replaced, nothing was written over: these files have the same name. Choose one of them with Reimport From...\n{ambiguousList}");
                }
            }
        });
    }

    private static void ReplaceModels(string[] others, List<string> conflicts, string folderPath, ModelReimportHost host,
        EditorMessageBoxes messageBoxes, Action<string[]> import, Action<ModelReimportTarget, string> reimport)
    {
        if (others.Length > 0)
        {
            import(others);
        }

        if (conflicts.Count > 0 && ModelReimport.Refusal(host, []) is { } refusal)
        {
            messageBoxes.ShowMessage("Reimport", refusal);
            return;
        }

        foreach (string path in conflicts)
        {
            // Found again: the files imported above, or the one reimported before, may have changed what is known.
            if (FindModel(path, folderPath) is { } target)
            {
                reimport(target, path);
            }
        }
    }

    // The files of the project ignore case, as Windows does, and the catalog does not.
    private static AssetInfo FindSource(string projectDirectory, string fullPath)
    {
        string relative = Path.GetRelativePath(projectDirectory, fullPath);
        return AssetCatalog.GetByFileName(relative)
            ?? AssetCatalog.AssetInfos.FirstOrDefault(entry => string.Equals(
                entry.FileName.Replace('/', '\\'), relative.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The model made of the source of that name in the folder; null when there is none.</summary>
    private static ModelReimportTarget FindModel(string path, string folderPath)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        if (EngineEnvironment.ProjectPath is not { } projectDirectory
            || FindSource(projectDirectory, Path.Combine(folderPath, Path.GetFileName(path))) is not { } source)
        {
            return null;
        }

        string existing = Path.Combine(projectDirectory, source.FileName);
        if (!File.Exists(existing)
            || ModelReimportTarget.Find(existing) is not { } target
            || target.SourceId != source.Id
            || AssetCatalog.Get(target.ModelId) is not { } model
            || !File.Exists(Path.Combine(projectDirectory, model.FileName)))
        {
            return null;
        }

        return target;
    }
}
