using System;
using System.Globalization;
using System.Numerics;
using CasaEngine.Editor.Controls.Cutscenes;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Helpers;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// A text box for a number that may have no value (ADR-0318, D3): it shows empty while the value is null, an empty text validated
/// clears the value, and a text that is not a number is refused with a message under the row (MGUI ADR-0046). Registered for
/// <see cref="float"/>?, <see cref="int"/>? and <see cref="byte"/>? by <see cref="EditorInspectorOptions.CreateEditorRegistry"/>.
/// The limits are checked by the property, which reports a refusal as its error.
/// A number is rounded at rest and shown whole while the box has the keyboard, as in the other number fields (MGUI ADR-0075).
/// </summary>
internal sealed class EditorOptionalNumberValueEditor<T> : InspectorValueEditor<T?>
    where T : struct, INumber<T>
{
    private readonly MGTextBox _textBox;
    private CutsceneTextCommitBinding _commitBinding;
    private readonly EventHandler<EventArgs<MGElement>> _focusChanged;
    private string _shownText = string.Empty;
    private string? _roundedText;
    private T? _value;
    private MGDesktop? _subscribedDesktop;
    private bool _isCommitting;

    public EditorOptionalNumberValueEditor(MGWindow window)
        : base(window)
    {
        _textBox = new MGTextBox(window, 64)
        {
            AcceptsReturn = false,
            AcceptsTab = false,
            MinLines = 1,
            MaxLines = 1,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _focusChanged = OnFocusChanged;
    }

    public override MGElement Element => _textBox;

    internal MGTextBox TextBox => _textBox;

    /// <summary>True while the box has the keyboard, or holds a text not yet validated (the focus given by MGUI is applied at the end of
    /// the update, and its queue is not public).</summary>
    public override bool IsEditing
    {
        get
        {
            var desktop = _textBox.GetDesktop();
            return (desktop != null && ReferenceEquals(desktop.FocusedKeyboardHandler, _textBox))
                   || !string.Equals(_textBox.Text ?? string.Empty, _shownText, StringComparison.Ordinal);
        }
    }

    protected override void OnBound(IInspectorProperty<T?> property)
    {
        _commitBinding?.Detach();
        _commitBinding = new CutsceneTextCommitBinding(Window, _textBox, _ => CommitText());
        // After the binding: leaving the box commits the typed text first, then rounds what is shown.
        UnsubscribeFocus();
        _subscribedDesktop = Window.Desktop;
        if (_subscribedDesktop != null)
        {
            _subscribedDesktop.FocusedKeyboardHandlerChanged += _focusChanged;
        }
    }

    protected override void OnUnbinding()
    {
        _commitBinding?.Detach();
        _commitBinding = null;
        UnsubscribeFocus();
    }

    public override void CommitPendingEdit()
    {
        if (IsEditing)
        {
            CommitText();
        }
    }

    protected override void Show(T? value)
    {
        _value = value;
        _roundedText = value.HasValue ? InspectorNumberFormat.Rounded(value.Value) : null;
        bool focused = ReferenceEquals(_textBox.GetDesktop()?.FocusedKeyboardHandler, _textBox);
        ShowText(_roundedText == null ? string.Empty : focused ? FullText() : _roundedText);
    }

    protected override void ShowMixed()
    {
        _roundedText = null;
        ShowText(MixedValueText);
    }

    public override void SetReadOnly(bool isReadOnly) => _textBox.IsReadonly = isReadOnly;

    /// <summary>Validates the typed text, as Enter would. For tests and the commit binding.</summary>
    internal void CommitText()
    {
        // The commit calls the host, which may rebuild the inspector and so ask this editor to commit again.
        if (_isCommitting || Property == null)
        {
            return;
        }

        string text = (_textBox.Text ?? string.Empty).Trim();
        if (string.Equals(text, _shownText, StringComparison.Ordinal))
        {
            return;
        }

        _isCommitting = true;
        try
        {
            if (text.Length == 0)
            {
                Commit(null);
            }
            // Same reading as the other number fields of the Inspector: "1,5" is 1.5, not 15 (MGUI ADR-0053).
            else if (T.TryParse(InspectorNumberEditor<T>.Normalize(text), NumberStyles.Float | NumberStyles.AllowThousands,
                         CultureInfo.InvariantCulture, out T value) && !T.IsNaN(value))
            {
                Commit(value);
            }
            else
            {
                SetUnreadableNumberError(text);
                ShowText(_shownText);
            }
        }
        finally
        {
            _isCommitting = false;
        }
    }

    private string FullText() => _value!.Value.ToString(null, CultureInfo.InvariantCulture);

    private void OnFocusChanged(object? sender, EventArgs<MGElement> args)
    {
        bool had = ReferenceEquals(args.PreviousValue, _textBox);
        bool has = ReferenceEquals(args.NewValue, _textBox);
        if (_roundedText == null || had == has || !string.Equals(_textBox.Text, _shownText, StringComparison.Ordinal))
        {
            return;
        }

        bool wasAtEnd = has && InspectorTextField.IsCaretAtEnd(_textBox);
        ShowText(has ? FullText() : _roundedText);
        if (wasAtEnd)
        {
            InspectorTextField.MoveCaretToEnd(_textBox);
        }
    }

    private void UnsubscribeFocus()
    {
        if (_subscribedDesktop != null)
        {
            _subscribedDesktop.FocusedKeyboardHandlerChanged -= _focusChanged;
            _subscribedDesktop = null;
        }
    }

    private void ShowText(string text)
    {
        // An undo must not bring back an earlier text, rounded or not, that a commit would then write.
        _textBox.ClearTextHistory();
        _shownText = text;
        if (!string.Equals(_textBox.Text, text, StringComparison.Ordinal))
        {
            _textBox.SetText(text, true);
        }
    }
}
