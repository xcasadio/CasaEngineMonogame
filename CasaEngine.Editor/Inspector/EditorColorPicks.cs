using System;
using CasaEngine.Editor.History;
using Microsoft.Xna.Framework.Input;
using MGUI.Core.UI;

namespace CasaEngine.Editor.Inspector;

/// <summary>
/// The colour picks of the editor (MGUI ADR-0080). A colour field of the editor previews the colour while it is chosen, and
/// everything written from the opening of its picker to its closing is one entry of the history, dropped when the field ends
/// on the colour it started with. One picker is open at a time.
/// </summary>
internal static class EditorColorPicks
{
    private static MGColorField _open;
    private static ColorValue? _startValue;
    private static bool _startMixed;

    /// <summary>Makes <paramref name="field"/> a colour field of the editor.</summary>
    public static T Configure<T>(T field) where T : MGColorField
    {
        ArgumentNullException.ThrowIfNull(field);
        field.PreviewWhileEditing = true;
        // The picker draws its text row as an empty white strip: the field beside it already shows the text. The field keeps
        // its own (set first, it follows ShowTextInput otherwise).
        field.ShowFieldTextInput = field.ShowFieldTextInput;
        field.ShowTextInput = false;
        field.PopupOpened += OnOpened;
        field.PopupClosed += OnClosed;
        return field;
    }

    /// <summary>Closes the open picker and keeps its colour: before a save, a play session, a change of selection or the exit.</summary>
    public static void CommitOpen() => _open?.Popup.CommitAndClose();

    /// <summary>True while a picker of the editor is open.</summary>
    public static bool IsOpen => _open != null;

    /// <summary>
    /// True when the pointer of this frame is spent on the picker and must not reach a viewport: the picker closes on the
    /// release of a press outside it, which would otherwise select in the world what is under the pointer, or nothing.
    /// </summary>
    /// <param name="wasOpen"><see cref="IsOpen"/> before the desktop read the input of this frame.</param>
    /// <param name="mouse">Mouse state of the window.</param>
    public static bool TakesViewportPointer(bool wasOpen, in MouseState mouse)
        => wasOpen
           && (_open == null
               || mouse.LeftButton == ButtonState.Pressed
               || mouse.RightButton == ButtonState.Pressed
               || mouse.MiddleButton == ButtonState.Pressed);

    /// <summary>Called each frame: keeps the pick of a field that has left the screen (a closed panel, another tab, rebuilt rows).</summary>
    public static void Update()
    {
        if (_open == null)
        {
            return;
        }

        MGElement root = _open;
        while (root.Parent != null)
        {
            root = root.Parent;
        }

        if (root is not MGWindow)
        {
            CommitOpen();
        }
    }

    private static void OnOpened(object sender, EventArgs e)
    {
        CommitOpen();
        _open = (MGColorField)sender;
        _startValue = _open.Value;
        _startMixed = _open.IsMixed;
        EditorHistoryService.Current.BeginGesture("Pick color");
    }

    private static void OnClosed(object sender, EventArgs e)
    {
        if (!ReferenceEquals(_open, sender))
        {
            return;
        }

        MGColorField field = _open;
        _open = null;
        if (field.Value == _startValue && field.IsMixed == _startMixed)
        {
            EditorHistoryService.Current.CancelGesture();
        }
        else
        {
            EditorHistoryService.Current.EndGesture();
        }
    }
}
