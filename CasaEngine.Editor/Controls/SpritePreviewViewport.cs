using System;
using System.Collections.Generic;
using CasaEngine.Editor.Runtime;
using CasaEngine.Editor.Runtime.Overlays;
using CasaEngine.Framework.Assets.Sprites;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Scene.Entities;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Thickness = MonoGame.Extended.Thickness;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The view of the sprite document (ADR-0300): the sprite drawn by an <see cref="EditorSpritePreviewComponent"/> in a preview world,
/// shown in the standard front 2D <see cref="WorldViewportPanel"/> (pan, zoom, F), with the collision shapes and the hotspot drawn
/// over it by <see cref="EditorSpriteOverlayRenderer"/> on the MGUI layer of the viewport. The toolbar above the view switches the
/// two overlays on and off. The panel creates it, loads the sprite into it and disposes it with the tab.
/// </summary>
internal sealed class SpritePreviewViewport : IDisposable
{
    private readonly MGWindow _window;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly HostedEditorGameAdapter _editorRuntime;
    private readonly IWindowInputSource _windowInputSource;
    private readonly PreviewWorldDriver _previewWorldDriver;
    private readonly EditorSpriteOverlayRenderer _overlayRenderer;

    private MGDockPanel _root;
    private MGCheckBox _showCollisionsCheckBox;
    private MGCheckBox _showHotspotCheckBox;
    private WorldViewportPanel _viewportPanel;
    private Entity _previewEntity;
    private EditorSpritePreviewComponent _previewSpriteComponent;
    private SpriteData _spriteData;
    private string _statusMessage = "Open a .sprite asset from the Content Browser.";
    private bool _showCollisions = true;
    private bool _showHotspot = true;
    private bool _disposed;

    /// <param name="windowInputSource">The window input of the editor, needed by the standard viewport; null shows no view.</param>
    public SpritePreviewViewport(MGWindow window, GraphicsDevice graphicsDevice, HostedEditorGameAdapter editorRuntime, IWindowInputSource windowInputSource = null)
    {
        _window = window;
        _graphicsDevice = graphicsDevice;
        _editorRuntime = editorRuntime;
        _windowInputSource = windowInputSource;
        _overlayRenderer = new EditorSpriteOverlayRenderer();
        _previewWorldDriver = new PreviewWorldDriver(editorRuntime, new PreviewWorldDriverOptions
        {
            WorldName = "SpritePreviewWorld",
            UpdateMode = PreviewWorldUpdateMode.Manual,
        });
    }

    /// <summary>The toolbar and the standard viewport; built on first call and returned afterwards.</summary>
    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        EnsurePreviewSceneCreated();

        var toolbar = new MGStackPanel(_window, Orientation.Horizontal)
        {
            Spacing = 8,
            Margin = new Thickness(4, 2, 4, 2),
        };
        _showCollisionsCheckBox = CreateCheckBox("Collisions", _showCollisions, isChecked => _showCollisions = isChecked == true);
        _showHotspotCheckBox = CreateCheckBox("Hotspot", _showHotspot, isChecked => _showHotspot = isChecked == true);
        toolbar.TryAddChild(_showCollisionsCheckBox);
        toolbar.TryAddChild(_showHotspotCheckBox);

        _root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _root.TryAddChild(toolbar, Dock.Top);

        if (_windowInputSource == null)
        {
            SetStatusMessage("The sprite view needs the window input of the editor, which is not available.");
            return _root;
        }

        _viewportPanel = new WorldViewportPanel(_window, _graphicsDevice, _editorRuntime, _windowInputSource)
        {
            EnablePreviewSelection = true,
            EnablePreviewGizmo = false,
            ShowEditorOverlays = false,
            UseFront2dCamera = true,
        };
        _root.TryAddChild(_viewportPanel.CreateContent(), Dock.Top);
        _viewportPanel.SetWorldOverride(_previewWorldDriver.World!);
        _viewportPanel.SetUiOverlay(DrawSpriteOverlay);
        _viewportPanel.FocusEntity(_previewEntity);
        return _root;
    }

    /// <summary>Shows the sprite. The view is framed when the sprite object changes (open, reload), not on each edit of its fields.</summary>
    public void LoadAsset(SpriteData spriteData)
    {
        ArgumentNullException.ThrowIfNull(spriteData);

        bool isNewSprite = !ReferenceEquals(_spriteData, spriteData);
        _spriteData = spriteData;
        EnsurePreviewSceneCreated();
        _previewEntity.Name = string.IsNullOrWhiteSpace(spriteData.Name) ? "Sprite Preview" : spriteData.Name;
        _previewSpriteComponent.SetSpriteData(spriteData);
        _previewWorldDriver.RefreshNow();
        if (isNewSprite)
        {
            _viewportPanel?.FocusEntity(_previewEntity);
        }

        SetStatusMessage($"Preview ready. Sprite size: {spriteData.PositionInTexture.Width} x {spriteData.PositionInTexture.Height}.");
    }

    public void ClearAsset()
    {
        _spriteData = null;
        _previewSpriteComponent?.SetSpriteData(null);
        SetStatusMessage("Open a .sprite asset from the Content Browser.");
    }

    /// <summary>Routes the input of the frame to the standard viewport; no-op while it is not built.</summary>
    public void UpdateInput(GameTime gameTime, bool editorShellCapturesKeyboard, bool editorShellBlocksPointer)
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

    public IReadOnlyList<string> GetAutomationStateSnapshot()
    {
        float zoomPercent = _viewportPanel != null && _viewportPanel.TryGetFront2dView(out _, out float pixelsPerUnit)
            ? MathF.Round(pixelsPerUnit * 100f, 2)
            : 0f;
        var result = new List<string>(8)
        {
            $"View world: {_previewWorldDriver.World?.Name ?? "<none>"}",
            $"Status: {_statusMessage}",
            $"Zoom percent: {zoomPercent}",
            $"Show collisions: {_showCollisions}",
            $"Show hotspot: {_showHotspot}",
        };

        var previewComponentStates = _previewSpriteComponent?.GetDebugStateSnapshot() ?? Array.Empty<string>();
        for (int index = 0; index < previewComponentStates.Count; index++)
        {
            result.Add(previewComponentStates[index]);
        }

        return result;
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
        _overlayRenderer.Dispose();
        _previewWorldDriver.Dispose();
        _previewSpriteComponent = null;
        _previewEntity = null;
    }

    private void EnsurePreviewSceneCreated()
    {
        if (_previewWorldDriver.World != null)
        {
            return;
        }

        _previewWorldDriver.Rebuild(world =>
        {
            _previewEntity = new Entity
            {
                Name = "SpritePreviewEntity",
            };

            _previewSpriteComponent = new EditorSpritePreviewComponent();
            _previewEntity.RootComponent = _previewSpriteComponent;
            world.AddEntity(_previewEntity);
        });
    }

    /// <summary>The MGUI layer of the viewport: the hotspot and the collision shapes, placed from the front 2D camera of the view.</summary>
    private void DrawSpriteOverlay(IUIDrawContext drawContext, Rectangle viewportBounds, float opacity)
    {
        if (_previewSpriteComponent == null
            || _spriteData == null
            || (!_showCollisions && !_showHotspot)
            || !_viewportPanel.TryGetFront2dView(out Vector2 centerWorld, out float pixelsPerUnit))
        {
            return;
        }

        _overlayRenderer.Draw(
            drawContext,
            viewportBounds,
            centerWorld,
            _spriteData,
            _previewSpriteComponent.Position,
            new Vector2(_previewSpriteComponent.Scale.X, _previewSpriteComponent.Scale.Y),
            pixelsPerUnit,
            _showCollisions,
            _showHotspot,
            opacity);
    }

    private void SetStatusMessage(string message)
    {
        _statusMessage = message;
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
        checkBox.OnCheckStateChanged += (_, args) => onChanged(args.NewValue);
        return checkBox;
    }
}
