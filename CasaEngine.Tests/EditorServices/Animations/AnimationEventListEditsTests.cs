#nullable enable

using CasaEngine.EditorServices.Animations;
using CasaEngine.Framework.Assets.Animations;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Animations;

public sealed class AnimationEventListEditsTests
{
    private const float Duration = 1f;

    private static IReadOnlyList<EditableAnimationEvent> List(params (float Time, string Name)[] events)
        => AnimationEventListEdits.FromAssets(events.Select(item => new AnimationEventAsset(item.Time, item.Name)).ToList());

    private static string Names(AnimationEventListEdit edit) => string.Join(",", edit.Events.Select(item => item.Event.EventName));

    private static float[] Times(AnimationEventListEdit edit) => edit.Events.Select(item => item.Event.TimeSeconds).ToArray();

    [Fact]
    public void Add_AtAnInstantAlreadyTaken_GoesAfterTheEventsThere()
    {
        var edit = AnimationEventListEdits.Add(List((0.5f, "a"), (0.5f, "b"), (0.8f, "c")), 0.5f, Duration);

        Assert.True(edit.Changed);
        Assert.Equal("a,b,NewEvent,c", Names(edit));
        Assert.Equal(edit.Events[2].Id, Assert.Single(edit.SelectedIds));
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(-3f, 0f)]
    [InlineData(7f, Duration)]
    public void Add_AtOrOutsideTheLimits_StaysBetweenTheStartAndTheEnd(float asked, float expected)
    {
        var edit = AnimationEventListEdits.Add(List(), asked, Duration);

        Assert.Equal(expected, Assert.Single(Times(edit)), 5);
    }

    [Fact]
    public void Add_InAClipShorterThanAnImage_GoesToItsEnd()
    {
        var edit = AnimationEventListEdits.Add(List(), 1f, 0.005f);

        Assert.Equal(0.005f, Assert.Single(Times(edit)), 5);
    }

    // An event at 0 s fires when the clip starts (ADR-0617): it can be placed there.
    [Fact]
    public void Move_BeforeTheStart_LandsAtTimeZero_TheGroupAsABlock()
    {
        var events = List((0.2f, "a"), (0.4f, "b"));

        var edit = AnimationEventListEdits.Move(events, [events[0].Id, events[1].Id], -5f, Duration);

        Assert.Equal([0f, 0.2f], Times(edit), (x, y) => Math.Abs(x - y) < 0.0001f);
    }

    [Fact]
    public void Move_OfAGroupAgainstTheEnd_StopsAsABlock()
    {
        var events = List((0.2f, "a"), (0.4f, "b"));

        var edit = AnimationEventListEdits.Move(events, [events[0].Id, events[1].Id], 5f, Duration);

        Assert.Equal([0.8f, 1f], Times(edit), (x, y) => Math.Abs(x - y) < 0.0001f);
    }

    [Fact]
    public void Move_PastANeighbour_SortsAndKeepsTheSelection()
    {
        var events = List((0.2f, "a"), (0.4f, "b"));

        var edit = AnimationEventListEdits.Move(events, [events[0].Id], 0.5f, Duration);

        Assert.Equal("b,a", Names(edit));
        Assert.Equal(events[0].Id, Assert.Single(edit.SelectedIds));
    }

    [Fact]
    public void Move_ByNothing_LeavesAnEventThatTheFilePutsOutsideTheLimits()
    {
        var events = List((0f, "start"), (1.5f, "late"));

        var edit = AnimationEventListEdits.Move(events, [events[0].Id, events[1].Id], 0f, Duration);

        Assert.False(edit.Changed);
        Assert.Equal([0f, 1.5f], Times(edit));
    }

    [Fact]
    public void Move_OfOneEvent_LeavesAnotherOneThatIsOutsideTheLimits()
    {
        var events = List((0f, "start"), (0.5f, "b"));

        var edit = AnimationEventListEdits.Move(events, [events[1].Id], 0.1f, Duration);

        Assert.Equal(0f, edit.Events[0].Event.TimeSeconds);
    }

    [Fact]
    public void Move_OntoAnEqualEvent_IsRefusedAndSelectsTheOneThere()
    {
        var events = List((0.2f, "step"), (0.4f, "step"));

        var edit = AnimationEventListEdits.Move(events, [events[1].Id], -0.2f, Duration);

        Assert.False(edit.Changed);
        Assert.Equal(AnimationEventListEdits.DuplicateMessage, edit.Message);
        Assert.Equal(events[0].Id, Assert.Single(edit.SelectedIds));
        Assert.Same(events, edit.Events);
    }

    [Fact]
    public void Insert_KeepsTheDistancesAndTheSoundWithItsSurfaces()
    {
        var sound = new AnimationEventSoundAsset(Guid.NewGuid(), 0.5f, "hand", true, "steps")
        {
            Surfaces = [new AnimationEventSurfaceSoundAsset("wood", Guid.NewGuid())],
        };
        var copies = new[]
        {
            new AnimationEventAsset(0.7f, "b"),
            new AnimationEventAsset(0.5f, "a") { Sound = sound },
        };

        var edit = AnimationEventListEdits.Insert(List(), copies, 0.1f, Duration);

        Assert.Equal("a,b", Names(edit));
        Assert.Equal([0.1f, 0.3f], Times(edit), (x, y) => Math.Abs(x - y) < 0.0001f);
        Assert.Equal(sound, edit.Events[0].Event.Sound);
        Assert.Equal(2, edit.SelectedIds.Count);
    }

    [Fact]
    public void Insert_OfAnEqualEvent_AddsNothingAndSelectsTheOneThere()
    {
        var events = List((0.3f, "step"));

        var edit = AnimationEventListEdits.Insert(events, [events[0].Event], 0.3f, Duration);

        Assert.False(edit.Changed);
        Assert.Equal(AnimationEventListEdits.DuplicateMessage, edit.Message);
        Assert.Equal(events[0].Id, Assert.Single(edit.SelectedIds));
    }

    [Fact]
    public void Delete_RemovesTheChosenEventsOnly()
    {
        var events = List((0.1f, "a"), (0.2f, "b"), (0.3f, "c"));

        var edit = AnimationEventListEdits.Delete(events, [events[0].Id, events[2].Id]);

        Assert.Equal("b", Names(edit));
        Assert.Empty(edit.SelectedIds);
    }

    [Fact]
    public void Replace_AcceptsTimeZeroAndSortsAgain()
    {
        var events = List((0.2f, "a"), (0.4f, "b"));

        var edit = AnimationEventListEdits.Replace(events, events[1].Id, events[1].Event with { TimeSeconds = 0f }, Duration);

        Assert.Equal("b,a", Names(edit));
        Assert.Equal(0f, edit.Events[0].Event.TimeSeconds);
    }

    [Fact]
    public void Replace_OfTheNameOfAnEventAfterTheEnd_KeepsItsTime()
    {
        var events = List((1.5f, "late"));

        var edit = AnimationEventListEdits.Replace(events, events[0].Id, events[0].Event with { EventName = "later" }, Duration);

        Assert.Equal(1.5f, Assert.Single(Times(edit)));
    }

    [Fact]
    public void Replace_WithTheSameValue_ChangesNothing()
    {
        var events = List((0.2f, "a"));

        var edit = AnimationEventListEdits.Replace(events, events[0].Id, events[0].Event, Duration);

        Assert.False(edit.Changed);
        Assert.Same(events, edit.Events);
    }
}
