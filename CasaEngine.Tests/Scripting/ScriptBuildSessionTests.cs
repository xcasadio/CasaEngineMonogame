using CasaEngine.Core.Logging;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.EditorServices.Scripting;
using CasaEngine.Framework.Application;
using Xunit;

namespace CasaEngine.Tests.Scripting;

/// <summary>The build of the editor in the background and the Play that waits for it, with a compiler the test holds.</summary>
public sealed class ScriptBuildSessionTests : IDisposable
{
    private readonly List<string> _events = [];
    private readonly ManualResetEventSlim _compilerMayEnd = new();
    private readonly ScriptBuildSession _session;
    private readonly int _editorThread = Environment.CurrentManagedThreadId;
    private bool _mayLoad = true;
    private bool _buildSucceeds = true;
    private int _sourceChanges;
    private string? _throwsFrom;
    private int _builds;
    private readonly System.Collections.Concurrent.BlockingCollection<CancellationToken> _compiling = [];
    private EditorPlayOptions? _started;

    public ScriptBuildSessionTests()
    {
        _session = new ScriptBuildSession(() => _mayLoad, options =>
        {
            _started = options;
            _events.Add("play");
        });
    }

    public void Dispose()
    {
        _compilerMayEnd.Set();
        _compilerMayEnd.Dispose();
    }

    [Fact]
    public void PlayStartsByItself_OnceTheBuildIsLoaded()
    {
        var options = new EditorPlayOptions { Mode = GameStartMode.FullGame };
        _session.Request(Prepare, options);
        _session.Update();

        Assert.True(_session.IsBuilding);
        Assert.True(_session.IsPlayPending);
        Assert.Equal(new[] { "prepare" }, _events);

        Finish();

        Assert.Equal(new[] { "prepare", "load", "play" }, _events);
        Assert.Same(options, _started);
        Assert.False(_session.IsBuilding);
    }

    [Fact]
    public void AFailedBuild_DoesNotStartPlay()
    {
        _buildSucceeds = false;
        _session.Request(Prepare, new EditorPlayOptions());

        Finish();

        Assert.Equal(new[] { "prepare", "load" }, _events);
        Assert.False(_session.IsPlayPending);
    }

    [Fact]
    public void AWithdrawnPlay_LetsTheBuildLoad()
    {
        _session.Request(Prepare, new EditorPlayOptions());

        _session.WithdrawPlay();
        Finish();

        Assert.Equal(new[] { "prepare", "load" }, _events);
    }

    [Fact]
    public void ASourceChangedDuringTheBuild_BuildsAgainBeforePlay()
    {
        _sourceChanges = 1;
        _session.Request(Prepare, new EditorPlayOptions());

        Finish();

        Assert.Equal(new[] { "prepare", "discard", "prepare", "load", "play" }, _events);
    }

    [Fact]
    public void WithoutPlay_AChangedSourceIsLeftForTheNextBuild()
    {
        _sourceChanges = 1;
        _session.Request(Prepare);

        Finish();

        Assert.Equal(new[] { "prepare", "load" }, _events);
    }

    [Fact]
    public void PlayAskedDuringABuild_WaitsForThatBuild()
    {
        _session.Request(Prepare);

        _session.Request(Prepare, new EditorPlayOptions());
        Finish();

        Assert.Equal(new[] { "prepare", "load", "play" }, _events);
    }

    // A drag or a field being typed in.
    [Fact]
    public void TheLoad_WaitsForTheAuthorToLetGo()
    {
        _mayLoad = false;
        _session.Request(Prepare, new EditorPlayOptions());
        _compilerMayEnd.Set();
        WaitUntil(() => _session.IsWaitingToLoad);

        _session.Update();
        Assert.Equal(new[] { "prepare" }, _events);

        _mayLoad = true;
        _session.Update();
        Assert.Equal(new[] { "prepare", "load", "play" }, _events);
    }

    [Fact]
    public void AnAbandonedBuild_IsNeverLoaded()
    {
        _session.Request(Prepare, new EditorPlayOptions());

        _session.Abandon();
        Assert.False(_session.IsBuilding);
        Assert.False(_session.IsPlayPending);
        _compilerMayEnd.Set();
        WaitUntil(() => _events.Contains("discard"));
        _session.Update();

        Assert.Equal(new[] { "prepare", "discard" }, _events);
    }

    // The editor is closed: nothing would watch a compiler left running, of this project or of one left before (D4).
    [Fact]
    public void Close_CancelsEveryBuildStillRunning()
    {
        _session.Request(Prepare);
        var abandoned = TakeCompiling();
        _session.Abandon();
        Assert.False(abandoned.IsCancellationRequested);
        _session.Request(Prepare);
        var current = TakeCompiling();

        _session.Close();

        Assert.True(abandoned.IsCancellationRequested);
        Assert.True(current.IsCancellationRequested);
        Assert.False(_session.IsBuilding);
    }

    private CancellationToken TakeCompiling()
    {
        Assert.True(_compiling.TryTake(out var token, TimeSpan.FromSeconds(30)));
        return token;
    }

    // A remote play.start that was waiting must be able to say why Play did not start.
    [Fact]
    public void AProjectLeftDuringABuild_SaysWhyPlayDidNotStart()
    {
        var logger = new ErrorLogger();
        Logs.AddLogger(logger);
        _session.Request(Prepare, new EditorPlayOptions());

        _session.Abandon();

        Assert.Contains("the project was closed", _session.PlayRefusal);
        Assert.Contains(logger.Errors, line => line.Contains(_session.PlayRefusal!, StringComparison.Ordinal));
    }

    [Fact]
    public void AWithdrawnPlay_SaysSo_AndTheNextRequestForgetsIt()
    {
        _session.Request(Prepare, new EditorPlayOptions());
        _session.WithdrawPlay();
        Assert.Contains("withdrawn", _session.PlayRefusal);

        _session.Request(Prepare, new EditorPlayOptions());

        Assert.Null(_session.PlayRefusal);
    }

    [Fact]
    public void AnAbandonedBuildNobodyWaitedFor_LogsNoRefusal()
    {
        _session.Request(Prepare);

        _session.Abandon();

        Assert.Null(_session.PlayRefusal);
    }

    private sealed class ErrorLogger : ILogger
    {
        public System.Collections.Concurrent.ConcurrentQueue<string> Errors { get; } = new();

        public void Close() { }
        public void WriteTrace(string msg) { }
        public void WriteDebug(string msg) { }
        public void WriteInfo(string msg) { }
        public void WriteWarning(string msg) { }
        public void WriteError(string msg) => Errors.Enqueue(msg);
    }

    [Fact]
    public void NothingToBuild_DoesNotStartPlay()
    {
        _session.Request(() => null, new EditorPlayOptions());

        Assert.False(_session.IsBuilding);
        Assert.False(_session.IsPlayPending);
    }

    // A future date on a file, or a target that writes a source at each build: it is never up to date.
    [Fact]
    public void SourcesThatAlwaysLookChanged_AreBuiltAgainOnceOnly()
    {
        _sourceChanges = int.MaxValue;
        _session.Request(Prepare, new EditorPlayOptions());

        Finish();

        Assert.Equal(new[] { "prepare", "discard", "prepare", "load", "play" }, _events);
    }

    // A folder of the project that cannot be read, or a load that fails: the editor goes on.
    [Theory]
    [InlineData("prepare")]
    [InlineData("changed")]
    [InlineData("load")]
    public void AnExceptionOfAStep_CancelsPlay_AndLeavesTheEditorRunning(string step)
    {
        _throwsFrom = step;

        _session.Request(Prepare, new EditorPlayOptions());
        Finish();

        Assert.False(_session.IsPlayPending);
        Assert.DoesNotContain("play", _events);
    }

    private ScriptBuildWork Prepare()
    {
        ThrowFrom("prepare");
        _events.Add("prepare");
        _builds++;
        return new FakeWork(this);
    }

    private void ThrowFrom(string step)
    {
        if (_throwsFrom == step)
        {
            throw new UnauthorizedAccessException(step);
        }
    }

    private void Finish()
    {
        _compilerMayEnd.Set();
        WaitUntil(() => !_session.IsBuilding);
    }

    private void WaitUntil(Func<bool> done)
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (!done())
        {
            Assert.True(DateTime.UtcNow < deadline, "The build did not end: " + string.Join(", ", _events));
            Thread.Sleep(5);
            _session.Update();
        }
    }

    private sealed class FakeWork(ScriptBuildSessionTests test) : ScriptBuildWork
    {
        private bool _compiled;

        public override void Compile(CancellationToken cancellation)
        {
            test._compiling.Add(cancellation);
            Assert.NotEqual(test._editorThread, Environment.CurrentManagedThreadId);
            test._compilerMayEnd.Wait(TimeSpan.FromSeconds(30));
            _compiled = true;
        }

        public override bool HasSourcesChanged()
        {
            test.ThrowFrom("changed");
            return test._sourceChanges-- > 0;
        }

        public override bool Load()
        {
            Assert.True(_compiled);
            Assert.Equal(test._editorThread, Environment.CurrentManagedThreadId);
            test.ThrowFrom("load");
            test._events.Add("load");
            return test._buildSucceeds;
        }

        public override void Discard()
        {
            lock (test._events)
            {
                test._events.Add("discard");
            }
        }
    }
}
