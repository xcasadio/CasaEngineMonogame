#nullable enable

using System;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Rendering.Environment;
using CasaEngine.Editor.Styling;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.Scene.Entities;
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
    private readonly WorldEnvironmentSettings _environmentOverride = PreviewEnvironmentFactory.CreateNeutralPreview(EditorThemePalette.PreviewClearColor);
    private readonly PreviewWorldDriver _previewWorldDriver;
    private VisualEffectPreviewPlayback? _playback;
    private Entity? _standIn;
    private Guid _standInAssetId = Guid.Empty;
    private bool _disposed;

    public VisualEffectPreviewViewport(HostedEditorGameAdapter editorRuntime)
    {
        ArgumentNullException.ThrowIfNull(editorRuntime);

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

    /// <summary>
    /// Puts a copy of the entity asset <paramref name="entityAssetId"/> in the world as the stand-in of the roles, replacing the
    /// previous one; <see cref="Guid.Empty"/> removes it. Returns false, with the reason, when the asset cannot be loaded.
    /// </summary>
    public bool TrySetStandIn(Guid entityAssetId, out string error)
    {
        World world = GetOrCreatePreviewWorld();
        error = string.Empty;
        if (entityAssetId == _standInAssetId)
        {
            return true;
        }

        RemoveStandIn();
        if (entityAssetId == Guid.Empty)
        {
            return true;
        }

        try
        {
            Entity entity = world.SpawnEntity<Entity>(entityAssetId);
            _previewWorldDriver.RefreshNow();
            _standIn = entity;
            _standInAssetId = entityAssetId;
            _playback!.Target = entity;
            return true;
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
            error = $"The preview entity cannot be loaded: {exception.Message}";
            return false;
        }
    }

    /// <summary>The bounds the view frames: the stand-in when there is one, else a box around the origin.</summary>
    public BoundingBox GetFocusBounds()
    {
        if (_standIn?.RootComponent != null)
        {
            BoundingBox bounds = _standIn.GetBoundingBox();
            Vector3 size = bounds.Max - bounds.Min;
            if (float.IsFinite(size.X) && float.IsFinite(size.Y) && float.IsFinite(size.Z) && size.Length() > 1e-4f)
            {
                return bounds;
            }
        }

        return new BoundingBox(new Vector3(-2f, 0f, -2f), new Vector3(2f, 3f, 2f));
    }

    /// <summary>Plays the effect from its start (or from <paramref name="startStep"/>); false, with <see cref="VisualEffectPreviewPlayback.Failure"/>, when it cannot start.</summary>
    public bool Start(VisualEffectAsset asset, int startStep = 0)
    {
        ParticlePreviewResources.BeginPreview(GetOrCreatePreviewWorld().Game);
        return Playback.Start(asset, startStep);
    }

    /// <summary>Runs the preview by <paramref name="seconds"/> of real time.</summary>
    public void Update(float seconds)
    {
        if (_disposed || _playback == null)
        {
            return;
        }

        _playback.Update(seconds);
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
            _playback?.Stop();
            _previewWorldDriver.World?.RemoveEntity(_standIn);
            _previewWorldDriver.RefreshNow();
        }

        _standIn = null;
        _standInAssetId = Guid.Empty;
        if (_playback != null)
        {
            _playback.Target = null;
        }
    }
}
