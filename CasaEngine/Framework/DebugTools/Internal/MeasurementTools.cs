using System.Diagnostics;
using System.Globalization;
using System.Text;
using CasaEngine.Framework.Application;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>What the game or the tools asked the device to draw in one frame.</summary>
internal readonly record struct DrawTotals(long Draws, long Primitives, long Targets, long Sprites)
{
    public static DrawTotals Of(in GraphicsMetrics metrics)
        => new(metrics.DrawCount, metrics.PrimitiveCount, metrics.TargetCount, metrics.SpriteCount);

    public static DrawTotals operator -(in DrawTotals left, in DrawTotals right)
        => new(left.Draws - right.Draws, left.Primitives - right.Primitives, left.Targets - right.Targets, left.Sprites - right.Sprites);
}

/// <summary>
/// The measure of one game: the time of its frames and of their steps, what they draw, what they allocate and their hitches.
/// While the measure is on, a frame costs no allocation; the texts are made when read, at most four times a second.
/// </summary>
internal sealed partial class MeasurementTools
{
    public const int HitchCapacity = 16;
    public const int CurveCapacity = 150;
    public const float DefaultHitchMilliseconds = 33f;

    private const string Off = "Measurement is off: turn perf.measure on.";
    private const string NoFrame = "No frame measured yet.";

    private readonly CasaEngineGame _game;
    private readonly Func<long> _timestamp;
    private readonly long _ticksPerSecond;
    private readonly Func<DateTime> _now;

    private readonly Hitch[] _hitches = new Hitch[HitchCapacity];
    private int _nextHitch;
    private int _hitchCount;

    private readonly long[] _intervals = new long[FrameRecorder.FrameCapacity];
    private readonly long[] _allocations = new long[FrameRecorder.FrameCapacity];
    private int _nextSample;
    private int _sampleCount;
    private bool _hasLastFrame;
    private long _lastFrameEnd;
    private long _lastAllocated;
    private int _gen0;
    private int _gen1;
    private int _gen2;

    private readonly float[] _curve = new float[CurveCapacity];
    private readonly CachedText _curveText;

    private DrawTotals _atGameStart;
    private DrawTotals _atGameEnd;
    private DrawTotals _gameDraws;
    private DrawTotals _toolDraws;
    private bool _hasDraws;

    private readonly CachedText _frameText;
    private readonly CachedText _stepsText;
    private readonly CachedText _drawsText;
    private readonly CachedText _memoryText;
    private readonly CachedText _hitchesText;
    private readonly CachedText _visibilityText;

    public MeasurementTools(CasaEngineGame game)
        : this(game, Stopwatch.GetTimestamp, Stopwatch.Frequency, () => DateTime.Now)
    {
    }

    public MeasurementTools(CasaEngineGame game, Func<long> timestamp, long ticksPerSecond, Func<DateTime> now)
    {
        _game = game;
        _timestamp = timestamp;
        _ticksPerSecond = ticksPerSecond;
        _now = now;
        InitializeComparison();
        _frameText = new CachedText(this, BuildFrameText);
        _stepsText = new CachedText(this, BuildStepsText);
        _drawsText = new CachedText(this, BuildDrawsText);
        _memoryText = new CachedText(this, BuildMemoryText);
        _hitchesText = new CachedText(this, BuildHitchesText);
        _visibilityText = new CachedText(this, BuildVisibilityText);
        _curveText = new CachedText(this, BuildCurveText);
    }

    /// <summary>The recorder of the measure, kept after the measure stops; null before it first starts.</summary>
    public FrameRecorder Recorder { get; private set; }

    public bool IsOn { get; private set; }

    public bool IsCurveShown { get; private set; }

    public float HitchMilliseconds { get; set; } = DefaultHitchMilliseconds;

    public DrawTotals GameDraws => _gameDraws;

    public DrawTotals ToolDraws => _toolDraws;

    public void Register(DebugToolRegistry registry)
    {
        registry.Register(new DebugToggle(
            "perf.measure", "Measure", "Performance", "Records the time, the draws and the memory of each frame.",
            () => IsOn, SetOn));
        registry.Register(new DebugToggle(
            "perf.overlay", "Curve", "Performance", "Draws the time of the last frames over the game; turns the measure on.",
            () => IsCurveShown, SetCurve)
        {
            Unavailable = () => _game.ExecutionPolicy.UseExternalViewManagement ? "Only a game run alone draws the curve." : null,
        });
        registry.Register(new DebugReadout(
            "perf.frame", "Frame", "Performance", "Frames per second and time of a frame.", () => _frameText.Read()));
        registry.Register(new DebugReadout(
            "perf.steps", "Steps", "Performance", "Average time of each step of a frame.", () => _stepsText.Read()));
        registry.Register(new DebugReadout(
            "perf.visibility", "Visibility", "Performance", "What the search for the visible entities kept in the last frame.",
            () => IsOn ? _visibilityText.Read() : Off));
        registry.Register(new DebugReadout(
            "perf.draws", "Draws", "Performance", "What the last frame drew, the game and the tools apart.", () => _drawsText.Read()));
        registry.Register(new DebugReadout(
            "perf.memory", "Memory", "Performance", "Managed memory, allocation per frame and collections.", () => _memoryText.Read()));
        registry.Register(new DebugNumber(
            "perf.hitch_ms", "Hitch above", "Performance", "A frame whose work lasts longer is kept as a hitch.",
            5f, 1000f, "ms", () => HitchMilliseconds, value => HitchMilliseconds = value));
        registry.Register(new DebugReadout(
            "perf.hitches", "Hitches", "Performance", "The last hitches: time, duration and slowest step.", () => _hitchesText.Read()));
        RegisterComparison(registry);
        RegisterGpu(registry);
    }

    public void SetCurve(bool value)
    {
        if (value)
        {
            SetOn(true);
        }

        IsCurveShown = value;
    }

    /// <summary>The work of the last kept frames in milliseconds, the oldest first.</summary>
    public ReadOnlySpan<float> CurveSamples()
    {
        int count = Math.Min(Recorder?.FrameCount ?? 0, CurveCapacity);
        for (int i = 0; i < count; i++)
        {
            _curve[i] = (float)(Recorder.GetFrameTicks(count - 1 - i) * 1000.0 / Recorder.TicksPerSecond);
        }

        return _curve.AsSpan(0, count);
    }

    public string CurveText() => _curveText.Read();

    public void SetOn(bool value)
    {
        if (value == IsOn)
        {
            return;
        }

        IsOn = value;
        if (value)
        {
            DetachGpuTimer();
            Reset();
            AttachGpuTimer();
        }
        else
        {
            IsCurveShown = false;
            DetachGpuTimer();
            GiveUpPeriod("the measure was turned off");
        }

        _game.FrameRecorder = value ? Recorder : null;
    }

    /// <summary>After a frame the recorder kept.</summary>
    public void AfterFrame()
    {
        long now = _timestamp();
        long allocated = GC.GetAllocatedBytesForCurrentThread();
        if (_hasLastFrame)
        {
            _intervals[_nextSample] = now - _lastFrameEnd;
            _allocations[_nextSample] = allocated - _lastAllocated;
            _nextSample = (_nextSample + 1) % _intervals.Length;
            _sampleCount = Math.Min(_sampleCount + 1, _intervals.Length);
        }

        _lastFrameEnd = now;
        _hasLastFrame = true;
        _lastAllocated = allocated;
        AddToPeriod(now);
        if (_gpuTimer == null)
        {
            AttachGpuTimer();
        }

        long ticks = Recorder.GetFrameTicks(0);
        double milliseconds = ticks * 1000.0 / Recorder.TicksPerSecond;
        if (milliseconds <= HitchMilliseconds)
        {
            return;
        }

        int slowest = -1;
        long self = 0;
        for (int step = 0; step < Recorder.StepCount; step++)
        {
            long candidate = Recorder.GetStep(0, step).Self;
            if (candidate > self)
            {
                self = candidate;
                slowest = step;
            }
        }

        _hitches[_nextHitch] = new Hitch(
            _now(), _game.GameManager?.LastFrameTime.FrameIndex ?? 0, milliseconds, slowest, self * 1000.0 / Recorder.TicksPerSecond);
        _nextHitch = (_nextHitch + 1) % HitchCapacity;
        _hitchCount = Math.Min(_hitchCount + 1, HitchCapacity);
    }

    public void BeginGameDraw(in DrawTotals totals) => _atGameStart = totals;

    public void EndGameDraw(in DrawTotals totals)
    {
        _atGameEnd = totals;
        _gameDraws = totals - _atGameStart;
    }

    public void EndToolDraw(in DrawTotals totals)
    {
        _toolDraws = totals - _atGameEnd;
        _hasDraws = true;
    }

    private void Reset()
    {
        Recorder = new FrameRecorder(_timestamp, _ticksPerSecond);
        GiveUpMeasuredPeriods();
        _nextHitch = _hitchCount = 0;
        _nextSample = _sampleCount = 0;
        _hasLastFrame = false;
        _gen0 = GC.CollectionCount(0);
        _gen1 = GC.CollectionCount(1);
        _gen2 = GC.CollectionCount(2);
        _gameDraws = _toolDraws = default;
        _hasDraws = false;
        _frameText.Forget();
        _stepsText.Forget();
        _drawsText.Forget();
        _memoryText.Forget();
        _hitchesText.Forget();
        _visibilityText.Forget();
        _curveText.Forget();
    }

    private string BuildCurveText()
    {
        long total = 0;
        for (int i = 0; i < _sampleCount; i++)
        {
            total += _intervals[i];
        }

        double framesPerSecond = total > 0 ? _sampleCount * (double)_ticksPerSecond / total : 0.0;
        return string.Create(CultureInfo.InvariantCulture,
            $"{framesPerSecond:F0} fps  work {Recorder.GetFrameTicks(0) * 1000.0 / Recorder.TicksPerSecond:F1} ms  draws {_gameDraws.Draws}");
    }

    private string BuildFrameText()
    {
        int count = Recorder.FrameCount;
        var work = new long[count];
        for (int age = 0; age < count; age++)
        {
            work[age] = Recorder.GetFrameTicks(age);
        }

        Array.Sort(work);
        double toMs = 1000.0 / Recorder.TicksPerSecond;
        var text = new StringBuilder();
        if (_sampleCount > 0)
        {
            long total = 0;
            for (int i = 0; i < _sampleCount; i++)
            {
                total += _intervals[i];
            }

            double seconds = (double)total / _ticksPerSecond;
            text.Append(CultureInfo.InvariantCulture, $"{_sampleCount / seconds:F1} frames per second. ");
        }

        text.Append(CultureInfo.InvariantCulture,
            $"Work of a frame over {count} frames: median {work[count / 2] * toMs:F2} ms, 95% under {work[(count - 1) * 95 / 100] * toMs:F2} ms, worst {work[count - 1] * toMs:F2} ms.");
        if (Recorder.DiscardedFrames > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $" {Recorder.DiscardedFrames} broken frames left out.");
        }

        return text.ToString();
    }

    private string BuildVisibilityText()
    {
        int views = Recorder.GetCount(0, FrameCounter.Views);
        return string.Create(CultureInfo.InvariantCulture,
            $"{Recorder.GetCount(0, FrameCounter.IndexedEntities)} indexed, {Recorder.GetCount(0, FrameCounter.KeptForViews)} kept for {views} {(views == 1 ? "view" : "views")}, {Recorder.GetCount(0, FrameCounter.AddedForShadows)} more for shadows, {Recorder.GetCount(0, FrameCounter.ReindexedEntities)} re-indexed, {Recorder.GetCount(0, FrameCounter.UnboundedEntities)} without usable bounds");
    }

    private string BuildStepsText()
    {
        var text = new StringBuilder();
        for (int step = 0; step < Recorder.StepCount; step++)
        {
            if (Recorder.GetStepParent(step) < 0)
            {
                AppendStep(text, step, 0);
            }
        }

        if (Recorder.OverflowCount > 0)
        {
            text.Append(CultureInfo.InvariantCulture, $"{Recorder.OverflowCount} steps were too many to record.\n");
        }

        return text.ToString().TrimEnd('\n');
    }

    private void AppendStep(StringBuilder text, int step, int depth)
    {
        int count = Recorder.FrameCount;
        long total = 0;
        long self = 0;
        long calls = 0;
        for (int age = 0; age < count; age++)
        {
            var sample = Recorder.GetStep(age, step);
            total += sample.Total;
            self += sample.Self;
            calls += sample.Calls;
        }

        double toMs = 1000.0 / Recorder.TicksPerSecond / count;
        text.Append(' ', depth * 2);
        text.Append(CultureInfo.InvariantCulture,
            $"{Recorder.GetStepName(step)} {total * toMs:F2} ms (own {self * toMs:F2} ms) x{(double)calls / count:0.#}\n");

        for (int child = 0; child < Recorder.StepCount; child++)
        {
            if (Recorder.GetStepParent(child) == step)
            {
                AppendStep(text, child, depth + 1);
            }
        }
    }

    private string BuildDrawsText()
        => _hasDraws
            ? $"Game: {Describe(_gameDraws)}\nTools: {Describe(_toolDraws)}"
            : "No frame drawn on a device yet.";

    private static string Describe(in DrawTotals totals)
        => string.Create(CultureInfo.InvariantCulture,
            $"{totals.Draws} draws, {totals.Primitives} primitives, {totals.Sprites} sprites, {totals.Targets} target changes");

    private string BuildMemoryText()
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"Managed memory: {GC.GetTotalMemory(false) / 1048576.0:F1} MB. ");
        if (_sampleCount > 0)
        {
            long total = 0;
            long worst = 0;
            for (int i = 0; i < _sampleCount; i++)
            {
                total += _allocations[i];
                worst = Math.Max(worst, _allocations[i]);
            }

            text.Append(CultureInfo.InvariantCulture,
                $"Game thread per frame: {total / _sampleCount} bytes on average, {worst} at most. ");
        }

        text.Append(CultureInfo.InvariantCulture,
            $"Collections since the measure began: {GC.CollectionCount(0) - _gen0} gen0, {GC.CollectionCount(1) - _gen1} gen1, {GC.CollectionCount(2) - _gen2} gen2.");
        return text.ToString();
    }

    private string BuildHitchesText()
    {
        if (_hitchCount == 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"No frame above {HitchMilliseconds:0.#} ms.");
        }

        var text = new StringBuilder();
        for (int age = 0; age < _hitchCount; age++)
        {
            var hitch = _hitches[(_nextHitch - 1 - age + HitchCapacity) % HitchCapacity];
            text.Append(CultureInfo.InvariantCulture, $"{hitch.Time:HH:mm:ss} frame {hitch.Frame}: {hitch.Milliseconds:F1} ms");
            if (hitch.Step >= 0)
            {
                text.Append(CultureInfo.InvariantCulture, $", slowest {StepPath(hitch.Step)} {hitch.StepMilliseconds:F1} ms");
            }

            text.Append('\n');
        }

        return text.ToString().TrimEnd('\n');
    }

    private string StepPath(int step)
    {
        int parent = Recorder.GetStepParent(step);
        return parent < 0 ? Recorder.GetStepName(step) : $"{StepPath(parent)}/{Recorder.GetStepName(step)}";
    }

    private readonly record struct Hitch(DateTime Time, long Frame, double Milliseconds, int Step, double StepMilliseconds);

    /// <summary>A text rebuilt at most four times a second: the panel of the editor reads it at every frame.</summary>
    private sealed class CachedText(MeasurementTools owner, Func<string> build)
    {
        private string _text;
        private long _builtAt;

        public void Forget() => _text = null;

        public string Read()
        {
            if (owner.Recorder == null)
            {
                return Off;
            }

            long now = owner._timestamp();
            if (_text != null && now - _builtAt < owner._ticksPerSecond / 4)
            {
                return _text;
            }

            // A text without a frame is not kept: the first measured one replaces it at once.
            if (owner.Recorder.FrameCount == 0)
            {
                return NoFrame;
            }

            _builtAt = now;
            return _text = build();
        }
    }
}
