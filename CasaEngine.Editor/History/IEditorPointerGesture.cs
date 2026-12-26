namespace CasaEngine.Editor.History;

/// <summary>
/// An interactive edit held by the pointer, which a remote command that changes something cancels and a refused one leaves
/// going (ADR-0441).
/// </summary>
internal interface IEditorPointerGesture : IEditorInteractiveEdit
{
    /// <summary>Puts the content of before the edit back and leaves the edit open.</summary>
    void Suspend();

    /// <summary>Puts back what <see cref="Suspend"/> took away.</summary>
    void Resume();
}
