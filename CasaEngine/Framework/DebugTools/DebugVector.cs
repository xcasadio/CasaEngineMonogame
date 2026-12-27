using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.DebugTools;

/// <summary>Three finite numbers.</summary>
public sealed class DebugVector : DebugTool
{
    public DebugVector(string id, string title, string category, string help, Func<Vector3> read, Action<Vector3> write)
        : base(id, title, category, help)
    {
        Read = read ?? throw new ArgumentNullException(nameof(read));
        Write = write ?? throw new ArgumentNullException(nameof(write));
    }

    public override DebugToolKind Kind => DebugToolKind.Vector;

    internal Func<Vector3> Read { get; }

    internal Action<Vector3> Write { get; }
}
