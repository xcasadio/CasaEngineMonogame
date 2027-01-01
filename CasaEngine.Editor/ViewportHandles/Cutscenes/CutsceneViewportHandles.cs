#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.History;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Cutscenes;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.ViewportHandles.Cutscenes;

/// <summary>
/// The handles of the preview of one cutscene (ADR-0638): those of the chosen movement action. It has its own selected handle,
/// which follows the chosen key of the document both ways, and its own edit session in the history of the document, apart from
/// the handles of the World Viewport.
/// </summary>
internal sealed class CutsceneViewportHandles : IViewportHandleSource, IDisposable
{
    private readonly CutsceneAssetInspectorPanel _document;
    private readonly List<ViewportHandleItem> _items = [];
    private readonly List<ViewportHandleLine> _lines = [];
    private readonly List<ViewportHandle> _handleBuffer = [];
    private readonly List<Vector3> _marks = [];
    private FollowPathHandleContent? _content;
    private long _version;
    private bool _isFollowing;
    private bool _isAvailable;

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
        var action = _document.SelectedAction as FollowPathCutsceneActionData;
        _isFollowing = true;
        try
        {
            if (!ReferenceEquals(_content?.Action, action) || (_content != null && _document.Session == null))
            {
                Session.Cancel();
                Selection.Clear();
                _content = action == null || _document.Session is not { } session ? null : new FollowPathHandleContent(session, action);
                _version = 0;
                ClearLists();
            }

            if (_content == null)
            {
                return;
            }

            if (_document.SelectedKey is { Kind: CutsceneMovementKeyKind.Point } key && ReferenceEquals(key.Action, _content.Action))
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
            ? new CutsceneMovementKey(_content.Action, CutsceneMovementKeyKind.Point, handle.Index)
            : null);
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
