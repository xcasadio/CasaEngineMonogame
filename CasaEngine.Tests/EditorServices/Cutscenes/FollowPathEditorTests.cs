using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>
/// The FollowPath action in the cutscene editor (ADR-0401): the catalogue, the summary, the simple fields of the inspector,
/// the bar of the timeline, its resize and the read-only document that lists the points. The points are not Inspector
/// properties: they have their own rows and command (ADR-0638).
/// </summary>
public sealed class FollowPathEditorTests
{
    private readonly EditorHistoryStack history = new();

    [Fact]
    public void TheCatalog_CreatesTheActionUnderMovement()
    {
        Assert.Contains(CutsceneActionCatalog.Kinds, kind => kind.Type == CutsceneActionTypes.FollowPath && kind.Category == CutsceneActionCatalog.MovementCategory);
        var action = Assert.IsType<FollowPathCutsceneActionData>(CutsceneActionCatalog.Create(CutsceneActionTypes.FollowPath));
        Assert.Equal(2, action.Points.Count);
        Assert.False(CutsceneActionCatalog.CanHaveChildren(action));
    }

    [Fact]
    public void TheSummary_NamesTheEntity_TheNumberOfPoints_AndTheDuration()
    {
        FollowPathCutsceneActionData action = Path("$walker", 0f, 0.5f, 1.25f);

        Assert.Equal("FollowPath  $walker  3 points  1.25 s", CutsceneActionSummary.Describe(action));
        action.Seconds = 2f;
        Assert.Equal("FollowPath  $walker  3 points  2 s", CutsceneActionSummary.Describe(action));
        Assert.Equal("FollowPath  (none)  1 point  0 s", CutsceneActionSummary.Describe(Path(null, 0f)));
    }

    [Fact]
    public void TheInspector_EditsTheSimpleFields_ButNotThePoints()
    {
        FollowPathCutsceneActionData action = Path("Walker", 0f, 1f);

        var properties = CutsceneActionPropertyEditor.GetProperties(action);

        Assert.Equal(["entity", "seconds", "orient", "yaw_offset_degrees", "shape", "ease", "turn_seconds"], properties.Select(property => property.Key).ToArray());
        Assert.Equal(CutsceneActionPropertySemantic.Entity, properties[0].Semantic);
        Assert.Equal(CutsceneActionPropertyKind.Enum, properties[2].Kind);
        Assert.Null(CutsceneActionPropertyEditor.FindProperty(action, "points"));

        var orient = CutsceneActionPropertyEditor.FindProperty(action, "orient")!;
        Assert.True(orient.TryParse("Path", out object? value, out _));
        orient.SetValue(action, value);
        Assert.Equal(FollowPathOrientation.Path, action.Orient);
        var seconds = CutsceneActionPropertyEditor.FindProperty(action, "seconds")!;
        seconds.SetValue(action, null);
        Assert.Null(action.Seconds);
        Assert.Same(action.FormatErrors, CutsceneActionPropertyEditor.GetFormatErrors(action));
    }

    [Fact]
    public void TheBar_LastsTheTimeOfTheLastPoint_OrItsSeconds_AndTheSequenceWaitsForIt()
    {
        FollowPathCutsceneActionData path = Path("Walker", 0f, 0.5f, 1.5f);
        var after = new WaitCutsceneActionData { Seconds = 1f };
        var root = new SequenceCutsceneActionData { Actions = { path, after } };

        CutsceneTimelineLayout layout = CutsceneTimelineProjection.Build(root);
        CutsceneTimelineItem bar = Assert.Single(layout.Items, item => ReferenceEquals(item.Action, path));
        Assert.Equal(CutsceneTimelineItemShape.Bar, bar.Shape);
        Assert.Equal(0, bar.StartSeconds, 6);
        Assert.Equal(1.5, bar.DurationSeconds, 6);
        Assert.Equal(CutsceneTimelineRowKind.Entity, layout.Rows[bar.RowIndex].Kind);
        Assert.Equal(1.5, Assert.Single(layout.Items, item => ReferenceEquals(item.Action, after)).StartSeconds, 6);
        Assert.False(CutsceneTimelineProjection.UsesMeasuredDuration(path));

        path.Seconds = 2f;
        layout = CutsceneTimelineProjection.Build(root);
        Assert.Equal(2, Assert.Single(layout.Items, item => ReferenceEquals(item.Action, path)).DurationSeconds, 6);
        Assert.Equal(3, layout.DurationSeconds, 6);
    }

    [Fact]
    public void ResizingTheBar_WritesItsSeconds_ButNeverBelowTheTimeOfTheLastPoint()
    {
        FollowPathCutsceneActionData path = Path("Walker", 0f, 1.5f);
        var session = new CutsceneEditSession(new CutsceneAsset { RootAction = new SequenceCutsceneActionData { Actions = { path } } });

        Assert.True(CutsceneActionDuration.TryGetProperty(path, out var property, out var unit));
        Assert.Equal("seconds", property.Key);
        Assert.Equal(CutsceneDurationUnit.Seconds, unit);
        Assert.Equal("A FollowPath lasts at least the time of its last point (1.5 s): move its last point to shorten the path.", CutsceneActionDuration.GetResizeRefusal(session, path, 1));

        IEditorCommand? command = CutsceneActionDuration.TryCreateResize(session, path, 2.5, out string error);
        Assert.Equal(string.Empty, error);
        history.Execute(command!);
        Assert.Equal(2.5f, path.Seconds);
        Assert.True(session.Asset.Validate().IsValid);
        history.Undo();
        Assert.Null(path.Seconds);
    }

    [Fact]
    public void ResizingTheBar_ToALastTimeThatIsNotAWholeNumberOfFrames_IsAccepted()
    {
        FollowPathCutsceneActionData path = Path("Walker", 0f, 0.1f);
        path.Seconds = 0.5f;
        var session = new CutsceneEditSession(new CutsceneAsset { RootAction = new SequenceCutsceneActionData { Actions = { path } } });

        // 0.1 s aligned on 1/60 s is a hair under 0.1f, yet it is the time of the last point, which the validator accepts.
        Assert.Null(CutsceneActionDuration.GetResizeRefusal(session, path, 0.1));
    }

    [Fact]
    public void TheReadOnlyDocument_ListsEveryFieldAndEveryPoint()
    {
        FollowPathCutsceneActionData path = Path("$walker", 0f, 0.5f);
        path.Points[1].Position = new Vector3(1f, 0f, -2.5f);
        path.Points[1].Event = new EventCutsceneActionData { Name = "step", Payload = "left" };
        path.Points.Add(new FollowPathPoint { Time = 1f, Position = Vector3.One, Event = new EventCutsceneActionData { Name = "halt" } });
        path.Orient = FollowPathOrientation.Path;
        path.YawOffsetDegrees = 90f;
        var asset = new CutsceneAsset { Name = "Walk", Roles = { "walker" }, RootAction = path };

        CutsceneReadOnlyDocument document = CutsceneReadOnlyDocumentBuilder.Build(asset);

        Assert.Equal(CutsceneActionTypes.FollowPath, document.RootAction!.Type);
        Assert.Equal(
            [
                "entity=$walker", "points=3", "seconds=1", "orient=Path", "yaw_offset_degrees=90", "shape=Linear", "ease=None", "turn_seconds=0",
                "points[0]=0 s at 0, 0, 0", "points[1]=0.5 s at 1, 0, -2.5  event step: left", "points[2]=1 s at 1, 1, 1  event halt",
            ],
            document.RootAction.Properties.Select(property => $"{property.Name}={property.Value}").ToArray());
        Assert.Empty(document.ValidationMessages);
    }

    [Fact]
    public void AFileWithIntegerTimesAndPositions_LoadsWithoutLoss()
    {
        var session = CutsceneEditSession.Load(FollowPathDocument(new JObject
        {
            ["time"] = 0,
            ["position"] = new JObject { ["x"] = 1, ["y"] = 0, ["z"] = -2 },
            ["event"] = new JObject { ["name"] = "step", ["payload"] = "left" },
        }));

        Assert.Empty(session.LoadLosses);
        Assert.False(CutsceneSaveGuard.TryGetBlockingReason(session, out _));
    }

    [Fact]
    public void AValueOfAPointThatASaveDoesNotWriteBack_IsReported()
    {
        var session = CutsceneEditSession.Load(FollowPathDocument(new JObject
        {
            ["time"] = 0.5,
            ["position"] = new JObject { ["x"] = 1, ["y"] = 0, ["z"] = -2 },
            ["speed"] = 2,
        }));

        CutsceneLoadLoss loss = Assert.Single(session.LoadLosses);
        Assert.Equal("points", loss.Key);
        Assert.Equal("points [0] speed is 2 in the file, but a save writes nothing.", loss.Message);
    }

    private static JObject FollowPathDocument(JObject point)
        => new()
        {
            ["id"] = "5f9d4a52-6a3b-4a53-9d63-0a4b6b7c0355",
            ["name"] = "Fixture",
            ["type"] = "CutsceneAsset",
            ["version"] = 1,
            ["root_action"] = new JObject { ["type"] = "FollowPath", ["entity"] = "walker", ["points"] = new JArray(point) },
        };

    private static FollowPathCutsceneActionData Path(string? entity, params float[] times)
    {
        var action = new FollowPathCutsceneActionData { EntityName = entity };
        for (int index = 0; index < times.Length; index++)
        {
            action.Points.Add(new FollowPathPoint { Time = times[index], Position = new Vector3(index, 0f, 0f) });
        }

        return action;
    }
}
