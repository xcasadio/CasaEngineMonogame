using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.Framework.UI.MGUI;

namespace CasaEngine.EditorServices.ScreenEditor.Commands;

/// <summary>
/// Reversible command that renames a <see cref="UIScreenNode"/>. The attachment to the world of the node
/// (<see cref="UIScreenDocument.WorldAttachments"/>) follows the new name.
/// </summary>
public sealed class RenameNodeCommand : IUIScreenCommand
{
    private readonly UIScreenNode _node;
    private readonly string? _newName;
    private readonly string? _previousName;
    private readonly UIScreenDocument? _document;

    // Captured during Execute for Undo; null when the node is not attached.
    private IReadOnlyList<UIScreenWorldAttachmentData>? _previousAttachments;

    public string Description { get; }

    /// <param name="node">The node to rename.</param>
    /// <param name="newName">Its new name, or null for none.</param>
    /// <param name="document">The document of the node, whose attachments follow the name; null when it has none to follow.</param>
    public RenameNodeCommand(UIScreenNode node, string? newName, UIScreenDocument? document = null)
    {
        ArgumentNullException.ThrowIfNull(node);

        _node = node;
        _document = document;
        _newName = string.IsNullOrWhiteSpace(newName) ? null : newName.Trim();
        _previousName = node.Name;
        Description = $"Rename '{node.ControlType}'";
    }

    public void Execute()
    {
        // Found before the name changes: it is what the attachment knows the node by.
        var attached = _document?.FindWorldAttachment(_node);
        _node.Name = _newName;
        _previousAttachments = null;
        if (attached != null && _newName != null)
        {
            _previousAttachments = _document!.WorldAttachments;
            var renamed = attached.Clone();
            renamed.Element = _newName;
            _document.SetWorldAttachments(_previousAttachments.Select(attachment => ReferenceEquals(attachment, attached) ? renamed : attachment));
        }
    }

    public void Undo()
    {
        _node.Name = _previousName;
        if (_previousAttachments != null)
        {
            _document!.SetWorldAttachments(_previousAttachments);
        }
    }
}