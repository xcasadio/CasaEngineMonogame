using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>
/// The points of a <c>FollowPath</c> as the viewport handles edit them (ADR-0638): a copy, with the warning of the loader about
/// fields of the points that a save would lose, which an edit clears and an undo brings back.
/// </summary>
public sealed class FollowPathPointsState : IViewportHandleState
{
    private const string PointsKey = "points";

    private readonly CutsceneEditSession _session;
    private readonly FollowPathCutsceneActionData _action;
    private readonly List<FollowPathPoint> _points;
    private readonly CutsceneLoadLoss? _loadLoss;

    private FollowPathPointsState(CutsceneEditSession session, FollowPathCutsceneActionData action)
    {
        _session = session;
        _action = action;
        _points = FollowPathEditing.Copy(action.Points);
        _loadLoss = session.FindLoadLoss(action, PointsKey);
    }

    public static FollowPathPointsState Capture(CutsceneEditSession session, FollowPathCutsceneActionData action)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(action);
        return new FollowPathPointsState(session, action);
    }

    /// <summary>Writes the points of an edit into the action; nothing changes when they are the ones it holds.</summary>
    public static void Write(CutsceneEditSession session, FollowPathCutsceneActionData action, IReadOnlyList<FollowPathPoint> points)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(points);

        if (FollowPathEditing.AreSame(action.Points, points))
        {
            return;
        }

        var copy = FollowPathEditing.Copy(points);
        action.Points.Clear();
        action.Points.AddRange(copy);
        if (session.FindLoadLoss(action, PointsKey) is { } loss)
        {
            session.RemoveLoadLoss(loss);
        }
    }

    public bool ContentEquals(IViewportHandleState other)
        => other is FollowPathPointsState state && ReferenceEquals(state._action, _action) && FollowPathEditing.AreSame(state._points, _points);

    public void Restore()
    {
        Write(_session, _action, _points);
        if (_loadLoss != null && _session.FindLoadLoss(_action, PointsKey) == null)
        {
            _session.AddLoadLoss(_loadLoss);
        }
    }
}
