namespace CasaEngine.Framework.UI;

/// <summary>
/// What the screens with <c>remember_state</c> find again when they open once more during the same run of the game
/// (ADR-0397), by the id of their asset. Never written to disk.
/// </summary>
internal sealed class ScreenMemory
{
    private readonly Dictionary<Guid, Entry> _entries = new();

    /// <summary>What the screen left, or null when it was never closed.</summary>
    public Entry Find(Guid screenId) => _entries.GetValueOrDefault(screenId);

    public void Keep(Guid screenId, Entry entry) => _entries[screenId] = entry;

    public void Clear() => _entries.Clear();

    /// <param name="Focus">Name of the element that held the focus, or null.</param>
    /// <param name="States">The value of each state of the screen, by its name.</param>
    internal sealed record Entry(string Focus, IReadOnlyDictionary<string, string> States);
}
