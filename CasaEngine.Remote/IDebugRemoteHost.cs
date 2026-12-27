using CasaEngine.Framework.DebugTools;

namespace CasaEngine.Remote;

/// <summary>What the shared commands read from the program that serves them: the editor or a running game.</summary>
internal interface IDebugRemoteHost
{
    /// <summary>The debug tools of the game; null while there is none.</summary>
    DebugToolRegistry DebugTools { get; }
}
