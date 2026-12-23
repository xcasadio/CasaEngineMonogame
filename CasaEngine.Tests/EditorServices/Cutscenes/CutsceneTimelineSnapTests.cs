using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>The snapping of a dragged edge of the cutscene timeline to its neighbours (ADR-0280, P6 to P8).</summary>
public sealed class CutsceneTimelineSnapTests
{
    private const double Fps = 60.0;

    // 8 px at 100 px per second.
    private const double Threshold = 0.08;

    private static double Pixels(double count) => count / 100.0;

    // ---- the computation ----

    [Fact]
    public void WithNoCandidate_TheResultIsTheTimeAlignedOnTheFrame()
    {
        double result = CutsceneTimelineSnap.Snap(2.12, 1, CutsceneSnapEdge.Start, [], Threshold, Fps, 0);

        Assert.Equal(127 / Fps, result, 9);
    }

    [Fact]
    public void AnEdgeThreePixelsFromACandidateSnapsToIt_AndTwelvePixelsDoesNot()
    {
        double[] candidates = [2.0];

        double near = CutsceneTimelineSnap.Snap(2.0 + Pixels(3), 1, CutsceneSnapEdge.End, candidates, Threshold, Fps, 0);
        double far = CutsceneTimelineSnap.Snap(2.0 + Pixels(12), 1, CutsceneSnapEdge.End, candidates, Threshold, Fps, 0);

        Assert.Equal(2.0, near, 9);
        Assert.Equal(127 / Fps, far, 9);
    }

    [Fact]
    public void TheCandidateAtExactlyTheThreshold_Snaps()
    {
        // 0.125 s and 2.875 s are exact in binary, so the distance is exactly the threshold.
        double result = CutsceneTimelineSnap.Snap(3.0 - 0.125, 1, CutsceneSnapEdge.End, [3.0], 0.125, Fps, 0);

        Assert.Equal(3.0, result, 9);
    }

    [Fact]
    public void ForAMove_TheEndOfTheItemSnapsWhenItIsNearerThanTheStart()
    {
        // The item lasts 1 s: its end (4.97) is 0.03 from the candidate 5, its start (3.97) is 1.03 away.
        double result = CutsceneTimelineSnap.Snap(3.97, 1, CutsceneSnapEdge.Start, [5.0], Threshold, Fps, 0);

        Assert.Equal(4.0, result, 9);
    }

    [Fact]
    public void ForAMove_TheStartSnapsWhenItIsNearerThanTheEnd()
    {
        double result = CutsceneTimelineSnap.Snap(5.02, 1, CutsceneSnapEdge.Start, [5.0], Threshold, Fps, 0);

        Assert.Equal(5.0, result, 9);
    }

    [Fact]
    public void ForAResize_TheDurationIsNotAddedToTheEdge()
    {
        // Only the end moves: the end 5.02 snaps to 5, the item is not shifted by its duration.
        double result = CutsceneTimelineSnap.Snap(5.02, 1, CutsceneSnapEdge.End, [5.0, 6.0], Threshold, Fps, 0);

        Assert.Equal(5.0, result, 9);
    }

    [Fact]
    public void ACandidateOffTheFrameGivesAResultAlignedOnTheNeighbouringFrame()
    {
        double result = CutsceneTimelineSnap.Snap(1.02, 1, CutsceneSnapEdge.End, [1.01], Threshold, Fps, 0);

        Assert.Equal(61 / Fps, result, 9);
    }

    [Fact]
    public void TheResultNeverGoesBelowTheLowestInstant()
    {
        Assert.Equal(0.5, CutsceneTimelineSnap.Snap(0.01, 1, CutsceneSnapEdge.Start, [], Threshold, Fps, 0.5), 9);
        Assert.Equal(0.5, CutsceneTimelineSnap.Snap(0.12, 1, CutsceneSnapEdge.Start, [0.1], Threshold, Fps, 0.5), 9);
        Assert.Equal(0.5, CutsceneTimelineSnap.Snap(-3, 1, CutsceneSnapEdge.End, [], Threshold, Fps, 0.5), 9);
    }

    [Fact]
    public void BetweenTwoCandidatesAtTheSameDistance_TheEarlierWins_WhateverTheOrder()
    {
        Assert.Equal(1.0, CutsceneTimelineSnap.Snap(1.5, 1, CutsceneSnapEdge.End, [2.0, 1.0], 1.0, Fps, 0), 9);
        Assert.Equal(1.0, CutsceneTimelineSnap.Snap(1.5, 1, CutsceneSnapEdge.End, [1.0, 2.0], 1.0, Fps, 0), 9);
    }

    [Fact]
    public void TheNearestOfSeveralCandidatesWins()
    {
        double result = CutsceneTimelineSnap.Snap(2.05, 1, CutsceneSnapEdge.End, [1.0, 2.0, 2.07, 3.0], Threshold, Fps, 0);

        Assert.Equal(Math.Round(2.07 * Fps) / Fps, result, 9);
    }

    [Fact]
    public void ANonFiniteTimeGivesTheLowestInstant_AndANonFiniteCandidateIsIgnored()
    {
        Assert.Equal(0.25, CutsceneTimelineSnap.Snap(double.NaN, 1, CutsceneSnapEdge.End, [1.0], Threshold, Fps, 0.25), 9);
        Assert.Equal(1.0, CutsceneTimelineSnap.Snap(1.01, 1, CutsceneSnapEdge.End, [double.NaN, 1.0], Threshold, Fps, 0), 9);
    }

    // ---- the candidates ----

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static ParallelCutsceneActionData Parallel(params CutsceneActionData[] actions)
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.AddRange(actions);
        return parallel;
    }

    private static AtCutsceneActionData At(float seconds, params CutsceneActionData[] actions)
    {
        var at = new AtCutsceneActionData { Seconds = seconds };
        at.Actions.AddRange(actions);
        return at;
    }

    private static RepeatCutsceneActionData Repeat(int count, params CutsceneActionData[] actions)
    {
        var repeat = new RepeatCutsceneActionData { Count = count };
        repeat.Actions.AddRange(actions);
        return repeat;
    }

    private static WaitCutsceneActionData Wait(float seconds) => new() { Seconds = seconds };

    private static List<double> Collect(
        CutsceneActionData root,
        CutsceneActionData action,
        CutsceneSnapEdge edge,
        double? playhead = null,
        IReadOnlyDictionary<CutsceneActionData, double>? timings = null)
    {
        var layout = CutsceneTimelineProjection.Build(root, timings);
        var candidates = new List<double> { -99 };
        CutsceneTimelineSnap.CollectCandidates(root, layout, action, edge, playhead, candidates);
        candidates.Sort();
        return candidates;
    }

    private static void AssertTimes(List<double> actual, params double[] expected)
    {
        Assert.Equal(expected.Length, actual.Count);
        for (int index = 0; index < expected.Length; index++)
        {
            Assert.Equal(expected[index], actual[index], 9);
        }
    }

    [Fact]
    public void TheListIsClearedFirst_AndTheDraggedItemItselfIsNotACandidate()
    {
        var dragged = Wait(1);
        var other = Wait(2);
        var root = Parallel(At(1, dragged), At(5, other));

        var forMove = Collect(root, dragged, CutsceneSnapEdge.Start);
        var forResize = Collect(root, dragged, CutsceneSnapEdge.End);

        AssertTimes(forMove, 5, 7);
        AssertTimes(forResize, 5, 7);
    }

    [Fact]
    public void ForAMove_TheOtherActionsOfTheAtThatMovesAreNotCandidates()
    {
        var a = Wait(1);
        var b = Wait(2);
        var c = Wait(1);
        var root = Parallel(At(1, a, b), At(5, c));

        // a lasts 1..2 and b 2..4, both move with the At; c is the only neighbour.
        AssertTimes(Collect(root, a, CutsceneSnapEdge.Start), 5, 6);
    }

    [Fact]
    public void ForAMove_TheRangeOfARepeatInsideTheMovedAtIsNotACandidate()
    {
        var inner = Wait(1);
        var repeat = Repeat(2, inner);
        var c = Wait(1);
        var root = Parallel(At(1, repeat), At(5, c));

        AssertTimes(Collect(root, repeat, CutsceneSnapEdge.Start), 5, 6);
    }

    [Fact]
    public void ForAMove_TheAncestorThatWouldBeWrapped_MovesWithItsWholeSubtree()
    {
        // The first child of a Sequence in a Parallel: the Sequence is wrapped in an At, so the whole Sequence moves.
        var first = Wait(1);
        var second = Wait(2);
        var c = Wait(1);
        var root = Parallel(Sequence(first, second), At(5, c));

        AssertTimes(Collect(root, first, CutsceneSnapEdge.Start), 5, 6);
    }

    [Fact]
    public void ForAResize_TheNextItemOfTheSequenceIsNotACandidate()
    {
        var resized = Wait(1);
        var next = Wait(2);
        var other = Wait(5);
        var root = Parallel(Sequence(resized, next), At(0.5f, other));

        // The next Wait starts at 1 and ends at 3: both move with the new end.
        AssertTimes(Collect(root, resized, CutsceneSnapEdge.End), 0.5, 5.5);
    }

    [Fact]
    public void ForAResize_TheItemsAfterTheGroupThatHoldsTheActionAreNotCandidatesEither()
    {
        var resized = Wait(1);
        var sibling = Wait(2);
        var after = Wait(3);
        var root = Sequence(Parallel(Sequence(resized), At(0.25f, sibling)), after);

        // The Parallel lasts as long as its longest child, so what follows it moves with the new end.
        AssertTimes(Collect(root, resized, CutsceneSnapEdge.End), 0.25, 2.25);
    }

    [Fact]
    public void ForAResize_TheRangeOfTheRepeatThatHoldsTheActionIsNotACandidate()
    {
        var resized = Wait(1);
        var other = Wait(1);
        var root = Parallel(Repeat(2, resized), At(5, other));

        AssertTimes(Collect(root, resized, CutsceneSnapEdge.End), 5, 6);
    }

    [Fact]
    public void ForAResize_TheOpenBarIsNotACandidate()
    {
        var resized = Wait(1);
        var other = Wait(1);
        var root = Parallel(Sequence(resized), new ExitOnInputCutsceneActionData(), At(5, other));

        AssertTimes(Collect(root, resized, CutsceneSnapEdge.End), 5, 6);
    }

    [Fact]
    public void ForAMove_TheOpenBarIsACandidate()
    {
        var moved = Wait(1);
        var root = Parallel(new ExitOnInputCutsceneActionData(), At(5, moved));

        // It starts at 0 and stays open until the end of the cutscene, 6.
        AssertTimes(Collect(root, moved, CutsceneSnapEdge.Start), 0, 6);
    }

    [Fact]
    public void TheEndOfAMeasuredBarWithNoMeasureIsNotACandidate_ButItsStartIs()
    {
        var moveSprite = new MoveSpriteCutsceneActionData { EntityName = "hero" };
        var moved = Wait(1);
        var root = Parallel(moveSprite, At(5, moved));

        AssertTimes(Collect(root, moved, CutsceneSnapEdge.Start), 0);
    }

    [Fact]
    public void TheEndOfAMeasuredBarThatHasAMeasure_IsACandidate()
    {
        var moveSprite = new MoveSpriteCutsceneActionData { EntityName = "hero" };
        var moved = Wait(1);
        var root = Parallel(moveSprite, At(5, moved));
        var timings = new Dictionary<CutsceneActionData, double> { [moveSprite] = 2.5 };

        AssertTimes(Collect(root, moved, CutsceneSnapEdge.Start, timings: timings), 0, 2.5);
    }

    [Fact]
    public void TheEndOfAWaitFrames_IsACandidate()
    {
#pragma warning disable CS0618 // The deprecated frame actions (ADR-0341) stay editable.
        var waitFrames = new WaitFramesCutsceneActionData { Frames = 30 };
#pragma warning restore CS0618
        var moved = Wait(1);
        var root = Parallel(waitFrames, At(5, moved));

        AssertTimes(Collect(root, moved, CutsceneSnapEdge.Start), 0, 0.5);
    }

    [Fact]
    public void AMarkerGivesItsStartOnce()
    {
        var marker = new ShowSpriteCutsceneActionData { EntityName = "hero" };
        var moved = Wait(1);
        var root = Parallel(At(2, marker), At(5, moved));

        AssertTimes(Collect(root, moved, CutsceneSnapEdge.Start), 2);
    }

    [Fact]
    public void ThePlayheadIsACandidateOnlyWhenItIsGiven()
    {
        var moved = Wait(1);
        var other = Wait(1);
        var root = Parallel(At(1, moved), At(5, other));

        AssertTimes(Collect(root, moved, CutsceneSnapEdge.Start), 5, 6);
        AssertTimes(Collect(root, moved, CutsceneSnapEdge.Start, playhead: 3.5), 3.5, 5, 6);
        AssertTimes(Collect(root, moved, CutsceneSnapEdge.End, playhead: double.NaN), 5, 6);
    }

    [Fact]
    public void ReusingTheListAcrossCalls_ReplacesItsContent()
    {
        var moved = Wait(1);
        var other = Wait(1);
        var root = Parallel(At(1, moved), At(5, other));
        var layout = CutsceneTimelineProjection.Build(root);
        var candidates = new List<double>();

        CutsceneTimelineSnap.CollectCandidates(root, layout, moved, CutsceneSnapEdge.Start, 3.5, candidates);
        CutsceneTimelineSnap.CollectCandidates(root, layout, moved, CutsceneSnapEdge.Start, null, candidates);

        candidates.Sort();
        AssertTimes(candidates, 5, 6);
    }
}
