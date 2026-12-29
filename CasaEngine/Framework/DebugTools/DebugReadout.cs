namespace CasaEngine.Framework.DebugTools;

/// <summary>A text that is only read, on demand only: it may allocate.</summary>
public sealed class DebugReadout : DebugTool
{
    public DebugReadout(string id, string title, string category, string help, Func<string> read)
        : base(id, title, category, help)
    {
        Read = read ?? throw new ArgumentNullException(nameof(read));
    }

    public override DebugToolKind Kind => DebugToolKind.Readout;

    internal Func<string> Read { get; }
}
