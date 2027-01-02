using System;
using System.IO;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Editor.Styling;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Shared.Input.Keyboard;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using HorizontalAlignment = MGUI.Core.UI.HorizontalAlignment;
using VerticalAlignment = MGUI.Core.UI.VerticalAlignment;

namespace CasaEngine.Editor.ContentBrowser.Controls;

public sealed class InlineRenameOverlay
{
    private static readonly IBorderBrush DefaultBorderBrush = new MGSolidFillBrush(EditorThemePalette.InlineRenameBorder).AsUniformBorderBrush();
    private static readonly VisualStateFillBrush PopupBackgroundBrush = new(new MGSolidFillBrush(EditorThemePalette.OverlayPopupBackground));

    private readonly MGWindow _parentWindow;

    private MGWindow _popupWindow;
    private MGTextBox _textBox;
    private ContentItem _item;
    private Func<ContentItem, string, bool> _commitRename;
    private Action _cancelRename;
    private MGElement _focusAfterClose;

    public bool IsOpen => _popupWindow != null;

    /// <summary>Why a typed name was refused. The field is already closed.</summary>
    public Action<string> Refused { get; set; }

    public InlineRenameOverlay(MGWindow parentWindow)
    {
        _parentWindow = parentWindow ?? throw new ArgumentNullException(nameof(parentWindow));
    }

    /// <param name="focusAfterClose">Element that regains keyboard focus once the rename popup closes.
    /// Without it, focus stays on the destroyed popup text box and panel shortcuts such as F2 stop working.</param>
    public void Show(ContentItem item, Rectangle anchorBounds, Func<ContentItem, string, bool> commitRename, Action cancelRename = null, MGElement focusAfterClose = null)
    {
        if (item == null)
        {
            throw new ArgumentNullException(nameof(item));
        }

        if (commitRename == null)
        {
            throw new ArgumentNullException(nameof(commitRename));
        }

        Cancel();

        var popupBounds = GetPopupBounds(anchorBounds);
        var popupWindow = new MGWindow(_parentWindow, popupBounds.Left, popupBounds.Top, popupBounds.Width, popupBounds.Height)
        {
            IsTitleBarVisible = false,
            IsCloseButtonVisible = false,
            IsUserResizable = false,
            IsDraggable = false,
            MinWidth = popupBounds.Width,
            MaxWidth = popupBounds.Width,
            MinHeight = popupBounds.Height,
            MaxHeight = popupBounds.Height,
            BorderBrush = MGUniformBorderBrush.Transparent,
            BackgroundBrush = PopupBackgroundBrush,
        };

        var textBox = new MGTextBox(popupWindow, CharacterLimit: 255)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            Text = item.Name,
            BorderBrush = DefaultBorderBrush.Copy(),
        };

        popupWindow.SetContent(textBox);
        popupWindow.WindowMouseHandler.ReleasedOutside += OnPopupReleasedOutside;
        textBox.KeyboardHandler.Pressed += OnTextBoxKeyPressed;
        textBox.OnEndUpdate += OnTextBoxEndUpdate;
        textBox.TextChanged += OnTextBoxTextChanged;

        _parentWindow.AddNestedWindow(popupWindow);

        _popupWindow = popupWindow;
        _textBox = textBox;
        _item = item;
        _commitRename = commitRename;
        _cancelRename = cancelRename;
        _focusAfterClose = focusAfterClose;

        //  The desktop drops a focus request for an element that cannot receive keyboard input yet, which is the case of
        //  a text box created just now (it becomes eligible during its first update after layout): without the second
        //  request in OnTextBoxEndUpdate, focus stays on the previous element and the text box receives neither typed
        //  keys nor its shortcuts (Ctrl+A).
        textBox.RequestFocus();
        SelectEditableNamePart(textBox, item);
    }

    private void OnTextBoxEndUpdate(object sender, MGElement.ElementUpdateEventArgs e)
    {
        if (_textBox == null || !ReferenceEquals(_textBox, sender) || !((IKeyboardHandlerHost)_textBox).CanReceiveKeyboardInput())
        {
            return;
        }

        _textBox.OnEndUpdate -= OnTextBoxEndUpdate;
        _textBox.RequestFocus();
    }

    /// <summary>Selects the whole name except its extension, so typing replaces only the editable part.</summary>
    private static void SelectEditableNamePart(MGTextBox textBox, ContentItem item)
    {
        var name = textBox.Text;
        if (string.IsNullOrEmpty(name))
        {
            textBox.CurrentSelection = null;
            return;
        }

        var selectionEnd = name.Length;
        if (!item.IsDirectory)
        {
            //  Index 0 is not an extension separator ('.gitignore' is entirely a name).
            var extensionIndex = name.LastIndexOf('.');
            if (extensionIndex > 0)
            {
                selectionEnd = extensionIndex;
            }
        }

        //  MGTextBox.SelectAll() derives the selection from the rendered text, which has not been
        //  laid out yet at this point, so it would only select the first character. Index-based
        //  selection works off the raw text and is therefore layout-independent.
        textBox.CurrentSelection = new MGTextBox.TextSelection(0, selectionEnd);
    }

    public void Cancel()
    {
        if (_popupWindow == null)
        {
            return;
        }

        _cancelRename?.Invoke();
        ClosePopup();
    }

    private void OnPopupReleasedOutside(object sender, BaseMouseReleasedEventArgs e)
    {
        if (e.IsLMB)
        {
            TryCommit(_textBox?.Text);
        }
    }

    private void OnTextBoxKeyPressed(object sender, BaseKeyPressedEventArgs e)
    {
        if (_textBox == null || !ReferenceEquals(_textBox, sender))
        {
            return;
        }

        if (e.Key == Keys.Escape)
        {
            var textBox = _textBox;
            Cancel();
            e.SetHandledBy(textBox, true);
        }
    }

    // The text box writes Enter in its text before anyone else sees the key: the line break is what says to commit,
    // and the name is the one typed before it.
    private void OnTextBoxTextChanged(object sender, MGUI.Shared.Helpers.EventArgs<string> e)
    {
        if (_textBox == null || !ReferenceEquals(_textBox, sender) || !e.NewValue.Contains('\n'))
        {
            return;
        }

        string pasted = e.NewValue.ReplaceLineEndings(string.Empty);
        int lineBreaks = e.NewValue.Length - pasted.Length;
        // The selection is still the one the new text replaced. Nothing but the line break added: this is Enter. In Insert
        // key mode (overwrite), its line break takes the place of the character at the caret. Otherwise the break came
        // with a pasted name, which is the one to keep.
        int replaced = _textBox.CurrentSelection?.ActualLength(e.PreviousValue) ?? 0;
        int added = e.NewValue.Length - e.PreviousValue.Length + replaced;
        bool enter = added == lineBreaks
            || (_textBox.TextEntryMode == TextEntryMode.Overwrite && replaced == 0 && added == 0 && lineBreaks == 1);
        TryCommit(enter ? e.PreviousValue : pasted);
    }

    private bool TryCommit(string typedName)
    {
        if (_item == null || _textBox == null || _commitRename == null || typedName == null)
        {
            return false;
        }

        var proposedName = typedName.Trim();
        var validationError = ValidateName(_item, proposedName);
        if (validationError != null)
        {
            // The field closes before the message opens: a press on its button would otherwise commit the name again.
            ClosePopup();
            Refused?.Invoke(validationError);
            return false;
        }

        if (string.Equals(proposedName, _item.Name, StringComparison.Ordinal))
        {
            ClosePopup();
            return true;
        }

        var item = _item;
        var commitRename = _commitRename;
        // Closed first for the same reason: what the file system refuses is said by the service.
        ClosePopup();
        if (!commitRename(item, proposedName))
        {
            return false;
        }

        return true;
    }

    internal static string ValidateName(ContentItem item, string proposedName)
    {
        if (string.IsNullOrWhiteSpace(proposedName))
        {
            return "Name cannot be empty.";
        }

        if (proposedName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            return "Name contains invalid characters.";
        }

        var parentDirectory = Path.GetDirectoryName(item.FullPath);
        if (string.IsNullOrWhiteSpace(parentDirectory))
        {
            return "Cannot rename this item.";
        }

        // The name the service will write: a file typed without an extension keeps its own.
        if (!item.IsDirectory && string.IsNullOrEmpty(Path.GetExtension(proposedName)))
        {
            proposedName += item.Extension;
        }

        var candidatePath = Path.Combine(parentDirectory, proposedName);
        var exists = item.IsDirectory ? Directory.Exists(candidatePath) : File.Exists(candidatePath);
        if (exists && !string.Equals(candidatePath, item.FullPath, StringComparison.OrdinalIgnoreCase))
        {
            return "An item with this name already exists.";
        }

        return null;
    }

    private static Rectangle GetPopupBounds(Rectangle anchorBounds)
    {
        var width = Math.Max(160, anchorBounds.Width + 24);
        var height = Math.Max(30, anchorBounds.Height + 8);
        var left = Math.Max(0, anchorBounds.Left - 4);
        var top = Math.Max(0, anchorBounds.Top - 4);
        return new Rectangle(left, top, width, height);
    }

    private void ClosePopup()
    {
        if (_popupWindow != null)
        {
            _popupWindow.WindowMouseHandler.ReleasedOutside -= OnPopupReleasedOutside;
            if (_textBox != null)
            {
                _textBox.KeyboardHandler.Pressed -= OnTextBoxKeyPressed;
                _textBox.OnEndUpdate -= OnTextBoxEndUpdate;
                _textBox.TextChanged -= OnTextBoxTextChanged;
            }

            _popupWindow.TryCloseWindow();
        }

        //  Requested after the popup closed, otherwise the close would clear the queued focus request.
        _focusAfterClose?.Focus();

        _popupWindow = null;
        _textBox = null;
        _item = null;
        _commitRename = null;
        _cancelRename = null;
        _focusAfterClose = null;
    }
}