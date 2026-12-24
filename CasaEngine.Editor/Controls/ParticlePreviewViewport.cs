using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.Editor.Styling;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Particles.Runtime;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Helpers;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The preview world of one particle effect, with its playback state and commands. A document that shows the world in the
/// standard viewport (ADR-0307) reads <see cref="GetOrCreatePreviewWorld"/>, <see cref="PreviewEntity"/> and
/// <see cref="EnvironmentOverride"/>, puts <see cref="CreatePlaybackToolbar"/> above the view and
/// <see cref="CreateInspectorSection"/> in the Inspector.
/// </summary>
internal sealed class ParticlePreviewViewport : IDisposable
{
    internal const int Cadence = ParticlePreviewOpening.StepsPerSecond;
    internal const int MaxStepsPerUpdate = 8;
    private readonly MGWindow _window;
    private readonly PreviewWorldDriver _previewWorldDriver;

    private MGElement _playbackToolbar;
    private MGElement _inspectorSection;
    private MGTextBlock _statusText;
    private MGTextBlock _viewportStatusText;
    private MGTextBlock _problemsText;
    private MGTextBlock _metricsText;
    private MGButton _playButton;
    private MGButton _pauseButton;
    private MGButton _stopButton;
    private MGButton _restartButton;
    private MGCheckBox _loopCheckBox;
    private MGSlider _speedSlider;

    private Entity _previewEntity;
    private ParticleSystemComponent _particleComponent;

    private ParticleEffectAsset _particleAsset;
    private string _loadedRelativePath;
    private bool _isPlaying = true;
    private bool _isLooping = true;
    private bool? _loopOverride;
    private int _previewStep = -1;
    private int? _seekTarget;
    private double _stepBudget;
    private float _simulationSpeed = 1.0f;
    private string _statusMessage = "Open a .particle asset from the Content Browser.";
    private int _lastAliveCount;
    private int _lastDeadCount;
    private int _lastEmittedCount;
    private int _lastKilledCount;
    private int _lastMaxAliveCountReached;
    private bool _lastMaxReached;
    private bool _lastTrailCut;
    private bool _shownTrailCut;
    private int _shownAliveCount = int.MinValue;
    private int _shownDeadCount;
    private int _shownEmittedCount;
    private int _shownKilledCount;
    private int _shownMaxAliveCountReached;
    private bool _shownMaxReached;
    private ParticlePlaybackState _shownPlaybackState;
    private float _shownSimulationSpeed;
    private bool _disposed;
    private bool _suspendControlCallbacks;
    private IReadOnlyList<string> _problems = Array.Empty<string>();

    public ParticlePreviewViewport(MGWindow window, HostedEditorGameAdapter editorRuntime)
    {
        _window = window;
        _previewWorldDriver = new PreviewWorldDriver(editorRuntime, new PreviewWorldDriverOptions
        {
            WorldName = "ParticlePreviewWorld",
            UpdateMode = PreviewWorldUpdateMode.Continuous,
        });
    }

    /// <summary>The entity that holds the particle effect, or null before the preview world exists; a standard viewport frames it.</summary>
    public Entity PreviewEntity => _previewEntity;
    internal event Action TransportChanged;
    internal bool CanPlay => !_disposed && _particleAsset?.Emitters.Count > 0 && _problems.Count == 0;
    internal bool IsPlaying => _isPlaying;
    internal bool IsSeeking => _seekTarget.HasValue;
    internal int PreviewStep => _previewStep;
    internal float PreviewSeconds => Math.Max(0, _previewStep) / (float)Cadence;
    internal string TransportText => _seekTarget is int target
        ? $"Seeking: step {Math.Max(0, _previewStep)} / {target} at {Cadence} Hz"
        : string.Create(CultureInfo.InvariantCulture, $"{DescribePlaybackState()} · {PreviewSeconds:0.000} s · {(_previewStep < 0 ? "before step 0" : $"step {_previewStep}")} at {Cadence} Hz");

    /// <summary>The neutral lighting environment of the preview, for a standard viewport that shows the preview world.</summary>
    public WorldEnvironmentSettings EnvironmentOverride => Background.Environment;

    /// <summary>The background the user chose for this preview; the viewport takes <see cref="EnvironmentOverride"/> again when it changes.</summary>
    internal PreviewBackgroundPicker Background { get; } = new();

    /// <summary>The Play, Pause, Stop and Restart buttons, for the toolbar above the standard viewport. Built on first call.</summary>
    public MGElement CreatePlaybackToolbar(Action frameEffect)
    {
        if (_playbackToolbar != null)
        {
            return _playbackToolbar;
        }

        _playButton = CreateButton("Play", PlayPreview);
        _pauseButton = CreateButton("Pause", PausePreview);
        _stopButton = CreateButton("Stop", StopPreview);
        _restartButton = CreateButton("Restart", RestartPreview);

        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            Margin = new Thickness(4, 4, 4, 4),
        };
        toolbar.TryAddChild(_playButton);
        toolbar.TryAddChild(_pauseButton);
        toolbar.TryAddChild(_stopButton);
        toolbar.TryAddChild(_restartButton);
        toolbar.TryAddChild(CreateButton("Frame effect", frameEffect));
        _viewportStatusText = new MGTextBlock(_window, GetPreviewMessage()) { WrapText = true };
        var root = new MGStackPanel(_window, Orientation.Vertical);
        root.TryAddChild(toolbar);
        root.TryAddChild(_viewportStatusText);
        _playbackToolbar = root;

        UpdatePlaybackButtons();
        return _playbackToolbar;
    }

    /// <summary>
    /// The playback details for the Inspector: the preview status, the metrics line, Loop and the simulation speed. Built on
    /// first call.
    /// </summary>
    public MGElement CreateInspectorSection()
    {
        if (_inspectorSection != null)
        {
            return _inspectorSection;
        }

        _metricsText = new MGTextBlock(_window, "Alive: 0  Emitted: 0  Draw Calls: 0")
        {
            Margin = new Thickness(4, 0, 4, 0),
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            FontSize = 10,
            WrapText = true,
            MinLines = 2,
            HasStableTextFootprint = true,
        };

        _statusText = new MGTextBlock(_window, GetPreviewMessage())
        {
            Margin = new Thickness(4, 0, 4, 0),
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            FontSize = 10,
            WrapText = true,
        };

        var optionsRow = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 8,
            Margin = new Thickness(4, 0, 4, 0),
        };
        _loopCheckBox = CreateCheckBox("Loop", _isLooping, isChecked =>
        {
            _loopOverride = _isLooping = isChecked == true;
            ConfigurePlayback();
        });
        optionsRow.TryAddChild(_loopCheckBox);
        optionsRow.TryAddChild(new MGTextBlock(_window, "Background") { VerticalAlignment = VerticalAlignment.Center });
        optionsRow.TryAddChild(Background.CreateComboBox(_window));

        var speedRow = CreateSliderRow("Sim Speed", 0.0f, 3.0f, _simulationSpeed, "F2", out _speedSlider, value =>
        {
            _simulationSpeed = value;
            if (_particleComponent != null)
            {
                _particleComponent.SimulationSpeed = value;
            }

            RefreshMetricsText();
        });

        var section = new MGStackPanel(_window, Orientation.Vertical)
        {
            Spacing = 4,
            Margin = new Thickness(4, 0, 4, 6),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        section.TryAddChild(_metricsText);
        section.TryAddChild(_statusText);
        section.TryAddChild(optionsRow);
        section.TryAddChild(speedRow);
        _inspectorSection = section;

        _shownAliveCount = int.MinValue;
        RefreshMetricsText();
        return _inspectorSection;
    }

    public World GetOrCreatePreviewWorld()
    {
        EnsurePreviewSceneCreated();
        return _previewWorldDriver.World;
    }

    public MGElement CreateProblemsText()
    {
        _problemsText = new MGTextBlock(_window, GetPreviewMessage()) { WrapText = true };
        return _problemsText;
    }

    public BoundingBox GetFocusBounds()
    {
        if (_problems.Count == 0 && _particleComponent?.RuntimeInstance is { Metrics.AliveCount: 0 }
            && _particleComponent.GetBoundingBox() is var emitterBounds && ParticlePreviewOpening.IsUsable(emitterBounds))
        {
            return emitterBounds;
        }

        if (ParticlePreviewOpening.TryGetVisibleBounds(_particleComponent?.RuntimeInstance, out var bounds))
        {
            return bounds;
        }

        return new BoundingBox(new Vector3(-1f), Vector3.One);
    }

    public void LoadAsset(ParticleEffectAsset particleAsset, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(particleAsset);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        _particleAsset = particleAsset;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _isPlaying = false;
        _loopOverride = null;
        _isLooping = HasLoopingEmitter(particleAsset);
        _simulationSpeed = 1.0f;
        EnsurePreviewSceneCreated();
        ParticlePreviewResources.BeginPreview(_previewWorldDriver.World.Game);
        ResetPreviewTransform();
        ConfigurePlayback();
        OpenOnRepresentativeFrame();
        _previewWorldDriver.RefreshNow();
        SynchronizeControlsFromState();
        RefreshMetricsText();
    }

    public void RefreshParticleAsset(ParticleEffectAsset asset)
    {
        int step = _seekTarget ?? _previewStep;
        bool play = _isPlaying;
        _particleAsset = asset;
        _isLooping = _loopOverride ?? HasLoopingEmitter(asset);
        ParticlePreviewResources.BeginPreview(_previewWorldDriver.World?.Game);
        ConfigurePlayback();
        SynchronizeControlsFromState();
        if (CanPlay)
        {
            if (step < 0 && !play)
            {
                StopPreview();
            }
            else if (step >= 0)
            {
                StartSeek(step, resumeAfterSeek: play);
            }
        }
    }

    public void Update(GameTime gameTime)
    {
        if (_previewWorldDriver.World == null || _particleComponent == null)
        {
            return;
        }

        _previewWorldDriver.Tick(gameTime);
        int previousStep = _previewStep;
        if (_seekTarget is int target)
        {
            for (int count = 0; count < MaxStepsPerUpdate && _previewStep < target; count++)
            {
                AdvanceStep();
            }

            if (_previewStep >= target)
            {
                _seekTarget = null;
                if (_isPlaying)
                {
                    SetStatusMessage("Preview playing.");
                    UpdatePlaybackButtons();
                }
                else
                {
                    PausePreview();
                }
            }
        }
        else if (_isPlaying && CanPlay)
        {
            _stepBudget = Math.Min(MaxStepsPerUpdate, _stepBudget + gameTime.ElapsedGameTime.TotalSeconds * Cadence * _simulationSpeed);
            while (_stepBudget >= 1 && HasRemainingSimulation())
            {
                AdvanceStep();
                _stepBudget--;
            }

            if (!HasRemainingSimulation())
            {
                _isPlaying = false;
                SetStatusMessage("Preview finished.");
                UpdatePlaybackButtons();
            }
        }

        UpdateMetrics();
        if (previousStep != _previewStep)
        {
            TransportChanged?.Invoke();
        }
    }

    private bool HasRemainingSimulation() => _previewStep < int.MaxValue
        && _particleComponent.RuntimeInstance is { } runtime
        && (runtime.PlaybackState == ParticlePlaybackState.Playing || runtime.HasContent);

    private void AdvanceStep()
    {
        _particleComponent.StepByOwner(Cadence);
        _previewStep++;
    }

    internal void Seek(float seconds)
    {
        if (CanPlay && float.IsFinite(seconds) && seconds >= 0f)
        {
            int step = (int)Math.Min(int.MaxValue, Math.Round(seconds * (double)Cadence, MidpointRounding.AwayFromZero));
            StartSeek(step, resumeAfterSeek: false);
        }
    }

    private void StartSeek(int step, bool resumeAfterSeek)
    {
        if (_previewStep < 0 || step < _previewStep)
        {
            ResetSimulation();
        }
        ResumeSimulation();
        _seekTarget = step;
        _stepBudget = 0;
        _isPlaying = resumeAfterSeek;
        SetStatusMessage("Seeking particle preview.");
        UpdatePlaybackButtons();
    }

    internal void CancelSeek()
    {
        if (IsSeeking)
        {
            _seekTarget = null;
            PausePreview();
        }
    }

    internal void StepPreview()
    {
        if (!CanPlay || IsSeeking || _previewStep == int.MaxValue)
        {
            return;
        }
        if (_previewStep < 0 && _particleComponent.RuntimeInstance.PlaybackState == ParticlePlaybackState.Stopped)
        {
            ResetSimulation();
        }
        ResumeSimulation();
        AdvanceStep();
        PausePreview();
        UpdateMetrics();
    }

    private void ResumeSimulation()
    {
        if (_previewStep < 0)
        {
            _particleComponent.Play();
            return;
        }
        foreach (var emitter in _particleComponent.RuntimeInstance.Emitters)
        {
            if (emitter.PlaybackState == ParticlePlaybackState.Paused)
            {
                emitter.Play();
            }
        }
    }

    private void UpdateMetrics()
    {
        var runtimeInstance = _particleComponent.RuntimeInstance;
        var metrics = runtimeInstance?.Metrics ?? ParticleRuntimeMetrics.Empty;
        _lastAliveCount = metrics.AliveCount;
        _lastDeadCount = metrics.DeadCount;
        _lastEmittedCount = metrics.LastEmittedCount;
        _lastKilledCount = metrics.LastKilledCount;
        _lastMaxAliveCountReached = metrics.MaxAliveCountReached;
        _lastMaxReached = metrics.MaxReached;
        _lastTrailCut = runtimeInstance != null && Array.Exists(runtimeInstance.Emitters, static emitter => emitter.IsTrailCutByMaxPoints);
        RefreshMetricsText();
    }

    private void OpenOnRepresentativeFrame()
    {
        if (_problems.Count != 0 || _particleComponent.RuntimeInstance is not { } runtime)
        {
            return;
        }

        bool canEmit = _particleAsset.Emitters.Exists(emitter => emitter.Emission.RateOverTime > 0f || emitter.Emission.Bursts.Count > 0);
        int step = 0;
        if (canEmit && ParticlePreviewOpening.TryFindFirstFrame(runtime, _ => AdvanceStep(), out step))
        {
            PausePreview();
            SetStatusMessage($"First visible particles at {PreviewSeconds:0.00} s. Preview paused.");
            UpdateMetrics();
            return;
        }

        _particleComponent.Stop(clearParticles: true);
        _previewStep = -1;
        _isPlaying = false;
        SetStatusMessage(canEmit && step == ParticlePreviewOpening.MaxSteps
            ? "No visible particles within the opening preview. Play to continue from the start."
            : "No visible particles. Showing the emitter or origin.");
        UpdateMetrics();
    }

    public IReadOnlyList<string> GetAutomationStateSnapshot()
    {
        var result = new List<string>(12)
        {
            $"Asset: {_particleAsset?.Name ?? "<none>"}",
            $"Path: {_loadedRelativePath ?? "<none>"}",
            $"Playback: {DescribePlaybackState()}",
            $"Loop: {_isLooping}",
            $"Simulation speed: {_simulationSpeed:0.###}",
            $"Alive particles: {_lastAliveCount}",
            $"Dead particles: {_lastDeadCount}",
            $"Last emitted: {_lastEmittedCount}",
            $"Last killed: {_lastKilledCount}",
            $"Max alive reached: {_lastMaxAliveCountReached}",
            $"Max reached: {_lastMaxReached}",
            $"Trail cut by max points: {_lastTrailCut}",
            $"World: {_previewWorldDriver.World?.Name ?? "<none>"}",
            $"Preview: {_statusMessage}",
        };

        return result;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        _previewWorldDriver.Dispose();

        _previewEntity = null;
        _particleComponent = null;
    }

    private MGButton CreateButton(string label, Action onClick)
    {
        var button = new MGButton(_window, _ => onClick())
        {
            PreferredWidth = 90,
        };
        button.SetContent(new MGTextBlock(_window, label)
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return button;
    }

    private MGCheckBox CreateCheckBox(string label, bool isChecked, Action<bool?> onChanged)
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
            if (_suspendControlCallbacks)
            {
                return;
            }

            onChanged(args.NewValue);
        };
        return checkBox;
    }

    private MGElement CreateSliderRow(
        string label,
        float minimum,
        float maximum,
        float currentValue,
        string valueFormat,
        out MGSlider slider,
        Action<float> onValueChanged)
    {
        var row = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 8,
            Margin = new Thickness(4, 0, 4, 0),
        };

        row.TryAddChild(new MGTextBlock(_window, label)
        {
            PreferredWidth = 92,
            VerticalAlignment = VerticalAlignment.Center,
        });

        slider = new MGSlider(_window, minimum, maximum, currentValue)
        {
            MinWidth = 180,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ShowValueLabel = true,
            ValueLabelFormat = valueFormat,
        };
        slider.ValueChangedNonAlloc += (_, args) =>
        {
            if (_suspendControlCallbacks)
            {
                return;
            }

            onValueChanged(args.NewValue);
        };
        row.TryAddChild(slider);
        return row;
    }

    private void EnsurePreviewSceneCreated()
    {
        if (_previewWorldDriver.World != null)
        {
            return;
        }

        _previewWorldDriver.Rebuild(world =>
        {
            PreviewWorldLightRig.AddDefaultLights(world);

            _previewEntity = new Entity
            {
                Name = "ParticlePreviewEntity",
            };

            _particleComponent = new ParticleSystemComponent
            {
                PlayOnStart = false,
                OwnerDriven = true,
                Looping = _isLooping,
                SimulateInEditor = true,
                SimulationSpeed = _simulationSpeed,
                ColorTint = Color.White,
            };
            _previewEntity.RootComponent = _particleComponent;
            world.AddEntity(_previewEntity);
        });

        ResetPreviewTransform();
    }

    private void ConfigurePlayback()
    {
        if (_particleComponent == null)
        {
            return;
        }

        _seekTarget = null;
        _previewStep = -1;
        _stepBudget = 0;
        _particleComponent.Looping = _isLooping;
        _particleComponent.SimulationSpeed = _simulationSpeed;

        if (_particleAsset == null)
        {
            _particleComponent.Stop(clearParticles: true);
            _lastAliveCount = 0;
            _lastDeadCount = 0;
            _lastEmittedCount = 0;
            _lastKilledCount = 0;
            _lastMaxAliveCountReached = 0;
            _lastMaxReached = false;
            _lastTrailCut = false;
            SetStatusMessage("No particle asset loaded.");
            RefreshMetricsText();
            return;
        }

        _problems = _particleAsset.Emitters.Count == 0
            ? Array.Empty<string>()
            : _particleAsset.Validate();
        if (_problems.Count == 0)
        {
            _problems = ParticlePreviewResources.Check(_particleAsset, _previewWorldDriver.World.Game.AssetContentManager);
        }

        if (_problems.Count != 0)
        {
            _particleComponent.Stop(clearParticles: true);
            _isPlaying = false;
            SetStatusMessage("Particle preview blocked.");
            UpdateMetrics();
            UpdatePlaybackButtons();
            return;
        }

        ResetSimulation();
        _isPlaying = true;
        SetStatusMessage(_particleAsset.Emitters.Count == 0 ? "This effect has no emitters." : "Preview playing.");
        UpdatePlaybackButtons();
        RefreshMetricsText();
    }

    private void ResetSimulation()
    {
        _particleComponent.SetParticleEffectAsset(_particleAsset);
        foreach (var emitter in _particleComponent.RuntimeInstance.Emitters)
        {
            emitter.Looping = _loopOverride ?? emitter.Definition.Looping;
        }
        _particleComponent.Play();
        _previewStep = -1;
    }

    internal void PlayPreview()
    {
        if (!CanPlay || IsSeeking)
        {
            return;
        }

        if (_particleComponent.RuntimeInstance is { PlaybackState: ParticlePlaybackState.Stopped, HasContent: false })
        {
            ResetSimulation();
        }
        _isPlaying = true;
        ResumeSimulation();
        SetStatusMessage("Preview playing.");
        UpdatePlaybackButtons();
    }

    internal void PausePreview()
    {
        _isPlaying = false;
        _seekTarget = null;
        _stepBudget = 0;
        _particleComponent?.Pause();
        SetStatusMessage("Preview paused.");
        UpdatePlaybackButtons();
    }

    private void StopPreview()
    {
        _isPlaying = false;
        _seekTarget = null;
        _previewStep = -1;
        _stepBudget = 0;
        _particleComponent?.Stop(clearParticles: true);
        _lastAliveCount = 0;
        _lastDeadCount = _particleComponent?.RuntimeInstance?.Metrics.DeadCount ?? 0;
        _lastEmittedCount = 0;
        _lastKilledCount = 0;
        _lastMaxAliveCountReached = 0;
        _lastMaxReached = false;
        _lastTrailCut = false;
        SetStatusMessage("Preview stopped.");
        UpdatePlaybackButtons();
        RefreshMetricsText();
    }

    private void RestartPreview()
    {
        ParticlePreviewResources.BeginPreview(_previewWorldDriver.World?.Game);
        ConfigurePlayback();
    }

    private void ResetPreviewTransform()
    {
        if (_particleComponent != null)
        {
            _particleComponent.LocalPosition = Vector3.Zero;
            _particleComponent.LocalOrientation = Quaternion.Identity;
            _particleComponent.LocalScale = Vector3.One;
        }
    }

    /// <summary>
    /// Updates the metrics line. It runs every frame while the effect plays, so the text is rebuilt only when a displayed
    /// value changes.
    /// </summary>
    private void RefreshMetricsText()
    {
        if (_metricsText == null)
        {
            return;
        }

        ParticlePlaybackState playbackState = _particleComponent?.RuntimeInstance?.PlaybackState ?? ParticlePlaybackState.Stopped;
        if (_lastAliveCount == _shownAliveCount
            && _lastDeadCount == _shownDeadCount
            && _lastEmittedCount == _shownEmittedCount
            && _lastKilledCount == _shownKilledCount
            && _lastMaxAliveCountReached == _shownMaxAliveCountReached
            && _lastMaxReached == _shownMaxReached
            && _lastTrailCut == _shownTrailCut
            && playbackState == _shownPlaybackState
            && _simulationSpeed == _shownSimulationSpeed)
        {
            return;
        }

        _shownAliveCount = _lastAliveCount;
        _shownDeadCount = _lastDeadCount;
        _shownEmittedCount = _lastEmittedCount;
        _shownKilledCount = _lastKilledCount;
        _shownMaxAliveCountReached = _lastMaxAliveCountReached;
        _shownMaxReached = _lastMaxReached;
        _shownTrailCut = _lastTrailCut;
        _shownPlaybackState = playbackState;
        _shownSimulationSpeed = _simulationSpeed;

        string metricsText =
            $"Alive: {_lastAliveCount}  Dead: {_lastDeadCount}  Emit/Kill: {_lastEmittedCount}/{_lastKilledCount}  Max: {_lastMaxAliveCountReached}{(_lastMaxReached ? "!" : string.Empty)}\n" +
            $"State: {DescribePlaybackState()}  Speed: {_simulationSpeed:0.##}x{(_lastTrailCut ? "\nTrails are shortened by their Max Points" : string.Empty)}";
        _metricsText.SetText(metricsText, MGTextInvalidationMode.ReflowLocal);
    }

    private void SynchronizeControlsFromState()
    {
        _suspendControlCallbacks = true;
        try
        {
            if (_loopCheckBox != null)
            {
                _loopCheckBox.IsChecked = _isLooping;
            }

            if (_speedSlider != null)
            {
                _speedSlider.Value = _simulationSpeed;
            }
        }
        finally
        {
            _suspendControlCallbacks = false;
        }

        UpdatePlaybackButtons();
    }

    private void UpdatePlaybackButtons()
    {
        bool hasAsset = _particleAsset != null;
        if (_playButton != null)
        {
            _playButton.IsEnabled = CanPlay && !_isPlaying && !IsSeeking;
        }

        if (_pauseButton != null)
        {
            _pauseButton.IsEnabled = hasAsset && _isPlaying;
        }

        if (_stopButton != null)
        {
            _stopButton.IsEnabled = hasAsset;
        }

        if (_restartButton != null)
        {
            _restartButton.IsEnabled = hasAsset;
        }
        TransportChanged?.Invoke();
    }

    private string DescribePlaybackState()
    {
        ParticlePlaybackState playbackState = _particleComponent?.RuntimeInstance?.PlaybackState ?? ParticlePlaybackState.Stopped;
        return playbackState.ToString();
    }

    private void SetStatusMessage(string message)
    {
        _statusMessage = message;
        if (_statusText != null)
        {
            _statusText.Text = GetPreviewMessage();
        }

        if (_viewportStatusText != null)
        {
            _viewportStatusText.Text = GetPreviewMessage();
        }

        if (_problemsText != null)
        {
            _problemsText.Text = GetPreviewMessage();
        }
    }

    private string GetPreviewMessage() => EscapeMarkup(_problems.Count == 0
        ? _statusMessage
        : _statusMessage + "\n" + string.Join("\n", _problems));

    private static bool HasLoopingEmitter(ParticleEffectAsset particleAsset)
    {
        for (int emitterIndex = 0; emitterIndex < particleAsset.Emitters.Count; emitterIndex++)
        {
            if (particleAsset.Emitters[emitterIndex].Looping)
            {
                return true;
            }
        }

        return false;
    }

    private static string EscapeMarkup(string value)
        => value.Replace("[", "\\[").Replace("]", "\\]");
}