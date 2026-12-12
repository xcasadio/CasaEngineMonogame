using System;
using System.Collections.Generic;
using CasaEngine.Editor.Runtime;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The preview world of a picture: one entity whose <see cref="EditorTexturePreviewComponent"/> draws the textures as flat quads.
/// A document that shows it in the standard front 2D viewport (ADR-0307) reads <see cref="GetOrCreatePreviewWorld"/> and
/// <see cref="PreviewEntity"/>. The world does not own the textures; <see cref="Dispose"/> releases the world only.
/// </summary>
internal sealed class TexturePreviewWorld : IDisposable
{
    private readonly PreviewWorldDriver _previewWorldDriver;
    private Entity _previewEntity;
    private EditorTexturePreviewComponent _component;
    private bool _disposed;

    public TexturePreviewWorld(HostedEditorGameAdapter editorRuntime, string worldName)
    {
        ArgumentNullException.ThrowIfNull(editorRuntime);
        ArgumentException.ThrowIfNullOrWhiteSpace(worldName);

        _previewWorldDriver = new PreviewWorldDriver(editorRuntime, new PreviewWorldDriverOptions
        {
            WorldName = worldName,
            UpdateMode = PreviewWorldUpdateMode.Manual,
        });
    }

    /// <summary>The entity that holds the quads, or null before the world exists; a standard viewport frames it.</summary>
    public Entity PreviewEntity => _previewEntity;

    /// <summary>Returns the preview world, creating it on first call.</summary>
    public World GetOrCreatePreviewWorld()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsureWorldCreated();
        return _previewWorldDriver.World!;
    }

    /// <summary>Shows the textures as quads (see <see cref="EditorTexturePreviewComponent.SetTiles"/>); empty lists empty the view.</summary>
    public void SetTiles(IReadOnlyList<Texture2D> textures, IReadOnlyList<Point> offsets)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        EnsureWorldCreated();
        _component.SetTiles(textures, offsets);
        _previewWorldDriver.RefreshNow();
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
        _component = null;
    }

    private void EnsureWorldCreated()
    {
        if (_previewWorldDriver.World != null)
        {
            return;
        }

        _previewWorldDriver.Rebuild(world =>
        {
            _previewEntity = new Entity
            {
                Name = "TexturePreviewEntity",
            };

            _component = new EditorTexturePreviewComponent();
            _previewEntity.RootComponent = _component;
            world.AddEntity(_previewEntity);
        });
    }
}
