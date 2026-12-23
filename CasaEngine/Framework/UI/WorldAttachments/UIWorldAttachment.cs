namespace CasaEngine.Framework.UI;

/// <summary>
/// An attachment made by <see cref="XamlUIScreenBase.AttachToWorld"/> (ADR-0399). It is a value: keeping it holds no entity, and
/// it can be dropped, the screen ending its attachments when it leaves its stack.
/// </summary>
public readonly struct UIWorldAttachment
{
    private readonly UIWorldAttachmentSlot _slot;
    private readonly int _generation;

    internal UIWorldAttachment(UIWorldAttachmentSlot slot)
    {
        _slot = slot;
        _generation = slot.Generation;
    }

    /// <summary>
    /// False once the attachment has ended: detached, replaced on its element, its target lost with <c>hide</c>, or its screen off
    /// the stack. Always false for a default value.
    /// </summary>
    public bool IsAttached => _slot is { IsAttached: true } && _slot.Generation == _generation;

    /// <summary>Hides the element and lets go of the entity. Does nothing when the attachment has already ended.</summary>
    public void Detach()
    {
        if (IsAttached)
        {
            _slot.End();
        }
    }
}
