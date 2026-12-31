using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Input;
using CasaEngine.Remote;
using MGUI.Shared.Input.Keyboard;
using Microsoft.Xna.Framework.Input;
using Xunit;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>ADR-0604: input.replay plays its steps through the window input source and leaves nothing held.</summary>
public sealed class EditorRemoteInputCommandsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-remote-input-" + Guid.NewGuid().ToString("N"));
    private readonly RemoteTestHost _host = new();
    private readonly FakeDevices _devices = new();
    private readonly EditorInputReplay _replay;
    private readonly FrameCachedWindowInputSource _input;
    private readonly EditorRemoteControl _control;
    private double _now;

    public EditorRemoteInputCommandsTests()
    {
        _replay = new EditorInputReplay(_devices);
        _input = new FrameCachedWindowInputSource(_replay, captureAutomatically: false);
        _control = new EditorRemoteControl(_host, Path.Combine(_directory, "discovery"), () => _now, inputReplay: _replay)
        {
            CaptureDirectory = Path.Combine(_directory, "captures"),
        };
    }

    public void Dispose()
    {
        _control.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private static object Step(string op, int? x = null, int? y = null, string? button = null, string? key = null,
        int? notches = null, int? frames = null, string? kind = null)
    {
        var step = new Dictionary<string, object> { ["op"] = op };
        if (x != null) step["x"] = x;
        if (y != null) step["y"] = y;
        if (button != null) step["button"] = button;
        if (key != null) step["key"] = key;
        if (notches != null) step["notches"] = notches;
        if (frames != null) step["frames"] = frames;
        if (kind != null) step["kind"] = kind;
        return step;
    }

    private RemoteCall Start(params object[] steps)
    {
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 1,
            Method = EditorRemoteInputCommands.Command,
            Params = RemoteMessageCodec.ToElement(new { steps }),
        });
        _control.Dispatcher.Enqueue(call);
        _control.Pump();
        return call;
    }

    /// <summary>The frames of the editor: capture of the input, then the remote commands.</summary>
    private List<WindowInputSnapshot> RunUntilAnswered(RemoteCall call)
    {
        var frames = new List<WindowInputSnapshot>();
        for (int frame = 0; frame < 200 && !call.IsCompleted; frame++)
        {
            frames.Add(_input.CaptureFrameInput());
            _control.Pump();
        }

        Assert.True(call.IsCompleted);
        return frames;
    }

    private static string Buttons(MouseState mouse)
        => (mouse.LeftButton == ButtonState.Pressed ? "L" : "") + (mouse.MiddleButton == ButtonState.Pressed ? "M" : "")
            + (mouse.RightButton == ButtonState.Pressed ? "R" : "");

    [Fact]
    public void Steps_AreReadInOrder_AndEverythingIsReleasedAtTheEnd()
    {
        RemoteCall call = Start(
            Step("move", x: 10, y: 20),
            Step("keydown", key: "Control"),
            Step("down", button: "left"),
            Step("move", x: 50, y: 60),
            Step("down", button: "middle"),
            Step("down", button: "right"));
        List<WindowInputSnapshot> frames = RunUntilAnswered(call);

        Assert.Null(call.Completion.Result.Error);
        var seen = frames.Select(f => $"{f.MouseState.X},{f.MouseState.Y} {Buttons(f.MouseState)} {string.Join(' ', f.KeyboardState.GetPressedKeys())}")
            .Distinct().ToArray();
        Assert.Equal(
            new[]
            {
                "10,20  ", "10,20  LeftControl", "10,20 L LeftControl", "50,60 L LeftControl", "50,60 LM LeftControl",
                "50,60 LMR LeftControl", "50,60  ", "0,0  ",
            },
            seen);
        Assert.False(_replay.IsRunning);
    }

    [Fact]
    public void TheDevices_AreIgnoredWhileItPlays_AndReadAgainAfter()
    {
        _devices.Mouse = new MouseState(1, 2, 0, ButtonState.Pressed, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
        _devices.Keyboard = new KeyboardState(Keys.Delete);
        _devices.Text = "x";
        _input.CaptureFrameInput();

        RemoteCall call = Start(Step("move", x: 30, y: 40), Step("wait", frames: 3));
        WindowInputSnapshot first = _input.CaptureFrameInput();
        var typed = new TextSink();
        _input.DrainTextInput(typed);

        Assert.Equal(30, first.MouseState.X);
        Assert.Equal(ButtonState.Released, first.MouseState.LeftButton);
        Assert.Empty(first.KeyboardState.GetPressedKeys());
        Assert.Empty(typed.Text);

        RunUntilAnswered(call);
        Assert.Equal(1, _input.GetSnapshot().MouseState.X);
        Assert.True(_input.GetKeyboardState().IsKeyDown(Keys.Delete));
    }

    [Fact]
    public void TheWheel_NeverJumpsBack_WhenTheDevicesAreReadAgain()
    {
        _devices.Mouse = new MouseState(0, 0, 600, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released, ButtonState.Released);
        _input.CaptureFrameInput();

        RemoteCall call = Start(Step("move", x: 5, y: 5), Step("wheel", notches: -2));
        List<WindowInputSnapshot> frames = RunUntilAnswered(call);

        Assert.Equal(new[] { 600, 360 }, frames.Select(f => f.MouseState.ScrollWheelValue).Distinct().ToArray());
        Assert.Equal(360, _input.CaptureFrameInput().MouseState.ScrollWheelValue);
    }

    [Fact]
    public void ACapture_PausesTheGesture_UntilItIsTaken()
    {
        RemoteCall call = Start(Step("move", x: 5, y: 5), Step("down", button: "left"), Step("capture", kind: "window"), Step("move", x: 90, y: 5));
        for (int frame = 0; frame < 20; frame++)
        {
            _input.CaptureFrameInput();
            _control.Pump();
        }

        var (kind, path) = Assert.Single(_host.CaptureRequests);
        Assert.Equal("window", kind);
        Assert.Equal(5, _input.GetSnapshot().MouseState.X);
        Assert.Equal(ButtonState.Pressed, _input.GetSnapshot().MouseState.LeftButton);

        _host.CaptureResults[path] = new RemoteCaptureResult { Succeeded = true, Width = 8, Height = 4 };
        List<WindowInputSnapshot> frames = RunUntilAnswered(call);

        Assert.Contains(frames, f => f.MouseState.X == 90 && f.MouseState.LeftButton == ButtonState.Pressed);
        Assert.Equal(path, call.Completion.Result.Result!.Value.GetProperty("captures")[0].GetProperty("file").GetString());
    }

    [Fact]
    public void StoppingTheRemoteControl_ReleasesEverything()
    {
        RemoteCall call = Start(Step("move", x: 5, y: 5), Step("down", button: "left"), Step("keydown", key: "Shift"), Step("wait", frames: 100));
        for (int frame = 0; frame < 8; frame++)
        {
            _input.CaptureFrameInput();
        }

        Assert.Equal(ButtonState.Pressed, _input.GetSnapshot().MouseState.LeftButton);

        _control.Stop();
        WindowInputSnapshot released = _input.CaptureFrameInput();

        Assert.Equal(ButtonState.Released, released.MouseState.LeftButton);
        Assert.Empty(released.KeyboardState.GetPressedKeys());
        _input.CaptureFrameInput();
        Assert.False(_replay.IsRunning);
    }

    [Fact]
    public void ASecondReplay_IsRefused_WhileTheFirstPlays()
    {
        RemoteCall first = Start(Step("move", x: 5, y: 5), Step("wait", frames: 10));
        RemoteCall second = Start(Step("move", x: 6, y: 6));

        Assert.Equal(RemoteErrorReasons.Failed, second.Completion.Result.Error!.Data!.Reason);
        RunUntilAnswered(first);
    }

    [Theory]
    [InlineData("""[]""")]
    [InlineData("""[{"op":"down","button":"left"}]""")]
    [InlineData("""[{"op":"move","x":-1,"y":0}]""")]
    [InlineData("""[{"op":"move","x":1,"y":1},{"op":"click","button":"side"}]""")]
    [InlineData("""[{"op":"press","key":"65"}]""")]
    [InlineData("""[{"op":"press","key":"Nope"}]""")]
    [InlineData("""[{"op":"wait","frames":601}]""")]
    [InlineData("""[{"op":"wait","frames":1,"x":2}]""")]
    [InlineData("""[{"op":"jump"}]""")]
    public void AWrongStep_IsRefused_AndNothingPlays(string steps)
    {
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 1,
            Method = EditorRemoteInputCommands.Command,
            Params = System.Text.Json.JsonDocument.Parse($"{{\"steps\":{steps}}}").RootElement.Clone(),
        });
        _control.Dispatcher.Enqueue(call);
        _control.Pump();

        Assert.Equal(RemoteErrorReasons.InvalidArgument, call.Completion.Result.Error!.Data!.Reason);
        Assert.False(_replay.IsRunning);
    }

    private sealed class FakeDevices : IWindowInputSource, IWindowTextInputSource
    {
        public MouseState Mouse { get; set; }

        public KeyboardState Keyboard { get; set; }

        public string Text { get; set; } = "";

        public WindowInputSnapshot GetSnapshot() => new(0, Keyboard, Mouse);

        public void DrainTextInput(IKeyboardTextInputSink sink)
        {
            foreach (char character in Text)
            {
                sink.QueueTextInput(character, Keys.None);
            }

            Text = "";
        }
    }

    private sealed class TextSink : IKeyboardTextInputSink
    {
        public string Text { get; private set; } = "";

        public void QueueTextInput(char character, Keys key) => Text += character;
    }
}
