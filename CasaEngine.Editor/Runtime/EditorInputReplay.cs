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
/// of the computer are ignored. The devices are never written. A replay ends with every button and key released; the devices
/// are read again once they hold none. The replay bounds itself: it gives up a capture nobody takes, and the Escape key of the
/// computer stops it. Used by the remote command <c>input.replay</c> and by <c>--dock-input-drag</c>.
/// </summary>
internal sealed class EditorInputReplay : IWindowInputSource, IRawInputSource, IKeyboardStateProvider, IMouseStateProvider,
    IWindowTextInputSource, IWindowFileDropSource
{
    /// <summary>How many frames a replay waits for one capture before it gives up: about ten seconds.</summary>
    public const int MaxCapturePauseFrames = 600;

    private readonly IWindowInputSource _devices;
    private readonly Queue<EditorInputFrame> _frames = new();
    private readonly List<string> _discardedFiles = new();
    private readonly DiscardedText _discardedText = new();
    private WindowInputSnapshot _last = WindowInputSnapshot.Empty;
    private WindowInputSnapshot _lastDevices = WindowInputSnapshot.Empty;
    private int _wheelBase;
    private int _wheelReplayed;
    private int _horizontalWheelBase;
    private int _capturePause;
    private bool _awaitsRelease;

    // Added to the devices so that the wheels the editor reads never jump: what the replays turned, less what the devices
    // turned while they were ignored.
    private int _wheelOffset;
    private int _horizontalWheelOffset;

    public EditorInputReplay(IWindowInputSource devices)
    {
        ArgumentNullException.ThrowIfNull(devices);
        _devices = devices;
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
        if (IsRunning || _awaitsRelease || Holds(_lastDevices))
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
            _awaitsRelease = true;
        }

        if (_awaitsRelease)
        {
            // What the devices turned while they were ignored is left out, not kept for later.
            _wheelOffset = _wheelBase + _wheelReplayed - devices.MouseState.ScrollWheelValue;
            _horizontalWheelOffset = _horizontalWheelBase - devices.MouseState.HorizontalScrollWheelValue;

            // A key or a button still held would be read as a new press: the released frame stays until it is let go.
            if (Holds(devices))
            {
                return _last;
            }

            _awaitsRelease = false;
        }

        _last = _wheelOffset == 0 && _horizontalWheelOffset == 0
            ? devices
            : devices with
            {
                MouseState = WithWheels(devices.MouseState, devices.MouseState.ScrollWheelValue + _wheelOffset,
                    devices.MouseState.HorizontalScrollWheelValue + _horizontalWheelOffset),
            };
        return _last;
    }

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
    {
        MouseState mouse = snapshot.MouseState;
        return mouse.LeftButton == ButtonState.Pressed || mouse.MiddleButton == ButtonState.Pressed
            || mouse.RightButton == ButtonState.Pressed || mouse.XButton1 == ButtonState.Pressed
            || mouse.XButton2 == ButtonState.Pressed || snapshot.KeyboardState.GetPressedKeyCount() > 0;
    }

    public KeyboardState GetKeyboardState() => _last.KeyboardState;

    public MouseState GetMouseState() => _last.MouseState;

    public void DrainTextInput(IKeyboardTextInputSink sink)
    {
        if (_devices is IWindowTextInputSource source)
        {
            source.DrainTextInput(IsRunning || _awaitsRelease ? _discardedText : sink);
        }
    }

    public void DrainDroppedFiles(ICollection<string> filePaths)
    {
        if (_devices is IWindowFileDropSource source)
        {
            source.DrainDroppedFiles(IsRunning || _awaitsRelease ? _discardedFiles : filePaths);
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

    private sealed class DiscardedText : IKeyboardTextInputSink
    {
        public void QueueTextInput(char character, Keys key)
        {
        }
    }
}
