using System;
using MGUI.Core.UI;
using MGUI.Shared.Input.Keyboard;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The one way the editor opens a dialog (ADR-0537): a centered modal window that its cross, Escape and the cancel button
/// close without changing anything, whose main action Enter runs, and whose first field has the focus. Nothing is applied
/// before the main action, so closing loses only what was typed.
/// </summary>
internal sealed class EditorDialog
{
    private readonly Func<bool> _isOnTop;
    private Func<bool> _accept;
    private MGElement _initialFocus;

    public EditorDialog(MGWindow owner, int width, int height, string title)
    {
        ArgumentNullException.ThrowIfNull(owner);

        var screenBounds = owner.Desktop.ValidScreenBounds;
        int left = screenBounds.Left + (screenBounds.Width - width) / 2;
        int top = screenBounds.Top + (screenBounds.Height - height) / 2;

        Window = new MGWindow(owner, left, top, width, height)
        {
            TitleText = title,
            IsCloseButtonVisible = true,
        };

        // The dark theme of the editor declares a cross without a command (BuiltInControlTemplates.xaml, Dark.Window).
        // Closing twice does nothing the second time, should MGUI wire it.
        if (Window.CloseButtonElement != null)
        {
            Window.CloseButtonElement.OnLeftClicked += (_, _) => Window.TryCloseWindow();
        }

        _isOnTop = () => Window.ModalWindow == null && owner.ModalWindow == Window;
        owner.PushModalWindow(Window);
    }

    public MGWindow Window { get; }

    /// <summary>Reads a key other than Escape and Enter while the dialog is on top; true when it used the key.</summary>
    public Func<Keys, bool> OtherKey { get; set; }

    /// <summary>Shows <paramref name="content"/>. <paramref name="accept"/> is the main action: false keeps the window open.</summary>
    public void Open(MGElement content, MGElement initialFocus, Func<bool> accept)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(initialFocus);
        ArgumentNullException.ThrowIfNull(accept);

        _accept = accept;
        _initialFocus = initialFocus;
        Window.SetContent(content);
        // Read before the children, so that a focused text box does not keep the key.
        Window.PreviewKeyboardHandler.Pressed += OnKeyPressed;

        // The desktop drops the focus asked of an element that is not laid out yet: it is asked again after its first update.
        initialFocus.Focus();
        initialFocus.OnEndUpdate += OnInitialFocusUpdated;
    }

    /// <summary>Runs the main action and closes the window when it accepts. For the main button.</summary>
    public void Accept()
    {
        if (_accept != null && _accept())
        {
            Window.TryCloseWindow();
        }
    }

    /// <summary>Closes the window without doing anything. For the cancel button.</summary>
    public void Cancel() => Window.TryCloseWindow();

    private void OnInitialFocusUpdated(object sender, MGElement.ElementUpdateEventArgs e)
    {
        if (!((IKeyboardHandlerHost)_initialFocus).CanReceiveKeyboardInput())
        {
            return;
        }

        _initialFocus.OnEndUpdate -= OnInitialFocusUpdated;
        _initialFocus.Focus();
    }

    private void OnKeyPressed(object sender, BaseKeyPressedEventArgs e)
    {
        // A message or a dropdown over the dialog, and a window opened from it, answer first.
        if (!_isOnTop() || Window.Desktop.OverlayHost.ActiveOverlay != null)
        {
            return;
        }

        if (e.Key == Keys.Escape && !e.IsHandled)
        {
            e.SetHandledBy(Window, false);
            Cancel();
        }
        else if (e.Key == Keys.Enter && !e.IsHandled && Window.Desktop.FocusedKeyboardHandler is not MGButton)
        {
            e.SetHandledBy(Window, false);
            Accept();
        }
        else if (!e.IsHandled && OtherKey?.Invoke(e.Key) == true)
        {
            e.SetHandledBy(Window, false);
        }
    }
}
