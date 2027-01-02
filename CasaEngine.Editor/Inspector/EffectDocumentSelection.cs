#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Shared.Input.Mouse;

namespace CasaEngine.Editor.Inspector;

internal sealed record EffectEditSnapshot(string Data, IReadOnlyDictionary<string, Guid> Ids)
{
    public static IEqualityComparer<EffectEditSnapshot> Comparer { get; } =
        EqualityComparer<EffectEditSnapshot>.Create(
            (left, right) => left!.Data == right!.Data && left.Ids.Count == right.Ids.Count
                && left.Ids.All(entry => right.Ids.TryGetValue(entry.Key, out Guid id) && id == entry.Value));
}

internal sealed class EffectDocumentSelection
{
    internal readonly record struct Entry(Guid Id, string Label);

    // Paths are the Inspector addresses in the current snapshot, not identities. Structural edits move their IDs with them.
    private Dictionary<string, Guid> _ids = new(StringComparer.Ordinal);
    private readonly List<Entry> _entries = new();
    private readonly List<Guid> _selection = new();
    private readonly HashSet<string> _projected = new(StringComparer.Ordinal);
    private readonly Action _reveal;
    private Entry[] _publishedEntries = [];
    private MGInspector? _pendingScroll;

    public EffectDocumentSelection(Action reveal) => _reveal = reveal;

    public IReadOnlyList<Entry> Entries => _entries;
    public Guid SelectedId => _selection.Count == 0 ? Guid.Empty : _selection[0];
    public Guid SelectedEntryId => _selection.Count == 0 ? Guid.Empty : _selection[^1];
    /// <summary>The path of the selected row in the current snapshot, or null.</summary>
    public string? SelectedPath => FindPath(SelectedId);
    public event Action? ProjectionChanged;
    public event Action? SelectionChanged;

    public IReadOnlyDictionary<string, Guid> Capture() => new Dictionary<string, Guid>(_ids, StringComparer.Ordinal);

    public void Restore(IReadOnlyDictionary<string, Guid> ids)
        => _ids = new Dictionary<string, Guid>(ids, StringComparer.Ordinal);

    public void Reset()
    {
        CancelScroll();
        _ids.Clear();
        _selection.Clear();
    }

    public void BeginProjection()
    {
        _entries.Clear();
        _projected.Clear();
    }

    public void AddEntry(string path, string label) => _entries.Add(new Entry(Add(path), label));

    public Guid Add(string path)
    {
        _projected.Add(path);
        if (!_ids.TryGetValue(path, out Guid id))
        {
            id = Guid.NewGuid();
            _ids.Add(path, id);
        }

        return id;
    }

    public Guid GetId(string path) => _ids.TryGetValue(path, out Guid id) ? id : Guid.Empty;

    public void EndProjection()
    {
        foreach (string path in _ids.Keys.Where(path => !_projected.Contains(path)).ToArray())
        {
            _ids.Remove(path);
        }
    }

    public void Publish()
    {
        // The current selection is not part of undo history. Follow its nearest surviving parent, never a new sibling.
        Guid previous = SelectedId;
        while (_selection.Count != 0 && !_ids.ContainsValue(_selection[0]))
        {
            _selection.RemoveAt(0);
        }

        if (!_entries.SequenceEqual(_publishedEntries))
        {
            _publishedEntries = _entries.ToArray();
            ProjectionChanged?.Invoke();
        }

        if (previous != SelectedId)
        {
            SelectionChanged?.Invoke();
        }
    }

    public bool IsSelectedOrAncestor(Guid id) => _selection.Contains(id);

    public bool Select(Guid id, bool reveal = true)
    {
        string? path = FindPath(id);
        if (id != Guid.Empty && path == null)
        {
            return false;
        }

        bool changed = id != SelectedId;
        _selection.Clear();
        for (string? ancestor = path; ancestor != null; ancestor = Parent(ancestor))
        {
            if (_ids.TryGetValue(ancestor, out Guid ancestorId))
            {
                _selection.Add(ancestorId);
            }
        }

        if (path != null && reveal)
        {
            _reveal();
        }
        else
        {
            CancelScroll();
        }

        if (changed)
        {
            SelectionChanged?.Invoke();
        }

        return true;
    }

    public void ObserveInspectorRows(MGInspector inspector)
    {
        var scroll = inspector.ScrollViewer;
        var mouse = scroll.MouseHandler.Tracker.CreateHandler(scroll, (double?)null, HandledInputPolicy.Self | HandledInputPolicy.Descendant);
        mouse.LMBPressedInside += (_, e) => SelectInspectorRow(inspector, e);
        scroll.OnEndUpdateContents += (_, _) => mouse.ManualUpdate();
    }

    private void SelectInspectorRow(MGInspector inspector, BaseMousePressedEventArgs e)
    {
        var scroll = inspector.ScrollViewer;
        if (scroll.Content is not MGStackPanel rows
            || !scroll.ContentViewport.Contains(scroll.ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position)))
        {
            return;
        }

        // Off-screen Inspector rows skip updates and may still carry an earlier scroll offset.
        Point layoutPosition = rows.ConvertCoordinateSpace(CoordinateSpace.Screen, CoordinateSpace.Layout, e.Position);
        for (int i = 0; i < inspector.VisibleNodes.Count && i < rows.Children.Count; i++)
        {
            if (!rows.Children[i].LayoutBounds.Contains(layoutPosition))
            {
                continue;
            }

            for (InspectorNode? node = inspector.VisibleNodes[i]; node != null; node = node.Parent)
            {
                Guid id = GetId(node.Id);
                if (id != Guid.Empty)
                {
                    Select(id, reveal: false);
                    break;
                }
            }

            break;
        }
    }

    public void Reveal(MGInspector? inspector, bool scrollToGroup = false)
    {
        if (inspector == null || FindPath(SelectedId) is not string path)
        {
            return;
        }

        var ancestors = new Stack<InspectorNode>();
        InspectorNode? target = null;
        for (string? ancestor = path; ancestor != null; ancestor = Parent(ancestor))
        {
            if (inspector.Tree.TryFind(ancestor, out var node))
            {
                target ??= node;
                ancestors.Push(node);
            }
        }

        if (target == null)
        {
            return;
        }

        while (ancestors.TryPop(out var node))
        {
            inspector.SetExpanded(node, true);
        }

        if (!scrollToGroup)
        {
            return;
        }

        if (inspector.IsFiltering && !inspector.VisibleNodes.Contains(target))
        {
            inspector.SearchBox.Text = string.Empty;
            inspector.SearchText = string.Empty;
        }

        CancelScroll();
        if (inspector.ScrollViewer.IsLayoutValid)
        {
            ScrollToGroup(inspector, target);
        }
        else
        {
            _pendingScroll = inspector;
            inspector.ScrollViewer.OnLayoutUpdated += OnScrollLayoutUpdated;
        }
    }

    private void OnScrollLayoutUpdated(object? sender, EventArgs args)
    {
        var inspector = _pendingScroll!;
        CancelScroll();
        for (string? path = FindPath(SelectedId); path != null; path = Parent(path))
        {
            if (inspector.Tree.TryFind(path, out var node))
            {
                ScrollToGroup(inspector, node);
                break;
            }
        }
    }

    private void CancelScroll()
    {
        if (_pendingScroll != null)
        {
            _pendingScroll.ScrollViewer.OnLayoutUpdated -= OnScrollLayoutUpdated;
            _pendingScroll = null;
        }
    }

    private static void ScrollToGroup(MGInspector inspector, InspectorNode target)
    {
        var scroll = inspector.ScrollViewer;
        if (scroll.Content is not MGStackPanel rows || scroll.ContentViewport.Height <= 0)
        {
            return;
        }

        for (int index = 0; index < inspector.VisibleNodes.Count && index < rows.Children.Count; index++)
        {
            if (ReferenceEquals(inspector.VisibleNodes[index], target))
            {
                float offset = Math.Clamp(rows.Children[index].LayoutBounds.Top - rows.LayoutBounds.Top, 0, scroll.MaxVerticalOffset);
                scroll.ScrollTo(null, offset, scroll.ScrollAnimationDuration, scroll.ScrollAnimationEasing);
                return;
            }
        }
    }

    public void RemoveBranch(string path)
    {
        foreach (string child in _ids.Keys.Where(key => IsBranch(key, path)).ToArray())
        {
            _ids.Remove(child);
        }
    }

    public void Insert(string prefix, int count, int index)
    {
        for (int from = count - 1; from >= index; from--)
        {
            PutBranch(TakeBranch(prefix + from), prefix + (from + 1));
        }
    }

    public void Remove(string prefix, int count, int index)
    {
        RemoveBranch(prefix + index);
        for (int from = index + 1; from < count; from++)
        {
            PutBranch(TakeBranch(prefix + from), prefix + (from - 1));
        }
    }

    public void Move(string prefix, int from, int to)
    {
        if (from == to)
        {
            return;
        }

        var moved = TakeBranch(prefix + from);
        int step = from < to ? 1 : -1;
        for (int index = from; index != to; index += step)
        {
            PutBranch(TakeBranch(prefix + (index + step)), prefix + index);
        }

        PutBranch(moved, prefix + to);
    }

    private Dictionary<string, Guid> TakeBranch(string path)
    {
        var branch = new Dictionary<string, Guid>(StringComparer.Ordinal);
        foreach (string child in _ids.Keys.Where(key => IsBranch(key, path)).ToArray())
        {
            branch.Add(child[path.Length..], _ids[child]);
            _ids.Remove(child);
        }

        return branch;
    }

    private void PutBranch(Dictionary<string, Guid> branch, string path)
    {
        foreach (var (suffix, id) in branch)
        {
            _ids.Add(path + suffix, id);
        }
    }

    private string? FindPath(Guid id)
        => id == Guid.Empty ? null : _ids.FirstOrDefault(entry => entry.Value == id).Key;

    private static bool IsBranch(string key, string path)
        => string.Equals(key, path, StringComparison.Ordinal) || key.StartsWith(path + "/", StringComparison.Ordinal);

    private static string? Parent(string path)
    {
        int separator = path.LastIndexOf('/');
        return separator < 0 ? null : path[..separator];
    }
}
