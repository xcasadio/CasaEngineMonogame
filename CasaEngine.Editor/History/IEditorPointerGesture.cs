namespace CasaEngine.Editor.History;

/// <summary>An interactive edit held by the pointer, which a remote command that changes something cancels (ADR-0434).</summary>
internal interface IEditorPointerGesture : IEditorInteractiveEdit
{
}
