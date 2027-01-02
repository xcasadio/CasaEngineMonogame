#nullable enable
namespace CasaEngine.EditorServices.ViewportHandles;

/// <summary>
/// The complete, immutable content edited by a <see cref="IViewportHandleContent"/>. It refers to the edited asset or
/// component, never to the handles nor to the viewport: the editor history keeps it after the target is gone.
/// </summary>
public interface IViewportHandleState
{
    /// <summary>True when both states hold the same content, bit for bit.</summary>
    bool ContentEquals(IViewportHandleState other);

    /// <summary>
    /// Puts the content back, bit for bit. During an open edit, the edit stays open until its end; outside an edit, this is one
    /// complete and committed change.
    /// </summary>
    void Restore();
}
