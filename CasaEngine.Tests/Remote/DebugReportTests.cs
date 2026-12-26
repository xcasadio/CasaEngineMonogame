using System.Text.Json;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Remote;
using CasaEngine.Tests.Application;
using Xunit;

namespace CasaEngine.Tests.Remote;

/// <summary><c>debug.report</c>: one frame of a game, in one answer and one folder.</summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class DebugReportTests : IDisposable
{
    private sealed class Source(CasaEngineGame game) : IRemoteReportSource
    {
        public bool IsPictureDrawn { get; set; }
        public string PictureError { get; set; } = string.Empty;
        public List<RemoteLogLine> Log { get; } = new() { new RemoteLogLine { Sequence = 0, Level = "info", Message = "Started." } };

        public DebugToolRegistry DebugTools => game.DebugTools;
        public CasaEngineGame? Game => game;

        public Func<string?> RequestPicture(string file) => () =>
        {
            if (!IsPictureDrawn)
            {
                return null;
            }

            if (PictureError.Length == 0)
            {
                File.WriteAllBytes(file, [1]);
            }

            return PictureError;
        };

        public RemoteLogPage ReadLogs(int maxEntries) => new() { Entries = Log.TakeLast(maxEntries).ToList() };
    }

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "casa-remote-report-" + Guid.NewGuid().ToString("N"));
    private readonly HeadlessGameRig _rig = new(GameplayExecutionPolicies.Runtime);
    private readonly CasaEngineGame _game;
    private readonly Source _source;
    private readonly RemoteCommandRegistry _registry = new();
    private readonly RemoteDispatcher _dispatcher;

    public DebugReportTests()
    {
        _game = _rig.Game;
        _rig.Manager.SetWorldToLoad(HeadlessGameRig.NewWorld("First", "Camera"));
        _rig.UpdateWorld();
        _rig.Update();
        _game.DebugTools.IsEnabled = true;
        _source = new Source(_game);
        RemoteReportCommands.Register(_registry, _source, () => _directory);
        _dispatcher = new RemoteDispatcher(_registry);
    }

    public void Dispose()
    {
        _game.DebugTools.IsEnabled = false;
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private RemoteCall Ask()
    {
        var call = new RemoteCall(new RemoteRequest { Id = 1, Method = "debug.report" });
        _dispatcher.Enqueue(call);
        _dispatcher.Pump();
        return call;
    }

    private JsonElement Report()
    {
        var call = Ask();
        _source.IsPictureDrawn = true;
        _dispatcher.Pump();
        var response = call.Completion.Result;
        Assert.Null(response.Error);
        return response.Result!.Value;
    }

    [Fact]
    public void TheReport_WaitsForThePicture_ThenGivesOneFrame_AndWritesItInItsFolder()
    {
        int score = 7;
        _game.DebugTools.Register(new DebugReadout("game.score", "Score", "Game", "A score.", () => score.ToString()));
        var call = Ask();
        Assert.False(call.IsCompleted);

        var report = Report();

        long frame = _game.GameManager.LastFrameTime.FrameIndex;
        Assert.Equal(frame, report.GetProperty("frame").GetInt64());
        Assert.Equal(frame.ToString(), report.GetProperty("tools").GetProperty("time.frame").GetString());
        Assert.Equal("7", report.GetProperty("tools").GetProperty("game.score").GetString());
        Assert.Equal("First", report.GetProperty("world").GetProperty("name").GetString());
        Assert.False(report.GetProperty("paused").GetBoolean());
        Assert.NotEmpty(report.GetProperty("views").EnumerateArray());
        Assert.Equal("Started.", report.GetProperty("log")[0].GetProperty("message").GetString());
        Assert.True(report.GetProperty("errors").TryGetProperty("count", out _));
        Assert.Equal("report", report.GetProperty("kind").GetString());
        string image = report.GetProperty("file").GetString()!;
        Assert.Equal("image.png", Path.GetFileName(image));
        string written = report.GetProperty("report_file").GetString()!;
        Assert.Equal(Path.GetDirectoryName(image), Path.GetDirectoryName(written));
        Assert.Equal(_directory, Path.GetDirectoryName(Path.GetDirectoryName(written)));
        using var document = JsonDocument.Parse(File.ReadAllBytes(written));
        Assert.Equal(frame, document.RootElement.GetProperty("frame").GetInt64());
    }

    [Fact]
    public void AToolThatThrows_IsSaid_AndTheRestIsReported()
    {
        _game.DebugTools.Register(new DebugReadout("game.broken", "Broken", "Game", "Throws.", () => throw new InvalidOperationException("boom")));
        _game.DebugTools.Register(new DebugReadout("game.hidden", "Hidden", "Game", "Not now.", () => "x")
        {
            Unavailable = () => "Not in this level.",
        });

        var report = Report();

        Assert.Contains("boom", report.GetProperty("tools").GetProperty("game.broken").GetString());
        Assert.Equal("Not in this level.", report.GetProperty("unavailable").GetProperty("game.hidden").GetString());
        Assert.True(report.GetProperty("tools").TryGetProperty("time.frame", out _));
    }

    [Fact]
    public void ALongLog_IsCutFirst_AndSaidSo_UnderTheSizeOfAMessage()
    {
        for (int i = 0; i < RemoteReportCommands.LogLines; i++)
        {
            _source.Log.Add(new RemoteLogLine { Sequence = i + 1, Level = "info", Message = $"{i} " + new string('a', 20_000) });
        }

        var report = Report();

        Assert.True(report.GetProperty("log_truncated").GetBoolean());
        Assert.True(new FileInfo(report.GetProperty("report_file").GetString()!).Length <= RemoteReportCommands.MaxReportBytes);
        var log = report.GetProperty("log").EnumerateArray().ToList();
        Assert.StartsWith($"{RemoteReportCommands.LogLines - 1} ", log[^1].GetProperty("message").GetString());
        Assert.True(report.GetProperty("tools").TryGetProperty("time.frame", out _));
    }

    [Fact]
    public void AReportThatTimesOut_LeavesNoFolder()
    {
        double now = 0;
        var dispatcher = new RemoteDispatcher(_registry, () => now);
        var call = new RemoteCall(new RemoteRequest { Id = 1, Method = "debug.report" });
        dispatcher.Enqueue(call);
        dispatcher.Pump();
        Assert.NotEmpty(Directory.GetDirectories(_directory));

        now = 1000;
        dispatcher.Pump();

        Assert.Equal(RemoteErrorReasons.Timeout, call.Completion.Result.Error!.Data?.Reason);
        Assert.Empty(Directory.GetDirectories(_directory));
    }

    [Fact]
    public void WithoutAWorldOrAPicture_TheReportSaysSo()
    {
        var rig = new HeadlessGameRig(GameplayExecutionPolicies.Runtime);
        rig.Game.DebugTools.IsEnabled = true;
        var source = new Source(rig.Game) { IsPictureDrawn = true, PictureError = "Nothing was drawn." };
        var registry = new RemoteCommandRegistry();
        RemoteReportCommands.Register(registry, source, () => _directory);
        var dispatcher = new RemoteDispatcher(registry);
        var call = new RemoteCall(new RemoteRequest { Id = 1, Method = "debug.report" });

        dispatcher.Enqueue(call);
        dispatcher.Pump();
        dispatcher.Pump();

        var response = call.Completion.Result;
        Assert.Null(response.Error);
        var report = response.Result!.Value;
        Assert.Equal(JsonValueKind.Null, report.GetProperty("world").ValueKind);
        Assert.Equal("Nothing was drawn.", report.GetProperty("picture_error").GetString());
        Assert.False(report.TryGetProperty("file", out _));
        rig.Game.DebugTools.IsEnabled = false;
    }
}
