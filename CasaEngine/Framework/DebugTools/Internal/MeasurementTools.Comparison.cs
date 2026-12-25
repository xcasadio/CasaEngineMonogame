using System.Globalization;
using System.Text;
using System.Text.Json;
using CasaEngine.Framework.Application;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>What a measure says of the machine it ran on; empty without a device.</summary>
internal readonly record struct MeasuredDevice(string Adapter, int Width, int Height, bool? VerticalSync);

/// <summary>Two periods, A then B, their comparison and the export of the measures.</summary>
internal sealed partial class MeasurementTools
{
    public const float DefaultPeriodSeconds = 5f;

    // 60 seconds at 240 frames a second; a faster game ends its period when the room is used up.
    private const int MaximumPeriodFrames = 14_400;
    private const string SideA = "A";
    private const string SideB = "B";

    private MeasurementPeriod _periodA;
    private MeasurementPeriod _periodB;
    private MeasurementPeriod _running;
    private string _runningSide;
    private long _periodEnd;
    private bool _isPeriodStarted;
    private Scene.World.World _periodWorld;
    private string _givenUp;
    private int _interruptions;
    private string _lastExport;
    private CachedText _comparisonText;

    public float PeriodSeconds { get; set; } = DefaultPeriodSeconds;

    /// <summary>The folder the export writes in.</summary>
    internal string OutputFolder { get; set; } = DebugOutputFolder.Path;

    internal Func<MeasuredDevice> ReadDevice { get; set; }

    private void InitializeComparison()
    {
        _comparisonText = new CachedText(this, BuildComparisonText);
        ReadDevice = ReadGameDevice;
    }

    private void RegisterComparison(DebugToolRegistry registry)
    {
        registry.Register(new DebugNumber(
            "perf.period_seconds", "Period", "Performance", "How long perf.measure_a and perf.measure_b measure.",
            1f, 60f, "s", () => PeriodSeconds, value => PeriodSeconds = value));
        RegisterPeriod(registry, "perf.measure_a", "Measure A", SideA);
        RegisterPeriod(registry, "perf.measure_b", "Measure B", SideB);
        registry.Register(new DebugReadout(
            "perf.comparison", "Comparison", "Performance", "What changed from A to B, in all and by step.",
            () => ComparisonText()));
        registry.Register(new DebugAction(
            "perf.export", "Export", "Performance", "Writes the last measure, and A and B, as CSV and JSON.", _ => Export()));
        registry.Register(new DebugReadout(
            "perf.last_export", "Last export", "Performance", "The files the last export wrote.",
            () => _lastExport ?? "Nothing exported yet."));
    }

    private void RegisterPeriod(DebugToolRegistry registry, string id, string title, string side)
        => registry.Register(new DebugAction(
            id, title, "Performance", "Measures for perf.period_seconds; pending until it is over.",
            _ => StartPeriod(side), 1, () => _runningSide == side)
        {
            Interruptions = () => _interruptions,
        });

    private void StartPeriod(string side)
    {
        GiveUpPeriod("another period was started");
        // Turning the measure on starts over, and may give A and B up.
        SetOn(true);
        double seconds = PeriodSeconds;
        _running = new MeasurementPeriod((int)Math.Min(MaximumPeriodFrames, Math.Ceiling(seconds * 240)));
        _runningSide = side;
        _isPeriodStarted = false;
        if (side == SideA)
        {
            _periodA = null;
            _periodB = null;
            _givenUp = null;
        }
        else
        {
            _periodB = null;
            // Without A, the message says why there is none.
            if (_periodA != null)
            {
                _givenUp = null;
            }
        }

        _comparisonText.Forget();
    }

    // A period keeps its steps by their number in the recorder that measured it: another recorder numbers them as it meets
    // them, so what an earlier one measured cannot be compared nor exported with it.
    private void GiveUpMeasuredPeriods()
    {
        if (_periodA == null && _periodB == null)
        {
            return;
        }

        _periodA = null;
        _periodB = null;
        _givenUp = "A and B were given up: the measure was restarted.";
        _comparisonText.Forget();
    }

    private void GiveUpPeriod(string reason)
    {
        if (_running == null)
        {
            return;
        }

        _givenUp = $"Period {_runningSide} was given up: {reason}.";
        _running = null;
        _runningSide = null;
        _periodWorld = null;
        _interruptions++;
        _comparisonText.Forget();
    }

    private void AddToPeriod(long now)
    {
        if (_running == null)
        {
            return;
        }

        var world = _game.GameManager?.CurrentWorld;
        if (!_isPeriodStarted)
        {
            _isPeriodStarted = true;
            _periodWorld = world;
            _periodEnd = now + (long)(PeriodSeconds * _ticksPerSecond);
        }

        if (_game.SimulationClock.IsPaused)
        {
            GiveUpPeriod("the game was paused");
            return;
        }

        if (!ReferenceEquals(world, _periodWorld))
        {
            GiveUpPeriod("the world changed");
            return;
        }

        _running.Add(Recorder);
        if (now < _periodEnd && !_running.IsFull)
        {
            return;
        }

        if (_runningSide == SideA)
        {
            _periodA = _running;
        }
        else
        {
            _periodB = _running;
        }

        _running = null;
        _runningSide = null;
        _periodWorld = null;
        _comparisonText.Forget();
    }

    private string ComparisonText() => Recorder == null ? Off : _comparisonText.Read();

    private string BuildComparisonText()
    {
        var text = new StringBuilder();
        if (_givenUp != null)
        {
            text.Append(_givenUp).Append('\n');
        }

        if (_running != null)
        {
            text.Append(CultureInfo.InvariantCulture, $"Period {_runningSide} is being measured.\n");
        }

        if (_periodA == null)
        {
            text.Append("Run perf.measure_a, change a setting, then run perf.measure_b.");
            return text.ToString();
        }

        var a = FrameSpread(_periodA);
        Append(text, SideA, _periodA.Count, a);
        if (_periodB == null)
        {
            text.Append("Change a setting, then run perf.measure_b.");
            return text.ToString();
        }

        var b = FrameSpread(_periodB);
        Append(text, SideB, _periodB.Count, b);
        text.Append("Frame: ").Append(Difference(a, b)).Append('\n');

        var changes = new List<(string Name, float Change)>();
        for (int step = 0; step < Recorder.StepCount; step++)
        {
            var first = StepSpread(_periodA, step);
            var second = StepSpread(_periodB, step);
            if (Spread.IsObserved(first, second, _periodA.Count, _periodB.Count))
            {
                changes.Add((StepPath(step), second.Median - first.Median));
            }
        }

        changes.Sort(static (left, right) => Math.Abs(right.Change).CompareTo(Math.Abs(left.Change)));
        foreach (var (name, change) in changes)
        {
            text.Append(CultureInfo.InvariantCulture, $"{name}: {change:+0.000;-0.000;0.000} ms\n");
        }

        if (ReadDevice().VerticalSync == true)
        {
            text.Append("Vertical sync is on: compare the work times, not the frames per second.\n");
        }

        return text.ToString().TrimEnd('\n');

        string Difference(in Spread first, in Spread second)
            => Spread.IsObserved(first, second, _periodA.Count, _periodB.Count)
                ? string.Create(CultureInfo.InvariantCulture,
                    $"observed difference, B is {Math.Abs(second.Median - first.Median):F3} ms {(second.Median < first.Median ? "shorter" : "longer")} than A in median.")
                : string.Create(CultureInfo.InvariantCulture,
                    $"no difference observed ({second.Median - first.Median:+0.000;-0.000;0.000} ms in median).");

        static void Append(StringBuilder text, string side, int count, in Spread spread)
            => text.Append(CultureInfo.InvariantCulture,
                $"{side}: {count} frames, median {spread.Median:F2} ms, 95% under {spread.Percentile95:F2} ms.\n");
    }

    private static Spread FrameSpread(MeasurementPeriod period)
    {
        var values = new float[period.Count];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = period.Frame(i);
        }

        return Spread.Of(values);
    }

    private static Spread StepSpread(MeasurementPeriod period, int step)
    {
        var values = new float[period.Count];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = period.Step(i, step);
        }

        return Spread.Of(values);
    }

    private void Export()
    {
        if (Recorder == null || Recorder.FrameCount == 0)
        {
            throw new InvalidOperationException("Nothing is measured yet: turn perf.measure on.");
        }

        var sets = new List<(string Name, MeasurementPeriod Frames)> { ("last", LastFrames()) };
        if (_periodA != null)
        {
            sets.Add((SideA, _periodA));
        }

        if (_periodB != null)
        {
            sets.Add((SideB, _periodB));
        }

        string stem = DebugOutputFolder.NewFile(OutputFolder, "measures", _now(), ".csv", ".json");
        File.WriteAllText(stem + ".csv", Csv(sets));
        File.WriteAllText(stem + ".json", Json(sets));
        _lastExport = $"{stem}.csv\n{stem}.json";
    }

    private MeasurementPeriod LastFrames()
    {
        var frames = new MeasurementPeriod(Recorder.FrameCount);
        for (int age = Recorder.FrameCount - 1; age >= 0; age--)
        {
            frames.Add(Recorder, age);
        }

        return frames;
    }

    private string Csv(List<(string Name, MeasurementPeriod Frames)> sets)
    {
        var text = new StringBuilder("set,frame,frame_ms");
        for (int step = 0; step < Recorder.StepCount; step++)
        {
            text.Append(',').Append(StepPath(step));
        }

        text.Append('\n');
        foreach (var (name, frames) in sets)
        {
            for (int i = 0; i < frames.Count; i++)
            {
                text.Append(CultureInfo.InvariantCulture, $"{name},{i},{frames.Frame(i)}");
                for (int step = 0; step < Recorder.StepCount; step++)
                {
                    text.Append(CultureInfo.InvariantCulture, $",{frames.Step(i, step)}");
                }

                text.Append('\n');
            }
        }

        return text.ToString();
    }

    private string Json(List<(string Name, MeasurementPeriod Frames)> sets)
    {
        var device = ReadDevice();
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteString("engine_version", typeof(CasaEngineGame).Assembly.GetName().Version?.ToString());
            json.WriteString("graphics_adapter", device.Adapter);
            json.WriteNumber("width", device.Width);
            json.WriteNumber("height", device.Height);
            if (device.VerticalSync is { } verticalSync)
            {
                json.WriteBoolean("vertical_sync", verticalSync);
            }

            json.WriteStartArray("sets");
            foreach (var (name, frames) in sets)
            {
                var whole = FrameSpread(frames);
                json.WriteStartObject();
                json.WriteString("name", name);
                json.WriteNumber("frames", frames.Count);
                json.WriteNumber("median_ms", whole.Median);
                json.WriteNumber("percentile95_ms", whole.Percentile95);
                json.WriteStartArray("steps");
                for (int step = 0; step < Recorder.StepCount; step++)
                {
                    var spread = StepSpread(frames, step);
                    json.WriteStartObject();
                    json.WriteString("name", StepPath(step));
                    json.WriteNumber("median_ms", spread.Median);
                    json.WriteNumber("percentile95_ms", spread.Percentile95);
                    json.WriteEndObject();
                }

                json.WriteEndArray();
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private MeasuredDevice ReadGameDevice()
    {
        if (_game.Services?.GetService(typeof(IGraphicsDeviceService)) is not IGraphicsDeviceService { GraphicsDevice: { } device })
        {
            return new MeasuredDevice(string.Empty, 0, 0, null);
        }

        var parameters = device.PresentationParameters;
        return new MeasuredDevice(device.Adapter.Description, parameters.BackBufferWidth, parameters.BackBufferHeight,
            parameters.PresentationInterval != PresentInterval.Immediate);
    }
}
