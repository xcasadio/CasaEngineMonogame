using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>
/// Moving and removing several actions together (ADR-0314, P8): one entry, a trial on the live tree, a refusal that names the action
/// and leaves the tree as it was.
/// </summary>
public sealed class CutsceneGroupEditTests
{
    private static WaitCutsceneActionData Wait(float seconds = 1f) => new() { Seconds = seconds };

    private static AtCutsceneActionData At(float seconds, params CutsceneActionData[] actions)
    {
        var at = new AtCutsceneActionData { Seconds = seconds };
        at.Actions.AddRange(actions);
        return at;
    }

    private static ParallelCutsceneActionData Parallel(params CutsceneActionData[] actions)
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.AddRange(actions);
        return parallel;
    }

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static CutsceneEditSession Session(CutsceneActionData root) => new(new CutsceneAsset { RootAction = root });

    private static Func<CutsceneTimelineLayout> Projector(CutsceneEditSession session, IReadOnlyDictionary<CutsceneActionData, double>? timings = null)
        => () => CutsceneTimelineProjection.Build(session.Asset.RootAction, timings);

    private static double StartOf(CutsceneEditSession session, CutsceneActionData action, IReadOnlyDictionary<CutsceneActionData, double>? timings = null)
        => CutsceneTimelineProjection.Build(session.Asset.RootAction, timings).Items.Single(item => ReferenceEquals(item.Action, action) && item.IsPrimary).StartSeconds;

    [Fact]
    public void TwoIndependentActions_MoveByTheSameOffset_InOneEntry_AndUndoGivesTheTreeBack()
    {
        var a = Wait();
        var b = Wait();
        var atA = At(0.5f, a);
        var atB = At(1.0f, b);
        var session = Session(Parallel(atA, atB));

        var command = CutsceneGroupEdit.TryCreateMove(session, [a, b], 0.5, Projector(session), out string error);

        Assert.NotNull(command);
        Assert.Equal(string.Empty, error);
        Assert.Equal(0.5f, atA.Seconds);
        command!.Execute();
        Assert.Equal(1.0, StartOf(session, a), 3);
        Assert.Equal(1.5, StartOf(session, b), 3);
        command.Undo();
        Assert.Equal(0.5f, atA.Seconds);
        Assert.Equal(1.0f, atB.Seconds);
    }

    [Fact]
    public void TwoChildrenOfOneParallel_AreBothWrappedInAnAt_AndUndoUnwrapsThem()
    {
        var a = Wait();
        var b = Wait(2f);
        var parallel = Parallel(a, b);
        var session = Session(parallel);

        var command = CutsceneGroupEdit.TryCreateMove(session, [b, a], 0.25, Projector(session), out string error);

        Assert.NotNull(command);
        Assert.Equal(string.Empty, error);
        command!.Execute();
        Assert.Equal(0.25, StartOf(session, a), 3);
        Assert.Equal(0.25, StartOf(session, b), 3);
        Assert.All(parallel.Actions, child => Assert.IsType<AtCutsceneActionData>(child));
        command.Undo();
        Assert.Same(a, parallel.Actions[0]);
        Assert.Same(b, parallel.Actions[1]);
    }

    [Fact]
    public void AnActionThatNoDragPlaces_IsRefusedByName_AndTheTreeIsUnchanged()
    {
        var a = Wait();
        var b = new FadeScreenCutsceneActionData { DurationSeconds = 1f };
        var atA = At(0f, Sequence(a, b));
        var session = Session(Parallel(atA));

        Assert.Null(CutsceneGroupEdit.TryCreateMove(session, [a, b], 0.5, Projector(session), out string error));

        Assert.StartsWith($"'{CutsceneActionSummary.Describe(b)}' cannot be placed in time", error, StringComparison.Ordinal);
        Assert.Equal(0f, atA.Seconds);
    }

    [Fact]
    public void AnActionWhoseStartDependsOnAnotherThroughAnAncestor_IsRefusedByName_AndTheTreeIsUnchanged()
    {
        // Sequence [ Parallel { At 0 { A } }, Parallel { At 0 { B } } ]: A ends the first Parallel, so moving A later moves B too.
        var a = Wait();
        var b = new FadeScreenCutsceneActionData { DurationSeconds = 1f };
        var atA = At(0f, a);
        var atB = At(0f, b);
        var session = Session(Sequence(Parallel(atA), Parallel(atB)));

        Assert.Null(CutsceneGroupEdit.TryCreateMove(session, [a, b], 0.5, Projector(session), out string error));

        Assert.Equal($"'{CutsceneActionSummary.Describe(b)}' would start at 2 s, not 1.5 s: another selected action changes its start.", error);
        Assert.Equal(0f, atA.Seconds);
        Assert.Equal(0f, atB.Seconds);
        Assert.Equal(1.0, StartOf(session, b), 3);
    }

    [Fact]
    public void AContainerAndItsChild_AreRefusedForAMove_AndTheRemovalOfTheContainerTakesTheChild()
    {
        var child = Wait();
        var group = Sequence(child, Wait());
        var other = Wait();
        var root = Parallel(At(0f, group), At(0f, other));
        var session = Session(root);

        Assert.Null(CutsceneGroupEdit.TryCreateMove(session, [group, child], 0.5, Projector(session), out string moveError));
        Assert.Equal($"'{CutsceneActionSummary.Describe(group)}' contains '{CutsceneActionSummary.Describe(child)}': select one or the other to move them.", moveError);

        var remove = CutsceneGroupEdit.TryCreateRemove(session, [child, group, other], out string removeError);
        Assert.NotNull(remove);
        Assert.Equal(string.Empty, removeError);
        remove!.Execute();
        Assert.False(CutsceneActionTree.Contains(root, group));
        Assert.False(CutsceneActionTree.Contains(root, other));
        remove.Undo();
        Assert.True(CutsceneActionTree.Contains(root, group));
        Assert.True(CutsceneActionTree.Contains(group, child));
        Assert.True(CutsceneActionTree.Contains(root, other));
    }

    [Fact]
    public void AMeasuredActionBeforeTwoIndependentActions_DoesNotStopTheMove()
    {
        var measured = new MoveToCutsceneActionData { EntityName = "Actor" };
        var a = Wait();
        var b = Wait();
        var session = Session(Sequence(measured, Parallel(At(0f, a), At(0.5f, b))));
        var timings = new Dictionary<CutsceneActionData, double>(ReferenceEqualityComparer.Instance) { [measured] = 2.0 };

        var command = CutsceneGroupEdit.TryCreateMove(session, [a, b], 0.5, Projector(session, timings), out string error);

        Assert.NotNull(command);
        Assert.Equal(string.Empty, error);
        command!.Execute();
        Assert.Equal(2.5, StartOf(session, a, timings), 3);
        Assert.Equal(3.0, StartOf(session, b, timings), 3);
    }
}
