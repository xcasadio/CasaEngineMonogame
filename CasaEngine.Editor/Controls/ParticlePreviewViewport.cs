using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CasaEngine.Editor.Controls.Timeline.Playback;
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
using MGUI.Core.UI.Text;
using MGUI.Shared.Helpers;
using MGUI.Shared.Input.Mouse;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The preview world of one particle effect, with its playback state and commands. A document that shows the world in the
/// standard viewport (ADR-0307) reads <see cref="GetOrCreatePreviewWorld"/>, <see cref="PreviewEntity"/> and
/// <see cref="EnvironmentOverride"/>, puts <see cref="CreateViewportToolbar"/> above the view and
/// <see cref="CreateInspectorSection"/> in the Inspector. Playback is driven from the bar of the particle timeline (ADR-0550).
/// </summary>
internal sealed class ParticlePreviewViewport : ITimelineTransport, IDisposable
{
    internal const int Cadence = ParticlePreviewOpening.StepsPerSecond;
    internal const int MaxStepsPerUpdate = 8;
    private readonly MGWindow _window;
    private readonly PreviewWorldDriver _previewWorldDriver;

    private MGElement _viewportToolbar;
    private MGElement _inspectorSection;
    private MGTextBlock _viewportStatusText;
    private MGTextBlock _problemsText;
    private MGTextBlock _metricsText;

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
    private bool _disposed;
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

    public string UnavailableReason => _particleAsset == null ? "No document is open."
        : _particleAsset.Emitters.Count == 0 ? "This particle effect has no emitters to play."
        : CanPlay ? null : "The preview is blocked: see the problems of the effect.";

    public TimelineTransportStatus Status => IsSeeking ? TimelineTransportStatus.Seeking
        : _isPlaying ? TimelineTransportStatus.Playing : TimelineTransportStatus.Paused;

    public double TimeSeconds => Math.Max(0, _previewStep) / (double)Cadence;

    /// <summary>A looping preview has no end; otherwise the end of the last emission cycle, as the timeline draws it.</summary>
    public double? DurationSeconds
    {
        get
        {
            if (_isLooping || _particleAsset == null)
            {
                return null;
            }

            float end = 0f;
            for (int index = 0; index < _particleAsset.Emitters.Count; index++)
            {
                var emitter = _particleAsset.Emitters[index];
                float emitterEnd = emitter.StartDelay + emitter.Duration;
                if (float.IsFinite(emitterEnd) && emitter.StartDelay >= 0f && emitter.Duration > 0f)
                {
                    end = Math.Max(end, emitterEnd);
                }
            }

            return end;
        }
    }

    public double FrameSeconds => 1.0 / Cadence;

    /// <summary>The particles outlive the emission: play goes on from the tail, and starts again only once nothing is left.</summary>
    public bool IsAtEnd => DurationSeconds is { } duration && duration > 0 && TimeSeconds >= duration - (FrameSeconds / 2)
        && !HasRemainingSimulation();

    public float SeekProgress => _seekTarget is int target and > 0 ? Math.Clamp(Math.Max(0, _previewStep) / (float)target, 0f, 1f) : 1f;

    public bool Loop => _isLooping;

    public float Speed => _simulationSpeed;

    /// <summary>The neutral lighting environment of the preview, for a standard viewport that shows the preview world.</summary>
    public WorldEnvironmentSettings EnvironmentOverride => Background.Environment;

    /// <summary>The background the user chose for this preview; the viewport takes <see cref="EnvironmentOverride"/> again when it changes.</summary>
    internal PreviewBackgroundPicker Background { get; } = new();

    /// <summary>Frame effect and the preview message, for the toolbar above the standard viewport. Built on first call.</summary>
    public MGElement CreateViewportToolbar(Action frameEffect)
    {
        if (_viewportToolbar != null)
        {
            return _viewportToolbar;
        }

        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            Margin = new Thickness(4, 4, 4, 4),
        };
        toolbar.TryAddChild(CreateButton("Frame effect", frameEffect));
        _viewportStatusText = new MGTextBlock(_window, GetPreviewMessage()) { WrapText = true };
        var root = new MGStackPanel(_window, Orientation.Vertical);
        root.TryAddChild(toolbar);
        root.TryAddChild(_viewportStatusText);
        _viewportToolbar = root;
        return _viewportToolbar;
    }

    /// <summary>
    /// The playback details for the Inspector: the metrics line and the background. Built on first call.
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

        var optionsRow = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 8,
            Margin = new Thickness(4, 0, 4, 0),
        };
        optionsRow.TryAddChild(new MGTextBlock(_window, "Background") { VerticalAlignment = VerticalAlignment.Center });
        optionsRow.TryAddChild(Background.CreateComboBox(_window));

        var section = new MGStackPanel(_window, Orientation.Vertical)
        {
            Spacing = 4,
            Margin = new Thickness(4, 0, 4, 6),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        section.TryAddChild(_metricsText);
        section.TryAddChild(optionsRow);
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
        _problemsText = new MGTextBlock(_window, GetProblemsMessage()) { WrapText = true };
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
        NotifyTransportChanged();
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
        NotifyTransportChanged();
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
                    SetStatusMessage(string.Empty);
                    NotifyTransportChanged();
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
                NotifyTransportChanged();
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

    public void TogglePlayPause()
    {
        if (IsSeeking)
        {
            CancelSeek();
        }
        else if (_isPlaying)
        {
            PausePreview();
        }
        else
        {
            PlayPreview();
        }
    }

    /// <summary>Shows step 0, at once, so that Play can follow.</summary>
    public void GoToStart()
    {
        if (!CanPlay)
        {
            return;
        }

        _seekTarget = null;
        ResetSimulation();
        ResumeSimulation();
        AdvanceStep();
        PausePreview();
        UpdateMetrics();
    }

    public void SeekTo(double seconds)
    {
        if (DurationSeconds is { } duration)
        {
            seconds = Math.Min(seconds, duration);
        }

        if (seconds <= 0d)
        {
            GoToStart();
        }
        else
        {
            Seek((float)seconds);
        }
    }

    /// <summary>One image is one simulation step; going back replays the effect up to the previous step.</summary>
    public void StepFrame(int direction)
    {
        if (direction > 0)
        {
            CancelSeek();
            StepPreview();
            return;
        }

        int step = (_seekTarget ?? _previewStep) - 1;
        if (step <= 0)
        {
            GoToStart();
        }
        else if (CanPlay)
        {
            StartSeek(step, resumeAfterSeek: false);
        }
    }

    public void SetLoop(bool loop)
    {
        _loopOverride = loop;
        if (_particleAsset != null)
        {
            RefreshParticleAsset(_particleAsset);
        }
        else
        {
            _isLooping = loop;
        }
    }

    public void SetSpeed(float speed)
    {
        if (speed > 0f && float.IsFinite(speed))
        {
            _simulationSpeed = speed;
            RefreshMetricsText();
            NotifyTransportChanged();
        }
    }

    private void NotifyTransportChanged() => TransportChanged?.Invoke();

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
        SetStatusMessage(string.Empty);
        NotifyTransportChanged();
    }

    public void CancelSeek()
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

        bool canEmit = _particleAsset.Emitters.Exists(emitter => emitter.FindModule<RateModule>() is { Rate: > 0f } || emitter.FindModule<BurstsModule>() is { Bursts.Count: > 0 });
        int step = 0;
        if (canEmit && ParticlePreviewOpening.TryFindFirstFrame(runtime, _ => AdvanceStep(), out step))
        {
            PausePreview();
            SetStatusMessage(string.Create(CultureInfo.InvariantCulture, $"First visible particles at {PreviewSeconds:0.00} s."));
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
        => EditorPanelControls.CreateTextButton(_window, label, onClick, 90);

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
                SimulateInEditor = true,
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
        _particleComponent.LoopingOverride = _loopOverride;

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
            SetStatusMessage("Particle preview blocked: see Problems.");
            UpdateMetrics();
            NotifyTransportChanged();
            return;
        }

        ResetSimulation();
        _isPlaying = true;
        SetStatusMessage(_particleAsset.Emitters.Count == 0 ? "This effect has no emitters." : string.Empty);
        NotifyTransportChanged();
        RefreshMetricsText();
    }

    private void ResetSimulation()
    {
        _particleComponent.SetParticleEffectAsset(_particleAsset);
        ApplyParameterValues();
        _particleComponent.Play();
        _previewStep = -1;
    }

    private IReadOnlyDictionary<string, ParticleParameterValue> _parameterValues;

    /// <summary>
    /// The values the preview plays the parameters of the effect with, in place of their defaults (ADR-0657): a state of the view.
    /// The particles already born keep what they were born with.
    /// </summary>
    internal void SetParameterValues(IReadOnlyDictionary<string, ParticleParameterValue> values)
    {
        _parameterValues = values;
        ApplyParameterValues();
    }

    private void ApplyParameterValues()
    {
        if (_particleComponent == null || _particleAsset == null || _parameterValues == null)
        {
            return;
        }

        foreach (ParticleParameter parameter in _particleAsset.Parameters)
        {
            if (!_parameterValues.TryGetValue(parameter.Name, out ParticleParameterValue value) || value.Type != parameter.Type)
            {
                _particleComponent.ResetParameter(parameter.Name);
                continue;
            }

            switch (parameter.Type)
            {
                case ParticleParameterType.Number:
                    _particleComponent.SetParameter(parameter.Name, value.Number);
                    break;
                case ParticleParameterType.Vector:
                    _particleComponent.SetParameter(parameter.Name, value.Vector);
                    break;
                default:
                    _particleComponent.SetParameter(parameter.Name, value.Color);
                    break;
            }
        }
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
        SetStatusMessage(string.Empty);
        NotifyTransportChanged();
    }

    internal void PausePreview()
    {
        _isPlaying = false;
        _seekTarget = null;
        _stepBudget = 0;
        _particleComponent?.Pause();
        SetStatusMessage(string.Empty);
        NotifyTransportChanged();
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
        SetStatusMessage(string.Empty);
        NotifyTransportChanged();
        RefreshMetricsText();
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

        if (_lastAliveCount == _shownAliveCount
            && _lastDeadCount == _shownDeadCount
            && _lastEmittedCount == _shownEmittedCount
            && _lastKilledCount == _shownKilledCount
            && _lastMaxAliveCountReached == _shownMaxAliveCountReached
            && _lastMaxReached == _shownMaxReached
            && _lastTrailCut == _shownTrailCut)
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

        string metricsText =
            $"Alive: {_lastAliveCount}  Dead: {_lastDeadCount}  Emit/Kill: {_lastEmittedCount}/{_lastKilledCount}  Max: {_lastMaxAliveCountReached}{(_lastMaxReached ? "!" : string.Empty)}{(_lastTrailCut ? "\nTrails are shortened by their Max Points" : string.Empty)}";
        _metricsText.SetText(metricsText, MGTextInvalidationMode.ReflowLocal);
    }

    private string DescribePlaybackState()
    {
        ParticlePlaybackState playbackState = _particleComponent?.RuntimeInstance?.PlaybackState ?? ParticlePlaybackState.Stopped;
        return playbackState.ToString();
    }

    private void SetStatusMessage(string message)
    {
        _statusMessage = message;
        if (_viewportStatusText != null)
        {
            _viewportStatusText.Text = GetPreviewMessage();
        }

        if (_problemsText != null)
        {
            _problemsText.Text = GetProblemsMessage();
        }
    }

    // The state of the preview is said above the view; the problems are listed once, in the Problems category.
    private string GetPreviewMessage() => FTTokenizer.EscapeMarkdown(_statusMessage);

    private string GetProblemsMessage() => _problems.Count == 0
        ? "No problems."
        : FTTokenizer.EscapeMarkdown(string.Join("\n", _problems));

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
}