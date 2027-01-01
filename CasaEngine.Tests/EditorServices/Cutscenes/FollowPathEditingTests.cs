using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using Xunit;

namespace CasaEngine.Tests.EditorServices.Cutscenes;

/// <summary>The edits of the points of a FollowPath and their command (ADR-0638).</summary>
public sealed class FollowPathEditingTests
{
    private readonly EditorHistoryStack _history = new();

    private static FollowPathCutsceneActionData Path(params float[] times)
    {
        var action = new FollowPathCutsceneActionData { EntityName = "Walker" };
        for (int index = 0; index < times.Length; index++)
        {
            action.Points.Add(new FollowPathPoint { Time = times[index], Position = new Vector3(index * 2f, 0f, 0f) });
        }

        return action;
    }

    private static CutsceneEditSession Session(CutsceneActionData action)
        => new(new CutsceneAsset { Name = "Walk", RootAction = new SequenceCutsceneActionData { Actions = { action } } });

    private static float[] Times(IEnumerable<FollowPathPoint> points) => points.Select(point => point.Time!.Value).ToArray();

    private static string Saved(CutsceneEditSession session)
    {
        var node = new JObject();
        CutsceneAssetJsonWriter.Save(session.Asset, node);
        return node.ToString();
    }

    [Theory]
    [InlineData(FollowPathShape.Linear)]
    [InlineData(FollowPathShape.Smooth)]
    public void DistributedTimes_GiveARegularSpeed_AndKeepTheEndsAndThePositions(FollowPathShape shape)
    {
        var action = Path(1f, 2f, 3f, 9f);
        action.Points[1].Position = new Vector3(1f, 0f, 3f);
        action.Points[2].Position = new Vector3(6f, 1f, 4f);
        action.Points[3].Position = new Vector3(7f, 1f, -2f);

        List<FollowPathPoint> points = FollowPathEditing.TryDistributeTimes(action.Points, shape, Vector3.Up, out string error)!;

        Assert.Empty(error);
        Assert.Equal(1f, points[0].Time);
        Assert.Equal(9f, points[3].Time);
        Assert.Equal(action.Points.Select(point => point.Position), points.Select(point => point.Position));
        Assert.Equal(new[] { 1f, 2f, 3f, 9f }, Times(action.Points));
        var path = new CutscenePath();
        path.SetPoints(points, shape);
        double speed = path.DistanceToPoint(3) / 8d;
        for (int index = 1; index < points.Count; index++)
        {
            double segment = (path.DistanceToPoint(index) - path.DistanceToPoint(index - 1)) / (points[index].Time!.Value - points[index - 1].Time!.Value);
            Assert.Equal(speed, segment, 4);
        }

        if (shape == FollowPathShape.Smooth)
        {
            // Equal distances in equal times, also inside a segment.
            const double step = 0.01;
            for (double time = 1d; time + step <= 9d; time += 0.5)
            {
                double played = Vector3.Distance(path.PositionAt(time), path.PositionAt(time + step)) / step;
                Assert.True(Math.Abs(played - speed) < speed * 0.01, $"{played} instead of {speed} at {time}");
            }
        }
    }

    [Fact]
    public void DistributingTwoPointsAtTheSamePlace_IsRefused()
    {
        var action = Path(0f, 1f, 2f);
        action.Points[1].Position = action.Points[0].Position;

        Assert.Null(FollowPathEditing.TryDistributeTimes(action.Points, FollowPathShape.Linear, Vector3.Up, out string error));
        Assert.Contains("1 and 2", error);

        action.Points[1].Position = action.Points[2].Position;
        Assert.Null(FollowPathEditing.TryDistributeTimes(action.Points, FollowPathShape.Smooth, Vector3.Up, out error));
        Assert.Contains("2 and 3", error);
    }

    [Fact]
    public void AnUnknownFieldOfAPoint_KeepsBlockingTheSave_WhileThatPointIsNotEdited()
    {
        CutsceneEditSession session = CutsceneEditSession.Load(JObject.Parse("""
            {
              "version": 2,
              "id": "3f2b1c9e-5d4a-4a7f-9a0b-1c2d3e4f5a6b",
              "name": "Walk",
              "root_action": {
                "type": "FollowPath",
                "entity": "Walker",
                "points": [
                  { "time": 0, "position": { "x": 0, "y": 0, "z": 0 }, "speed": 3 },
                  { "time": 1, "position": { "x": 1, "y": 0, "z": 0 } },
                  { "time": 2, "position": { "x": 2, "y": 0, "z": 0 }, "speed": 4 }
                ]
              }
            }
            """));
        var action = (FollowPathCutsceneActionData)session.Asset.RootAction!;
        void Move(int index) => _history.Execute(new SetFollowPathPointsCommand(
            session, action, FollowPathEditing.TrySetPosition(action.Points, index, new Vector3(9f, index, 0f), out _)!, "Move"));
        bool Blocked() => CutsceneSaveGuard.TryGetBlockingReason(session, out _);

        Move(1);
        Assert.True(Blocked());
        Move(0);
        Assert.True(CutsceneSaveGuard.TryGetBlockingReason(session, out string reason));
        Assert.Contains("[2] speed", reason);

        // A removed point has nothing left to lose; undoing brings the point and its protection back.
        _history.Execute(new SetFollowPathPointsCommand(session, action, FollowPathEditing.TryRemove(action.Points, 2, out _)!, "Remove"));
        Assert.False(Blocked());
        _history.Undo();
        Assert.True(Blocked());

        // A gesture of the preview is held to the same rule.
        var points = FollowPathEditing.TrySetPosition(action.Points, 2, new Vector3(5f, 5f, 0f), out _)!;
        FollowPathPointsState before = FollowPathPointsState.Capture(session, action);
        FollowPathPointsState.Write(session, action, points);
        Assert.False(Blocked());
        before.Restore();
        Assert.True(Blocked());
    }

    [Fact]
    public void AnActionOfTheCatalog_IsValid_AsSoonAsItHasAnEntity()
    {
        var action = (FollowPathCutsceneActionData)CutsceneActionCatalog.Create(CutsceneActionTypes.FollowPath);
        action.EntityName = "Walker";

        Assert.Equal([0f, 1f], Times(action.Points));
        Assert.NotEqual(action.Points[0].Position, action.Points[1].Position);
        Assert.True(Session(action).Asset.Validate().IsValid);
    }

    [Fact]
    public void APointIsAddedRemovedMovedAndInserted_OnCopies()
    {
        FollowPathCutsceneActionData action = Path(0f, 2f);

        List<FollowPathPoint> appended = FollowPathEditing.Append(action.Points);
        Assert.Equal([0f, 2f, 3f], Times(appended));
        Assert.Equal(new Vector3(3f, 0f, 0f), appended[2].Position);

        Assert.Equal([2f], Times(FollowPathEditing.TryRemove(action.Points, 0, out _)!));

        List<FollowPathPoint> moved = FollowPathEditing.TrySetPosition(action.Points, 1, new Vector3(1f, 2f, 3f), out _)!;
        Assert.Equal(new Vector3(1f, 2f, 3f), moved[1].Position);

        List<FollowPathPoint> inserted = FollowPathEditing.TryInsertAt(action.Points, 0.5f, out int index, out _)!;
        Assert.Equal(1, index);
        Assert.Equal([0f, 0.5f, 2f], Times(inserted));
        Assert.Equal(new Vector3(0.5f, 0f, 0f), inserted[1].Position);

        // Nothing of the action changed.
        Assert.Equal([0f, 2f], Times(action.Points));
        Assert.Equal(new Vector3(2f, 0f, 0f), action.Points[1].Position);
    }

    [Fact]
    public void ATimeOutOfOrder_AndTheLastPoint_AreRefused()
    {
        FollowPathCutsceneActionData action = Path(0f, 1f, 2f);

        Assert.Null(FollowPathEditing.TrySetTime(action.Points, 1, 2f, out string error));
        Assert.Equal("The time must be less than 2 s, the time of the point after it.", error);
        Assert.Null(FollowPathEditing.TrySetTime(action.Points, 1, 0f, out error));
        Assert.Equal("The time must be greater than 0 s, the time of the point before it.", error);
        Assert.Null(FollowPathEditing.TrySetTime(action.Points, 0, -1f, out _));
        Assert.Null(FollowPathEditing.TryInsertAt(action.Points, 1f, out _, out error));
        Assert.Equal("There is already a point at 1 s.", error);
        Assert.Null(FollowPathEditing.TryRemove(Path(0f).Points, 0, out error));
        Assert.Equal("A FollowPath keeps at least one point.", error);
    }

    [Fact]
    public void ADraggedTime_StaysOneFrameFromItsNeighbours()
    {
        FollowPathCutsceneActionData action = Path(0f, 1f, 2f);

        Assert.Equal(2f - FollowPathEditing.MinimumGapSeconds, FollowPathEditing.ClampTime(action.Points, 1, 5f));
        Assert.Equal(FollowPathEditing.MinimumGapSeconds, FollowPathEditing.ClampTime(action.Points, 1, -5f));
        Assert.Equal(0f, FollowPathEditing.ClampTime(action.Points, 0, -5f));
    }

    [Fact]
    public void TheCommand_RaisesShortSeconds_AndUndoAndRedoGiveBothBack()
    {
        FollowPathCutsceneActionData action = Path(0f, 1f);
        action.Seconds = 1.5f;
        CutsceneEditSession session = Session(action);
        string before = Saved(session);

        var points = FollowPathEditing.TrySetTime(action.Points, 1, 3f, out _)!;
        _history.Execute(new SetFollowPathPointsCommand(session, action, points, "Move a point"));

        Assert.Equal([0f, 3f], Times(action.Points));
        Assert.Equal(3f, action.Seconds);
        string after = Saved(session);

        _history.Undo();
        Assert.Equal(before, Saved(session));
        Assert.False(_history.CanUndo);
        _history.Redo();
        Assert.Equal(after, Saved(session));
    }

    [Fact]
    public void MalformedPoints_AreNotEdited()
    {
        FollowPathCutsceneActionData action = Path(0f, 1f);
        Assert.Null(FollowPathEditing.GetEditRefusal(action));

        action.Points[1].FormatErrors["position"] = "position is wrong";
        Assert.Equal("points[1]: position is wrong", FollowPathEditing.GetEditRefusal(action));
        action.FormatErrors["points"] = "points is wrong";
        Assert.Equal("points is wrong", FollowPathEditing.GetEditRefusal(action));
    }

    [Fact]
    public void AnExistingCutscene_IsSavedAsItWas_BeforeAndAfterAnUndoneEdit()
    {
        string text = File.ReadAllText(System.IO.Path.Combine(RepositoryRoot(), "Projects", "WalkMeshSample", "Cutscenes", "walk.cutscene"));
        CutsceneEditSession session = CutsceneEditSession.Load(JObject.Parse(text));
        string expected = text.ReplaceLineEndings("\n").TrimEnd();
        Assert.Equal(expected, Saved(session).ReplaceLineEndings("\n"));

        var action = (FollowPathCutsceneActionData)session.Asset.RootAction!;
        _history.Execute(new SetFollowPathPointsCommand(session, action, FollowPathEditing.Append(action.Points), "Add a point"));
        Assert.NotEqual(expected, Saved(session).ReplaceLineEndings("\n"));
        _history.Undo();

        Assert.Equal(expected, Saved(session).ReplaceLineEndings("\n"));
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !Directory.Exists(System.IO.Path.Combine(directory.FullName, "Projects", "WalkMeshSample")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return directory.FullName;
    }
}
