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
    private const float MaxDistanceRange = 100000f;
    private const float MaxRolloffRange = 10f;
    private const float MaxDopplerRange = 10f;

    /// <summary>Tag of the strip that draws the audio file, for finding it in the visual tree.</summary>
    internal const string WaveformEnvelopeTag = "sound-waveform";

    /// <summary>Tag of the line under the drawing (duration, sample rate and channels, or why there is no drawing).</summary>
    internal const string WaveformTextTag = "sound-waveform-text";

    /// <summary>The colour of the entry of a bus that neither the engine nor the project mixer asset has.</summary>
    private static readonly Microsoft.Xna.Framework.Color UnknownBusColor = Microsoft.Xna.Framework.Color.Orange;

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
    private MGStackPanel _fieldStack;

    private SoundAsset _soundAsset;
    private string _loadedRelativePath;
    private bool _isDirty;
    private bool _suppressControlCallbacks;
    private string _rowLabel = string.Empty;
    private Guid _waveformAudioFileId;
    private readonly DocumentInspectorHistory _history;

    private MGComboBox<SoundBusChoice> _busCombo;
    private List<SoundBusChoice> _busChoices = new();

    private AudioWaveformResult _waveformResult;
    private MGTextBlock _waveformText;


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
    /// is an entry of the editor history (ADR-0314, D2) and the modified state of the document is the history's, not the panel's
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
            var document = JObject.Parse(File.ReadAllText(fullPath));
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
        _waveformText = new MGTextBlock(_window, DescribeWaveform(_waveformResult))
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

    /// <summary>
    /// The Inspector content of the tab: the sound name and file, the status line, Save and Reload and the parameters. Shown by the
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

        _statusText = new MGTextBlock(_window, _statusMessage)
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
        toolbar.TryAddChild(CreateButton("Reload", () => ReloadFromDisk()));

        _fieldStack = new MGStackPanel(_window, Orientation.Vertical)
        {
            Spacing = 6,
            Margin = new Thickness(8, 0, 8, 8),
        };

        var scrollViewer = new MGScrollViewer(_window, ScrollBarVisibility.Auto, ScrollBarVisibility.Auto);
        scrollViewer.SetContent(_fieldStack);

        var root = new MGDockPanel(_window);
        root.TryAddChild(_headerText, Dock.Top);
        root.TryAddChild(_sourceText, Dock.Top);
        root.TryAddChild(_statusText, Dock.Top);
        root.TryAddChild(toolbar, Dock.Top);
        root.TryAddChild(scrollViewer, Dock.Top);
        _inspectorRoot = root;

        RefreshInspector();
        return _inspectorRoot;
    }

    public void LoadAsset(SoundAsset soundAsset, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(soundAsset);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        StopPreview();

        _soundAsset = soundAsset;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        SetDirty(false);
        _history.MarkSaved();
        RecomputeWaveform();
        RefreshInspector();
    }

    /// <summary>
    /// Lists the buses again from the project's <c>.audioMixer</c> asset as it is on disk (plan P57), for instance after the asset
    /// was saved. The bus of the sound is kept selected and the asset is not touched. Does nothing when no sound is shown.
    /// </summary>
    public void RefreshBusChoices()
    {
        if (_busCombo == null || _soundAsset == null)
        {
            return;
        }

        bool wasSuppressed = _suppressControlCallbacks;
        _suppressControlCallbacks = true;
        try
        {
            SoundBusChoices.TryLoadProjectMixer(out AudioMixerAsset projectMixer);
            ApplyBusChoices(projectMixer);
        }
        finally
        {
            _suppressControlCallbacks = wasSuppressed;
        }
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
        }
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
        JObject document = JObject.Parse(snapshot);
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
        if (_fieldStack == null)
        {
            return;
        }

        _fieldStack.TryRemoveAll();
        _busCombo = null;

        if (_soundAsset == null)
        {
            _headerText.Text = "[b]Sound Inspector[/b]";
            _sourceText.Text = "No sound asset loaded.";
            return;
        }

        _headerText.Text = $"[b]{_soundAsset.Name}[/b]";
        _sourceText.Text = _loadedRelativePath ?? string.Empty;

        _suppressControlCallbacks = true;

        _fieldStack.TryAddChild(CreateAudioFileRow());
        for (var i = 0; i < _soundAsset.VariationAudioFileAssetIds.Count; i++)
        {
            _fieldStack.TryAddChild(CreateVariationFileRow(i));
        }

        _fieldStack.TryAddChild(CreateAddVariationFileRow());
        _fieldStack.TryAddChild(CreateVolumeRow());
        _fieldStack.TryAddChild(CreatePitchRow());
        _fieldStack.TryAddChild(CreateVolumeVariationRow());
        _fieldStack.TryAddChild(CreatePitchVariationRow());
        _fieldStack.TryAddChild(CreatePriorityRow());
        _fieldStack.TryAddChild(CreateHelpText("Priority 0 = none: never stolen, never steals."));
        _fieldStack.TryAddChild(CreateExclusionGroupRow());
        _fieldStack.TryAddChild(CreateNumericRow("Exclusion fade", SoundAsset.MaxExclusionFadeSeconds, 0.01f, _soundAsset.ExclusionFadeSeconds, value => _soundAsset.ExclusionFadeSeconds = MathF.Round(value, 2)));
        _fieldStack.TryAddChild(CreateHelpText("A sound stops the voices of its group when it starts. Empty = no group."));
        _fieldStack.TryAddChild(CreateHelpText("Variations, priority and exclusion group are ignored for a streaming asset."));
        _fieldStack.TryAddChild(CreateCheckBoxRow("Looped", _soundAsset.IsLooped, value =>
            Edit("Looped", () => _soundAsset.IsLooped = value)));
        _fieldStack.TryAddChild(CreateCheckBoxRow(
            "Streaming (decoded on the fly, for music)",
            _soundAsset.IsStreaming,
            value => Edit("Streaming", () => _soundAsset.IsStreaming = value)));
        _fieldStack.TryAddChild(CreateBusRow());
        _fieldStack.TryAddChild(CreateEnumRow(
            "Spatial", _soundAsset.SpatialMode, value => _soundAsset.SpatialMode = value));
        _fieldStack.TryAddChild(CreateEnumRow(
            "Distance model", _soundAsset.DistanceModel, value => _soundAsset.DistanceModel = value));
        _fieldStack.TryAddChild(CreateNumericRow(
            "Reference distance", MaxDistanceRange, 1f, _soundAsset.ReferenceDistance,
            value => _soundAsset.ReferenceDistance = MathF.Round(value, 2)));
        _fieldStack.TryAddChild(CreateNumericRow(
            "Max distance", MaxDistanceRange, 1f, _soundAsset.MaxDistance,
            value => _soundAsset.MaxDistance = MathF.Round(value, 2)));
        if (_soundAsset.MaxDistance == float.MaxValue)
        {
            // The field shows its own maximum: the asset keeps float.MaxValue until the user edits the field.
            _fieldStack.TryAddChild(CreateHelpText("Max distance: no limit."));
        }

        _fieldStack.TryAddChild(CreateNumericRow(
            "Rolloff", MaxRolloffRange, 0.1f, _soundAsset.RolloffFactor,
            value => _soundAsset.RolloffFactor = MathF.Round(value, 2)));
        _fieldStack.TryAddChild(CreateNumericRow(
            "Doppler factor", MaxDopplerRange, 0.1f, _soundAsset.DopplerFactor,
            value => _soundAsset.DopplerFactor = MathF.Round(value, 2)));
        _fieldStack.TryAddChild(CreateHelpText("Spatial settings apply when the sound is played at a position. Doppler 0 = off."));
        _fieldStack.TryAddChild(CreateHelpText(
            $"Parameter bindings: {_soundAsset.ParameterBindings.Count} (edit the .sound file)"));

        _suppressControlCallbacks = false;
    }

    private MGElement CreateAudioFileRow()
    {
        var row = CreateRow("Audio file");
        row.TryAddChild(CreateAudioFileSelector(
            _soundAsset.AudioFileAssetId,
            assetId => _soundAsset.AudioFileAssetId = assetId));
        return row;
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
            _waveformText.Text = DescribeWaveform(_waveformResult);
        }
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

    private MGElement CreateVariationFileRow(int index)
    {
        var row = CreateRow($"Variation {index + 1}");
        row.TryAddChild(CreateAudioFileSelector(
            _soundAsset.VariationAudioFileAssetIds[index],
            assetId =>
            {
                if (index < _soundAsset.VariationAudioFileAssetIds.Count)
                {
                    _soundAsset.VariationAudioFileAssetIds[index] = assetId;
                }
            }));
        row.TryAddChild(CreateButton("Remove", () => RemoveVariationFile(index)));
        return row;
    }

    private MGElement CreateAddVariationFileRow()
    {
        var row = CreateRow("Variations");
        row.TryAddChild(CreateButton("Add variation file", AddVariationFile, preferredWidth: null));
        return row;
    }

    /// <summary>
    /// Selector of an audio file, limited to the formats the engine can decode. <paramref name="onChanged"/> writes
    /// the asset, then the asset is marked dirty, unless the inspector is being rebuilt.
    /// </summary>
    private AssetSelector CreateAudioFileSelector(Guid assetId, Action<Guid> onChanged)
    {
        string editLabel = _rowLabel;
        var selector = new AssetSelector(_window)
        {
            AssetId = assetId,
            // Only the formats the engine can actually decode.
            Filter = assetInfo => assetInfo.FileName.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)
                || assetInfo.FileName.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase),
        };
        selector.AssetChanged += (_, selectedAssetId) =>
        {
            if (_suppressControlCallbacks)
            {
                return;
            }

            Edit(editLabel, () => onChanged(selectedAssetId));
        };

        return selector;
    }

    private MGElement CreateVolumeRow()
    {
        var row = CreateRow("Volume");
        var field = new NumericField(_window, string.Empty, AudioVoiceParameters.MinVolume, AudioVoiceParameters.MaxVolume, 0.05f)
        {
            Value = _soundAsset.Volume,
        };
        field.ValueChanged += (_, value) =>
        {
            if (_suppressControlCallbacks)
            {
                return;
            }

            Edit("Volume", () => _soundAsset.Volume = value);
        };

        row.TryAddChild(field);
        return row;
    }

    private MGElement CreatePitchRow()
    {
        var row = CreateRow("Pitch");
        var field = new NumericField(_window, string.Empty, AudioVoiceParameters.MinPitch, AudioVoiceParameters.MaxPitch, 0.05f)
        {
            Value = _soundAsset.Pitch,
        };
        field.ValueChanged += (_, value) =>
        {
            if (_suppressControlCallbacks)
            {
                return;
            }

            Edit("Pitch", () => _soundAsset.Pitch = value);
        };

        row.TryAddChild(field);
        return row;
    }

    private MGElement CreateVolumeVariationRow()
    {
        var row = CreateRow("Volume variation");
        row.TryAddChild(CreateNumericField(
            "Min",
            AudioVoiceParameters.MinVolume,
            AudioVoiceParameters.MaxVolume,
            0.05f,
            _soundAsset.VariationVolumeMin,
            value => _soundAsset.VariationVolumeMin = MathF.Round(value, 2)));
        row.TryAddChild(CreateNumericField(
            "Max",
            AudioVoiceParameters.MinVolume,
            AudioVoiceParameters.MaxVolume,
            0.05f,
            _soundAsset.VariationVolumeMax,
            value => _soundAsset.VariationVolumeMax = MathF.Round(value, 2)));
        return row;
    }

    private MGElement CreatePitchVariationRow()
    {
        var row = CreateRow("Pitch variation");
        row.TryAddChild(CreateNumericField(
            "Min",
            AudioVoiceParameters.MinPitch,
            AudioVoiceParameters.MaxPitch,
            0.05f,
            _soundAsset.VariationPitchMin,
            value => _soundAsset.VariationPitchMin = MathF.Round(value, 2)));
        row.TryAddChild(CreateNumericField(
            "Max",
            AudioVoiceParameters.MinPitch,
            AudioVoiceParameters.MaxPitch,
            0.05f,
            _soundAsset.VariationPitchMax,
            value => _soundAsset.VariationPitchMax = MathF.Round(value, 2)));
        return row;
    }

    private MGElement CreatePriorityRow()
    {
        var row = CreateRow("Priority");
        row.TryAddChild(CreateNumericField(
            string.Empty,
            0f,
            SoundAsset.MaxPriority,
            1f,
            _soundAsset.Priority,
            value => _soundAsset.Priority = (int)MathF.Round(value)));
        return row;
    }

    private MGElement CreateExclusionGroupRow()
    {
        var row = CreateRow("Exclusion group");
        // No limit: the box refuses a longer text without a word, and would show a group as empty.
        var textBox = new MGTextBox(_window, CharacterLimit: null)
        {
            HasStableTextFootprint = true,
            AcceptsReturn = false,
            AcceptsTab = false,
            MinWidth = 140,
        };
        textBox.TextChanged += (_, args) =>
        {
            if (_suppressControlCallbacks)
            {
                return;
            }

            Edit("Exclusion group", () => _soundAsset.ExclusionGroup = args.NewValue);
        };
        textBox.SetText(_soundAsset.ExclusionGroup);
        row.TryAddChild(textBox);
        return row;
    }

    /// <summary>
    /// Numeric field writing the asset through <paramref name="applyValue"/>, then marking it dirty, unless the
    /// inspector is being rebuilt. The float field drifts (0.35 becomes 0.35000002): callers round what they write.
    /// </summary>
    private NumericField CreateNumericField(string label, float min, float max, float step, float value, Action<float> applyValue)
    {
        string editLabel = string.IsNullOrEmpty(label) ? _rowLabel : $"{_rowLabel} {label}";
        var field = new NumericField(_window, label, min, max, step)
        {
            Value = value,
        };
        field.ValueChanged += (_, newValue) =>
        {
            if (_suppressControlCallbacks)
            {
                return;
            }

            Edit(editLabel, () => applyValue(newValue));
        };

        return field;
    }

    private MGElement CreateBusRow()
    {
        var row = CreateRow("Bus");

        var combo = new MGComboBox<SoundBusChoice>(_window)
        {
            MinWidth = 140,
        };
        combo.DropdownItemTemplate = choice =>
        {
            var button = combo.CreateDefaultDropdownButton();
            if (choice.IsUnknown)
            {
                button.SetContent(DescribeBusChoice(choice), UnknownBusColor);
            }
            else
            {
                button.SetContent(choice.Name);
            }

            return button;
        };
        combo.SelectedItemTemplate = choice => new MGTextBlock(
            _window,
            DescribeBusChoice(choice),
            choice.IsUnknown ? UnknownBusColor : null)
        {
            Padding = new Thickness(4, 1, 4, 1),
            VerticalAlignment = VerticalAlignment.Center,
        };

        _busCombo = combo;
        SoundBusChoices.TryLoadProjectMixer(out AudioMixerAsset projectMixer);
        ApplyBusChoices(projectMixer);

        combo.SelectedItemChanged += (_, args) =>
        {
            if (_suppressControlCallbacks || args.NewValue == null)
            {
                return;
            }

            ChooseBus(args.NewValue);
        };

        row.TryAddChild(combo);
        return row;
    }

    private static string DescribeBusChoice(SoundBusChoice choice)
    {
        return choice.IsUnknown ? $"{choice.Name} (unknown bus)" : choice.Name;
    }

    /// <summary>
    /// Lists the buses (plan P57) for the bus the sound has now and selects that one. The caller suppresses the control callbacks:
    /// nothing is written to the asset.
    /// </summary>
    private void ApplyBusChoices(AudioMixerAsset projectMixer)
    {
        if (_busCombo.IsDropdownOpen)
        {
            // The entries are about to be replaced under the open list.
            _busCombo.IsDropdownOpen = false;
        }

        _busChoices = SoundBusChoices.Resolve(projectMixer, _soundAsset.BusName);
        _busCombo.SetItemsSource(_busChoices);
        _busCombo.SelectedItem = FindBusChoice(_soundAsset.BusName);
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
    /// left as it is and the list shows the bus the asset really has again.
    /// </summary>
    private void ChooseBus(SoundBusChoice choice)
    {
        if (choice.IsUnknown)
        {
            _suppressControlCallbacks = true;
            _busCombo.SelectedItem = FindBusChoice(_soundAsset.BusName);
            _suppressControlCallbacks = false;
            return;
        }

        Edit("Bus", () => _soundAsset.BusName = choice.Name);
    }

    private MGElement CreateNumericRow(string label, float max, float step, float value, Action<float> applyValue)
    {
        var row = CreateRow(label);
        row.TryAddChild(CreateNumericField(string.Empty, 0f, max, step, value, applyValue));
        return row;
    }

    private MGElement CreateEnumRow<T>(string label, T value, Action<T> applyValue) where T : struct, Enum
    {
        var row = CreateRow(label);
        string editLabel = label;

        var combo = new MGComboBox<T>(_window)
        {
            MinWidth = 140,
        };
        combo.DropdownItemTemplate = item =>
        {
            var button = combo.CreateDefaultDropdownButton();
            button.SetContent(item.ToString());
            return button;
        };
        combo.SelectedItemTemplate = item => new MGTextBlock(_window, item.ToString())
        {
            Padding = new Thickness(4, 1, 4, 1),
            VerticalAlignment = VerticalAlignment.Center,
        };
        combo.SetItemsSource(Enum.GetValues<T>());
        combo.SelectedItem = value;
        combo.SelectedItemChanged += (_, args) =>
        {
            if (_suppressControlCallbacks)
            {
                return;
            }

            Edit(editLabel, () => applyValue(args.NewValue));
        };

        row.TryAddChild(combo);
        return row;
    }

    private MGStackPanel CreateRow(string label)
    {
        _rowLabel = label;
        var row = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 6 };
        row.TryAddChild(new MGTextBlock(_window, label)
        {
            PreferredWidth = 110,
            VerticalAlignment = VerticalAlignment.Center,
        });

        return row;
    }

    private MGTextBlock CreateHelpText(string text)
    {
        return new MGTextBlock(_window, text)
        {
            Opacity = 0.7f,
            WrapText = true,
        };
    }

    private MGElement CreateCheckBoxRow(string label, bool isChecked, Action<bool> onChanged)
    {
        var checkBox = new MGCheckBox(_window)
        {
            IsChecked = isChecked,
        };
        checkBox.SetContent(new MGTextBlock(_window, label)
        {
            VerticalAlignment = VerticalAlignment.Center,
        });
        checkBox.OnCheckStateChanged += (_, args) =>
        {
            if (_suppressControlCallbacks)
            {
                return;
            }

            onChanged(args.NewValue ?? false);
        };

        return checkBox;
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
            _statusText.Text = status;
        }
    }
}
