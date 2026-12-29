using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Xunit;

namespace CasaEngine.Tests.EditorServices;

/// <summary>Which Wait actions delay an action and which hold an end (ADR-0542).</summary>
public sealed class CutsceneWaitPlacementTests
{
    [Fact]
    public void AWaitAtTheEndOfAList_IsAnEnd()
    {
        var wait = Wait();

        Assert.False(CutsceneWaitPlacement.IsBeforeAction(Seq(Event(), wait), wait));
        Assert.Equal(0, CutsceneWaitPlacement.CountBeforeAction(Seq(Event(), wait)));
    }

    [Theory]
    [InlineData("Sequence")]
    [InlineData("At")]
    [InlineData("Repeat")]
    public void AWaitBeforeAnActionOfItsList_IsBeforeAnAction(string container)
    {
        var wait = Wait();
        var root = Container(container, wait, Event());

        Assert.True(CutsceneWaitPlacement.IsBeforeAction(root, wait));
        Assert.Equal(1, CutsceneWaitPlacement.CountBeforeAction(root));
    }

    [Fact]
    public void ADirectChildOfAParallel_HoldsTheBlock()
    {
        var wait = Wait();
        var root = Container("Parallel", wait, Event());

        Assert.False(CutsceneWaitPlacement.IsBeforeAction(root, wait));
        Assert.Equal(0, CutsceneWaitPlacement.CountBeforeAction(root));
    }

    [Fact]
    public void ASequenceInAParallel_HasItsOwnList()
    {
        var wait = Wait();
        var root = Container("Parallel", Seq(wait, Event()), Event());

        Assert.True(CutsceneWaitPlacement.IsBeforeAction(root, wait));
    }

    [Fact]
    public void AWaitAtTheEndOfABlock_IsAnEnd_EvenWhenTheBlockIsFollowed()
    {
        var wait = Wait();
        var root = Seq(Seq(Event(), wait), Event());

        Assert.False(CutsceneWaitPlacement.IsBeforeAction(root, wait));
        Assert.Equal(0, CutsceneWaitPlacement.CountBeforeAction(root));
    }

    [Fact]
    public void WaitsInARow_CountOneEach_OnlyWhenAnActionFollows()
    {
        var first = Wait();
        var second = Wait();
        var followed = Seq(first, second, Event());
        var ending = Seq(Event(), Wait(), Wait());

        Assert.Equal(2, CutsceneWaitPlacement.CountBeforeAction(followed));
        Assert.True(CutsceneWaitPlacement.IsBeforeAction(followed, first));
        Assert.True(CutsceneWaitPlacement.IsBeforeAction(followed, second));
        Assert.Equal(0, CutsceneWaitPlacement.CountBeforeAction(ending));
    }

    [Fact]
    public void NestedBlocks_AreAllRead()
    {
        var root = Seq(
            Container("Repeat", Wait(), Event(), Wait()),
            Container("Parallel", Container("At", Wait(), Event()), Wait()),
            Wait(),
            Container("At", Event()),
            Wait());

        Assert.Equal(3, CutsceneWaitPlacement.CountBeforeAction(root));
    }

    [Fact]
    public void AnActionThatIsNotAWaitOrNotInTheTree_IsNotBeforeAnAction()
    {
        var other = Event();
        var root = Seq(other, Event());

        Assert.False(CutsceneWaitPlacement.IsBeforeAction(root, other));
        Assert.False(CutsceneWaitPlacement.IsBeforeAction(root, Wait()));
        Assert.False(CutsceneWaitPlacement.IsBeforeAction(Wait(), Wait()));
    }

    private static WaitCutsceneActionData Wait() => new() { Seconds = 1f };

    private static EventCutsceneActionData Event() => new() { Name = "e" };

    private static CutsceneActionData Seq(params CutsceneActionData[] actions) => Container("Sequence", actions);

    private static CutsceneActionData Container(string type, params CutsceneActionData[] actions)
    {
        var container = CutsceneActionCatalog.Create(type);
        var children = (IList<CutsceneActionData>)CutsceneActionCatalog.GetChildren(container);
        foreach (var action in actions)
        {
            children.Add(action);
        }

        return container;
    }
}
