using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Particles;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Controls.Timeline.Playback;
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

public sealed partial class ParticleAssetInspectorPanel : IDisposable
{
    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "particle";

    /// <summary>Editor key of the texture selector of an emitter, narrowed to the texture assets.</summary>
    internal const string TextureEditorKey = "particle-texture";
    internal const string ModelEditorKey = "particle-static-model";

    /// <summary>What a new emitter and a new burst hold: the value a row goes back to when it is reset.</summary>
    private static readonly ParticleEmitterDefinition Defaults = new();
    private static readonly RateModule RateDefaults = new();
    private static readonly ShapeModule ShapeDefaults = new();
    private static readonly ParticleModule ParticleDefaults = new();
    private static readonly AddVelocityModule AddedVelocityDefaults = new();
    private static readonly FlipModule FlipDefaults = new();
    private static readonly DrawModule DrawDefaults = new();
    private static readonly FlipbookModule FlipbookDefaults = new();
    private static readonly ParticleBurst DefaultBurst = new();
    private static readonly ForceModule DefaultForce = new AttractionModule();

    private readonly MGWindow _window;
    private readonly CurveAndGradientEditors _keyEditors;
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
        Selection.SelectionChanged += SyncInspectorView;
        _keyEditors = new CurveAndGradientEditors(window, Selection, ApplyChange);
    }

    private void RevealSelection()
    {
        SyncInspectorView();
        Selection.Reveal(_inspector, scrollToGroup: true);
    }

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
            nodes[i] = new SystemOverviewCanvas.Node(entry.Id, entry.Label, BuildOverviewRows(i));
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
                PlayPauseKey = () => TimelineTransportCommands.PlayPauseFromKey(_particlePreview),
                PreviewSubject = () => _particlePreview.PreviewEntity,
                PreviewParticleForce = () => SelectedForce is { } force && _particlePreview.PreviewEntity?.RootComponent is { } root
                    ? (force, root.WorldMatrixWithScale)
                    : null,
            };

            var documentRoot = new MGDockPanel(_window);
            documentRoot.TryAddChild(_particlePreview.CreateViewportToolbar(FrameParticlePreview), Dock.Top);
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
            var settings = new ParticleEmitterSettings(emitter);
            FlipbookModule flipbook = emitter.FindModule<FlipbookModule>() ?? FlipbookDefaults;
            result.Add(string.Create(CultureInfo.InvariantCulture,
                    $"Emitter[{emitterIndex}]: {emitter.Name}, enabled={emitter.Enabled}, duration={emitter.Duration:0.###}, looping={emitter.Looping}, max={emitter.MaxParticles}, rate={settings.RateOverTime:0.###}, shape={settings.Shape.ShapeType}, blend={settings.Draw.BlendMode}, flipbook={flipbook.Columns}x{flipbook.Rows}/{flipbook.FrameCount} fps={flipbook.FramesPerSecond:0.###}"));
            result.Add($"Emitter[{emitterIndex}] Curves: size={DescribeCurve(settings.SizeOverLifetime)}, alpha={DescribeCurve(settings.AlphaOverLifetime)}, velocity={DescribeCurve(settings.VelocityOverLifetime)}");
            result.Add($"Emitter[{emitterIndex}] Gradients: start={DescribeGradient(settings.Particle.StartColor)}, color={DescribeGradient(settings.ColorOverLifetime)}");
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

        _lastChangeFailure = null;
        bool parsed = TryApplyAutomationProperty(propertyKey, rawValue ?? string.Empty, out string statusMessage);
        // A value that parses may still be refused while it is applied, by a range for instance.
        if (_lastChangeFailure != null)
        {
            error = _lastChangeFailure;
            return false;
        }

        if (!parsed)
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
        _shownView = GetSelectedView();
        var (shownEmitter, shownModule) = _shownView;
        if (shownEmitter < 0)
        {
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

        }

        var emitters = builder.Category("emitters", $"Emitters ({_particleAsset.Emitters.Count})");
        if (shownModule >= 0)
        {
            BuildModuleView(emitters, _particleAsset.Emitters[shownEmitter], shownEmitter, shownModule);
        }
        else if (shownEmitter >= 0)
        {
            BuildEmitterGroup(emitters, _particleAsset.Emitters[shownEmitter], shownEmitter);
        }
        else
        {
            emitters.CustomRow("add", CreateButton("Add Emitter", AddEmitter), spansRow: true);
            if (_particleAsset.Emitters.Count == 0)
            {
                emitters.Header("none", "No emitters in asset.");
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
        }

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
        Selection.Reveal(_inspector);
    }

    private void BuildSubEmitters(InspectorNodeBuilder group, ParticleEmitterDefinition source)
    {
        var choices = new List<SubEmitterChoice>();
        for (int index = 0; index < _particleAsset.Emitters.Count; index++)
        {
            var candidate = _particleAsset.Emitters[index];
            if (candidate != source && candidate.SimulationSpace == ParticleSimulationSpace.World && candidate.SubEmitters.Count == 0)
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
            () => _particleAsset.Emitters.Add(new ParticleEmitterDefinition { Modules = { new RateModule() }, Name = $"Emitter {nextIndex}" }),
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

    /// <summary>Adds a burst to a bursts module; at -1, to a new bursts module of an emitter that has none.</summary>
    internal void AddBurst(int emitterIndex, int moduleIndex)
    {
        if (moduleIndex < 0)
        {
            AddModule(emitterIndex, EmitterModuleType.Bursts);
            moduleIndex = _particleAsset.Emitters[emitterIndex].Modules.FindIndex(static module => module is BurstsModule);
        }

        if (TryGetModule(emitterIndex, moduleIndex, out _, out EmitterModule found) && found is BurstsModule bursts)
        {
            ApplyChange(() => bursts.Bursts.Add(new ParticleBurst()), "Add Burst", refreshInspector: true);
        }
    }

    internal string EditTimelineBurst(int emitterIndex, int moduleIndex, int? burstIndex, float previewTime)
    {
        var emitter = _particleAsset.Emitters[emitterIndex];
        float time = previewTime == emitter.StartDelay + emitter.Duration
            ? emitter.Duration
            : previewTime - emitter.StartDelay;
        if (!float.IsFinite(time) || time < 0f || time > emitter.Duration)
        {
            return "A burst must be inside its emitter cycle, including either edge.";
        }

        if (burstIndex is int index)
        {
            var moved = (BurstsModule)emitter.Modules[moduleIndex];
            ApplyChange(() => moved.Bursts[index].Time = time, "Move Burst", refreshInspector: true);
            return null;
        }

        if (moduleIndex < 0)
        {
            // The module and its burst are one change.
            var added = new BurstsModule();
            added.Bursts.Add(new ParticleBurst { Time = time });
            int count = emitter.Modules.Count;
            ApplyChange(() =>
            {
                moduleIndex = EmitterModuleStackEditing.Add(emitter, added);
                Selection.Insert(EmitterPath(emitterIndex) + "/" + ModuleName, count, moduleIndex);
            }, "Add Burst", refreshInspector: true);
        }
        else
        {
            var target = (BurstsModule)emitter.Modules[moduleIndex];
            ApplyChange(() => target.Bursts.Add(new ParticleBurst { Time = time }), "Add Burst", refreshInspector: true);
        }

        if (moduleIndex >= 0)
        {
            Selection.Select(GetBurstId(emitterIndex, moduleIndex, ((BurstsModule)emitter.Modules[moduleIndex]).Bursts.Count - 1));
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

        if (emitter.Modules.Exists(module => module is BurstsModule bursts && bursts.Bursts.Exists(burst => burst.Time > duration)))
        {
            return "Move or remove the bursts beyond the requested cycle end first.";
        }

        ApplyChange(() => emitter.Duration = duration, "Resize Emitter Cycle", refreshInspector: true);
        return null;
    }

    internal void RemoveBurst(int emitterIndex, int moduleIndex, int burstIndex)
    {
        if (!TryGetModule(emitterIndex, moduleIndex, out _, out EmitterModule module) || module is not BurstsModule bursts
            || burstIndex < 0 || burstIndex >= bursts.Bursts.Count)
        {
            return;
        }

        ApplyChange(() =>
        {
            Selection.Remove($"{ModulePath(emitterIndex, moduleIndex)}/bursts/burst", bursts.Bursts.Count, burstIndex);
            bursts.Bursts.RemoveAt(burstIndex);
        }, "Remove Burst", refreshInspector: true);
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

    // Why the last change was not applied, null when it was.
    private string _lastChangeFailure;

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
            _lastChangeFailure = $"Failed to update {label}: {exception.Message}";
            SetStatus(_lastChangeFailure);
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
            : IsDirty ? "Modified" : string.Empty;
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
        var settings = new ParticleEmitterSettings(emitter);
        // The path of a setting of the first module of a type, which may not be there yet.
        string PathOf<TModule>(string key) where TModule : EmitterModule
            => $"{ModulePath(emitterIndex, emitter.Modules.FindIndex(static module => module is TModule))}/{key}";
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
                return TryApplyFloat(rawValue, 0.0f, value => settings.RateOverTime = value, "Rate", out statusMessage);
            case "simulationspace":
                // The rows shown depend on the space.
                return TryApplyEnum<ParticleSimulationSpace>(rawValue, value => emitter.SimulationSpace = value, "Simulation Space", out statusMessage, refreshInspector: true);
            case "shape":
                return TryApplyEnum<ParticleShapeType>(rawValue, value => settings.EditShape.ShapeType = value, "Shape", out statusMessage);
            case "lifetimemin":
                return TryApplyFloat(rawValue, 0.001f, value => settings.Particle.Lifetime = new FloatRange(value, settings.Particle.Lifetime.Max), "Lifetime Min", out statusMessage);
            case "lifetimemax":
                return TryApplyFloat(rawValue, 0.001f, value => settings.Particle.Lifetime = new FloatRange(settings.Particle.Lifetime.Min, value), "Lifetime Max", out statusMessage);
            case "speedmin":
                return TryApplyFloat(rawValue, 0.0f, value => settings.Particle.Speed = new FloatRange(value, settings.Particle.Speed.Max), "Speed Min", out statusMessage);
            case "speedmax":
                return TryApplyFloat(rawValue, 0.0f, value => settings.Particle.Speed = new FloatRange(settings.Particle.Speed.Min, value), "Speed Max", out statusMessage);
            case "sizeminx":
                return TryApplyFloat(rawValue, 0.0f, value => settings.Particle.Size = new Vector2Range(new Vector2(value, settings.Particle.Size.Min.Y), settings.Particle.Size.Max), "Size Min X", out statusMessage);
            case "sizeminy":
                return TryApplyFloat(rawValue, 0.0f, value => settings.Particle.Size = new Vector2Range(new Vector2(settings.Particle.Size.Min.X, value), settings.Particle.Size.Max), "Size Min Y", out statusMessage);
            case "sizemaxx":
                return TryApplyFloat(rawValue, 0.0f, value => settings.Particle.Size = new Vector2Range(settings.Particle.Size.Min, new Vector2(value, settings.Particle.Size.Max.Y)), "Size Max X", out statusMessage);
            case "sizemaxy":
                return TryApplyFloat(rawValue, 0.0f, value => settings.Particle.Size = new Vector2Range(settings.Particle.Size.Min, new Vector2(settings.Particle.Size.Max.X, value)), "Size Max Y", out statusMessage);
            case "blend":
                return TryApplyEnum<ParticleBlendMode>(rawValue, value => settings.Draw.BlendMode = value, "Blend", out statusMessage);
            case "texture":
                return TryApplyGuid(rawValue, value => settings.Draw.TextureAssetId = value, "Texture", out statusMessage);
            case "flipbookcolumns":
            case "atlascolumns":
                return TryApplyInt(rawValue, 1, value => settings.EditFlipbook.Columns = value, "Flipbook Columns", out statusMessage);
            case "flipbookrows":
            case "atlasrows":
                return TryApplyInt(rawValue, 1, value => settings.EditFlipbook.Rows = value, "Flipbook Rows", out statusMessage);
            case "flipbookframes":
            case "flipbookframecount":
            case "framecount":
                return TryApplyInt(rawValue, 1, value => settings.EditFlipbook.FrameCount = value, "Flipbook Frames", out statusMessage);
            case "randomframe":
            case "randomstartframe":
            case "flipbookrandomstart":
                return TryApplyBoolean(rawValue, value => settings.EditFlipbook.RandomStartFrame = value, "Random Frame", out statusMessage);
            case "flipbookfps":
            case "framespersecond":
                return TryApplyFloat(rawValue, 0.0f, value => settings.EditFlipbook.FramesPerSecond = value, "Flipbook FPS", out statusMessage);
            case "flipbookcurve":
            case "frameoverlifetime":
            case "flipbookcurvepreset":
                return TryApplyFloatCurvePreset(rawValue, PathOf<FlipbookModule>("frame_over_lifetime"), settings.Flipbook.FrameOverLifetime,
                    value => settings.EditFlipbook.FrameOverLifetime = value, "Flipbook Curve", out statusMessage);
            case "color":
            case "startcolor":
                return TryApplyColor(rawValue, value =>
                {
                    _keyEditors.ForgetGradientKeys(PathOf<ParticleModule>("start_color"), settings.Particle.StartColor);
                    settings.Particle.StartColor = ColorGradient.Constant(value);
                }, "Color", out statusMessage);
            case "startgradient":
            case "startcolorgradient":
            case "startcolorpreset":
                if (NormalizePropertyKey(rawValue.Trim()) is "fire" or "smoke" or "magic" or "magicblue")
                {
                    statusMessage = $"Gradient preset '{rawValue}' is transparent at birth and cannot be a start gradient. Use 'colorlifetime' instead.";
                    return false;
                }

                return TryApplyGradientPreset(rawValue, PathOf<ParticleModule>("start_color"), settings.Particle.StartColor,
                    value => settings.Particle.StartColor = value, "Start Gradient", out statusMessage);
            case "sizecurve":
            case "sizeoverlifetime":
            case "sizecurvepreset":
                return TryApplyFloatCurvePreset(rawValue, PathOf<SizeOverLifeModule>("curve"), settings.SizeOverLifetime,
                    value => settings.SizeOverLifetime = value, "Size Curve", out statusMessage);
            case "alphacurve":
            case "alphaoverlifetime":
            case "alphacurvepreset":
                return TryApplyFloatCurvePreset(rawValue, PathOf<AlphaOverLifeModule>("curve"), settings.AlphaOverLifetime,
                    value => settings.AlphaOverLifetime = value, "Alpha Curve", out statusMessage);
            case "velocitycurve":
            case "velocityoverlifetime":
            case "velocitycurvepreset":
                return TryApplyFloatCurvePreset(rawValue, PathOf<SpeedOverLifeModule>("curve"), settings.VelocityOverLifetime,
                    value => settings.VelocityOverLifetime = value, "Velocity Curve", out statusMessage);
            case "colorlifetime":
            case "coloroverlifetime":
            case "colorgradient":
            case "colorgradientpreset":
                return TryApplyGradientPreset(rawValue, PathOf<ColorOverLifeModule>("gradient"), settings.ColorOverLifetime,
                    value => settings.ColorOverLifetime = value, "Color Lifetime", out statusMessage);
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

    private bool TryApplyEnum<TEnum>(string rawValue, Action<TEnum> setter, string label, out string statusMessage, bool refreshInspector = false)
        where TEnum : struct, Enum
    {
        if (!Enum.TryParse(rawValue, ignoreCase: true, out TEnum value))
        {
            statusMessage = $"Unable to parse {label} value '{rawValue}'.";
            return false;
        }

        ApplyChange(() => setter(value), label, refreshInspector);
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
            _keyEditors.ForgetKeys(path + "/key", current?.Keys.Count ?? 0);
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
            _keyEditors.ForgetGradientKeys(path, current);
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