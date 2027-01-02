using CasaEngine.Editor.ContentBrowser.Services;
using CasaEngine.Editor.Controls;
using CasaEngine.Editor.History;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Application;
using CasaEngine.EditorServices.PlayMode;
using CasaEngine.Editor.Log;
using CasaEngine.Editor.Remote;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;

namespace CasaEngine.Tests.Editor.Remote;

/// <summary>Editor stand-in for the remote command tests: settable state, recorded calls.</summary>
internal sealed class RemoteTestHost : IEditorRemoteHost
{
    public string EditorVersion { get; set; } = "9.9.9";

    public DebugToolRegistry DebugTools { get; set; } = new();

    public string ProjectFilePath { get; set; }

    public string CurrentWorldName => CurrentWorld?.Name;

    public bool IsPlaySessionActive { get; set; }

    public List<(string Title, string FullPath)> ModifiedReimportDocuments { get; } = new();

    /// <summary>The history entry of the last reimport, as the Content Browser makes it.</summary>
    public AppliedModelReimport ReimportEntry { get; private set; }

    private (bool Done, string Error)? _reimportStep;

    public ModelReimportHost ModelReimportHost => new()
    {
        IsPlaySessionActive = () => IsPlaySessionActive,
        ModifiedDocuments = () => ModifiedReimportDocuments,
        ReloadAssets = _ => { },
    };

    public void AddReimportToHistory(AppliedModelReimport applied)
    {
        ReimportEntry = applied;
        // The command of the Content Browser, so that a refused step behaves here as it does in the editor.
        var service = new FileOperationService();
        var operation = new ReversibleFileOperation(
            _ => Step(service, applied, applied.TryRedo(ModelReimportHost, out string redoError), redoError),
            _ => Step(service, applied, applied.TryUndo(ModelReimportHost, out string undoError), undoError));
        EditorHistoryService.Current.Execute(EditorHistoryContext.ContentBrowser,
            new ContentBrowserPanel.ExecutedContentBrowserCommand("Reimport", service, operation, () => { }, () => { }));
    }

    private bool Step(FileOperationService service, AppliedModelReimport applied, bool done, string error)
    {
        _reimportStep = (done, error);
        if (!done)
        {
            service.ReportRefusal(error, applied.IsRefusedForGood);
        }

        return done;
    }

    public (bool Done, string Error)? TakeReimportStepResult()
    {
        var result = _reimportStep;
        _reimportStep = null;
        return result;
    }

    public bool HasUnsavedWorldChanges { get; set; }

    public World CurrentWorld { get; set; }

    public Entity SelectedEntity { get; set; }

    public EntityComponent SelectedComponent { get; set; }

    public LoggerEditor Logger { get; } = new() { MaxEntries = 10 };

    public string ProjectDirectory { get; set; }

    public int RefreshCount { get; private set; }

    public bool SaveSucceeds { get; set; } = true;

    public int SaveCount { get; private set; }

    public List<(string Name, string FileName)> CreatedWorlds { get; } = new();

    public List<string> OpenedWorlds { get; } = new();

    public bool OpenSucceeds { get; set; } = true;

    public void Select(Entity entity, EntityComponent component)
    {
        SelectedEntity = entity;
        SelectedComponent = component;
    }

    public void RefreshWorldViews() => RefreshCount++;

    public bool SaveProject(out string error)
    {
        SaveCount++;
        error = SaveSucceeds ? null : "The world still has unsaved changes after the save.";
        return SaveSucceeds;
    }

    public bool CreateWorld(string worldName, string fileName, out string error)
    {
        CreatedWorlds.Add((worldName, fileName));
        error = null;
        return true;
    }

    public bool BeginOpenWorld(string fullPath)
    {
        OpenedWorlds.Add(fullPath);
        return OpenSucceeds;
    }

    public string PlayState => IsPlaySessionActive ? "playing" : "editing";

    public bool PlayStarts { get; set; } = true;

    public int StartPlayCount { get; private set; }

    /// <summary>When true, a Play asked for stays waiting, as while scripts are built.</summary>
    public bool PlayWaits { get; set; }

    public bool IsPlayPending { get; set; }

    public string? PlayRefusal { get; set; }

    public EditorPlayOptions PlayOptions { get; private set; }

    public GameStartMode? PlayMode => IsPlaySessionActive ? PlayOptions?.Mode ?? GameStartMode.OpenWorld : null;

    public void StartPlay(EditorPlayOptions options)
    {
        PlayOptions = options;
        StartPlayCount++;
        IsPlayPending = PlayWaits;
        IsPlaySessionActive = !PlayWaits && PlayStarts;
    }

    public void StopPlay() => IsPlaySessionActive = IsPlayPending = false;

    public List<(string Kind, string Path)> CaptureRequests { get; } = new();

    public Dictionary<string, RemoteCaptureResult> CaptureResults { get; } = new();

    public bool RequestCapture(string kind, string path, out string error)
    {
        CaptureRequests.Add((kind, path));
        error = null;
        return true;
    }

    public bool TryTakeCaptureResult(string path, out RemoteCaptureResult result)
        => CaptureResults.Remove(path, out result);

    public List<RemotePanelInfo> Panels { get; } = new();

    public List<string> ClosedPanels { get; } = new();

    public List<(string FullPath, string Type)> OpenedAssets { get; } = new();

    public Dictionary<Guid, CasaEngine.Editor.History.EditorHistoryContext> AssetContexts { get; } = new();

    public List<CasaEngine.Editor.History.EditorHistoryContext> RefreshedContexts { get; } = new();

    public IReadOnlyList<RemotePanelInfo> ListPanels() => Panels;

    public bool ActivatePanel(string panelId) => Panels.Exists(p => p.Id == panelId);

    /// <summary>Mirrors the editor's rule: only the five asset kinds (entity included), never a modified one.</summary>
    public RemotePanelCloseResult ClosePanel(string panelId)
    {
        RemotePanelInfo panel = Panels.Find(p => p.Id == panelId);
        if (panel == null)
        {
            return RemotePanelCloseResult.NotFound;
        }

        if (panel.Kind == "other")
        {
            return RemotePanelCloseResult.NotClosable;
        }

        if (panel.Modified)
        {
            return RemotePanelCloseResult.Modified;
        }

        Panels.Remove(panel);
        ClosedPanels.Add(panelId);
        return RemotePanelCloseResult.Closed;
    }

    /// <summary>
    /// For an entity asset registered in <see cref="EntityAssets"/> (found by the catalog entry of the file), its panel id;
    /// null when <see cref="EntityAssetOpenFails"/>; otherwise the test panel id of the type, as before.
    /// </summary>
    public string OpenAsset(string fullPath, string type)
    {
        OpenedAssets.Add((fullPath, type));
        if (type == EditorRemoteAssetTypes.Entity)
        {
            if (EntityAssetOpenFails)
            {
                return null;
            }

            if (FindEntityAsset(fullPath) is { } panel)
            {
                return panel.PanelId;
            }
        }

        return "panel_" + type + "_test";
    }

    /// <summary>The graph documents of the material graph commands; none without one.</summary>
    public Func<string, MaterialGraphPanel> GraphOpener { get; set; }

    public Dictionary<string, CasaEngine.Editor.History.EditorHistoryContext> GraphContexts { get; } = new(StringComparer.OrdinalIgnoreCase);

    public MaterialGraphPanel OpenMaterialGraph(string fullPath) => GraphOpener?.Invoke(fullPath);

    public bool SaveMaterialGraph(MaterialGraphPanel panel, out string error)
    {
        if (!panel.TrySave(out error))
        {
            return false;
        }

        panel.CompleteGeneration();
        return true;
    }

    public bool TryGetMaterialGraphHistoryContext(string fullPath, out CasaEngine.Editor.History.EditorHistoryContext context)
        => GraphContexts.TryGetValue(fullPath, out context);

    /// <summary>Asset ids whose history context the host does not give, even for a registered entity asset.</summary>
    public HashSet<Guid> AssetsWithoutHistoryContext { get; } = new();

    /// <summary>
    /// None for an id of <see cref="AssetsWithoutHistoryContext"/>; otherwise the registered entity asset's context first,
    /// then <see cref="AssetContexts"/>.
    /// </summary>
    public bool TryGetAssetHistoryContext(Guid assetId, out CasaEngine.Editor.History.EditorHistoryContext context)
    {
        if (AssetsWithoutHistoryContext.Contains(assetId))
        {
            context = default;
            return false;
        }

        if (EntityAssets.TryGetValue(assetId, out EntityAssetPanel panel))
        {
            context = panel.Context;
            return true;
        }

        return AssetContexts.TryGetValue(assetId, out context);
    }

    public void RefreshAfterHistory(CasaEngine.Editor.History.EditorHistoryContext context) => RefreshedContexts.Add(context);

    public List<(Guid AssetId, string Property, string RawValue)> MaterialSets { get; } = new();

    /// <summary>What the material panel would answer for a set: null to accept (after the validator), otherwise the error.</summary>
    public Func<CasaEngine.Framework.Materials.Definitions.MaterialPropertyDefinition, CasaEngine.Framework.Materials.Runtime.MaterialValue, string> LastMaterialValidator { get; private set; }

    public string MaterialSetError { get; set; }

    public List<Guid> SavedAssets { get; } = new();

    public IReadOnlyList<CasaEngine.Editor.Controls.MaterialAssetInspectorPanel.PropertySnapshot> GetMaterialProperties(Guid assetId)
        => Array.Empty<CasaEngine.Editor.Controls.MaterialAssetInspectorPanel.PropertySnapshot>();

    public bool TrySetMaterialProperty(
        Guid assetId,
        string property,
        string rawValue,
        Func<CasaEngine.Framework.Materials.Definitions.MaterialPropertyDefinition, CasaEngine.Framework.Materials.Runtime.MaterialValue, string> validate,
        out string error)
    {
        LastMaterialValidator = validate;
        MaterialSets.Add((assetId, property, rawValue));
        error = MaterialSetError;
        return error == null;
    }

    /// <summary>What <see cref="GetMaterialRenderStates"/> answers: null for a material that is not open.</summary>
    public CasaEngine.Editor.Controls.MaterialAssetInspectorPanel.RenderStateSnapshot? MaterialRenderStates { get; set; }

    public List<(Guid AssetId, CasaEngine.Editor.Controls.MaterialAssetInspectorPanel.RenderStateSnapshot States)> MaterialRenderStateSets { get; } = new();

    public CasaEngine.Editor.Controls.MaterialAssetInspectorPanel.RenderStateSnapshot? GetMaterialRenderStates(Guid assetId) => MaterialRenderStates;

    public bool TrySetMaterialRenderStates(Guid assetId, CasaEngine.Editor.Controls.MaterialAssetInspectorPanel.RenderStateSnapshot states, out string error)
    {
        MaterialRenderStateSets.Add((assetId, states));
        MaterialRenderStates = states;
        error = null;
        return true;
    }

    /// <summary>When set, <see cref="TrySaveAsset"/> fails with this error.</summary>
    public string SaveAssetError { get; set; }

    /// <summary>Records the call; for a registered entity asset, marks its context saved in the real dirty state, as the editor does.</summary>
    public bool TrySaveAsset(Guid assetId, out string error)
    {
        SavedAssets.Add(assetId);
        if (SaveAssetError != null)
        {
            error = SaveAssetError;
            return false;
        }

        if (EntityAssets.TryGetValue(assetId, out EntityAssetPanel panel))
        {
            CasaEngine.Editor.History.EditorDirtyStateService.Current.MarkSaved(panel.Context);
        }

        error = null;
        return true;
    }

    public List<(string RelativeFile, string Preset)> CreatedParticles { get; } = new();

    public CasaEngine.Framework.Particles.Authoring.ParticleEffectAsset ParticleAsset { get; set; }

    public List<(Guid AssetId, string Property, string RawValue)> ParticleSets { get; } = new();

    public List<string> ParticleModuleCalls { get; } = new();

    /// <summary>Set to make the module commands and particle.set_property refuse.</summary>
    public string ParticleRefusal { get; set; }

    public int CatalogSaves { get; private set; }

    /// <summary>Set to make the creation of a particle fail as a file that cannot be written does.</summary>
    public string ParticleWriteError { get; set; }

    public bool CreateParticleAsset(RemoteNewAssetFile file, string preset, out Guid assetId, out string error)
    {
        CreatedParticles.Add((file.RelativeFile, preset));
        assetId = Guid.NewGuid();
        error = ParticleWriteError;
        return error == null;
    }

    public CasaEngine.Framework.Particles.Authoring.ParticleEffectAsset GetParticleAsset(Guid assetId) => ParticleAsset;

    public bool TrySetParticleProperty(Guid assetId, string address, string rawValue, out string warning, out string error)
    {
        ParticleSets.Add((assetId, address, rawValue));
        warning = address.EndsWith(".enabled", StringComparison.Ordinal) ? "something stops" : null;
        error = ParticleRefusal;
        return error == null;
    }

    public bool TryAddParticleParameter(Guid assetId, string name, string type, out string error)
    {
        ParticleModuleCalls.Add($"add parameter {name} {type}");
        error = ParticleRefusal;
        return error == null;
    }

    public bool TryRemoveParticleParameter(Guid assetId, string name, out string error)
    {
        ParticleModuleCalls.Add($"remove parameter {name}");
        error = ParticleRefusal;
        return error == null;
    }

    public bool TryAddParticleModule(Guid assetId, int emitterIndex, string typeKey, out int moduleIndex, out string error)
    {
        ParticleModuleCalls.Add($"add {emitterIndex} {typeKey}");
        moduleIndex = 4;
        error = ParticleRefusal;
        return error == null;
    }

    public bool TryRemoveParticleModule(Guid assetId, int emitterIndex, int moduleIndex, out string warning, out string error)
    {
        ParticleModuleCalls.Add($"remove {emitterIndex} {moduleIndex}");
        warning = "something stops";
        error = ParticleRefusal;
        return error == null;
    }

    public bool TryMoveParticleModule(Guid assetId, int emitterIndex, int moduleIndex, int delta, out int newIndex, out string error)
    {
        ParticleModuleCalls.Add($"move {emitterIndex} {moduleIndex} {delta}");
        newIndex = moduleIndex + delta;
        error = ParticleRefusal;
        return error == null;
    }

    public Exception CatalogSaveFailure { get; set; }

    public void SaveAssetCatalog()
    {
        if (CatalogSaveFailure != null)
        {
            throw CatalogSaveFailure;
        }

        CatalogSaves++;
    }

    public CasaEngine.EditorServices.ScreenEditor.DocumentModel.UIScreenDocument ScreenDocument { get; set; }

    /// <summary>The command stack screen sets run on, as the editor's screen panel does; bound to the history context of the screen.</summary>
    public CasaEngine.EditorServices.ScreenEditor.Commands.UICommandStack ScreenStack { get; set; }

    public CasaEngine.EditorServices.ScreenEditor.DocumentModel.UIScreenDocument GetScreenDocument(Guid assetId) => ScreenDocument;

    public bool TrySetScreenProperty(Guid assetId, CasaEngine.EditorServices.ScreenEditor.DocumentModel.UIScreenNode node, string property, string value, out string error)
    {
        ScreenStack.Execute(new CasaEngine.EditorServices.ScreenEditor.Commands.SetPropertyCommand(node, property, value));
        error = null;
        return true;
    }

    public List<string> CreatedSounds { get; } = new();

    public CasaEngine.Framework.Audio.SoundAsset SoundAsset { get; set; }

    public bool SoundModified { get; set; }

    public bool CreateSoundAsset(RemoteNewAssetFile file, out Guid assetId, out string error)
    {
        CreatedSounds.Add(file.RelativeFile);
        assetId = Guid.NewGuid();
        error = null;
        return true;
    }

    public CasaEngine.Framework.Audio.SoundAsset GetSoundAsset(Guid assetId) => SoundAsset;

    public bool IsSoundModified(Guid assetId) => SoundModified;

    /// <summary>Mirrors the sound panel: the change applies to the loaded sound and marks it modified.</summary>
    public bool TrySetSoundProperty(Guid assetId, Action<CasaEngine.Framework.Audio.SoundAsset> change, out string error)
    {
        change(SoundAsset);
        SoundModified = true;
        error = null;
        return true;
    }

    /// <summary>An entity asset "open in its panel": a real entity, the file the panel loaded and the panel's history context.</summary>
    public sealed class EntityAssetPanel
    {
        public Entity Entity { get; init; }

        public string LoadedFile { get; set; }

        public string PanelId { get; init; }

        public CasaEngine.Editor.History.EditorHistoryContext Context { get; init; }
    }

    /// <summary>The open entity asset panels, by asset id.</summary>
    public Dictionary<Guid, EntityAssetPanel> EntityAssets { get; } = new();

    public bool EntityAssetOpenFails { get; set; }

    /// <summary>Calls of the entity asset members below (the open, the save and the history context are recorded elsewhere).</summary>
    public int EntityAssetCalls { get; private set; }

    public List<(Guid AssetId, EntityComponent Component)> SelectedEntityAssetComponents { get; } = new();

    /// <summary>Registers an open entity asset panel with the editor's panel id and an <c>Entity</c> history context.</summary>
    public EntityAssetPanel AddEntityAsset(Guid assetId, Entity entity, string loadedFile)
    {
        string panelId = CasaEngine.Editor.Workspaces.EditorPanelIds.EntityAssetDocumentPrefix + assetId.ToString("N");
        var panel = new EntityAssetPanel
        {
            Entity = entity,
            LoadedFile = loadedFile,
            PanelId = panelId,
            Context = new CasaEngine.Editor.History.EditorHistoryContext(CasaEngine.Editor.History.EditorHistoryContextKind.Entity, panelId),
        };
        EntityAssets[assetId] = panel;
        return panel;
    }

    public Entity GetEntityAsset(Guid assetId)
    {
        EntityAssetCalls++;
        return EntityAssets.TryGetValue(assetId, out EntityAssetPanel panel) ? panel.Entity : null;
    }

    public string GetEntityAssetLoadedFile(Guid assetId)
    {
        EntityAssetCalls++;
        return EntityAssets.TryGetValue(assetId, out EntityAssetPanel panel) ? panel.LoadedFile : null;
    }

    /// <summary>The real dirty state of the panel's context, as the panel's <c>IsDirty</c> reads it.</summary>
    public bool IsEntityAssetModified(Guid assetId)
    {
        EntityAssetCalls++;
        return EntityAssets.TryGetValue(assetId, out EntityAssetPanel panel)
            && CasaEngine.Editor.History.EditorDirtyStateService.Current.IsDirty(panel.Context);
    }

    public void SelectEntityAssetComponent(Guid assetId, EntityComponent component)
    {
        EntityAssetCalls++;
        SelectedEntityAssetComponents.Add((assetId, component));
    }

    /// <summary>The files <see cref="CreateEntityAsset"/> was asked to create, with the id it answered (empty on failure).</summary>
    public List<(string RelativeFile, Guid AssetId)> CreatedEntityAssets { get; } = new();

    /// <summary>When set, <see cref="CreateEntityAsset"/> fails with this error.</summary>
    public string CreateEntityAssetError { get; set; }

    /// <summary>Records the requested file and answers a fresh id, like <see cref="CreateSoundAsset"/>; nothing is written.</summary>
    public bool CreateEntityAsset(RemoteNewAssetFile file, out Guid assetId, out string error)
    {
        assetId = CreateEntityAssetError == null ? Guid.NewGuid() : Guid.Empty;
        CreatedEntityAssets.Add((file.RelativeFile, assetId));
        error = CreateEntityAssetError;
        return error == null;
    }

    private EntityAssetPanel FindEntityAsset(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(ProjectDirectory))
        {
            return null;
        }

        string relative = Path.GetRelativePath(ProjectDirectory, fullPath);
        CasaEngine.Framework.Assets.AssetInfo info = CasaEngine.Framework.Assets.AssetCatalog.GetByFileName(relative)
            ?? CasaEngine.Framework.Assets.AssetCatalog.GetByFileName(relative.Replace('\\', '/'));
        return info != null && EntityAssets.TryGetValue(info.Id, out EntityAssetPanel panel) ? panel : null;
    }
}
