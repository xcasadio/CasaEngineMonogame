using CasaEngine.Framework.Application;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Remote.Protocol;
using Xunit;
using CasaEngine.Remote;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>ADR-0092, task T3.2: captures answer after the frame, play mode answers its real state.</summary>
public sealed class EditorRemoteViewCommandsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-remote-view-" + Guid.NewGuid().ToString("N"));
    private readonly RemoteTestHost _host = new();
    private readonly EditorRemoteControl _control;
    private double _now;

    public EditorRemoteViewCommandsTests()
    {
        _control = new EditorRemoteControl(_host, Path.Combine(_directory, "discovery"), () => _now)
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

    private RemoteCall Start(string method, object? parameters = null)
    {
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 1,
            Method = method,
            Params = parameters == null ? null : RemoteMessageCodec.ToElement(parameters),
        });
        _control.Dispatcher.Enqueue(call);
        _control.Pump();
        return call;
    }

    [Theory]
    [InlineData("capture.window", "window")]
    [InlineData("capture.viewport", "viewport")]
    public void Capture_AnswersOnceTheFrameTookIt_WithAPathTheClientDidNotChoose(string method, string kind)
    {
        RemoteCall call = Start(method);
        var (requestedKind, path) = Assert.Single(_host.CaptureRequests);

        Assert.Equal(kind, requestedKind);
        Assert.Equal(Path.Combine(_directory, "captures"), Path.GetDirectoryName(path));
        Assert.Matches("^capture-[0-9a-f]{32}\\.png$", Path.GetFileName(path));
        Assert.False(call.IsCompleted);

        _host.CaptureResults[path] = new RemoteCaptureResult { Succeeded = true, Width = 320, Height = 200 };
        _control.Pump();

        var result = call.Completion.Result.Result!.Value;
        Assert.Equal(path, result.GetProperty("file").GetString());
        Assert.Equal(320, result.GetProperty("width").GetInt32());
    }

    [Fact]
    public void Capture_Failure_IsAnError()
    {
        RemoteCall call = Start("capture.viewport");
        _host.CaptureResults[_host.CaptureRequests[0].Path] = new RemoteCaptureResult { Error = "nothing drawn" };

        _control.Pump();

        Assert.Equal(RemoteErrorReasons.Failed, call.Completion.Result.Error!.Data!.Reason);
    }

    [Fact]
    public void Capture_NeverTaken_TimesOut()
    {
        RemoteCall call = Start("capture.window");

        _now = EditorRemoteViewCommands.CaptureTimeoutSeconds + 1;
        _control.Pump();

        Assert.Equal(RemoteErrorReasons.Timeout, call.Completion.Result.Error!.Data!.Reason);
    }

    [Fact]
    public void Captures_AreDeletedWhenTheEditorCloses()
    {
        Start("capture.window");
        string path = _host.CaptureRequests[0].Path;
        File.WriteAllText(path, "png");

        _control.Dispose();

        Assert.False(File.Exists(path));
    }

    // The scripts are built in the background: the answer comes once Play has started or not.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlayStart_AnswersOnceTheBuildIsOver(bool started)
    {
        _host.PlayWaits = true;

        RemoteCall call = Start("play.start");
        _control.Pump();
        Assert.False(call.Completion.IsCompleted);
        // A second request must not take the first one back.
        RemoteCall again = Start("play.start");
        Assert.Equal(1, _host.StartPlayCount);

        _host.IsPlayPending = false;
        _host.IsPlaySessionActive = started;
        _control.Pump();

        Assert.Equal(started, call.Completion.Result.Error == null);
        Assert.Equal(started, again.Completion.Result.Error == null);
    }

    [Fact]
    public void PlayStart_DroppedWhileItWaits_SaysWhy()
    {
        _host.PlayWaits = true;
        RemoteCall call = Start("play.start");

        _host.PlayRefusal = "Play mode canceled: the project was closed.";
        _host.IsPlayPending = false;
        _control.Pump();

        Assert.Contains("the project was closed", call.Completion.Result.Error!.Message);
    }

    [Fact]
    public void PlayStop_TakesBackAWaitingPlay()
    {
        _host.PlayWaits = true;
        RemoteCall call = Start("play.start");

        Start("play.stop");
        _control.Pump();

        Assert.False(_host.IsPlayPending);
        Assert.Equal(RemoteErrorReasons.Failed, call.Completion.Result.Error!.Data!.Reason);
    }

    [Fact]
    public void PlayStart_WaitsLongerThanABuildMayLast()
    {
        _host.PlayWaits = true;
        RemoteCall call = Start("play.start");

        _now = 181;
        _control.Pump();
        Assert.False(call.Completion.IsCompleted);

        _now = EditorRemoteViewCommands.PlayStartTimeoutSeconds + 1;
        _control.Pump();
        Assert.Equal(RemoteErrorReasons.Timeout, call.Completion.Result.Error!.Data!.Reason);
    }

    [Fact]
    public void PlayStart_ReportsAFailedStart()
    {
        _host.PlayStarts = false;

        RemoteCall call = Start("play.start");

        Assert.Equal(RemoteErrorReasons.Failed, call.Completion.Result.Error!.Data!.Reason);
        Assert.Equal(1, _host.StartPlayCount);
    }

    [Fact]
    public void PlayStartStatusStop()
    {
        Assert.Equal("playing", Start("play.start").Completion.Result.Result!.Value.GetProperty("state").GetString());
        Assert.Equal("playing", Start("play.status").Completion.Result.Result!.Value.GetProperty("state").GetString());
        Assert.Equal("playing", Start("play.start").Completion.Result.Result!.Value.GetProperty("state").GetString());
        Assert.Equal(1, _host.StartPlayCount);

        Assert.Equal("editing", Start("play.stop").Completion.Result.Result!.Value.GetProperty("state").GetString());
    }

    [Fact]
    public void PlayStart_WithoutParameter_IsTheOpenWorld()
    {
        var result = Start("play.start").Completion.Result.Result!.Value;

        Assert.Equal(GameStartMode.OpenWorld, _host.PlayOptions!.Mode);
        Assert.Empty(_host.PlayOptions.LaunchArguments);
        Assert.Equal("open_world", result.GetProperty("mode").GetString());
    }

    [Theory]
    [InlineData("open_world", GameStartMode.OpenWorld)]
    [InlineData("full_game", GameStartMode.FullGame)]
    public void PlayStart_StartsTheModeWithItsArguments_AndTheStatusTellsThem(string name, GameStartMode mode)
    {
        _host.CurrentWorld = new CasaEngine.Framework.Scene.World.World { Name = "Track" };

        Start("play.start", new { mode = name, arguments = new[] { "-lap", "two words" } });

        Assert.Equal(mode, _host.PlayOptions!.Mode);
        Assert.Equal(["-lap", "two words"], _host.PlayOptions.LaunchArguments);
        var status = Start("play.status").Completion.Result.Result!.Value;
        Assert.Equal((name, "Track"), (status.GetProperty("mode").GetString(), status.GetProperty("world").GetString()));

        var stopped = Start("play.stop").Completion.Result.Result!.Value;
        Assert.False(stopped.TryGetProperty("mode", out _));
    }

    [Fact]
    public void PlayStart_RefusesAnUnknownMode_AndNamesTheTwoModes()
    {
        var error = Start("play.start", new { mode = "arcade" }).Completion.Result.Error!;

        Assert.Equal(RemoteErrorCodes.InvalidParams, error.Code);
        Assert.Contains("open_world", error.Message);
        Assert.Contains("full_game", error.Message);
        Assert.Equal(0, _host.StartPlayCount);
    }

    [Theory]
    [InlineData("-lap")]
    [InlineData(new[] { 1, 2 })]
    public void PlayStart_RefusesArgumentsThatAreNotTexts(object arguments)
    {
        var error = Start("play.start", new { arguments }).Completion.Result.Error!;

        Assert.Equal(RemoteErrorCodes.InvalidParams, error.Code);
        Assert.Equal(0, _host.StartPlayCount);
    }

    [Fact]
    public void CommandList_MarksPlayStartDestructive_AndCapturesReadOnly()
    {
        var list = RemoteMessageCodec.FromElement<RemoteCommandList>(Start(RemoteProtocol.ListCommandsMethod).Completion.Result.Result!.Value)!;

        Assert.True(list.Commands.Single(c => c.Name == "play.start").Destructive);
        Assert.True(list.Commands.Single(c => c.Name == "capture.window").ReadOnly);
        Assert.True(list.Commands.Single(c => c.Name == "entity.delete").Destructive);
        Assert.False(list.Commands.Single(c => c.Name == "project.save").ReadOnly);
    }
}
