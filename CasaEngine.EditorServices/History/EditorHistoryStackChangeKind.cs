namespace CasaEngine.EditorServices.History;

public enum EditorHistoryStackChangeKind
{
    Executed,
    Undone,
    Redone,
    Cleared,
    Forgotten,
}