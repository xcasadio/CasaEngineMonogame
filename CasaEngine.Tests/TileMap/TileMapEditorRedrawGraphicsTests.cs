using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Editor.Controls;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using MGUI.Core.UI.Containers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Xunit;

namespace CasaEngine.Tests.TileMap;

/// <summary>The tile map editor draws its map again when what it shows changes, not on every frame.</summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class TileMapEditorRedrawGraphicsTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    [GpuFact]
    public void AnAnimatedMap_IsDrawnAgainOnlyWhenAFrameChanges()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.Game.GraphicsDevice;
            using var panel = new TileMapEditorPanel(null, device, null);
            // Only asked whether the content exists: CreateContent needs a whole editor.
            Set(panel, "_root", RuntimeHelpers.GetUninitializedObject(typeof(MGDockPanel)));
            SetOneAnimatedCell(panel, frameMilliseconds: 300);
            var step = new GameTime(TimeSpan.Zero, TimeSpan.FromSeconds(1d / 60d));

            panel.DrawViewport(step);
            var target = (RenderTarget2D)typeof(TileMapEditorPanel).GetField("_renderTarget", Private)!.GetValue(panel)!;
            var marker = new Color[target.Width * target.Height];
            Array.Fill(marker, Color.Magenta);
            var pixel = new Color[1];

            var drawings = 0;
            for (var frame = 0; frame < 60; frame++)
            {
                target.SetData(marker);
                panel.Update(step);
                panel.DrawViewport(step);
                target.GetData(0, new Rectangle(0, 0, 1, 1), pixel, 0, 1);
                drawings += pixel[0] == Color.Magenta ? 0 : 1;
            }

            // A frame of 300 ms changes three times in one second.
            Assert.Equal(3, drawings);
        });
    }

    private static void SetOneAnimatedCell(TileMapEditorPanel panel, int frameMilliseconds)
    {
        var tileData = new AnimatedTileData();
        tileData.Frames.Add(new AnimatedTileFrameData { DurationMilliseconds = frameMilliseconds });
        tileData.Frames.Add(new AnimatedTileFrameData { DurationMilliseconds = frameMilliseconds });

        var cellType = typeof(TileMapEditorPanel).GetNestedType("AnimatedCellState", BindingFlags.NonPublic)!;
        var cell = Activator.CreateInstance(cellType)!;
        cellType.GetProperty("TileData")!.SetValue(cell, tileData);
        cellType.GetProperty("TileSetData")!.SetValue(cell, new TileSetData());
        cellType.GetMethod("Reset")!.Invoke(cell, null);

        var cells = Array.CreateInstance(cellType, 1);
        cells.SetValue(cell, 0);
        Set(panel, "_animatedCells", cells);
    }

    private static void Set(TileMapEditorPanel panel, string field, object value)
        => typeof(TileMapEditorPanel).GetField(field, Private)!.SetValue(panel, value);
}
