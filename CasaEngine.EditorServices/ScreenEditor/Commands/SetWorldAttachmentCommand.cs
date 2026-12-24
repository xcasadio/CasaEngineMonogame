using CasaEngine.EditorServices.ScreenEditor.DocumentModel;
using CasaEngine.Framework.UI.MGUI;

namespace CasaEngine.EditorServices.ScreenEditor.Commands;

/// <summary>
/// Reversible command that adds, changes or removes the attachment to the world of an element (<c>world_attachments</c>, ADR-0435).
/// </summary>
public sealed class SetWorldAttachmentCommand : IUIScreenCommand
{
    private readonly UIScreenDocument _document;
    private readonly string _elementName;
    private readonly UIScreenWorldAttachmentData? _attachment;

    // Captured during Execute for Undo
    private (int Index, UIScreenWorldAttachmentData Attachment)[] _previous = [];

    public string Description { get; }

    /// <param name="document">The document that holds the attachments.</param>
    /// <param name="elementName">Name of the element.</param>
    /// <param name="attachment">The new attachment of the element, or null to remove the one it has.</param>
    /// <param name="description">Label of the entry in the history.</param>
    public SetWorldAttachmentCommand(UIScreenDocument document, string elementName, UIScreenWorldAttachmentData? attachment, string description)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(elementName);

        _document = document;
        _elementName = elementName;
        _attachment = attachment?.Clone();
        if (_attachment != null)
        {
            _attachment.Element = elementName;
        }

        Description = description;
    }

    public void Execute()
    {
        _previous = _document.FindWorldAttachmentsOf(_elementName);
        var attachments = _document.WorldAttachments.ToList();
        int index = attachments.FindIndex(attachment => attachment.Element == _elementName);
        if (_attachment == null)
        {
            attachments.RemoveAll(attachment => attachment.Element == _elementName);
        }
        else if (index >= 0)
        {
            attachments[index] = _attachment;
        }
        else
        {
            attachments.Add(_attachment);
        }

        _document.SetWorldAttachments(attachments);
    }

    public void Undo() => _document.RestoreWorldAttachments(_elementName, _previous);
}
