using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>The AnimateTransform action (ADR-0437) in the editor of a cutscene, without its panel.</summary>
public sealed class AnimateTransformEditingTests
{
    private static AnimateTransformCutsceneActionData Jump()
    {
        var action = new AnimateTransformCutsceneActionData { EntityName = "Hero" };
        var position = new EffectTrack(EffectTrackKind.Vector3, EffectTrackInterpolation.Linear);
        position.AddVectorKey(0d, Vector3.Zero);
        position.AddVectorKey(0.8d, Vector3.Up);
        action.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Position, position));
        return action;
    }

    [Fact]
    public void TheAction_IsInTheCatalogue_AndItsPropertiesAreItsPlainFields()
    {
        Assert.Contains(CutsceneActionCatalog.Kinds, kind => kind.Type == CutsceneActionTypes.AnimateTransform && kind.Category == CutsceneActionCatalog.EntityCategory);
        var action = Assert.IsType<AnimateTransformCutsceneActionData>(CutsceneActionCatalog.Create(CutsceneActionTypes.AnimateTransform));

        Assert.Equal(["entity", "axes", "at_end"], CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key).ToArray());
    }

    [Fact]
    public void TheBar_LastsUntilTheLastKey_OnTheRowOfTheEntity_AndTheNextActionFollowsIt()
    {
        AnimateTransformCutsceneActionData action = Jump();
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 1f });
        sequence.Actions.Add(action);
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 1f });

        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(sequence);

        CutsceneTimelineItem item = layout.Items.Single(candidate => ReferenceEquals(candidate.Action, action));
        Assert.Equal(1d, item.StartSeconds);
        Assert.Equal(0.8d, item.DurationSeconds, 6);
        Assert.Equal(CutsceneTimelineRowKind.Entity, layout.Rows[item.RowIndex].Kind);
        Assert.Equal(2.8d, layout.DurationSeconds, 6);
        Assert.False(CutsceneActionDuration.HasDeclaredDuration(action));
    }

    [Fact]
    public void TheReadOnlyDocument_SumsUpEachTrack()
    {
        CutsceneReadOnlyActionNode node = CutsceneReadOnlyDocumentBuilder.Build(new CutsceneAsset { Name = "jump", RootAction = Jump() }).RootAction!;

        Assert.Equal(["entity", "axes", "at_end", "tracks.position"], node.Properties.Select(property => property.Name).ToArray());
        Assert.Equal("2 keys, last at 0.8 s", node.Properties[3].Value);
    }

    [Fact]
    public void AnEditOfTheTracks_ClearsTheirFormatErrorsOnly_AndUndoPutsBothBack()
    {
        AnimateTransformCutsceneActionData action = Jump();
        EffectTrack before = action.Tracks[0].Track;
        action.FormatErrors["tracks.position.keys[1].t"] = "tracks.position.keys[1].t is missing.";
        action.FormatErrors["axes"] = "axes must be \"entity\" or \"parent\".";
        var edited = new List<VisualEffectPropertyTrack>(action.Tracks);
        Assert.True(EffectTrackEditing.TrySetKeyValue(edited, VisualEffectProperty.Position, 1, new Vector4(0f, 3f, 0f, 0f), out _));
        var command = new SetCutsceneActionTracksCommand(action, edited, "Set a key");

        command.Execute();
        Assert.Equal(3f, action.FindTrack(VisualEffectProperty.Position)!.Keys[1].Value.Y);
        Assert.Equal(["axes"], action.FormatErrors.Keys);

        command.Undo();
        Assert.Same(before, action.Tracks[0].Track);
        Assert.Equal(2, action.FormatErrors.Count);

        command.Execute();
        Assert.Equal(3f, action.FindTrack(VisualEffectProperty.Position)!.Keys[1].Value.Y);
    }

    [Fact]
    public void ACopyOfTheAction_HasItsOwnTracks()
    {
        AnimateTransformCutsceneActionData action = Jump();

        var clone = (AnimateTransformCutsceneActionData)CutsceneActionCatalog.Clone(action);

        Assert.Equal(action.DurationSeconds, clone.DurationSeconds);
        Assert.NotSame(action.Tracks[0].Track, clone.Tracks[0].Track);
    }

    [Fact]
    public void TheParametersOfTheTracks_AreSlotsOfTheCutsceneBinding()
    {
        AnimateTransformCutsceneActionData action = Jump();
        action.Tracks[0].Track.ScaleByParameter = "height";

        Assert.Equal(["height"], CutsceneBindingSlots.GetParameters(new CutsceneAsset { Name = "jump", RootAction = action }));
    }
}
