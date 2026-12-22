using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>The editor services of the WaitSignal action (ADR-0344): the signal names, the timeline bar and the read-only view.</summary>
public sealed class WaitSignalEditorServicesTests
{
    private const double Tolerance = 1e-3;

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static string Property(CutsceneReadOnlyActionNode node, string name)
        => node.Properties.Single(property => property.Name == name).Value;

    [Fact]
    public void SignalNames_AreDistinctNonBlankAndInTreeOrder()
    {
        var parallel = new ParallelCutsceneActionData();
        parallel.Actions.Add(new WaitSignalCutsceneActionData { Name = "second" });
        parallel.Actions.Add(new WaitSignalCutsceneActionData { Name = "first" });
        var root = Sequence(
            new WaitSignalCutsceneActionData { Name = "first" },
            new WaitSignalCutsceneActionData { Name = " " },
            new WaitSignalCutsceneActionData(),
            parallel,
            new WaitSignalCutsceneActionData { Name = "First" });
        var names = new List<string> { "stale" };

        CutsceneSignalNames.Collect(root, names);

        Assert.Equal(["first", "second", "First"], names);
    }

    [Fact]
    public void SignalNames_OfNoRoot_ClearTheList()
    {
        var names = new List<string> { "stale" };

        CutsceneSignalNames.Collect(null, names);

        Assert.Empty(names);
        Assert.Throws<ArgumentNullException>(() => CutsceneSignalNames.Collect(null, null!));
    }

    [Fact]
    public void Timeline_ShowsAnEstimatedFlowBar_ThatAMeasureReplaces_AndTheSequenceWaitsForIt()
    {
        var wait = new WaitSignalCutsceneActionData { Name = "answered" };
        var after = new WaitCutsceneActionData { Seconds = 1 };
        var root = Sequence(wait, after);

        var estimated = CutsceneTimelineProjection.Build(root);
        var bar = estimated.Items.Single(item => ReferenceEquals(item.Action, wait));
        Assert.Equal("Flow", estimated.Rows[bar.RowIndex].Label);
        Assert.True(bar.IsEstimated);
        Assert.False(bar.IsMeasured);
        Assert.Equal(bar.DurationSeconds, estimated.Items.Single(item => ReferenceEquals(item.Action, after)).StartSeconds, Tolerance);

        var measured = CutsceneTimelineProjection.Build(root, new Dictionary<CutsceneActionData, double> { [wait] = 3.2 });
        bar = measured.Items.Single(item => ReferenceEquals(item.Action, wait));
        Assert.Equal(3.2, bar.DurationSeconds, Tolerance);
        Assert.False(bar.IsEstimated);
        Assert.True(bar.IsMeasured);
        Assert.Equal(3.2, measured.Items.Single(item => ReferenceEquals(item.Action, after)).StartSeconds, Tolerance);
    }

    [Fact]
    public void TheReadOnlyBuilder_ShowsTheNameAndTheTimeout()
    {
        var node = CutsceneReadOnlyDocumentBuilder.Build(new CutsceneAsset { Name = "Doc", RootAction = new WaitSignalCutsceneActionData { Name = "answered", TimeoutSeconds = 2.5f } }).RootAction;

        Assert.Equal(CutsceneActionTypes.WaitSignal, node.Type);
        Assert.Equal("answered", Property(node, "name"));
        Assert.Equal("2.5", Property(node, "timeout_seconds"));

        node = CutsceneReadOnlyDocumentBuilder.Build(new CutsceneAsset { Name = "Doc", RootAction = new WaitSignalCutsceneActionData { Name = "answered" } }).RootAction;
        Assert.Equal(string.Empty, Property(node, "timeout_seconds"));
    }
}
