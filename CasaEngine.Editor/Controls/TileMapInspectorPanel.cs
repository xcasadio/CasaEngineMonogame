using System.Globalization;
using CasaEngine.Editor.Inspector;
using CasaEngine.Editor.Styling;
using CasaEngine.Framework.Assets.TileMap;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MonoGame.Extended;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The Inspector content of a TileMap document: the map and its selected layer as read-only properties of an
/// <see cref="MGInspector"/> (ADR-0315, D1 and D5). Nothing is edited from here, so nothing is written to the history.
/// </summary>
internal sealed class TileMapInspectorPanel
{
    /// <summary>Key of the Inspector in <see cref="EditorInspectorSettings"/>: its folded groups and label column width.</summary>
    internal const string InspectorSettingsKey = "tilemap";

    private readonly MGWindow _window;
    private MGDockPanel _root;
    private MGTextBlock _noteText;
    private MGInspector _inspector;
    private TileMapEditorPanel _editorPanel;

    public TileMapInspectorPanel(MGWindow window)
    {
        _window = window;
    }

    /// <summary>The inspector control of the panel, created by <see cref="CreateContent"/>. For tests.</summary>
    internal MGInspector Inspector => _inspector;

    /// <summary>The note shown above the inspector while there is no map or no selected layer. For tests.</summary>
    internal string NoteText => _noteText?.Text ?? string.Empty;

    public MGElement CreateContent()
    {
        if (_root != null)
        {
            return _root;
        }

        _noteText = new MGTextBlock(_window, string.Empty)
        {
            Margin = new Thickness(8, 6, 8, 4),
            Opacity = EditorThemePalette.SecondaryTextOpacity,
            WrapText = true,
        };
        _inspector = new MGInspector(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            IsSearchBoxVisible = true,
            EditorRegistry = EditorInspectorOptions.CreateEditorRegistry(),
            Margin = new Thickness(6, 0, 6, 6),
        };
        DocumentInspectorSettings.RememberLabelColumnWidth(_inspector, InspectorSettingsKey);

        _root = new MGDockPanel(_window)
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        _root.TryAddChild(_noteText, Dock.Top);
        _root.TryAddChild(_inspector, Dock.Top);
        RefreshContent();
        return _root;
    }

    public void SetEditorPanel(TileMapEditorPanel editorPanel)
    {
        if (ReferenceEquals(_editorPanel, editorPanel))
        {
            RefreshContent();
            return;
        }

        if (_editorPanel != null)
        {
            _editorPanel.LayersChanged -= OnLayersChanged;
            _editorPanel.SelectedLayerChanged -= OnSelectedLayerChanged;
        }

        _editorPanel = editorPanel;
        if (_editorPanel != null)
        {
            _editorPanel.LayersChanged += OnLayersChanged;
            _editorPanel.SelectedLayerChanged += OnSelectedLayerChanged;
        }

        RefreshContent();
    }

    private void OnLayersChanged()
    {
        RefreshContent();
    }

    private void OnSelectedLayerChanged(int layerIndex)
    {
        RefreshContent();
    }

    private void RefreshContent()
    {
        if (_root == null)
        {
            return;
        }

        TileMapData tileMapData = _editorPanel?.LoadedTileMap;
        TileMapLayerData selectedLayer = _editorPanel?.SelectedLayer;
        if (tileMapData == null || selectedLayer == null || _editorPanel == null)
        {
            Show(tileMapData, null, 0, false, 0, 0);
            return;
        }

        int layerIndex = _editorPanel.SelectedLayerIndex;
        Show(
            tileMapData,
            selectedLayer,
            layerIndex,
            _editorPanel.IsLayerVisible(layerIndex),
            _editorPanel.CountNonEmptyTiles(layerIndex),
            _editorPanel.CountCollisionTiles(layerIndex));
    }

    /// <summary>Shows a map and its selected layer; the counts are those of the layer, read once here (the content is rebuilt when the
    /// layers change). Without a map, or without a layer, a note says what to do.</summary>
    internal void Show(TileMapData tileMapData, TileMapLayerData selectedLayer, int layerIndex, bool isLayerVisible, int nonEmptyTileCount, int collisionTileCount)
    {
        if (_root == null)
        {
            return;
        }

        if (tileMapData == null)
        {
            _noteText.Text = "No TileMap layer selected.";
            _inspector.Tree = InspectorTree.Empty;
            return;
        }

        _noteText.Text = selectedLayer == null ? "Select a layer in Hierarchy." : string.Empty;

        var builder = new InspectorBuilder();
        var map = builder.Category("map", "Tile map");
        AddText(map, "name", "Name", tileMapData.Name ?? string.Empty);
        AddText(map, "mapsize", "Map size", $"{tileMapData.MapSize.Width}x{tileMapData.MapSize.Height}");
        AddNumber(map, "tilesets", "Tilesets", tileMapData.TileSetDataAssetIds.Count);
        AddNumber(map, "layers", "Layers", tileMapData.Layers.Count);

        if (selectedLayer != null)
        {
            var layer = builder.Category("layer", "Selected Layer");
            AddText(layer, "name", "Name", string.IsNullOrWhiteSpace(selectedLayer.Name) ? $"Layer {layerIndex}" : selectedLayer.Name!);
            AddNumber(layer, "index", "Index", layerIndex);
            layer.Property("visible", new InspectorProperty<bool>(() => isLayerVisible), "Visible");
            AddText(layer, "zoffset", "Z offset", selectedLayer.zOffset.ToString("0.###", CultureInfo.InvariantCulture));
            AddNumber(layer, "tiles", "Tiles", selectedLayer.tiles.Count);
            AddNumber(layer, "nonempty", "Non-empty", nonEmptyTileCount);
            AddNumber(layer, "collisiontiles", "Collision tiles", collisionTileCount);
            AddText(layer, "tilesources", "Tile sources", selectedLayer.HasNonDefaultTileSources() ? "Multi-tileset" : "Default tileset");
            AddNumber(layer, "customproperties", "Custom properties", selectedLayer.CustomProperties.Count);
        }

        DocumentInspectorSettings.Attach(_inspector, InspectorSettingsKey);
        _inspector.Tree = builder.Build();
    }

    private static void AddText(InspectorNodeBuilder category, string name, string label, string value)
        => category.Property(name, new InspectorProperty<string>(() => value), label);

    private static void AddNumber(InspectorNodeBuilder category, string name, string label, int value)
        => category.Property(name, new InspectorProperty<int>(() => value), label);
}
