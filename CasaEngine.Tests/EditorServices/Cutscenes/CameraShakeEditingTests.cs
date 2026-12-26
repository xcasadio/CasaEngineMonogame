using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Scene.CameraShakes;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>The CameraShake action (ADR-0417) in the editor of a cutscene.</summary>
public sealed class CameraShakeEditingTests
{
    private static readonly string[] Keys =
    [
        "entity", "seconds", "position_amplitude", "rotation_amplitude_degrees", "frequency", "waveform", "seed", "fade_in_seconds",
        "half_life_seconds", "fade_out_seconds", "wait",
    ];

    [Theory]
    [InlineData(true, 3d)]
    [InlineData(false, 1.5d)]
    public void TheTimeline_ShowsTheWholeShakeOnTheRowOfTheCamera_AndTheNextActionStartsWhenTheSequenceDoes(bool wait, double next)
    {
        CameraShakeCutsceneActionData action = Action();
        action.Wait = wait;
        var after = new EventCutsceneActionData { Name = "after" };
        var sequence = new SequenceCutsceneActionData();
        sequence.Actions.Add(new WaitCutsceneActionData { Seconds = 1.5f });
        sequence.Actions.Add(action);
        sequence.Actions.Add(after);

        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(sequence);

        CutsceneTimelineItem item = layout.Items.Single(candidate => ReferenceEquals(candidate.Action, action));
        Assert.Equal(1.5d, item.StartSeconds, 6);
        Assert.Equal(1.5d, item.DurationSeconds, 6);
        Assert.Equal(CutsceneTimelineRowKind.Entity, layout.Rows[item.RowIndex].Kind);
        Assert.Equal(next, layout.Items.Single(candidate => ReferenceEquals(candidate.Action, after)).StartSeconds, 6);
    }

    [Fact]
    public void EveryField_IsARow_AndAPropertyOfTheReadOnlyDocument()
    {
        CameraShakeCutsceneActionData action = Action();
        Assert.Equal(Keys, CutsceneActionPropertyEditor.GetProperties(action).Select(property => property.Key).ToArray());
        CutsceneReadOnlyActionNode node = CutsceneReadOnlyDocumentBuilder.Build(new CutsceneAsset { Name = "shock", RootAction = action }).RootAction!;
        Assert.Equal(Keys, node.Properties.Select(property => property.Name).ToArray());
        Assert.Equal("12", node.Properties[4].Value);
        Assert.Equal("CameraShake  Camera  12 Hz over 1.5 s", CutsceneActionSummary.Describe(action));
        action.Wait = false;
        Assert.Equal("CameraShake  Camera  12 Hz over 1.5 s, no wait", CutsceneActionSummary.Describe(action));
    }

    [Fact]
    public void ASeed_IsAnyInteger_AndNothingElse()
    {
        CameraShakeCutsceneActionData action = Action();
        CutsceneActionProperty seed = CutsceneActionPropertyEditor.FindProperty(action, "seed")!;
        Assert.True(seed.TryParse("-12", out object value, out _));
        seed.SetValue(action, value);
        Assert.Equal(-12, action.Seed);
        Assert.False(seed.TryParse("1.5", out _, out string error));
        Assert.Contains("seed must be an integer", error, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCamera_IsAnEntityOfTheCutscene()
        => Assert.Equal(CutsceneActionPropertySemantic.Entity, CutsceneActionPropertyEditor.FindProperty(Action(), "entity")!.Semantic);

    private static CameraShakeCutsceneActionData Action() => new()
    {
        EntityName = "Camera",
        Seconds = 1.5f,
        RotationAmplitudeDegrees = new Vector3(0f, 0f, 2f),
        Frequency = 12f,
        Waveform = CameraShakeWaveform.Noise,
    };
}
