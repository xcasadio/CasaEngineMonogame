#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Remote;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.ViewportHandles;

/// <summary>The position of a world position on the view, in pixels; false when it is not visible.</summary>
internal delegate bool ViewportHandleProjector(Vector3 worldPosition, out Vector2 screenPosition);

/// <summary>
/// The component handles of the world viewport (ADR-0398): what it shows for the selection, the selected handle and the one edit
/// session that the mouse, the keys and the remote commands share. The view calls <see cref="SetSelection"/> when its selection
/// changes and <see cref="Refresh"/> every frame. Uses no graphics object.
/// </summary>
internal sealed class ViewportHandleController : IViewportHandleSource, IEditorRemoteHandleHost, IDisposable
{
    /// <summary>A remote drag without any command for this long is cancelled: its client is gone.</summary>
    public static readonly TimeSpan RemoteDragTimeout = TimeSpan.FromSeconds(30);

    private readonly ViewportHandleProviderRegistry _registry;
    private readonly EditorHistoryService _history;
    private readonly ViewportHandleProjector _project;
    private readonly TimeProvider _time;
    private readonly EditorHandleOverlayCollector _collector;

    private Entity? _entity;
    private EntityComponent? _component;
    private bool _isAvailable;
    private bool _isRemoteDrag;
    private long _lastRemoteCommand;

    public ViewportHandleController(
        ViewportHandleProviderRegistry registry,
        EditorHistoryService history,
        EditorHistoryContext context,
        PendingSharedAssetEdits pendingAssets,
        ViewportHandleSelection selection,
        ViewportHandleProjector project,
        TimeProvider time)
    {
        _registry = registry;
        _history = history;
        _project = project;
        _time = time;
        _collector = new EditorHandleOverlayCollector(registry);
        Selection = selection;
        Session = new ViewportHandleEditSession(history, context, pendingAssets, selection);

        Session.ProviderFailed += _collector.MarkFailed;
        _registry.Changed += OnProvidersChanged;
        _history.HistoryChanged += OnHistoryChanged;
    }

    public IReadOnlyList<ViewportHandleItem> Items => _collector.Items;

    public IReadOnlyList<ViewportHandleLine> Lines => _collector.Lines;

    public ViewportHandleSelection Selection { get; }

    public ViewportHandleEditSession Session { get; }

    /// <summary>The target of the selected handle while the view shows it, or null.</summary>
    public IViewportHandleTarget? SelectedTarget => Selection.HasHandle ? _collector.GetTarget(Selection.Component) : null;

    public bool IsRemoteHandleDragOpen => _isRemoteDrag && Session.IsActive;

    public Vector3 HandleDragStart => Session.StartPosition;

    /// <summary>
    /// Follows a change or a refresh of the selection of the view. The selected handle and an open gesture are kept as long as
    /// they belong to the selection.
    /// </summary>
    public void SetSelection(Entity? entity, EntityComponent? component)
    {
        _entity = entity;
        _component = component;
        Selection.Synchronize(entity, component);
        CancelLostGesture();
    }

    /// <summary>
    /// Brings the handles up to date, once before the input of the view and once before its drawing.
    /// <paramref name="isAvailable"/> is the answer of <see cref="ViewportHandleRules.AreHandlesAvailable"/>. Allocates nothing
    /// while nothing changes.
    /// </summary>
    public void Refresh(bool isAvailable)
    {
        _isAvailable = isAvailable;
        CancelLostGesture();
        if (IsRemoteHandleDragOpen && _time.GetElapsedTime(_lastRemoteCommand) >= RemoteDragTimeout)
        {
            Session.Cancel();
        }

        _isRemoteDrag &= Session.IsActive;
        if (!isAvailable)
        {
            // The selected handle stays: it comes back with the view.
            _collector.Clear();
            return;
        }

        _collector.Update(_entity, _component, Selection);
        if (Session.IsActive && !ReferenceEquals(_collector.GetTarget((Session.Target as IViewportHandleTarget)?.Component), Session.Target))
        {
            Session.Cancel();
        }

        var target = SelectedTarget;
        try
        {
            Selection.Validate(target);
        }
        catch (Exception exception)
        {
            Fail(target!, exception);
        }
    }

    /// <summary>The user pressed the left button in the view: a drag of a remote client gives way.</summary>
    public void OnUserPress()
    {
        if (IsRemoteHandleDragOpen)
        {
            Session.Cancel();
        }

        _isRemoteDrag = false;
    }

    public bool TryGetSelectedHandle(out IViewportHandleContent? target, out ViewportHandle handle)
    {
        handle = default;
        target = _isAvailable ? SelectedTarget : null;
        if (target == null)
        {
            return false;
        }

        try
        {
            return target.TryGetHandle(Selection.Handle!.Value, out handle);
        }
        catch (Exception exception)
        {
            Fail(target, exception);
            target = null;
            return false;
        }
    }

    public void ExecuteAction(string actionId)
    {
        if (_isAvailable && SelectedTarget is { } target)
        {
            Session.ExecuteAction(target, actionId, Selection.Handle, out _);
        }
    }

    public bool TryDescribeHandles(
        EntityComponent component,
        List<EditorRemoteHandle> handles,
        List<EditorRemoteHandleAction> actions,
        out ViewportHandleId? selected,
        out string error)
    {
        selected = Selection.GetHandle(component);
        if (!TryGetTarget(component, out var target, out bool isOwned, out error))
        {
            return false;
        }

        try
        {
            var found = new List<ViewportHandle>();
            target!.CollectHandles(selected, found);
            foreach (var handle in found)
            {
                handles.Add(new EditorRemoteHandle(
                    handle,
                    target.Describe(handle.Id),
                    _project(handle.WorldPosition, out Vector2 screen) ? screen : null));
            }

            foreach (var action in target.Actions)
            {
                bool isEnabled = target.CanExecute(action.Id, selected, out string reason);
                actions.Add(new EditorRemoteHandleAction(action.Id, action.Label, isEnabled, reason));
            }

            return true;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
        finally
        {
            if (isOwned)
            {
                target!.Dispose();
            }
        }
    }

    public bool TrySelectHandle(EntityComponent component, ViewportHandleId? handle, out string error)
    {
        if (!TryShow(component, handle, out _, out error))
        {
            return false;
        }

        if (handle is { } id && !TryGetSelectedHandle(out _, out _))
        {
            error = $"The component has no handle '{id.Kind}' {id.Index}.";
            Selection.Clear();
            return false;
        }

        return true;
    }

    public bool TryBeginHandleDrag(EntityComponent component, ViewportHandleId handle, out Vector3 start, out string error)
    {
        start = default;
        if (Session.IsActive && !_isRemoteDrag)
        {
            error = "The user is dragging a handle.";
            return false;
        }

        if (!TrySelectHandle(component, handle, out error))
        {
            return false;
        }

        if (!Session.Arm(_collector.GetTarget(component)!, handle))
        {
            error = "This handle cannot be moved.";
            return false;
        }

        _isRemoteDrag = true;
        _lastRemoteCommand = _time.GetTimestamp();
        start = Session.StartPosition;
        return true;
    }

    public bool TryMoveHandleDrag(Vector3 totalDelta, out Vector3 reached, out string error)
    {
        reached = default;
        error = "The drag was cancelled: see logs.read for the reason.";
        if (!IsRemoteHandleDragOpen)
        {
            return false;
        }

        _lastRemoteCommand = _time.GetTimestamp();
        Session.Move(totalDelta);
        if (!Session.IsActive || !TryGetSelectedHandle(out _, out ViewportHandle handle))
        {
            return false;
        }

        reached = handle.WorldPosition;
        error = string.Empty;
        return true;
    }

    public bool EndHandleDrag(bool commit, out string description)
    {
        description = Session.Description;
        if (!IsRemoteHandleDragOpen)
        {
            return false;
        }

        _isRemoteDrag = false;
        if (commit)
        {
            return Session.Commit();
        }

        Session.Cancel();
        return false;
    }

    public bool TryExecuteHandleAction(
        EntityComponent component,
        string actionId,
        ViewportHandleId? handle,
        out ViewportHandleId? newSelection,
        out string error)
    {
        newSelection = null;
        if (!TryShow(component, handle ?? Selection.GetHandle(component), out var target, out error))
        {
            return false;
        }

        bool changed = Session.ExecuteAction(target!, actionId, Selection.GetHandle(component), out error);
        newSelection = Selection.GetHandle(component);
        return changed;
    }

    public void Dispose()
    {
        Session.Cancel();
        Session.ProviderFailed -= _collector.MarkFailed;
        _registry.Changed -= OnProvidersChanged;
        _history.HistoryChanged -= OnHistoryChanged;
        _collector.Dispose();
    }

    /// <summary>Selects the component and the handle as a click does, so that the view shows them, and gives the target.</summary>
    private bool TryShow(EntityComponent component, ViewportHandleId? handle, out IViewportHandleTarget? target, out string error)
    {
        target = null;
        if (!_isAvailable)
        {
            error = "The world viewport does not show the handles now: it is hidden, playing or looks through a camera.";
            return false;
        }

        if (handle.HasValue)
        {
            Selection.Select(component, handle.Value);
        }
        else
        {
            Selection.SelectComponent(component);
        }

        _collector.Update(_entity, _component, Selection);
        target = _collector.GetTarget(component);
        if (target == null)
        {
            Selection.Clear();
        }

        error = target == null ? "The component has no viewport handle." : string.Empty;
        return target != null;
    }

    /// <summary>The target the view shows, else one of its own that the caller disposes.</summary>
    private bool TryGetTarget(EntityComponent component, out IViewportHandleTarget? target, out bool isOwned, out string error)
    {
        error = string.Empty;
        isOwned = false;
        target = _collector.GetTarget(component);
        if (target != null)
        {
            return true;
        }

        try
        {
            if (_registry.TryGetProvider(component.GetType(), out var provider))
            {
                target = provider.CreateTarget(component);
            }
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }

        isOwned = target != null;
        error = isOwned ? string.Empty : "The component has no viewport handle.";
        return isOwned;
    }

    private void Fail(IViewportHandleContent target, Exception exception)
    {
        Session.Cancel();
        ViewportHandleEditSession.LogFailure(ViewportHandleSelection.KeyOf(target), exception);
        _collector.MarkFailed(target);
    }

    private void CancelLostGesture()
    {
        if (Session.Target is not { } target)
        {
            return;
        }

        object owner = ViewportHandleSelection.KeyOf(target);
        bool isSelected = ReferenceEquals(owner, Selection.Owner) && Session.Handle == Selection.Handle;
        if (!_isAvailable || !isSelected || (owner is EntityComponent component && !ViewportHandleSelection.IsInWorld(component)))
        {
            Session.Cancel();
        }
    }

    private void OnProvidersChanged()
    {
        // At once: a plugin that unregisters its provider is about to be unloaded.
        Session.Cancel();
        _collector.InvalidateProviders();
    }

    private void OnHistoryChanged(object? sender, EditorHistoryChangedEventArgs e) => _collector.RetryMissingTargets();
}
