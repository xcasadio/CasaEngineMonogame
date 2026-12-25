using System.Diagnostics;
using System.Security.Principal;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Remote.Protocol;

namespace CasaEngine.Remote;

/// <summary>
/// The remote access of one program (ADR-0504): the command registry, the game-thread dispatcher and, while started, the
/// pipe server and its discovery file. Off until <see cref="Start"/>. The host registers its commands before that.
/// </summary>
internal sealed class RemoteAccess : IDisposable
{
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan AnswerTimeout = TimeSpan.FromMinutes(5);

    private readonly string _hostName;
    private readonly Func<string> _version;
    private readonly Func<string> _projectPath;
    private readonly string _discoveryDirectory;
    private RemoteServer _server;
    private bool _stopReported;
    private string _token;

    /// <param name="hostName"><see cref="RemoteDiscovery.EditorKind"/> or <see cref="RemoteDiscovery.GameKind"/>: also the word of the messages.</param>
    /// <param name="version">Version of the program, given in the handshake.</param>
    /// <param name="projectPath">The open project file, written in the discovery file.</param>
    public RemoteAccess(
        string hostName,
        Func<string> version,
        Func<string> projectPath,
        string discoveryDirectory = null,
        Func<double> clockSeconds = null,
        IRemoteCommandGuard guard = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostName);
        ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(projectPath);
        _hostName = hostName;
        _version = version;
        _projectPath = projectPath;
        _discoveryDirectory = discoveryDirectory ?? RemoteDiscovery.DefaultDirectory;
        Registry = new RemoteCommandRegistry();
        Dispatcher = new RemoteDispatcher(Registry, clockSeconds, guard: guard);
        RegisterProtocolCommands();
    }

    public RemoteCommandRegistry Registry { get; }

    public RemoteDispatcher Dispatcher { get; }

    /// <summary>
    /// Game thread: runs a registered command at once with the arguments a pipe client would send; a C# method only, never
    /// a command, so no pipe client reaches it. Works whether or not the pipe server runs. A deferred command is refused.
    /// </summary>
    public RemoteResponse Invoke(string method, object parameters = null)
    {
        var call = new RemoteCall(new RemoteRequest
        {
            Id = 0,
            Method = method,
            Params = parameters == null ? null : RemoteMessageCodec.ToElement(parameters),
        });
        Dispatcher.ExecuteNow(call);
        if (!call.IsCompleted)
        {
            call.Fail(RemoteError.Refused(RemoteErrorReasons.Failed, $"'{method}' does not answer at once: the automation executor runs immediate commands only."));
        }

        return call.Completion.Result;
    }

    /// <summary>True while the pipe server accepts clients; false again if its loop stopped on an error.</summary>
    public bool IsRunning => _server?.IsRunning == true;

    public string PipeName => _server?.PipeName;

    /// <summary>Raised after <see cref="Start"/> or <see cref="Stop"/> changed <see cref="IsRunning"/>.</summary>
    public event Action RunningChanged;

    /// <summary>True when the current process runs elevated; the server then refuses to start (security review S3).</summary>
    public static bool IsProcessElevated()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    /// <summary>Rewrites the discovery file with the project now open; the server may start before a project is loaded.</summary>
    public void RefreshDiscovery()
    {
        if (_server == null)
        {
            return;
        }

        try
        {
            WriteDiscovery(_server.PipeName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logs.WriteWarning($"[Remote] Remote control could not update its discovery file: {ex.Message}");
        }
    }

    /// <summary>Starts the pipe server and writes the discovery file. Returns false, with a warning, when it cannot.</summary>
    public bool Start(bool refuseWhenElevated = true)
    {
        if (_server != null)
        {
            if (_server.IsRunning)
            {
                return true;
            }

            // The previous server stopped on an error: release it before starting a fresh one.
            Stop();
        }

        if (refuseWhenElevated && IsProcessElevated())
        {
            Logs.WriteWarning($"[Remote] Remote control is refused while the {_hostName} runs as administrator.");
            return false;
        }

        string pipeName = RemoteDiscovery.CreatePipeName(_hostName);
        var server = new RemoteServer(Dispatcher, pipeName, IdleTimeout, AnswerTimeout);
        try
        {
            server.Start();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            server.Dispose();
            Logs.WriteWarning($"[Remote] Remote control could not open its pipe: {ex.Message}");
            return false;
        }

        _token = RemoteDiscovery.CreateToken();
        try
        {
            WriteDiscovery(pipeName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            server.Dispose();
            _token = null;
            Logs.WriteWarning($"[Remote] Remote control could not write its discovery file: {ex.Message}");
            return false;
        }

        _server = server;
        _stopReported = false;
        Logs.WriteInfo($"[Remote] Remote control started on pipe '{pipeName}'.");
        RunningChanged?.Invoke();
        return true;
    }

    public void Stop()
    {
        if (_server == null)
        {
            return;
        }

        _server.Dispose();
        _server = null;
        _token = null;
        Dispatcher.CancelAll($"The {_hostName} stopped its remote control.");

        try
        {
            RemoteDiscovery.Delete(_discoveryDirectory, Environment.ProcessId);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Logs.WriteWarning($"[Remote] Remote control could not delete its discovery file: {ex.Message}");
        }

        Logs.WriteInfo("[Remote] Remote control stopped.");
        RunningChanged?.Invoke();
    }

    /// <summary>Game thread, once per frame. Also reports, once, a server whose pipe instances all stopped (ADR-0093 P2).</summary>
    public void Pump()
    {
        Dispatcher.Pump();
        if (_server != null && !_stopReported && !_server.IsRunning)
        {
            _stopReported = true;
            RunningChanged?.Invoke();
        }
    }

    public void Dispose() => Stop();

    private void WriteDiscovery(string pipeName)
    {
        using Process process = Process.GetCurrentProcess();
        RemoteDiscovery.Write(_discoveryDirectory, new RemoteDiscoveryRecord
        {
            ProcessId = Environment.ProcessId,
            Kind = _hostName,
            ProcessStartUtcTicks = process.StartTime.ToUniversalTime().Ticks,
            PipeName = pipeName,
            Token = _token,
            ProjectPath = _projectPath(),
        });
    }

    private void RegisterProtocolCommands()
    {
        Registry.Register(new RemoteCommand(
            RemoteProtocol.HelloMethod,
            "Handshake: protocol version, editor version, process id and the token of the discovery file.",
            null,
            readOnly: true,
            destructive: false,
            call => call.Succeed(new RemoteHelloResult
            {
                ProtocolVersion = RemoteProtocol.Version,
                EditorVersion = _version(),
                ProcessId = Environment.ProcessId,
                Token = _token ?? string.Empty,
            })));

        Registry.Register(new RemoteCommand(
            RemoteProtocol.ListCommandsMethod,
            "Lists the editor commands with their argument schemas.",
            null,
            readOnly: true,
            destructive: false,
            call => call.Succeed(Registry.Describe())));
    }
}
