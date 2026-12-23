namespace CasaEngine.Framework.UI;

/// <summary>
/// What the screens with <c>remember_state</c> find again when they open once more during the same run of the game
/// (ADR-0397), by the id of their asset and the values of their parameters (ADR-0413). Never written to disk.
/// </summary>
internal sealed class ScreenMemory
{
    private readonly Dictionary<(Guid ScreenId, string ParameterValues), Entry> _entries = new();

    /// <summary>What the screen left, or null when it was never closed with these values.</summary>
    /// <param name="screenId">The id of the asset.</param>
    /// <param name="parameterValues"><see cref="ScreenParameters.MemoryKey"/> of the screen; empty for one without parameters.</param>
    public Entry Find(Guid screenId, string parameterValues = "") => _entries.GetValueOrDefault((screenId, parameterValues));

    public void Keep(Guid screenId, Entry entry, string parameterValues = "") => _entries[(screenId, parameterValues)] = entry;

    public void Clear() => _entries.Clear();

    /// <param name="Focus">Name of the element that held the focus, or null.</param>
    /// <param name="States">The value of each state of the screen, by its name.</param>
    internal sealed record Entry(string Focus, IReadOnlyDictionary<string, string> States);
}
