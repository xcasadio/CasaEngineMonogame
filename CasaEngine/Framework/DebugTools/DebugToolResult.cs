namespace CasaEngine.Framework.DebugTools;

/// <summary>What became of a write: <see cref="Error"/> says why it was refused, or null.</summary>
public readonly record struct DebugToolResult(bool Succeeded, string Error)
{
    internal static DebugToolResult Success => new(true, null);

    internal static DebugToolResult Failure(string error) => new(false, error);
}
