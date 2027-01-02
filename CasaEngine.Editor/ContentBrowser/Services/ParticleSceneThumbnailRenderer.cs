using CasaEngine.Core.Serialization;
using System;
using System.Collections.Generic;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.Editor.Styling;
using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Editor.ContentBrowser.Services;

internal readonly record struct AssetThumbnailRenderResult(
    long RequestId,
    string Path,
    byte[] ImageBytes,
    Point? SourceSize,
    bool Succeeded);

internal interface IAssetThumbnailRenderer : IDisposable
{
    bool CanRender(string path);

    void Enqueue(string path, long requestId);

    void Update();

    bool TryDequeueCompleted(out AssetThumbnailRenderResult result);
}

internal sealed class ParticleSceneThumbnailRenderer : IAssetThumbnailRenderer
{
    private const float WarmupSeconds = 0.45f;
    private const int WarmupStepCount = 15;

    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly int _thumbnailSize;
    private readonly WorldEnvironmentSettings _darkEnvironment = PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewClearColor);
    private readonly WorldEnvironmentSettings _lightEnvironment = PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewLightBackground);
    private readonly PreviewWorldDriver _previewWorldDriver;
    private readonly SceneThumbnailQueue _queue;

    private RenderTargetSurface _surface;
    private RenderView _renderView;
    private Entity _previewEntity;
    private ParticleSystemComponent _particleComponent;
    private Entity _cameraEntity;
    private PerspectiveCameraComponent _camera;
    private bool _disposed;

    public ParticleSceneThumbnailRenderer(GraphicsDevice graphicsDevice, int thumbnailSize, HostedEditorGameAdapter editorRuntime)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(editorRuntime);

        _graphicsDevice = graphicsDevice;
        _thumbnailSize = Math.Max(32, thumbnailSize);
        _editorRuntime = editorRuntime;
        _queue = new SceneThumbnailQueue(SetUpScene, static renderTarget => (SceneThumbnailQueue.SavePng(renderTarget), new Point(renderTarget.Width, renderTarget.Height)));
        _previewWorldDriver = new PreviewWorldDriver(editorRuntime, new PreviewWorldDriverOptions
        {
            WorldName = "ParticleThumbnailPreviewWorld",
            UpdateMode = PreviewWorldUpdateMode.Manual,
        });
    }

    public bool CanRender(string path)
        => string.Equals(Path.GetExtension(path), Constants.FileNameExtensions.Particle, StringComparison.OrdinalIgnoreCase);

    public void Enqueue(string path, long requestId) => _queue.Enqueue(path, requestId);

    public void Update() => _queue.Update();

    public bool TryDequeueCompleted(out AssetThumbnailRenderResult result) => _queue.TryDequeueCompleted(out result);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _queue.Close();

        if (_renderView != null)
        {
            _editorRuntime.GameManager.ViewManager.Remove(_renderView);
            _renderView = null;
        }

        _surface?.Dispose();
        _surface = null;
        _previewWorldDriver.Dispose();
        _particleComponent = null;
        _previewEntity = null;
        _camera = null;
        _cameraEntity = null;
    }

    private SceneThumbnailView? SetUpScene(string path)
    {
        EnsurePreviewSceneCreated();
        EnsureRenderViewCreated();

        ParticleEffectAsset particleAsset = TryLoadParticleAsset(path);
        if (particleAsset == null || _particleComponent == null || _previewWorldDriver.World == null)
        {
            return null;
        }

        _particleComponent.SimulationSpeed = 1.0f;
        _particleComponent.ColorTint = Color.White;
        _particleComponent.SetParticleEffectAsset(particleAsset);
        _particleComponent.Restart(clearParticles: true);
        ResetPreviewTransform(particleAsset);
        WarmUpSimulation(_previewWorldDriver.World);

        if (_renderView == null || _surface == null)
        {
            return null;
        }

        _renderView.EnvironmentOverride = NeedsLightBackground(particleAsset) ? _lightEnvironment : _darkEnvironment;
        return new SceneThumbnailView(_renderView, _surface);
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
                Name = "ParticleThumbnailPreviewEntity",
            };

            _particleComponent = new ParticleSystemComponent
            {
                PlayOnStart = false,
                SimulateInEditor = true,
                SimulationSpeed = 1.0f,
                ColorTint = Color.White,
            };
            _previewEntity.RootComponent = _particleComponent;
            world.AddEntity(_previewEntity);
        });
    }

    private void EnsureRenderViewCreated()
    {
        if (_renderView != null)
        {
            return;
        }

        EnsurePreviewSceneCreated();

        _cameraEntity = new Entity
        {
            Name = "ParticleThumbnailCamera",
            IsVisible = false,
        };

        _camera = new PerspectiveCameraComponent();
        _cameraEntity.AddComponent(_camera);
        _cameraEntity.Initialize();
        _cameraEntity.InitializeWithWorld(_previewWorldDriver.World!);
        _camera.OnScreenResized(_thumbnailSize, _thumbnailSize);

        _surface = new RenderTargetSurface(
            _graphicsDevice,
            _thumbnailSize,
            _thumbnailSize,
            renderTargetPool: _editorRuntime.RenderTargetPool);

        ViewId viewId = _editorRuntime.GameManager.ViewManager.CreateView(new ViewDefinition
        {
            Name = "Particle Thumbnail",
            World = _previewWorldDriver.World!,
            Camera = _camera,
            Surface = _surface,
            ClearColor = EditorThemePalette.PreviewClearColor,
            EnvironmentOverride = _darkEnvironment,
            UpdateMode = ViewUpdateMode.OnDemand,
        });

        if (!_editorRuntime.GameManager.ViewManager.TryGetView(viewId, out RenderView renderView))
        {
            throw new InvalidOperationException("The particle thumbnail renderer could not create its offscreen render view.");
        }

        _renderView = renderView;
    }

    /// <summary>True when an enabled emitter darkens the target: it would not show on the dark background (ADR-0438).</summary>
    internal static bool NeedsLightBackground(ParticleEffectAsset asset)
        => asset.Emitters.Exists(emitter => emitter.Enabled
            && emitter.FindModule<DrawModule>().BlendMode is ParticleBlendMode.Subtractive or ParticleBlendMode.Multiply);

    internal static ParticleEffectAsset TryLoadParticleAsset(string path)
    {
        try
        {
            var node = JsonHelper.ParseObject(File.ReadAllText(path));
            var asset = new ParticleEffectAsset();
            asset.Load(node);
            asset.FileName = path;
            asset.AssetId = asset.Id;

            IReadOnlyList<string> errors = asset.Validate();
            if (errors.Count > 0)
            {
                Logs.WriteWarning($"No thumbnail for the particle effect '{path}': {string.Join(" ", errors)}");
                return null;
            }

            return asset;
        }
        catch (Exception exception)
        {
            ContentBrowserWarnings.WarnOnce(path, "Cannot read the particle effect", exception);
            return null;
        }
    }

    private void WarmUpSimulation(World world)
    {
        float stepSeconds = WarmupSeconds / WarmupStepCount;
        for (int stepIndex = 0; stepIndex < WarmupStepCount; stepIndex++)
        {
            world.Update(stepSeconds);
        }
    }

    private void ResetPreviewTransform(ParticleEffectAsset particleAsset)
    {
        if (_particleComponent != null)
        {
            _particleComponent.LocalPosition = Vector3.Zero;
            _particleComponent.LocalOrientation = Quaternion.Identity;
            _particleComponent.LocalScale = Vector3.One;
        }

        ConfigureCamera(particleAsset);
    }

    private void ConfigureCamera(ParticleEffectAsset particleAsset)
    {
        if (_camera == null)
        {
            return;
        }

        float radius = CalculatePreviewRadius(particleAsset);
        Vector3 target = new(0.0f, radius * 0.25f, 0.0f);
        Vector3 position = new(0.0f, radius * 0.45f, Math.Max(3.0f, radius * 3.0f));
        _camera.SetPositionAndTarget(position, target);
    }

    private static float CalculatePreviewRadius(ParticleEffectAsset particleAsset)
    {
        if (particleAsset.Emitters.Count == 0)
        {
            return 1.5f;
        }

        float radius = 1.5f;
        for (int emitterIndex = 0; emitterIndex < particleAsset.Emitters.Count; emitterIndex++)
        {
            ParticleEmitterDefinition emitter = particleAsset.Emitters[emitterIndex];
            // Without a shape module the emitter is framed as a default shape.
            ShapeModule shape = emitter.FindModule<ShapeModule>() ?? new ShapeModule();
            ParticleModule born = emitter.FindModule<ParticleModule>();
            radius = MathF.Max(radius, shape.Radius + MathF.Max(shape.Size.X, shape.Size.Y) * 0.5f);
            radius = MathF.Max(radius, MathF.Max(born.Size.Max.X, born.Size.Max.Y));
            radius = MathF.Max(radius, born.Speed.Max * born.Lifetime.Max * 0.35f);
        }

        return MathHelper.Clamp(radius, 1.5f, 12.0f);
    }

}