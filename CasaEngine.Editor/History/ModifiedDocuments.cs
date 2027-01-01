using System;
using System.Collections.Generic;
using System.Linq;

namespace CasaEngine.Editor.History;

/// <summary>
/// Pure helpers over a list of open documents: the titles of the modified ones, and saving all of them.
/// </summary>
internal static class ModifiedDocuments
{
    /// <summary>
    /// For each modified document, in the order received, <c>"&lt;Kind&gt;: &lt;title&gt;"</c>.
    /// </summary>
    public static IReadOnlyList<string> GetModifiedTitles(IReadOnlyList<EditorSavableDocument> documents)
    {
        if (documents == null)
        {
            throw new ArgumentNullException(nameof(documents));
        }

        List<string> titles = new();
        for (int i = 0; i < documents.Count; i++)
        {
            EditorSavableDocument document = documents[i];
            if (document.IsModified())
            {
                titles.Add($"{document.Kind}: {document.Title}");
            }
        }

        return titles;
    }

    /// <summary>
    /// Why a save asked by remote control is not a success, null when it is one: nobody is there to read a message box,
    /// so every document left modified, of any kind, is named to the caller.
    /// </summary>
    public static string DescribeSaveRefusal(bool saved, IReadOnlyList<string> modified)
    {
        if (modified.Count > 0)
        {
            return ScreenOverwriteQuestions.DescribeUnsaved(modified);
        }

        return saved ? null : "The project could not be saved: see logs.read for the reason.";
    }

    /// <summary>
    /// What a save of the project logs: <paramref name="modified"/> holds the documents it left modified, and only an
    /// empty list is a saved project.
    /// </summary>
    public static (bool Complete, string Message) DescribeProjectSave(string projectFilePath, IReadOnlyList<string> modified)
    {
        return modified.Count == 0
            ? (true, $"Project saved: {projectFilePath}")
            : (false, $"Project only partly saved, still modified: {string.Join(", ", modified)} ({projectFilePath})");
    }

    /// <summary>
    /// <see cref="TrySaveAll"/> for a close or a project switch that a failure cancels: <paramref name="logLine"/> is logged
    /// and, unless automation drives the editor (<paramref name="canShowMessage"/> false), a message box names the documents
    /// still modified and says what to do. <paramref name="outcome"/> is the first line of the box: what did not happen.
    /// </summary>
    public static bool TrySaveAllOrReport(IReadOnlyList<EditorSavableDocument> documents, string logLine, string outcome,
        bool canShowMessage, Action<string> logWarning, Action<string, string> showMessage)
    {
        if (TrySaveAll(documents))
        {
            return true;
        }

        logWarning(logLine);
        if (canShowMessage)
        {
            string list = string.Join("\n", GetModifiedTitles(documents).Select(title => $"- {title}"));
            showMessage("Save failed", $"{outcome} These documents are still modified:\n{list}\n\n"
                + "If an asset was deleted, restore it, or close its tab without saving. "
                + "If a file is locked or read-only, release it. The log says why.");
        }

        return false;
    }

    /// <summary>
    /// Saves each modified document, goes on after a failure, and returns true only when no document is modified after the
    /// pass.
    /// </summary>
    public static bool TrySaveAll(IReadOnlyList<EditorSavableDocument> documents)
    {
        if (documents == null)
        {
            throw new ArgumentNullException(nameof(documents));
        }

        for (int i = 0; i < documents.Count; i++)
        {
            EditorSavableDocument document = documents[i];
            if (document.IsModified())
            {
                document.TrySave();
            }
        }

        for (int i = 0; i < documents.Count; i++)
        {
            if (documents[i].IsModified())
            {
                return false;
            }
        }

        return true;
    }
}
