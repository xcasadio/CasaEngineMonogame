using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Log;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;

namespace CasaEngine.Editor.Remote;

/// <summary>What the remote commands read from the editor. Implemented by <see cref="GameEditor"/>; faked in tests.</summary>
internal interface IEditorRemoteHost
{
    string EditorVersion { get; }

    /// <summary>The debug tools of the hosted game; null while there is none.</summary>
    DebugToolRegistry DebugTools { get; }

    string ProjectFilePath { get; }

    string CurrentWorldName { get; }

    bool IsPlaySessionActive { get; }

    /// <summary>The world history context has changes not saved yet.</summary>
    bool HasUnsavedWorldChanges { get; }

    World CurrentWorld { get; }

    Entity SelectedEntity { get; }

    EntityComponent SelectedComponent { get; }

    /// <summary>The editor log already registered with <c>Logs</c>; null when there is none.</summary>
    LoggerEditor Logger { get; }

    /// <summary>Folder of the open project; null when none is open.</summary>
    string ProjectDirectory { get; }

    /// <summary>Selects in the editor's panels, as a click in the hierarchy or the inspector would.</summary>
    void Select(Entity entity, EntityComponent component);

    /// <summary>Refreshes the hierarchy, inspector and viewport after a world change made outside the panels.</summary>
    void RefreshWorldViews();

    /// <summary>Saves the project and the world; false, with a reason, when something was not written.</summary>
    bool SaveProject(out string error);

    /// <summary>Writes a new empty world file and adds it to the asset catalog.</summary>
    bool CreateWorld(string worldName, string fileName, out string error);

    /// <summary>Starts loading a catalogued world without any dialog; false when it cannot.</summary>
    bool BeginOpenWorld(string fullPath);

    /// <summary>Play mode state in lower case: editing, starting, playing, paused or stopping.</summary>
    string PlayState { get; }

    /// <summary>The mode of the running play session, or null while editing.</summary>
    GameStartMode? PlayMode { get; }

    /// <summary>Starts play mode as the toolbar button does (scripts built first), but with these options; failures are logged.</summary>
    void StartPlay(EditorPlayOptions options);

    void StopPlay();

    /// <summary>Asks for a capture (<c>window</c> or <c>viewport</c>) written to <paramref name="path"/> at the end of the next frame.</summary>
    bool RequestCapture(string kind, string path, out string error);

    /// <summary>The result of the capture of <paramref name="path"/>, once taken.</summary>
    bool TryTakeCaptureResult(string path, out RemoteCaptureResult result);

    /// <summary>The open dock panels.</summary>
    IReadOnlyList<RemotePanelInfo> ListPanels();

    bool ActivatePanel(string panelId);

    /// <summary>Closes an asset panel of the closed list when it has no unsaved changes.</summary>
    RemotePanelCloseResult ClosePanel(string panelId);

    /// <summary>Opens a resolved asset of an openable type in its panel; returns the panel id, or null.</summary>
    string OpenAsset(string fullPath, string type);

    /// <summary>The history context of the open panel of an asset, when it has one (materials, particles, UI screens).</summary>
    bool TryGetAssetHistoryContext(Guid assetId, out CasaEngine.Editor.History.EditorHistoryContext context);

    /// <summary>Refreshes the views of a history context after an undo or redo, as the Edit menu does.</summary>
    void RefreshAfterHistory(CasaEngine.Editor.History.EditorHistoryContext context);

    /// <summary>The properties of an open material panel, or null when the material is not open.</summary>
    IReadOnlyList<CasaEngine.Editor.Controls.MaterialAssetInspectorPanel.PropertySnapshot> GetMaterialProperties(Guid assetId);

    /// <summary>Sets a property of an open material through its panel's history; <paramref name="validate"/> returns null when the value is allowed.</summary>
    bool TrySetMaterialProperty(
        Guid assetId,
        string property,
        string rawValue,
        Func<CasaEngine.Framework.Materials.Definitions.MaterialPropertyDefinition, CasaEngine.Framework.Materials.Runtime.MaterialValue, string> validate,
        out string error);

    /// <summary>The render states of an open material panel (ADR-0331), or null when the material is not open.</summary>
    CasaEngine.Editor.Controls.MaterialAssetInspectorPanel.RenderStateSnapshot? GetMaterialRenderStates(Guid assetId);

    /// <summary>Sets every render state of an open material through its panel's history, as one entry (ADR-0331).</summary>
    bool TrySetMaterialRenderStates(Guid assetId, CasaEngine.Editor.Controls.MaterialAssetInspectorPanel.RenderStateSnapshot states, out string error);

    /// <summary>
    /// Saves one open asset (material, particle, sound or entity asset panel) and marks its history saved. An entity
    /// asset panel writes its file only when it has unsaved changes.
    /// </summary>
    bool TrySaveAsset(Guid assetId, out string error);

    /// <summary>Creates a particle asset from a preset at a prepared new file (reserved first, never overwriting).</summary>
    bool CreateParticleAsset(RemoteNewAssetFile file, string preset, out Guid assetId, out string error);

    /// <summary>The effect loaded in an open particle panel, or null.</summary>
    CasaEngine.Framework.Particles.Authoring.ParticleEffectAsset GetParticleAsset(Guid assetId);

    /// <summary>Sets a particle property through its open panel's history; <paramref name="validate"/> gets the normalised key and the text.</summary>
    bool TrySetParticleProperty(Guid assetId, string property, string rawValue, Func<string, string, string> validate, out string error);

    /// <summary>What a model reimport needs from the editor; null when the Content Browser is not there.</summary>
    CasaEngine.EditorServices.ModelReimportHost ModelReimportHost { get; }

    /// <summary>Puts a reimport in the Content Browser history, as the menu of the browser does.</summary>
    void AddReimportToHistory(CasaEngine.EditorServices.AppliedModelReimport applied);

    /// <summary>What the last undo or redo of a reimport did, then forgotten; null when the step was none.</summary>
    (bool Done, string Error)? TakeReimportStepResult();

    /// <summary>Writes the asset catalog of the project (AssetInfos.json), as the content browser does after a creation.</summary>
    void SaveAssetCatalog();

    /// <summary>The document shown by an open UI screen panel, or null.</summary>
    CasaEngine.EditorServices.ScreenEditor.DocumentModel.UIScreenDocument GetScreenDocument(Guid assetId);

    /// <summary>
    /// Sets a property of a screen node through the screen panel's command stack (its undo history), then refreshes the
    /// preview; the value has been validated by the command.
    /// </summary>
    bool TrySetScreenProperty(Guid assetId, CasaEngine.EditorServices.ScreenEditor.DocumentModel.UIScreenNode node, string property, string value, out string error);

    /// <summary>Creates a sound asset with default settings at a prepared new file (reserved first, never overwriting).</summary>
    bool CreateSoundAsset(RemoteNewAssetFile file, out Guid assetId, out string error);

    /// <summary>The sound loaded in an open sound panel, or null.</summary>
    CasaEngine.Framework.Audio.SoundAsset GetSoundAsset(Guid assetId);

    /// <summary>True when the open sound panel has unsaved changes.</summary>
    bool IsSoundModified(Guid assetId);

    /// <summary>Applies a validated change to an open sound through its panel, without history (the panel is marked modified).</summary>
    bool TrySetSoundProperty(Guid assetId, Action<CasaEngine.Framework.Audio.SoundAsset> change, out string error);

    /// <summary>The entity of the entity asset panel open with its dock tab, or null.</summary>
    Entity GetEntityAsset(Guid assetId);

    /// <summary>The project-relative file the entity asset panel open with its dock tab loaded, or null.</summary>
    string GetEntityAssetLoadedFile(Guid assetId);

    /// <summary>True when the entity asset panel open with its dock tab has unsaved changes.</summary>
    bool IsEntityAssetModified(Guid assetId);

    /// <summary>Selects a component in the entity asset panel open with its dock tab; no effect when the panel is not open.</summary>
    void SelectEntityAssetComponent(Guid assetId, EntityComponent component);

    /// <summary>
    /// Creates an empty entity asset (an entity named after the file, without component) at a prepared new file, reserved
    /// first and never overwriting, then adds it to the asset catalog and saves the catalog (plan P6); a failure is
    /// undone and reported through <paramref name="error"/>.
    /// </summary>
    bool CreateEntityAsset(RemoteNewAssetFile file, out Guid assetId, out string error);
}

/// <summary>
/// Remote control of the editor (ADR-0092): the command registry, the game-thread dispatcher and, while started,
/// the pipe server and its discovery file. Off until <see cref="Start"/> (plan P2).
/// </summary>
internal sealed class EditorRemoteControl : IDisposable
{
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan AnswerTimeout = TimeSpan.FromMinutes(5);

    private readonly IEditorRemoteHost _host;
    private readonly string _discoveryDirectory;
    private readonly EditorRemoteLogReader _logReader;
    private EditorRemoteServer _server;
    private bool _stopReported;
    private string _token;

    /// <param name="handles">The viewport handles of the editor; null serves no <c>viewport.*</c> command.</param>
    public EditorRemoteControl(
        IEditorRemoteHost host,
        string discoveryDirectory = null,
        Func<double> clockSeconds = null,
        IEditorRemoteHandleHost handles = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _discoveryDirectory = discoveryDirectory ?? RemoteDiscovery.DefaultDirectory;
        Registry = new EditorRemoteCommandRegistry();
        Dispatcher = new EditorRemoteDispatcher(Registry, clockSeconds);
        _logReader = host.Logger != null ? new EditorRemoteLogReader(host.Logger) : null;
        RegisterBuiltInCommands();
        EditorRemoteReadCommands.Register(Registry, host, () => _logReader);
        EditorRemoteEditCommands.Register(Registry, host);
        EditorRemoteViewCommands.Register(Registry, host, NewCapturePath);
        EditorRemoteDebugCommands.Register(Registry, host);
        EditorRemoteAssetCommands.Register(Registry, host);
        EditorRemoteMaterialCommands.Register(Registry, host);
        EditorRemoteParticleCommands.Register(Registry, host);
        EditorRemoteScreenCommands.Register(Registry, host);
        EditorRemoteSoundCommands.Register(Registry, host);
        EditorRemoteEntityAssetCommands.Register(Registry, host);
        if (handles != null)
        {
            EditorRemoteHandleCommands.Register(Registry, host, handles);
        }
        EditorRemoteCameraTrackCommands.Register(Registry, host);
    }

    /// <summary><c>%TEMP%/CasaEngine/editor-remote</c>: captures, under names the client cannot choose (plan P8).</summary>
    public static string DefaultCaptureDirectory => Path.Combine(Path.GetTempPath(), "CasaEngine", "editor-remote");

    public string CaptureDirectory { get; init; } = DefaultCaptureDirectory;

    private readonly List<string> _capturePaths = new();

    private string NewCapturePath()
    {
        string path = Path.Combine(CaptureDirectory, "capture-" + Guid.NewGuid().ToString("N") + ".png");
        _capturePaths.Add(path);
        return path;
    }

    /// <summary>Deletes the captures of this editor session (plan P8: cleaned when the editor closes).</summary>
    private void DeleteCaptures()
    {
        for (int i = 0; i < _capturePaths.Count; i++)
        {
            try
            {
                if (File.Exists(_capturePaths[i]))
                {
                    File.Delete(_capturePaths[i]);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Logs.WriteWarning($"[Remote] Could not delete the capture '{_capturePaths[i]}': {ex.Message}");
            }
        }

        _capturePaths.Clear();
    }

    public EditorRemoteCommandRegistry Registry { get; }

    public EditorRemoteDispatcher Dispatcher { get; }

    /// <summary>
    /// Game thread: the in-process executor of the automation options (ADR-0093 P9). Runs a registered command at once
    /// with the arguments a pipe client would send; it is a C# method only, never a command, so no pipe client reaches
    /// it, and the commands it calls check their arguments exactly as for a client. Works whether or not the pipe
    /// server runs. A deferred command is refused: the automation uses immediate commands only.
    /// </summary>
    public RemoteResponse Invoke(string method, object parameters = null)
    {
        var call = new EditorRemoteCall(new RemoteRequest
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

    private void WriteDiscovery(string pipeName)
    {
        using Process process = Process.GetCurrentProcess();
        RemoteDiscovery.Write(_discoveryDirectory, new RemoteDiscoveryRecord
        {
            ProcessId = Environment.ProcessId,
            ProcessStartUtcTicks = process.StartTime.ToUniversalTime().Ticks,
            PipeName = pipeName,
            Token = _token,
            ProjectPath = _host.ProjectFilePath,
        });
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
            Logs.WriteWarning("[Remote] Remote control is refused while the editor runs as administrator.");
            return false;
        }

        string pipeName = RemoteDiscovery.CreatePipeName();
        var server = new EditorRemoteServer(Dispatcher, pipeName, IdleTimeout, AnswerTimeout);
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
        Dispatcher.CancelAll("The editor stopped its remote control.");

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

    public void Dispose()
    {
        Stop();
        DeleteCaptures();
        _logReader?.Dispose();
    }

    private void RegisterBuiltInCommands()
    {
        Registry.Register(new EditorRemoteCommand(
            RemoteProtocol.HelloMethod,
            "Handshake: protocol version, editor version, process id and the token of the discovery file.",
            null,
            readOnly: true,
            destructive: false,
            call => call.Succeed(new RemoteHelloResult
            {
                ProtocolVersion = RemoteProtocol.Version,
                EditorVersion = _host.EditorVersion,
                ProcessId = Environment.ProcessId,
                Token = _token ?? string.Empty,
            })));

        Registry.Register(new EditorRemoteCommand(
            RemoteProtocol.ListCommandsMethod,
            "Lists the editor commands with their argument schemas.",
            null,
            readOnly: true,
            destructive: false,
            call => call.Succeed(Registry.Describe())));

        Registry.Register(new EditorRemoteCommand(
            "editor.status",
            "Project file, current world, play mode and unsaved world changes.",
            null,
            readOnly: true,
            destructive: false,
            call => call.Succeed(new EditorRemoteStatus
            {
                ProjectPath = _host.ProjectFilePath,
                WorldName = _host.CurrentWorldName,
                PlayActive = _host.IsPlaySessionActive,
                UnsavedChanges = _host.HasUnsavedWorldChanges,
            })));
    }
}

internal sealed class EditorRemoteStatus
{
    public string ProjectPath { get; init; }

    public string WorldName { get; init; }

    public bool PlayActive { get; init; }

    public bool UnsavedChanges { get; init; }
}
