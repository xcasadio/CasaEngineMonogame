using CasaEngine.Editor.Cli;
using CasaEngine.Editor.Remote.Protocol;
using Xunit;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>ADR-0092, task T4.1: the casa-editor command line, without an editor.</summary>
public sealed class CasaEditorCliTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-editor-cli-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    [Fact]
    public void Arguments_Call_WithParamsAndOptions()
    {
        CliArguments arguments = CliArguments.Parse(new[] { "call", "entity.create", "{\"name\":\"Player\"}", "--pid", "42", "--timeout", "5" });

        Assert.Null(arguments.Error);
        Assert.Equal(CliVerb.Call, arguments.Verb);
        Assert.Equal("entity.create", arguments.Command);
        Assert.Equal("Player", arguments.Params!.Value.GetProperty("name").GetString());
        Assert.Equal(42, arguments.ProcessId);
        Assert.Equal(TimeSpan.FromSeconds(5), arguments.Timeout);
    }

    [Theory]
    [InlineData(new[] { "targets" }, CliVerb.Targets)]
    [InlineData(new[] { "commands" }, CliVerb.Commands)]
    [InlineData(new[] { "run", "script.json" }, CliVerb.Run)]
    [InlineData(new[] { "call", "editor.status" }, CliVerb.Call)]
    [InlineData(new string[0], CliVerb.Help)]
    [InlineData(new[] { "--help" }, CliVerb.Help)]
    public void Arguments_Verbs(string[] args, CliVerb verb)
    {
        CliArguments arguments = CliArguments.Parse(args);

        Assert.Null(arguments.Error);
        Assert.Equal(verb, arguments.Verb);
    }

    [Theory]
    [InlineData("call")]
    [InlineData("call", "x", "[1]")]
    [InlineData("call", "x", "{ broken")]
    [InlineData("call", "x", "{}", "extra")]
    [InlineData("frobnicate")]
    [InlineData("commands", "--pid")]
    [InlineData("commands", "--pid", "-3")]
    [InlineData("commands", "--timeout", "0")]
    [InlineData("commands", "--verbose")]
    public void Arguments_Errors(params string[] args)
    {
        Assert.NotNull(CliArguments.Parse(args).Error);
    }

    [Fact]
    public void Script_ParsesSteps()
    {
        Assert.True(CliScript.TryParse("[{\"command\":\"entity.create\",\"params\":{\"name\":\"A\"}},{\"command\":\"project.save\"}]", out var steps, out _));

        Assert.Equal(2, steps.Count);
        Assert.Equal("A", steps[0].Params!.Value.GetProperty("name").GetString());
        Assert.Null(steps[1].Params);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[{\"params\":{}}]")]
    [InlineData("[{\"command\":3}]")]
    [InlineData("[{\"command\":\"x\",\"params\":[1]}]")]
    [InlineData("not json")]
    public void Script_Errors(string json)
    {
        Assert.False(CliScript.TryParse(json, out _, out string error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void SelectEditor_OneByDefault_SeveralNeedAPid()
    {
        var one = new RemoteDiscoveryRecord { ProcessId = 10 };
        var two = new RemoteDiscoveryRecord { ProcessId = 20 };

        Assert.False(CliApp.TrySelectTarget(Array.Empty<RemoteDiscoveryRecord>(), "editor", null, out _, out _));
        Assert.True(CliApp.TrySelectTarget(new[] { one }, "editor", null, out var selected, out _));
        Assert.Same(one, selected);
        Assert.False(CliApp.TrySelectTarget(new[] { one, two }, "editor", null, out _, out string error));
        Assert.Contains("--pid", error);
        Assert.True(CliApp.TrySelectTarget(new[] { one, two }, "editor", 20, out selected, out _));
        Assert.Same(two, selected);
        Assert.False(CliApp.TrySelectTarget(new[] { one }, "editor", 99, out _, out _));
    }

    [Fact]
    public async Task Run_WithoutAnEditor_ExitsWithNoEditor()
    {
        var output = new StringWriter();
        var error = new StringWriter();

        int code = await CliApp.RunAsync(new[] { "commands" }, output, error, _directory);

        Assert.Equal(CliApp.NoEditor, code);
        Assert.Contains("--remote", error.ToString());
    }

    /// <summary>ADR-0624: an editor that is there but busy is not reported as absent.</summary>
    [Fact]
    public async Task Run_WhenTheEditorDoesNotAnswerInTime_SaysSo_WithItsOwnExitCode()
    {
        using var control = new CasaEngine.Editor.Remote.EditorRemoteControl(new RemoteTestHost(), _directory);
        Assert.True(control.Start(refuseWhenElevated: false));
        var error = new StringWriter();

        // Nothing pumps: the editor's game thread is busy.
        int code = await CliApp.RunAsync(new[] { "call", "editor.status", "--timeout", "1" }, new StringWriter(), error, _directory);

        Assert.True(code == 4, $"exit {code}: {error}");
        Assert.Contains("in time", error.ToString());
    }

    /// <summary>A command that does not finish within the editor's own limit is not something a longer wait would fix.</summary>
    // The second limit is close to the asked wait: a longer one would still not move it.
    [Theory]
    [InlineData(0.2, "60")]
    [InlineData(5.75, "6")]
    public async Task Run_WhenACommandReachesTheEditorsOwnLimit_IsARefusal(double editorLimit, string timeout)
    {
        string token = RemoteDiscovery.CreateToken();
        string pipeName = RemoteDiscovery.CreatePipeName();
        var registry = new CasaEngine.Remote.RemoteCommandRegistry();
        registry.Register(new CasaEngine.Remote.RemoteCommand(RemoteProtocol.HelloMethod, "test", null, true, false,
            call => call.Succeed(new RemoteHelloResult { ProtocolVersion = RemoteProtocol.Version, Token = token })));
        registry.Register(new CasaEngine.Remote.RemoteCommand("slow.command", "test", null, true, false,
            call => call.Defer(_ => false, editorLimit)));
        var dispatcher = new CasaEngine.Remote.RemoteDispatcher(registry);
        using var server = new CasaEngine.Remote.RemoteServer(dispatcher, pipeName, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(10));
        server.Start();
        using var current = System.Diagnostics.Process.GetCurrentProcess();
        RemoteDiscovery.Write(_directory, new RemoteDiscoveryRecord
        {
            ProcessId = Environment.ProcessId,
            ProcessStartUtcTicks = current.StartTime.ToUniversalTime().Ticks,
            PipeName = pipeName,
            Token = token,
        });
        using var stopPump = new CancellationTokenSource();
        var pump = new Thread(() =>
        {
            while (!stopPump.IsCancellationRequested)
            {
                dispatcher.Pump();
                Thread.Sleep(5);
            }
        })
        { IsBackground = true };
        pump.Start();
        var error = new StringWriter();

        int code = await CliApp.RunAsync(new[] { "call", "slow.command", "--timeout", timeout }, new StringWriter(), error, _directory);

        stopPump.Cancel();
        pump.Join();
        Assert.True(code == CliApp.CommandFailed, $"exit {code}: {error}");
        Assert.DoesNotContain("--timeout", error.ToString());
    }

    [Fact]
    public async Task Run_UsageError_ExitsWithUsage()
    {
        var error = new StringWriter();

        Assert.Equal(CliApp.UsageError, await CliApp.RunAsync(new[] { "call" }, new StringWriter(), error, _directory));
        Assert.Contains("Usage", error.ToString());
    }

    /// <summary>The CLI talks to a real editor pipe: a call, then a script that stops at the first refused step.</summary>
    [Fact]
    public async Task CallAndRun_AgainstARealServer()
    {
        var host = new RemoteTestHost { CurrentWorld = new CasaEngine.Framework.Scene.World.World { Name = "Level" } };
        using var control = new CasaEngine.Editor.Remote.EditorRemoteControl(host, _directory);
        Assert.True(control.Start(refuseWhenElevated: false));
        // A dedicated thread stands in for the editor's game loop, out of the thread pool the other tests load.
        using var stopPump = new CancellationTokenSource();
        var pump = new Thread(() =>
        {
            while (!stopPump.IsCancellationRequested)
            {
                control.Pump();
                Thread.Sleep(5);
            }
        })
        { IsBackground = true };
        pump.Start();

        var output = new StringWriter();
        Assert.Equal(CliApp.Success, await CliApp.RunAsync(new[] { "call", "editor.status", "--timeout", "60" }, output, new StringWriter(), _directory));
        Assert.Contains("\"world_name\": \"Level\"", output.ToString());

        string script = Path.Combine(_directory, "script.json");
        File.WriteAllText(script, "[{\"command\":\"selection.get\"},{\"command\":\"entity.get\",\"params\":{\"entity_id\":\"nope\"}},{\"command\":\"editor.status\"}]");
        output = new StringWriter();
        var runError = new StringWriter();
        int runCode = await CliApp.RunAsync(new[] { "run", script, "--timeout", "60" }, output, runError, _directory);
        Assert.True(runCode == CliApp.CommandFailed, $"exit {runCode}: {runError} {output}");
        Assert.Contains("invalid_argument", output.ToString());
        Assert.DoesNotContain("world_name", output.ToString());

        stopPump.Cancel();
        pump.Join();
    }

    [Fact]
    public async Task Editors_ListsWithoutTheToken()
    {
        using var current = System.Diagnostics.Process.GetCurrentProcess();
        string token = RemoteDiscovery.CreateToken();
        RemoteDiscovery.Write(_directory, new RemoteDiscoveryRecord
        {
            ProcessId = Environment.ProcessId,
            ProcessStartUtcTicks = current.StartTime.ToUniversalTime().Ticks,
            PipeName = RemoteDiscovery.CreatePipeName(),
            Token = token,
            ProjectPath = "C:/game/game.casaproject",
        });
        var output = new StringWriter();

        Assert.Equal(CliApp.Success, await CliApp.RunAsync(new[] { "targets" }, output, new StringWriter(), _directory));

        Assert.Contains("game.casaproject", output.ToString());
        Assert.DoesNotContain(token, output.ToString());
    }

    [Theory]
    [InlineData(new[] { "commands" }, "editor")]
    [InlineData(new[] { "commands", "--target", "game" }, "game")]
    public void Target_IsTheEditorUnlessAsked(string[] args, string target)
        => Assert.Equal(target, CliArguments.Parse(args).Target);

    [Fact]
    public void AnInputReplay_IsWaitedForLongerThanItMayLast_UnlessTheTimeoutIsAsked()
    {
        var arguments = CliArguments.Parse(new[] { "call", "input.replay", "{}" });
        Assert.True(arguments.TimeoutFor("input.replay").TotalSeconds > CasaEngine.Editor.Remote.EditorRemoteInputCommands.TimeoutSeconds);
        Assert.Equal(arguments.Timeout, arguments.TimeoutFor("entity.get"));

        var asked = CliArguments.Parse(new[] { "call", "input.replay", "{}", "--timeout", "5" });
        Assert.Equal(TimeSpan.FromSeconds(5), asked.TimeoutFor("input.replay"));
    }

    [Fact]
    public void Target_RefusesAnotherWord() => Assert.NotNull(CliArguments.Parse(new[] { "commands", "--target", "server" }).Error);

    [Fact]
    public void ANewerGame_IsNotChosenForAnEditorCommand_AndTwoGamesAreRefusedWithTheirList()
    {
        var editor = new RemoteDiscoveryRecord { ProcessId = 10 };
        var game = new RemoteDiscoveryRecord { ProcessId = 20, Kind = "game", ProcessStartUtcTicks = 1, ProjectPath = "a.json" };
        var other = new RemoteDiscoveryRecord { ProcessId = 30, Kind = "game" };

        Assert.True(CliApp.TrySelectTarget(new[] { editor, game }, "editor", null, out var selected, out _));
        Assert.Same(editor, selected);
        Assert.False(CliApp.TrySelectTarget(new[] { editor, game, other }, "game", null, out _, out string error));
        Assert.Contains("20 (a.json)", error);
        Assert.Contains("30 (no project)", error);
    }
}
