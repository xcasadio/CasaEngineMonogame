using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;

namespace CasaEngine.Remote;

/// <summary>
/// The remote access of a game run alone (ADR-0504): off unless the environment asks for it, and then the debug tools are on
/// too. Commands run on the game thread at the start of each update. Disposing it stops the pipe and removes the discovery
/// record.
/// </summary>
internal sealed class GameRemoteHost : IDebugRemoteHost, IDisposable
{
    public const string EnvironmentVariable = "CASAENGINE_DEBUG_REMOTE";

    private readonly CasaEngineGame _game;

    private GameRemoteHost(CasaEngineGame game, string projectFile, string discoveryDirectory)
    {
        _game = game;
        Access = new RemoteAccess(
            RemoteDiscovery.GameKind,
            () => typeof(CasaEngineGame).Assembly.GetName().Version?.ToString() ?? string.Empty,
            () => projectFile,
            discoveryDirectory);
        RemoteDebugCommands.Register(Access.Registry, this);
    }

    public RemoteAccess Access { get; }

    public DebugToolRegistry DebugTools => _game.DebugTools;

    /// <summary>
    /// Null when <see cref="EnvironmentVariable"/> is not 1, when the build has no debug tools, or when the pipe cannot be
    /// opened; the log then says why.
    /// </summary>
    public static GameRemoteHost? OpenIfAsked(
        CasaEngineGame game,
        string projectFile,
        Func<string, string?>? readVariable = null,
        string? discoveryDirectory = null,
        bool refuseWhenElevated = true)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(projectFile);
        if ((readVariable ?? Environment.GetEnvironmentVariable)(EnvironmentVariable) != "1")
        {
            return null;
        }

        game.DebugTools.IsEnabled = true;
        if (!game.DebugTools.IsEnabled)
        {
            return null;
        }

        var host = new GameRemoteHost(game, projectFile, discoveryDirectory!);
        if (!host.Access.Start(refuseWhenElevated))
        {
            host.Access.Dispose();
            return null;
        }

        game.PumpRemoteAccess = host.Access.Pump;
        return host;
    }

    public void Dispose()
    {
        _game.PumpRemoteAccess = null;
        Access.Dispose();
    }
}
