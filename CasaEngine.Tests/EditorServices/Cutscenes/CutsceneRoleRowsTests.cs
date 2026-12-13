using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>The rows of the declared roles and the labels of clips and events on the cutscene timeline (ADR-0314).</summary>
public sealed class CutsceneRoleRowsTests
{
    private static PlayClipCutsceneActionData Clip(string entity, string clip)
        => new() { EntityName = entity, Clip = clip };

    private static SequenceCutsceneActionData Sequence(params CutsceneActionData[] actions)
    {
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.AddRange(actions);
        return sequence;
    }

    private static string[] RowLabels(CutsceneTimelineLayout layout) => layout.Rows.Select(row => row.Label).ToArray();

    [Fact]
    public void EveryDeclaredRole_HasARow_InDeclarationOrder_BeforeTheNamedEntities_EvenWithoutAnAction()
    {
        var root = Sequence(Clip("Prop", "Spin"), Clip("$target", "Hurt"));

        var layout = CutsceneTimelineProjection.Build(root, null, null, null, ["self", "target"]);

        Assert.Equal(["self", "target", "Prop"], RowLabels(layout));
        Assert.Equal(CutsceneTimelineRowKind.Role, layout.Rows[0].Kind);
        Assert.Equal("self", layout.Rows[0].RoleName);
        Assert.Equal("$self", layout.Rows[0].EntityName);
        Assert.Equal(CutsceneTimelineRowKind.Entity, layout.Rows[2].Kind);
        Assert.Null(layout.Rows[2].RoleName);
    }

    [Fact]
    public void AnActionOnADeclaredRole_GoesToTheRowOfTheRole()
    {
        var hurt = Clip("$target", "Hurt");
        var layout = CutsceneTimelineProjection.Build(Sequence(hurt), null, null, null, ["self", "target"]);

        var item = Assert.Single(layout.Items);
        Assert.Equal("target", layout.Rows[item.RowIndex].Label);
        Assert.Equal(CutsceneTimelineRowKind.Role, layout.Rows[item.RowIndex].Kind);
    }

    [Fact]
    public void AnActionOnAnUndeclaredRole_KeepsItsOwnRow_MarkedAsUndeclared()
    {
        var stray = Clip("$ghost", "Float");
        var layout = CutsceneTimelineProjection.Build(Sequence(stray), null, null, null, ["self"]);

        Assert.Equal(["self", "$ghost (undeclared)"], RowLabels(layout));
        Assert.Equal(CutsceneTimelineRowKind.Entity, layout.Rows[Assert.Single(layout.Items).RowIndex].Kind);
    }

    [Fact]
    public void WithoutDeclaredRoles_TheRowsAreThoseOfBefore()
    {
        var layout = CutsceneTimelineProjection.Build(Sequence(Clip("$self", "Swing"), Clip("Prop", "Spin")));

        Assert.Equal(["$self", "Prop"], RowLabels(layout));
        Assert.All(layout.Rows, row => Assert.Equal(CutsceneTimelineRowKind.Entity, row.Kind));
    }

    [Fact]
    public void AClip_IsLabelledByItsClip_AndAnEvent_ByItsName_TheSummaryStaysForTheTooltip()
    {
        var swing = Clip("$self", "Swing");
        var hit = new EventCutsceneActionData { Name = "hit" };

        var layout = CutsceneTimelineProjection.Build(Sequence(swing, hit), null, null, null, ["self"]);

        var clipItem = Assert.Single(layout.Items, item => ReferenceEquals(item.Action, swing));
        Assert.Equal("Swing", clipItem.Label);
        Assert.Equal(CutsceneActionSummary.Describe(swing), clipItem.Summary);
        var eventItem = Assert.Single(layout.Items, item => ReferenceEquals(item.Action, hit));
        Assert.Equal("hit", eventItem.Label);
        Assert.Equal(CutsceneActionSummary.Describe(hit), eventItem.Summary);
        Assert.Equal("Flow", layout.Rows[eventItem.RowIndex].Label);
    }

    [Fact]
    public void AClipOrAnEventWithoutAName_KeepsTheSummaryAsItsLabel()
    {
        var bare = Clip("$self", string.Empty);
        var unnamed = new EventCutsceneActionData { Name = string.Empty };

        var layout = CutsceneTimelineProjection.Build(Sequence(bare, unnamed), null, null, null, ["self"]);

        Assert.All(layout.Items, item => Assert.Equal(item.Summary, item.Label));
    }
}
