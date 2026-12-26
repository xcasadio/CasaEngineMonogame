using System.Globalization;
using System.Text;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scripting.Coroutines;
using GameWorld = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// The running coroutines and cutscene of the current world, as texts. They are made only when read, and at most four times
/// a second.
/// </summary>
internal sealed class ScriptReadouts
{
    private const double RefreshSeconds = 0.25;

    private readonly Func<GameWorld> _world;
    private readonly Func<double> _seconds;
    private Cached _coroutines;
    private Cached _cutscene;

    public ScriptReadouts(Func<GameWorld> world, Func<double> seconds)
    {
        _world = world;
        _seconds = seconds;
    }

    public void Register(DebugToolRegistry registry)
    {
        registry.Register(new DebugReadout(
            "inspect.coroutines", "Coroutines", "Inspection", "The running coroutines of the world, and what each waits for.",
            CoroutinesText));
        registry.Register(new DebugReadout(
            "inspect.cutscene", "Cutscene", "Inspection", "The cutscene of the world, its state and its current action.",
            CutsceneText));
    }

    public string CoroutinesText() => _coroutines.Read(_seconds(), this, static readouts => Describe(readouts._world()?.CoroutineManager));

    public string CutsceneText() => _cutscene.Read(_seconds(), this, static readouts => Describe(readouts._world()?.CutsceneDirector));

    private static string Describe(CoroutineManager manager)
    {
        if (manager == null)
        {
            return "No world.";
        }

        var running = manager.GetActiveCoroutines();
        if (running.Count == 0)
        {
            return "No coroutine is running.";
        }

        var text = new StringBuilder();
        for (int i = 0; i < running.Count; i++)
        {
            var coroutine = running[i];
            if (i > 0)
            {
                text.Append('\n');
            }

            text.Append('#').Append(coroutine.Id).Append(' ').Append(coroutine.Name ?? "coroutine");
            if (!string.IsNullOrEmpty(coroutine.OwnerName))
            {
                text.Append(" (").Append(coroutine.OwnerName).Append(')');
            }

            text.Append(": ").Append(coroutine.State);
            if (!string.IsNullOrEmpty(coroutine.CurrentInstruction))
            {
                text.Append(", ").Append(coroutine.CurrentInstruction);
            }

            if (coroutine.RemainingTime is { } remaining)
            {
                text.Append(", ").Append(remaining.ToString("0.0", CultureInfo.InvariantCulture)).Append(" s left");
            }
        }

        return text.ToString();
    }

    private static string Describe(CutsceneDirector director)
    {
        if (director == null)
        {
            return "No world.";
        }

        var snapshot = director.GetDebugSnapshot();
        if (snapshot.State == CutsceneRuntimeState.Idle)
        {
            return "No cutscene.";
        }

        var text = new StringBuilder(string.IsNullOrEmpty(snapshot.AssetName) ? "Cutscene" : snapshot.AssetName)
            .Append(": ").Append(snapshot.State);
        if (snapshot.State == CutsceneRuntimeState.Playing && !string.IsNullOrEmpty(snapshot.ActiveActionType))
        {
            text.Append("\naction ").Append(snapshot.ActiveActionType);
            if (!string.IsNullOrEmpty(snapshot.ActiveActionEntityName))
            {
                text.Append(" (").Append(snapshot.ActiveActionEntityName).Append(')');
            }

            if (!string.IsNullOrEmpty(snapshot.ActiveActionState))
            {
                text.Append(", ").Append(snapshot.ActiveActionState);
            }
        }

        return text.ToString();
    }

    private struct Cached
    {
        private string _text;
        private double _madeAt;

        public string Read(double now, ScriptReadouts readouts, Func<ScriptReadouts, string> make)
        {
            if (_text == null || now - _madeAt >= RefreshSeconds || now < _madeAt)
            {
                _text = make(readouts);
                _madeAt = now;
            }

            return _text;
        }
    }
}
