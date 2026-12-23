#if CASAENGINE_FIRST_WORLD_UPDATE_PROBE
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using CasaEngine.Core.Time;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.Application;

internal sealed class FirstWorldUpdateProbe
{
    internal const string EnableVariable = "CASAENGINE_FIRST_WORLD_UPDATE";
    internal const string WallDelayVariable = "CASAENGINE_FIRST_WORLD_WALL_MS";
    internal const string DeltaVariable = "CASAENGINE_FIRST_WORLD_U0_MS";

    private readonly int? _wallDelay;
    private readonly int? _delta;
    private readonly Action<string> _write;
    private bool _selected;
    private World _world;
    private string _worldIdentity;
    private double _waitMilliseconds;
    private long _worldReadyTimestamp;
    private int _presentations;
    private int _presentationsAtReady;
    private int _samples;
    private int _loopUpdates;

    private FirstWorldUpdateProbe(int? wallDelay, int? delta, Action<string> write)
    {
        _wallDelay = wallDelay;
        _delta = delta;
        _write = write;
    }

    internal static FirstWorldUpdateProbe Create(
        GameplayExecutionPolicy policy, Func<string, string> read, Action<string> write)
    {
        string enabled = read(EnableVariable);
        string wall = read(WallDelayVariable);
        string delta = read(DeltaVariable);
        if (enabled == null && wall == null && delta == null)
        {
            return null;
        }

        if (enabled != "1")
        {
            throw new InvalidOperationException($"Set {EnableVariable}=1 to activate the first world update probe.");
        }

        if (!IsRuntime(policy))
        {
            throw new InvalidOperationException($"{EnableVariable} is only supported when the runtime owns the game loop.");
        }

        return new FirstWorldUpdateProbe(
            ReadMilliseconds(WallDelayVariable, wall, 2000), ReadMilliseconds(DeltaVariable, delta, 500), write);
    }

    internal bool BeforeWorldReady(World world, GameplayExecutionPolicy gamePolicy)
    {
        if (_selected || !IsRuntime(gamePolicy) || !IsRuntime(world.ExecutionPolicy))
        {
            return false;
        }

        _selected = true;
        _world = world;
        _worldIdentity = $"world_id={world.Id:D} world={JsonSerializer.Serialize(world.Name)}";
        _presentationsAtReady = _presentations;
        _waitMilliseconds = Wait(_wallDelay.GetValueOrDefault());
        long timestamp = Stopwatch.GetTimestamp();
        _write(FormattableString.Invariant(
            $"first-world-update event=ready {_worldIdentity} timestamp={timestamp} frequency={Stopwatch.Frequency} wall_ms={Requested(_wallDelay)} waited_ms={_waitMilliseconds:R} u0_ms={Requested(_delta)}"));
        return true;
    }

    internal void WorldReadyReset(TimeSpan before, TimeSpan after)
    {
        _worldReadyTimestamp = Stopwatch.GetTimestamp();
        _write(FormattableString.Invariant(
            $"first-world-update event=WorldReady {_worldIdentity} timestamp={_worldReadyTimestamp} before_ms={before.TotalMilliseconds:R} after_ms={after.TotalMilliseconds:R}"));
    }

    internal bool IsAwaitingFirstPresentation(GameplayExecutionPolicy policy) =>
        _world != null && IsRuntime(policy) && _samples != 0 && _presentations == _presentationsAtReady;

    internal void UpdateStartingReset(long timestamp, TimeSpan before, TimeSpan after)
    {
        double gap = Stopwatch.GetElapsedTime(_worldReadyTimestamp, timestamp).TotalMilliseconds;
        _write(FormattableString.Invariant(
            $"first-world-update event=UpdateStarting {_worldIdentity} timestamp={Stopwatch.GetTimestamp()} after_ready_ms={gap:R} before_ms={before.TotalMilliseconds:R} after_ms={after.TotalMilliseconds:R}"));
    }

    internal FrameTime ObserveUpdate(World world, GameplayExecutionPolicy gamePolicy, FrameTime natural)
    {
        if (_world == null || !ReferenceEquals(_world, world))
        {
            return natural;
        }

        if (!IsRuntime(gamePolicy) || !IsRuntime(world.ExecutionPolicy))
        {
            StopObserving();
            return natural;
        }

        FrameTime delivered = natural;
        int sample = _samples;
        if (sample == 0 && _delta is int deltaMilliseconds)
        {
            float deltaSeconds = deltaMilliseconds / 1000f;
            delivered = new FrameTime(deltaSeconds * natural.TimeScale, deltaSeconds, natural.TotalTime,
                natural.UnscaledTotalTime, natural.TimeScale, natural.FrameIndex);
        }

        if (sample < 3)
        {
            _samples++;
            _write(FormattableString.Invariant(
                $"first-world-update event=U{sample} {_worldIdentity} frame={natural.FrameIndex} presentations={_presentations} wall_ms={Requested(_wallDelay)} waited_ms={_waitMilliseconds:R} u0_ms={Requested(_delta)} natural_s={natural.DeltaTime:R} natural_unscaled_s={natural.UnscaledDeltaTime:R} delivered_s={delivered.DeltaTime:R} delivered_unscaled_s={delivered.UnscaledDeltaTime:R} scale={natural.TimeScale:R}"));
        }

        // The pre-loop U0 is not part of the presentation's update count.
        if (sample != 0)
        {
            _loopUpdates++;
        }

        return delivered;
    }

    internal void FramePresented()
    {
        if (_selected && _world == null)
        {
            return;
        }

        _presentations++;
        if (_world == null)
        {
            return;
        }

        _write(FormattableString.Invariant(
            $"first-world-update event=presented {_worldIdentity} timestamp={Stopwatch.GetTimestamp()} presentations={_presentations} loop_updates={_loopUpdates}"));
        _loopUpdates = 0;
        if (_presentations - _presentationsAtReady == 2)
        {
            StopObserving();
        }
    }

    internal void StopObserving() => _world = null;

    private static bool IsRuntime(GameplayExecutionPolicy policy) =>
        policy is { UseExternalViewManagement: false, IsEditorPreview: false };

    private static int? ReadMilliseconds(string variable, string text, int max)
    {
        if (text == null)
        {
            return null;
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value > max)
        {
            throw new InvalidOperationException($"{variable} must be an integer between 0 and {max} milliseconds.");
        }

        return value;
    }

    private static string Requested(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? "none";

    private static double Wait(int milliseconds)
    {
        if (milliseconds == 0)
        {
            return 0d;
        }

        long start = Stopwatch.GetTimestamp();
        double elapsed = 0d;
        while (elapsed < milliseconds)
        {
            Thread.Sleep((int)Math.Ceiling(milliseconds - elapsed));
            elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        return elapsed;
    }
}
#endif
