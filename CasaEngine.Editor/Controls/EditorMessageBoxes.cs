using System;
using System.Collections.Generic;
using System.Linq;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;

namespace CasaEngine.Editor.Controls;

/// <summary>The answer to <see cref="EditorMessageBoxes.AskSave"/>.</summary>
internal enum EditorSaveAnswer
{
    Save,
    DontSave,
    Cancel,
}

/// <summary>A message that may still change while its question is open: what is being searched, then what was found.</summary>
internal sealed class EditorLiveMessage
{
    private string _text;

    public EditorLiveMessage(string text) => _text = text;

    /// <summary>Set by the box that shows the message.</summary>
    public Action<string> Changed { get; set; }

    public string Text
    {
        get => _text;
        set
        {
            if (_text != value)
            {
                _text = value;
                Changed?.Invoke(value);
            }
        }
    }
}

/// <summary>
/// The editor's questions and messages, shown as MGUI message boxes over the whole editor desktop (ADR-0041,
/// <see cref="MGMessageBox"/>): one at a time, in the order they were asked. An answer arrives in a callback, never on
/// the line after the call.
/// </summary>
internal sealed class EditorMessageBoxes
{
    // The room the title, the buttons and the margins of a box take above and under its message.
    private const int HeightAroundMessage = 220;
    private const int MinMessageHeight = 80;

    private static readonly string[] OkLabels = ["OK"];
    private static readonly string[] YesNoLabels = ["Yes", "No"];
    private static readonly string[] SaveLabels = ["Save", "Don't Save", "Cancel"];

    private readonly EditorMessageBoxQueue _queue;

    public EditorMessageBoxes(MGDesktop desktop)
    {
        ArgumentNullException.ThrowIfNull(desktop);
        _queue = new EditorMessageBoxQueue((request, answered) =>
        {
            var box = MGMessageBox.Show(
                desktop,
                request.Title,
                // It may have changed while the question waited for its turn.
                request.Live?.Text ?? request.Message,
                request.ButtonLabels,
                request.DefaultButtonIndex,
                request.CancelButtonIndex,
                answered);
            var message = LetMessageScroll(box);
            if (request.Live != null && message != null)
            {
                request.Live.Changed = text => message.Text = text;
            }
        });
    }

    // MGMessageBox shows its message at its full height, which pushes the buttons off the screen: the text block, under the
    // title in the panel that also holds the button row, is moved into a scroll viewer no taller than the screen allows.
    private static MGTextBlock LetMessageScroll(MGMessageBox box)
    {
        if (box.Buttons[0].Parent?.Parent is not MGStackPanel content
            || content.GetChildren().OfType<MGTextBlock>().LastOrDefault() is not { } message)
        {
            return null;
        }

        var scroll = new MGScrollViewer(content.SelfOrParentWindow)
        {
            MaxHeight = Math.Max(MinMessageHeight, box.Desktop.ValidScreenBounds.Height - HeightAroundMessage),
        };
        if (content.TryReplaceChild(message, scroll))
        {
            scroll.SetContent(message);
        }

        return message;
    }

    /// <summary>True while a question is shown or waiting to be shown.</summary>
    public bool HasPendingOrOpen => _queue.HasPendingOrOpen;

    /// <summary>Queues a question with 1 to 3 buttons; <paramref name="answered"/> receives the chosen button's index.</summary>
    public void Show(string title, string message, IReadOnlyList<string> buttonLabels, int defaultButtonIndex, int cancelButtonIndex,
        Action<int> answered)
        => _queue.Enqueue(new EditorMessageBoxQueue.Request(title, message, buttonLabels, defaultButtonIndex, cancelButtonIndex, answered));

    /// <summary>Queues a message with a single "OK" button (errors, warnings and information alike: no icon, D9).</summary>
    public void ShowMessage(string title, string message, Action closed = null)
        => Show(title, message, OkLabels, 0, 0, closed == null ? null : _ => closed());

    /// <summary>Queues a "Yes" / "No" question; Enter answers Yes, Escape answers No.</summary>
    public void AskYesNo(string title, string message, Action<bool> answered)
    {
        ArgumentNullException.ThrowIfNull(answered);
        Show(title, message, YesNoLabels, 0, 1, index => answered(index == 0));
    }

    /// <summary>A "Yes" / "No" question whose message may change while it is open.</summary>
    public void AskYesNo(string title, EditorLiveMessage message, Action<bool> answered)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(answered);
        _queue.Enqueue(new EditorMessageBoxQueue.Request(
            title, message.Text, YesNoLabels, 0, 1, index => answered(index == 0), message));
    }

    /// <summary>Queues a "Save" / "Don't Save" / "Cancel" question (D6); Enter answers Save, Escape answers Cancel.</summary>
    public void AskSave(string title, string message, Action<EditorSaveAnswer> answered)
    {
        ArgumentNullException.ThrowIfNull(answered);
        Show(title, message, SaveLabels, 0, 2, index => answered((EditorSaveAnswer)index));
    }
}
