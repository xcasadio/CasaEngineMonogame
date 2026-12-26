using System.Text.Json;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Framework.Application;
using CasaEngine.Remote;
using CasaEngine.Tests.Application;
using Xunit;

namespace CasaEngine.Tests.Remote;

/// <summary>The remote access of a game run alone, opened by the environment (ADR-0504).</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class GameRemoteHostTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-remote-game-" + Guid.NewGuid().ToString("N"));
    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.Runtime);
    private readonly CasaEngineGame _game;

    public GameRemoteHostTests()
    {
        _game = _rig.Game;
        _rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        _rig.UpdateWorld();
        _rig.Update();
    }

    public void Dispose()
    {
        _game.DebugTools.IsEnabled = false;
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private GameRemoteHost? Open(string? variable)
        => GameRemoteHost.OpenIfAsked(
            _game,
            @"C:\game\Game.json",
            name => name == GameRemoteHost.EnvironmentVariable ? variable : null,
            _directory,
            refuseWhenElevated: false);

    private static RemoteCall Enqueue(GameRemoteHost host, string method, object? parameters = null)
    {
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 1,
            Method = method,
            Params = parameters == null ? null : RemoteMessageCodec.ToElement(parameters),
        });
        host.Access.Dispatcher.Enqueue(call);
        return call;
    }

    private static JsonElement Result(RemoteCall call)
    {
        Assert.True(call.IsCompleted);
        var response = call.Completion.Result;
        Assert.Null(response.Error);
        return response.Result!.Value;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    public void WithoutTheVariable_NothingIsOpened(string? variable)
    {
        Assert.Null(Open(variable));

        Assert.False(_game.DebugTools.IsEnabled);
        Assert.Null(_game.PumpRemoteAccess);
        Assert.Empty(RemoteDiscovery.ReadAll(_directory));
    }

    [Fact]
    public void WithTheVariable_TheToolsAreOn_AndTheGameIsDiscoveredAsAGame()
    {
        using var host = Open("1")!;

        Assert.True(_game.DebugTools.IsEnabled);
        var record = Assert.Single(RemoteDiscovery.ReadAll(_directory));
        Assert.Equal(RemoteDiscovery.GameKind, record.Kind);
        Assert.StartsWith(RemoteDiscovery.GamePipeNamePrefix, record.PipeName);
        Assert.Equal(@"C:\game\Game.json", record.ProjectPath);
    }

    [Fact]
    public void DebugCommands_AreServedByTheUpdate_RunningAndPaused()
    {
        using var host = Open("1")!;

        var list = Enqueue(host, "debug.list");
        Assert.False(list.IsCompleted);
        _rig.Update();
        Assert.NotEmpty(Result(list).GetProperty("tools").EnumerateArray());

        var pause = Enqueue(host, "debug.set", new { tool = "time.pause", value = true });
        _rig.Update();
        Assert.True(Result(pause).GetProperty("value").GetBoolean());
        Assert.True(_game.SimulationClock.IsPaused);

        var get = Enqueue(host, "debug.get", new { tool = "time.pause" });
        _rig.Update();
        Assert.True(Result(get).GetProperty("value").GetBoolean());
    }

    [Fact]
    public void ThreeSteps_AreAnsweredAfterTheThird_WithItsFrame()
    {
        using var host = Open("1")!;
        var pause = Enqueue(host, "debug.set", new { tool = "time.pause", value = true });
        _rig.Update();
        Result(pause);
        long before = _game.GameManager.LastFrameTime.FrameIndex;

        var step = Enqueue(host, "debug.run", new { tool = "time.step", count = 3 });
        for (int i = 0; i < 3; i++)
        {
            _rig.Update();
            Assert.False(step.IsCompleted);
        }

        _rig.Update();

        Assert.Equal(before + 3, Result(step).GetProperty("frame").GetInt64());
    }

    [Fact]
    public void TheLogOfTheGame_IsReadFromWhenTheAccessOpens()
    {
        using var host = Open("1")!;
        CasaEngine.Core.Logging.Logs.WriteWarning("Seen by the remote access.");

        var read = Enqueue(host, "logs.read", new { max_entries = 1 });
        _rig.Update();

        var line = Assert.Single(Result(read).GetProperty("entries").EnumerateArray());
        Assert.Equal("Seen by the remote access.", line.GetProperty("message").GetString());
        Assert.Equal("warning", line.GetProperty("level").GetString());
    }

    [Fact]
    public void WithTheToolsOff_EveryCommandIsRefused_ButTheStatusAndThoseOfTheProtocol()
    {
        using var host = Open("1")!;
        bool ran = false;
        host.Access.Registry.Register(new RemoteCommand(
            "later.command", "Registered after the others.", null, readOnly: true, destructive: false, _ => ran = true));
        _game.DebugTools.IsEnabled = false;
        string[] served = ["editor.hello", "commands.list", "game.status"];

        Assert.All(host.Access.Registry.Commands, command =>
        {
            var response = host.Access.Invoke(command.Name);
            if (served.Contains(command.Name))
            {
                Assert.Null(response.Error);
            }
            else
            {
                Assert.Equal("The debug tools are off.", response.Error?.Message);
                Assert.Equal(RemoteErrorReasons.Failed, response.Error!.Data!.Reason);
            }
        });
        Assert.Contains(host.Access.Registry.Commands, command => command.Name == "entity.get");
        Assert.False(ran);
    }

    [Fact]
    public void TheStatus_NamesTheProjectAndTheWorld_AndNoPath()
    {
        _game.RuntimeContext.ProjectSettings.ProjectName = "My game";
        using var host = Open("1")!;

        var on = host.Access.Invoke("game.status").Result!.Value;
        _game.DebugTools.IsEnabled = false;
        var off = host.Access.Invoke("game.status").Result!.Value;

        Assert.True(on.GetProperty("tools_enabled").GetBoolean());
        Assert.Equal("My game", on.GetProperty("project_name").GetString());
        Assert.Equal("First", on.GetProperty("world_name").GetString());
        Assert.False(off.GetProperty("tools_enabled").GetBoolean());
        Assert.Equal("My game", off.GetProperty("project_name").GetString());
        Assert.False(off.TryGetProperty("world_name", out _));
        Assert.DoesNotContain("Game.json", on.GetRawText());
    }

    [Fact]
    public void ACommandStillWaiting_EndsWhenTheToolsAreTurnedOff()
    {
        using var host = Open("1")!;
        var capture = Enqueue(host, "capture.game");
        _rig.Update();
        Assert.False(capture.IsCompleted);

        _game.DebugTools.IsEnabled = false;
        _rig.Update();

        // Checked first: waiting for a result that never comes would hang the run.
        Assert.True(capture.IsCompleted);
        Assert.Equal("The debug tools are off.", capture.Completion.Result.Error!.Message);
    }

    [Fact]
    public void APictureStillWaiting_IsForgottenWhenTheToolsAreOff_NotTaken()
    {
        using var host = Open("1")!;
        var picture = host.RequestCapture(withTools: false);
        _game.DebugTools.IsEnabled = false;

        _game.RemoteFrameDrawn!(false);
        _game.DebugTools.IsEnabled = true;
        _game.RemoteFrameDrawn!(false);

        Assert.False(picture.IsDone);
    }

    [Fact]
    public void Closing_RemovesTheDiscoveryRecord_AndLeavesTheGameAlone()
    {
        var host = Open("1")!;

        host.Dispose();

        Assert.Empty(RemoteDiscovery.ReadAll(_directory));
        Assert.Null(_game.PumpRemoteAccess);
        Assert.Null(_game.RemoteFrameDrawn);
        Assert.False(CasaEngine.Core.Logging.Logs.RemoveLogger(host.Logs));
    }
}
