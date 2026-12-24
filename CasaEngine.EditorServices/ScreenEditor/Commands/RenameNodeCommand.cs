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

    // Captured during Execute for Undo: whether the attachment of the node took the new name.
    private bool _renamedAttachment;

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
        _renamedAttachment = attached != null && _newName != null;
        if (_renamedAttachment)
        {
            Rename(attached!.Element, _newName!);
        }
    }

    public void Undo()
    {
        _node.Name = _previousName;
        if (_renamedAttachment)
        {
            Rename(_newName!, _previousName!);
        }
    }

    private void Rename(string from, string to)
        => _document!.SetWorldAttachments(_document.WorldAttachments.Select(attachment =>
        {
            if (attachment.Element != from)
            {
                return attachment;
            }

            var renamed = attachment.Clone();
            renamed.Element = to;
            return renamed;
        }));
}