using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>The declared duration of a cutscene action and the command that resizes it (ADR-0280, P1 to P3).</summary>
public sealed class CutsceneActionDurationTests
{
    private readonly EditorHistoryStack history = new();

    private static CutsceneEditSession Session(params CutsceneActionData[] actions)
    {
        var root = new SequenceCutsceneActionData();
        root.Actions.AddRange(actions);
        return new CutsceneEditSession(new CutsceneAsset { RootAction = root });
    }

    public static TheoryData<string, string, CutsceneDurationUnit> DeclaredDurations => new()
    {
        { CutsceneActionTypes.Wait, "seconds", CutsceneDurationUnit.Seconds },
        { CutsceneActionTypes.WaitFrames, "frames", CutsceneDurationUnit.Frames },
        { CutsceneActionTypes.FadeScreen, "duration_seconds", CutsceneDurationUnit.Seconds },
        { CutsceneActionTypes.FadeScreenFrames, "frames", CutsceneDurationUnit.Frames },
        { CutsceneActionTypes.FadeMusic, "duration_seconds", CutsceneDurationUnit.Seconds },
        { CutsceneActionTypes.FadeSound, "duration_seconds", CutsceneDurationUnit.Seconds },
        { CutsceneActionTypes.StopSound, "fade_out_seconds", CutsceneDurationUnit.Seconds },
        { CutsceneActionTypes.TintSprite, "duration", CutsceneDurationUnit.Seconds },
        { CutsceneActionTypes.PlayMusic, "fade_in_seconds", CutsceneDurationUnit.Seconds },
        { CutsceneActionTypes.StopMusic, "fade_out_seconds", CutsceneDurationUnit.Seconds },
        { CutsceneActionTypes.FaceEntity, "seconds", CutsceneDurationUnit.Seconds },
        { CutsceneActionTypes.MoveRelative, "seconds", CutsceneDurationUnit.Seconds },
        { CutsceneActionTypes.MoveBy, "seconds", CutsceneDurationUnit.Seconds },
        { CutsceneActionTypes.RestoreTransform, "seconds", CutsceneDurationUnit.Seconds },
        { CutsceneActionTypes.FadeEntity, "seconds", CutsceneDurationUnit.Seconds },
    };

    [Theory]
    [MemberData(nameof(DeclaredDurations))]
    public void EachOfTheFifteenTypesWithADeclaredDuration_GivesItsPropertyAndItsUnit(string type, string key, CutsceneDurationUnit unit)
    {
        var action = CutsceneActionCatalog.Create(type);

        Assert.True(CutsceneActionDuration.TryGetProperty(action, out var property, out var actualUnit));
        Assert.Equal(key, property.Key);
        Assert.Equal(unit, actualUnit);
        Assert.Same(CutsceneActionPropertyEditor.FindProperty(action, key), property);
        Assert.True(CutsceneActionDuration.HasDeclaredDuration(action));
    }

    [Theory]
    [InlineData(CutsceneActionTypes.MoveSprite)]
    [InlineData(CutsceneActionTypes.MoveTo)]
    [InlineData(CutsceneActionTypes.NavigateTo)]
    [InlineData(CutsceneActionTypes.PlayVideo)]
    [InlineData(CutsceneActionTypes.PlayVideoSprite)]
    [InlineData(CutsceneActionTypes.ExitOnInput)]
    [InlineData(CutsceneActionTypes.Repeat)]
    [InlineData(CutsceneActionTypes.At)]
    [InlineData(CutsceneActionTypes.Sequence)]
    [InlineData(CutsceneActionTypes.Parallel)]
    [InlineData(CutsceneActionTypes.PlaySound)]
    [InlineData(CutsceneActionTypes.ShowSprite)]
    [InlineData(CutsceneActionTypes.Event)]
    [InlineData(CutsceneActionTypes.PlayClip)]
    public void ATypeWithoutADeclaredDuration_HasNoDurationProperty_AndIsRefused(string type)
    {
        var action = CutsceneActionCatalog.Create(type);
        var session = Session(action);

        Assert.False(CutsceneActionDuration.TryGetProperty(action, out _, out _));
        Assert.False(CutsceneActionDuration.HasDeclaredDuration(action));

        var command = CutsceneActionDuration.TryCreateResize(session, action, 1, out string error);
        Assert.Null(command);
        Assert.NotEqual(string.Empty, error);
    }

    [Fact]
    public void AnUnknownAction_HasNoDeclaredDuration()
    {
        var action = new UnknownCutsceneActionData(CutsceneActionTypes.Wait);

        Assert.False(CutsceneActionDuration.TryGetProperty(action, out _, out _));
    }

    [Fact]
    public void ResizingAWaitToHalfASecond_WritesHalfASecond_InOneHistoryEntry_AndUndoPutsTheOldValueBack()
    {
        var wait = new WaitCutsceneActionData { Seconds = 2 };
        var session = Session(wait);

        var command = CutsceneActionDuration.TryCreateResize(session, wait, 0.5, out string error);

        Assert.Equal(string.Empty, error);
        Assert.NotNull(command);
        Assert.Equal("Resize Wait to 0.5 s", command.Description);
        history.Execute(command);
        Assert.Equal(0.5f, wait.Seconds);

        history.Undo();
        Assert.Equal(2f, wait.Seconds);
        Assert.False(history.CanUndo);

        history.Redo();
        Assert.Equal(0.5f, wait.Seconds);
    }

    [Fact]
    public void ResizingAWaitFramesTo0Point26Seconds_Writes16Frames()
    {
#pragma warning disable CS0618 // The deprecated frame actions (ADR-0341) stay editable.
        var waitFrames = new WaitFramesCutsceneActionData { Frames = 30 };
#pragma warning restore CS0618
        var session = Session(waitFrames);

        var command = CutsceneActionDuration.TryCreateResize(session, waitFrames, 0.26, out string error);

        Assert.Equal(string.Empty, error);
        Assert.NotNull(command);
        history.Execute(command);
        Assert.Equal(16, waitFrames.Frames);

        history.Undo();
        Assert.Equal(30, waitFrames.Frames);
    }

    [Fact]
    public void ResizingAFadeScreenFramesWithNoFramesYet_WritesTheFrames()
    {
#pragma warning disable CS0618 // The deprecated frame actions (ADR-0341) stay editable.
        var fade = new FadeScreenFramesCutsceneActionData();
#pragma warning restore CS0618
        var session = Session(fade);

        var command = CutsceneActionDuration.TryCreateResize(session, fade, 1, out string error);

        Assert.Equal(string.Empty, error);
        history.Execute(command!);
        Assert.Equal(60, fade.Frames);

        history.Undo();
        Assert.Null(fade.Frames);
    }

    [Fact]
    public void ResizingATintSpriteWithNoDuration_WritesTheDuration_AndUndoRestoresNull()
    {
        var tint = new TintSpriteCutsceneActionData();
        var session = Session(tint);

        var command = CutsceneActionDuration.TryCreateResize(session, tint, 0.25, out string error);

        Assert.Equal(string.Empty, error);
        history.Execute(command!);
        Assert.Equal(0.25f, tint.Duration);

        history.Undo();
        Assert.Null(tint.Duration);
    }

    [Theory]
    [InlineData(0.001)]
    [InlineData(0.0)]
    [InlineData(-3.0)]
    public void ARequestBelowOneFrame_WritesOneFrame(double requested)
    {
        var wait = new WaitCutsceneActionData { Seconds = 2 };
#pragma warning disable CS0618 // The deprecated frame actions (ADR-0341) stay editable.
        var waitFrames = new WaitFramesCutsceneActionData { Frames = 30 };
#pragma warning restore CS0618
        var session = Session(wait, waitFrames);

        history.Execute(CutsceneActionDuration.TryCreateResize(session, wait, requested, out _)!);
        history.Execute(CutsceneActionDuration.TryCreateResize(session, waitFrames, requested, out _)!);

        Assert.Equal((float)(1.0 / 60.0), wait.Seconds);
        Assert.Equal(1, waitFrames.Frames);
    }

    [Fact]
    public void ADurationThatIsUnchangedAfterAlignment_IsRefusedWithoutACommand()
    {
        var wait = new WaitCutsceneActionData { Seconds = 0.5f };
#pragma warning disable CS0618 // The deprecated frame actions (ADR-0341) stay editable.
        var waitFrames = new WaitFramesCutsceneActionData { Frames = 16 };
#pragma warning restore CS0618
        var session = Session(wait, waitFrames);

        Assert.Null(CutsceneActionDuration.TryCreateResize(session, wait, 0.5 + 0.001, out string waitError));
        Assert.NotEqual(string.Empty, waitError);
        Assert.Null(CutsceneActionDuration.TryCreateResize(session, waitFrames, 0.26, out string framesError));
        Assert.NotEqual(string.Empty, framesError);
        Assert.False(history.CanUndo);
        Assert.Equal(0.5f, wait.Seconds);
        Assert.Equal(16, waitFrames.Frames);
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ADurationThatIsNotANumber_IsRefused(double requested)
    {
        var wait = new WaitCutsceneActionData { Seconds = 2 };
        var session = Session(wait);

        Assert.Null(CutsceneActionDuration.TryCreateResize(session, wait, requested, out string error));
        Assert.NotEqual(string.Empty, error);
        Assert.Equal(2f, wait.Seconds);
    }

    [Fact]
    public void AnActionThatIsNotInTheCutscene_IsRefused()
    {
        var inside = new WaitCutsceneActionData { Seconds = 2 };
        var outside = new WaitCutsceneActionData { Seconds = 2 };
        var session = Session(inside);

        Assert.Null(CutsceneActionDuration.TryCreateResize(session, outside, 1, out string error));
        Assert.NotEqual(string.Empty, error);
    }

    [Fact]
    public void AnAlignedHugeRequest_DoesNotOverflowTheFrames()
    {
        Assert.Equal(int.MaxValue, CutsceneActionDuration.AlignToFrames(1e300));
        Assert.Equal(1, CutsceneActionDuration.AlignToFrames(0));
        Assert.Equal(16, CutsceneActionDuration.AlignToFrames(0.26));
    }

    [Fact]
    public void ResizingAFadeScreenFramesWithAWipeEdge_WritesOnlyTheFrames_AndKeepsTheEdgeAndTheOtherFields()
    {
#pragma warning disable CS0618 // The deprecated frame actions (ADR-0341) stay editable.
        var fade = new FadeScreenFramesCutsceneActionData
#pragma warning restore CS0618
        {
            From = Color.Black,
            To = Color.Transparent,
            Frames = 45,
            Layer = ScreenEffectLayer.AboveUI,
            BlendMode = SpriteBlendMode.AlphaBlend,
            WipeEdge = ScreenWipeEdge.Right,
            WipeFrom = 0.25f,
            WipeTo = 0.75f,
        };
        var session = Session(fade);

        var command = CutsceneActionDuration.TryCreateResize(session, fade, 0.5, out string error);
        Assert.NotNull(command);
        Assert.Equal(string.Empty, error);
        history.Execute(command);

        Assert.Equal(30, fade.Frames);
        Assert.Equal(ScreenWipeEdge.Right, fade.WipeEdge);
        Assert.Equal(0.25f, fade.WipeFrom);
        Assert.Equal(0.75f, fade.WipeTo);
        Assert.Equal(Color.Black, fade.From);
        Assert.Equal(Color.Transparent, fade.To);
        Assert.Equal(ScreenEffectLayer.AboveUI, fade.Layer);
        Assert.Equal(SpriteBlendMode.AlphaBlend, fade.BlendMode);

        var longer = CutsceneActionDuration.TryCreateResize(session, fade, 2, out _);
        history.Execute(longer);

        Assert.Equal(120, fade.Frames);
        Assert.Equal(ScreenWipeEdge.Right, fade.WipeEdge);
        Assert.Equal(0.25f, fade.WipeFrom);
        Assert.Equal(0.75f, fade.WipeTo);

        history.Undo();
        history.Undo();

        Assert.Equal(45, fade.Frames);
        Assert.Equal(ScreenWipeEdge.Right, fade.WipeEdge);
    }

    [Fact]
    public void ResizingAPlayMusicWithAGameLifetime_WritesOnlyTheFadeIn_AndKeepsTheLifetimeAndTheOtherFields()
    {
        var soundId = Guid.NewGuid();
        var music = new PlayMusicCutsceneActionData
        {
            SoundAssetId = soundId,
            FadeInSeconds = 1,
            Crossfade = false,
            Lifetime = CutsceneAudioLifetime.Game,
        };
        var session = Session(music);

        var command = CutsceneActionDuration.TryCreateResize(session, music, 2.5, out string error);
        Assert.NotNull(command);
        Assert.Equal(string.Empty, error);
        history.Execute(command);

        Assert.Equal(2.5f, music.FadeInSeconds);
        Assert.Equal(CutsceneAudioLifetime.Game, music.Lifetime);
        Assert.Equal(soundId, music.SoundAssetId);
        Assert.False(music.Crossfade);

        history.Undo();

        Assert.Equal(1f, music.FadeInSeconds);
        Assert.Equal(CutsceneAudioLifetime.Game, music.Lifetime);
    }

    [Fact]
    public void APlaySoundWithAGameLifetime_HasNoDeclaredDuration_SoTheResizeCannotTouchItsLifetime()
    {
        var sound = new PlaySoundCutsceneActionData { Lifetime = CutsceneAudioLifetime.Game };
        var session = Session(sound);

        Assert.Null(CutsceneActionDuration.TryCreateResize(session, sound, 2, out string error));
        Assert.NotEqual(string.Empty, error);
        Assert.Equal(CutsceneAudioLifetime.Game, sound.Lifetime);
    }

    [Fact]
    public void AnEvent_HasNoDuration_ItIsAMarkerOnTheFlowRow_AndTheSequenceDoesNotAdvance()
    {
        var events = new EventCutsceneActionData { Name = "impact" };
        var root = new SequenceCutsceneActionData();
        root.Actions.Add(new WaitCutsceneActionData { Seconds = 1 });
        root.Actions.Add(events);
        root.Actions.Add(new WaitCutsceneActionData { Seconds = 2 });

        var layout = CutsceneTimelineProjection.Build(root);

        var item = Assert.Single(layout.Items, candidate => ReferenceEquals(candidate.Action, events));
        Assert.Equal(CutsceneTimelineItemShape.Marker, item.Shape);
        Assert.Equal(0, item.DurationSeconds);
        Assert.Equal(1, item.StartSeconds, 6);
        Assert.Equal(CutsceneTimelineRowKind.Flow, layout.Rows[item.RowIndex].Kind);
        Assert.Equal(3, layout.DurationSeconds, 6);
        Assert.True(CutsceneTimelineProjection.HasElement(CutsceneActionTypes.Event));
        Assert.False(CutsceneTimelineProjection.UsesMeasuredDuration(events));
    }

    [Theory]
    [InlineData(CutsceneActionTypes.FaceEntity)]
    [InlineData(CutsceneActionTypes.MoveRelative)]
    [InlineData(CutsceneActionTypes.MoveBy)]
    [InlineData(CutsceneActionTypes.RestoreTransform)]
    [InlineData(CutsceneActionTypes.FadeEntity)]
    public void ResizingAnEntityGesture_WritesItsSecondsAlignedOnFrames_InOneHistoryEntry_AndUndoPutsTheOldValueBack(string type)
    {
        var action = CutsceneActionCatalog.Create(type);
        var seconds = CutsceneActionPropertyEditor.FindProperty(action, "seconds")!;
        seconds.SetValue(action, 2f);
        var session = Session(action);

        var command = CutsceneActionDuration.TryCreateResize(session, action, 0.5, out string error);

        Assert.Equal(string.Empty, error);
        Assert.NotNull(command);
        Assert.Equal($"Resize {type} to 0.5 s", command.Description);
        history.Execute(command);
        Assert.Equal(0.5f, seconds.GetValue(action));

        history.Undo();
        Assert.Equal(2f, seconds.GetValue(action));
        Assert.False(history.CanUndo);
        history.Redo();
        Assert.Equal(0.5f, seconds.GetValue(action));
        Assert.Equal("The action already has this duration.", CutsceneActionDuration.GetResizeRefusal(session, action, 0.5));
    }

    [Fact]
    public void AMoveRelativeResizedFromTheTimeline_ChangesItsBar_AndTheSequenceFollows()
    {
        var move = new MoveRelativeCutsceneActionData { EntityName = "$actor", TowardName = "$target", Seconds = 1f };
        var after = new WaitCutsceneActionData { Seconds = 1f };
        var session = Session(move, after);

        history.Execute(CutsceneActionDuration.TryCreateResize(session, move, 2.5, out _)!);

        var layout = CutsceneTimelineProjection.Build(session.Asset.RootAction);
        var bar = Assert.Single(layout.Items, item => ReferenceEquals(item.Action, move));
        Assert.Equal(CutsceneTimelineItemShape.Bar, bar.Shape);
        Assert.Equal(2.5, bar.DurationSeconds, 6);
        Assert.Equal(2.5, Assert.Single(layout.Items, item => ReferenceEquals(item.Action, after)).StartSeconds, 6);
    }

    [Fact]
    public void AnEntityGestureWithZeroSeconds_IsAnInstantMarkerOnItsEntityRow_LikeAZeroWait()
    {
        var face = new FaceEntityCutsceneActionData { EntityName = "$actor", TowardName = "$target" };
        var wait = new WaitCutsceneActionData { Seconds = 0 };
        var session = Session(face, wait);

        var layout = CutsceneTimelineProjection.Build(session.Asset.RootAction);

        var faceItem = Assert.Single(layout.Items, item => ReferenceEquals(item.Action, face));
        Assert.Equal(CutsceneTimelineItemShape.Marker, faceItem.Shape);
        Assert.Equal(0, faceItem.DurationSeconds);
        Assert.Equal("$actor", layout.Rows[faceItem.RowIndex].EntityName);
        Assert.Equal(CutsceneTimelineItemShape.Marker, Assert.Single(layout.Items, item => ReferenceEquals(item.Action, wait)).Shape);
        Assert.True(CutsceneActionDuration.HasDeclaredDuration(face));
    }
}
