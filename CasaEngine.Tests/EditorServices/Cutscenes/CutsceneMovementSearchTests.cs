using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>ADR-0638: which action of an entity a click in the preview chooses.</summary>
public sealed class CutsceneMovementSearchTests
{
    private static FollowPathCutsceneActionData Path(string entity)
        => new()
        {
            EntityName = entity,
            Points =
            {
                new FollowPathPoint { Time = 0f, Position = Vector3.Zero },
                new FollowPathPoint { Time = 2f, Position = Vector3.One },
            },
        };

    [Fact]
    public void TheCurrentMovementWins_ThenTheLastBefore_ThenTheFirstAfter()
    {
        FollowPathCutsceneActionData first = Path("hero");
        FollowPathCutsceneActionData second = Path("hero");
        var root = new SequenceCutsceneActionData
        {
            Actions =
            {
                new WaitCutsceneActionData { Seconds = 1f },
                first,
                new WaitCutsceneActionData { Seconds = 1f },
                second,
                Path("$guard"),
            },
        };
        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(root);
        CutsceneActionData At(double seconds, string name = "hero") => CutsceneMovementSearch.Find(layout, seconds, reference => reference == name);

        Assert.Same(first, At(0));
        Assert.Same(first, At(1.5));
        Assert.Same(first, At(3.5));
        Assert.Same(second, At(5));
        Assert.Same(second, At(20));
        Assert.Same(root.Actions[4], At(0, "$guard"));
        Assert.Null(At(0, "other"));
    }
}
