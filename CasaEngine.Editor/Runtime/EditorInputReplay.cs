using System;
using System.Collections.Generic;
using CasaEngine.Engine.Input.Providers;
using CasaEngine.Framework.Input;
using MGUI.Shared.Input;
using MGUI.Shared.Input.Keyboard;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// One frame of a replay: the keyboard and mouse the editor reads, or, when <see cref="Capture"/> is set, a pause on the
/// previous frame until the capture is taken. The scroll wheel of <see cref="Mouse"/> counts from the start of the replay.
/// </summary>
internal readonly record struct EditorInputFrame(KeyboardState Keyboard, MouseState Mouse, string Capture = null);

/// <summary>
/// The window input source of the editor, between the devices and the frame cache (ADR-0604). While a replay runs, the
/// editor reads its frames, one per update, and nothing of the devices: keys, pointer, wheel, typed text and dropped files
/// of the computer are ignored. The devices are never written. A replay ends with every button and key released; then the devices
/// are read again at once, except the keys and buttons they still hold: each of those stays released until it is let go, for
/// <see cref="MaxHeldReadFrames"/> frames at most. The replay bounds itself: it gives up a capture nobody takes, and the Escape key of the
/// computer stops it. Used by the remote command <c>input.replay</c> and by <c>--dock-input-drag</c>.
/// </summary>
internal sealed class EditorInputReplay : IWindowInputSource, IRawInputSource, IKeyboardStateProvider, IMouseStateProvider,
    IWindowTextInputSource, IWindowFileDropSource
{
    /// <summary>How many frames a replay waits for one capture before it gives up: about ten seconds.</summary>
    public const int MaxCapturePauseFrames = 600;

    /// <summary>How many frames a key or a button still held at the end of a replay stays ignored: about one second.</summary>
    public const int MaxHeldReadFrames = 60;

    private readonly IWindowInputSource _devices;
    private readonly Queue<EditorInputFrame> _frames = new();
    private readonly List<string> _discardedFiles = new();
    private readonly DiscardedText _discardedText = new();

    // What the devices still held when the replay ended, and is not read yet.
    private readonly List<Keys> _heldKeys = new();
    private readonly ReleasedKeysText _releasedKeysText;
    private MouseButtons _heldButtons;
    private int _heldFrames;
    private WindowInputSnapshot _last = WindowInputSnapshot.Empty;
    private WindowInputSnapshot _lastDevices = WindowInputSnapshot.Empty;
    private int _wheelBase;
    private int _wheelReplayed;
    private int _horizontalWheelBase;
    private int _capturePause;

    // Added to the devices so that the wheels the editor reads never jump: what the replays turned, less what the devices
    // turned while they were ignored.
    private int _wheelOffset;
    private int _horizontalWheelOffset;

    public EditorInputReplay(IWindowInputSource devices)
    {
        ArgumentNullException.ThrowIfNull(devices);
        _devices = devices;
        _releasedKeysText = new ReleasedKeysText(_heldKeys);
    }

    /// <summary>True from <see cref="TryStart"/> until the first read after the last frame.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>The replay started last: what stopped it early stays readable after the next one starts.</summary>
    public Run Current { get; private set; }

    /// <summary>The capture the replay waits for, or null; see <see cref="CompleteCapture"/>.</summary>
    public string PendingCapture { get; private set; }

    /// <summary>Frames not read yet.</summary>
    public int Remaining => _frames.Count;

    /// <summary>The pointer of the last frame read, where a replay starts when it does not move first.</summary>
    public MouseState Pointer => _last.MouseState;

    /// <summary>
    /// Replays <paramref name="frames"/> from the next read, then releases everything. False when a replay already runs, or
    /// while a button or a key of the devices is held: the gesture of a person is not cut.
    /// </summary>
    public bool TryStart(IReadOnlyList<EditorInputFrame> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (IsRunning || Holds(_lastDevices))
        {
            return false;
        }

        _wheelBase = _last.MouseState.ScrollWheelValue;
        _horizontalWheelBase = _last.MouseState.HorizontalScrollWheelValue;
        _wheelReplayed = 0;
        _capturePause = 0;
        Current = new Run();
        for (int index = 0; index < frames.Count; index++)
        {
            _frames.Enqueue(frames[index]);
        }

        MouseState end = frames.Count > 0 ? frames[^1].Mouse : new MouseState(_last.MouseState.X, _last.MouseState.Y, 0,
            ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
        _frames.Enqueue(Released(end));
        IsRunning = true;
        return true;
    }

    /// <summary>Gives the replay the capture it waited for: it goes on with the next frame.</summary>
    public void CompleteCapture()
    {
        if (PendingCapture != null)
        {
            PendingCapture = null;
            _frames.Dequeue();
        }
    }

    /// <summary>Drops what is left of the replay; the next read releases every button and key where the pointer is.</summary>
    public void Cancel()
    {
        if (!IsRunning)
        {
            return;
        }

        _frames.Clear();
        PendingCapture = null;
        MouseState mouse = _last.MouseState;
        _frames.Enqueue(Released(new MouseState(mouse.X, mouse.Y, _wheelReplayed,
            ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released)));
    }

    public WindowInputSnapshot GetSnapshot()
    {
        WindowInputSnapshot devices = _devices.GetSnapshot();
        _lastDevices = devices;
        if (IsRunning)
        {
            if (devices.KeyboardState.IsKeyDown(Keys.Escape))
            {
                Stop("Stopped by the Escape key of the computer.");
            }

            if (_frames.Count > 0 && _frames.Peek().Capture != null)
            {
                if (++_capturePause <= MaxCapturePauseFrames)
                {
                    PendingCapture = _frames.Peek().Capture;
                    return _last;
                }

                Stop("The capture was not taken in time: the replay stopped.");
            }

            if (_frames.Count > 0)
            {
                EditorInputFrame frame = _frames.Dequeue();
                _capturePause = 0;
                _wheelReplayed = frame.Mouse.ScrollWheelValue;
                _last = new WindowInputSnapshot(0, frame.Keyboard,
                    WithWheels(frame.Mouse, _wheelBase + _wheelReplayed, _horizontalWheelBase));
                return _last;
            }

            IsRunning = false;

            // What the devices turned while they were ignored is left out, not kept for later.
            _wheelOffset = _wheelBase + _wheelReplayed - devices.MouseState.ScrollWheelValue;
            _horizontalWheelOffset = _horizontalWheelBase - devices.MouseState.HorizontalScrollWheelValue;

            // A key or a button still held would be read as a new press.
            _heldKeys.AddRange(devices.KeyboardState.GetPressedKeys());
            _heldButtons = PressedButtons(devices.MouseState);
            _heldFrames = 0;
        }

        ForgetReleased(devices);

        _last = _wheelOffset == 0 && _horizontalWheelOffset == 0
            ? devices
            : devices with
            {
                MouseState = WithWheels(devices.MouseState, devices.MouseState.ScrollWheelValue + _wheelOffset,
                    devices.MouseState.HorizontalScrollWheelValue + _horizontalWheelOffset),
            };

        if (_heldKeys.Count > 0 || _heldButtons != MouseButtons.None)
        {
            _last = WithoutHeld(_last);
        }

        return _last;
    }

    // Each key and button held at the end is read again from its release; all of them after a short while, so that one
    // that stays down does not deprive the editor of it for ever.
    private void ForgetReleased(WindowInputSnapshot devices)
    {
        if (_heldKeys.Count == 0 && _heldButtons == MouseButtons.None)
        {
            return;
        }

        if (++_heldFrames > MaxHeldReadFrames)
        {
            _heldKeys.Clear();
            _heldButtons = MouseButtons.None;
            return;
        }

        for (int index = _heldKeys.Count - 1; index >= 0; index--)
        {
            if (devices.KeyboardState.IsKeyUp(_heldKeys[index]))
            {
                _heldKeys.RemoveAt(index);
            }
        }

        _heldButtons &= PressedButtons(devices.MouseState);
    }

    // Allocates, during the short while something is held only.
    private WindowInputSnapshot WithoutHeld(WindowInputSnapshot snapshot)
    {
        KeyboardState keyboard = snapshot.KeyboardState;
        var keys = new List<Keys>(keyboard.GetPressedKeys());
        for (int index = 0; index < _heldKeys.Count; index++)
        {
            keys.Remove(_heldKeys[index]);
        }

        MouseState mouse = snapshot.MouseState;
        return snapshot with
        {
            KeyboardState = new KeyboardState(keys.ToArray(), keyboard.CapsLock, keyboard.NumLock),
            MouseState = new MouseState(mouse.X, mouse.Y, mouse.ScrollWheelValue,
                Unless(MouseButtons.Left, mouse.LeftButton), Unless(MouseButtons.Middle, mouse.MiddleButton),
                Unless(MouseButtons.Right, mouse.RightButton), Unless(MouseButtons.XButton1, mouse.XButton1),
                Unless(MouseButtons.XButton2, mouse.XButton2), mouse.HorizontalScrollWheelValue),
        };
    }

    private ButtonState Unless(MouseButtons button, ButtonState state)
        => (_heldButtons & button) != 0 ? ButtonState.Released : state;

    // Ends the running replay early and says why; the first reason stays.
    private void Stop(string reason)
    {
        if (Current.StopReason == null)
        {
            Current.StopReason = reason;
            Cancel();
        }
    }

    private static bool Holds(WindowInputSnapshot snapshot)
        => PressedButtons(snapshot.MouseState) != MouseButtons.None || snapshot.KeyboardState.GetPressedKeyCount() > 0;

    private static MouseButtons PressedButtons(MouseState mouse)
        => Pressed(MouseButtons.Left, mouse.LeftButton) | Pressed(MouseButtons.Middle, mouse.MiddleButton)
            | Pressed(MouseButtons.Right, mouse.RightButton) | Pressed(MouseButtons.XButton1, mouse.XButton1)
            | Pressed(MouseButtons.XButton2, mouse.XButton2);

    private static MouseButtons Pressed(MouseButtons button, ButtonState state)
        => state == ButtonState.Pressed ? button : MouseButtons.None;

    public KeyboardState GetKeyboardState() => _last.KeyboardState;

    public MouseState GetMouseState() => _last.MouseState;

    public void DrainTextInput(IKeyboardTextInputSink sink)
    {
        if (_devices is IWindowTextInputSource source)
        {
            if (IsRunning)
            {
                source.DrainTextInput(_discardedText);
            }
            else if (_heldKeys.Count > 0)
            {
                _releasedKeysText.Target = sink;
                source.DrainTextInput(_releasedKeysText);
                _releasedKeysText.Target = null;
            }
            else
            {
                source.DrainTextInput(sink);
            }
        }
    }

    public void DrainDroppedFiles(ICollection<string> filePaths)
    {
        if (_devices is IWindowFileDropSource source)
        {
            source.DrainDroppedFiles(IsRunning ? _discardedFiles : filePaths);
            _discardedFiles.Clear();
        }
    }

    KeyboardState IKeyboardStateProvider.GetState() => _last.KeyboardState;

    MouseState IMouseStateProvider.GetState() => _last.MouseState;

    private static EditorInputFrame Released(MouseState end)
        => new(new KeyboardState(), new MouseState(end.X, end.Y, end.ScrollWheelValue,
            ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released));

    private static MouseState WithWheels(MouseState mouse, int wheel, int horizontalWheel)
        => new(mouse.X, mouse.Y, wheel, mouse.LeftButton, mouse.MiddleButton, mouse.RightButton, mouse.XButton1, mouse.XButton2,
            horizontalWheel);

    /// <summary>One replay.</summary>
    public sealed class Run
    {
        /// <summary>Why the replay stopped before its last step, or null.</summary>
        public string StopReason { get; set; }
    }

    [Flags]
    private enum MouseButtons
    {
        None = 0,
        Left = 1,
        Middle = 2,
        Right = 4,
        XButton1 = 8,
        XButton2 = 16,
    }

    // Lets through the text typed with any key but the ones still ignored.
    private sealed class ReleasedKeysText : IKeyboardTextInputSink
    {
        private readonly List<Keys> _ignored;

        public ReleasedKeysText(List<Keys> ignored) => _ignored = ignored;

        public IKeyboardTextInputSink Target { get; set; }

        public void QueueTextInput(char character, Keys key)
        {
            if (!_ignored.Contains(key))
            {
                Target.QueueTextInput(character, key);
            }
        }
    }

    private sealed class DiscardedText : IKeyboardTextInputSink
    {
        public void QueueTextInput(char character, Keys key)
        {
        }
    }
}
