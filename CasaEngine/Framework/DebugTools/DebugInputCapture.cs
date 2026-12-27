namespace CasaEngine.Framework.DebugTools;

/// <summary>What the debug tools take from the game: it then sees them at rest (ADR-0486).</summary>
[Flags]
internal enum DebugInputCapture
{
    None = 0,
    Keyboard = 1,
    Mouse = 2,
}
