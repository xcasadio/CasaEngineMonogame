using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Naming;

namespace CasaEngine.EditorServices.ScreenEditor.Commands;

/// <summary>
/// Deep-clones a node and inserts the clone as the next sibling.
/// If the node is the document root, both it and the clone are wrapped in a new StackPanel.
/// A <c>Window</c> root is not duplicated: see <see cref="CanDuplicate"/>.
/// </summary>
public sealed class DuplicateNodeCommand : IUIScreenCommand
{
    private readonly UIScreenDocument _document;
    private readonly DocumentNodeId _sourceId;

    private UIScreenNode? _clone;
    private UIScreenNode? _originalRoot; // non-null only in the root-wrap code path
    private UIScreenNode? _wrapper;      // kept so a redo puts the same container back

    public DuplicateNodeCommand(UIScreenDocument document, DocumentNodeId sourceId)
    {
        ArgumentNullException.ThrowIfNull(document);
        _document = document;
        _sourceId = sourceId;
    }

    public string Description => "Duplicate node";

    /// <summary>The cloned node, available after <see cref="Execute"/>.</summary>
    public UIScreenNode? CreatedNode => _clone;

    /// <summary>
    /// Whether the node can be duplicated. A <c>Window</c> at the document root cannot: the root and its copy
    /// would be wrapped in a StackPanel that becomes the root, and the screen loader only accepts a
    /// <c>Window</c> root.
    /// </summary>
    public static bool CanDuplicate(UIScreenDocument document, DocumentNodeId nodeId)
    {
        ArgumentNullException.ThrowIfNull(document);
        var node = document.FindNode(nodeId);
        return node != null && !IsWindowRoot(node);
    }

    public void Execute()
    {
        var source = _document.FindNode(_sourceId);
        if (source == null || IsWindowRoot(source)) return;

        // Created once: a redo puts back the same nodes, which the later commands of the history hold.
        IReadOnlySet<string>? cloneNames = null;
        if (_clone == null)
        {
            _clone = source.DeepClone();
            cloneNames = UIScreenNodeNames.AssignUniqueNames(_document, _clone);
        }

        if (source.Parent is { } parent)
        {
            // Insert clone right after source
            var idx = IndexOf(parent, source);
            InsertAt(parent, _clone, idx + 1);
        }
        else
        {
            // Source is the document root — wrap in a new StackPanel
            _originalRoot = source;
            // Named before SetRoot: afterwards the document no longer holds the names of the original tree.
            _wrapper ??= new UIScreenNode("StackPanel")
            {
                Name = UIScreenNodeNames.CreateDefaultName(_document, "StackPanel", cloneNames),
            };
            _document.SetRoot(_wrapper);
            _wrapper.AddChild(source);
            _wrapper.AddChild(_clone);
        }
    }

    public void Undo()
    {
        if (_clone == null) return;

        if (_originalRoot != null)
        {
            _document.SetRoot(_originalRoot);
        }
        else
        {
            _clone.DetachFromParent();
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    //  Helpers  (mirror of RemoveNodeCommand.InsertAt)
    // ─────────────────────────────────────────────────────────────────────

    private static bool IsWindowRoot(UIScreenNode node)
        => node.Parent == null && string.Equals(node.ControlType, "Window", StringComparison.Ordinal);

    private static int IndexOf(UIScreenNode parent, UIScreenNode child)
    {
        for (int i = 0; i < parent.Children.Count; i++)
        {
            if (ReferenceEquals(parent.Children[i], child)) return i;
        }

        return parent.Children.Count - 1;
    }

    private static void InsertAt(UIScreenNode parent, UIScreenNode child, int index)
    {
        var count = parent.Children.Count;
        if (index >= count)
        {
            parent.AddChild(child);
            return;
        }

        var tail = new UIScreenNode[count - index];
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
