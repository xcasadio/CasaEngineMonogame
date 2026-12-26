using CasaEngine.Core.Time;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>The timeline of a cutscene that draws (ADR-0544): it shows the draws of the first run for the seed of the preview.</summary>
public sealed class RandomCutsceneTimelineTests
{
    private const int Rate = 240;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void ThePickedItems_AreThoseAPlayOfTheSameSeedRuns_AtTheSameTimes(int seed)
    {
        var inner = Choice(Event("c"), Wait(0.2f, 0.3f));
        var choice = Choice(At(0.1f, 0.4f, Event("a")), Sequence(Wait(0.3f), Event("b")), inner);
        choice.Actions[0].Weight = 2f;
        var root = Sequence(Wait(0.2f, 0.5f), choice, Wait(0.1f), Event("end"));

        var layout = Build(root, seed);

        var starts = new Dictionary<CutsceneActionData, double>(ReferenceEqualityComparer.Instance);
        var world = new World();
        var director = world.CutsceneDirector;
        director.RandomSeed = seed;
        director.ActionStarted += (in CutsceneActionNotification notification) => starts.TryAdd(notification.Action, notification.ElapsedSeconds);
        director.Play(new CutsceneAsset { Name = "Random", RootAction = root });
        for (int update = 1; update <= Rate * 5 && director.IsPlaying; update++)
        {
            world.Update(FrameTime.FromElapsedTime(1f / Rate, update));
        }

        Assert.False(director.IsPlaying);
        foreach (var item in layout.Items)
        {
            Assert.Equal(starts.TryGetValue(item.Action, out double start), item.IsPicked);
            if (item.IsPicked)
            {
                Assert.InRange(start - item.StartSeconds, -0.001, 5.0 / Rate);
            }
        }

        Assert.InRange(starts[root.Actions[^1]] - layout.DurationSeconds, -0.001, 5.0 / Rate);
    }

    [Fact]
    public void AChoice_IsARangeOfTheLoopsRow_ThatNamesThePickedBranchAndItsShare()
    {
        var choice = Choice(Wait(1f), Wait(2f), Wait(3f));
        choice.Actions[1].Weight = 2f;
        var labels = new HashSet<string>();
        for (int seed = 0; seed < 40; seed++)
        {
            var layout = Build(Sequence(Wait(0.5f), choice), seed);

            var range = Assert.Single(layout.Items, item => ReferenceEquals(item.Action, choice));
            var picked = Assert.Single(layout.Items, item => item.IsPicked && choice.Actions.Contains(item.Action));
            Assert.Equal(CutsceneTimelineItemShape.Range, range.Shape);
            Assert.Equal(CutsceneTimelineRowKind.Loops, layout.Rows[range.RowIndex].Kind);
            Assert.True(range.IsPicked && range.IsPrimary);
            Assert.Equal((picked.StartSeconds, picked.DurationSeconds), (range.StartSeconds, range.DurationSeconds));
            Assert.Equal(picked.EndSeconds, layout.DurationSeconds, 6);
            Assert.All(choice.Actions, branch => Assert.Equal(0.5, ItemOf(layout, branch).StartSeconds, 6));
            labels.Add(range.Label);
        }

        Assert.Equal(["Random: 1 of 3 (25 %)", "Random: 2 of 3 (50 %)", "Random: 3 of 3 (25 %)"], labels.Order());
    }

    [Fact]
    public void ANestedChoiceInABranchThatIsNotPicked_IsNotPickedEither()
    {
        var nested = Choice(Wait(1f), Wait(2f));
        nested.Weight = 0f;
        var layout = Build(Choice(Wait(0.5f), nested), 0);

        Assert.All(nested.Actions.Append(nested), action => Assert.False(ItemOf(layout, action).IsPicked));
        Assert.Equal(0.5, layout.DurationSeconds, 6);
    }

    [Fact]
    public void ABranchThatIsNotPicked_ChangesNeitherTheLoopNorWhatFollows()
    {
        var loop = Repeat(0, Wait(9f));
        loop.Weight = 0f;
        var after = Wait(1f);
        var last = Repeat(0, Wait(2f));
        var layout = Build(Sequence(Choice(loop, Wait(0.5f)), after, last), 0);

        Assert.Equal(0.5, ItemOf(layout, after).StartSeconds, 6);
        Assert.Equal((1.5, 3.5), (layout.LoopStartSeconds!.Value, layout.LoopEndSeconds!.Value));
        Assert.False(layout.LoopVaries);
        Assert.Equal(3.5, layout.DurationSeconds, 6);
    }

    [Fact]
    public void ABranchThatIsNotPicked_DoesNotMoveASprite()
    {
        var far = new ShowSpriteCutsceneActionData { EntityName = "orb", Sprite = "orb", X = 1000f, Y = 0f, Weight = 0f };
        var move = new MoveSpriteCutsceneActionData { EntityName = "orb", X = 10f, Y = 0f, Speed = 10f };
        var layout = Build(Sequence(new ShowSpriteCutsceneActionData { EntityName = "orb", Sprite = "orb", X = 0f, Y = 0f }, Choice(far, Event("none")), move), 0);

        Assert.Equal(1.0, ItemOf(layout, move).DurationSeconds, 6);
    }

    [Fact]
    public void ABranchThatIsNotPicked_IsNoTimeToSnapTo()
    {
        var notPicked = Wait(7f);
        notPicked.Weight = 0f;
        var dragged = Wait(1f);
        var root = new ParallelCutsceneActionData();
        root.Actions.AddRange([Choice(notPicked, Wait(3f)), At(0.5f, 0f, dragged)]);
        var candidates = new List<double>();

        CutsceneTimelineSnap.CollectCandidates(root, Build(root, 0), dragged, CutsceneSnapEdge.Start, null, candidates);

        Assert.Contains(3.0, candidates);
        Assert.DoesNotContain(7.0, candidates);
    }

    [Fact]
    public void AnEndlessLoopThatDraws_KeepsThePlayheadAtTheEndOfTheDrawnLap()
    {
        var layout = Build(Sequence(Wait(1f), Repeat(0, Wait(1f, 1f))), 0);
        double end = layout.LoopEndSeconds!.Value;

        Assert.True(layout.LoopVaries);
        Assert.InRange(end, 2.0, 3.0);
        Assert.Equal((0.5, 1.5, end, end), (layout.MapPlayTime(0.5), layout.MapPlayTime(1.5), layout.MapPlayTime(end), layout.MapPlayTime(50)));
        Assert.False(layout.IsPastDrawnLap(end));
        Assert.True(layout.IsPastDrawnLap(end + 0.1));
    }

    [Fact]
    public void EndlessLoopsThatDrawSideBySide_KeepThePlayheadAtTheEndOfTheDrawing()
    {
        var root = new ParallelCutsceneActionData();
        root.Actions.AddRange([Repeat(0, Wait(0.1f, 0.2f)), Repeat(0, Wait(2f))]);
        var layout = Build(root, 0);

        Assert.Null(layout.LoopEndSeconds);
        Assert.Equal((1.0, 2.0), (layout.MapPlayTime(1.0), layout.MapPlayTime(9)));
        Assert.True(layout.IsPastDrawnLap(9));
    }

    [Fact]
    public void ALoopWithoutDraws_StillWraps_WhateverThePartsBeforeItDraw()
    {
        var layout = Build(Sequence(Wait(1f, 1f), Repeat(0, Wait(2f))), 3);

        Assert.False(layout.LoopVaries);
        Assert.False(layout.IsPastDrawnLap(50));
        Assert.Equal(layout.LoopStartSeconds!.Value + 0.5, layout.MapPlayTime(layout.LoopEndSeconds!.Value + 0.5), 6);
    }

    [Fact]
    public void ALoopThatNeverRuns_DoesNotStopTheWrap()
    {
        var layout = Build(Sequence(Repeat(0, Wait(1f)), Repeat(0, Wait(1f, 1f))), 0);

        Assert.False(layout.LoopVaries);
        Assert.Equal(0.5, layout.MapPlayTime(5.5), 6);
    }

    [Fact]
    public void AChoiceThatCanPickNothing_StillShowsItsBranches()
    {
        var branch = Wait(1f);
        branch.Weight = 0f;
        var layout = Build(Choice(branch), 0);

        Assert.Equal("Random: none of 1", ItemOf(layout, layout.Items[0].Action).Label);
        Assert.False(ItemOf(layout, branch).IsPicked);
        Assert.Equal(0, layout.DurationSeconds);
        Assert.Equal("Random: none of 0", Assert.Single(Build(Choice(), 0).Items).Label);
    }

    private static CutsceneTimelineLayout Build(CutsceneActionData root, int seed)
        => CutsceneTimelineProjection.Build(root, null, null, null, null, null, seed);

    private static CutsceneTimelineItem ItemOf(CutsceneTimelineLayout layout, CutsceneActionData action)
        => Assert.Single(layout.Items, item => item.IsPrimary && ReferenceEquals(item.Action, action));

    private static WaitCutsceneActionData Wait(float seconds, float extra = 0f) => new() { Seconds = seconds, RandomExtraSeconds = extra };

    private static EventCutsceneActionData Event(string name) => new() { Name = name };

    private static AtCutsceneActionData At(float seconds, float extra, params CutsceneActionData[] actions)
    {
        var at = new AtCutsceneActionData { Seconds = seconds, RandomExtraSeconds = extra };
        at.Actions.AddRange(actions);
        return at;
    }

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static RandomChoiceCutsceneActionData Choice(params CutsceneActionData[] actions)
    {
        var choice = new RandomChoiceCutsceneActionData();
        choice.Actions.AddRange(actions);
        return choice;
    }

    private static RepeatCutsceneActionData Repeat(int count, params CutsceneActionData[] actions)
    {
        var repeat = new RepeatCutsceneActionData { Count = count };
        repeat.Actions.AddRange(actions);
        return repeat;
    }
}
