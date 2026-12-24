using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>The TintGroup action (ADR-0436 D7) in the editor of a cutscene.</summary>
public sealed class TintGroupEditingTests
{
    [Fact]
    public void TheEditor_ShowsEveryField_AndPlacesABarOnTheRowOfTheRenderGroups()
    {
        TintGroupCutsceneActionData action = new() { Group = "scenery", Color = new Vector3(1f, 0f, 0f), Amount = 0.5f, Seconds = 2f };
        Assert.Equal(["group", "color", "amount", "seconds", "interpolation"], CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key).ToArray());
        Assert.True(CutsceneActionPropertyEditor.FindProperty(action, "color")!.IsNullable);
        Assert.True(CutsceneActionPropertyEditor.FindProperty(action, "amount")!.IsNullable);

        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 1f });
        sequence.Actions.Add(action);
        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(sequence);
        CutsceneTimelineItem item = layout.Items.Single(candidate => ReferenceEquals(candidate.Action, action));
        Assert.Equal(1d, item.StartSeconds);
        Assert.Equal(2d, item.DurationSeconds);
        Assert.Equal(CutsceneTimelineRowKind.RenderGroups, layout.Rows[item.RowIndex].Kind);
        Assert.Equal(3d, layout.DurationSeconds);

        CutsceneReadOnlyActionNode node = CutsceneReadOnlyDocumentBuilder.Build(new CutsceneAsset { Name = "night", RootAction = action }).RootAction!;
        Assert.Equal(["group", "color", "amount", "seconds", "interpolation"], node.Properties.Select(property => property.Name).ToArray());
        Assert.Equal("0.5", node.Properties[2].Value);
    }
}
