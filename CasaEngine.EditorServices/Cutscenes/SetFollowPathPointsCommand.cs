using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// Replaces the points of a <c>FollowPath</c> (ADR-0638) in one history entry, and raises its <c>seconds</c> to the time of the
/// last point when they become too short. It keeps copies of the old and the new points, and clears the load loss of the
/// replaced fields, which undoing restores.
/// </summary>
public sealed class SetFollowPathPointsCommand : IEditorCommand
{
    private const string PointsKey = "points";
    private const string SecondsKey = "seconds";

    private readonly CutsceneEditSession _session;
    private readonly FollowPathCutsceneActionData _action;
    private readonly List<FollowPathPoint> _oldPoints;
    private readonly List<FollowPathPoint> _newPoints;
    private readonly CutsceneLoadLoss? _oldLoadLoss;
    private readonly SetCutsceneActionPropertyCommand? _seconds;

    public SetFollowPathPointsCommand(CutsceneEditSession session, FollowPathCutsceneActionData action, IReadOnlyList<FollowPathPoint> points, string description)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(points);
        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        _session = session;
        _action = action;
        _oldPoints = FollowPathEditing.Copy(action.Points);
        _newPoints = FollowPathEditing.Copy(points);
        _oldLoadLoss = session.FindLoadLoss(action, PointsKey);
        Description = description;

        float? seconds = FollowPathEditing.RaisedSeconds(action.Seconds, points);
        if (seconds != action.Seconds)
        {
            var property = CutsceneActionPropertyEditor.FindProperty(action, SecondsKey)!;
            _seconds = new SetCutsceneActionPropertyCommand(session, action, property, seconds!.Value);
        }
    }

    public string Description { get; }

    public void Execute()
    {
        Write(_newPoints);
        if (_oldLoadLoss != null)
        {
            _session.RemoveLoadLoss(_oldLoadLoss);
        }

        _seconds?.Execute();
    }

    public void Undo()
    {
        _seconds?.Undo();
        Write(_oldPoints);
        if (_oldLoadLoss != null && _session.FindLoadLoss(_action, PointsKey) == null)
        {
            _session.AddLoadLoss(_oldLoadLoss);
        }
    }

    // Copies each time: the snapshots of the command never end up in the action.
    private void Write(List<FollowPathPoint> points)
    {
        _action.Points.Clear();
        _action.Points.AddRange(FollowPathEditing.Copy(points));
    }
}
