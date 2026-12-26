using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using CasaEngine.EditorServices;
using Newtonsoft.Json;

namespace CasaEngine.Editor.ContentBrowser.Services;

/// <summary>A file name written in a restored <c>.uiscreen</c> and replaced because its target got a new name.</summary>
/// <param name="ScreenPath">Screen path inside the trash entry, empty when the entry is the screen itself.</param>
/// <param name="Property">JSON property holding the name.</param>
/// <param name="OriginalLiteral">JSON string as it was written.</param>
/// <param name="RestoredLiteral">JSON string written by the restore.</param>
internal sealed record ScreenReferenceEdit(string ScreenPath, string Property, string OriginalLiteral, string RestoredLiteral);

/// <summary>
/// Keeps a restored screen on the files restored with it when one of them had to take a new name. Only the file names
/// are rewritten, the rest of the <c>.uiscreen</c> keeps its bytes. The edits are taken back before the screen returns
/// to the trash, so the trashed copy always names the original files.
/// </summary>
internal static class RestoredScreenReferences
{
    private const string StringLiteral = "\"(?:\\\\.|[^\"\\\\])*\"";

    private static readonly Regex References = new(
        "\"(?<property>source_xaml_file|design_time_data_file)\"\\s*:\\s*(?<value>" + StringLiteral + ")"
        + "|\"(?<property>resource_files)\"\\s*:\\s*\\[(?:\\s*(?<value>" + StringLiteral + ")\\s*,?)*\\s*\\]",
        RegexOptions.Compiled);

    /// <summary>Rewrites the screens of the entries restored together, and records each edit on its entry.</summary>
    public static void Retarget(IReadOnlyList<ContentBrowserTrashEntry> entries, string projectPath)
    {
        foreach (var entry in entries)
        {
            foreach (string screenPath in GetScreens(entry))
            {
                string relativeScreenPath = entry.IsDirectory ? Path.GetRelativePath(entry.CurrentPath, screenPath) : string.Empty;
                string originalScreenPath = entry.IsDirectory ? Path.Combine(entry.OriginalPath, relativeScreenPath) : entry.OriginalPath;
                var edits = new List<ScreenReferenceEdit>();

                Rewrite(screenPath, (property, literal) =>
                {
                    string restored = Retarget(literal, originalScreenPath, screenPath, entries, projectPath);
                    if (restored != null)
                    {
                        edits.Add(new ScreenReferenceEdit(relativeScreenPath, property, literal, restored));
                    }

                    return restored;
                });

                entry.ScreenReferenceEdits.AddRange(edits);
            }
        }
    }

    /// <summary>Writes the recorded new names into the screens of an entry out of the trash.</summary>
    public static void Apply(ContentBrowserTrashEntry entry)
        => Replace(entry, edit => edit.OriginalLiteral, edit => edit.RestoredLiteral);

    /// <summary>Writes the original names back into the screens of an entry out of the trash.</summary>
    public static void Revert(ContentBrowserTrashEntry entry)
        => Replace(entry, edit => edit.RestoredLiteral, edit => edit.OriginalLiteral);

    private static void Replace(ContentBrowserTrashEntry entry, Func<ScreenReferenceEdit, string> from, Func<ScreenReferenceEdit, string> to)
    {
        foreach (var screen in entry.ScreenReferenceEdits.GroupBy(edit => edit.ScreenPath))
        {
            string screenPath = screen.Key.Length == 0 ? entry.CurrentPath : Path.Combine(entry.CurrentPath, screen.Key);
            if (!File.Exists(screenPath))
            {
                continue;
            }

            Rewrite(screenPath, (property, literal) =>
            {
                var match = screen.FirstOrDefault(edit => edit.Property == property && Decode(from(edit)) == Decode(literal));
                return match == null ? null : to(match);
            });
        }
    }

    private static IEnumerable<string> GetScreens(ContentBrowserTrashEntry entry)
    {
        if (entry.IsDirectory)
        {
            return Directory.GetFiles(entry.CurrentPath, "*" + Constants.FileNameExtensions.UIScreen, SearchOption.AllDirectories);
        }

        return entry.CurrentPath.EndsWith(Constants.FileNameExtensions.UIScreen, StringComparison.OrdinalIgnoreCase)
            ? [entry.CurrentPath]
            : [];
    }

    // Writes the file only when a literal changes. Decoding the whole bytes keeps a byte order mark.
    private static void Rewrite(string screenPath, Func<string, string, string> replace)
    {
        string text = new UTF8Encoding(false).GetString(File.ReadAllBytes(screenPath));
        var changes = new List<(Capture Capture, string Literal)>();
        foreach (Match match in References.Matches(text))
        {
            foreach (Capture capture in match.Groups["value"].Captures)
            {
                string literal = replace(match.Groups["property"].Value, capture.Value);
                if (literal != null)
                {
                    changes.Add((capture, literal));
                }
            }
        }

        if (changes.Count == 0)
        {
            return;
        }

        var result = new StringBuilder(text);
        for (int i = changes.Count - 1; i >= 0; i--)
        {
            result.Remove(changes[i].Capture.Index, changes[i].Capture.Length);
            result.Insert(changes[i].Capture.Index, changes[i].Literal);
        }

        EditorAssetWriterService.SaveContent(screenPath, new UTF8Encoding(false).GetBytes(result.ToString()));
    }

    // Null when the name can stay: its target was not restored with the screen, or is still reached by it.
    private static string Retarget(string literal, string originalScreenPath, string screenPath,
        IReadOnlyList<ContentBrowserTrashEntry> entries, string projectPath)
    {
        string value = Decode(literal);
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        // Same resolution order as the screen editor: absolute, next to the screen, then from the project root.
        string newValue;
        if (Path.IsPathRooted(value))
        {
            newValue = FindRestored(Path.GetFullPath(value), entries);
        }
        else
        {
            string originalDirectory = Path.GetDirectoryName(originalScreenPath)!;
            string besideScreen = Path.GetFullPath(Path.Combine(originalDirectory, value));
            string target = FindRestored(besideScreen, entries);
            if (target != null)
            {
                newValue = GetRelativeName(originalDirectory, besideScreen, Path.GetDirectoryName(screenPath)!, target);
            }
            else if (File.Exists(besideScreen))
            {
                return null;
            }
            else
            {
                string fromProject = Path.GetFullPath(Path.Combine(projectPath, value));
                target = FindRestored(fromProject, entries);
                newValue = target == null ? null : GetRelativeName(projectPath, fromProject, projectPath, target);
            }
        }

        if (newValue == null || string.Equals(newValue, value, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!value.Contains('\\'))
        {
            newValue = newValue.Replace('\\', '/');
        }

        return JsonConvert.ToString(newValue);
    }

    private static string GetRelativeName(string originalRoot, string originalTarget, string newRoot, string newTarget)
    {
        string newName = Path.GetRelativePath(newRoot, newTarget);
        return newName == Path.GetRelativePath(originalRoot, originalTarget) ? null : newName;
    }

    // Where a file of the restored set now is, null when the path is not part of it.
    private static string FindRestored(string originalPath, IReadOnlyList<ContentBrowserTrashEntry> entries)
    {
        foreach (var entry in entries)
        {
            string restoredPath = null;
            if (string.Equals(originalPath, entry.OriginalPath, StringComparison.OrdinalIgnoreCase))
            {
                restoredPath = entry.CurrentPath;
            }
            else if (entry.IsDirectory
                     && originalPath.StartsWith(entry.OriginalPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                restoredPath = Path.Combine(entry.CurrentPath, Path.GetRelativePath(entry.OriginalPath, originalPath));
            }

            if (restoredPath != null && File.Exists(restoredPath))
            {
                return restoredPath;
            }
        }

        return null;
    }

    private static string Decode(string literal)
        => JsonConvert.DeserializeObject<string>(literal);
}
