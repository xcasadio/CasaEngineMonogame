using System;
using System.Collections.Generic;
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
    private readonly MGWindow _window;
    private readonly WorldEnvironmentSettings _environmentOverride = PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewClearColor);
    private readonly PreviewWorldDriver _previewWorldDriver;

    private MGElement _playbackToolbar;
    private MGElement _inspectorSection;
    private MGTextBlock _statusText;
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
    private float _simulationSpeed = 1.0f;
    private string _statusMessage = "Open a .particle asset from the Content Browser.";
    private int _lastAliveCount;
    private int _lastDeadCount;
    private int _lastEmittedCount;
    private int _lastKilledCount;
    private int _lastMaxAliveCountReached;
    private bool _lastMaxReached;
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

    /// <summary>The neutral lighting environment of the preview, for a standard viewport that shows the preview world.</summary>
    public WorldEnvironmentSettings EnvironmentOverride => _environmentOverride;

    /// <summary>The Play, Pause, Stop and Restart buttons, for the toolbar above the standard viewport. Built on first call.</summary>
    public MGElement CreatePlaybackToolbar()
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
        _playbackToolbar = toolbar;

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

        _statusText = new MGTextBlock(_window, EscapeMarkup(_statusMessage))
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
            _isLooping = isChecked == true;
            ApplyRuntimeConfiguration(restart: true);
        });
        optionsRow.TryAddChild(_loopCheckBox);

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

    public void LoadAsset(ParticleEffectAsset particleAsset, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(particleAsset);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        _particleAsset = particleAsset;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _isPlaying = true;
        _isLooping = HasLoopingEmitter(particleAsset);
        _simulationSpeed = 1.0f;
        EnsurePreviewSceneCreated();
        ParticlePreviewResources.BeginPreview(_previewWorldDriver.World.Game);
        ResetPreviewTransform();
        ApplyRuntimeConfiguration(restart: true);
        SynchronizeControlsFromState();
        RefreshMetricsText();
    }

    public void RefreshParticleAsset()
    {
        ParticlePreviewResources.BeginPreview(_previewWorldDriver.World?.Game);
        ApplyRuntimeConfiguration(restart: true);
    }

    public void Update(GameTime gameTime)
    {
        if (_previewWorldDriver.World == null || _particleComponent == null)
        {
            return;
        }

        _previewWorldDriver.Tick(gameTime);
        var runtimeInstance = _particleComponent.RuntimeInstance;
        var metrics = runtimeInstance?.Metrics ?? ParticleRuntimeMetrics.Empty;
        _lastAliveCount = metrics.AliveCount;
        _lastDeadCount = metrics.DeadCount;
        _lastEmittedCount = metrics.LastEmittedCount;
        _lastKilledCount = metrics.LastKilledCount;
        _lastMaxAliveCountReached = metrics.MaxAliveCountReached;
        _lastMaxReached = metrics.MaxReached;
        RefreshMetricsText();
    }

    public IReadOnlyList<string> GetAutomationStateSnapshot()
    {
        var result = new List<string>(10)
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
            $"World: {_previewWorldDriver.World?.Name ?? "<none>"}",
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

    private void ApplyRuntimeConfiguration(bool restart)
    {
        if (_particleComponent == null)
        {
            return;
        }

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
            SetStatusMessage("No particle asset loaded.");
            RefreshMetricsText();
            return;
        }

        _particleComponent.SetParticleEffectAsset(_particleAsset);
        if (restart)
        {
            _particleComponent.Restart(clearParticles: true);
            _isPlaying = true;
        }
        else if (_isPlaying)
        {
            _particleComponent.Play();
        }
        else
        {
            _particleComponent.Pause();
        }

        SetStatusMessage($"Preview ready. Emitters: {_particleAsset.Emitters.Count}.");
        UpdatePlaybackButtons();
        RefreshMetricsText();
    }

    private void PlayPreview()
    {
        _isPlaying = true;
        _particleComponent?.Play();
        SetStatusMessage("Preview playing.");
        UpdatePlaybackButtons();
    }

    private void PausePreview()
    {
        _isPlaying = false;
        _particleComponent?.Pause();
        SetStatusMessage("Preview paused.");
        UpdatePlaybackButtons();
    }

    private void StopPreview()
    {
        _isPlaying = false;
        _particleComponent?.Stop(clearParticles: true);
        _lastAliveCount = 0;
        _lastDeadCount = _particleComponent?.RuntimeInstance?.Metrics.DeadCount ?? 0;
        _lastEmittedCount = 0;
        _lastKilledCount = 0;
        _lastMaxAliveCountReached = 0;
        _lastMaxReached = false;
        SetStatusMessage("Preview stopped.");
        UpdatePlaybackButtons();
        RefreshMetricsText();
    }

    private void RestartPreview()
    {
        ParticlePreviewResources.BeginPreview(_previewWorldDriver.World?.Game);
        _isPlaying = true;
        _particleComponent?.Restart(clearParticles: true);
        SetStatusMessage("Preview restarted.");
        UpdatePlaybackButtons();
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
        _shownPlaybackState = playbackState;
        _shownSimulationSpeed = _simulationSpeed;

        string metricsText =
            $"Alive: {_lastAliveCount}  Dead: {_lastDeadCount}  Emit/Kill: {_lastEmittedCount}/{_lastKilledCount}  Max: {_lastMaxAliveCountReached}{(_lastMaxReached ? "!" : string.Empty)}\n" +
            $"State: {DescribePlaybackState()}  Speed: {_simulationSpeed:0.##}x";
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
            _playButton.IsEnabled = hasAsset && !_isPlaying;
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
            _statusText.Text = EscapeMarkup(message);
        }
    }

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