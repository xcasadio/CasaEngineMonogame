using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Log;
using CasaEngine.Editor.Remote.Protocol;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Remote;

namespace CasaEngine.Editor.Remote;

/// <summary>What the remote commands read from the editor. Implemented by <see cref="GameEditor"/>; faked in tests.</summary>
internal interface IEditorRemoteHost : IDebugRemoteHost
{
    /// <summary>The game the editor hosts; null while there is none.</summary>
    CasaEngineGame Game => null;

    string EditorVersion { get; }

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

    /// <summary>Opens the graph of a file in its document, or gives the one already open; null when it cannot.</summary>
    MaterialGraphPanel OpenMaterialGraph(string fullPath) => null;

    /// <summary>
    /// Saves an open graph and waits for its compilation, without asking anything: what was refused is in
    /// <see cref="MaterialGraphPanel.LastGeneration"/>. False, with the reason, when the graph was not written.
    /// </summary>
    bool SaveMaterialGraph(MaterialGraphPanel panel, out string error)
    {
        error = "No material graph can be saved here.";
        return false;
    }

    /// <summary>The history of the graph open on this file.</summary>
    bool TryGetMaterialGraphHistoryContext(string fullPath, out EditorHistoryContext context)
    {
        context = default;
        return false;
    }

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

    /// <summary>True while a Play asked before waits for the scripts to be built.</summary>
    bool IsPlayPending { get; }

    /// <summary>Why the Play that waited for a build was dropped; null when it was not.</summary>
    string? PlayRefusal { get; }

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

    /// <summary>Sets the value an address names in an open particle effect, through its panel's history.</summary>
    /// <remarks><paramref name="warning"/> names what no longer works after the change, or is null.</remarks>
    bool TrySetParticleProperty(Guid assetId, string address, string rawValue, out string warning, out string error);

    /// <summary>Declares a parameter in an open particle effect, through its panel's history.</summary>
    bool TryAddParticleParameter(Guid assetId, string name, string type, out string error);

    /// <summary>Removes a parameter that no setting reads.</summary>
    bool TryRemoveParticleParameter(Guid assetId, string name, out string error);

    /// <summary>Adds a module to an emitter of an open particle effect, through its panel's history.</summary>
    bool TryAddParticleModule(Guid assetId, int emitterIndex, string typeKey, out int moduleIndex, out string error);

    /// <summary>Removes a module; <paramref name="warning"/> names what no longer works without it.</summary>
    bool TryRemoveParticleModule(Guid assetId, int emitterIndex, int moduleIndex, out string warning, out string error);

    /// <summary>Moves a module one place up (-1) or down (1) within its group.</summary>
    bool TryMoveParticleModule(Guid assetId, int emitterIndex, int moduleIndex, int delta, out int newIndex, out string error);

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
/// Remote control of the editor (ADR-0092): the editor commands over the shared <see cref="RemoteAccess"/>, their captures
/// and the editor log. Off until <see cref="Start"/> (plan P2).
/// </summary>
internal sealed class EditorRemoteControl : IDisposable
{
    private readonly IEditorRemoteHost _host;
    private readonly RemoteAccess _access;
    private readonly EditorRemoteLogReader _logReader;
    private readonly EditorInputReplay _inputReplay;

    /// <param name="inputReplay">The input source of the editor; null serves no <c>input.replay</c> command.</param>
    /// <param name="handles">The viewport handles of the editor; null serves no <c>viewport.*</c> command.</param>
    public EditorRemoteControl(
        IEditorRemoteHost host,
        string discoveryDirectory = null,
        Func<double> clockSeconds = null,
        IEditorRemoteHandleHost handles = null,
        EditorInputReplay inputReplay = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _inputReplay = inputReplay;
        _access = new RemoteAccess(
            RemoteDiscovery.EditorKind, () => host.EditorVersion, () => host.ProjectFilePath, discoveryDirectory, clockSeconds, new EditorPointerGestureGuard());
        _logReader = host.Logger != null ? new EditorRemoteLogReader(host.Logger) : null;
        RegisterStatusCommand();
        EditorRemoteReadCommands.Register(Registry, host, () => _logReader);
        EditorRemoteEditCommands.Register(Registry, host);
        EditorRemoteViewCommands.Register(Registry, host, NewCapturePath);
        RemoteDebugCommands.Register(Registry, host);
        RemoteCompareCommands.Register(Registry, NewCapturePath);
        RemoteReportCommands.Register(Registry, new ReportSource(this), () => CaptureDirectory);
        EditorRemoteAssetCommands.Register(Registry, host);
        EditorRemoteMaterialCommands.Register(Registry, host);
        EditorRemoteMaterialGraphCommands.Register(Registry, host);
        EditorRemoteParticleCommands.Register(Registry, host);
        EditorRemoteScreenCommands.Register(Registry, host);
        EditorRemoteSoundCommands.Register(Registry, host);
        EditorRemoteEntityAssetCommands.Register(Registry, host);
        if (handles != null)
        {
            EditorRemoteHandleCommands.Register(Registry, host, handles);
        }
        EditorRemoteCameraTrackCommands.Register(Registry, host);
        if (inputReplay != null)
        {
            EditorRemoteInputCommands.Register(Registry, host, inputReplay, NewCapturePath);
        }
    }

    // The picture of a report is the one of the world viewport, which shows the game during a play session.
    private sealed class ReportSource(EditorRemoteControl control) : IRemoteReportSource
    {
        public DebugToolRegistry DebugTools => control._host.DebugTools;

        public CasaEngineGame Game => control._host.Game;

        public Func<string> RequestPicture(string file)
        {
            if (!control._host.RequestCapture(EditorRemoteViewCommands.ViewportCapture, file, out string error))
            {
                throw new RemoteRefusedException(RemoteErrorReasons.Failed, error ?? "The capture could not be requested.");
            }

            return () => control._host.TryTakeCaptureResult(file, out RemoteCaptureResult result)
                ? result.Succeeded ? string.Empty : result.Error ?? "The capture failed."
                : null;
        }

        public RemoteLogPage ReadLogs(int maxEntries)
            => control._logReader?.Read(null, maxEntries) ?? new RemoteLogPage { Entries = [] };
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
                File.Delete(CaptureCard.PathOf(_capturePaths[i]));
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

    public RemoteCommandRegistry Registry => _access.Registry;

    public RemoteDispatcher Dispatcher => _access.Dispatcher;

    /// <summary>The in-process executor of the automation options (ADR-0093 P9), see <see cref="RemoteAccess.Invoke"/>.</summary>
    public RemoteResponse Invoke(string method, object parameters = null) => _access.Invoke(method, parameters);

    public bool IsRunning => _access.IsRunning;

    public string PipeName => _access.PipeName;

    public event Action RunningChanged
    {
        add => _access.RunningChanged += value;
        remove => _access.RunningChanged -= value;
    }

    public static bool IsProcessElevated() => RemoteAccess.IsProcessElevated();

    public void RefreshDiscovery() => _access.RefreshDiscovery();

    public bool Start(bool refuseWhenElevated = true) => _access.Start(refuseWhenElevated);

    public void Stop()
    {
        // The dispatcher drops the waiting calls: a replay they started releases its buttons and keys here.
        _inputReplay?.Cancel();
        _access.Stop();
    }

    public void Pump() => _access.Pump();

    public void Dispose()
    {
        _access.Dispose();
        DeleteCaptures();
        _logReader?.Dispose();
    }

    private void RegisterStatusCommand()
    {
        Registry.Register(new RemoteCommand(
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
