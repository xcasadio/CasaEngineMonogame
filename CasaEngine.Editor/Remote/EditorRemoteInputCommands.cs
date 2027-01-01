using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Editor.Runtime;
using CasaEngine.Remote;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Editor.Remote;

/// <summary>
/// <c>input.replay</c> (ADR-0604): a sequence of mouse and keyboard steps played inside the editor window, so that a
/// client can click, drag and type shortcuts through the same path as a person, without the devices of the computer.
/// </summary>
internal static class EditorRemoteInputCommands
{
    public const string Command = "input.replay";
    public const int MaxSteps = 1000;
    public const int MaxFrames = 3600;
    public const int MaxWaitFrames = 600;
    public const int MaxCaptures = 16;
    public const double TimeoutSeconds = 240;

    // A button or a key held or released this long is seen by every reader of the input.
    private const int HeldFrames = 2;
    private const int WheelNotch = 120;
    private const int MaxCoordinate = 100_000;

    public static void Register(
        RemoteCommandRegistry registry, IEditorRemoteHost host, EditorInputReplay replay, Func<string> newCapturePath)
    {
        registry.Register(new RemoteCommand(
            Command,
            "Plays mouse and keyboard steps inside the editor window, one or a few frames each, in order, and answers when done. "
                + "Coordinates are the pixels of capture.window. Steps: {\"op\":\"move\",\"x\":1,\"y\":2}; {\"op\":\"down\"|\"up\"|\"click\",\"button\":\"left\"|\"right\"|\"middle\"}; "
                + "{\"op\":\"wheel\",\"notches\":-1}; {\"op\":\"keydown\"|\"keyup\"|\"press\",\"key\":\"LeftControl\"} (Control, Shift and Alt mean the left ones); "
                + "{\"op\":\"wait\",\"frames\":10}; {\"op\":\"capture\",\"kind\":\"window\"|\"viewport\"} takes a picture in the middle of a gesture. "
                + "Move before the first button or wheel step. Every button and key still held is released at the end. "
                + "While it plays, the mouse and keyboard of the computer are ignored, except its Escape key which stops it; they are never "
                + "moved. Refused while a button or a key of the computer is held.",
            Schema,
            readOnly: false,
            destructive: true,
            call => Run(call, host, replay, newCapturePath),
            refusesUnknownArguments: true));
    }

    private const string Schema = """
        {"type":"object","properties":{"steps":{"type":"array","minItems":1,"maxItems":1000,"items":{"type":"object","properties":{"op":{"type":"string","enum":["move","down","up","click","wheel","keydown","keyup","press","wait","capture"]},"x":{"type":"integer"},"y":{"type":"integer"},"button":{"type":"string","enum":["left","right","middle"]},"notches":{"type":"integer"},"key":{"type":"string"},"frames":{"type":"integer"},"kind":{"type":"string","enum":["window","viewport"]}},"required":["op"],"additionalProperties":false}}},"required":["steps"],"additionalProperties":false}
        """;

    private static void Run(RemoteCall call, IEditorRemoteHost host, EditorInputReplay replay, Func<string> newCapturePath)
    {
        List<EditorInputFrame> frames = BuildFrames(call.GetArgument("steps"), replay.Pointer);
        if (!replay.TryStart(frames))
        {
            throw new RemoteRefusedException(RemoteErrorReasons.Failed, replay.IsRunning
                ? "An input replay is already running."
                : "A button or a key of the computer is held: release it and try again.");
        }

        EditorInputReplay.Run run = replay.Current;

        var captures = new List<object>();
        string capturePath = null;
        call.Defer(
            c =>
            {
                if (replay.Current == run && replay.PendingCapture is { } kind)
                {
                    if (capturePath == null)
                    {
                        string path = newCapturePath();
                        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                        // Refused while another client captures: asked again at the next frame.
                        if (host.RequestCapture(kind, path, out _))
                        {
                            capturePath = path;
                        }
                    }
                    else if (host.TryTakeCaptureResult(capturePath, out RemoteCaptureResult result))
                    {
                        if (!result.Succeeded)
                        {
                            replay.Cancel();
                            c.Fail(RemoteError.Refused(RemoteErrorReasons.Failed, result.Error ?? "The capture failed."));
                            return true;
                        }

                        captures.Add(new { file = capturePath, width = result.Width, height = result.Height, kind });
                        capturePath = null;
                        replay.CompleteCapture();
                    }

                    return false;
                }

                if (replay.Current == run && replay.IsRunning)
                {
                    return false;
                }

                if (run.StopReason != null)
                {
                    c.Fail(RemoteError.Refused(RemoteErrorReasons.Failed, run.StopReason));
                    return true;
                }

                c.Succeed(new { frames = frames.Count, captures });
                return true;
            },
            TimeoutSeconds,
            // The call is gone without its replay: release everything, unless another replay took its place.
            () =>
            {
                if (replay.Current == run)
                {
                    replay.Cancel();
                }
            });
    }

    /// <summary>The frames of the steps; <paramref name="pointer"/> is where the pointer is before the first move.</summary>
    internal static List<EditorInputFrame> BuildFrames(JsonElement steps, MouseState pointer)
    {
        if (steps.ValueKind != JsonValueKind.Array || steps.GetArrayLength() is < 1 or > MaxSteps)
        {
            throw new RemoteArgumentException($"Argument 'steps' must be an array of 1 to {MaxSteps} steps.");
        }

        var builder = new FrameBuilder(pointer.X, pointer.Y);
        int number = 0;
        foreach (JsonElement step in steps.EnumerateArray())
        {
            builder.Add(step, ++number);
            if (builder.Frames.Count > MaxFrames)
            {
                throw new RemoteArgumentException($"The steps last more than {MaxFrames} frames: split them.");
            }
        }

        return builder.Frames;
    }

    private sealed class FrameBuilder(int x, int y)
    {
        private readonly List<Keys> _keys = new();
        private int _x = x;
        private int _y = y;
        private int _wheel;
        private int _captures;
        private bool _moved;
        private ButtonState _left;
        private ButtonState _middle;
        private ButtonState _right;

        public List<EditorInputFrame> Frames { get; } = new();

        public void Add(JsonElement step, int number)
        {
            if (step.ValueKind != JsonValueKind.Object)
            {
                throw Invalid(number, "must be an object");
            }

            string op = Text(step, "op", number);
            switch (op)
            {
                case "move":
                    Only(step, number, "x", "y");
                    _x = Integer(step, "x", number, 0, MaxCoordinate);
                    _y = Integer(step, "y", number, 0, MaxCoordinate);
                    _moved = true;
                    Emit(HeldFrames);
                    break;
                case "down":
                case "up":
                case "click":
                    Only(step, number, "button");
                    RequireMove(number);
                    string button = Text(step, "button", number);
                    if (op != "up")
                    {
                        SetButton(button, ButtonState.Pressed, number);
                        Emit(HeldFrames);
                    }

                    if (op != "down")
                    {
                        SetButton(button, ButtonState.Released, number);
                        Emit(HeldFrames);
                    }

                    break;
                case "wheel":
                    Only(step, number, "notches");
                    RequireMove(number);
                    _wheel += WheelNotch * Integer(step, "notches", number, -100, 100);
                    Emit(HeldFrames);
                    break;
                case "keydown":
                case "keyup":
                case "press":
                    Only(step, number, "key");
                    Keys key = Key(Text(step, "key", number), number);
                    if (op != "keyup")
                    {
                        if (!_keys.Contains(key))
                        {
                            _keys.Add(key);
                        }

                        Emit(HeldFrames);
                    }

                    if (op != "keydown")
                    {
                        _keys.Remove(key);
                        Emit(HeldFrames);
                    }

                    break;
                case "wait":
                    Only(step, number, "frames");
                    Emit(Integer(step, "frames", number, 1, MaxWaitFrames));
                    break;
                case "capture":
                    Only(step, number, "kind");
                    string kind = Text(step, "kind", number);
                    if (kind is not (EditorRemoteViewCommands.WindowCapture or EditorRemoteViewCommands.ViewportCapture))
                    {
                        throw Invalid(number, "'kind' must be 'window' or 'viewport'");
                    }

                    if (++_captures > MaxCaptures)
                    {
                        throw Invalid(number, $"goes beyond {MaxCaptures} captures");
                    }

                    // One frame first, so that what the previous steps did is drawn.
                    Emit(1);
                    Frames.Add(new EditorInputFrame(default, Mouse(), kind));
                    break;
                default:
                    throw Invalid(number, $"has an unknown 'op' '{op}'");
            }
        }

        private MouseState Mouse()
            => new(_x, _y, _wheel, _left, _middle, _right, ButtonState.Released, ButtonState.Released);

        private void Emit(int frames)
        {
            var frame = new EditorInputFrame(new KeyboardState(_keys.ToArray()), Mouse());
            for (int index = 0; index < frames; index++)
            {
                Frames.Add(frame);
            }
        }

        private void RequireMove(int number)
        {
            if (!_moved)
            {
                throw Invalid(number, "needs a 'move' step before it");
            }
        }

        private void SetButton(string button, ButtonState state, int number)
        {
            switch (button)
            {
                case "left":
                    _left = state;
                    break;
                case "middle":
                    _middle = state;
                    break;
                case "right":
                    _right = state;
                    break;
                default:
                    throw Invalid(number, "'button' must be 'left', 'right' or 'middle'");
            }
        }

        private static Keys Key(string name, int number)
        {
            string full = name switch
            {
                "Control" => nameof(Keys.LeftControl),
                "Shift" => nameof(Keys.LeftShift),
                "Alt" => nameof(Keys.LeftAlt),
                _ => name,
            };

            // A number parses as an enum value, and "A,B" as two values combined: only one name is a key here.
            if (full.Length == 0 || !char.IsAsciiLetter(full[0]) || !full.All(char.IsAsciiLetterOrDigit) || !Enum.TryParse(full, out Keys key) || !Enum.IsDefined(key) || key == Keys.None)
            {
                throw Invalid(number, $"'{name}' is not a key name");
            }

            return key;
        }

        private static void Only(JsonElement step, int number, params string[] allowed)
        {
            foreach (JsonProperty property in step.EnumerateObject())
            {
                if (property.Name != "op" && Array.IndexOf(allowed, property.Name) < 0)
                {
                    throw Invalid(number, $"takes no '{property.Name}'");
                }
            }
        }

        private static string Text(JsonElement step, string name, int number)
            => step.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : throw Invalid(number, $"needs a string '{name}'");

        private static int Integer(JsonElement step, string name, int number, int min, int max)
            => step.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number
                && value.TryGetInt32(out int result) && result >= min && result <= max
                ? result
                : throw Invalid(number, string.Create(CultureInfo.InvariantCulture, $"needs an integer '{name}' from {min} to {max}"));

        private static RemoteArgumentException Invalid(int number, string problem)
            => new(string.Create(CultureInfo.InvariantCulture, $"Step {number} {problem}."));
    }
}
