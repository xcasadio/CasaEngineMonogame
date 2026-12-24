using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.Framework.UI.MGUI;

namespace CasaEngine.EditorServices.ScreenEditor.Commands;

/// <summary>
/// Reversible command that removes a <see cref="UIScreenNode"/> from the document, with the attachments to the world of the node and
/// of what it holds (<see cref="UIScreenDocument.WorldAttachments"/>).
/// </summary>
public sealed class RemoveNodeCommand : IUIScreenCommand
{
    private readonly UIScreenDocument _document;
    private readonly UIScreenNode _node;

    // Captured during Execute for Undo
    private UIScreenNode? _originalParent;
    private int _originalIndex;
    private bool _wasRoot;
    private (int Index, UIScreenWorldAttachmentData Attachment)[] _removedAttachments = [];

    public string Description => $"Delete {_node.ControlType}";

    /// <summary>The attachments to the world that <see cref="Execute"/> removed: what a cut keeps for its paste.</summary>
    public IReadOnlyList<UIScreenWorldAttachmentData> RemovedAttachments
        => _removedAttachments.Select(entry => entry.Attachment.Clone()).ToArray();

    public RemoveNodeCommand(UIScreenDocument document, UIScreenNode node)
    {
        _document = document;
        _node     = node;
    }

    /// <summary>
    /// Whether the node can be removed. The root cannot: a document without a root has nothing to preview or save.
    /// </summary>
    public static bool CanRemove(UIScreenDocument document, UIScreenNode node)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(node);
        return !ReferenceEquals(document.Root, node);
    }

    public void Execute()
    {
        _originalParent = _node.Parent;
        _wasRoot = ReferenceEquals(_document.Root, _node);
        RemoveAttachments();

        if (_wasRoot)
        {
            _originalIndex = -1;
            _document.ClearRoot();
        }
        else if (_originalParent != null)
        {
            _originalIndex = IndexOf(_originalParent, _node);
            _originalParent.RemoveChild(_node);
        }
    }

    public void Undo()
    {
        foreach (var group in _removedAttachments.GroupBy(entry => entry.Attachment.Element))
        {
            _document.RestoreWorldAttachments(group.Key, group);
        }

        if (_wasRoot)
        {
            _document.SetRoot(_node);
        }
        else if (_originalParent != null)
        {
            // Re-insert at original position if possible; if the parent's children shifted
            // due to other edits, this does a best-effort append.
            if (_originalIndex >= 0 && _originalIndex < _originalParent.Children.Count)
            {
                // UIScreenNode doesn't have InsertChild; use RemoveThenReAdd via helper
                InsertAt(_originalParent, _node, _originalIndex);
            }
            else
            {
                _originalParent.AddChild(_node);
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Helpers
    // ─────────────────────────────────────────────────────────────────────

    /// <summary>Runs before the node leaves the document: the names are those of its nodes.</summary>
    private void RemoveAttachments()
    {
        var removed = new List<(int Index, UIScreenWorldAttachmentData Attachment)>();
        var kept = new List<UIScreenWorldAttachmentData>();
        foreach (var attachment in _document.WorldAttachments)
        {
            if (IsInsideNode(_document.FindFirstNamed(attachment.Element)))
            {
                removed.Add((kept.Count + removed.Count, attachment));
            }
            else
            {
                kept.Add(attachment);
            }
        }

        _removedAttachments = removed.ToArray();
        if (removed.Count > 0)
        {
            _document.SetWorldAttachments(kept);
        }
    }

    private bool IsInsideNode(UIScreenNode? node)
    {
        for (; node != null; node = node.Parent)
        {
            if (ReferenceEquals(node, _node))
            {
                return true;
            }
        }

        return false;
    }

    private static int IndexOf(UIScreenNode parent, UIScreenNode child)
    {
        for (int i = 0; i < parent.Children.Count; i++)
        {
            if (ReferenceEquals(parent.Children[i], child))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Inserts <paramref name="child"/> at <paramref name="index"/> by detaching all
    /// existing children beyond that index, re-inserting the target, then re-attaching.
    /// </summary>
    private static void InsertAt(UIScreenNode parent, UIScreenNode child, int index)
    {
        var tail = new UIScreenNode[parent.Children.Count - index];
        for (int i = 0; i < tail.Length; i++)
        {
            tail[i] = parent.Children[index];
            parent.RemoveChild(tail[i]);
        }

        parent.AddChild(child);

        foreach (var item in tail)
        {
            parent.AddChild(item);
        }
    }
}
