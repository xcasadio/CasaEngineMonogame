using CasaEngine.Core.Time;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Cutscenes;

/// <summary>
/// An At plays its actions exactly as the same actions written after a Wait (ADR-0542): every other action starts and
/// ends at the same update and the cutscene ends at the same update, with no tolerance.
/// </summary>
public sealed class CutsceneWaitAtEquivalenceTests
{
    private const int MaxUpdates = 600;

    /// <summary>The update before which the game sends the signal "go".</summary>
    private const int SignalUpdate = 23;

    public enum Clock
    {
        World60,
        World30,
        WorldIrregular,
        Manual15,
        Manual60,
    }

    private static readonly Dictionary<string, (Func<CutsceneActionData> Waits, Func<CutsceneActionData> Ats)> Cases = new()
    {
        ["head of a parallel branch"] = (
            () => Par(Seq(Wait(0.5f), Move("a", 0.3f), Event("b")), Move("c", 1.2f)),
            () => Par(Seq(At(0.5f, Move("a", 0.3f), Event("b"))), Move("c", 1.2f))),
        ["middle of a sequence"] = (
            () => Seq(Move("a", 0.43f), Wait(0.5f), Move("b", 0.2f)),
            () => Seq(Move("a", 0.43f), At(0.5f, Move("b", 0.2f)))),
        ["after a wait for a signal"] = (
            () => Seq(Signal("go"), Wait(0.5f), Event("a")),
            () => Seq(Signal("go"), At(0.5f, Event("a")))),
        ["repeat of three laps"] = (
            () => Repeat(3, Move("a", 0.21f), Wait(0.5f), Move("b", 0.13f), Wait(0.2f)),
            () => Repeat(3, Move("a", 0.21f), At(0.5f, Move("b", 0.13f)), Wait(0.2f))),
        ["endless repeat"] = (
            () => Repeat(0, Move("a", 0.21f), Wait(0.5f), Event("b"), Wait(0.2f)),
            () => Repeat(0, Move("a", 0.21f), At(0.5f, Event("b")), Wait(0.2f))),
        ["several actions and an ending wait"] = (
            () => Seq(Wait(0.31f), Event("a"), Move("b", 0.2f), Wait(0.45f), Move("c", 0.1f), Wait(0.3f)),
            () => Seq(At(0.31f, Event("a"), Move("b", 0.2f)), At(0.45f, Move("c", 0.1f)), Wait(0.3f))),
        ["two waits in a row, between updates"] = (
            () => Seq(Wait(0.025f), Wait(0.025f), Event("a"), Move("b", 0.2f)),
            () => Seq(At(0.025f, At(0.025f, Event("a"), Move("b", 0.2f))))),
        ["three waits in a row"] = (
            () => Seq(Wait(0.11f), Wait(0.35f), Wait(0.07f), Event("a")),
            () => Seq(At(0.11f, At(0.35f, At(0.07f, Event("a")))))),
        ["wait of zero seconds"] = (
            () => Seq(Event("a"), Wait(0f), Event("b"), Move("c", 0.2f)),
            () => Seq(Event("a"), At(0f, Event("b"), Move("c", 0.2f)))),
        ["wait inside an at"] = (
            () => Seq(At(0.4f, Wait(0.3f), Move("a", 0.2f)), Event("b")),
            () => Seq(At(0.4f, At(0.3f, Move("a", 0.2f))), Event("b"))),
        ["wait before an at"] = (
            () => Seq(Event("a"), Wait(0.33f), At(0.2f, Event("b")), Move("c", 0.1f)),
            () => Seq(Event("a"), At(0.33f, At(0.2f, Event("b")), Move("c", 0.1f)))),
    };

    public static TheoryData<string, Clock> AllCases()
    {
        var data = new TheoryData<string, Clock>();
        foreach (var name in Cases.Keys)
        {
            foreach (var clock in Enum.GetValues<Clock>())
            {
                data.Add(name, clock);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllCases))]
    public void AnAt_PlaysAsTheSameActionsAfterAWait(string name, Clock clock)
    {
        var (waits, ats) = Cases[name];

        var written = Run(waits(), clock);
        var rewritten = Run(ats(), clock);

        Assert.NotEmpty(written.Trace);
        Assert.Equal(written.Trace, rewritten.Trace);
        Assert.Equal(written.EndUpdate, rewritten.EndUpdate);
        Assert.Equal(name == "endless repeat", written.EndUpdate == 0);
    }

    [Fact]
    public void TwoShortWaitsInARow_DoNotEqualOneWaitOfTheirSum()
    {
        var two = Run(Seq(Wait(0.025f), Wait(0.025f), Event("a")), Clock.World60);
        var one = Run(Seq(Wait(0.05f), Event("a")), Clock.World60);

        Assert.Equal(1, StartOf(two.Trace, "a") - StartOf(one.Trace, "a"));
    }

    private static int StartOf(IEnumerable<string> trace, string label)
    {
        var entry = trace.Single(line => line.StartsWith($"start {label} @", StringComparison.Ordinal));
        return int.Parse(entry[(entry.IndexOf('@') + 1)..]);
    }

    /// <summary>
    /// Plays <paramref name="root"/> and returns the start and end of every action other than Wait and At, each with the
    /// number of the update it happened in, and the update the cutscene ended in (0 when it still plays at the end).
    /// </summary>
    private static (List<string> Trace, int EndUpdate) Run(CutsceneActionData root, Clock clock)
    {
        var world = new World();
        foreach (var name in new[] { "a", "b", "c" })
        {
            world.Entities.Add(new Entity { Name = name, RootComponent = new StaticSpriteComponent() });
        }

        var manualRate = clock switch { Clock.Manual15 => 15, Clock.Manual60 => 60, _ => 0 };
        var director = manualRate > 0 ? world.RuntimeSystems.CreateCutsceneDirector(manualRate) : world.CutsceneDirector;

        var trace = new List<string>();
        var update = 0;
        var endUpdate = 0;
        director.ActionStarted += (in CutsceneActionNotification n) => Note("start", n.Action);
        director.ActionEnded += (in CutsceneActionNotification n) => Note("end", n.Action);
        director.Ended += (_, args) =>
        {
            Assert.Equal(CutsceneRuntimeState.Completed, args.State);
            endUpdate = update;
        };
        director.Play(new CutsceneAsset { Name = "Equivalence", RootAction = root });

        var irregular = new Random(20261226);
        for (update = 1; update <= MaxUpdates && endUpdate == 0; update++)
        {
            if (update == SignalUpdate)
            {
                director.Signal("go");
            }

            if (manualRate > 0)
            {
                director.Step();
            }
            else
            {
                var seconds = clock switch
                {
                    Clock.World60 => 1f / 60f,
                    Clock.World30 => 1f / 30f,
                    _ => 0.004f + ((float)irregular.NextDouble() * 0.066f),
                };
                world.Update(FrameTime.FromElapsedTime(seconds, update));
            }
        }

        return (trace, endUpdate);

        void Note(string what, CutsceneActionData action)
        {
            if (action is WaitCutsceneActionData or AtCutsceneActionData)
            {
                return;
            }

            var label = action switch
            {
                EventCutsceneActionData raised => raised.Name,
                MoveByCutsceneActionData move => move.EntityName,
                _ => action.Type,
            };
            trace.Add($"{what} {label} @{update}");
        }
    }

    private static WaitCutsceneActionData Wait(float seconds) => new() { Seconds = seconds };

    private static EventCutsceneActionData Event(string name) => new() { Name = name };

    private static WaitSignalCutsceneActionData Signal(string name) => new() { Name = name };

    private static MoveByCutsceneActionData Move(string entity, float seconds)
        => new() { EntityName = entity, Offset = Vector3.UnitX, Seconds = seconds };

    private static AtCutsceneActionData At(float seconds, params CutsceneActionData[] actions)
    {
        var at = new AtCutsceneActionData { Seconds = seconds };
        at.Actions.AddRange(actions);
        return at;
    }

    private static SequenceCutsceneActionData Seq(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static ParallelCutsceneActionData Par(params CutsceneActionData[] actions)
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.AddRange(actions);
        return parallel;
    }

    private static RepeatCutsceneActionData Repeat(int count, params CutsceneActionData[] actions)
    {
        var repeat = new RepeatCutsceneActionData { Count = count };
        repeat.Actions.AddRange(actions);
        return repeat;
    }
}
