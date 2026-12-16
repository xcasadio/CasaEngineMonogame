#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.Editor.Styling;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The preview world of a visual effect (ADR-0324), for the standard viewport (ADR-0307): a world with the neutral preview
/// lighting, an optional stand-in entity that the roles and the anchors of the effect are bound to (an entity asset of the
/// project, for example the character of a <c>bound_meshes</c> element), and the <see cref="VisualEffectPreviewPlayback"/> that
/// plays the effect in it. The viewport owns the world and the stand-in, not the effect asset.
/// </summary>
internal sealed class VisualEffectPreviewViewport : IDisposable
{
    private const int OpeningBudgetSeconds = 2;
    private static readonly BoundingBox OriginBounds = new(new Vector3(-1f), Vector3.One);
    private readonly WorldEnvironmentSettings _environmentOverride = PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewClearColor);
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly PreviewWorldDriver _previewWorldDriver;
    private readonly HashSet<Entity> _initialEntities = [];
    private readonly Dictionary<SkinnedMeshComponent, MeshAppearance> _initialAppearance = [];
    private VisualEffectPreviewPlayback? _playback;
    private Entity? _standIn;
    private Guid _standInAssetId = Guid.Empty;
    private bool _disposed;

    public VisualEffectPreviewViewport(HostedEditorGameAdapter editorRuntime)
    {
        ArgumentNullException.ThrowIfNull(editorRuntime);
        _editorRuntime = editorRuntime;

        _previewWorldDriver = new PreviewWorldDriver(editorRuntime, new PreviewWorldDriverOptions
        {
            WorldName = "VisualEffectPreviewWorld",
        });
    }

    /// <summary>The neutral lighting environment of the preview, for the standard viewport that shows the world.</summary>
    public WorldEnvironmentSettings EnvironmentOverride => _environmentOverride;

    /// <summary>The playback of the effect; created with the world.</summary>
    public VisualEffectPreviewPlayback Playback
    {
        get
        {
            GetOrCreatePreviewWorld();
            return _playback!;
        }
    }

    /// <summary>The stand-in entity the roles are bound to, or null.</summary>
    public Entity? StandIn => _standIn;

    /// <summary>The entity asset the stand-in comes from, or <see cref="Guid.Empty"/>.</summary>
    public Guid StandInAssetId => _standInAssetId;

    public VisualEffectPreviewAssessment Assessment { get; private set; } = VisualEffectPreviewAssessment.Unchecked;

    public string OpeningNote { get; private set; } = string.Empty;

    public void InvalidateAssessment()
    {
        Assessment = VisualEffectPreviewAssessment.Unchecked;
        OpeningNote = string.Empty;
    }

    public void ClearOpeningNote() => OpeningNote = string.Empty;

    public World GetOrCreatePreviewWorld()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_previewWorldDriver.World == null)
        {
            _previewWorldDriver.Rebuild(world => PreviewWorldLightRig.AddDefaultLights(world));
            _playback = new VisualEffectPreviewPlayback(_previewWorldDriver.World!);
        }

        return _previewWorldDriver.World!;
    }

    public void SetStandIn(Guid entityAssetId)
    {
        _standInAssetId = entityAssetId;
        InvalidateAssessment();
    }

    public BoundingBox GetFocusBounds() => TryGetEffectBounds(out var bounds) ? bounds : OriginBounds;

    public void Open(VisualEffectAsset asset)
    {
        var playback = Playback;
        playback.Pause();
        if (!Start(asset))
        {
            OpeningNote = "Showing the origin; this effect cannot play.";
            return;
        }

        int budget = OpeningBudgetSeconds * (playback.StepsPerSecond > 0 ? playback.StepsPerSecond : ParticlePreviewOpening.StepsPerSecond);
        for (int step = 0; ; step++)
        {
            if (TryGetEffectBounds(out _))
            {
                OpeningNote = string.Create(CultureInfo.InvariantCulture, $"First visible effect at {playback.ElapsedSeconds:0.000} s. Preview paused.");
                return;
            }

            if (step == budget || !playback.HasEffect)
            {
                OpeningNote = playback.HasEffect
                    ? $"No visible effect in the first {OpeningBudgetSeconds} s. Showing the origin; Play continues the preview."
                    : "No visible effect before the end. Showing the origin.";
                return;
            }

            playback.StepOnce();
        }
    }

    /// <summary>Checks and plays the effect; when it cannot start, the assessment describes why.</summary>
    public bool Start(VisualEffectAsset asset, int startStep = 0)
    {
        ClearOpeningNote();
        var playback = Playback;
        playback.Stop();
        RemoveStandIn();
        string? standInFailure = TrySpawnStandIn(_previewWorldDriver, _standInAssetId, out _standIn);
        playback.Target = _standIn;
        _initialEntities.Clear();
        _initialEntities.UnionWith(_previewWorldDriver.World.Entities);
        _initialAppearance.Clear();
        ParticlePreviewResources.BeginPreview(_editorRuntime);
        Assessment = VisualEffectPreviewAssessment.Check(asset, Probe, _editorRuntime.AssetContentManager, standInFailure);

        if (Assessment.PlayableAsset == null)
        {
            return false;
        }

        if (_standIn != null && Assessment.PlayableAsset.Elements.Exists(element => element is VisualEffectBoundMeshesElement))
        {
            CaptureAppearance(_standIn);
        }

        if (playback.Start(Assessment.PlayableAsset, startStep))
        {
            return true;
        }

        MarkPlaybackFailure(playback.Failure);
        return false;
    }

    private bool TryGetEffectBounds(out BoundingBox bounds)
    {
        bool found = false;
        BoundingBox combined = default;
        if (_previewWorldDriver.World != null)
        {
            foreach (var entity in _previewWorldDriver.World.Entities)
            {
                if (!entity.IsVisibleInHierarchy || !entity.IsActiveInWorld || entity.ToBeRemoved || _initialEntities.Contains(entity))
                {
                    continue;
                }

                if (entity.RootComponent is StaticModelComponent { StaticModel: not null, EffectDraw.Opacity: > 0f } mesh
                    && mesh.LocalScale.LengthSquared() > 1e-8f)
                {
                    Include(mesh.GetBoundingBox());
                }
                else if (entity.RootComponent is ParticleSystemComponent particles
                    && ParticlePreviewOpening.TryGetVisibleBounds(particles.RuntimeInstance, out var particleBounds))
                {
                    Include(particleBounds);
                }
            }
        }

        if (!found)
        {
            foreach (var (mesh, appearance) in _initialAppearance)
            {
                if (mesh.Owner.IsVisibleInHierarchy && mesh.IsActiveInWorld && mesh.SkinnedMesh != null
                    && mesh.Opacity > 0f && appearance != MeshAppearance.Read(mesh))
                {
                    Include(mesh.GetBoundingBox());
                }
            }
        }

        bounds = combined;
        return found;

        void Include(BoundingBox candidate)
        {
            if (ParticlePreviewOpening.IsUsable(candidate))
            {
                combined = found ? BoundingBox.CreateMerged(combined, candidate) : candidate;
                found = true;
            }
        }
    }

    private void CaptureAppearance(Entity entity)
    {
        RecordMesh(entity.RootComponent);
        foreach (var child in entity.Children)
        {
            CaptureAppearance(child);
        }

        void RecordMesh(SceneComponent? component)
        {
            if (component == null)
            {
                return;
            }

            if (component is SkinnedMeshComponent mesh)
            {
                _initialAppearance.Add(mesh, MeshAppearance.Read(mesh));
            }

            foreach (var child in component.Children)
            {
                RecordMesh(child);
            }
        }
    }

    private readonly record struct MeshAppearance(
        bool Visible, float Opacity, Vector3 Tint, float TintAmount, RiggedMaterialBlendMode? Blend, SkinnedBlendLayering Layering)
    {
        public static MeshAppearance Read(SkinnedMeshComponent mesh) => new(
            mesh.Owner.IsVisibleInHierarchy, mesh.Opacity, mesh.BaseTintColor, mesh.BaseTintAmount, mesh.BlendModeOverride, mesh.BlendLayering);
    }

    private string? Probe(VisualEffectAsset asset)
    {
        using var driver = new PreviewWorldDriver(_editorRuntime, new PreviewWorldDriverOptions { WorldName = "VisualEffectPreviewProbe" });
        var world = driver.Rebuild(PreviewWorldLightRig.AddDefaultLights);
        string? failure = TrySpawnStandIn(driver, _standIn == null ? Guid.Empty : _standInAssetId, out var standIn);
        if (failure != null)
        {
            return failure;
        }

        using var playback = new VisualEffectPreviewPlayback(world) { Target = standIn, StepsPerSecond = Playback.StepsPerSecond };
        return playback.Start(asset) ? null : playback.Failure;
    }

    private static string? TrySpawnStandIn(PreviewWorldDriver driver, Guid assetId, out Entity? standIn)
    {
        standIn = null;
        if (assetId == Guid.Empty)
        {
            return null;
        }

        Entity? entity = null;
        try
        {
            entity = driver.World.SpawnEntity<Entity>(assetId);
            driver.RefreshNow();
            standIn = entity;
            return null;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            if (entity?.World == driver.World)
            {
                driver.World.RemoveEntity(entity);
                driver.RefreshNow();
            }

            return $"Preview entity {assetId} cannot be loaded: {exception.Message}";
        }
    }

    /// <summary>Runs the preview by <paramref name="seconds"/> of real time.</summary>
    public void Update(float seconds)
    {
        if (_disposed || _playback == null)
        {
            return;
        }

        _playback.Update(seconds);
        if (Assessment.PlayableAsset != null && _playback.Failure.Length > 0)
        {
            MarkPlaybackFailure(_playback.Failure);
        }
    }

    private void MarkPlaybackFailure(string failure)
    {
        var errors = new List<string>(Assessment.Problems) { $"Visible playback cannot start: {failure}" };
        Assessment = new(VisualEffectPreviewState.Blocked, null, errors);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _playback?.Dispose();
        _playback = null;
        _disposed = true;
        _previewWorldDriver.Dispose();
        _standIn = null;
    }

    private void RemoveStandIn()
    {
        if (_standIn != null)
        {
            _previewWorldDriver.World?.RemoveEntity(_standIn);
            _previewWorldDriver.RefreshNow();
        }

        _standIn = null;
        if (_playback != null)
        {
            _playback.Target = null;
        }
    }
}
