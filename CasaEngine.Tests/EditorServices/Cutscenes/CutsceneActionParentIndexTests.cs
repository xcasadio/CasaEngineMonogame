using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

public sealed class CutsceneActionParentIndexTests
{
    [Fact]
    public void EveryAction_HasTheParentAndIndexThatTheTreeSearchFinds()
    {
        var waitA = new WaitCutsceneActionData { Seconds = 1 };
        var waitB = new WaitCutsceneActionData { Seconds = 2 };
        var waitC = new WaitCutsceneActionData { Seconds = 3 };
        var at = new AtCutsceneActionData { Seconds = 0.5f };
        at.Actions.Add(waitB);
        var repeat = new RepeatCutsceneActionData { Count = 2 };
        repeat.Actions.Add(waitC);
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(at);
        parallel.Actions.Add(repeat);
        var root = new SequenceCutsceneActionData();
        root.Actions.Add(waitA);
        root.Actions.Add(parallel);

        var index = new CutsceneActionParentIndex(root);

        CutsceneActionData[] actions = { waitA, parallel, at, waitB, repeat, waitC };
        foreach (var action in actions)
        {
            Assert.True(CutsceneActionTree.TryFindParent(root, action, out var expectedParent, out int expectedIndex));
            Assert.True(index.TryGetParent(action, out var parent, out int position));
            Assert.Same(expectedParent, parent);
            Assert.Equal(expectedIndex, position);
        }
    }

    [Fact]
    public void TheRootAndAnActionOutsideTheTree_HaveNoParent()
    {
        var root = new SequenceCutsceneActionData();
        root.Actions.Add(new WaitCutsceneActionData { Seconds = 1 });
        var index = new CutsceneActionParentIndex(root);

        Assert.False(index.TryGetParent(root, out var parent, out int position));
        Assert.Same(root, parent);
        Assert.Equal(-1, position);
        Assert.False(index.TryGetParent(new WaitCutsceneActionData(), out _, out position));
        Assert.Equal(-1, position);
    }
}
