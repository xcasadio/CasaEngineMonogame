namespace CasaEngine.Framework.DebugTools;

/// <summary>A switch.</summary>
public sealed class DebugToggle : DebugTool
{
    public DebugToggle(string id, string title, string category, string help, Func<bool> read, Action<bool> write)
        : base(id, title, category, help)
    {
        Read = read ?? throw new ArgumentNullException(nameof(read));
        Write = write ?? throw new ArgumentNullException(nameof(write));
    }

    public override DebugToolKind Kind => DebugToolKind.Toggle;

    internal Func<bool> Read { get; }

    internal Action<bool> Write { get; }
}
