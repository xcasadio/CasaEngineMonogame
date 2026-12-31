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
/// of the computer are ignored. The devices are never written. A replay ends with every button and key released, then the
/// devices are read again. Used by the remote command <c>input.replay</c> and by <c>--dock-input-drag</c>.
/// </summary>
internal sealed class EditorInputReplay : IWindowInputSource, IRawInputSource, IKeyboardStateProvider, IMouseStateProvider,
    IWindowTextInputSource, IWindowFileDropSource
{
    private readonly IWindowInputSource _devices;
    private readonly Queue<EditorInputFrame> _frames = new();
    private readonly List<string> _discardedFiles = new();
    private readonly DiscardedText _discardedText = new();
    private WindowInputSnapshot _last = WindowInputSnapshot.Empty;
    private int _wheelBase;
    private int _wheelReplayed;

    // What the replays turned the wheel by: added to the devices so that the value the editor reads never jumps back.
    private int _wheelOffset;

    public EditorInputReplay(IWindowInputSource devices)
    {
        ArgumentNullException.ThrowIfNull(devices);
        _devices = devices;
    }

    /// <summary>True from <see cref="TryStart"/> until the first read after the last frame.</summary>
    public bool IsRunning { get; private set; }

    /// <summary>The capture the replay waits for, or null; see <see cref="CompleteCapture"/>.</summary>
    public string PendingCapture { get; private set; }

    /// <summary>Frames not read yet.</summary>
    public int Remaining => _frames.Count;

    /// <summary>The pointer of the last frame read, where a replay starts when it does not move first.</summary>
    public MouseState Pointer => _last.MouseState;

    /// <summary>Replays <paramref name="frames"/> from the next read, then releases everything. False when a replay already runs.</summary>
    public bool TryStart(IReadOnlyList<EditorInputFrame> frames)
    {
        ArgumentNullException.ThrowIfNull(frames);
        if (IsRunning)
        {
            return false;
        }

        _wheelBase = _last.MouseState.ScrollWheelValue;
        _wheelReplayed = 0;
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
        if (IsRunning)
        {
            if (_frames.Count > 0)
            {
                EditorInputFrame frame = _frames.Peek();
                if (frame.Capture != null)
                {
                    PendingCapture = frame.Capture;
                    return _last;
                }

                _frames.Dequeue();
                _wheelReplayed = frame.Mouse.ScrollWheelValue;
                _last = new WindowInputSnapshot(0, frame.Keyboard, WithWheel(frame.Mouse, _wheelBase + _wheelReplayed));
                return _last;
            }

            IsRunning = false;
            _wheelOffset += _wheelReplayed;
        }

        WindowInputSnapshot devices = _devices.GetSnapshot();
        _last = _wheelOffset == 0
            ? devices
            : devices with { MouseState = WithWheel(devices.MouseState, devices.MouseState.ScrollWheelValue + _wheelOffset) };
        return _last;
    }

    public KeyboardState GetKeyboardState() => _last.KeyboardState;

    public MouseState GetMouseState() => _last.MouseState;

    public void DrainTextInput(IKeyboardTextInputSink sink)
    {
        if (_devices is IWindowTextInputSource source)
        {
            source.DrainTextInput(IsRunning ? _discardedText : sink);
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

    private static MouseState WithWheel(MouseState mouse, int wheel)
        => new(mouse.X, mouse.Y, wheel, mouse.LeftButton, mouse.MiddleButton, mouse.RightButton, mouse.XButton1, mouse.XButton2);

    private sealed class DiscardedText : IKeyboardTextInputSink
    {
        public void QueueTextInput(char character, Keys key)
        {
        }
    }
}
