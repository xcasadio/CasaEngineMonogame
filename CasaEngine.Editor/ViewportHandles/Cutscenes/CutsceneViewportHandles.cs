#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.ViewportHandles.Cutscenes;

/// <summary>
/// The names of the entity drawn nearest under a ray and of its parents, from the entity up; empty over nothing.
/// </summary>
internal delegate IReadOnlyList<string> EntityPicker(in Ray ray);

/// <summary>
/// The point of the ground under a ray, where the entity named <paramref name="entityName"/> would stand; false when the ray
/// meets nothing in reach. <paramref name="depth"/> is the height a view without ground keeps.
/// </summary>
internal delegate bool GroundPicker(in Ray ray, float depth, string entityName, out Vector3 point);

/// <summary>
/// The handles of the preview of one cutscene (ADR-0638): those of the chosen movement action. It has its own selected handle,
/// which follows the chosen key of the document both ways, and its own edit session in the history of the document, apart from
/// the handles of the World Viewport.
/// </summary>
internal sealed class CutsceneViewportHandles : IViewportHandleSource, IDisposable
{
    private const string UnknownPoseMessage = "Go to the start of this action to see its path: the preview has not played it.";

    private readonly CutsceneAssetInspectorPanel _document;
    private readonly List<ViewportHandleItem> _items = [];
    private readonly List<ViewportHandleLine> _lines = [];
    private readonly List<ViewportHandle> _handleBuffer = [];
    private readonly List<Vector3> _marks = [];
    private ICutsceneMovementContent? _content;
    private long _version;
    private bool _isFollowing;
    private bool _isAvailable;
    private bool _isAdding;

    public CutsceneViewportHandles(CutsceneAssetInspectorPanel document, EditorHistoryService history)
    {
        _document = document;
        Selection = new ViewportHandleSelection(() => null, _ => { });
        Session = new ViewportHandleEditSession(history, default, new PendingSharedAssetEdits(), Selection);

        Selection.Changed += OnHandleSelected;
        _document.SelectionChanged += OnDocumentSelectionChanged;
        _document.SelectedKeyChanged += OnDocumentSelectionChanged;
        _document.DocumentChanged += OnDocumentChanged;
        Follow();
    }

    /// <summary>Where a point added by a click goes; set by the view, which knows its camera and its world.</summary>
    public GroundPicker? PickGround { get; set; }

    /// <summary>What a click beside the handles touches; set by the view. A click on an entity chooses the action that moves it.</summary>
    public EntityPicker? PickEntity { get; set; }

    /// <summary>Raised when <see cref="IsAdding"/> changes.</summary>
    public event Action? AddingChanged;

    /// <summary>While true, a click beside the handles adds a point to the chosen path. Escape and another action end it.</summary>
    public bool IsAdding => _isAdding;

    // The gizmo of the point just added would take the next click of the ground beside it.
    public bool HidesGizmo => _isAdding;

    public IReadOnlyList<ViewportHandleItem> Items => _items;

    public IReadOnlyList<ViewportHandleLine> Lines => _lines;

    public IReadOnlyList<Vector3> Marks => _marks;

    public ViewportHandleSelection Selection { get; }

    public ViewportHandleEditSession Session { get; }

    /// <summary>How many times the lists were filled.</summary>
    public int CollectionCount { get; private set; }

    public void Refresh(bool isAvailable)
    {
        _isAvailable = isAvailable;
        if (!isAvailable || _content == null)
        {
            Session.Cancel();
            ClearLists();
            return;
        }

        if (_document.TryGetHistoryContext(out EditorHistoryContext context))
        {
            Session.Context = context;
        }

        UpdateFrame();
        if (_content.Version != _version)
        {
            Collect();
        }
    }

    public bool TryGetSelectedHandle(out IViewportHandleContent? target, out ViewportHandle handle)
    {
        handle = default;
        target = null;
        if (!_isAvailable || _content == null || Selection.GetHandle(_content) is not { } selected
            || !_content.TryGetHandle(selected, out handle))
        {
            return false;
        }

        target = _content;
        return true;
    }

    public void ExecuteAction(string actionId)
    {
        if (actionId == ViewportHandleAction.DeleteId && _isAvailable && _document.SelectedKey is { } key)
        {
            Report(_document.RemoveKey(key));
        }
    }

    /// <summary>Turns the adding of points on or off. Refused, with a message, without a chosen <c>FollowPath</c>.</summary>
    public void SetAdding(bool adding)
    {
        if (adding && _content is not FollowPathHandleContent)
        {
            Report("Choose a FollowPath action first.");
            adding = false;
        }

        if (_isAdding != adding)
        {
            _isAdding = adding;
            AddingChanged?.Invoke();
        }
    }

    // The handles are those of the document: a preview that rebuilds its world after an edit keeps the chosen key.
    public void WorldReplaced()
    {
    }

    public bool CancelMode()
    {
        if (!_isAdding)
        {
            return false;
        }

        SetAdding(false);
        return true;
    }

    public void PickedBeside(in Ray ray)
    {
        if (!_isAvailable)
        {
            return;
        }

        if (!_isAdding)
        {
            if (PickEntity?.Invoke(in ray) is { Count: > 0 } names)
            {
                _document.ChooseMovementOf(names);
            }

            return;
        }

        if (_content is not FollowPathHandleContent content || PickGround == null)
        {
            return;
        }

        var action = content.Action;
        List<FollowPathPoint> points = FollowPathEditing.Append(action.Points);
        FollowPathPoint added = points[^1];
        float depth = action.Points.Count > 0 ? action.Points[^1].Position.GetValueOrDefault().Z : 0f;
        if (!PickGround(in ray, depth, action.EntityName, out Vector3 position))
        {
            Report("Nothing to put the point on: click a surface or the ground grid.");
            return;
        }

        added.Position = new Vector3(MathF.Round(position.X, 4), MathF.Round(position.Y, 4), MathF.Round(position.Z, 4));
        string? refusal = _document.SetFollowPathPoints(action, points, "Add a point of FollowPath");
        if (refusal == null)
        {
            _document.SelectKey(new CutsceneMovementKey(action, CutsceneMovementKeyKind.Point, points.Count - 1));
        }

        Report(refusal);
    }

    /// <summary>
    /// Adds a point where the path is at the time of the playhead, so that the path does not change at that time, and chooses it.
    /// Returns the reason it is refused, or null.
    /// </summary>
    public string? AddKeyAtPlayhead()
    {
        if (_content == null)
        {
            return Report("Choose a movement action first.");
        }

        var action = _content.Action;
        double start = _document.GetActionStartSeconds(action);
        float time = (float)CutsceneTimelinePanel.GetKeyTime((float)_document.PreviewSeconds, start);
        double duration = action is AnimateTransformCutsceneActionData animate ? animate.DurationSeconds : ((FollowPathCutsceneActionData)action).GetDurationSeconds();
        if (_document.PreviewSeconds < start || time > duration)
        {
            return Report("The playhead is outside this action.");
        }

        return action is FollowPathCutsceneActionData path ? AddPointAt(path, time) : AddPositionKeyAt((AnimateTransformCutsceneActionData)action, time);
    }

    private string? AddPositionKeyAt(AnimateTransformCutsceneActionData action, float time)
    {
        int index = -1;
        string? refusal = _document.EditTracks(action, "Add a key of AnimateTransform.position",
            tracks => EffectTrackEditing.TryAddKeyAt(tracks, VisualEffectProperty.Position, time, out index, out string error) ? null : error);
        if (refusal == null)
        {
            _document.SelectKey(new CutsceneMovementKey(action, CutsceneMovementKeyKind.Position, index));
        }

        return Report(refusal);
    }

    private string? AddPointAt(FollowPathCutsceneActionData action, float time)
    {
        List<FollowPathPoint>? points = FollowPathEditing.TryInsertAt(
            action.Points, time, out int index, out string error, (_content as FollowPathHandleContent)?.DrawnPath);
        if (points == null)
        {
            return Report(error);
        }

        string? refusal = _document.SetFollowPathPoints(action, points, "Add a point of FollowPath");
        if (refusal == null)
        {
            _document.SelectKey(new CutsceneMovementKey(action, CutsceneMovementKeyKind.Point, index));
        }

        return Report(refusal);
    }

    private string? Report(string? message)
    {
        if (message != null)
        {
            _document.ShowMessage(message);
        }

        return message;
    }

    public void Dispose()
    {
        Session.Cancel();
        Selection.Changed -= OnHandleSelected;
        _document.SelectionChanged -= OnDocumentSelectionChanged;
        _document.SelectedKeyChanged -= OnDocumentSelectionChanged;
        _document.DocumentChanged -= OnDocumentChanged;
        _content = null;
        ClearLists();
    }

    private void OnDocumentSelectionChanged(CutsceneAssetInspectorPanel document) => Follow();

    private void OnDocumentChanged(CutsceneAssetInspectorPanel document)
    {
        _content?.Reload();
        Follow();
    }

    /// <summary>Takes the content of the chosen action and the handle of the chosen key.</summary>
    private void Follow()
    {
        CutsceneActionData? action = _document.SelectedAction switch
        {
            FollowPathCutsceneActionData path => path,
            AnimateTransformCutsceneActionData animate when animate.FindTrack(VisualEffectProperty.Position) != null => animate,
            _ => null,
        };
        _isFollowing = true;
        try
        {
            if (!ReferenceEquals(_content?.Action, action) || (_content != null && _document.Session == null))
            {
                Session.Cancel();
                Selection.Clear();
                _content = _document.Session is not { } session ? null : action switch
                {
                    FollowPathCutsceneActionData path => new FollowPathHandleContent(session, path),
                    AnimateTransformCutsceneActionData animate => new AnimateTransformHandleContent(animate),
                    _ => null,
                };
                _version = 0;
                ClearLists();
                SetAdding(false);
                ExplainPositions();
            }

            if (_content == null)
            {
                return;
            }

            if (_document.SelectedKey is { } key && key.Kind == _content.KeyKind && ReferenceEquals(key.Action, _content.Action))
            {
                Selection.Select((IViewportHandleContent)_content, FollowPathHandleContent.Point(key.Index));
            }
            else
            {
                Selection.Clear();
            }
        }
        finally
        {
            _isFollowing = false;
        }
    }

    // A handle chosen or dropped in the view is the chosen key of the document.
    private void OnHandleSelected()
    {
        if (_isFollowing || _content == null)
        {
            return;
        }

        _document.SelectKey(Selection.Handle is { } handle
            ? new CutsceneMovementKey(_content.Action, _content.KeyKind, handle.Index)
            : null);
    }

    // Why a chosen AnimateTransform shows no path, or positions that cannot be dragged.
    private void ExplainPositions()
    {
        if (_content is not AnimateTransformHandleContent content)
        {
            return;
        }

        UpdateFrame();
        Report(content.HasFrame ? content.MoveRefusal : GetNoPoseMessage(content));
    }

    private string GetNoPoseMessage(AnimateTransformHandleContent content)
        => _document.StartPoses.GetRefusal(content.Action) ?? UnknownPoseMessage;

    // The parent may move with the playhead. During a replay the last pose stays, until the replay measures it again.
    private void UpdateFrame()
    {
        if (_content is FollowPathHandleContent path)
        {
            path.SetUp(_document.PreviewUp);
        }

        if (_content is not AnimateTransformHandleContent content)
        {
            return;
        }

        var frame = _document.GetAnimateFrame((AnimateTransformCutsceneActionData)content.Action);
        if (frame == null && _document.IsPreviewSeeking)
        {
            return;
        }

        bool hadFrame = content.HasFrame;
        content.SetFrame(frame);
        if (frame == null && _document.Message == UnknownPoseMessage && GetNoPoseMessage(content) is var why && why != UnknownPoseMessage)
        {
            // The replay reached the start, where the engine refused the action.
            _document.ShowMessage(why);
        }
        else if (!hadFrame && content.HasFrame && _document.Message == UnknownPoseMessage)
        {
            _document.ShowMessage(content.MoveRefusal ?? string.Empty);
        }
        else if (hadFrame && !content.HasFrame)
        {
            // A change forgot the pose and no replay measures it again: say why the path is gone.
            _document.ShowMessage(GetNoPoseMessage(content));
        }
    }

    private void Collect()
    {
        _items.Clear();
        _lines.Clear();
        _marks.Clear();
        _handleBuffer.Clear();
        _content!.CollectHandles(Selection.Handle, _handleBuffer);
        for (int index = 0; index < _handleBuffer.Count; index++)
        {
            _items.Add(new ViewportHandleItem(_content, _handleBuffer[index]));
        }

        _content.CollectLines(Selection.Handle, _lines);
        _content.CollectMarks(_marks);
        _version = _content.Version;
        CollectionCount++;
    }

    private void ClearLists()
    {
        _items.Clear();
        _lines.Clear();
        _marks.Clear();
        _version = 0;
    }
}
