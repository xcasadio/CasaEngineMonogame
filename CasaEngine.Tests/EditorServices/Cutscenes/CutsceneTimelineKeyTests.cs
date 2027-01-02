using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>The points and keys of the movement actions on the timeline (ADR-0638).</summary>
public sealed class CutsceneTimelineKeyTests
{
    private static FollowPathCutsceneActionData Path(params float[] times)
    {
        var action = new FollowPathCutsceneActionData { EntityName = "Walker" };
        foreach (float time in times)
        {
            action.Points.Add(new FollowPathPoint { Time = time, Position = Vector3.Zero });
        }

        return action;
    }

    private static AnimateTransformCutsceneActionData Animate(params VisualEffectProperty[] properties)
    {
        var action = new AnimateTransformCutsceneActionData { EntityName = "Door" };
        foreach (VisualEffectProperty property in properties)
        {
            Assert.True(EffectTrackEditing.TryAddTrack(action.Tracks, property));
            Assert.True(EffectTrackEditing.TryAddKey(action.Tracks, property, null, out _, out _));
        }

        return action;
    }

    private static double[] Seconds(CutsceneTimelineLayout layout, CutsceneActionData action)
        => layout.Keys.Where(key => ReferenceEquals(key.Key.Action, action)).Select(key => key.Seconds).ToArray();

    [Fact]
    public void Points_AreAtTheirTimes_UnderSequenceAtAndParallel()
    {
        FollowPathCutsceneActionData first = Path(0f, 1f);
        FollowPathCutsceneActionData second = Path(0.5f, 2f);
        var root = new SequenceCutsceneActionData
        {
            Actions =
            {
                new WaitCutsceneActionData { Seconds = 1f },
                new ParallelCutsceneActionData
                {
                    Actions = { first, new AtCutsceneActionData { Seconds = 2f, Actions = { second } } },
                },
            },
        };

        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(root);

        Assert.Equal([1d, 2d], Seconds(layout, first));
        Assert.Equal([3.5d, 5d], Seconds(layout, second));
        CutsceneTimelineKey key = layout.Keys.First(candidate => ReferenceEquals(candidate.Key.Action, second));
        Assert.Equal(new CutsceneMovementKey(second, CutsceneMovementKeyKind.Point, 0), key.Key);
        Assert.Equal(3d, key.ActionStartSeconds);
        Assert.Equal("Walker", layout.Rows[key.RowIndex].EntityName);
        Assert.True(key.IsPicked);
    }

    [Fact]
    public void ARepeat_GivesTheKeysOfItsFirstLapOnly()
    {
        FollowPathCutsceneActionData path = Path(0f, 1f);

        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(new RepeatCutsceneActionData { Count = 3, Actions = { path } });

        Assert.Equal([0d, 1d], Seconds(layout, path));
    }

    [Fact]
    public void AnAnimateTransform_GivesAKindPerTrack_AfterAnEstimatedMoveTo()
    {
        var move = new MoveToCutsceneActionData { EntityName = "Door" };
        AnimateTransformCutsceneActionData animate = Animate(VisualEffectProperty.Scale, VisualEffectProperty.Position, VisualEffectProperty.Rotation);
        var root = new SequenceCutsceneActionData { Actions = { move, animate } };

        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(root);

        Assert.Equal(
            [CutsceneMovementKeyKind.Position, CutsceneMovementKeyKind.Position, CutsceneMovementKeyKind.Rotation, CutsceneMovementKeyKind.Rotation, CutsceneMovementKeyKind.Scale, CutsceneMovementKeyKind.Scale],
            layout.Keys.Select(key => key.Key.Kind).ToArray());
        double start = Assert.Single(layout.Items, item => ReferenceEquals(item.Action, move)).EndSeconds;
        Assert.True(start > 0);
        Assert.Equal(start, layout.Keys[0].Seconds);
        Assert.Equal(start + animate.Tracks[0].Track.Keys[1].Time, layout.Keys[1].Seconds);
    }

    [Fact]
    public void OtherActions_HaveNoKey()
    {
        var root = new SequenceCutsceneActionData
        {
            Actions = { new WaitCutsceneActionData { Seconds = 1f }, new MoveToCutsceneActionData { EntityName = "Door" } },
        };

        Assert.Empty(CutsceneTimelineProjection.Build(root).Keys);
    }
}
