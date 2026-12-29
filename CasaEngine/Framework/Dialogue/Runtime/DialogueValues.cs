namespace CasaEngine.Framework.Dialogue.Runtime;

/// <summary>
/// The named numbers a dialogue line shows with <c>[value=name/]</c> and reads again at each update (ADR-0547). The game sets
/// them when it likes; a value that a line reads and nobody set shows its name.
/// </summary>
public sealed class DialogueValues
{
    private readonly Dictionary<string, double> _values = new(StringComparer.Ordinal);

    /// <summary>Sets the value of <paramref name="name"/>. Allocation-free once the name is known.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is not finite.</exception>
    public void Set(string name, double value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, $"The dialogue value '{name}' must be a finite number.");
        }

        _values[name] = value;
    }

    /// <summary>Forgets <paramref name="name"/>; false when it had no value.</summary>
    public bool Remove(string name) => _values.Remove(name);

    /// <summary>The value of <paramref name="name"/>; false when it has none.</summary>
    public bool TryGet(string name, out double value) => _values.TryGetValue(name, out value);

    /// <summary>Forgets every name.</summary>
    internal void Clear() => _values.Clear();
}
