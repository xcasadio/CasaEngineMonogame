using CasaEngine.Core.Serialization;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.History;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Runtime;
using CasaEngine.EditorServices;
using CasaEngine.EditorServices.Audio;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Audio.Mixing;
using CasaEngine.Framework.Audio.Streaming;
using CasaEngine.Framework.Configuration;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using Newtonsoft.Json.Linq;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Document for a <c>.sound</c> asset (ADR-0307): the tab shows the drawing of the main audio file and the Play and Stop
/// buttons (<see cref="CreateContent"/>); the parameters are in the editor's Inspector while the tab is the active document
/// (<see cref="CreateInspectorContent"/>): audio file, variation audio files, volume, pitch, volume and pitch variation ranges,
/// voice priority, loop, target bus, streaming, spatial mode, distance model, distances, rolloff and Doppler factor, the count
/// of parameter bindings, with Save and Reload.
/// </summary>
/// <remarks>
/// The preview is routed to the Editor bus, never to the game buses: it must not be silenced by
/// the game mix, and it must survive the end of a play session. It plays with priority 0, so it
/// never steals a voice from the game. Variations and priority only apply to a non-streaming asset.
/// The bus list is the four buses of the engine plus those of the project's <c>.audioMixer</c> asset (plan P57), and the
/// Waveform row draws the main audio file, computed when the asset is loaded and when its file changes (plan P56).
/// </remarks>
public sealed class SoundAssetInspectorPanel : IDisposable
{
    private const string VariationSnapshotKey = "__variation_entries";

    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "sound";

    /// <summary>Editor key of an audio file selector, limited to the formats the engine decodes.</summary>
    internal const string AudioFileEditorKey = "sound-audio-file";

    /// <summary>Editor key of the bus drop-down (<see cref="SoundBusValueEditor"/>).</summary>
    internal const string BusEditorKey = "sound-bus";

    /// <summary>What a new sound holds: the value a row goes back to when it is reset.</summary>
    private static readonly SoundAsset Defaults = new();
    private const float MaxDistanceRange = 100000f;
    private const float MaxRolloffRange = 10f;
    private const float MaxDopplerRange = 10f;

    /// <summary>Tag of the strip that draws the audio file, for finding it in the visual tree.</summary>
    internal const string WaveformEnvelopeTag = "sound-waveform";

    /// <summary>Tag of the line under the drawing (duration, sample rate and channels, or why there is no drawing).</summary>
    internal const string WaveformTextTag = "sound-waveform-text";

    private readonly MGWindow _window;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly Action _onPreviewReplaced;
    private readonly WaveformEnvelopeSource _waveformSource = new();

    private MGElement _root;
    private MGElement _inspectorRoot;
    private string _statusMessage = "Open a .sound asset from the Content Browser.";
    private MGTextBlock _headerText;
    private MGTextBlock _sourceText;
    private MGTextBlock _statusText;
    private MGInspector _inspector;

    private SoundAsset _soundAsset;
    private string _loadedRelativePath;
    private Guid _loadedCatalogId;
    private bool _isDirty;
    private Guid _waveformAudioFileId;
    private readonly DocumentInspectorHistory _history;

    private List<SoundBusChoice> _busChoices = new();
    // The bus editors the inspector created (it keeps them in its pool): RefreshBusChoices lists the buses again in the one bound.
    private readonly List<SoundBusValueEditor> _busEditors = new();

    private AudioWaveformResult _waveformResult;
    private MGTextBlock _waveformText;
    private MGTextBlock _loopStartText;


    public SoundAssetInspectorPanel(MGWindow window)
        : this(window, null)
    {
    }

    internal SoundAssetInspectorPanel(MGWindow window, HostedEditorGameAdapter editorRuntime)
    {
        _window = window;
        _editorRuntime = editorRuntime;
        _onPreviewReplaced = OnPreviewReplaced;
        _history = new DocumentInspectorHistory(EditorHistoryContextKind.Sound, OnDocumentChanged, CaptureSnapshot, RestoreSnapshot);
    }

    public SoundAsset LoadedSoundAsset => _soundAsset;

    public string LoadedRelativePath => _loadedRelativePath;

    public bool IsDirty => _isDirty;

    public event Action<SoundAssetInspectorPanel> DirtyStateChanged;

    /// <summary>
    /// Gives the panel the id of its history context (the id of its tab). From then on every change made from the Inspector
    /// is an entry of the editor history (ADR-0315, D2) and the modified state of the document is the history's, not the panel's
    /// own flag; without it a change only marks the panel modified.
    /// </summary>
    public void SetHistoryContextId(string historyContextId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(historyContextId);
        _history.ContextId = historyContextId;
    }

    /// <summary>True when the document is modified: its history says so, or a change that no history holds marked the panel.</summary>
    public bool IsModified => _isDirty || _history.IsModified;

    public static bool TryLoadAsset(string fullPath, out SoundAsset soundAsset)
    {
        soundAsset = new SoundAsset();

        if (!File.Exists(fullPath)
            || !Path.GetExtension(fullPath).Equals(Constants.FileNameExtensions.Sound, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        try
        {
            var document = JsonHelper.ParseObject(File.ReadAllText(fullPath));
            soundAsset.Load(document);
            soundAsset.FileName = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);

            var assetInfo = AssetCatalog.GetByFileName(soundAsset.FileName)
                            ?? AssetCatalog.GetByFileName(soundAsset.FileName.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (assetInfo != null)
            {
                soundAsset.AssetId = assetInfo.Id;
            }

            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(new Exception($"Cannot load sound asset '{fullPath}'", exception));
            return false;
        }
    }

    /// <summary>
    /// The tab: the Play and Stop buttons and the drawing of the main audio file with the line about it. Built on first call and
    /// returned afterwards; the parameters are in <see cref="CreateInspectorContent"/>.
    /// </summary>
    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            Margin = new Thickness(8, 6, 8, 8),
        };
        toolbar.TryAddChild(CreateButton("Play", PlayPreview));
        toolbar.TryAddChild(CreateButton("Stop", StopPreview));

        var envelope = new AudioEnvelopeControl(_window, _waveformSource)
        {
            ShowLevelMarks = false,
            Tag = WaveformEnvelopeTag,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(8, 0, 8, 2),
        };
        _waveformText = new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(DescribeWaveform(_waveformResult)))
        {
            Margin = new Thickness(8, 0, 8, 8),
            VerticalAlignment = VerticalAlignment.Top,
            Opacity = 0.7f,
            Tag = WaveformTextTag,
        };

        var root = new MGDockPanel(_window);
        root.TryAddChild(toolbar, Dock.Top);
        root.TryAddChild(envelope, Dock.Top);
        root.TryAddChild(_waveformText, Dock.Top);
        _root = root;
        return _root;
    }

    /// <summary>The inspector control of the panel, created by <see cref="CreateInspectorContent"/>. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    /// <summary>
    /// The Inspector content of the tab: the sound name and file, the status line, Save and Reload and, in an
    /// <see cref="MGInspector"/>, the parameters. Shown by the
    /// editor's Inspector while the tab is the active document; built on first call and returned afterwards.
    /// </summary>
    public MGElement CreateInspectorContent()
    {
        if (_inspectorRoot != null)
        {
            return _inspectorRoot;
        }

        _headerText = new MGTextBlock(_window, "[b]Sound Inspector[/b]")
        {
            Margin = new Thickness(8, 6, 8, 4),
            WrapText = true,
        };

        _sourceText = new MGTextBlock(_window, "No sound asset loaded.")
        {
            Margin = new Thickness(8, 0, 8, 4),
            Opacity = 0.8f,
            WrapText = true,
        };

        _statusText = new MGTextBlock(_window, FTTokenizer.EscapeMarkdown(_statusMessage))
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
        toolbar.TryAddChild(CreateButton("Reload", RequestReload));

        // The parameters: one inspector, kept for the panel's lifetime, with its own scrolling and search.
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = CreateEditorRegistry(),
            Margin = new Thickness(6, 0, 6, 6),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);

        var root = new MGDockPanel(_window);
        root.TryAddChild(_headerText, Dock.Top);
        root.TryAddChild(_sourceText, Dock.Top);
        root.TryAddChild(_statusText, Dock.Top);
        root.TryAddChild(toolbar, Dock.Top);
        root.TryAddChild(_inspector, Dock.Top);
        _inspectorRoot = root;

        RefreshInspector();
        return _inspectorRoot;
    }

    public void LoadAsset(SoundAsset soundAsset, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(soundAsset);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        StopPreview();

        // Text typed but not committed yet belongs to the document it was typed for, not to the one being loaded.
        _inspector?.CommitPendingEdit();
        _soundAsset = soundAsset;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _loadedCatalogId = OpenAssetFile.CatalogIdOf(_loadedRelativePath);
        SetDirty(false);
        _history.MarkSaved();
        RecomputeWaveform();
        RefreshInspector();
        // The status speaks of the document shown: what was said before it, the invitation to open one included, no longer holds.
        SetStatus(string.Empty);
    }

    /// <summary>
    /// Lists the buses again from the project's <c>.audioMixer</c> asset as it is on disk (plan P57), for instance after the asset
    /// was saved. The bus of the sound is kept selected and the asset is not touched. Does nothing when no sound is shown.
    /// </summary>
    public void RefreshBusChoices()
    {
        if (_inspector == null || _soundAsset == null)
        {
            return;
        }

        // The tree is kept, so the focus stays where it is (ADR-0318, D6): the bus row lists the buses read again and keeps the
        // selection (the asset is not touched).
        SoundBusChoices.TryLoadProjectMixer(out AudioMixerAsset projectMixer);
        _busChoices = SoundBusChoices.Resolve(projectMixer, _soundAsset.BusName);
        for (var i = 0; i < _busEditors.Count; i++)
        {
            _busEditors[i].ReloadChoices();
        }

        _inspector.RefreshValues();
    }

    /// <summary>Says whether the document has unsaved changes; set by the editor, which also follows its history.</summary>
    internal Func<bool> IsModifiedSource { get; set; }

    /// <summary>Asks before the unsaved changes are dropped, and runs the action when the user accepts.</summary>
    internal Action<Action> AskDiscardChanges { get; set; }

    // The Reload button: unsaved changes are only dropped once the user said so.
    private void RequestReload()
    {
        _inspector?.CommitPendingEdit();
        if (!(IsModifiedSource?.Invoke() ?? IsDirty))
        {
            ReloadFromDisk();
            return;
        }

        AskDiscardChanges?.Invoke(() => ReloadFromDisk());
    }

    public bool ReloadFromDisk()
    {
        if (string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            return false;
        }

        string fullPath = Path.Combine(EngineEnvironment.ProjectPath, _loadedRelativePath);
        if (!TryLoadAsset(fullPath, out var soundAsset))
        {
            SetStatus($"Cannot reload {_loadedRelativePath}");
            return false;
        }

        // The file replaces the document: what the history holds no longer applies to it.
        _history.Clear();
        LoadAsset(soundAsset, fullPath);
        SetStatus($"Reloaded {_loadedRelativePath}");
        return true;
    }

    public bool TrySaveLoadedAsset(out string errorMessage)
    {
        errorMessage = null;

        if (_soundAsset == null || string.IsNullOrWhiteSpace(_loadedRelativePath))
        {
            errorMessage = "No sound asset is loaded.";
            return false;
        }

        if (!OpenAssetFile.TryFollow(_loadedCatalogId, ref _loadedRelativePath, out errorMessage))
        {
            SetStatus(errorMessage);
            return false;
        }

        try
        {
            EditorAssetWriterService.SaveAsset(_loadedRelativePath, _soundAsset, EditorAssetSaveSource.SoundEditorPanel);
            SetDirty(false);
            _history.MarkSaved();
            SetStatus($"Saved {_loadedRelativePath}");
            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            errorMessage = exception.Message;
            SetStatus($"Cannot save {_loadedRelativePath}: {exception.Message}");
            return false;
        }
    }

    /// <summary>
    /// Plays the asset on the Editor bus, so the game mix cannot silence the preview. It replaces the preview of any other tab
    /// (plan D12).
    /// </summary>
    public void PlayPreview()
    {
        EditorAudioPreviewPlayer player = _editorRuntime?.AudioPreview;
        if (player?.AudioService == null || _soundAsset == null)
        {
            SetStatus("No audio service available for the preview.");
            return;
        }

        if (_soundAsset.IsStreaming)
        {
            // The Editor bus is forced here rather than on the asset, which keeps its own bus.
            bool streamStarted = player.PlayStream(this, CreatePreviewCopy(_soundAsset), _onPreviewReplaced);
            SetStatus(streamStarted ? "Previewing (streamed)" : "The stream could not be started.");
            return;
        }

        // Priority 0: the preview neither steals a game voice nor can be stolen by one.
        bool started = player.PlaySound(this, _soundAsset, _onPreviewReplaced);
        SetStatus(started ? "Previewing" : "The sound could not be played.");
    }

    /// <summary>Stops the preview of this tab; one another tab started keeps playing.</summary>
    public void StopPreview()
    {
        _editorRuntime?.AudioPreview.Stop(this);
    }

    private void OnPreviewReplaced()
    {
        SetStatus("Stopped: another preview started.");
    }

    public void Dispose()
    {
        StopPreview();
    }

    internal static SoundAsset CreatePreviewCopy(SoundAsset source)
    {
        return new SoundAsset
        {
            Name = source.Name,
            AudioFileAssetId = source.AudioFileAssetId,
            Volume = source.Volume,
            Pitch = source.Pitch,
            IsLooped = source.IsLooped,
            IsStreaming = source.IsStreaming,
            LoopStartSample = source.LoopStartSample,
            BusName = AudioBusNames.Editor,
        };
    }

    /// <summary>
    /// Applies an already validated change to the loaded sound the way an inspector field does: one entry of the editor history
    /// (nothing when the sound ends up the same), the fields rebuilt (remote control, ADR-0093). Without a history context the
    /// panel is marked dirty instead. False when no sound is loaded.
    /// </summary>
    internal bool ApplyChange(Action<SoundAsset> change, string label = "Sound property")
    {
        ArgumentNullException.ThrowIfNull(change);
        if (_soundAsset == null)
        {
            return false;
        }

        Edit(label, () => change(_soundAsset), rebuildInspector: true);
        return true;
    }

    /// <summary>Appends an empty variation file entry to the asset and rebuilds the inspector.</summary>
    internal void AddVariationFile()
    {
        if (_soundAsset == null)
        {
            return;
        }

        Edit("Add variation file", () => _soundAsset.VariationAudioFileAssetIds.Add(Guid.Empty), rebuildInspector: true);
    }

    /// <summary>Removes the variation file entry at <paramref name="index"/> (ignored when out of range) and rebuilds the inspector.</summary>
    internal void RemoveVariationFile(int index)
    {
        if (_soundAsset == null || index < 0 || index >= _soundAsset.VariationAudioFileAssetIds.Count)
        {
            return;
        }

        Edit("Remove variation file", () => _soundAsset.VariationAudioFileAssetIds.RemoveAt(index), rebuildInspector: true);
    }

    /// <summary>Runs a change of the sound as an entry of the editor history; marks the panel modified when no history holds it.</summary>
    private void Edit(string label, Action change, bool rebuildInspector = false)
    {
        if (_history.Apply(label, change, rebuildInspector) == DocumentChangeOutcome.Untracked)
        {
            SetDirty(true);
        }
    }

    /// <summary>After a change, an undo or a redo: the waveform follows the audio file, the fields follow the asset.</summary>
    private void OnDocumentChanged(bool rebuildInspector)
    {
        if (_soundAsset == null)
        {
            return;
        }

        if (_soundAsset.AudioFileAssetId != _waveformAudioFileId)
        {
            RecomputeWaveform();
        }

        if (rebuildInspector)
        {
            RefreshInspector();
            return;
        }

        RefreshLoopStartText();
    }

    /// <summary>The sound as the file holds it, plus the variation entries that are still empty: the file leaves them out, and
    /// adding or removing one is an edit.</summary>
    private string CaptureSnapshot()
    {
        if (!EditorAssetWriterService.TrySerializeAsset(_soundAsset, out JObject document))
        {
            return string.Empty;
        }

        var variations = new JArray();
        foreach (Guid variation in _soundAsset.VariationAudioFileAssetIds)
        {
            variations.Add(variation.ToString("D"));
        }

        document[VariationSnapshotKey] = variations;
        return document.ToString(Newtonsoft.Json.Formatting.None);
    }

    /// <summary>Replaces the sound by a snapshot of itself, keeping what the file does not hold (its catalog id and file name).</summary>
    private void RestoreSnapshot(string snapshot)
    {
        JObject document = JsonHelper.ParseObject(snapshot);
        JToken variations = document[VariationSnapshotKey];
        document.Remove(VariationSnapshotKey);

        var restored = new SoundAsset();
        restored.Load(document);
        if (variations is JArray array)
        {
            restored.VariationAudioFileAssetIds.Clear();
            foreach (JToken variation in array)
            {
                restored.VariationAudioFileAssetIds.Add(Guid.Parse((string)variation));
            }
        }

        restored.FileName = _soundAsset.FileName;
        restored.AssetId = _soundAsset.AssetId;
        _soundAsset = restored;
    }

    private void SaveLoadedAsset()
    {
        TrySaveLoadedAsset(out _);
    }

    private void RefreshInspector()
    {
        if (_inspector == null)
        {
            return;
        }

        if (_soundAsset == null)
        {
            _headerText.Text = "[b]Sound Inspector[/b]";
            _sourceText.Text = "No sound asset loaded.";
            _inspector.Tree = InspectorTree.Empty;
            return;
        }

        _headerText.Text = EditorMarkup.Bold(_soundAsset.Name);
        _sourceText.Text = FTTokenizer.EscapeMarkdown(_loadedRelativePath ?? string.Empty);

        // The list of buses is read again each time the tree is built (plan P57).
        SoundBusChoices.TryLoadProjectMixer(out AudioMixerAsset projectMixer);
        _busChoices = SoundBusChoices.Resolve(projectMixer, _soundAsset.BusName);

        var builder = new InspectorBuilder();
        BuildAudioCategory(builder);
        BuildMixCategory(builder);
        BuildPlaybackCategory(builder);
        BuildSpatialCategory(builder);

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    /// <summary>The audio file and the variation files: one group each, with Remove in the group of a variation and Add under the list.</summary>
    private void BuildAudioCategory(InspectorBuilder builder)
    {
        var audio = builder.Category("audio", "Audio");
        audio.Group("file", "Audio file").Property(
            "asset",
            CreateProperty("Audio file", () => _soundAsset.AudioFileAssetId, value => _soundAsset.AudioFileAssetId = value, Guid.Empty)
                .WithEditorKey(AudioFileEditorKey),
            "File");

        var variations = audio.Group("variations", "Variations");
        for (var index = 0; index < _soundAsset.VariationAudioFileAssetIds.Count; index++)
        {
            int entry = index;
            var variation = variations.Group($"variation{entry}", $"Variation {entry + 1}");
            variation.Property(
                "file",
                new InspectorProperty<Guid>(
                        () => entry < _soundAsset.VariationAudioFileAssetIds.Count ? _soundAsset.VariationAudioFileAssetIds[entry] : Guid.Empty,
                        value => TryEdit($"Variation {entry + 1}", () =>
                        {
                            if (entry < _soundAsset.VariationAudioFileAssetIds.Count)
                            {
                                _soundAsset.VariationAudioFileAssetIds[entry] = value;
                            }
                        }))
                    .WithEditorKey(AudioFileEditorKey)
                    .WithDefaultValue(Guid.Empty),
                "File");
            variation.CustomRow("remove", CreateButton("Remove", () => RemoveVariationFile(entry)), spansRow: true);
        }

        variations.CustomRow("add", CreateButton("Add variation file", AddVariationFile, preferredWidth: null), spansRow: true);
    }

    private void BuildMixCategory(InspectorBuilder builder)
    {
        var mix = builder.Category("mix", "Mix");
        mix.Property(
            "volume",
            CreateNumber("Volume", () => _soundAsset.Volume, value => _soundAsset.Volume = value, AudioVoiceParameters.MinVolume, AudioVoiceParameters.MaxVolume, 0.05f, Defaults.Volume, round: false),
            "Volume");
        mix.Property(
            "pitch",
            CreateNumber("Pitch", () => _soundAsset.Pitch, value => _soundAsset.Pitch = value, AudioVoiceParameters.MinPitch, AudioVoiceParameters.MaxPitch, 0.05f, Defaults.Pitch, round: false),
            "Pitch");

        var volumeVariation = mix.Group("volumevariation", "Volume variation");
        volumeVariation.Property(
            "min",
            CreateNumber("Volume variation Min", () => _soundAsset.VariationVolumeMin, value => _soundAsset.VariationVolumeMin = value, AudioVoiceParameters.MinVolume, AudioVoiceParameters.MaxVolume, 0.05f, Defaults.VariationVolumeMin),
            "Min");
        volumeVariation.Property(
            "max",
            CreateNumber("Volume variation Max", () => _soundAsset.VariationVolumeMax, value => _soundAsset.VariationVolumeMax = value, AudioVoiceParameters.MinVolume, AudioVoiceParameters.MaxVolume, 0.05f, Defaults.VariationVolumeMax),
            "Max");

        var pitchVariation = mix.Group("pitchvariation", "Pitch variation");
        pitchVariation.Property(
            "min",
            CreateNumber("Pitch variation Min", () => _soundAsset.VariationPitchMin, value => _soundAsset.VariationPitchMin = value, AudioVoiceParameters.MinPitch, AudioVoiceParameters.MaxPitch, 0.05f, Defaults.VariationPitchMin),
            "Min");
        pitchVariation.Property(
            "max",
            CreateNumber("Pitch variation Max", () => _soundAsset.VariationPitchMax, value => _soundAsset.VariationPitchMax = value, AudioVoiceParameters.MinPitch, AudioVoiceParameters.MaxPitch, 0.05f, Defaults.VariationPitchMax),
            "Max");

        mix.Property(
            "priority",
            CreateProperty("Priority", () => _soundAsset.Priority, value => _soundAsset.Priority = value, Defaults.Priority)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0d, Maximum = SoundAsset.MaxPriority, Step = 1d }),
            "Priority");
        mix.CustomRow("priorityhelp", CreateHelpText("Priority 0 = none: never stolen, never steals."));
        mix.Property(
            "exclusiongroup",
            CreateProperty("Exclusion group", () => _soundAsset.ExclusionGroup ?? string.Empty, value => _soundAsset.ExclusionGroup = value, Defaults.ExclusionGroup ?? string.Empty),
            "Exclusion group");
        mix.Property(
            "exclusionfade",
            CreateNumber("Exclusion fade", () => _soundAsset.ExclusionFadeSeconds, value => _soundAsset.ExclusionFadeSeconds = value, 0f, SoundAsset.MaxExclusionFadeSeconds, 0.01f, Defaults.ExclusionFadeSeconds),
            "Exclusion fade");
        mix.CustomRow("exclusionhelp", CreateHelpText("A sound stops the voices of its group when it starts. Empty = no group."));
        mix.CustomRow("streaminghelp", CreateHelpText("Variations, priority and exclusion group are ignored for a streaming asset."));
    }

    private void BuildPlaybackCategory(InspectorBuilder builder)
    {
        var playback = builder.Category("playback", "Playback");
        playback.Property(
            "looped",
            CreateProperty("Looped", () => _soundAsset.IsLooped, value => _soundAsset.IsLooped = value, Defaults.IsLooped),
            "Looped");
        playback.Property(
            "loopstart",
            CreateProperty("Loop start", () => _soundAsset.LoopStartSample, value => _soundAsset.LoopStartSample = value, Defaults.LoopStartSample)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0d })
                .WithIsEnabled(() => _soundAsset.IsLooped),
            "Loop start",
            "The sample of the file a looped sound goes back to. What comes before it plays once.");
        _loopStartText = CreateHelpText(DescribeLoopStart(_soundAsset, _waveformResult?.Waveform));
        playback.CustomRow("loopstarthelp", _loopStartText);
        playback.Property(
            "streaming",
            CreateProperty("Streaming", () => _soundAsset.IsStreaming, value => _soundAsset.IsStreaming = value, Defaults.IsStreaming),
            "Streaming",
            "Decoded on the fly, for music.");
        playback.Property(
            "bus",
            new InspectorProperty<SoundBusChoice>(
                    () => FindBusChoice(_soundAsset.BusName),
                    ChooseBus)
                .WithEditorKey(BusEditorKey)
                .WithDefaultValue(new SoundBusChoice(Defaults.BusName, false)),
            "Bus");
    }

    private void BuildSpatialCategory(InspectorBuilder builder)
    {
        var spatial = builder.Category("spatial", "Spatial");
        spatial.Property(
            "mode",
            CreateProperty("Spatial", () => _soundAsset.SpatialMode, value => _soundAsset.SpatialMode = value, Defaults.SpatialMode),
            "Spatial");
        spatial.Property(
            "distancemodel",
            CreateProperty("Distance model", () => _soundAsset.DistanceModel, value => _soundAsset.DistanceModel = value, Defaults.DistanceModel),
            "Distance model");
        spatial.Property(
            "referencedistance",
            CreateNumber("Reference distance", () => _soundAsset.ReferenceDistance, value => _soundAsset.ReferenceDistance = value, 0f, MaxDistanceRange, 1f, Defaults.ReferenceDistance),
            "Reference distance");
        spatial.Property(
            "nolimit",
            // No limit is float.MaxValue, the default of a sound (ADR-0318, D6). Unchecking it gives the number its own maximum,
            // the value the row showed while there was no limit.
            new InspectorProperty<bool>(
                    () => _soundAsset.MaxDistance == float.MaxValue,
                    value => TryEdit("Max distance", () => _soundAsset.MaxDistance = value ? float.MaxValue : MaxDistanceRange))
                .WithDefaultValue(Defaults.MaxDistance == float.MaxValue),
            "No limit");
        spatial.Property(
            "maxdistance",
            // The number is edited only with a limit; it has no reset: the default, no limit, is the check box above.
            new InspectorProperty<float>(
                    () => MathF.Min(_soundAsset.MaxDistance, MaxDistanceRange),
                    value => TryEdit("Max distance", () => _soundAsset.MaxDistance = MathF.Round(value, 2)))
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0d, Maximum = MaxDistanceRange, Step = 1d })
                .WithIsEnabled(() => _soundAsset.MaxDistance != float.MaxValue),
            "Max distance");

        spatial.Property(
            "rolloff",
            CreateNumber("Rolloff", () => _soundAsset.RolloffFactor, value => _soundAsset.RolloffFactor = value, 0f, MaxRolloffRange, 0.1f, Defaults.RolloffFactor),
            "Rolloff");
        spatial.Property(
            "doppler",
            CreateNumber("Doppler factor", () => _soundAsset.DopplerFactor, value => _soundAsset.DopplerFactor = value, 0f, MaxDopplerRange, 0.1f, Defaults.DopplerFactor),
            "Doppler factor");
        spatial.CustomRow("spatialhelp", CreateHelpText("Spatial settings apply when the sound is played at a position. Doppler 0 = off."));
        spatial.CustomRow("bindingshelp", CreateHelpText($"Parameter bindings: {_soundAsset.ParameterBindings.Count} (edit the .sound file)"));
    }

    /// <summary>A property written as one entry of the editor history, labelled <paramref name="label"/>. The default value is the one a new sound has.</summary>
    private InspectorProperty<T> CreateProperty<T>(string label, Func<T> read, Action<T> write, T defaultValue)
    {
        return new InspectorProperty<T>(read, value => TryEdit(label, () => write(value)))
            .WithDefaultValue(defaultValue);
    }

    /// <summary>A numeric property with its range and step. The float editor drifts (0.35 becomes 0.35000002), so a value is rounded to
    /// two decimals before it is written, unless <paramref name="round"/> is false.</summary>
    private InspectorProperty<float> CreateNumber(string label, Func<float> read, Action<float> write, float minimum, float maximum, float step, float defaultValue, bool round = true)
    {
        return CreateProperty(label, read, round ? value => write(MathF.Round(value, 2)) : write, defaultValue)
            .WithMetadata(new InspectorPropertyMetadata { Minimum = minimum, Maximum = maximum, Step = step });
    }

    private bool TryEdit(string label, Action change)
    {
        Edit(label, change);
        return true;
    }

    /// <summary>The entry that stands for <paramref name="busName"/>, compared ignoring case like the mixer does, or null.</summary>
    private SoundBusChoice FindBusChoice(string busName)
    {
        for (var i = 0; i < _busChoices.Count; i++)
        {
            if (_busChoices[i].Name.Equals(busName, StringComparison.OrdinalIgnoreCase))
            {
                return _busChoices[i];
            }
        }

        return null;
    }

    /// <summary>
    /// The user picked an entry. A real bus is written to the asset. The unknown entry is not a bus a sound can be given: the asset is
    /// left as it is and the row shows the bus the asset really has again.
    /// </summary>
    private bool ChooseBus(SoundBusChoice choice)
    {
        if (choice == null || choice.IsUnknown)
        {
            return false;
        }

        Edit("Bus", () => _soundAsset.BusName = choice.Name);
        return true;
    }

    private InspectorEditorRegistry CreateEditorRegistry()
    {
        InspectorEditorRegistry registry = EditorInspectorOptions.CreateEditorRegistry();
        registry.Register<Guid>(AudioFileEditorKey, CreateAudioFileEditor);
        registry.Register<SoundBusChoice>(BusEditorKey, window =>
        {
            var editor = new SoundBusValueEditor(window, () => _busChoices);
            _busEditors.Add(editor);
            return editor;
        });
        return registry;
    }

    /// <summary>The selector of an audio file, limited to the formats the engine can decode.</summary>
    private static IInspectorValueEditor CreateAudioFileEditor(MGWindow window)
    {
        var editor = new EditorAssetValueEditor(window);
        editor.Selector.Filter = static assetInfo => assetInfo.FileName.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
            || assetInfo.FileName.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase);
        return editor;
    }

    /// <summary>
    /// Decodes the main audio file once to draw it (plan P56), when the asset is loaded and when the file selector changes. The
    /// variation files are not drawn, and <c>is_streaming</c> makes no difference. Updates the Waveform row when there is one.
    /// </summary>
    private void RecomputeWaveform()
    {
        _waveformResult = _soundAsset == null
            ? null
            : AudioWaveformBuilder.BuildFromAsset(_soundAsset.AudioFileAssetId, AudioWaveformBuilder.DefaultColumnCount);

        _waveformAudioFileId = _soundAsset?.AudioFileAssetId ?? Guid.Empty;
        _waveformSource.Waveform = _waveformResult?.Waveform;
        if (_waveformText != null)
        {
            _waveformText.Text = FTTokenizer.EscapeMarkdown(DescribeWaveform(_waveformResult));
        }
    }

    private void RefreshLoopStartText()
    {
        if (_loopStartText != null)
        {
            _loopStartText.Text = DescribeLoopStart(_soundAsset, _waveformResult?.Waveform);
        }
    }

    /// <summary>The line under the loop start (ADR-0419): when the loop starts in the main file, or that it starts past its end.</summary>
    internal static string DescribeLoopStart(SoundAsset sound, AudioWaveform waveform)
    {
        if (!sound.IsLooped)
        {
            return "Used by a looped sound only.";
        }

        if (sound.LoopStartSample == 0)
        {
            return "The whole file loops.";
        }

        if (waveform == null)
        {
            return "The file plays once, then loops from this sample.";
        }

        double seconds = sound.LoopStartSample / (double)waveform.SampleRate;
        return seconds < waveform.Duration.TotalSeconds
            ? string.Create(CultureInfo.InvariantCulture, $"The file plays once, then loops from {seconds:0.000} s.")
            : string.Create(CultureInfo.InvariantCulture, $"{seconds:0.000} s is past the end of the file: the whole file loops.");
    }

    /// <summary>The line under a drawing: duration, rate and channels, or why there is no drawing.</summary>
    internal static string DescribeWaveform(AudioWaveformResult result)
    {
        if (result == null)
        {
            return string.Empty;
        }

        AudioWaveform waveform = result.Waveform;
        if (waveform == null)
        {
            return result.Reason;
        }

        // Whole hundredths of a second first, so that 59.999 s reads 1:00.00 and not 0:60.00.
        long hundredths = (long)Math.Round(waveform.Duration.TotalSeconds * 100.0);
        string duration = hundredths < 6000
            ? string.Create(CultureInfo.InvariantCulture, $"{hundredths / 100.0:0.00} s")
            : string.Create(CultureInfo.InvariantCulture, $"{hundredths / 6000}:{hundredths % 6000 / 100.0:00.00}");
        string channels = waveform.ChannelCount == 1 ? "mono" : "stereo";
        return string.Create(CultureInfo.InvariantCulture, $"{duration}, {waveform.SampleRate} Hz, {channels}");
    }

    private MGTextBlock CreateHelpText(string text)
    {
        return new MGTextBlock(_window, text)
        {
            Opacity = 0.7f,
            WrapText = true,
        };
    }

    private MGButton CreateButton(string label, Action onClick, int? preferredWidth = 84)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = preferredWidth,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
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

    private void SetStatus(string status)
    {
        _statusMessage = status ?? string.Empty;
        if (_statusText != null)
        {
            _statusText.Text = FTTokenizer.EscapeMarkdown(status);
        }
    }
}
