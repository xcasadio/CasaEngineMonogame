using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Particles;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Effects;
using CasaEngine.EditorServices.History;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Serialization;
using CasaEngine.Framework.Scene.World;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

public sealed class ParticleAssetInspectorPanel : IDisposable
{
    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "particle";

    /// <summary>Editor key of the texture selector of an emitter, narrowed to the texture assets.</summary>
    internal const string TextureEditorKey = "particle-texture";
    internal const string ModelEditorKey = "particle-static-model";

    /// <summary>What a new emitter and a new burst hold: the value a row goes back to when it is reset.</summary>
    private static readonly ParticleEmitterDefinition Defaults = new();
    private static readonly ParticleBurst DefaultBurst = new();
    private static readonly ParticleForce DefaultForce = new();

    private readonly MGWindow _window;
    private readonly ParticlePreviewViewport _particlePreview;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly IWindowInputSource _windowInputSource;
    private WorldViewportPanel _viewportPanel;

    private MGDockPanel _root;
    private MGElement _documentContent;
    private MGElement _workspaceContent;
    internal SystemOverviewCanvas SystemOverview { get; private set; }
    private MGTextBlock _headerText;
    private MGTextBlock _sourceText;
    private MGTextBlock _statusText;
    private MGTextBlock _problemsText;
    private MGInspector _inspector;

    private ParticleEffectAsset _particleAsset;
    private string _loadedRelativePath;
    private Guid _loadedCatalogId;
    private string _historyContextId;
    private string _savedSnapshot;
    private bool _isDirty;

    public ParticleAssetInspectorPanel(MGWindow window)
    {
        _window = window;
        Selection = new EffectDocumentSelection(RevealSelection);
    }

    private void RevealSelection() => Selection.Reveal(_inspector, scrollToGroup: true);

    /// <param name="windowInputSource">The window input of the editor, needed by the standard viewport; null shows no viewport.</param>
    internal ParticleAssetInspectorPanel(MGWindow window, HostedEditorGameAdapter editorRuntime, GraphicsDevice graphicsDevice, IWindowInputSource windowInputSource = null)
        : this(window)
    {
        _editorRuntime = editorRuntime;
        _graphicsDevice = graphicsDevice;
        _windowInputSource = windowInputSource;
        _particlePreview = new ParticlePreviewViewport(window, editorRuntime);
    }

    public ParticleEffectAsset LoadedParticleAsset => _particleAsset;

    internal EffectDocumentSelection Selection { get; }

    public string LoadedRelativePath => _loadedRelativePath;

    public bool IsDirty => _isDirty;

    public event Action<ParticleAssetInspectorPanel> DirtyStateChanged;
    internal event Action TimelineDataChanged;
    internal ParticlePreviewViewport Preview => _particlePreview;

    internal Guid GetBurstTrackId(int emitterIndex) => Selection.GetId($"{EmitterPrefix}{emitterIndex}{BurstPath}");
    internal Guid GetBurstId(int emitterIndex, int burstIndex) => Selection.GetId($"{EmitterPrefix}{emitterIndex}{BurstPath}/burst{burstIndex}");
    internal Guid GetLifetimeCurveId(int emitterIndex) => Selection.GetId($"{EmitterPrefix}{emitterIndex}/{CurvesId}/sizecurve");

    /// <summary>The inspector control of the panel, created by <see cref="CreateContent"/>. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _headerText = new MGTextBlock(_window, "[b]Particle Inspector[/b]")
        {
            Margin = new Thickness(8, 6, 8, 4),
            WrapText = true,
        };

        _sourceText = new MGTextBlock(_window, "No particle asset loaded.")
        {
            Margin = new Thickness(8, 0, 8, 4),
            Opacity = 0.8f,
            WrapText = true,
        };

        _statusText = new MGTextBlock(_window, "Open a .particle asset from the Content Browser.")
        {
            Margin = new Thickness(8, 0, 8, 8),
            Opacity = 0.7f,
            WrapText = true,
        };

        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            Margin = new Thickness(8, 0, 8, 8),
        };
        toolbar.TryAddChild(CreateButton("Save", SaveLoadedAsset));
        toolbar.TryAddChild(CreateButton("Reload", ReloadLoadedAsset));

        // The asset and emitter fields: one inspector, kept for the panel's lifetime, with its own scrolling and search.
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = CreateEditorRegistry(),
            Margin = new Thickness(6, 0, 6, 6),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);
        Selection.ObserveInspectorRows(_inspector);

        _root = new MGDockPanel(_window);
        _root.TryAddChild(_headerText, Dock.Top);
        _root.TryAddChild(_sourceText, Dock.Top);
        _root.TryAddChild(_statusText, Dock.Top);
        _root.TryAddChild(toolbar, Dock.Top);
        if (_particlePreview != null)
        {
            // The status, metrics and playback options of the preview (ADR-0307); the view keeps only the playback buttons.
            _root.TryAddChild(_particlePreview.CreateInspectorSection(), Dock.Top);
        }

        _root.TryAddChild(_inspector, Dock.Top);

        RefreshInspector();
        return _root;
    }

    internal MGElement CreateWorkspaceContent()
    {
        if (_workspaceContent == null)
        {
            SystemOverview = new SystemOverviewCanvas(_window, Selection, ReleaseInputIfOutside);
            _workspaceContent = SystemOverview.CreateWorkspace(CreateDocumentContent());
            TimelineDataChanged += RefreshSystemOverview;
            RefreshSystemOverview();
        }

        return _workspaceContent;
    }

    private void RefreshSystemOverview()
    {
        if (_particleAsset == null)
        {
            return;
        }

        var nodes = new SystemOverviewCanvas.Node[Selection.Entries.Count];
        for (int i = 0; i < nodes.Length; i++)
        {
            var entry = Selection.Entries[i];
            string path = EmitterPrefix + i;
            var rows = new SystemOverviewCanvas.Row[EmitterGroups.Length];
            for (int j = 0; j < rows.Length; j++)
            {
                var (id, label) = EmitterGroups[j];
                rows[j] = new SystemOverviewCanvas.Row(Selection.GetId(path + "/" + id), label);
            }

            nodes[i] = new SystemOverviewCanvas.Node(entry.Id, entry.Label, rows);
        }

        SystemOverview.SetComposition(Selection.GetId("asset"),
            string.IsNullOrWhiteSpace(_particleAsset.Name) ? "Particle Effect" : _particleAsset.Name, nodes);
    }

    /// <summary>
    /// The content of the tab: the playback buttons above the preview world of the effect in the standard viewport
    /// (ADR-0307), which frames the effect when it opens; the camera is the editor camera, framed again with F. Built on first call.
    /// </summary>
    public MGElement CreateDocumentContent()
    {
        if (_documentContent != null)
        {
            return _documentContent;
        }

        if (_particlePreview != null && _windowInputSource != null)
        {
            // A click selects the effect (its emitter shapes are then drawn highlighted); it cannot be moved.
            _viewportPanel = new WorldViewportPanel(_window, _graphicsDevice, _editorRuntime, _windowInputSource)
            {
                EnablePreviewSelection = true,
                EnablePreviewGizmo = false,
                PreviewSubject = () => _particlePreview.PreviewEntity,
                PreviewParticleForce = () => SelectedForce is { } force && _particlePreview.PreviewEntity?.RootComponent is { } root
                    ? (force, root.WorldMatrixWithScale)
                    : null,
            };

            var documentRoot = new MGDockPanel(_window);
            documentRoot.TryAddChild(_particlePreview.CreatePlaybackToolbar(FrameParticlePreview), Dock.Top);
            documentRoot.TryAddChild(_viewportPanel.CreateContent(), Dock.Top);
            _viewportPanel.SetWorldOverride(_particlePreview.GetOrCreatePreviewWorld());
            _viewportPanel.SetEnvironmentOverride(_particlePreview.EnvironmentOverride);
            _particlePreview.Background.Changed += () => _viewportPanel.SetEnvironmentOverride(_particlePreview.EnvironmentOverride);
            FrameParticlePreview();
            _documentContent = documentRoot;
            return _documentContent;
        }

        _documentContent = new MGTextBlock(_window, "Particle preview unavailable.")
        {
            Margin = new Thickness(8, 6, 8, 4),
            Opacity = 0.75f,
            WrapText = true,
        };
        return _documentContent;
    }

    /// <summary>Routes the input of the frame to the standard viewport; no-op while the viewport is not built.</summary>
    public void UpdateInput(GameTime gameTime, bool editorShellCapturesKeyboard = false, bool editorShellBlocksPointer = false)
    {
        _viewportPanel?.UpdateInput(gameTime, editorShellCapturesKeyboard, editorShellBlocksPointer);
    }

    /// <summary>Releases the input of the standard viewport when a press lands outside it; no-op while it is not built.</summary>
    public void ReleaseInputIfOutside(Point position)
    {
        _viewportPanel?.ReleaseInputIfOutside(position);
    }

    /// <summary>Binds the standard viewport before the hosted runtime draws; no-op while it is not built.</summary>
    public void DrawViewport(GameTime gameTime)
    {
        _viewportPanel?.DrawViewport(gameTime);
    }

    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);
        _historyContextId = historyContextId;
    }

    public void LoadAsset(ParticleEffectAsset particleAsset, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(particleAsset);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        // Text typed but not committed yet belongs to the document it was typed for, not to the one being loaded.
        _inspector?.CommitPendingEdit();
        _particleAsset = particleAsset;
        Selection.Reset();
        BuildSelectionProjection();
        Selection.Publish();
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _loadedCatalogId = OpenAssetFile.CatalogIdOf(_loadedRelativePath);
        _savedSnapshot = SerializeParticleAsset(particleAsset);
        _particlePreview?.LoadAsset(particleAsset, fullPath);
        // A reloaded effect may have other emitters, so the view frames it again, as when the tab opens.
        FrameParticlePreview();
        SetDirty(false);

        if (TryGetHistoryContext(out var historyContext))
        {
            EditorHistoryService.Current.Clear(historyContext);
            EditorDirtyStateService.Current.MarkSaved(historyContext);
        }

        RefreshInspector();
        TimelineDataChanged?.Invoke();
    }

    public bool ReloadFromDisk()
    {
        if (string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            return false;
        }

        if (IsDirty)
        {
            SetStatus($"Unsaved changes kept for {_loadedRelativePath}");
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        if (!TryLoadAsset(fullPath, out var particleAsset))
        {
            return false;
        }

        LoadAsset(particleAsset, fullPath);
        return true;
    }

    private void FrameParticlePreview()
    {
        if (_viewportPanel != null && _particlePreview != null)
        {
            _viewportPanel.FocusBounds(_particlePreview.GetFocusBounds());
        }
    }

    public bool TrySaveLoadedAsset(out string errorMessage)
        => TrySaveLoadedAsset(out errorMessage, force: false);

    /// <summary>Writes the asset to its file. False, with a message, when it cannot be saved. With <paramref name="force"/>
    /// false, an unmodified panel is left alone and reported saved; with true, the file is always written (the caller
    /// has decided the document is modified by a source other than this panel's own flag).</summary>
    public bool TrySaveLoadedAsset(out string errorMessage, bool force)
    {
        errorMessage = null;

        if (_particleAsset == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No particle asset is loaded.";
            return false;
        }

        if (!force && !IsDirty)
        {
            SetStatus($"Already saved {_loadedRelativePath}");
            return true;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out errorMessage))
        {
            SetStatus(errorMessage);
            return false;
        }

        try
        {
            // Do not write a draft the strict asset reader would refuse on reopening.
            new ParticleEffectAsset().Load(JsonHelper.ParseObject(SerializeParticleAsset(_particleAsset)));
            EditorAssetWriterService.SaveAsset(_loadedRelativePath, _particleAsset, EditorAssetSaveSource.ParticleEffectEditorPanel);
            _savedSnapshot = SerializeParticleAsset(_particleAsset);
            SetDirty(false);

            if (TryGetHistoryContext(out var historyContext))
            {
                EditorDirtyStateService.Current.MarkSaved(historyContext);
            }

            RefreshStatusText();
            SetStatus($"Saved {_loadedRelativePath}");
            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            errorMessage = exception.Message;
            SetStatus($"Failed to save {_loadedRelativePath}: {exception.Message}");
            return false;
        }
    }

    public IReadOnlyList<string> GetAutomationStateSnapshot()
    {
        if (_particleAsset == null)
        {
            return Array.Empty<string>();
        }

        var result = new List<string>
        {
            $"Name: {_particleAsset.Name}",
            $"Path: {_loadedRelativePath ?? "<none>"}",
            $"Dirty: {IsDirty}",
            $"Emitters: {_particleAsset.Emitters.Count}",
        };

        for (int emitterIndex = 0; emitterIndex < _particleAsset.Emitters.Count; emitterIndex++)
        {
            var emitter = _particleAsset.Emitters[emitterIndex];
            result.Add(string.Create(CultureInfo.InvariantCulture,
                    $"Emitter[{emitterIndex}]: {emitter.Name}, enabled={emitter.Enabled}, duration={emitter.Duration:0.###}, looping={emitter.Looping}, max={emitter.MaxParticles}, rate={emitter.Emission.RateOverTime:0.###}, shape={emitter.Shape.ShapeType}, blend={emitter.Renderer.BlendMode}, flipbook={emitter.Renderer.Flipbook.Columns}x{emitter.Renderer.Flipbook.Rows}/{emitter.Renderer.Flipbook.FrameCount} fps={emitter.Renderer.Flipbook.FramesPerSecond:0.###}"));
            result.Add($"Emitter[{emitterIndex}] Curves: size={DescribeCurve(emitter.Simulation.SizeOverLifetime)}, alpha={DescribeCurve(emitter.Simulation.AlphaOverLifetime)}, velocity={DescribeCurve(emitter.Simulation.VelocityOverLifetime)}");
            result.Add($"Emitter[{emitterIndex}] Gradients: start={DescribeGradient(emitter.Initial.StartColor)}, color={DescribeGradient(emitter.Simulation.ColorOverLifetime)}");
        }

        var previewStates = _particlePreview?.GetAutomationStateSnapshot() ?? Array.Empty<string>();
        for (int stateIndex = 0; stateIndex < previewStates.Count; stateIndex++)
        {
            result.Add($"Preview {previewStates[stateIndex]}");
        }

        return result;
    }

    public World GetOrCreatePreviewWorld()
    {
        return _particlePreview?.GetOrCreatePreviewWorld();
    }

    public void Update(GameTime gameTime)
    {
        _particlePreview?.Update(gameTime);
    }

    /// <summary>The loaded particle effect, read by the remote commands (ADR-0093); null when nothing is loaded.</summary>
    public ParticleEffectAsset LoadedAsset => _particleAsset;

    /// <summary>
    /// Sets a property from its automation text form (<c>emitterN.key</c>, <c>asset.key</c> or a key of emitter 0)
    /// through this panel's undo history, without saving (ADR-0093 P5). <paramref name="validate"/> receives the
    /// normalised key and the text and returns null when the value is allowed, otherwise the reason.
    /// </summary>
    public bool TryApplyPropertyValue(string propertyKey, string rawValue, Func<string, string, string> validate, out string error)
    {
        ArgumentNullException.ThrowIfNull(validate);
        if (_particleAsset == null)
        {
            error = "No particle asset loaded.";
            return false;
        }

        if (!TryResolveAutomationPropertyTarget(propertyKey ?? string.Empty, out _, out string normalizedProperty, out error))
        {
            return false;
        }

        error = validate(normalizedProperty, rawValue ?? string.Empty);
        if (error != null)
        {
            return false;
        }

        if (!TryApplyAutomationProperty(propertyKey, rawValue ?? string.Empty, out string statusMessage))
        {
            error = string.IsNullOrEmpty(statusMessage) ? $"Unable to apply '{propertyKey}'." : statusMessage;
            return false;
        }

        error = null;
        return true;
    }

    public void Dispose()
    {
        TimelineDataChanged -= RefreshSystemOverview;
        Selection.Reset();
        // The viewport goes first: it stops showing the preview world before the world is released.
        _viewportPanel?.Dispose();
        _viewportPanel = null;
        _particlePreview?.Dispose();
    }

    public static bool TryLoadAsset(string fullPath, out ParticleEffectAsset particleAsset)
    {
        particleAsset = new ParticleEffectAsset();

        if (!File.Exists(fullPath)
            || !Path.GetExtension(fullPath).Equals(Constants.FileNameExtensions.Particle, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var document = JsonHelper.ParseObject(File.ReadAllText(fullPath));
            if (document["emitters"] is not JArray)
            {
                Logs.WriteWarning($"The particle effect '{fullPath}' does not open: it has no 'emitters' list.");
                return false;
            }

            particleAsset.Load(document);
            particleAsset.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);

            var assetInfo = AssetCatalog.GetByFileName(particleAsset.FileName)
                            ?? AssetCatalog.GetByFileName(particleAsset.FileName.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (assetInfo != null)
            {
                particleAsset.Name = assetInfo.Name;
                particleAsset.AssetId = assetInfo.Id;
                particleAsset.FileName = assetInfo.FileName;
            }
            else
            {
                particleAsset.AssetId = particleAsset.Id;
            }

            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteWarning($"The particle effect '{fullPath}' does not open: {exception.Message}");
            return false;
        }
    }

    private void SaveLoadedAsset()
    {
        if (!TrySaveLoadedAsset(out string errorMessage) && !string.IsNullOrWhiteSpace(errorMessage))
        {
            SetStatus(errorMessage);
        }
    }

    private void ReloadLoadedAsset()
    {
        if (!ReloadFromDisk())
        {
            SetStatus("Unable to reload particle asset.");
        }
    }

    private void RefreshInspector()
    {
        if (_inspector == null || _headerText == null || _sourceText == null || _statusText == null)
        {
            return;
        }

        if (_particleAsset == null)
        {
            _headerText.Text = "[b]Particle Inspector[/b]";
            _sourceText.Text = "No particle asset loaded.";
            _statusText.Text = "Open a .particle asset from the Content Browser.";
            _inspector.Tree = InspectorTree.Empty;
            return;
        }

        RefreshHeaderText();
        RefreshSourceText();
        RefreshStatusText();

        var builder = new InspectorBuilder();
        var assetCategory = builder.Category("asset", "Asset");
        assetCategory.Property(
            "name",
            CreateProperty(
                "Name",
                () => _particleAsset.Name ?? string.Empty,
                value =>
                {
                    _particleAsset.Name = string.IsNullOrWhiteSpace(value) ? "Particle Effect" : value;
                    RefreshHeaderText();
                },
                "Particle Effect"),
            "Name");
        // The seed of the random numbers of the effect; the field shows seeds up to the largest whole number the row can hold.
        assetCategory.Property(
            "seed",
            CreateInt("Seed", () => (int)Math.Min(_particleAsset.Seed, int.MaxValue), 0, int.MaxValue, value => _particleAsset.Seed = (uint)value, (int)ParticleEffectAsset.DefaultSeed),
            "Seed");

        var emitters = builder.Category("emitters", $"Emitters ({_particleAsset.Emitters.Count})");
        emitters.CustomRow("add", CreateButton("Add Emitter", AddEmitter), spansRow: true);
        if (_particleAsset.Emitters.Count == 0)
        {
            emitters.Header("none", "No emitters in asset.");
        }

        for (int emitterIndex = 0; emitterIndex < _particleAsset.Emitters.Count; emitterIndex++)
        {
            BuildEmitterGroup(emitters, _particleAsset.Emitters[emitterIndex], emitterIndex);
        }

        var problems = builder.Category("problems", "Problems");
        if (_particlePreview != null)
        {
            problems.CustomRow("state", _particlePreview.CreateProblemsText(), spansRow: true);
        }
        else
        {
            _problemsText = new MGTextBlock(_window, GetDocumentProblems()) { WrapText = true };
            problems.CustomRow("state", _problemsText, spansRow: true);
        }

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
        Selection.Reveal(_inspector);
    }

    private const string EmitterPrefix = "emitters/emitter";
    private const string EmissionId = "emission";
    private const string CurvesId = "curves";
    private const string BurstPath = "/" + EmissionId + "/bursts";
    private static readonly (string Id, string Label) EmissionGroup = (EmissionId, "Emission");
    private static readonly (string Id, string Label) ShapeGroup = ("shape", "Shape");
    private static readonly (string Id, string Label) InitializationGroup = ("initialization", "Initialization");
    private static readonly (string Id, string Label) SimulationGroup = ("simulation", "Simulation");
    private static readonly (string Id, string Label) ForcesGroup = ("forces", "Forces");
    private static readonly (string Id, string Label) CollisionGroup = ("collision", "Collision");
    private static readonly (string Id, string Label) SubEmittersGroup = ("subemitters", "Sub Emitters");
    private static readonly (string Id, string Label) RenderingGroup = ("rendering", "Rendering");
    private static readonly (string Id, string Label) TrailGroup = ("trail", "Trail");
    private static readonly (string Id, string Label) CurvesGroup = (CurvesId, "Curves");
    private static readonly (string Id, string Label)[] EmitterGroups =
        [EmissionGroup, ShapeGroup, InitializationGroup, SimulationGroup, ForcesGroup, CollisionGroup, SubEmittersGroup, RenderingGroup, TrailGroup, CurvesGroup];

    private static string EmitterTitle(ParticleEmitterDefinition emitter, int index) =>
        string.IsNullOrWhiteSpace(emitter.Name) ? $"{index + 1}. Emitter {index + 1}" : $"{index + 1}. {emitter.Name}";

    private void BuildSelectionProjection()
    {
        Selection.BeginProjection();
        Selection.Add("asset");
        for (int index = 0; index < _particleAsset.Emitters.Count; index++)
        {
            var emitter = _particleAsset.Emitters[index];
            string path = EmitterPrefix + index;
            Selection.AddEntry(path, EmitterTitle(emitter, index));
            foreach (var (id, _) in EmitterGroups)
            {
                Selection.Add(path + "/" + id);
            }

            AddKeyPaths(path + BurstPath, "burst", emitter.Emission.Bursts.Count);
            for (int force = 0; force < emitter.Simulation.Forces.Count; force++)
            {
                string forcePath = GetForcePath(index, force);
                Selection.Add(forcePath);
                AddKeyPaths(forcePath + "/" + ForceCurveId, "key", emitter.Simulation.Forces[force].OverLifetime?.Keys.Count ?? 0);
            }

            if (emitter.Trail is { } trail)
            {
                AddKeyPaths(path + "/" + TrailGroup.Id + "/" + TrailWidthCurveId, "key", trail.WidthOverTrail?.Keys.Count ?? 0);
                AddGradientPaths(path + "/" + TrailGroup.Id + "/" + TrailGradientId, trail.ColorOverTrail);
            }

            string curvesPath = path + "/" + CurvesId;
            AddKeyPaths(curvesPath + "/flipbookcurve", "key", emitter.Renderer.Flipbook.FrameOverLifetime?.Keys.Count ?? 0);
            AddKeyPaths(curvesPath + "/sizecurve", "key", emitter.Simulation.SizeOverLifetime?.Keys.Count ?? 0);
            AddKeyPaths(curvesPath + "/alphacurve", "key", emitter.Simulation.AlphaOverLifetime?.Keys.Count ?? 0);
            AddKeyPaths(curvesPath + "/velocitycurve", "key", emitter.Simulation.VelocityOverLifetime?.Keys.Count ?? 0);
            if (emitter.Renderer.RenderMode == ParticleRenderMode.Mesh)
            {
                AddKeyPaths(curvesPath + "/" + MeshAngularVelocityCurveId, "key", emitter.Simulation.MeshAngularVelocityOverLifetime?.Keys.Count ?? 0);
            }

            AddGradientPaths(curvesPath + "/startgradient", emitter.Initial.StartColor);
            AddGradientPaths(curvesPath + "/colorlifetime", emitter.Simulation.ColorOverLifetime);
        }

        Selection.EndProjection();
    }

    private void AddKeyPaths(string path, string kind, int count)
    {
        Selection.Add(path);
        for (int index = 0; index < count; index++)
        {
            Selection.Add($"{path}/{kind}{index}");
        }
    }

    private void AddGradientPaths(string path, ColorGradient gradient)
    {
        AddKeyPaths(path, "color", gradient?.ColorKeys.Count ?? 0);
        AddKeyPaths(path, "alpha", gradient?.AlphaKeys.Count ?? 0);
    }

    /// <summary>One group per emitter: its numbers, enums, colors and texture as properties, its bursts as a group each, and its
    /// curves and gradients as custom rows. Every row writes through <see cref="ApplyChange"/>.</summary>
    private void BuildEmitterGroup(InspectorNodeBuilder emitters, ParticleEmitterDefinition emitter, int emitterIndex)
    {
        string path = EmitterPrefix + emitterIndex;
        var group = emitters.Group($"emitter{emitterIndex}", EmitterTitle(emitter, emitterIndex));
        group.CustomRow("remove", CreateButton("Remove", () => RemoveEmitter(emitterIndex)), "Emitter", spansRow: false);
        var move = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
        move.TryAddChild(CreateCompactButton("Move up", () => MoveEmitter(emitterIndex, -1)));
        move.TryAddChild(CreateCompactButton("Move down", () => MoveEmitter(emitterIndex, 1)));
        group.CustomRow("move", move, spansRow: true);

        group.Property("name", CreateProperty("Emitter Name", () => emitter.Name ?? string.Empty, value => emitter.Name = value, Defaults.Name, refreshInspector: true), "Emitter Name");
        group.Property("enabled", CreateProperty("Enabled", () => emitter.Enabled, value => emitter.Enabled = value, Defaults.Enabled), "Enabled");

        var emission = group.Group(EmissionGroup.Id, EmissionGroup.Label);
        emission.Property("duration", CreateFloat("Duration", () => emitter.Duration, 0.01f, 3600f, 0.1f, value => emitter.Duration = value, Defaults.Duration), "Duration");
        emission.Property("startdelay", CreateFloat("Start Delay", () => emitter.StartDelay, 0f, float.MaxValue, 0.1f, value => emitter.StartDelay = value, Defaults.StartDelay),
            "Start Delay", "Seconds before this emitter starts emitting.");
        emission.Property("looping", CreateProperty("Looping", () => emitter.Looping, value => emitter.Looping = value, Defaults.Looping), "Looping");
        emission.Property("maxparticles", CreateInt("Max Particles", () => emitter.MaxParticles, 1, 100000, value => emitter.MaxParticles = value, Defaults.MaxParticles), "Max Particles");
        emission.Property("rate", CreateFloat("Rate", () => emitter.Emission.RateOverTime, 0f, 100000f, 1f, value => emitter.Emission.RateOverTime = value, Defaults.Emission.RateOverTime), "Rate");
        BuildBurstGroup(emission, emitter, emitterIndex);

        var shape = group.Group(ShapeGroup.Id, ShapeGroup.Label);
        shape.Property("shape", CreateProperty("Shape", () => emitter.Shape.ShapeType, value => emitter.Shape.ShapeType = value, Defaults.Shape.ShapeType), "Shape");
        shape.Property("shapearc", CreateFloat("Shape Arc", () => emitter.Shape.ArcDegrees, 0.01f, 360f, 1f, value => emitter.Shape.ArcDegrees = value, Defaults.Shape.ArcDegrees), "Shape Arc");
        shape.Property("shaperotation", CreateVector3("Shape Rotation", () => emitter.Shape.RotationDegrees, value => emitter.Shape.RotationDegrees = value, Defaults.Shape.RotationDegrees, -3600f, 3600f, 1d), "Shape Rotation");
        shape.Property("directionfromangle", CreateProperty("Direction From Angle", () => emitter.Shape.DirectionFromAngle, value => emitter.Shape.DirectionFromAngle = value, Defaults.Shape.DirectionFromAngle), "Direction From Angle");

        var initialization = group.Group(InitializationGroup.Id, InitializationGroup.Label);
        initialization.Property("lifetimemin", CreateFloat("Lifetime Min", () => emitter.Initial.Lifetime.Min, 0.001f, 3600f, 0.1f, value => emitter.Initial.Lifetime = new FloatRange(value, emitter.Initial.Lifetime.Max), Defaults.Initial.Lifetime.Min), "Lifetime Min");
        initialization.Property("lifetimemax", CreateFloat("Lifetime Max", () => emitter.Initial.Lifetime.Max, 0.001f, 3600f, 0.1f, value => emitter.Initial.Lifetime = new FloatRange(emitter.Initial.Lifetime.Min, value), Defaults.Initial.Lifetime.Max), "Lifetime Max");
        initialization.Property("speedmin", CreateFloat("Speed Min", () => emitter.Initial.Speed.Min, 0f, 100000f, 0.1f, value => emitter.Initial.Speed = new FloatRange(value, emitter.Initial.Speed.Max), Defaults.Initial.Speed.Min), "Speed Min");
        initialization.Property("speedmax", CreateFloat("Speed Max", () => emitter.Initial.Speed.Max, 0f, 100000f, 0.1f, value => emitter.Initial.Speed = new FloatRange(emitter.Initial.Speed.Min, value), Defaults.Initial.Speed.Max), "Speed Max");
        initialization.Property("velocityaddmin", CreateVector3("Velocity Add Min", () => emitter.Initial.VelocityAdd.Min, value => emitter.Initial.VelocityAdd = new Vector3Range(value, emitter.Initial.VelocityAdd.Max), Defaults.Initial.VelocityAdd.Min, -100000f, 100000f, 0.1d), "Velocity Add Min");
        initialization.Property("velocityaddmax", CreateVector3("Velocity Add Max", () => emitter.Initial.VelocityAdd.Max, value => emitter.Initial.VelocityAdd = new Vector3Range(emitter.Initial.VelocityAdd.Min, value), Defaults.Initial.VelocityAdd.Max, -100000f, 100000f, 0.1d), "Velocity Add Max");
        BuildGrid(initialization, "meshyaw", "Mesh Yaw (degrees)", "Off: no additional yaw about simulation Y.",
            () => emitter.Initial.MeshYawDegrees, value => emitter.Initial.MeshYawDegrees = value);
        bool isMesh = emitter.Renderer.RenderMode == ParticleRenderMode.Mesh;
        if (isMesh)
        {
            AddVector3RangeRows(initialization, "meshrotation", "Mesh Rotation", "degrees", 3600f, 1d,
                "The X, Y and Z angles each particle draws at birth, on top of its yaw.",
                () => emitter.Initial.MeshRotationDegrees, value => emitter.Initial.MeshRotationDegrees = value);
            AddVector3RangeRows(initialization, "meshangularvelocity", "Mesh Angular Velocity", "degrees/s", 100000f, 5d,
                "The direction of the drawn vector is the axis the model turns around, its length the speed.",
                () => emitter.Initial.MeshAngularVelocity, value => emitter.Initial.MeshAngularVelocity = value);
        }

        BuildGrid(initialization, "velocityxgrid", "Velocity X Grid (m/s)", "Off: use the continuous X range above.",
            () => emitter.Initial.VelocityAddXGrid, value => emitter.Initial.VelocityAddXGrid = value);
        BuildGrid(initialization, "velocityygrid", "Velocity Y Grid (m/s)", "Off: use the continuous Y range above.",
            () => emitter.Initial.VelocityAddYGrid, value => emitter.Initial.VelocityAddYGrid = value);
        BuildGrid(initialization, "velocityzgrid", "Velocity Z Grid (m/s)", "Off: use the continuous Z range above.",
            () => emitter.Initial.VelocityAddZGrid, value => emitter.Initial.VelocityAddZGrid = value);
        initialization.Property("sizemin", CreateVector2("Size Min", () => emitter.Initial.Size.Min, value => emitter.Initial.Size = new Vector2Range(value, emitter.Initial.Size.Max), Defaults.Initial.Size.Min), "Size Min");
        initialization.Property("sizemax", CreateVector2("Size Max", () => emitter.Initial.Size.Max, value => emitter.Initial.Size = new Vector2Range(emitter.Initial.Size.Min, value), Defaults.Initial.Size.Max), "Size Max");
        initialization.Property("uniformsize", CreateProperty("Uniform Size", () => emitter.Initial.UniformSize, value => emitter.Initial.UniformSize = value, Defaults.Initial.UniformSize), "Uniform Size");
        string curvesPath = path + "/" + CurvesId;
        initialization.Property(
            "color",
            CreateProperty("Color", () => GetGradientPreviewColor(emitter.Initial.StartColor), value =>
            {
                ForgetGradientKeys(curvesPath + "/startgradient", emitter.Initial.StartColor);
                emitter.Initial.StartColor = ColorGradient.Constant(value);
            }, GetGradientPreviewColor(Defaults.Initial.StartColor), refreshInspector: true),
            "Color");
        var simulation = group.Group(SimulationGroup.Id, SimulationGroup.Label);
        simulation.Property("damping", CreateVector3("Damping", () => emitter.Simulation.Damping, value => emitter.Simulation.Damping = value, Defaults.Simulation.Damping, 0f, 100000f, 0.1d), "Damping");
        simulation.Property("gravity", CreateVector3("Gravity", () => emitter.Simulation.Gravity, value => emitter.Simulation.Gravity = value,
            Defaults.Simulation.Gravity, -float.MaxValue, float.MaxValue, 0.1), "Gravity (m/s²)");
        simulation.Property("gravityscale", CreateFloat("Gravity Factor", () => emitter.Simulation.GravityScale, -float.MaxValue, float.MaxValue, 0.1f,
            value => emitter.Simulation.GravityScale = value, Defaults.Simulation.GravityScale), "Gravity Factor", "Unitless. Zero disables gravity.");
        simulation.Property("space", CreateProperty("Simulation Space", () => emitter.Simulation.SimulationSpace,
            value => emitter.Simulation.SimulationSpace = value, Defaults.Simulation.SimulationSpace, refreshInspector: true),
            "Simulation Space", "World is required for ground collision and for sub-emitter targets.");
        if (isMesh)
        {
            simulation.Property("meshangulardamping", CreateFloat("Mesh Angular Damping", () => emitter.Simulation.MeshAngularDamping, 0f, 100000f, 0.1f,
                value => emitter.Simulation.MeshAngularDamping = value, 0f), "Mesh Angular Damping", "Per second. Zero keeps the angular velocity.");
        }

        BuildForces(group.Group(ForcesGroup.Id, ForcesGroup.Label), emitter, emitterIndex);
        BuildCollision(group.Group(CollisionGroup.Id, CollisionGroup.Label), emitter);
        BuildSubEmitters(group.Group(SubEmittersGroup.Id, SubEmittersGroup.Label), emitter);

        var rendering = group.Group(RenderingGroup.Id, RenderingGroup.Label);
        rendering.Property("mode", CreateProperty("Render Mode", () => emitter.Renderer.RenderMode, value =>
        {
            emitter.Renderer.RenderMode = value;
            if (value != ParticleRenderMode.Mesh)
            {
                emitter.Renderer.ModelAssetId = Guid.Empty;
                emitter.ClearMeshRotation();
            }
            else
            {
                emitter.Renderer.BillboardPivot = Vector2.Zero;
            }

            if (value != ParticleRenderMode.StretchedBillboard)
            {
                emitter.Renderer.ClearStretch();
            }
        }, Defaults.Renderer.RenderMode, refreshInspector: true), "Render Mode",
            "Mesh needs a static model and read-only depth with Alpha, Additive or Subtractive blending. Quad textures, flipbook and mirroring must be off. "
            + "StretchedBillboard draws each quad along the motion of its particle.");
        rendering.Property("model", CreateProperty("Static Model", () => emitter.Renderer.ModelAssetId,
            value => emitter.Renderer.ModelAssetId = value, Guid.Empty).WithEditorKey(ModelEditorKey)
            .WithIsEnabled(() => emitter.Renderer.RenderMode == ParticleRenderMode.Mesh), "Static Model",
            "Mesh mode only. Textures come from the catalogued model.");
        if (isMesh)
        {
            rendering.Property("meshalignment", CreateProperty("Mesh Alignment", () => emitter.Renderer.MeshAlignment,
                value => emitter.Renderer.MeshAlignment = value, ParticleMeshAlignment.Emitter), "Mesh Alignment",
                "Emitter keeps the axes of the emitter. Velocity points the front of the model (-Z) along its motion. CameraPlane turns the model with each view.");
        }
        if (emitter.Renderer.RenderMode == ParticleRenderMode.StretchedBillboard)
        {
            rendering.Property("lengthscale", CreateFloat("Length Scale", () => emitter.Renderer.LengthScale, 0f, 100000f, 0.1f,
                value => emitter.Renderer.LengthScale = value, Defaults.Renderer.LengthScale), "Length Scale", "The length of the quad, in multiples of the size Y of the particle.");
            rendering.Property("speedscale", CreateFloat("Speed Scale", () => emitter.Renderer.SpeedScale, 0f, 100000f, 0.01f,
                value => emitter.Renderer.SpeedScale = value, Defaults.Renderer.SpeedScale), "Speed Scale (s)", "Seconds of motion added to the length: 0.05 adds 0.5 m at 10 m/s.");
            rendering.Property("stretchfrontcolor", CreateProperty("Stretch Front Color", () => emitter.Renderer.StretchFrontColor,
                value => emitter.Renderer.StretchFrontColor = value, Defaults.Renderer.StretchFrontColor), "Front Color", "Multiplies the color of the particle at the front of the quad.");
            rendering.Property("stretchbackcolor", CreateProperty("Stretch Back Color", () => emitter.Renderer.StretchBackColor,
                value => emitter.Renderer.StretchBackColor = value, Defaults.Renderer.StretchBackColor), "Back Color", "Multiplies the color of the particle at the back of the quad.");
        }

        rendering.Property(
            "texture",
            CreateProperty("Texture", () => emitter.Renderer.TextureAssetId, value => emitter.Renderer.TextureAssetId = value, Guid.Empty)
                .WithEditorKey(TextureEditorKey),
            "Texture");
        rendering.Property("blend", CreateProperty("Blend", () => emitter.Renderer.BlendMode, value => emitter.Renderer.BlendMode = value, Defaults.Renderer.BlendMode), "Blend");
        rendering.Property("flipbookcolumns", CreateInt("Flipbook Columns", () => emitter.Renderer.Flipbook.Columns, 1, 64, value => emitter.Renderer.Flipbook.Columns = value, Defaults.Renderer.Flipbook.Columns), "Flipbook Columns");
        rendering.Property("flipbookrows", CreateInt("Flipbook Rows", () => emitter.Renderer.Flipbook.Rows, 1, 64, value => emitter.Renderer.Flipbook.Rows = value, Defaults.Renderer.Flipbook.Rows), "Flipbook Rows");
        rendering.Property("flipbookframes", CreateInt("Flipbook Frames", () => emitter.Renderer.Flipbook.FrameCount, 1, 4096, value => emitter.Renderer.Flipbook.FrameCount = value, Defaults.Renderer.Flipbook.FrameCount), "Flipbook Frames");
        rendering.Property("randomframe", CreateProperty("Random Frame", () => emitter.Renderer.Flipbook.RandomStartFrame, value => emitter.Renderer.Flipbook.RandomStartFrame = value, Defaults.Renderer.Flipbook.RandomStartFrame), "Random Frame");
        BuildFlipbookRowRows(rendering, emitter);
        rendering.Property("flipxprobability", CreateFloat("Flip X Probability", () => emitter.Flip.XProbability, 0f, 1f, 0.05f, value => emitter.Flip.XProbability = value, Defaults.Flip.XProbability), "Flip X Probability");
        rendering.Property("flipyprobability", CreateFloat("Flip Y Probability", () => emitter.Flip.YProbability, 0f, 1f, 0.05f, value => emitter.Flip.YProbability = value, Defaults.Flip.YProbability), "Flip Y Probability");
        rendering.Property("cameraoffset", CreateFloat("Camera Offset", () => emitter.Renderer.CameraOffset, -1000f, 1000f, 0.05f, value => emitter.Renderer.CameraOffset = value, Defaults.Renderer.CameraOffset), "Camera Offset");
        string pivotError = null;
        rendering.Property("billboardpivot", new InspectorProperty<Vector2>(() => emitter.Renderer.BillboardPivot, value =>
            {
                if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
                {
                    pivotError = "Billboard Pivot components must be finite.";
                    SetStatus(pivotError);
                    return false;
                }

                pivotError = null;
                ApplyChange(() => emitter.Renderer.BillboardPivot = value, "Billboard Pivot");
                return true;
            })
            .WithDefaultValue(Vector2.Zero)
            .WithMetadata(new InspectorPropertyMetadata { Step = 0.05d })
            .WithIsEnabled(() => emitter.Renderer.RenderMode != ParticleRenderMode.Mesh)
            .WithErrorMessage(() => pivotError),
            "Billboard Pivot (size fractions)", "Anchored point from the center: +X right, +Y up; (0, -0.5) anchors the bottom edge. Follows the flipped image.");
        rendering.Property("flipbookfps", CreateFloat("Flipbook FPS", () => emitter.Renderer.Flipbook.FramesPerSecond, 0f, 240f, 1f, value => emitter.Renderer.Flipbook.FramesPerSecond = value, Defaults.Renderer.Flipbook.FramesPerSecond), "Flipbook FPS");

        BuildTrail(group.Group(TrailGroup.Id, TrailGroup.Label), emitter, path + "/" + TrailGroup.Id);

        var curves = group.Group(CurvesGroup.Id, CurvesGroup.Label);
        AddCurveRow(curves, curvesPath, "flipbookcurve", "Flipbook Curve", emitter.Renderer.Flipbook.FrameOverLifetime, value => emitter.Renderer.Flipbook.FrameOverLifetime = value);
        AddGradientRow(curves, curvesPath, "startgradient", "Start Gradient", emitter.Initial.StartColor, value => emitter.Initial.StartColor = value, atBirth: true);
        AddCurveRow(curves, curvesPath, "sizecurve", "Size Curve", emitter.Simulation.SizeOverLifetime, value => emitter.Simulation.SizeOverLifetime = value);
        AddCurveRow(curves, curvesPath, "alphacurve", "Alpha Curve", emitter.Simulation.AlphaOverLifetime, value => emitter.Simulation.AlphaOverLifetime = value);
        AddCurveRow(curves, curvesPath, "velocitycurve", "Velocity Curve", emitter.Simulation.VelocityOverLifetime, value => emitter.Simulation.VelocityOverLifetime = value);
        if (isMesh)
        {
            AddCurveRow(curves, curvesPath, MeshAngularVelocityCurveId, "Mesh Angular Velocity Curve", emitter.Simulation.MeshAngularVelocityOverLifetime,
                value => emitter.Simulation.MeshAngularVelocityOverLifetime = value);
        }

        AddGradientRow(curves, curvesPath, "colorlifetime", "Color Lifetime", emitter.Simulation.ColorOverLifetime, value => emitter.Simulation.ColorOverLifetime = value);
    }

    // ADR-0384: one row of the sheet per particle, fixed or drawn at birth. Leaving single_row clears the row keys, which the format
    // refuses outside it; a single row longer than the columns is refused with its reason.
    private void BuildFlipbookRowRows(InspectorNodeBuilder rendering, ParticleEmitterDefinition emitter)
    {
        string animationError = null;
        rendering.Property(
            "flipbookanimation",
            new InspectorProperty<ParticleFlipbookAnimation>(
                    () => emitter.Renderer.Flipbook.Animation,
                    value =>
                    {
                        ParticleFlipbookModule flipbook = emitter.Renderer.Flipbook;
                        if (value == ParticleFlipbookAnimation.SingleRow && flipbook.FrameCount > Math.Max(1, flipbook.Columns))
                        {
                            animationError = $"Single Row plays the cells of one row: Flipbook Frames ({flipbook.FrameCount}) must not exceed the columns ({flipbook.Columns}).";
                            SetStatus(animationError);
                            return false;
                        }

                        animationError = null;
                        ApplyChange(() =>
                        {
                            flipbook.Animation = value;
                            if (value == ParticleFlipbookAnimation.WholeSheet)
                            {
                                flipbook.RowMode = ParticleFlipbookRowMode.Fixed;
                                flipbook.Row = 0;
                            }
                        }, "Flipbook Animation", refreshInspector: true);
                        return true;
                    })
                .WithDefaultValue(Defaults.Renderer.Flipbook.Animation)
                .WithErrorMessage(() => animationError),
            "Flipbook Animation",
            "Whole Sheet: the cells of the sheet one after the other. Single Row: the cells of one row; Flipbook Frames counts the cells of a row.");
        rendering.Property(
            "flipbookrowmode",
            CreateProperty("Flipbook Row Mode", () => emitter.Renderer.Flipbook.RowMode, value =>
                {
                    emitter.Renderer.Flipbook.RowMode = value;
                    if (value == ParticleFlipbookRowMode.Random)
                    {
                        emitter.Renderer.Flipbook.Row = 0;
                    }
                }, Defaults.Renderer.Flipbook.RowMode, refreshInspector: true)
                .WithIsEnabled(() => emitter.Renderer.Flipbook.Animation == ParticleFlipbookAnimation.SingleRow),
            "Flipbook Row Mode",
            "Single Row only. Fixed: every particle plays Flipbook Row. Random: each particle draws its row at birth.");
        rendering.Property(
            "flipbookrow",
            CreateInt("Flipbook Row", () => emitter.Renderer.Flipbook.Row, 0, 63,
                    value => emitter.Renderer.Flipbook.Row = Math.Min(value, Math.Max(1, emitter.Renderer.Flipbook.Rows) - 1), Defaults.Renderer.Flipbook.Row)
                .WithIsEnabled(() => emitter.Renderer.Flipbook is { Animation: ParticleFlipbookAnimation.SingleRow, RowMode: ParticleFlipbookRowMode.Fixed }),
            "Flipbook Row",
            "Single Row with a fixed row only. From 0, the top row, to the rows minus one.");
    }

    private void BuildGrid(InspectorNodeBuilder parent, string id, string label, string disabled, Func<DiscreteFloatRange> read, Action<DiscreteFloatRange> write)
    {
        var grid = parent.Group(id, label, isExpandedByDefault: read() != null);
        grid.Property("enabled", CreateProperty($"{label} Enabled", () => read() != null,
            value => write(value ? read() ?? new DiscreteFloatRange(0f, 1f, 1) : null), false), "Enabled", disabled);
        grid.Property("origin", GridValue("Origin", range => range.Origin, (range, value) => new DiscreteFloatRange(value, range.Step, range.Count), 0f), "Origin");
        grid.Property("step", GridValue("Step", range => range.Step, (range, value) => new DiscreteFloatRange(range.Origin, value, range.Count), 1f), "Step", "Positive spacing.");
        grid.Property("count", GridValue("Count", range => range.Count, (range, value) => new DiscreteFloatRange(range.Origin, range.Step, value), 1), "Count");

        InspectorProperty<T> GridValue<T>(string field, Func<DiscreteFloatRange, T> get, Func<DiscreteFloatRange, T, DiscreteFloatRange> change, T defaultValue)
        {
            string error = null;
            return new InspectorProperty<T>(
                () => read() is { } range ? get(range) : defaultValue,
                value =>
                {
                    if (read() is not { } range)
                    {
                        return false;
                    }

                    try
                    {
                        var updated = change(range, value);
                        error = null;
                        ApplyChange(() => write(updated), $"{label} {field}");
                        return true;
                    }
                    catch (ArgumentOutOfRangeException exception)
                    {
                        error = exception.Message;
                        SetStatus($"{label}: {error}");
                        return false;
                    }
                })
                .WithDefaultValue(defaultValue)
                .WithIsEnabled(() => read() != null)
                .WithErrorMessage(() => error);
        }
    }

    private const string ForceCurveId = "overlifetime";
    private const string TrailWidthCurveId = "widthovertrail";
    private const string TrailGradientId = "colorovertrail";
    private const string MeshAngularVelocityCurveId = "meshangularvelocitycurve";

    private static string GetForcePath(int emitterIndex, int forceIndex) => $"{EmitterPrefix}{emitterIndex}/{ForcesGroup.Id}/force{forceIndex}";

    /// <summary>The forces of an emitter (ADR-0439), in the order the simulation applies them.</summary>
    private void BuildForces(InspectorNodeBuilder group, ParticleEmitterDefinition emitter, int emitterIndex)
    {
        var forces = emitter.Simulation.Forces;
        group.CustomRow("add", CreateButton("Add Force", () => ApplyChange(() => forces.Add(new ParticleForce()), "Add Force", refreshInspector: true)), spansRow: true);
        for (int index = 0; index < forces.Count; index++)
        {
            int forceIndex = index;
            ParticleForce force = forces[index];
            var (unit, meaning) = DescribeStrength(force.Type);
            var forceGroup = group.Group($"force{index}", $"{index + 1}. {force.Type}");
            forceGroup.Property("type", CreateProperty("Force Type", () => force.Type, value => force.Type = value, DefaultForce.Type, refreshInspector: true), "Type",
                "Attraction, Vortex and Directional accelerate; Orbit and Radial move the particle and leave its velocity alone.");
            bool isDirectional = force.Type == ParticleForceType.Directional;
            if (isDirectional)
            {
                forceGroup.Property("space", CreateProperty("Force Space", () => force.Space, value => force.Space = value, DefaultForce.Space, refreshInspector: true), "Space",
                    "Local: the direction turns with the emitter, for the living particles too. World: it stays the same in the world.");
            }
            else
            {
                forceGroup.Property("center", CreateVector3("Force Center", () => force.Center, value => force.Center = value,
                    DefaultForce.Center, -float.MaxValue, float.MaxValue, 0.1d), "Center (m)", "In the axes of the emitter, which it follows in World space too.");
            }

            if (force.ReadsFrom)
            {
                forceGroup.Property("from", CreateProperty("Force From", () => force.From, value => force.From = value, DefaultForce.From, refreshInspector: true), "From",
                    "Point: measured from the center. Axis: measured from the line through the center.");
            }

            if (!force.ReadsFrom || force.From == ParticleForceOrigin.Axis)
            {
                forceGroup.Property("axis", CreateAxis("Force Axis", () => force.Axis, value => force.Axis = value, DefaultForce.Axis), isDirectional ? "Direction" : "Axis",
                    isDirectional ? "The direction of the push, in the axes of Space. Its length is not used."
                        : "The direction of the axis through the center, in the axes of the emitter. Its length is not used.");
            }

            forceGroup.Property("strengthmin", CreateFloat("Force Strength Min", () => force.Strength.Min, -float.MaxValue, float.MaxValue, 0.1f,
                value => force.Strength = new FloatRange(value, MathF.Max(value, force.Strength.Max)), DefaultForce.Strength.Min), $"Strength Min ({unit})", meaning);
            forceGroup.Property("strengthmax", CreateFloat("Force Strength Max", () => force.Strength.Max, -float.MaxValue, float.MaxValue, 0.1f,
                value => force.Strength = new FloatRange(MathF.Min(value, force.Strength.Min), value), DefaultForce.Strength.Max), $"Strength Max ({unit})",
                "Each particle draws its own strength at birth, between Min and Max.");
            AddCurveRow(forceGroup, GetForcePath(emitterIndex, index), ForceCurveId, "Strength Over Lifetime", force.OverLifetime, value => force.OverLifetime = value);

            var move = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
            move.TryAddChild(CreateCompactButton("Move up", () => MoveForce(emitterIndex, forceIndex, -1)));
            move.TryAddChild(CreateCompactButton("Move down", () => MoveForce(emitterIndex, forceIndex, 1)));
            forceGroup.CustomRow("move", move, spansRow: true);
            forceGroup.CustomRow("remove", CreateCompactButton("Remove", () => ApplyChange(() =>
            {
                Selection.Remove(GetForcePath(emitterIndex, 0)[..^1], forces.Count, forceIndex);
                forces.RemoveAt(forceIndex);
            }, "Remove Force", refreshInspector: true)), spansRow: true);
        }
    }

    /// <summary>The force that is selected, or that holds the selected row; the preview marks it.</summary>
    internal ParticleForce SelectedForce
    {
        get
        {
            if (_particleAsset == null || Selection.SelectedId == Guid.Empty)
            {
                return null;
            }

            for (int emitterIndex = 0; emitterIndex < _particleAsset.Emitters.Count; emitterIndex++)
            {
                var forces = _particleAsset.Emitters[emitterIndex].Simulation.Forces;
                for (int forceIndex = 0; forceIndex < forces.Count; forceIndex++)
                {
                    if (Selection.IsSelectedOrAncestor(Selection.GetId(GetForcePath(emitterIndex, forceIndex))))
                    {
                        return forces[forceIndex];
                    }
                }
            }

            return null;
        }
    }

    private static (string Unit, string Meaning) DescribeStrength(ParticleForceType type) => type switch
    {
        ParticleForceType.Vortex => ("m/s²", "Around the axis. Positive: counterclockwise seen from the tip of the axis."),
        ParticleForceType.Orbit => ("°/s", "Around the axis. Positive: counterclockwise seen from the tip of the axis."),
        ParticleForceType.Directional => ("m/s²", "Along the direction. Negative: the other way."),
        ParticleForceType.Radial => ("m/s", "Positive: away. Negative: closer, and it stops at the center."),
        _ => ("m/s²", "Positive: closer. Negative: away."),
    };

    internal void MoveForce(int emitterIndex, int forceIndex, int delta)
    {
        var forces = _particleAsset.Emitters[emitterIndex].Simulation.Forces;
        int nextIndex = forceIndex + delta;
        if (nextIndex < 0 || nextIndex >= forces.Count)
        {
            return;
        }

        ApplyChange(() =>
        {
            ParticleForce force = forces[forceIndex];
            forces.RemoveAt(forceIndex);
            forces.Insert(nextIndex, force);
            Selection.Move(GetForcePath(emitterIndex, 0)[..^1], forceIndex, nextIndex);
        }, "Move Force", refreshInspector: true);
    }

    /// <summary>The ribbon behind each particle (ADR-0409).</summary>
    private void BuildTrail(InspectorNodeBuilder group, ParticleEmitterDefinition emitter, string path)
    {
        group.Property("enabled", CreateProperty("Trail", () => emitter.Trail != null, value => emitter.Trail = value ? emitter.Trail ?? CreateTrail(emitter) : null, false, refreshInspector: true),
            "Enabled", "Draws a ribbon behind each particle, with the blending, the layer, the queue and the sorting of the emitter.");
        if (emitter.Trail is not { } trail)
        {
            return;
        }

        group.Property("lifetime", CreateFloat("Trail Lifetime", () => trail.LifetimeSeconds, 0.001f, 100000f, 0.05f,
            value => trail.LifetimeSeconds = value, DefaultTrail.LifetimeSeconds), "Lifetime (s)", "How long the ribbon stays where its particle passed.");
        group.Property("vertexdistance", CreateFloat("Trail Min Vertex Distance", () => trail.MinVertexDistance, 0f, 100000f, 0.01f,
            value => trail.MinVertexDistance = value, DefaultTrail.MinVertexDistance), "Min Vertex Distance (m)", "How far the particle goes before the next point. Smaller follows a tight turn better and uses more points.");
        group.Property("maxpoints", CreateInt("Trail Max Points", () => trail.MaxPoints, ParticleTrailModule.MinPoints, ParticleTrailModule.MaxPointsLimit,
            value => trail.MaxPoints = value, DefaultTrail.MaxPoints), "Max Points", "At this number of points, a ribbon loses its oldest one and gets shorter: the preview says when it happens.");
        group.Property("totalpoints", new InspectorProperty<int>(GetTotalPoints)
                .WithErrorMessage(() => GetTotalPoints() > ParticleTrailModule.PointBudget ? TrailBudgetError : null),
            "Total Points", $"Ribbons times Max Points, {ParticleTrailModule.PointBudget} at most. An emitter has one ribbon per possible particle, two when a ribbon outlives its particle.");
        group.Property("width", CreateFloat("Trail Width", () => trail.Width, 0.001f, 100000f, 0.05f, value => trail.Width = value, DefaultTrail.Width), "Width (m)");
        AddCurveRow(group, path, TrailWidthCurveId, "Width Over Trail", trail.WidthOverTrail, value => trail.WidthOverTrail = value);
        AddGradientRow(group, path, TrailGradientId, "Color Over Trail", trail.ColorOverTrail, value => trail.ColorOverTrail = value);
        group.Property("inheritcolor", CreateProperty("Trail Inherit Particle Color", () => trail.InheritParticleColor, value => trail.InheritParticleColor = value, true),
            "Inherit Particle Color", "Multiplies the ribbon by the color, the alpha and the intensity of its particle.");
        group.Property("texture", CreateProperty("Trail Texture", () => trail.TextureAssetId, value => trail.TextureAssetId = value, Guid.Empty).WithEditorKey(TextureEditorKey),
            "Texture", "Without a texture, the ribbon is a plain color.");
        group.Property("texturemode", CreateProperty("Trail Texture Mode", () => trail.TextureMode, value => trail.TextureMode = value, DefaultTrail.TextureMode),
            "Texture Mode", "Stretch: once from the head to the tail. Repeat Per Segment: once between two points.");
        group.Property("alignment", CreateProperty("Trail Alignment", () => trail.Alignment, value => trail.Alignment = value, DefaultTrail.Alignment, refreshInspector: true),
            "Alignment", "Camera: the ribbon faces each view. Axis: its width follows an axis of the emitter.");
        if (trail.Alignment == RibbonAlignment.Axis)
        {
            group.Property("widthaxis", CreateAxis("Trail Width Axis", () => trail.WidthAxis, value => trail.WidthAxis = value, DefaultTrail.WidthAxis),
                "Width Axis", "In the axes of the emitter. Its length is not used.");
        }

        group.Property("jitter", CreateFloat("Trail Jitter", () => trail.Jitter, 0f, 100000f, 0.01f, value => trail.Jitter = value, 0f),
            "Jitter (m)", "How far each point but the head can be moved sideways.");
        group.Property("jitterinterval", CreateFloat("Trail Jitter Interval", () => trail.JitterIntervalSeconds, 0f, 100000f, 0.01f, value => trail.JitterIntervalSeconds = value, 0f),
            "Jitter Interval (s)", "The time between two draws of the jitter. Zero draws it once.");
        group.Property("diewithparticle", CreateProperty("Trail Dies With Particle", () => trail.DieWithParticle, value => trail.DieWithParticle = value, true),
            "Die With Particle", "Off: the ribbon stays behind and fades over its own lifetime, and the emitter keeps two ribbons per possible particle.");
        group.Property("drawparticle", CreateProperty("Trail Draws Particle", () => trail.DrawParticle, value => trail.DrawParticle = value, true),
            "Draw Particle", "Off: only the ribbon is drawn.");

        int GetTotalPoints() => (int)Math.Min(int.MaxValue, trail.GetRibbonCount(emitter.MaxParticles) * trail.MaxPoints);
    }

    private static readonly ParticleTrailModule DefaultTrail = new();
    private static readonly string TrailBudgetError = $"Above the limit of {ParticleTrailModule.PointBudget}: lower Max Points or Max Particles.";

    /// <summary>A new module, with fewer points than the default when the emitter has too many particles for them.</summary>
    private static ParticleTrailModule CreateTrail(ParticleEmitterDefinition emitter)
        => new() { MaxPoints = Math.Clamp(ParticleTrailModule.PointBudget / Math.Max(1, emitter.MaxParticles), ParticleTrailModule.MinPoints, DefaultTrail.MaxPoints) };

    private void BuildCollision(InspectorNodeBuilder group, ParticleEmitterDefinition emitter)
    {
        group.Property("enabled", CreateProperty("Ground Collision", () => emitter.Collision != null,
            value => emitter.Collision = value ? emitter.Collision ?? new ParticleGroundCollisionModule() : null, false, refreshInspector: true),
            "Enabled", "Off: no contact with the plane. On: requires World simulation space and a nonnegative velocity curve.");
        if (emitter.Collision is not { } collision)
        {
            return;
        }

        group.Property("height", CreateFloat("Ground Height", () => collision.GroundHeight, -float.MaxValue, float.MaxValue, 0.1f,
            value => collision.GroundHeight = value, 0f), "World Y (m)");
        group.Property("restitution", CreateFloat("Restitution", () => collision.Restitution, 0f, 1f, 0.05f,
            value => collision.Restitution = value, 0f), "Restitution", "Unitless. Zero absorbs the normal velocity.");
        group.Property("retention", CreateFloat("Tangential Retention", () => collision.TangentialRetention, 0f, 1f, 0.05f,
            value => collision.TangentialRetention = value, 1f), "Tangential Retention", "Unitless. One preserves tangential speed.");
        if (emitter.Renderer.RenderMode == ParticleRenderMode.Mesh)
        {
            group.Property("angularretention", CreateFloat("Angular Retention", () => collision.AngularRetention, 0f, 1f, 0.05f,
                value => collision.AngularRetention = value, 1f), "Angular Retention", "Unitless. The share of its angular velocity a mesh keeps at each contact.");
        }

        group.Property("limit", CreateInt("Contact Limit", () => collision.ContactLimit, 0, int.MaxValue,
            value => collision.ContactLimit = value, 0), "Contact Limit", "Zero allows unlimited contacts. A positive limit ends the particle on that contact.");
        group.Property("overriderestspeed", CreateProperty("Override Rest Speed", () => collision.RestSpeed.HasValue,
            value => collision.RestSpeed = value ? collision.RestSpeed ?? 0f : null, false, refreshInspector: true),
            "Override Rest Speed", "Off (automatic): use the speed gained from vertical gravity over a full simulation step.");
        if (collision.RestSpeed.HasValue)
        {
            string error = null;
            group.Property("restspeed", new InspectorProperty<float>(() => collision.RestSpeed.GetValueOrDefault(), value =>
                {
                    if (!float.IsFinite(value) || value < 0f)
                    {
                        error = "Rest Speed must be finite and non-negative.";
                        SetStatus(error);
                        return false;
                    }

                    error = null;
                    ApplyChange(() => collision.RestSpeed = value, "Rest Speed");
                    return true;
                })
                .WithDefaultValue(0f)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0, Maximum = float.MaxValue, Step = 0.05 })
                .WithErrorMessage(() => error),
                "Rest Speed (m/s)", "Settle at or below this outgoing normal speed. Zero keeps all positive rebounds.");
        }
        BuildGrid(group, "jitterx", "Bounce X Jitter (m/s)", "Off: no X perturbation.", () => collision.JitterX, value => collision.JitterX = value);
        BuildGrid(group, "jittery", "Bounce Y Jitter (m/s)", "Off: no Y perturbation.", () => collision.JitterY, value => collision.JitterY = value);
        BuildGrid(group, "jitterz", "Bounce Z Jitter (m/s)", "Off: no Z perturbation.", () => collision.JitterZ, value => collision.JitterZ = value);
    }

    private void BuildSubEmitters(InspectorNodeBuilder group, ParticleEmitterDefinition source)
    {
        var choices = new List<SubEmitterChoice>();
        for (int index = 0; index < _particleAsset.Emitters.Count; index++)
        {
            var candidate = _particleAsset.Emitters[index];
            if (candidate != source && candidate.Simulation.SimulationSpace == ParticleSimulationSpace.World && candidate.SubEmitters.Count == 0)
            {
                choices.Add(new SubEmitterChoice(candidate, EmitterTitle(candidate, index)));
            }
        }

        bool isTarget = source.EmitterId != Guid.Empty && _particleAsset.Emitters.Exists(
            emitter => emitter.SubEmitters.Exists(rule => rule.TargetEmitterId == source.EmitterId));
        if (isTarget || choices.Count == 0)
        {
            group.Header("requirements", isTarget ? "A target cannot also be a source." : "Add another World emitter without rules to choose a target.");
        }
        else
        {
            group.CustomRow("add", CreateButton("Add Rule", () => ApplyChange(() =>
            {
                GetOrAssignEmitterId(source);
                source.SubEmitters.Add(new ParticleSubEmitterRule(ParticleEventKind.Birth, GetOrAssignEmitterId(choices[0].Emitter), 1));
            }, "Add Sub-Emitter Rule", refreshInspector: true)), spansRow: true);
        }

        for (int index = 0; index < source.SubEmitters.Count; index++)
        {
            int ruleIndex = index;
            var ruleGroup = group.Group($"rule{index}", $"Rule {index + 1}");
            ruleGroup.Property("event", CreateProperty("Sub-Emitter Event", () => source.SubEmitters[ruleIndex].Event,
                value => source.SubEmitters[ruleIndex] = source.SubEmitters[ruleIndex] with { Event = value }, ParticleEventKind.Birth), "Event");
            ruleGroup.CustomRow("target", BuildTargetSelector(source, ruleIndex, choices), "World Emitter", spansRow: false);
            ruleGroup.Property("count", CreateInt("Child Count", () => source.SubEmitters[ruleIndex].Count, 1, int.MaxValue,
                value => source.SubEmitters[ruleIndex] = source.SubEmitters[ruleIndex] with { Count = value }, 1), "Child Count");
            ruleGroup.CustomRow("remove", CreateCompactButton("Remove", () => ApplyChange(() => source.SubEmitters.RemoveAt(ruleIndex),
                "Remove Sub-Emitter Rule", refreshInspector: true)), spansRow: true);
        }
    }

    internal readonly record struct SubEmitterChoice(ParticleEmitterDefinition Emitter, string Label);

    private MGComboBox<SubEmitterChoice> BuildTargetSelector(ParticleEmitterDefinition source, int index, List<SubEmitterChoice> choices)
    {
        Guid targetId = source.SubEmitters[index].TargetEmitterId;
        var selected = choices.Find(choice => choice.Emitter.EmitterId == targetId);
        var items = new List<SubEmitterChoice>(choices);
        if (selected.Emitter == null)
        {
            var target = _particleAsset.Emitters.Find(emitter => emitter.EmitterId == targetId);
            selected = new SubEmitterChoice(null, target == null ? $"Missing: {targetId}" : $"Ineligible: {target.Name}");
            items.Add(selected);
        }

        var combo = new MGComboBox<SubEmitterChoice>(_window) { HorizontalAlignment = HorizontalAlignment.Stretch };
        combo.DropdownItemTemplate = choice =>
        {
            var button = combo.CreateDefaultDropdownButton();
            button.SetContent(new MGTextBlock(_window, choice.Label, null, null, false));
            return button;
        };
        combo.SelectedItemTemplate = choice => new MGTextBlock(_window, choice.Label, null, null, false);
        combo.SetItemsSource(items);
        combo.SelectedItem = selected;
        combo.SelectedItemChanged += (_, args) =>
        {
            if (args.NewValue.Emitter is { } target)
            {
                ApplyChange(() => source.SubEmitters[index] = source.SubEmitters[index] with { TargetEmitterId = GetOrAssignEmitterId(target) },
                    "Sub-Emitter Target", refreshInspector: true);
            }
        };
        return combo;
    }

    private static Guid GetOrAssignEmitterId(ParticleEmitterDefinition emitter)
        => emitter.EmitterId == Guid.Empty ? emitter.EmitterId = Guid.NewGuid() : emitter.EmitterId;

    /// <summary>A curve editor in a group of its own, across the whole row: its toolbar is wider than a value column.</summary>
    /// <summary>The two bounds of a <see cref="Vector3Range"/>; a bound that crosses the other one brings it along, axis by axis.</summary>
    private void AddVector3RangeRows(InspectorNodeBuilder group, string id, string label, string unit, float limit, double step, string tooltip,
        Func<Vector3Range> read, Action<Vector3Range> write)
    {
        group.Property(id + "min", CreateVector3($"{label} Min", () => read().Min,
            value => write(new Vector3Range(value, Vector3.Max(value, read().Max))), Vector3.Zero, -limit, limit, step), $"{label} Min ({unit})", tooltip);
        group.Property(id + "max", CreateVector3($"{label} Max", () => read().Max,
            value => write(new Vector3Range(Vector3.Min(value, read().Min), value)), Vector3.Zero, -limit, limit, step), $"{label} Max ({unit})", tooltip);
    }

    private void AddCurveRow(InspectorNodeBuilder emitterGroup, string path, string name, string label, FloatCurve curve, Action<FloatCurve> set)
    {
        emitterGroup.Group(name, label).CustomRow("editor", CreateCurveEditor($"{path}/{name}", label, curve, set), spansRow: true);
    }

    private void AddGradientRow(InspectorNodeBuilder emitterGroup, string path, string name, string label, ColorGradient gradient, Action<ColorGradient> set, bool atBirth = false)
    {
        emitterGroup.Group(name, label).CustomRow("editor", CreateGradientEditor($"{path}/{name}", label, gradient, set, atBirth), spansRow: true);
    }

    /// <summary>The bursts of an emitter: Add Burst, then one group per burst (time, counts, Remove).</summary>
    private void BuildBurstGroup(InspectorNodeBuilder emitterGroup, ParticleEmitterDefinition emitter, int emitterIndex)
    {
        var bursts = emitterGroup.Group("bursts", $"Bursts ({emitter.Emission.Bursts.Count})");
        bursts.CustomRow("add", CreateButton("Add Burst", () => AddBurst(emitterIndex)), spansRow: true);
        for (int burstIndex = 0; burstIndex < emitter.Emission.Bursts.Count; burstIndex++)
        {
            int capturedBurstIndex = burstIndex;
            ParticleBurst burst = emitter.Emission.Bursts[burstIndex];
            string label = $"Burst {burstIndex + 1}";
            var group = bursts.Group($"burst{burstIndex}", label);
            // The time stays inside the duration the emitter has now, which a row above may have changed since the tree was built.
            group.Property(
                "time",
                CreateProperty(
                        $"{label} Time",
                        () => burst.Time,
                        value => burst.Time = Math.Clamp(value, 0f, MathF.Max(0f, emitter.Duration)),
                        0f)
                    .WithMetadata(new InspectorPropertyMetadata { Minimum = 0d, Step = 0.05d }),
                "Time");
            group.Property("min", CreateInt($"{label} Min", () => burst.CountMin, 0, 100000, value => burst.CountMin = value, DefaultBurst.CountMin), "Min");
            group.Property("max", CreateInt($"{label} Max", () => burst.CountMax, 0, 100000, value => burst.CountMax = value, DefaultBurst.CountMax), "Max");
            group.CustomRow("remove", CreateCompactButton("Remove", () => RemoveBurst(emitterIndex, capturedBurstIndex)), spansRow: true);
        }
    }

    /// <summary>A property whose write is one entry of the editor history (<see cref="ApplyChange"/>): nothing is recorded when the
    /// value does not change the serialized asset.</summary>
    private InspectorProperty<T> CreateProperty<T>(string label, Func<T> read, Action<T> write, T defaultValue, bool refreshInspector = false)
    {
        return new InspectorProperty<T>(
                read,
                value =>
                {
                    ApplyChange(() => write(value), label, refreshInspector);
                    return true;
                })
            .WithDefaultValue(defaultValue);
    }

    private InspectorProperty<float> CreateFloat(string label, Func<float> read, float minimum, float maximum, float step, Action<float> write, float defaultValue)
    {
        return CreateProperty(label, read, value => write(Math.Clamp(value, minimum, maximum)), defaultValue)
            .WithMetadata(new InspectorPropertyMetadata { Minimum = minimum, Maximum = maximum, Step = step });
    }

    private InspectorProperty<int> CreateInt(string label, Func<int> read, int minimum, int maximum, Action<int> write, int defaultValue)
    {
        return CreateProperty(label, read, value => write(Math.Clamp(value, minimum, maximum)), defaultValue)
            .WithMetadata(new InspectorPropertyMetadata { Minimum = minimum, Maximum = maximum, Step = 1d });
    }

    /// <summary>A <see cref="Vector2"/> whose two axes stay between 0 and 100000, as the fields of the size range did.</summary>
    private InspectorProperty<Vector2> CreateVector2(string label, Func<Vector2> read, Action<Vector2> write, Vector2 defaultValue)
    {
        return CreateProperty(
                label,
                read,
                value => write(new Vector2(Math.Clamp(value.X, 0f, 100000f), Math.Clamp(value.Y, 0f, 100000f))),
                defaultValue)
            .WithMetadata(new InspectorPropertyMetadata { Minimum = 0d, Maximum = 100000d, Step = 0.1d });
    }

    /// <summary>A <see cref="Vector3"/> whose three axes stay between <paramref name="minimum"/> and <paramref name="maximum"/>.</summary>
    private InspectorProperty<Vector3> CreateVector3(string label, Func<Vector3> read, Action<Vector3> write, Vector3 defaultValue, float minimum, float maximum, double step)
    {
        return CreateProperty(
                label,
                read,
                value => write(new Vector3(Math.Clamp(value.X, minimum, maximum), Math.Clamp(value.Y, minimum, maximum), Math.Clamp(value.Z, minimum, maximum))),
                defaultValue)
            .WithMetadata(new InspectorPropertyMetadata { Minimum = minimum, Maximum = maximum, Step = step });
    }

    /// <summary>A direction, that cannot be zero.</summary>
    private InspectorProperty<Vector3> CreateAxis(string label, Func<Vector3> read, Action<Vector3> write, Vector3 defaultValue)
    {
        string error = null;
        return new InspectorProperty<Vector3>(read, value =>
            {
                if (value == Vector3.Zero)
                {
                    error = "Axis cannot be zero.";
                    SetStatus(error);
                    return false;
                }

                error = null;
                ApplyChange(() => write(value), label);
                return true;
            })
            .WithDefaultValue(defaultValue)
            .WithMetadata(new InspectorPropertyMetadata { Step = 0.1 })
            .WithErrorMessage(() => error);
    }

    private InspectorEditorRegistry CreateEditorRegistry()
    {
        InspectorEditorRegistry registry = EditorInspectorOptions.CreateEditorRegistry();
        registry.Register<Guid>(TextureEditorKey, CreateTextureEditor);
        registry.Register<Guid>(ModelEditorKey, window =>
        {
            var editor = new EditorAssetValueEditor(window);
            editor.Selector.Filter = info => string.Equals(info.AssetType, "staticmodel", StringComparison.OrdinalIgnoreCase);
            return editor;
        });
        return registry;
    }

    /// <summary>The selector of the texture of an emitter, narrowed to the texture assets; resetting the row clears it.</summary>
    private static IInspectorValueEditor CreateTextureEditor(MGWindow window)
    {
        var editor = new EditorAssetValueEditor(window);
        editor.Selector.Filter = IsTextureAsset;
        return editor;
    }

    internal void AddEmitter()
    {
        if (_particleAsset == null)
        {
            return;
        }

        int nextIndex = _particleAsset.Emitters.Count + 1;
        ApplyChange(
            () => _particleAsset.Emitters.Add(new ParticleEmitterDefinition { Name = $"Emitter {nextIndex}" }),
            "Add Emitter",
            refreshInspector: true);
    }

    internal void RemoveEmitter(int emitterIndex)
    {
        ApplyChange(
            () =>
            {
                if (_particleAsset == null || emitterIndex < 0 || emitterIndex >= _particleAsset.Emitters.Count)
                {
                    return;
                }

                Selection.Remove(EmitterPrefix, _particleAsset.Emitters.Count, emitterIndex);
                _particleAsset.Emitters.RemoveAt(emitterIndex);
            },
            "Remove Emitter",
            refreshInspector: true);
    }

    internal void MoveEmitter(int emitterIndex, int delta)
    {
        int nextIndex = emitterIndex + delta;
        if (nextIndex < 0 || nextIndex >= _particleAsset.Emitters.Count)
        {
            return;
        }

        ApplyChange(() =>
        {
            var emitter = _particleAsset.Emitters[emitterIndex];
            _particleAsset.Emitters.RemoveAt(emitterIndex);
            _particleAsset.Emitters.Insert(nextIndex, emitter);
            Selection.Move(EmitterPrefix, emitterIndex, nextIndex);
        }, "Move Emitter", refreshInspector: true);
    }

    internal void AddBurst(int emitterIndex)
    {
        ApplyChange(
            () =>
            {
                if (_particleAsset == null || emitterIndex < 0 || emitterIndex >= _particleAsset.Emitters.Count)
                {
                    return;
                }

                _particleAsset.Emitters[emitterIndex].Emission.Bursts.Add(new ParticleBurst());
            },
            "Add Burst",
            refreshInspector: true);
    }

    internal string EditTimelineBurst(int emitterIndex, int? burstIndex, float previewTime)
    {
        var emitter = _particleAsset.Emitters[emitterIndex];
        float time = previewTime == emitter.StartDelay + emitter.Duration
            ? emitter.Duration
            : previewTime - emitter.StartDelay;
        if (!float.IsFinite(time) || time < 0f || time > emitter.Duration)
        {
            return "A burst must be inside its emitter cycle, including either edge.";
        }

        var bursts = emitter.Emission.Bursts;
        if (burstIndex is int index)
        {
            ApplyChange(() => bursts[index].Time = time, "Move Burst", refreshInspector: true);
        }
        else
        {
            ApplyChange(() => bursts.Add(new ParticleBurst { Time = time }), "Add Burst", refreshInspector: true);
            Selection.Select(GetBurstId(emitterIndex, bursts.Count - 1));
        }

        return null;
    }

    internal string ResizeTimelineCycle(int emitterIndex, float duration)
    {
        var emitter = _particleAsset.Emitters[emitterIndex];
        if (!float.IsFinite(duration) || duration < 0.01f || duration > 3600f)
        {
            return "Cycle duration must be from 0.01 to 3600 seconds.";
        }

        if (emitter.Emission.Bursts.Exists(burst => burst.Time > duration))
        {
            return "Move or remove the bursts beyond the requested cycle end first.";
        }

        ApplyChange(() => emitter.Duration = duration, "Resize Emitter Cycle", refreshInspector: true);
        return null;
    }

    internal void RemoveBurst(int emitterIndex, int burstIndex)
    {
        ApplyChange(
            () =>
            {
                if (_particleAsset == null || emitterIndex < 0 || emitterIndex >= _particleAsset.Emitters.Count)
                {
                    return;
                }

                var bursts = _particleAsset.Emitters[emitterIndex].Emission.Bursts;
                if (burstIndex < 0 || burstIndex >= bursts.Count)
                {
                    return;
                }

                Selection.Remove($"{EmitterPrefix}{emitterIndex}{BurstPath}/burst", bursts.Count, burstIndex);
                bursts.RemoveAt(burstIndex);
            },
            "Remove Burst",
            refreshInspector: true);
    }

    private MGElement CreateLabeledFloatField(string label, float value, float min, float max, float step, Action<float> onChanged)
    {
        var field = new NumericField(_window, label, min, max, step)
        {
            PreferredWidth = 120,
            AcceptsMouseScrollWheel = false,
        };
        field.Value = value;
        field.ValueChanged += (_, nextValue) => onChanged(nextValue);
        return field;
    }

    private MGElement CreateCurveEditor(string path, string label, FloatCurve curve, Action<FloatCurve> set)
    {
        FloatCurve currentCurve = CloneCurve(curve);
        string prefix = path + "/key";

        void Change(FloatCurve value, bool refresh, Action updateIds = null)
        {
            currentCurve = value;
            ApplyChange(() =>
            {
                updateIds?.Invoke();
                set(value);
            }, label, refresh);
        }

        void Preset(FloatCurve value)
        {
            int count = currentCurve.Keys.Count;
            Change(value, true, () => ForgetKeys(prefix, count));
        }

        var stack = new MGStackPanel(_window, Orientation.Vertical)
        {
            Spacing = 4,
        };

        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        toolbar.TryAddChild(CreateCompactButton("Add Key", () =>
        {
            // The new key has time 1, after the existing keys (including any at 1).
            Change(AddCurveKey(currentCurve), true);
        }));
        toolbar.TryAddChild(CreateCompactButton("Constant", () => Preset(FloatCurve.Constant(1.0f))));
        toolbar.TryAddChild(CreateCompactButton("Fade In", () => Preset(FloatCurve.FadeIn())));
        toolbar.TryAddChild(CreateCompactButton("Fade Out", () => Preset(FloatCurve.FadeOut())));
        toolbar.TryAddChild(CreateCompactButton("Bell", () => Preset(FloatCurve.Bell())));
        toolbar.TryAddChild(CreateCompactButton("Pulse", () => Preset(FloatCurve.Pulse())));
        toolbar.TryAddChild(CreateCompactButton("Ease Out", () => Preset(FloatCurve.EaseOut())));
        toolbar.TryAddChild(CreateCompactButton("Pop", () => Preset(FloatCurve.Pop())));
        toolbar.TryAddChild(CreateCompactButton("Reset", () => Preset(FloatCurve.Constant(1.0f))));
        stack.TryAddChild(toolbar);

        for (int keyIndex = 0; keyIndex < curve.Keys.Count; keyIndex++)
        {
            int capturedIndex = keyIndex;
            FloatCurveKey key = curve.Keys[keyIndex];
            var row = new MGStackPanel(_window, Orientation.Horizontal)
            {
                Spacing = 4,
            };
            row.TryAddChild(new MGTextBlock(_window, $"#{keyIndex + 1}")
            {
                PreferredWidth = 28,
                VerticalAlignment = VerticalAlignment.Center,
            });
            row.TryAddChild(CreateLabeledFloatField("T", key.Time, 0.0f, 1.0f, 0.05f, value =>
            {
                FloatCurveKey currentKey = GetCurveKeyOrFallback(currentCurve, capturedIndex, key);
                int target = MovedKeyIndex(currentCurve.Keys, capturedIndex, value, static entry => entry.Time);
                Change(ReplaceCurveKey(currentCurve, capturedIndex, value, currentKey.Value), true,
                    () => Selection.Move(prefix, capturedIndex, target));
            }));
            row.TryAddChild(CreateLabeledFloatField("V", key.Value, -100000.0f, 100000.0f, 0.05f, value =>
            {
                FloatCurveKey currentKey = GetCurveKeyOrFallback(currentCurve, capturedIndex, key);
                Change(ReplaceCurveKey(currentCurve, capturedIndex, currentKey.Time, value), false);
            }));
            row.TryAddChild(CreateCompactButton("Remove", () =>
            {
                int count = currentCurve.Keys.Count;
                Change(RemoveCurveKey(currentCurve, capturedIndex), true,
                    () => Selection.Remove(prefix, count, capturedIndex));
            }));
            stack.TryAddChild(row);
        }

        return stack;
    }

    private MGElement CreateGradientEditor(string path, string label, ColorGradient gradient, Action<ColorGradient> set, bool atBirth)
    {
        ColorGradient currentGradient = CloneGradient(gradient);
        string colorPrefix = path + "/color";
        string alphaPrefix = path + "/alpha";

        void Change(ColorGradient value, bool refresh, Action updateIds = null)
        {
            currentGradient = value;
            ApplyChange(() =>
            {
                updateIds?.Invoke();
                set(value);
            }, label, refresh);
        }

        void Preset(ColorGradient value)
        {
            var previous = currentGradient;
            Change(value, true, () => ForgetGradientKeys(path, previous));
        }

        var stack = new MGStackPanel(_window, Orientation.Vertical)
        {
            Spacing = 4,
        };

        var presetRow = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        presetRow.TryAddChild(CreateCompactButton("White", () => Preset(ColorGradient.White)));
        // A start gradient is read at time 0 only: these three are transparent there and would hide every particle.
        if (!atBirth)
        {
            presetRow.TryAddChild(CreateCompactButton("Fire", () => Preset(ColorGradient.Fire())));
            presetRow.TryAddChild(CreateCompactButton("Smoke", () => Preset(ColorGradient.Smoke())));
            presetRow.TryAddChild(CreateCompactButton("Magic", () => Preset(ColorGradient.MagicBlue())));
        }

        presetRow.TryAddChild(CreateCompactButton("Spark", () => Preset(ColorGradient.Spark())));
        presetRow.TryAddChild(CreateCompactButton("Ember", () => Preset(ColorGradient.Ember())));
        presetRow.TryAddChild(CreateCompactButton("Reset", () => Preset(ColorGradient.White)));
        stack.TryAddChild(presetRow);

        var colorToolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        colorToolbar.TryAddChild(new MGTextBlock(_window, "Color Keys")
        {
            PreferredWidth = 84,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.8f,
        });
        colorToolbar.TryAddChild(CreateCompactButton("Add Color", () =>
        {
            Change(AddGradientColorKey(currentGradient), true);
        }));
        stack.TryAddChild(colorToolbar);

        for (int keyIndex = 0; keyIndex < gradient.ColorKeys.Count; keyIndex++)
        {
            int capturedIndex = keyIndex;
            ColorGradientKey key = gradient.ColorKeys[keyIndex];
            var row = new MGStackPanel(_window, Orientation.Horizontal)
            {
                Spacing = 4,
            };
            row.TryAddChild(new MGTextBlock(_window, $"#{keyIndex + 1}")
            {
                PreferredWidth = 28,
                VerticalAlignment = VerticalAlignment.Center,
            });
            row.TryAddChild(CreateLabeledFloatField("T", key.Time, 0.0f, 1.0f, 0.05f, value =>
            {
                ColorGradientKey currentKey = GetColorKeyOrFallback(currentGradient, capturedIndex, key);
                int target = MovedKeyIndex(currentGradient.ColorKeys, capturedIndex, value, static entry => entry.Time);
                Change(ReplaceGradientColorKey(currentGradient, capturedIndex, value, currentKey.Color, currentKey.Intensity), true,
                    () => Selection.Move(colorPrefix, capturedIndex, target));
            }));
            // ADR-0397: the HDR picker shows the colour times the intensity of the key, and splits an edited value back by its
            // largest channel.
            Vector3ColorEditor colorEditor = new(_window, HdrValue(key));
            colorEditor.ValueChanged += (_, updatedValue) =>
            {
                ColorGradientKey currentKey = GetColorKeyOrFallback(currentGradient, capturedIndex, key);
                SplitHdr(updatedValue, currentKey.Color.A, out Color color, out float intensity);
                Change(ReplaceGradientColorKey(currentGradient, capturedIndex, currentKey.Time, color, intensity), false);
            };
            row.TryAddChild(colorEditor);
            row.TryAddChild(CreateCompactButton("Remove", () =>
            {
                int count = currentGradient.ColorKeys.Count;
                Change(RemoveGradientColorKey(currentGradient, capturedIndex), true,
                    () => Selection.Remove(colorPrefix, count, capturedIndex));
            }));
            stack.TryAddChild(row);
        }

        var alphaToolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
        };
        alphaToolbar.TryAddChild(new MGTextBlock(_window, "Alpha Keys")
        {
            PreferredWidth = 84,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.8f,
        });
        alphaToolbar.TryAddChild(CreateCompactButton("Add Alpha", () =>
        {
            Change(AddGradientAlphaKey(currentGradient), true);
        }));
        stack.TryAddChild(alphaToolbar);

        for (int keyIndex = 0; keyIndex < gradient.AlphaKeys.Count; keyIndex++)
        {
            int capturedIndex = keyIndex;
            AlphaGradientKey key = gradient.AlphaKeys[keyIndex];
            var row = new MGStackPanel(_window, Orientation.Horizontal)
            {
                Spacing = 4,
            };
            row.TryAddChild(new MGTextBlock(_window, $"#{keyIndex + 1}")
            {
                PreferredWidth = 28,
                VerticalAlignment = VerticalAlignment.Center,
            });
            row.TryAddChild(CreateLabeledFloatField("T", key.Time, 0.0f, 1.0f, 0.05f, value =>
            {
                AlphaGradientKey currentKey = GetAlphaKeyOrFallback(currentGradient, capturedIndex, key);
                int target = MovedKeyIndex(currentGradient.AlphaKeys, capturedIndex, value, static entry => entry.Time);
                Change(ReplaceGradientAlphaKey(currentGradient, capturedIndex, value, currentKey.Alpha), true,
                    () => Selection.Move(alphaPrefix, capturedIndex, target));
            }));
            row.TryAddChild(CreateLabeledFloatField("A", key.Alpha, 0.0f, 1.0f, 0.05f, value =>
            {
                AlphaGradientKey currentKey = GetAlphaKeyOrFallback(currentGradient, capturedIndex, key);
                Change(ReplaceGradientAlphaKey(currentGradient, capturedIndex, currentKey.Time, value), false);
            }));
            row.TryAddChild(CreateCompactButton("Remove", () =>
            {
                int count = currentGradient.AlphaKeys.Count;
                Change(RemoveGradientAlphaKey(currentGradient, capturedIndex), true,
                    () => Selection.Remove(alphaPrefix, count, capturedIndex));
            }));
            stack.TryAddChild(row);
        }

        return stack;
    }

    private static int MovedKeyIndex<T>(IReadOnlyList<T> keys, int index, float time, Func<T, float> getTime)
    {
        int target = 0;
        // The curve and gradient builders keep insertion order when times are equal.
        for (int other = 0; other < keys.Count; other++)
        {
            float otherTime = getTime(keys[other]);
            if (other != index && (otherTime < time || otherTime == time && other < index))
            {
                target++;
            }
        }

        return target;
    }

    private void ForgetGradientKeys(string path, ColorGradient gradient)
    {
        ForgetKeys(path + "/color", gradient?.ColorKeys.Count ?? 0);
        ForgetKeys(path + "/alpha", gradient?.AlphaKeys.Count ?? 0);
    }

    private void ForgetKeys(string prefix, int count)
    {
        for (int index = 0; index < count; index++)
        {
            Selection.RemoveBranch(prefix + index);
        }
    }

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = 84,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private MGButton CreateCompactButton(string label, Action onClick)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = 72,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private void ApplyChange(Action change, string label, bool refreshInspector = false)
    {
        if (_particleAsset == null)
        {
            return;
        }

        try
        {
            var beforeSnapshot = new EffectEditSnapshot(ParticleAssetEditing.Capture(_particleAsset), Selection.Capture());
            change();

            string afterData = ParticleAssetEditing.Capture(_particleAsset);
            if (string.Equals(beforeSnapshot.Data, afterData, StringComparison.Ordinal))
            {
                Selection.Restore(beforeSnapshot.Ids);
                return;
            }

            BuildSelectionProjection();
            if (TryGetHistoryContext(out var historyContext))
            {
                var afterSnapshot = new EffectEditSnapshot(afterData, Selection.Capture());
                bool commandHasExecuted = false;
                EditorHistoryService.Current.Execute(
                    historyContext,
                    new EditorDelegateCommand(
                        BuildParticleCommandDescription(label),
                        () =>
                        {
                            if (!commandHasExecuted)
                            {
                                commandHasExecuted = true;
                                RefreshChangedParticleState(refreshInspector);
                                return;
                            }

                            ApplySerializedParticleAssetState(afterSnapshot, refreshInspector: true);
                        },
                        () => ApplySerializedParticleAssetState(beforeSnapshot, refreshInspector: true)));
                return;
            }

            RefreshChangedParticleState(refreshInspector);
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            SetStatus($"Failed to update {label}: {exception.Message}");
        }
    }

    private void RefreshChangedParticleState(bool refreshInspector)
    {
        Selection.Publish();
        UpdateDirtyStateFromCurrentParticle();
        RefreshHeaderText();
        RefreshSourceText();
        RefreshStatusText();
        _particlePreview?.RefreshParticleAsset(_particleAsset);
        RefreshDocumentProblems();
        if (refreshInspector)
        {
            RefreshInspector();
        }
        TimelineDataChanged?.Invoke();
    }

    private void ApplySerializedParticleAssetState(EffectEditSnapshot snapshot, bool refreshInspector)
    {
        if (!TryCreateParticleAssetFromSnapshot(snapshot.Data, out var particleAsset))
        {
            SetStatus("Unable to apply particle history state.");
            return;
        }

        ApplyLoadedAssetMetadata(particleAsset);
        _particleAsset = particleAsset;
        Selection.Restore(snapshot.Ids);
        BuildSelectionProjection();
        Selection.Publish();
        UpdateDirtyStateFromCurrentParticle();
        RefreshHeaderText();
        RefreshSourceText();
        RefreshStatusText();

        _particlePreview?.RefreshParticleAsset(particleAsset);
        RefreshDocumentProblems();

        if (refreshInspector)
        {
            RefreshInspector();
        }
        TimelineDataChanged?.Invoke();
    }

    private bool TryCreateParticleAssetFromSnapshot(string snapshot, out ParticleEffectAsset particleAsset)
    {
        try
        {
            particleAsset = ParticleAssetEditing.Restore(snapshot);
            return true;
        }
        catch (Exception exception)
        {
            particleAsset = null;
            Logs.WriteException(exception);
            return false;
        }
    }

    private void RefreshDocumentProblems()
    {
        if (_problemsText != null)
        {
            _problemsText.Text = GetDocumentProblems();
        }
    }

    private string GetDocumentProblems()
    {
        var problems = _particleAsset.Emitters.Count == 0 ? Array.Empty<string>() : _particleAsset.Validate();
        return problems.Count == 0 ? "Preview not checked" : FTTokenizer.EscapeMarkdown(string.Join("\n", problems));
    }

    private void ApplyLoadedAssetMetadata(ParticleEffectAsset particleAsset)
    {
        if (string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            particleAsset.AssetId = particleAsset.Id;
            return;
        }

        particleAsset.FileName = _loadedRelativePath;
        var assetInfo = AssetCatalog.GetByFileName(_loadedRelativePath)
                        ?? AssetCatalog.GetByFileName(_loadedRelativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        particleAsset.AssetId = assetInfo?.Id ?? particleAsset.Id;
        if (assetInfo != null)
        {
            particleAsset.FileName = assetInfo.FileName;
        }
    }

    private void UpdateDirtyStateFromCurrentParticle()
    {
        if (_particleAsset == null)
        {
            SetDirty(false);
            return;
        }

        SetDirty(!string.Equals(SerializeParticleAsset(_particleAsset), _savedSnapshot, StringComparison.Ordinal));
    }

    private static string BuildParticleCommandDescription(string label)
        => label.StartsWith("Add ", StringComparison.OrdinalIgnoreCase)
           || label.StartsWith("Remove ", StringComparison.OrdinalIgnoreCase)
           || label.StartsWith("Move ", StringComparison.OrdinalIgnoreCase)
           || label.StartsWith("Resize ", StringComparison.OrdinalIgnoreCase)
            ? label
            : $"Set {label}";

    private void RefreshHeaderText()
    {
        if (_headerText != null && _particleAsset != null)
        {
            _headerText.Text = EditorMarkup.Bold(_particleAsset.Name);
        }
    }

    private void RefreshSourceText()
    {
        if (_sourceText != null && _particleAsset != null)
        {
            string id = _particleAsset.AssetId != Guid.Empty ? _particleAsset.AssetId.ToString() : _particleAsset.Id.ToString();
            string source = string.IsNullOrWhiteSpace(_loadedRelativePath) ? "<unsaved>" : _loadedRelativePath;
            _sourceText.Text = $"Source: {FTTokenizer.EscapeMarkdown(source)}\nId: {id}  Version: {_particleAsset.Version}";
        }
    }

    private void RefreshStatusText()
    {
        if (_statusText == null)
        {
            return;
        }

        _statusText.Text = string.IsNullOrWhiteSpace(_loadedRelativePath)
            ? string.Empty
            : IsDirty ? $"Modified {FTTokenizer.EscapeMarkdown(_loadedRelativePath)}" : $"Asset: {FTTokenizer.EscapeMarkdown(_loadedRelativePath)}";
    }

    private void SetStatus(string message)
    {
        if (_statusText != null)
        {
            _statusText.Text = FTTokenizer.EscapeMarkdown(message);
        }
    }

    private void SetDirty(bool isDirty)
    {
        if (_isDirty == isDirty)
        {
            return;
        }

        _isDirty = isDirty;
        DirtyStateChanged?.Invoke(this);
    }

    private bool TryApplyAutomationProperty(string propertyKey, string rawValue, out string statusMessage)
    {
        statusMessage = string.Empty;
        if (_particleAsset == null)
        {
            statusMessage = "No particle asset loaded.";
            return false;
        }

        if (!TryResolveAutomationPropertyTarget(propertyKey, out var emitterIndex, out var normalizedProperty, out statusMessage))
        {
            return false;
        }

        if (normalizedProperty == "name" && emitterIndex < 0)
        {
            ApplyChange(() => _particleAsset.Name = rawValue, "Name");
            return true;
        }

        if (emitterIndex < 0 || emitterIndex >= _particleAsset.Emitters.Count)
        {
            statusMessage = $"Emitter index {emitterIndex} is out of range.";
            return false;
        }

        var emitter = _particleAsset.Emitters[emitterIndex];
        string path = $"{EmitterPrefix}{emitterIndex}/{CurvesId}";
        switch (normalizedProperty)
        {
            case "name":
                ApplyChange(() => emitter.Name = rawValue, "Emitter Name", refreshInspector: true);
                return true;
            case "enabled":
                return TryApplyBoolean(rawValue, value => emitter.Enabled = value, "Enabled", out statusMessage);
            case "duration":
                return TryApplyFloat(rawValue, 0.01f, value => emitter.Duration = value, "Duration", out statusMessage);
            case "looping":
                return TryApplyBoolean(rawValue, value => emitter.Looping = value, "Looping", out statusMessage);
            case "maxparticles":
                return TryApplyInt(rawValue, 1, value => emitter.MaxParticles = value, "Max Particles", out statusMessage);
            case "rate":
            case "rateovertime":
                return TryApplyFloat(rawValue, 0.0f, value => emitter.Emission.RateOverTime = value, "Rate", out statusMessage);
            case "shape":
                return TryApplyEnum<ParticleShapeType>(rawValue, value => emitter.Shape.ShapeType = value, "Shape", out statusMessage);
            case "lifetimemin":
                return TryApplyFloat(rawValue, 0.001f, value => emitter.Initial.Lifetime = new FloatRange(value, emitter.Initial.Lifetime.Max), "Lifetime Min", out statusMessage);
            case "lifetimemax":
                return TryApplyFloat(rawValue, 0.001f, value => emitter.Initial.Lifetime = new FloatRange(emitter.Initial.Lifetime.Min, value), "Lifetime Max", out statusMessage);
            case "speedmin":
                return TryApplyFloat(rawValue, 0.0f, value => emitter.Initial.Speed = new FloatRange(value, emitter.Initial.Speed.Max), "Speed Min", out statusMessage);
            case "speedmax":
                return TryApplyFloat(rawValue, 0.0f, value => emitter.Initial.Speed = new FloatRange(emitter.Initial.Speed.Min, value), "Speed Max", out statusMessage);
            case "sizeminx":
                return TryApplyFloat(rawValue, 0.0f, value => emitter.Initial.Size = new Vector2Range(new Vector2(value, emitter.Initial.Size.Min.Y), emitter.Initial.Size.Max), "Size Min X", out statusMessage);
            case "sizeminy":
                return TryApplyFloat(rawValue, 0.0f, value => emitter.Initial.Size = new Vector2Range(new Vector2(emitter.Initial.Size.Min.X, value), emitter.Initial.Size.Max), "Size Min Y", out statusMessage);
            case "sizemaxx":
                return TryApplyFloat(rawValue, 0.0f, value => emitter.Initial.Size = new Vector2Range(emitter.Initial.Size.Min, new Vector2(value, emitter.Initial.Size.Max.Y)), "Size Max X", out statusMessage);
            case "sizemaxy":
                return TryApplyFloat(rawValue, 0.0f, value => emitter.Initial.Size = new Vector2Range(emitter.Initial.Size.Min, new Vector2(emitter.Initial.Size.Max.X, value)), "Size Max Y", out statusMessage);
            case "blend":
                return TryApplyEnum<ParticleBlendMode>(rawValue, value => emitter.Renderer.BlendMode = value, "Blend", out statusMessage);
            case "texture":
                return TryApplyGuid(rawValue, value => emitter.Renderer.TextureAssetId = value, "Texture", out statusMessage);
            case "flipbookcolumns":
            case "atlascolumns":
                return TryApplyInt(rawValue, 1, value => emitter.Renderer.Flipbook.Columns = value, "Flipbook Columns", out statusMessage);
            case "flipbookrows":
            case "atlasrows":
                return TryApplyInt(rawValue, 1, value => emitter.Renderer.Flipbook.Rows = value, "Flipbook Rows", out statusMessage);
            case "flipbookframes":
            case "flipbookframecount":
            case "framecount":
                return TryApplyInt(rawValue, 1, value => emitter.Renderer.Flipbook.FrameCount = value, "Flipbook Frames", out statusMessage);
            case "randomframe":
            case "randomstartframe":
            case "flipbookrandomstart":
                return TryApplyBoolean(rawValue, value => emitter.Renderer.Flipbook.RandomStartFrame = value, "Random Frame", out statusMessage);
            case "flipbookfps":
            case "framespersecond":
                return TryApplyFloat(rawValue, 0.0f, value => emitter.Renderer.Flipbook.FramesPerSecond = value, "Flipbook FPS", out statusMessage);
            case "flipbookcurve":
            case "frameoverlifetime":
            case "flipbookcurvepreset":
                return TryApplyFloatCurvePreset(rawValue, path + "/flipbookcurve", emitter.Renderer.Flipbook.FrameOverLifetime,
                    value => emitter.Renderer.Flipbook.FrameOverLifetime = value, "Flipbook Curve", out statusMessage);
            case "color":
            case "startcolor":
                return TryApplyColor(rawValue, value =>
                {
                    ForgetGradientKeys(path + "/startgradient", emitter.Initial.StartColor);
                    emitter.Initial.StartColor = ColorGradient.Constant(value);
                }, "Color", out statusMessage);
            case "startgradient":
            case "startcolorgradient":
            case "startcolorpreset":
                if (NormalizePropertyKey(rawValue.Trim()) is "fire" or "smoke" or "magic" or "magicblue")
                {
                    statusMessage = $"Gradient preset '{rawValue}' is transparent at birth and cannot be a start gradient. Use 'colorlifetime' instead.";
                    return false;
                }

                return TryApplyGradientPreset(rawValue, path + "/startgradient", emitter.Initial.StartColor,
                    value => emitter.Initial.StartColor = value, "Start Gradient", out statusMessage);
            case "sizecurve":
            case "sizeoverlifetime":
            case "sizecurvepreset":
                return TryApplyFloatCurvePreset(rawValue, path + "/sizecurve", emitter.Simulation.SizeOverLifetime,
                    value => emitter.Simulation.SizeOverLifetime = value, "Size Curve", out statusMessage);
            case "alphacurve":
            case "alphaoverlifetime":
            case "alphacurvepreset":
                return TryApplyFloatCurvePreset(rawValue, path + "/alphacurve", emitter.Simulation.AlphaOverLifetime,
                    value => emitter.Simulation.AlphaOverLifetime = value, "Alpha Curve", out statusMessage);
            case "velocitycurve":
            case "velocityoverlifetime":
            case "velocitycurvepreset":
                return TryApplyFloatCurvePreset(rawValue, path + "/velocitycurve", emitter.Simulation.VelocityOverLifetime,
                    value => emitter.Simulation.VelocityOverLifetime = value, "Velocity Curve", out statusMessage);
            case "colorlifetime":
            case "coloroverlifetime":
            case "colorgradient":
            case "colorgradientpreset":
                return TryApplyGradientPreset(rawValue, path + "/colorlifetime", emitter.Simulation.ColorOverLifetime,
                    value => emitter.Simulation.ColorOverLifetime = value, "Color Lifetime", out statusMessage);
            default:
                statusMessage = $"Unknown particle property '{propertyKey}'.";
                return false;
        }
    }

    private bool TryApplyBoolean(string rawValue, Action<bool> setter, string label, out string statusMessage)
    {
        if (!bool.TryParse(rawValue, out bool value))
        {
            statusMessage = $"Unable to parse boolean value '{rawValue}'.";
            return false;
        }

        ApplyChange(() => setter(value), label);
        statusMessage = string.Empty;
        return true;
    }

    private bool TryApplyFloat(string rawValue, float minimum, Action<float> setter, string label, out string statusMessage)
    {
        if (!float.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
            || float.IsNaN(value)
            || float.IsInfinity(value)
            || value < minimum)
        {
            statusMessage = $"Unable to parse valid numeric value '{rawValue}' for {label}.";
            return false;
        }

        ApplyChange(() => setter(value), label);
        statusMessage = string.Empty;
        return true;
    }

    private bool TryApplyInt(string rawValue, int minimum, Action<int> setter, string label, out string statusMessage)
    {
        if (!int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value < minimum)
        {
            statusMessage = $"Unable to parse valid integer value '{rawValue}' for {label}.";
            return false;
        }

        ApplyChange(() => setter(value), label);
        statusMessage = string.Empty;
        return true;
    }

    private bool TryApplyEnum<TEnum>(string rawValue, Action<TEnum> setter, string label, out string statusMessage)
        where TEnum : struct, Enum
    {
        if (!Enum.TryParse(rawValue, ignoreCase: true, out TEnum value))
        {
            statusMessage = $"Unable to parse {label} value '{rawValue}'.";
            return false;
        }

        ApplyChange(() => setter(value), label);
        statusMessage = string.Empty;
        return true;
    }

    private bool TryApplyGuid(string rawValue, Action<Guid> setter, string label, out string statusMessage)
    {
        Guid value;
        if (string.Equals(rawValue, "none", StringComparison.OrdinalIgnoreCase)
            || string.Equals(rawValue, "empty", StringComparison.OrdinalIgnoreCase))
        {
            value = Guid.Empty;
        }
        else if (!Guid.TryParse(rawValue, out value))
        {
            statusMessage = $"Unable to parse {label} asset id '{rawValue}'.";
            return false;
        }

        ApplyChange(() => setter(value), label);
        statusMessage = string.Empty;
        return true;
    }

    private bool TryApplyColor(string rawValue, Action<Color> setter, string label, out string statusMessage)
    {
        if (!TryParseColor(rawValue, out Color color, out statusMessage))
        {
            return false;
        }

        ApplyChange(() => setter(color), label, refreshInspector: true);
        statusMessage = string.Empty;
        return true;
    }

    private bool TryApplyFloatCurvePreset(string rawValue, string path, FloatCurve current, Action<FloatCurve> setter, string label, out string statusMessage)
    {
        if (!TryCreateFloatCurve(rawValue, out FloatCurve curve, out statusMessage))
        {
            return false;
        }

        ApplyChange(() =>
        {
            ForgetKeys(path + "/key", current?.Keys.Count ?? 0);
            setter(curve);
        }, label, refreshInspector: true);
        statusMessage = string.Empty;
        return true;
    }

    private bool TryApplyGradientPreset(string rawValue, string path, ColorGradient current, Action<ColorGradient> setter, string label, out string statusMessage)
    {
        if (!TryCreateGradient(rawValue, out ColorGradient gradient, out statusMessage))
        {
            return false;
        }

        ApplyChange(() =>
        {
            ForgetGradientKeys(path, current);
            setter(gradient);
        }, label, refreshInspector: true);
        statusMessage = string.Empty;
        return true;
    }

    private static bool TryParseColor(string rawValue, out Color color, out string statusMessage)
    {
        color = Color.White;
        string[] components = rawValue.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (components.Length != 3 && components.Length != 4)
        {
            statusMessage = $"Color value '{rawValue}' must use R,G,B or R,G,B,A.";
            return false;
        }

        Span<byte> values = stackalloc byte[4];
        values[3] = 255;
        for (int componentIndex = 0; componentIndex < components.Length; componentIndex++)
        {
            if (!byte.TryParse(components[componentIndex], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[componentIndex]))
            {
                statusMessage = $"Color component '{components[componentIndex]}' must be between 0 and 255.";
                return false;
            }
        }

        byte red = values[0];
        byte green = values[1];
        byte blue = values[2];
        byte alpha = values[3];
        color = new Color(red, green, blue, alpha);
        statusMessage = string.Empty;
        return true;
    }

    private static bool TryCreateFloatCurve(string rawValue, out FloatCurve curve, out string statusMessage)
    {
        curve = FloatCurve.Constant(1.0f);
        statusMessage = string.Empty;

        string trimmedValue = rawValue.Trim();
        if (trimmedValue.StartsWith("constant", StringComparison.OrdinalIgnoreCase))
        {
            float constantValue = 1.0f;
            int separatorIndex = trimmedValue.IndexOfAny(new[] { ':', '=' });
            if (separatorIndex >= 0)
            {
                string valueText = trimmedValue[(separatorIndex + 1)..].Trim();
                if (!float.TryParse(valueText, NumberStyles.Float, CultureInfo.InvariantCulture, out constantValue)
                    || float.IsNaN(constantValue)
                    || float.IsInfinity(constantValue))
                {
                    statusMessage = $"Unable to parse curve constant value '{valueText}'.";
                    return false;
                }
            }

            curve = FloatCurve.Constant(constantValue);
            return true;
        }

        switch (NormalizePropertyKey(trimmedValue))
        {
            case "reset":
            case "one":
                curve = FloatCurve.Constant(1.0f);
                return true;
            case "zero":
                curve = FloatCurve.Constant(0.0f);
                return true;
            case "fadein":
                curve = FloatCurve.FadeIn();
                return true;
            case "fadeout":
                curve = FloatCurve.FadeOut();
                return true;
            case "bell":
                curve = FloatCurve.Bell();
                return true;
            case "pulse":
                curve = FloatCurve.Pulse();
                return true;
            case "easeout":
                curve = FloatCurve.EaseOut();
                return true;
            case "pop":
                curve = FloatCurve.Pop();
                return true;
            default:
                statusMessage = $"Unknown curve preset '{rawValue}'.";
                return false;
        }
    }

    private static bool TryCreateGradient(string rawValue, out ColorGradient gradient, out string statusMessage)
    {
        gradient = ColorGradient.White;
        statusMessage = string.Empty;

        string trimmedValue = rawValue.Trim();
        if (trimmedValue.StartsWith("constant", StringComparison.OrdinalIgnoreCase))
        {
            int separatorIndex = trimmedValue.IndexOfAny(new[] { ':', '=' });
            if (separatorIndex < 0)
            {
                gradient = ColorGradient.White;
                return true;
            }

            string colorText = trimmedValue[(separatorIndex + 1)..].Trim();
            if (!TryParseColor(colorText, out Color color, out statusMessage))
            {
                return false;
            }

            gradient = ColorGradient.Constant(color);
            return true;
        }

        switch (NormalizePropertyKey(trimmedValue))
        {
            case "reset":
            case "white":
                gradient = ColorGradient.White;
                return true;
            case "fire":
                gradient = ColorGradient.Fire();
                return true;
            case "smoke":
                gradient = ColorGradient.Smoke();
                return true;
            case "magic":
            case "magicblue":
                gradient = ColorGradient.MagicBlue();
                return true;
            case "spark":
                gradient = ColorGradient.Spark();
                return true;
            case "ember":
                gradient = ColorGradient.Ember();
                return true;
            default:
                statusMessage = $"Unknown gradient preset '{rawValue}'.";
                return false;
        }
    }

    private bool TryResolveAutomationPropertyTarget(string propertyKey, out int emitterIndex, out string normalizedProperty, out string statusMessage)
    {
        emitterIndex = 0;
        statusMessage = string.Empty;
        normalizedProperty = NormalizePropertyKey(propertyKey);
        string rawProperty = propertyKey.Trim();

        if (rawProperty.StartsWith("asset.", StringComparison.OrdinalIgnoreCase))
        {
            emitterIndex = -1;
            normalizedProperty = NormalizePropertyKey(rawProperty[6..]);
            return true;
        }

        if (!rawProperty.StartsWith("emitter", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        int dotIndex = rawProperty.IndexOf('.');
        if (dotIndex <= "emitter".Length)
        {
            statusMessage = $"Particle property '{propertyKey}' must use emitterN.property syntax.";
            return false;
        }

        string indexText = rawProperty["emitter".Length..dotIndex];
        if (!int.TryParse(indexText, NumberStyles.Integer, CultureInfo.InvariantCulture, out emitterIndex))
        {
            statusMessage = $"Unable to parse emitter index '{indexText}'.";
            return false;
        }

        normalizedProperty = NormalizePropertyKey(rawProperty[(dotIndex + 1)..]);
        return true;
    }

    private bool TryGetHistoryContext(out EditorHistoryContext historyContext)
    {
        if (string.IsNullOrWhiteSpace(_historyContextId))
        {
            historyContext = EditorHistoryContext.Empty;
            return false;
        }

        historyContext = new EditorHistoryContext(EditorHistoryContextKind.Particle, _historyContextId);
        return true;
    }

    private static Color GetGradientPreviewColor(ColorGradient gradient)
        => gradient.Evaluate(0.0f);

    private static string DescribeCurve(FloatCurve curve)
    {
        if (curve.Keys.Count == 0)
        {
            return "keys=0";
        }

        FloatCurveKey firstKey = curve.Keys[0];
        FloatCurveKey lastKey = curve.Keys[curve.Keys.Count - 1];
        return string.Create(CultureInfo.InvariantCulture,
            $"keys={curve.Keys.Count} first=({firstKey.Time:0.###},{firstKey.Value:0.###}) last=({lastKey.Time:0.###},{lastKey.Value:0.###})");
    }

    private static string DescribeGradient(ColorGradient gradient)
    {
        Color firstColor = gradient.Evaluate(0.0f);
        Color lastColor = gradient.Evaluate(1.0f);
        return string.Create(CultureInfo.InvariantCulture,
            $"colors={gradient.ColorKeys.Count} alphas={gradient.AlphaKeys.Count} first=({firstColor.R},{firstColor.G},{firstColor.B},{firstColor.A}) last=({lastColor.R},{lastColor.G},{lastColor.B},{lastColor.A})");
    }

    private static FloatCurve CloneCurve(FloatCurve curve)
    {
        var clone = new FloatCurve();
        for (int keyIndex = 0; keyIndex < curve.Keys.Count; keyIndex++)
        {
            clone.AddKey(curve.Keys[keyIndex]);
        }

        return clone;
    }

    private static FloatCurve AddCurveKey(FloatCurve curve)
    {
        var result = CloneCurve(curve);
        result.AddKey(1.0f, curve.Keys.Count == 0 ? 1.0f : curve.Keys[curve.Keys.Count - 1].Value);
        return result;
    }

    private static FloatCurve ReplaceCurveKey(FloatCurve curve, int keyIndex, float time, float value)
    {
        var result = new FloatCurve();
        for (int index = 0; index < curve.Keys.Count; index++)
        {
            FloatCurveKey key = curve.Keys[index];
            result.AddKey(index == keyIndex ? new FloatCurveKey(time, value) : key);
        }

        return result;
    }

    private static FloatCurve RemoveCurveKey(FloatCurve curve, int keyIndex)
    {
        var result = new FloatCurve();
        for (int index = 0; index < curve.Keys.Count; index++)
        {
            if (index != keyIndex)
            {
                result.AddKey(curve.Keys[index]);
            }
        }

        return result;
    }

    private static FloatCurveKey GetCurveKeyOrFallback(FloatCurve curve, int keyIndex, FloatCurveKey fallback)
        => keyIndex >= 0 && keyIndex < curve.Keys.Count ? curve.Keys[keyIndex] : fallback;

    private static ColorGradient CloneGradient(ColorGradient gradient)
    {
        var clone = new ColorGradient();
        for (int keyIndex = 0; keyIndex < gradient.ColorKeys.Count; keyIndex++)
        {
            clone.AddColorKey(gradient.ColorKeys[keyIndex]);
        }

        for (int keyIndex = 0; keyIndex < gradient.AlphaKeys.Count; keyIndex++)
        {
            clone.AddAlphaKey(gradient.AlphaKeys[keyIndex]);
        }

        return clone;
    }

    private static ColorGradient AddGradientColorKey(ColorGradient gradient)
    {
        var result = CloneGradient(gradient);
        // The added key copies the last one, its intensity included (ADR-0397).
        ColorGradientKey last = gradient.ColorKeys.Count == 0 ? new ColorGradientKey(1.0f, Color.White) : gradient.ColorKeys[gradient.ColorKeys.Count - 1];
        result.AddColorKey(1.0f, last.Color, last.Intensity);
        return result;
    }

    private static ColorGradient AddGradientAlphaKey(ColorGradient gradient)
    {
        var result = CloneGradient(gradient);
        float alpha = gradient.AlphaKeys.Count == 0 ? 1.0f : gradient.AlphaKeys[gradient.AlphaKeys.Count - 1].Alpha;
        result.AddAlphaKey(1.0f, alpha);
        return result;
    }

    private static ColorGradient ReplaceGradientColorKey(ColorGradient gradient, int keyIndex, float time, Color color, float intensity)
    {
        var result = new ColorGradient();
        for (int index = 0; index < gradient.ColorKeys.Count; index++)
        {
            ColorGradientKey key = gradient.ColorKeys[index];
            result.AddColorKey(index == keyIndex ? new ColorGradientKey(time, color, intensity) : key);
        }

        for (int index = 0; index < gradient.AlphaKeys.Count; index++)
        {
            result.AddAlphaKey(gradient.AlphaKeys[index]);
        }

        return result;
    }

    private static ColorGradient ReplaceGradientAlphaKey(ColorGradient gradient, int keyIndex, float time, float alpha)
    {
        var result = new ColorGradient();
        for (int index = 0; index < gradient.ColorKeys.Count; index++)
        {
            result.AddColorKey(gradient.ColorKeys[index]);
        }

        for (int index = 0; index < gradient.AlphaKeys.Count; index++)
        {
            AlphaGradientKey key = gradient.AlphaKeys[index];
            result.AddAlphaKey(index == keyIndex ? new AlphaGradientKey(time, alpha) : key);
        }

        return result;
    }

    private static ColorGradient RemoveGradientColorKey(ColorGradient gradient, int keyIndex)
    {
        var result = new ColorGradient();
        for (int index = 0; index < gradient.ColorKeys.Count; index++)
        {
            if (index != keyIndex)
            {
                result.AddColorKey(gradient.ColorKeys[index]);
            }
        }

        for (int index = 0; index < gradient.AlphaKeys.Count; index++)
        {
            result.AddAlphaKey(gradient.AlphaKeys[index]);
        }

        return result;
    }

    private static ColorGradient RemoveGradientAlphaKey(ColorGradient gradient, int keyIndex)
    {
        var result = new ColorGradient();
        for (int index = 0; index < gradient.ColorKeys.Count; index++)
        {
            result.AddColorKey(gradient.ColorKeys[index]);
        }

        for (int index = 0; index < gradient.AlphaKeys.Count; index++)
        {
            if (index != keyIndex)
            {
                result.AddAlphaKey(gradient.AlphaKeys[index]);
            }
        }

        return result;
    }

    /// <summary>The value the HDR picker shows for a colour key: its colour times its intensity (ADR-0397).</summary>
    internal static Vector3 HdrValue(ColorGradientKey key) => key.Color.ToVector3() * key.Intensity;

    /// <summary>
    /// Splits an HDR value of the picker into the 8-bit colour and the intensity of a colour key (ADR-0397): the intensity is the
    /// largest channel, at least 1, and the colour is the value divided by it, rounded to the nearest 8-bit level. The alpha of
    /// the key is kept. The split is the one form of a value, as the intensity of an HDR picker is derived from the value: a
    /// value whose channels are all 1 or less has the intensity 1, so a key (96, 64, 24) × 2 edited without change becomes
    /// (192, 128, 48) × 1, the same light, and needs no intensity in the file.
    /// </summary>
    internal static void SplitHdr(Vector3 value, byte alpha, out Color color, out float intensity)
    {
        value = Vector3.Max(value, Vector3.Zero);
        intensity = MathF.Max(1.0f, MathF.Max(value.X, MathF.Max(value.Y, value.Z)));
        Vector3 baseColor = Vector3.Clamp(value / intensity, Vector3.Zero, Vector3.One) * 255.0f;
        color = new Color((int)MathF.Round(baseColor.X), (int)MathF.Round(baseColor.Y), (int)MathF.Round(baseColor.Z), (int)alpha);
    }

    private static ColorGradientKey GetColorKeyOrFallback(ColorGradient gradient, int keyIndex, ColorGradientKey fallback)
        => keyIndex >= 0 && keyIndex < gradient.ColorKeys.Count ? gradient.ColorKeys[keyIndex] : fallback;

    private static AlphaGradientKey GetAlphaKeyOrFallback(ColorGradient gradient, int keyIndex, AlphaGradientKey fallback)
        => keyIndex >= 0 && keyIndex < gradient.AlphaKeys.Count ? gradient.AlphaKeys[keyIndex] : fallback;

    private static bool IsTextureAsset(AssetInfo assetInfo)
    {
        string assetType = assetInfo.AssetType;
        return string.Equals(assetType, "texture", StringComparison.OrdinalIgnoreCase)
               || string.Equals(assetType, "png", StringComparison.OrdinalIgnoreCase)
               || string.Equals(assetType, "jpg", StringComparison.OrdinalIgnoreCase)
               || string.Equals(assetType, "jpeg", StringComparison.OrdinalIgnoreCase)
               || string.Equals(assetType, "bmp", StringComparison.OrdinalIgnoreCase)
               || string.Equals(assetType, "tga", StringComparison.OrdinalIgnoreCase)
               || string.Equals(assetType, "dds", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizePropertyKey(string value)
    {
        Span<char> buffer = stackalloc char[value.Length];
        int length = 0;
        for (int index = 0; index < value.Length; index++)
        {
            char character = value[index];
            if (character == '_' || character == '-' || char.IsWhiteSpace(character))
            {
                continue;
            }

            buffer[length] = char.ToLowerInvariant(character);
            length++;
        }

        return new string(buffer[..length]);
    }

    private static string SerializeParticleAsset(ParticleEffectAsset particleAsset)
    {
        var document = new JObject();
        ParticleEffectAssetJsonWriter.Save(particleAsset, document);
        return document.ToString(Formatting.None);
    }
}