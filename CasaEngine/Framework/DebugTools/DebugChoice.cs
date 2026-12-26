namespace CasaEngine.Framework.DebugTools;

/// <summary>One option of a fixed list; the value is its index.</summary>
public sealed class DebugChoice : DebugTool
{
    public DebugChoice(string id, string title, string category, string help, IReadOnlyList<string> options,
        Func<int> read, Action<int> write)
        : base(id, title, category, help)
    {
        ArgumentNullException.ThrowIfNull(options);
        Options = [.. options];
        Read = read ?? throw new ArgumentNullException(nameof(read));
        Write = write ?? throw new ArgumentNullException(nameof(write));
    }

    public override DebugToolKind Kind => DebugToolKind.Choice;

    public IReadOnlyList<string> Options { get; }

    internal Func<int> Read { get; }

    internal Action<int> Write { get; }

    internal override string Validate()
        => base.Validate()
           ?? (Options.Count > 0 && !Options.Any(string.IsNullOrWhiteSpace)
               && Options.Distinct(StringComparer.Ordinal).Count() == Options.Count
               ? null
               : "The options must be at least one, not blank and all different.");
}
