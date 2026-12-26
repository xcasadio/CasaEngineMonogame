using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.DebugTools.Internal;

namespace CasaEngine.Remote;

/// <summary>
/// The remote access of a game run alone (ADR-0504): off unless the environment asks for it, and then the debug tools are on
/// too. While the game keeps them off, every command is refused but the status and those of the protocol. Commands run on the game thread at the start of each update. Disposing it stops the pipe and removes the discovery
/// record.
/// </summary>
internal sealed class GameRemoteHost : IRemoteReportSource, IDisposable
{
    public const string EnvironmentVariable = "CASAENGINE_DEBUG_REMOTE";

    private readonly CasaEngineGame _game;
    private readonly string _pictureDirectory;
    private readonly List<GamePicture> _pictures = new();

    private GameRemoteHost(CasaEngineGame game, string projectFile, string discoveryDirectory, string pictureDirectory)
    {
        _game = game;
        _pictureDirectory = pictureDirectory ?? DebugOutputFolder.Path;
        Access = new RemoteAccess(
            RemoteDiscovery.GameKind,
            () => typeof(CasaEngineGame).Assembly.GetName().Version?.ToString() ?? string.Empty,
            () => projectFile,
            discoveryDirectory);
        Access.Dispatcher.Refusal = Refusal;
        RemoteDebugCommands.Register(Access.Registry, this);
        RemoteGameCommands.Register(Access.Registry, this);
        RemoteEntityCommands.Register(Access.Registry, () => game.GameManager.CurrentWorld, () => null, refusesUnknownArguments: true);
        RemoteReportCommands.Register(Access.Registry, this, () => _pictureDirectory);
        RemoteCompareCommands.Register(
            Access.Registry, () => DebugOutputFolder.NewFile(_pictureDirectory, "difference", DateTime.Now, ".png") + ".png");
    }

    public RemoteAccess Access { get; }

    public DebugToolRegistry DebugTools => _game.DebugTools;

    public CasaEngineGame? Game => _game;

    public Func<string?> RequestPicture(string file)
    {
        var picture = GamePicture.To(file);
        _pictures.Add(picture);
        return () => picture.IsDone ? picture.Error ?? string.Empty : null;
    }

    public RemoteLogPage ReadLogs(int maxEntries) => Logs.Read(null, maxEntries);

    /// <summary>The log of the game since the access opened.</summary>
    public DebugLogBuffer Logs { get; } = new();

    /// <summary>A picture of the back buffer, taken at the end of the next draw, with or without what the tools draw.</summary>
    public GamePicture RequestCapture(bool withTools)
    {
        var picture = new GamePicture(withTools, _pictureDirectory);
        _pictures.Add(picture);
        return picture;
    }

    /// <summary>
    /// Null when <see cref="EnvironmentVariable"/> is not 1, when the build has no debug tools, or when the pipe cannot be
    /// opened; the log then says why.
    /// </summary>
    public static GameRemoteHost? OpenIfAsked(
        CasaEngineGame game,
        string projectFile,
        Func<string, string?>? readVariable = null,
        string? discoveryDirectory = null,
        bool refuseWhenElevated = true,
        string? pictureDirectory = null)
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

        var host = new GameRemoteHost(game, projectFile, discoveryDirectory!, pictureDirectory!);
        // Before the start, so that the log of the access itself is read too.
        CasaEngine.Core.Logging.Logs.AddLogger(host.Logs);
        if (!host.Access.Start(refuseWhenElevated))
        {
            CasaEngine.Core.Logging.Logs.RemoveLogger(host.Logs);
            host.Access.Dispose();
            return null;
        }

        game.PumpRemoteAccess = host.Access.Pump;
        game.RemoteFrameDrawn = host.TakePictures;
        return host;
    }

    public void Dispose()
    {
        _game.PumpRemoteAccess = null;
        _game.RemoteFrameDrawn = null;
        Access.Dispose();
        CasaEngine.Core.Logging.Logs.RemoveLogger(Logs);
    }

    // Refused unless named here: a command added later is refused too.
    private RemoteError? Refusal(RemoteCommand command)
        => _game.DebugTools.IsEnabled
           || command.Name is RemoteProtocol.HelloMethod or RemoteProtocol.ListCommandsMethod or RemoteGameCommands.StatusMethod
            ? null
            : RemoteError.Refused(RemoteErrorReasons.Failed, "The debug tools are off.");

    // Allocates nothing while no picture is asked for.
    private void TakePictures(bool withTools)
    {
        // Their commands were refused when the tools went off.
        if (!_game.DebugTools.IsEnabled)
        {
            _pictures.Clear();
        }

        for (int i = _pictures.Count - 1; i >= 0; i--)
        {
            if (_pictures[i].WithTools == withTools)
            {
                _pictures[i].Take(_game.GraphicsDevice);
                _pictures.RemoveAt(i);
            }
        }
    }
}
