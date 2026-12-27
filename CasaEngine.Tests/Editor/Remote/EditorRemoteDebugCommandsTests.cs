using System.Text.Json;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Tests.Application;
using Microsoft.Xna.Framework;
using Xunit;
using CasaEngine.Remote;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>The <c>debug.*</c> commands: the debug tools of the hosted game, read and driven from outside (design D8).</summary>
public sealed class EditorRemoteDebugCommandsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-remote-debug-" + Guid.NewGuid().ToString("N"));
    private readonly RemoteTestHost _host = new();
    private readonly EditorRemoteControl _control;
    private double _now;

    private bool _isOn;
    private float _speed = 1f;
    private int _mode;
    private Vector3 _point = new(1, 2, 3);
    private int _pending;
    private long _frame = 10;
    private string? _locked;

    public EditorRemoteDebugCommandsTests()
    {
        var tools = _host.DebugTools;
        tools.Register(new DebugToggle("test.flag", "Flag", "Test", "A flag.", () => _isOn, value => _isOn = value));
        tools.Register(new DebugNumber("test.speed", "Speed", "Test", "A speed.", 0.05f, 1f, "x", () => _speed, value => _speed = value)
        {
            Unavailable = () => _locked,
        });
        tools.Register(new DebugChoice("test.mode", "Mode", "Other", "A mode.", ["One", "Two"], () => _mode, value => _mode = value));
        tools.Register(new DebugVector("test.point", "Point", "Other", "A point.", () => _point, value => _point = value));
        tools.Register(new DebugReadout("time.frame", "Frame", "Time", "The frame.", () => _frame.ToString()));
        tools.Register(new DebugAction("test.step", "Step", "Time", "Runs frames.", count => _pending += count, 5, () => _pending > 0));
        _control = new EditorRemoteControl(_host, Path.Combine(_directory, "discovery"), () => _now);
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

    private JsonElement Succeed(string method, object? parameters = null)
    {
        var response = Start(method, parameters).Completion.Result;
        Assert.Null(response.Error);
        return response.Result!.Value;
    }

    private string Refusal(string method, object parameters)
    {
        var response = Start(method, parameters).Completion.Result;
        Assert.NotNull(response.Error);
        return response.Error!.Message;
    }

    private static string[] Ids(JsonElement list)
        => list.GetProperty("tools").EnumerateArray().Select(tool => tool.GetProperty("id").GetString()!).ToArray();

    [Fact]
    public void List_DescribesEveryKindWithItsValue()
    {
        var tools = Succeed("debug.list").GetProperty("tools").EnumerateArray()
            .ToDictionary(tool => tool.GetProperty("id").GetString()!);

        var flag = tools["test.flag"];
        Assert.Equal("toggle", flag.GetProperty("kind").GetString());
        Assert.Equal("Flag", flag.GetProperty("title").GetString());
        Assert.Equal("Test", flag.GetProperty("category").GetString());
        Assert.Equal("A flag.", flag.GetProperty("help").GetString());
        Assert.False(flag.GetProperty("value").GetBoolean());
        Assert.True(flag.GetProperty("available").GetBoolean());

        var speed = tools["test.speed"];
        Assert.Equal("number", speed.GetProperty("kind").GetString());
        Assert.Equal(0.05, speed.GetProperty("minimum").GetDouble(), 4);
        Assert.Equal(1, speed.GetProperty("maximum").GetDouble());
        Assert.Equal("x", speed.GetProperty("unit").GetString());
        Assert.Equal(1, speed.GetProperty("value").GetDouble());

        Assert.Equal("One", tools["test.mode"].GetProperty("value").GetString());
        Assert.Equal(["One", "Two"], tools["test.mode"].GetProperty("options").EnumerateArray().Select(option => option.GetString()));
        Assert.Equal([1, 2, 3], tools["test.point"].GetProperty("value").EnumerateArray().Select(part => part.GetInt32()));
        Assert.Equal("readout", tools["time.frame"].GetProperty("kind").GetString());
        Assert.Equal("10", tools["time.frame"].GetProperty("value").GetString());
        Assert.Equal("action", tools["test.step"].GetProperty("kind").GetString());
        Assert.Equal(5, tools["test.step"].GetProperty("maximum_count").GetInt32());
        Assert.False(tools["test.step"].TryGetProperty("value", out _));
    }

    [Fact]
    public void List_FiltersOnTheSearchAndTheCategory()
    {
        Assert.Equal(["test.flag"], Ids(Succeed("debug.list", new { search = "FLA" })));
        Assert.Equal(["test.mode", "test.point"], Ids(Succeed("debug.list", new { category = "other" })));
        Assert.Empty(Ids(Succeed("debug.list", new { search = "flag", category = "Other" })));
    }

    [Fact]
    public void AnUnavailableTool_SaysWhy_AndRefusesToBeSet()
    {
        _locked = "No play session is running.";

        var tool = Succeed("debug.get", new { tool = "test.speed" });

        Assert.False(tool.GetProperty("available").GetBoolean());
        Assert.Equal(_locked, tool.GetProperty("reason").GetString());
        Assert.Contains(_locked, Refusal("debug.set", new { tool = "test.speed", value = 0.5 }));
        Assert.Equal(1f, _speed);
    }

    [Fact]
    public void AnUnknownTool_IsRefused_WithTheCloseIdentifiers()
    {
        string message = Refusal("debug.get", new { tool = "test.sped" });

        Assert.Contains("'test.sped'", message);
        Assert.Contains("test.speed", message);
        Assert.DoesNotContain("time.frame", message);
    }

    [Fact]
    public void Set_WritesEachKind_AndAnswersTheNewValue()
    {
        Assert.True(Succeed("debug.set", new { tool = "test.flag", value = true }).GetProperty("value").GetBoolean());
        Assert.Equal(0.25, Succeed("debug.set", new { tool = "test.speed", value = 0.25 }).GetProperty("value").GetDouble());
        Assert.Equal("Two", Succeed("debug.set", new { tool = "test.mode", value = "Two" }).GetProperty("value").GetString());
        Succeed("debug.set", new { tool = "test.point", value = new[] { 4, 5, 6 } });

        Assert.True(_isOn);
        Assert.Equal(0.25f, _speed);
        Assert.Equal(1, _mode);
        Assert.Equal(new Vector3(4, 5, 6), _point);
    }

    [Theory]
    [InlineData("test.speed", "3", "0.05 to 1")]
    [InlineData("test.speed", "\"fast\"", "0.05 to 1")]
    [InlineData("test.flag", "1", "true or false")]
    [InlineData("test.mode", "\"Three\"", "One, Two")]
    [InlineData("test.point", "[1, 2]", "three numbers")]
    [InlineData("time.frame", "3", "cannot be set")]
    public void ARefusedValue_SaysWhatIsAllowed_AndChangesNothing(string tool, string value, string allowed)
    {
        string message = Refusal("debug.set", new { tool, value = JsonDocument.Parse(value).RootElement });

        Assert.Contains(allowed, message);
        Assert.False(_isOn);
        Assert.Equal(1f, _speed);
        Assert.Equal(0, _mode);
        Assert.Equal(new Vector3(1, 2, 3), _point);
    }

    [Fact]
    public void ARefusedNumber_GivesTheCurrentValue()
    {
        _speed = 0.5f;

        Assert.Contains("0.5", Refusal("debug.set", new { tool = "test.speed", value = "fast" }));
        Assert.Contains("0.5", Refusal("debug.set", new { tool = "test.speed", value = 3 }));
    }

    [Fact]
    public void Run_AnswersOnceTheActionIsDone_WithTheFrame()
    {
        var call = Start("debug.run", new { tool = "test.step", count = 3 });
        Assert.Equal(3, _pending);
        Assert.False(call.IsCompleted);

        for (; _pending > 0; _pending--)
        {
            _control.Pump();
            Assert.False(call.IsCompleted);
            _frame++;
        }

        _control.Pump();

        var result = call.Completion.Result.Result!.Value;
        Assert.Equal("test.step", result.GetProperty("id").GetString());
        Assert.Equal(13, result.GetProperty("frame").GetInt64());
    }

    [Fact]
    public void Run_IsRefused_ForACountOutOfBoundsOrAToolThatIsNoAction()
    {
        Assert.Contains("1 to 5", Refusal("debug.run", new { tool = "test.step", count = 9 }));
        Assert.Contains("cannot be run", Refusal("debug.run", new { tool = "test.flag" }));
        Assert.Equal(0, _pending);
    }

    [Fact]
    public void DuringAPlaySession_TheToolsAreSet()
    {
        _host.IsPlaySessionActive = true;

        Assert.True(Succeed("debug.set", new { tool = "test.flag", value = true }).GetProperty("value").GetBoolean());
    }

    [Fact]
    public void AToolAGameAdds_IsListed_AndReadingIsMarkedReadOnly()
    {
        _host.DebugTools.Register(new DebugToggle("game.own", "Own", "Game", "Added by a game.", () => false, _ => { }));

        Assert.Contains("game.own", Ids(Succeed("debug.list")));
        var commands = _control.Registry.Describe().Commands.Where(command => command.Name.StartsWith("debug.")).ToDictionary(c => c.Name);
        Assert.Equal(["debug.get", "debug.list", "debug.report", "debug.run", "debug.set"], commands.Keys.Order());
        Assert.True(commands["debug.list"].ReadOnly && commands["debug.get"].ReadOnly);
        Assert.False(commands["debug.set"].ReadOnly || commands["debug.run"].ReadOnly);
        Assert.DoesNotContain(commands.Values, command => command.Destructive);
    }

    [Fact]
    public void AToolOfAGameThatThrows_IsListedUnavailable_AndTheOthersStayUsable()
    {
        _host.DebugTools.Register(new DebugToggle("game.broken", "Broken", "Game", "Throws.", () => false, _ => { })
        {
            Unavailable = () => throw new InvalidOperationException("boom"),
        });
        _host.DebugTools.Register(new DebugAction("game.pending", "Pending", "Game", "Throws.", _ => { }, 1,
            () => throw new InvalidOperationException("bang")));

        var listed = Succeed("debug.list").GetProperty("tools").EnumerateArray()
            .ToDictionary(tool => tool.GetProperty("id").GetString()!);

        Assert.False(listed["game.broken"].GetProperty("available").GetBoolean());
        Assert.Contains("boom", listed["game.broken"].GetProperty("reason").GetString());
        Assert.True(listed["test.flag"].GetProperty("available").GetBoolean());

        var run = Start("debug.run", new { tool = "game.pending" });
        _control.Pump();
        Assert.Contains("bang", run.Completion.Result.Error!.Message);
    }

    [Theory]
    [InlineData("resume", 3)]
    [InlineData("end of play", 3)]
    // The game threw during the last step: nothing is pending any more when play mode ends.
    [InlineData("end of play", 1)]
    public void Run_IsRefused_WhenTheStepsAreAbandoned(string how, int count)
    {
        var game = new HeadlessGameRig().Game;
        _host.DebugTools = game.DebugTools;
        var clock = game.SimulationClock;
        var call = Start("debug.run", new { tool = "time.step", count });
        clock.BeginFrame(HeadlessGameRig.Time(), 0f);

        if (how == "resume")
        {
            clock.Resume();
        }
        else
        {
            clock.Reset();
        }

        _control.Pump();

        Assert.Contains("abandoned", call.Completion.Result.Error?.Message);
    }

    [Fact]
    public void Run_Succeeds_WhenPlayEndsAfterTheLastStepRanToItsEnd()
    {
        var game = new HeadlessGameRig().Game;
        _host.DebugTools = game.DebugTools;
        var clock = game.SimulationClock;
        var call = Start("debug.run", new { tool = "time.step", count = 2 });
        for (int frame = 0; frame < 2; frame++)
        {
            clock.BeginFrame(HeadlessGameRig.Time(), 0f);
            clock.EndFrame();
        }

        clock.Reset();
        _control.Pump();

        Assert.Null(call.Completion.Result.Error);
    }

    [Fact]
    public void WithoutAGame_TheCommandsSayIt()
    {
        _host.DebugTools = null!;

        Assert.Contains("not initialized", Refusal("debug.list", new { }));
    }
}
