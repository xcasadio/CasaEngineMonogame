using System.Globalization;
using CasaEngine.Core.Math;
using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Tests.UI;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;
using Xunit;

namespace CasaEngine.Tests.Editor.Inspector;

/// <summary>
/// The Inspector of a TileMap document shows the map and its selected layer as read-only properties of one <see cref="MGInspector"/>
/// (ADR-0315, plan T1.1, D5); there is nothing to write, so nothing goes to the history.
/// </summary>
[Collection(ProjectEnvironmentCollection.Name)]
public sealed class TileMapInspectorPanelTests
{
    private static (TileMapInspectorPanel Panel, MGElement Content) CreatePanel()
    {
        var (desktop, _) = HeadlessUiTestHarness.NewDesktop();
        var window = new MGWindow(desktop, 0, 0, 480, 640);
        desktop.Windows.Add(window);

        var panel = new TileMapInspectorPanel(window);
        return (panel, panel.CreateContent());
    }

    private static TileMapData CreateMap()
    {
        var map = new TileMapData { Name = "Dungeon", MapSize = new Size(4, 3) };
        map.TileSetDataAssetIds.Add(Guid.NewGuid());
        var layer = new TileMapLayerData { Name = "Ground", zOffset = 1.5f };
        layer.tiles.AddRange(new[] { 0, 1, TileMapLayerData.EmptyTileId, 2 });
        layer.CustomProperties["depth.role"] = "Ground";
        map.Layers.Add(layer);
        return map;
    }

    [Fact]
    public void The_Z_Offset_Is_Written_With_A_Point_Whatever_The_Culture_Of_The_Machine()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
        try
        {
            var (panel, content) = CreatePanel();
            TileMapData map = CreateMap();

            panel.Show(map, map.Layers[0], 0, isLayerVisible: true, nonEmptyTileCount: 3, collisionTileCount: 1);

            MGInspector inspector = InspectorAdoptionAssert.SingleInspector(content);
            Assert.Equal("1.5", InspectorAdoptionAssert.Property<string>(inspector, "layer/zoffset").GetValue());
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Without_A_Map_A_Note_Is_Shown_And_The_Inspector_Is_Empty()
    {
        var (panel, content) = CreatePanel();

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(content);
        Assert.Same(panel.Inspector, inspector);
        Assert.Equal("No TileMap layer selected.", panel.NoteText);
        Assert.Empty(inspector.Tree.Roots);
    }

    [Fact]
    public void The_Map_And_Its_Layer_Are_Read_Only_Properties_Of_An_Inspector_Control()
    {
        var (panel, content) = CreatePanel();
        TileMapData map = CreateMap();

        panel.Show(map, map.Layers[0], 0, isLayerVisible: true, nonEmptyTileCount: 3, collisionTileCount: 1);

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(content);
        InspectorAdoptionAssert.NoHandMadeRowsOutsideTheInspector(content);
        Assert.True(inspector.IsSearchBoxVisible);
        Assert.Equal(new[] { "map", "layer" }, InspectorAdoptionAssert.CategoryIds(inspector));
        Assert.Equal(string.Empty, panel.NoteText);

        Assert.Equal("Dungeon", InspectorAdoptionAssert.Property<string>(inspector, "map/name").GetValue());
        Assert.Equal("4x3", InspectorAdoptionAssert.Property<string>(inspector, "map/mapsize").GetValue());
        Assert.Equal(1, InspectorAdoptionAssert.Property<int>(inspector, "map/tilesets").GetValue());
        Assert.Equal(1, InspectorAdoptionAssert.Property<int>(inspector, "map/layers").GetValue());
        Assert.Equal("Ground", InspectorAdoptionAssert.Property<string>(inspector, "layer/name").GetValue());
        Assert.True(InspectorAdoptionAssert.Property<bool>(inspector, "layer/visible").GetValue());
        Assert.Equal(4, InspectorAdoptionAssert.Property<int>(inspector, "layer/tiles").GetValue());
        Assert.Equal(3, InspectorAdoptionAssert.Property<int>(inspector, "layer/nonempty").GetValue());
        Assert.Equal(1, InspectorAdoptionAssert.Property<int>(inspector, "layer/collisiontiles").GetValue());
        Assert.Equal(1, InspectorAdoptionAssert.Property<int>(inspector, "layer/customproperties").GetValue());

        foreach (string id in new[] { "map/name", "map/mapsize", "layer/name", "layer/zoffset", "layer/tilesources" })
        {
            Assert.True(InspectorAdoptionAssert.Property<string>(inspector, id).IsReadOnly);
        }

        Assert.True(InspectorAdoptionAssert.Property<int>(inspector, "layer/index").IsReadOnly);
        Assert.True(InspectorAdoptionAssert.Property<bool>(inspector, "layer/visible").IsReadOnly);
    }

    [Fact]
    public void Without_A_Selected_Layer_Only_The_Map_Is_Shown_With_A_Note()
    {
        var (panel, content) = CreatePanel();

        panel.Show(CreateMap(), null, 0, false, 0, 0);

        MGInspector inspector = InspectorAdoptionAssert.SingleInspector(content);
        Assert.Equal(new[] { "map" }, InspectorAdoptionAssert.CategoryIds(inspector));
        Assert.Equal("Select a layer in Hierarchy.", panel.NoteText);
    }
}
