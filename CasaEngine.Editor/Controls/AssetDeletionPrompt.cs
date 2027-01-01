using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.Dependencies;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The question asked before a deletion (ADR-0603). The search runs away from this thread: while it runs the question says
/// so and counts the seconds, and it can be answered at once; when it ends the question names the users. Nothing is ever
/// forbidden.
/// </summary>
internal sealed class AssetDeletionPrompt
{
    private readonly EditorMessageBoxes _messageBoxes;
    private Pending _pending;

    private sealed class Pending
    {
        public required string Question { get; init; }
        public required Task<AssetDependencyGraph> Search { get; init; }
        public required string ProjectFolder { get; init; }
        public required IReadOnlyList<string> Paths { get; init; }
        public required IReadOnlyList<string> Unsaved { get; init; }
        public required EditorLiveMessage Message { get; init; }
        public Stopwatch Elapsed { get; } = Stopwatch.StartNew();
        public int ShownSeconds { get; set; }
    }

    public AssetDeletionPrompt(EditorMessageBoxes messageBoxes)
    {
        _messageBoxes = messageBoxes;
    }

    public void Ask(
        string title, string question, Task<AssetDependencyGraph> search, string projectFolder, IReadOnlyList<string> paths,
        IReadOnlyList<string> unsavedDocuments, Action confirmed)
    {
        var pending = new Pending
        {
            Question = question,
            Search = search,
            ProjectFolder = projectFolder,
            Paths = paths,
            Unsaved = unsavedDocuments,
            Message = new EditorLiveMessage(Searching(question, 0)),
        };
        _pending = pending;
        Update();
        _messageBoxes.AskYesNo(title, pending.Message, isYes =>
        {
            if (ReferenceEquals(_pending, pending))
            {
                _pending = null;
            }

            if (isYes)
            {
                confirmed();
            }
        });
    }

    /// <summary>Once a frame; a test of one reference when no search is awaited.</summary>
    public void Update()
    {
        var pending = _pending;
        if (pending == null)
        {
            return;
        }

        if (!pending.Search.IsCompleted)
        {
            var seconds = (int)pending.Elapsed.Elapsed.TotalSeconds;
            if (seconds != pending.ShownSeconds)
            {
                pending.ShownSeconds = seconds;
                pending.Message.Text = Searching(pending.Question, seconds);
            }

            return;
        }

        _pending = null;
        try
        {
            pending.Message.Text = AssetDeletionQuestion.Build(
                pending.Question, pending.Search.GetAwaiter().GetResult(), pending.ProjectFolder, pending.Paths, pending.Unsaved);
        }
        catch (Exception exception)
        {
            Logs.WriteWarning($"[ContentBrowser] The users of the deleted files could not be searched: {exception}");
            pending.Message.Text = $"{pending.Question}\n\nThe users could not be searched: {exception.Message}";
        }
    }

    private static string Searching(string question, int seconds)
        => $"{question}\n\nLooking for the files that use it... ({seconds} s)\nYes deletes without waiting, No cancels.";
}
