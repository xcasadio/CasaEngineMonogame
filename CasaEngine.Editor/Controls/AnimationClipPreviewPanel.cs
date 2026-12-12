using System;
using System.IO;

using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.Editor.Styling;
using CasaEngine.Framework.Animations;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Brushes.BorderBrushes;
using MGUI.Core.UI.Brushes.FillBrushes;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Helpers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// Document for a <c>.skeletonAnim</c> asset: the animated character in the standard viewport (ADR-0300), on the preview world
/// this panel builds, with the Play, Pause, Mode and Reset commands in a toolbar above the view. The source, status, metrics
/// and playback options are in the Inspector (<see cref="CreateInspectorContent"/>) while the tab is the active document.
/// </summary>
internal sealed class AnimationClipPreviewPanel : IDisposable
{
    private enum PreviewMode
    {
        Clip,
        Blend,
    }

    private readonly MGWindow _window;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly IWindowInputSource _windowInputSource;
    private readonly WorldEnvironmentSettings _environmentOverride = PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewClearColor);
    private readonly PreviewWorldDriver _previewWorldDriver;

    private MGElement _documentRoot;
    private MGElement _inspectorRoot;
    private WorldViewportPanel _viewportPanel;
    private MGTextBlock _titleText;
    private MGTextBlock _sourceText;
    private MGTextBlock _statusText;
    private MGTextBlock _metricsText;
    private MGButton _playPauseButton;
    private MGButton _modeButton;
    private MGCheckBox _loopCheckBox;
    private MGCheckBox _rootMotionApplyCheckBox;
    private MGSlider _speedSlider;
    private MGSlider _blendWeightSlider;

    private Entity _previewEntity;
    private SkinnedMeshComponent _skinnedMeshComponent;

    private AnimationClipAsset _animationClipAsset;
    private string _loadedRelativePath;
    private AssetInfo _resolvedPreviewMeshAssetInfo;
    private AnimationClip _selectedClip;
    private AnimationClip _blendReferenceClip;
    private AssetHandle<AnimationClip> _selectedClipHandle;
    private AssetHandle<AnimationClip> _blendReferenceClipHandle;
    private AssetHandle<SkinnedMesh> _previewSkinnedMeshHandle;
    private AnimationClipNode _selectedClipNode;
    private AnimationClipNode _blendReferenceClipNode;
    private LinearBlendAnimationNode _linearBlendNode;
    private IAnimationGraphNode _playingGraphRoot;
    private PreviewMode _previewMode;
    private bool _isPlaying = true;
    private bool _isLooping = true;
    private bool _applyRootMotion;
    private float _playbackSpeed = 1f;
    private float _blendWeight = 0.5f;
    private float _lastRootMotionMagnitude;
    private string _lastEventName = string.Empty;
    private int _shownDurationCentiseconds = int.MinValue;
    private int _shownTimeCentiseconds;
    private int _shownRootMotionThousandths;
    private string _shownEventName;
    private string _statusMessage = "Open a .skeletonAnim asset from the Content Browser.";
    private bool _disposed;
    private bool _suspendControlCallbacks;

    /// <param name="windowInputSource">The window input of the editor, needed by the standard viewport; null shows no viewport.</param>
    public AnimationClipPreviewPanel(MGWindow window, GraphicsDevice graphicsDevice, HostedEditorGameAdapter editorRuntime, IWindowInputSource windowInputSource = null)
    {
        _window = window;
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _windowInputSource = windowInputSource;
        _previewWorldDriver = new PreviewWorldDriver(editorRuntime, new PreviewWorldDriverOptions
        {
            WorldName = "AnimationClipPreviewWorld",
            UpdateMode = PreviewWorldUpdateMode.Continuous,
        });
    }

    public string LoadedRelativePath => _loadedRelativePath;

    public AnimationClipAsset LoadedAnimationClipAsset => _animationClipAsset;

    /// <summary>
    /// Builds the content of the tab on first call; returns the same element afterwards: the playback toolbar above the
    /// standard viewport.
    /// </summary>
    public MGElement CreateContent()
    {
        if (_documentRoot != null)
        {
            return _documentRoot;
        }

        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 4,
            Margin = new Thickness(4, 4, 4, 4),
        };
        _playPauseButton = CreateButton("Pause", TogglePlayback);
        _modeButton = CreateButton("Mode: Clip", TogglePreviewMode);
        var resetButton = CreateButton("Reset", ResetPreviewPose);
        toolbar.TryAddChild(_playPauseButton);
        toolbar.TryAddChild(_modeButton);
        toolbar.TryAddChild(resetButton);

        var root = new MGDockPanel(_window);
        root.TryAddChild(toolbar, Dock.Top);

        if (_windowInputSource != null && _graphicsDevice != null && _editorRuntime != null)
        {
            EnsurePreviewSceneCreated();

            // ADR-0300: the preview world of the clip is shown in the standard viewport, which frames the character when it opens.
            // A click selects the character, so F frames it again as in the entity document; it cannot be moved.
            _viewportPanel = new WorldViewportPanel(_window, _graphicsDevice, _editorRuntime, _windowInputSource)
            {
                EnablePreviewSelection = true,
                EnablePreviewGizmo = false,
                FocusBoundsOverride = TryGetCharacterFocusBounds,
            };
            root.TryAddChild(_viewportPanel.CreateContent(), Dock.Top);
            _viewportPanel.SetWorldOverride(_previewWorldDriver.World);
            _viewportPanel.SetEnvironmentOverride(_environmentOverride);
            FrameCharacter();
        }
        else
        {
            SetStatusMessage("The 3D preview needs the editor window input, which is not available.");
        }

        _documentRoot = root;
        UpdateModeButton();
        UpdatePlayPauseButton();
        return _documentRoot;
    }

    /// <summary>
    /// The Inspector content of the tab: title, source, status, the metrics of the playback and its options (loop, root
    /// motion, speed, blend weight). Shown by the editor's Inspector while the tab is the active document; built on first call.
    /// </summary>
    public MGElement CreateInspectorContent()
    {
        if (_inspectorRoot != null)
        {
            return _inspectorRoot;
        }

        _titleText = new MGTextBlock(_window, "[b]Animation Clip Preview[/b]")
        {
            Margin = new Thickness(4, 4, 4, 0),
            Opacity = EditorThemePalette.PrimaryHeaderOpacity,
            WrapText = true,
        };

        _sourceText = new MGTextBlock(_window, "No animation clip loaded.")
        {
            Margin = new Thickness(4, 0, 4, 0),
            Opacity = EditorThemePalette.SecondaryHeadingOpacity,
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
            ApplyPreviewPlaybackConfiguration(resetTime: false);
        });
        _rootMotionApplyCheckBox = CreateCheckBox("Apply Root Motion", _applyRootMotion, isChecked =>
        {
            _applyRootMotion = isChecked == true;
            ApplyPreviewPlaybackConfiguration(resetTime: true);
            ResetPreviewTransform();
        });
        optionsRow.TryAddChild(_loopCheckBox);
        optionsRow.TryAddChild(_rootMotionApplyCheckBox);

        var speedRow = CreateSliderRow(
            "Speed",
            0.1f,
            2.5f,
            _playbackSpeed,
            "F2",
            out _speedSlider,
            value =>
            {
                _playbackSpeed = value;
                ApplyPreviewPlaybackConfiguration(resetTime: false);
            });

        var blendRow = CreateSliderRow(
            "Blend Weight",
            0f,
            1f,
            _blendWeight,
            "F2",
            out _blendWeightSlider,
            value =>
            {
                _blendWeight = value;
                if (_linearBlendNode != null)
                {
                    _linearBlendNode.Weight = value;
                }
            });

        _statusText = new MGTextBlock(_window, EscapeMarkup(_statusMessage))
        {
            Margin = new Thickness(4, 0, 4, 0),
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            FontSize = 10,
            WrapText = true,
        };

        _metricsText = new MGTextBlock(_window, "Duration: --")
        {
            Margin = new Thickness(4, 0, 4, 0),
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            FontSize = 10,
            WrapText = true,
            MinLines = 1,
            HasStableTextFootprint = true,
        };

        var content = new MGStackPanel(_window, Orientation.Vertical)
        {
            Spacing = 4,
            Margin = new Thickness(4, 0, 4, 6),
        };
        content.TryAddChild(_titleText);
        content.TryAddChild(_sourceText);
        content.TryAddChild(optionsRow);
        content.TryAddChild(speedRow);
        content.TryAddChild(blendRow);
        content.TryAddChild(_statusText);
        content.TryAddChild(_metricsText);

        var scrollViewer = new MGScrollViewer(_window, ScrollBarVisibility.Auto, ScrollBarVisibility.Auto);
        scrollViewer.SetContent(content);

        var root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        root.TryAddChild(scrollViewer, Dock.Top);
        _inspectorRoot = root;

        RefreshHeaderText();
        UpdateBlendControlsEnabledState();
        _shownDurationCentiseconds = int.MinValue;
        RefreshMetricsText();
        return _inspectorRoot;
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

    private void FrameCharacter()
    {
        if (_viewportPanel == null)
        {
            return;
        }

        // The first refresh materialises the entity and poses its skeleton, which gives the bounds to frame.
        _previewWorldDriver.RefreshNow();
        if (TryGetSkeletonBounds(out BoundingBox skeletonBounds))
        {
            _viewportPanel.FocusBounds(skeletonBounds);
        }
        else
        {
            _viewportPanel.FocusEntity(_previewEntity);
        }
    }

    private bool TryGetCharacterFocusBounds(Entity entity, out BoundingBox bounds)
    {
        if (!ReferenceEquals(entity, _previewEntity))
        {
            bounds = default;
            return false;
        }

        return TryGetSkeletonBounds(out bounds);
    }

    /// <summary>
    /// The bounds of the posed joints in the world, widened by a margin for the skin around them. The bounds of the component
    /// come from the unskinned vertices and ignore the scale a skeleton can carry (an armature in centimetres), so they can be
    /// far larger than the character; the joints are where the skin is drawn.
    /// </summary>
    private bool TryGetSkeletonBounds(out BoundingBox bounds)
    {
        bounds = default;
        SkeletonPoseModel pose = _skinnedMeshComponent?.CurrentModelPose;
        if (pose == null || pose.Count == 0)
        {
            return false;
        }

        Matrix world = _skinnedMeshComponent.WorldMatrixWithScale;
        Vector3 min = new(float.MaxValue);
        Vector3 max = new(float.MinValue);
        for (int jointIndex = 0; jointIndex < pose.Count; jointIndex++)
        {
            Vector3 position = Vector3.Transform(pose.GetTransform(jointIndex).Translation, world);
            min = Vector3.Min(min, position);
            max = Vector3.Max(max, position);
        }

        Vector3 extent = max - min;
        float margin = MathF.Max(MathF.Max(extent.X, extent.Y), extent.Z) * 0.15f;
        if (margin <= 0f)
        {
            margin = 0.5f;
        }

        bounds = new BoundingBox(min - new Vector3(margin), max + new Vector3(margin));
        return true;
    }

    public void LoadAsset(AnimationClipAsset animationClipAsset, string fullPath)
    {
        ArgumentNullException.ThrowIfNull(animationClipAsset);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullPath);

        _animationClipAsset = animationClipAsset;
        _loadedRelativePath = Path.GetRelativePath(EngineEnvironment.ProjectPath, fullPath);
        _resolvedPreviewMeshAssetInfo = null;
        ReleaseClipHandles();
        _selectedClipNode = null;
        _blendReferenceClipNode = null;
        _linearBlendNode = null;
        _playingGraphRoot = null;
        _previewMode = PreviewMode.Clip;
        _isPlaying = true;
        _isLooping = true;
        _applyRootMotion = false;
        _playbackSpeed = 1f;
        _blendWeight = 0.5f;
        _lastRootMotionMagnitude = 0f;
        _lastEventName = string.Empty;

        EnsurePreviewSceneCreated();
        ClearPreviewMesh();

        try
        {
            Guid clipAssetId = animationClipAsset.AssetId != Guid.Empty ? animationClipAsset.AssetId : animationClipAsset.Id;
            _selectedClipHandle = _editorRuntime.AssetContentManager.Acquire<AnimationClip>(clipAssetId);
            _selectedClip = _selectedClipHandle.Asset;
            _resolvedPreviewMeshAssetInfo = ResolvePreviewMeshAsset(animationClipAsset);
            if (_resolvedPreviewMeshAssetInfo == null)
            {
                SetStatusMessage("No compatible skinned mesh asset was found for this clip skeleton.");
            }
            else
            {
                LoadCompatibleSkinnedMesh(_resolvedPreviewMeshAssetInfo);
                _blendReferenceClip = ResolveBlendReferenceClip(clipAssetId);
                SetStatusMessage(_blendReferenceClip != null
                    ? $"Preview mesh: {_resolvedPreviewMeshAssetInfo.Name}. Blend partner: {_blendReferenceClip.Name}."
                    : $"Preview mesh: {_resolvedPreviewMeshAssetInfo.Name}. No secondary clip available for blend preview.");
            }
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            ReleaseClipHandles();
            SetStatusMessage($"Preview load failed: {exception.Message}");
        }

        ApplyPreviewPlaybackConfiguration(resetTime: true);
        ResetPreviewTransform();
        RefreshHeaderText();
        SynchronizeControlsFromState();
        RefreshMetricsText();
        FrameCharacter();
    }

    public void Update(GameTime gameTime)
    {
        if (_previewWorldDriver.World == null || _skinnedMeshComponent == null)
        {
            return;
        }

        _previewWorldDriver.Tick(gameTime);

        var rootMotionDelta = _skinnedMeshComponent.ConsumeRootMotionDelta();
        _lastRootMotionMagnitude = rootMotionDelta.Translation.Length();
        if (_applyRootMotion)
        {
            _skinnedMeshComponent.LocalPosition += rootMotionDelta.Translation * _skinnedMeshComponent.LocalScale;
            _skinnedMeshComponent.LocalOrientation = Quaternion.Normalize(_skinnedMeshComponent.LocalOrientation * rootMotionDelta.Rotation);
        }

        RefreshMetricsText();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // The viewport goes first: it stops showing the preview world before the world is released.
        _viewportPanel?.Dispose();
        _viewportPanel = null;

        if (_skinnedMeshComponent != null)
        {
            _skinnedMeshComponent.AnimationEventTriggered -= OnAnimationEventTriggered;
        }

        ReleaseSkinnedMeshHandle();
        ReleaseClipHandles();
        _previewWorldDriver.Dispose();

        _previewEntity = null;
        _skinnedMeshComponent = null;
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
                Name = "AnimationClipPreviewEntity",
            };

            _skinnedMeshComponent = new SkinnedMeshComponent();
            _skinnedMeshComponent.AnimationEventTriggered += OnAnimationEventTriggered;
            _previewEntity.RootComponent = _skinnedMeshComponent;
            world.AddEntity(_previewEntity);
        });
        ResetPreviewTransform();
    }

    private void LoadCompatibleSkinnedMesh(AssetInfo previewMeshAssetInfo)
    {
        if (_skinnedMeshComponent == null)
        {
            return;
        }

        // The mesh is assigned directly on the component, without going through SkinnedMeshAssetId: the
        // component takes no handle of its own for it (SkinnedMeshComponent), so this panel keeps the hold
        // and gives it back in ReleaseSkinnedMeshHandle.
        _previewSkinnedMeshHandle = _editorRuntime.AssetContentManager.Acquire<SkinnedMesh>(previewMeshAssetInfo.Id);
        var skinnedMesh = _previewSkinnedMeshHandle.Asset;
        skinnedMesh.Initialize(_editorRuntime.AssetContentManager);
        _skinnedMeshComponent.SkinnedMesh = skinnedMesh;
    }

    private void ClearPreviewMesh()
    {
        ReleaseSkinnedMeshHandle();

        if (_skinnedMeshComponent == null)
        {
            return;
        }

        _skinnedMeshComponent.ClearTwoBoneIkConstraints();
        _skinnedMeshComponent.StopAnimation();
        _skinnedMeshComponent.SkinnedMesh = null;
    }

    /// <summary>Gives back the clip and blend-reference clip holds taken by <see cref="LoadAsset"/>.</summary>
    private void ReleaseClipHandles()
    {
        _selectedClipHandle?.Dispose();
        _selectedClipHandle = null;
        _selectedClip = null;

        _blendReferenceClipHandle?.Dispose();
        _blendReferenceClipHandle = null;
        _blendReferenceClip = null;
    }

    /// <summary>Gives back the preview mesh hold taken by <see cref="LoadCompatibleSkinnedMesh"/>.</summary>
    private void ReleaseSkinnedMeshHandle()
    {
        _previewSkinnedMeshHandle?.Dispose();
        _previewSkinnedMeshHandle = null;
    }

    private AssetInfo ResolvePreviewMeshAsset(AnimationClipAsset animationClipAsset)
    {
        AssetInfo bestMatch = null;
        Guid currentClipId = animationClipAsset.AssetId != Guid.Empty ? animationClipAsset.AssetId : animationClipAsset.Id;

        foreach (var assetInfo in AssetCatalog.AssetInfos)
        {
            if (!assetInfo.FileName.EndsWith(Constants.FileNameExtensions.Model, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string fullPath = Path.Combine(EngineEnvironment.ProjectPath, assetInfo.FileName);
            if (!TryLoadSkinnedMeshAsset(fullPath, out var skinnedMeshAsset))
            {
                continue;
            }

            if (skinnedMeshAsset.SkeletonAssetId != animationClipAsset.SkeletonAssetId)
            {
                continue;
            }

            if (skinnedMeshAsset.DefaultAnimationClipAssetId == currentClipId)
            {
                return assetInfo;
            }

            for (int clipIndex = 0; clipIndex < skinnedMeshAsset.AnimationClipAssetIds.Count; clipIndex++)
            {
                if (skinnedMeshAsset.AnimationClipAssetIds[clipIndex] == currentClipId)
                {
                    return assetInfo;
                }
            }

            bestMatch ??= assetInfo;
        }

        return bestMatch;
    }

    private AnimationClip ResolveBlendReferenceClip(Guid selectedClipAssetId)
    {
        if (_skinnedMeshComponent?.SkinnedMesh == null)
        {
            return null;
        }

        var skinnedMesh = _skinnedMeshComponent.SkinnedMesh;
        if (skinnedMesh.DefaultAnimationClipAssetId != Guid.Empty && skinnedMesh.DefaultAnimationClipAssetId != selectedClipAssetId)
        {
            _blendReferenceClipHandle = _editorRuntime.AssetContentManager.Acquire<AnimationClip>(skinnedMesh.DefaultAnimationClipAssetId);
            return _blendReferenceClipHandle.Asset;
        }

        for (int clipIndex = 0; clipIndex < skinnedMesh.AnimationClipAssetIds.Count; clipIndex++)
        {
            Guid clipAssetId = skinnedMesh.AnimationClipAssetIds[clipIndex];
            if (clipAssetId == selectedClipAssetId)
            {
                continue;
            }

            _blendReferenceClipHandle = _editorRuntime.AssetContentManager.Acquire<AnimationClip>(clipAssetId);
            return _blendReferenceClipHandle.Asset;
        }

        return null;
    }

    private void TogglePlayback()
    {
        _isPlaying = !_isPlaying;
        if (_skinnedMeshComponent?.SkinnedMesh?.RiggedModel == null)
        {
            UpdatePlayPauseButton();
            return;
        }

        if (_isPlaying)
        {
            _skinnedMeshComponent.ResumeAnimation();
        }
        else
        {
            _skinnedMeshComponent.PauseAnimation();
        }

        UpdatePlayPauseButton();
    }

    /// <summary>
    /// Puts the preview in the blend mode or back in the clip mode, as the Mode button does. False when the blend mode is asked
    /// and the mesh has no second clip to mix with.
    /// </summary>
    internal bool SetBlendMode(bool blend)
    {
        if ((_previewMode == PreviewMode.Blend) != blend)
        {
            TogglePreviewMode();
        }

        return (_previewMode == PreviewMode.Blend) == blend;
    }

    private void TogglePreviewMode()
    {
        if (_previewMode == PreviewMode.Clip)
        {
            if (_blendReferenceClip == null)
            {
                SetStatusMessage("Blend preview unavailable because no second clip was found on the compatible mesh.");
                return;
            }

            _previewMode = PreviewMode.Blend;
        }
        else
        {
            _previewMode = PreviewMode.Clip;
        }

        ApplyPreviewPlaybackConfiguration(resetTime: true);
        ResetPreviewTransform();
        UpdateModeButton();
        UpdateBlendControlsEnabledState();
    }

    private void ApplyPreviewPlaybackConfiguration(bool resetTime)
    {
        if (_skinnedMeshComponent?.SkinnedMesh?.RiggedModel == null || _selectedClip == null)
        {
            UpdateModeButton();
            UpdatePlayPauseButton();
            UpdateBlendControlsEnabledState();
            return;
        }

        // The component animates through its own runtime (SkinnedMeshAnimationRuntime), not through the controller of the
        // rigged model: the clip is played as a graph on the component, so the pose it draws is the one of the clip.
        _skinnedMeshComponent.RootMotionMode = _applyRootMotion ? RootMotionMode.Apply : RootMotionMode.Observe;

        _selectedClipNode ??= new AnimationClipNode(_selectedClip, _isLooping);
        _selectedClipNode.Loop = _isLooping;
        _selectedClipNode.Speed = _playbackSpeed;
        if (resetTime)
        {
            _selectedClipNode.TimeSeconds = 0f;
        }

        IAnimationGraphNode graphRoot = _selectedClipNode;
        if (_previewMode == PreviewMode.Blend && _blendReferenceClip != null)
        {
            _blendReferenceClipNode ??= new AnimationClipNode(_blendReferenceClip, _isLooping);
            _linearBlendNode ??= new LinearBlendAnimationNode(_blendReferenceClipNode, _selectedClipNode, _blendWeight);

            _blendReferenceClipNode.Loop = _isLooping;
            _blendReferenceClipNode.Speed = _playbackSpeed;
            _linearBlendNode.Weight = _blendWeight;
            if (resetTime)
            {
                _blendReferenceClipNode.TimeSeconds = 0f;
            }

            graphRoot = _linearBlendNode;
        }

        if (resetTime || !ReferenceEquals(_playingGraphRoot, graphRoot))
        {
            _skinnedMeshComponent.PlayAnimationGraph(graphRoot);
            _playingGraphRoot = graphRoot;
        }

        if (_isPlaying)
        {
            _skinnedMeshComponent!.ResumeAnimation();
        }
        else
        {
            _skinnedMeshComponent!.PauseAnimation();
        }

        UpdateModeButton();
        UpdatePlayPauseButton();
        UpdateBlendControlsEnabledState();
    }

    private void ResetPreviewPose()
    {
        if (_skinnedMeshComponent == null)
        {
            return;
        }

        ApplyPreviewPlaybackConfiguration(resetTime: true);
        ResetPreviewTransform();
        _previewWorldDriver.RefreshNow();
        RefreshMetricsText();
    }

    private void ResetPreviewTransform()
    {
        if (_skinnedMeshComponent == null)
        {
            return;
        }

        _skinnedMeshComponent.LocalPosition = Vector3.Zero;
        _skinnedMeshComponent.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathHelper.Pi);
        _skinnedMeshComponent.LocalScale = Vector3.One;
    }

    private void RefreshHeaderText()
    {
        if (_titleText != null)
        {
            string title = _animationClipAsset?.Name;
            _titleText.Text = string.IsNullOrWhiteSpace(title)
                ? "[b]Animation Clip Preview[/b]"
                : $"[b]Animation Clip Preview[/b]  [opacity=0.7]{EscapeMarkup(title)}[/opacity]";
        }

        if (_sourceText != null)
        {
            string meshLabel = _resolvedPreviewMeshAssetInfo?.Name ?? "<no compatible mesh>";
            string clipSource = string.IsNullOrWhiteSpace(_loadedRelativePath) ? "No asset loaded." : EscapeMarkup(_loadedRelativePath);
            _sourceText.Text = $"{clipSource}\nPreview mesh: {EscapeMarkup(meshLabel)}";
        }
    }

    /// <summary>
    /// Updates the metrics line. It runs every frame while the clip plays, so the text is rebuilt only when a displayed value
    /// (the rounded duration, time, root motion or the last event) changes.
    /// </summary>
    private void RefreshMetricsText()
    {
        if (_metricsText == null)
        {
            return;
        }

        float duration = _selectedClip?.DurationSeconds ?? 0f;
        float currentTime = GetClipTimeSeconds(duration);
        int durationCentiseconds = (int)MathF.Round(duration * 100f);
        int timeCentiseconds = (int)MathF.Round(currentTime * 100f);
        int rootMotionThousandths = (int)MathF.Round(_lastRootMotionMagnitude * 1000f);
        if (durationCentiseconds == _shownDurationCentiseconds
            && timeCentiseconds == _shownTimeCentiseconds
            && rootMotionThousandths == _shownRootMotionThousandths
            && string.Equals(_lastEventName, _shownEventName, StringComparison.Ordinal))
        {
            return;
        }

        _shownDurationCentiseconds = durationCentiseconds;
        _shownTimeCentiseconds = timeCentiseconds;
        _shownRootMotionThousandths = rootMotionThousandths;
        _shownEventName = _lastEventName;

        string lastEvent = string.IsNullOrWhiteSpace(_lastEventName) ? "<none>" : _lastEventName;
        string metricsText =
            $"Duration: {duration:F2}s  Time: {currentTime:F2}s  Root Motion Δ: {_lastRootMotionMagnitude:F3}  Last Event: {EscapeMarkup(lastEvent)}";
        _metricsText.SetText(metricsText, MGTextInvalidationMode.ReflowLocal);
    }

    /// <summary>The time of the selected clip, within its cycle when it loops.</summary>
    private float GetClipTimeSeconds(float duration)
    {
        if (_selectedClipNode == null)
        {
            return 0f;
        }

        float time = _selectedClipNode.TimeSeconds;
        if (_isLooping && duration > 0f)
        {
            time %= duration;
            if (time < 0f)
            {
                time += duration;
            }
        }

        return time;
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

            if (_rootMotionApplyCheckBox != null)
            {
                _rootMotionApplyCheckBox.IsChecked = _applyRootMotion;
            }

            if (_speedSlider != null)
            {
                _speedSlider.Value = _playbackSpeed;
            }

            if (_blendWeightSlider != null)
            {
                _blendWeightSlider.Value = _blendWeight;
            }
        }
        finally
        {
            _suspendControlCallbacks = false;
        }
    }

    private void UpdateModeButton()
    {
        if (_modeButton == null)
        {
            return;
        }

        _modeButton.SetContent(new MGTextBlock(_window, _previewMode == PreviewMode.Blend ? "Mode: Blend" : "Mode: Clip")
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        _modeButton.IsEnabled = _selectedClip != null && (_blendReferenceClip != null || _previewMode == PreviewMode.Blend);
    }

    private void UpdatePlayPauseButton()
    {
        if (_playPauseButton == null)
        {
            return;
        }

        _playPauseButton.SetContent(new MGTextBlock(_window, _isPlaying ? "Pause" : "Play")
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        _playPauseButton.IsEnabled = _selectedClip != null;
    }

    private void UpdateBlendControlsEnabledState()
    {
        if (_blendWeightSlider != null)
        {
            _blendWeightSlider.IsEnabled = _previewMode == PreviewMode.Blend && _blendReferenceClip != null;
        }
    }

    private void OnAnimationEventTriggered(AnimationEventKeyframe eventKeyframe)
    {
        _lastEventName = eventKeyframe.EventName;
        RefreshMetricsText();
    }

    private void SetStatusMessage(string message)
    {
        _statusMessage = message;
        if (_statusText != null)
        {
            _statusText.Text = EscapeMarkup(message);
        }
    }

    private static bool TryLoadSkinnedMeshAsset(string fullPath, out SkinnedMeshAsset skinnedMeshAsset)
    {
        skinnedMeshAsset = new SkinnedMeshAsset();
        if (!File.Exists(fullPath))
        {
            return false;
        }

        try
        {
            var document = JObject.Parse(File.ReadAllText(fullPath));
            if (document["skeleton_asset_id"] == null && document["geometry_asset_id"] == null && document["rigged_model_asset_id"] == null)
            {
                return false;
            }

            skinnedMeshAsset.Load(document);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string EscapeMarkup(string value)
        => value.Replace("[", "\\[").Replace("]", "\\]");
}