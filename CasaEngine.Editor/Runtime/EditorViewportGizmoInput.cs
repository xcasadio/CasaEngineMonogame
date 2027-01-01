using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Cameras;
using CasaEngine.Editor.Runtime.TransformGizmos;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.Runtime;

/// <summary>When the viewport picks entities this frame, and how the pick changes the selection.</summary>
internal enum ViewportSelectionPick
{
    None,

    /// <summary>2D and front-2D views (no navigation result): the left press picks (D9).</summary>
    OnPress,

    /// <summary>Perspective view: a left click released without dragging picks (ADR-0089).</summary>
    OnClickRelease,
}

internal readonly record struct ViewportSelectionRequest(ViewportSelectionPick Pick, bool AddToSelection, bool RemoveFromSelection)
{
    public static readonly ViewportSelectionRequest None = new(ViewportSelectionPick.None, false, false);
}

/// <summary>What Escape does in the viewport, one step per press (ADR-0398).</summary>
internal enum ViewportEscapeStep
{
    None,
    CancelGesture,
    DeselectHandle,
    ClearSelection,
}

/// <summary>
/// Keeps the left button away from the viewport tools after a cancelled gesture, until the button is released: the pointer that
/// still moves must not start again what was cancelled.
/// </summary>
internal struct ViewportLeftButtonGate
{
    public bool IsClosed { get; private set; }

    public void Close() => IsClosed = true;

    /// <summary>
    /// The mouse state the tools may read this frame. <paramref name="isBlocked"/> is true from the cancellation to the frame of the
    /// release, included: that release is not a click either.
    /// </summary>
    public MouseState Filter(in MouseState mouseState, out bool isBlocked)
    {
        isBlocked = IsClosed;
        if (!IsClosed)
        {
            return mouseState;
        }

        if (mouseState.LeftButton == ButtonState.Released)
        {
            IsClosed = false;
            return mouseState;
        }

        return new MouseState(
            mouseState.X,
            mouseState.Y,
            mouseState.ScrollWheelValue,
            ButtonState.Released,
            mouseState.MiddleButton,
            mouseState.RightButton,
            mouseState.XButton1,
            mouseState.XButton2,
            mouseState.HorizontalScrollWheelValue);
    }
}

/// <summary>
/// The keyboard and selection rules of <see cref="EditorViewportGizmoController"/>, free of any graphics object so
/// that they can be unit tested (ADR-0089, notice A5).
/// </summary>
internal static class EditorViewportGizmoInput
{
    /// <summary>
    /// Gizmo mode asked by the keyboard this frame, or <c>null</c>. W, E and R work like Unreal, except with the
    /// right button held (they fly the camera); 4 picks the uniform scale. All are ignored with Ctrl held (editor shortcuts). When
    /// several keys go down together, the last in the order W, E, R, 4 wins.
    /// </summary>
    public static GizmoMode? ReadModeKey(in KeyboardState current, in KeyboardState previous, bool isKeyboardFocused, bool rightButtonHeld)
    {
        if (!isKeyboardFocused)
        {
            return null;
        }

        GizmoMode? mode = null;
        if (IsControlHeld(current))
        {
            return null;
        }

        bool letterKeysEnabled = !rightButtonHeld;

        if (letterKeysEnabled && IsNewKeyPress(current, previous, Keys.W))
        {
            mode = GizmoMode.Translate;
        }

        if (letterKeysEnabled && IsNewKeyPress(current, previous, Keys.E))
        {
            mode = GizmoMode.Rotate;
        }

        if (letterKeysEnabled && IsNewKeyPress(current, previous, Keys.R))
        {
            mode = GizmoMode.NonUniformScale;
        }

        if (IsNewKeyPress(current, previous, Keys.D4))
        {
            mode = GizmoMode.UniformScale;
        }

        return mode;
    }

    /// <summary>True on a new press of a key that switches a setting of the gizmo (O, I, P), not held with Ctrl.</summary>
    public static bool ReadToggleKey(in KeyboardState current, in KeyboardState previous, bool isKeyboardFocused, Keys key)
        => isKeyboardFocused && !IsControlHeld(current) && IsNewKeyPress(current, previous, key);

    private static bool IsControlHeld(in KeyboardState current)
        => current.IsKeyDown(Keys.LeftControl) || current.IsKeyDown(Keys.RightControl);

    /// <summary>
    /// True when the keyboard asks to delete the selection this frame: a new press of Delete, with the keyboard focus
    /// on the view. A held key asks once. A press while the left button holds a gizmo handle is ignored for good: the
    /// deletion would move the selection to the parent, which the drag would then move without a history entry.
    /// </summary>
    public static bool ReadDeleteKey(
        in KeyboardState current,
        in KeyboardState previous,
        bool isKeyboardFocused,
        ButtonState leftButton,
        bool isOverHandle)
    {
        bool isHandleHeld = isOverHandle && leftButton == ButtonState.Pressed;
        return isKeyboardFocused && !isHandleHeld && IsNewKeyPress(current, previous, Keys.Delete);
    }

    /// <summary>
    /// Selection pick of this frame. Without a navigation result (2D views) the left press picks, Ctrl adds and Alt
    /// removes; with one (perspective) a released click picks, Ctrl or Shift adds and nothing removes.
    /// </summary>
    public static ViewportSelectionRequest ReadSelection(
        in KeyboardState keyboard,
        bool leftJustPressed,
        ViewportNavigationResult? navigationResult,
        bool allowSelectionPicking)
    {
        if (!allowSelectionPicking)
        {
            return ViewportSelectionRequest.None;
        }

        bool controlHeld = keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl);

        if (!navigationResult.HasValue)
        {
            if (!leftJustPressed)
            {
                return ViewportSelectionRequest.None;
            }

            bool altHeld = keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt);
            return new ViewportSelectionRequest(ViewportSelectionPick.OnPress, controlHeld, altHeld);
        }

        if (!navigationResult.Value.LeftClickReleased)
        {
            return ViewportSelectionRequest.None;
        }

        bool shiftHeld = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);
        return new ViewportSelectionRequest(ViewportSelectionPick.OnClickRelease, controlHeld || shiftHeld, false);
    }

    /// <summary>
    /// The mode key once a handle is selected: a handle only moves, so E, R and 4 are ignored.
    /// </summary>
    public static GizmoMode? KeepHandleMode(GizmoMode? requestedMode, bool isHandleSelected)
        => isHandleSelected && requestedMode != GizmoMode.Translate ? null : requestedMode;

    /// <summary>What a new press of Escape does: cancel the drag in progress, else deselect the handle, else clear the selection.</summary>
    public static ViewportEscapeStep ReadEscape(
        in KeyboardState current,
        in KeyboardState previous,
        bool isKeyboardFocused,
        bool isGestureOpen,
        bool isHandleSelected,
        bool allowSelectionPicking)
    {
        if (!isKeyboardFocused || !IsNewKeyPress(current, previous, Keys.Escape))
        {
            return ViewportEscapeStep.None;
        }

        if (isGestureOpen)
        {
            return ViewportEscapeStep.CancelGesture;
        }

        if (isHandleSelected)
        {
            return ViewportEscapeStep.DeselectHandle;
        }

        return allowSelectionPicking ? ViewportEscapeStep.ClearSelection : ViewportEscapeStep.None;
    }

    /// <summary>
    /// The action asked on the selected handle by a new press of Delete or Insert, or null. A key held acts once, and nothing is
    /// read while a handle is dragged.
    /// </summary>
    public static string ReadHandleAction(
        in KeyboardState current,
        in KeyboardState previous,
        bool isKeyboardFocused,
        bool isHandleSelected,
        bool isHandleGestureOpen)
    {
        if (!isKeyboardFocused || !isHandleSelected || isHandleGestureOpen)
        {
            return null;
        }

        if (IsNewKeyPress(current, previous, Keys.Delete))
        {
            return ViewportHandleAction.DeleteId;
        }

        return IsNewKeyPress(current, previous, Keys.Insert) ? ViewportHandleAction.InsertAfterId : null;
    }

    /// <summary>
    /// True while the Delete key belongs to the handles: from its press with a handle selected to its release, even when the handle
    /// is gone meanwhile. The entity is not deleted then.
    /// </summary>
    public static bool KeepsDeleteForHandles(in KeyboardState current, bool wasKept, bool isHandleSelected)
        => current.IsKeyDown(Keys.Delete) && (wasKept || isHandleSelected);

    internal static bool IsNewKeyPress(in KeyboardState current, in KeyboardState previous, Keys key)
    {
        return current.IsKeyDown(key) && previous.IsKeyUp(key);
    }
}
