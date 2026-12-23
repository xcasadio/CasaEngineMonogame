using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.EditorServices.ScreenEditor.Factory;
using CasaEngine.EditorServices.ScreenEditor.Toolbox;

namespace CasaEngine.EditorServices.ScreenEditor.Commands;

/// <summary>
/// Reversible command that creates a <see cref="UIScreenNode"/> from a
/// <see cref="UIControlRegistryEntry"/> and inserts it into the document.
/// </summary>
public sealed class AddNodeCommand : IUIScreenCommand
{
    private readonly UIScreenDocument _document;
    private readonly UIControlRegistryEntry _entry;
    private readonly UIScreenNode? _requestedParent;

    // Filled in during Execute to support Undo and to return to caller
    private UIScreenNode? _addedNode;
    private UIScreenNode? _actualParent;
    // For the "wrap root" fallback: original root before wrapping
    private UIScreenNode? _originalRoot;
    private UIScreenNode? _wrapper;

    public string Description => $"Add {_entry.DisplayName}";

    /// <summary>The node created by the first <see cref="Execute"/>; a redo puts the same node back.</summary>
    public UIScreenNode? CreatedNode => _addedNode;

    public AddNodeCommand(
        UIScreenDocument document,
        UIControlRegistryEntry entry,
        UIScreenNode? requestedParent)
    {
        _document        = document;
        _entry           = entry;
        _requestedParent = requestedParent;
    }

    /// <summary>
    /// Whether a control can be added. Without a selected node it goes into the root, so a root that cannot
    /// have children refuses it.
    /// </summary>
    public static bool CanAdd(UIScreenDocument document, UIScreenNode? requestedParent)
    {
        ArgumentNullException.ThrowIfNull(document);
        return requestedParent != null || document.Root == null || UIScreenNodeFactory.CanHaveChildren(document.Root);
    }

    public void Execute()
    {
        // Redo: put back the same nodes, which the later commands of the history hold.
        if (_addedNode != null)
        {
            Reinsert(_addedNode);
            return;
        }

        // Snapshot state before insertion for Undo
        _originalRoot = _document.Root;

        _addedNode    = UIScreenNodeFactory.Create(_document, _entry, _requestedParent);
        _actualParent = _addedNode.Parent;

        // A new root above the previous one is the wrapper of a leaf root.
        if (_originalRoot != null && !ReferenceEquals(_document.Root, _originalRoot))
        {
            _wrapper = _document.Root;
        }
    }

    private void Reinsert(UIScreenNode node)
    {
        if (_wrapper != null)
        {
            _document.SetRoot(_wrapper);
            _wrapper.AddChild(_originalRoot!);
            _wrapper.AddChild(node);
        }
        else if (_actualParent != null)
        {
            _actualParent.AddChild(node);
        }
        else
        {
            _document.SetRoot(node);
        }
    }

    public void Undo()
    {
        if (_addedNode == null)
        {
            return;
        }

        if (_wrapper != null)
        {
            // Restore the original root by unwrapping
            _document.SetRoot(_originalRoot!);
        }
        else if (_actualParent != null)
        {
            _actualParent.RemoveChild(_addedNode);
        }
        else
        {
            // Node was set as root (empty document case)
            _document.ClearRoot();
        }
    }
}
