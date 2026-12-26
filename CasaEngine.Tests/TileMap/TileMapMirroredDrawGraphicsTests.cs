using System.Reflection;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Assets.TileMap;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Tests.UI.Backend;
using CasaEngine.Tests.Video;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;
using Xunit;
using Size = CasaEngine.Core.Math.Size;

namespace CasaEngine.Tests.TileMap;

/// <summary>
/// A tile map mirrored on one axis reverses the winding of its tiles: they are drawn two sided, by the static batches and
/// by the sprite queue. The image of an ordinary map and the culling of the other sprites do not change.
/// </summary>
[Collection(GpuDeviceCollection.Name)]
public sealed class TileMapMirroredDrawGraphicsTests
{
    private const int TilePixelSize = 16;
    private const int MapSize = 2;
    private const int TargetSize = 64;

    [GpuFact]
    public void AMirroredMap_CoversTheSamePixelsAsAnOrdinaryOne()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.Game.GraphicsDevice;
            using var texture = Lime(device);
            using var target = new RenderTarget2D(device, TargetSize, TargetSize, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);

            foreach (var batched in new[] { true, false })
            foreach (var (scaleX, scaleY) in new[] { (1f, 1f), (-1f, 1f), (1f, -1f), (-1f, -1f) })
            {
                var (harness, map) = CreateMap(device, texture);
                map.LocalScale = new Vector3(scaleX, scaleY, 1f);
                var frame = DrawUnderACamera(device, target, harness, map, batched);
                harness.Renderer.Flush(frame);
                device.SetRenderTarget(null);

                // A quarter of the target: 32 pixels on each side.
                Assert.Equal((batched, scaleX, scaleY, 1024), (batched, scaleX, scaleY, CountLime(target)));
            }
        });
    }

    [GpuFact]
    public void AMapUnderAParentMirroredOnZ_AndHalfTurned_IsVisible()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.Game.GraphicsDevice;
            using var texture = Lime(device);
            using var target = new RenderTarget2D(device, TargetSize, TargetSize, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);

            foreach (var batched in new[] { true, false })
            {
                var (harness, map) = CreateMap(device, texture);
                map.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.Pi);
                var parent = new TransformComponent { LocalScale = new Vector3(1f, 1f, -1f) };
                _ = new Entity { RootComponent = parent };
                parent.Owner.AddChild(map.Owner);

                var frame = DrawUnderACamera(device, target, harness, map, batched);
                harness.Renderer.Flush(frame);
                device.SetRenderTarget(null);

                Assert.Equal((batched, 1024), (batched, CountLime(target)));
            }
        });
    }

    [GpuFact]
    public void AnOrdinaryMap_KeepsEveryPixelOfItsImage()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.Game.GraphicsDevice;
            // One colour per texel, so a flipped, shifted or missing tile cannot pass.
            using var texture = new Texture2D(device, TilePixelSize, TilePixelSize);
            var texels = new Color[TilePixelSize * TilePixelSize];
            for (var i = 0; i < texels.Length; i++)
            {
                texels[i] = new Color(i % TilePixelSize * 16, i / TilePixelSize * 16, 128);
            }

            texture.SetData(texels);
            using var target = new RenderTarget2D(device, TargetSize, TargetSize, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);

            // The 32 pixel map in the middle of the 64 pixel target, one world unit per pixel.
            var expected = new Color[TargetSize * TargetSize];
            Array.Fill(expected, Color.Black);
            for (var y = 0; y < MapSize * TilePixelSize; y++)
            {
                for (var x = 0; x < MapSize * TilePixelSize; x++)
                {
                    expected[(y + 16) * TargetSize + x + 16] = texels[y % TilePixelSize * TilePixelSize + x % TilePixelSize];
                }
            }

            foreach (var batched in new[] { true, false })
            {
                var (harness, map) = CreateMap(device, texture);
                var frame = DrawUnderACamera(device, target, harness, map, batched);
                harness.Renderer.Flush(frame);
                device.SetRenderTarget(null);

                var pixels = new Color[TargetSize * TargetSize];
                target.GetData(pixels);
                Assert.Equal(expected, pixels);
            }
        });
    }

    [GpuFact]
    public void TheOtherSprites_KeepTheirCulling_AfterAnOrdinaryOrAMirroredMap()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.Game.GraphicsDevice;
            using var texture = Lime(device);
            using var target = new RenderTarget2D(device, TargetSize, TargetSize, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            var source = new Rectangle(0, 0, TilePixelSize, TilePixelSize);

            foreach (var batched in new[] { true, false })
            foreach (var mirrored in new[] { false, true })
            {
                var (harness, map) = CreateMap(device, texture);
                if (mirrored)
                {
                    // Covers the same square as the ordinary map.
                    map.LocalScale = new Vector3(-1f, 1f, 1f);
                    map.LocalPosition = new Vector3(MapSize * TilePixelSize, 0f, 0f);
                }

                var frame = DrawUnderACamera(device, target, harness, map, batched);
                // Left of the map: a sprite facing the camera above, a mirrored one below, which stays culled.
                harness.Renderer.DrawSprite(texture, source, Point.Zero, new Vector2(-16f, 0f), 0f, Vector2.One,
                    Color.White, 0f, SpriteEffects.None, Rectangle.Empty);
                harness.Renderer.DrawSprite(texture, source, Point.Zero, new Vector2(0f, -16f), 0f, new Vector2(-1f, 1f),
                    Color.White, 0f, SpriteEffects.None, Rectangle.Empty);
                harness.Renderer.Flush(frame);
                device.SetRenderTarget(null);

                var pixels = new Color[TargetSize * TargetSize];
                target.GetData(pixels);
                Assert.Equal((batched, mirrored, 256, 0),
                    (batched, mirrored, CountLimeIn(pixels, 0, 16), CountLimeIn(pixels, 0, 32)));
            }
        });
    }

    private static int CountLimeIn(Color[] pixels, int left, int top)
    {
        var count = 0;
        for (var y = top; y < top + TilePixelSize; y++)
        {
            for (var x = left; x < left + TilePixelSize; x++)
            {
                if (pixels[y * TargetSize + x].G > 200)
                {
                    count++;
                }
            }
        }

        return count;
    }

    [GpuFact]
    public void TheSurface_ShowsAMirroredOrTurnedAwayMap()
    {
        GpuDeviceHost.Instance.Invoke(() =>
        {
            var device = GpuDeviceHost.Instance.Game.GraphicsDevice;
            using var texture = Lime(device);
            using var target = new RenderTarget2D(device, TargetSize, TargetSize, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8);
            var build = typeof(TileMapSurfaceComponent).GetMethod("BuildRenderFrame", BindingFlags.Static | BindingFlags.NonPublic)!;
            var draw = typeof(TileMapComponent).GetMethod("DrawTileMap", BindingFlags.Instance | BindingFlags.NonPublic)!;

            // Signs of the X and Y scales, degrees about Y.
            foreach (var (scaleX, scaleY, aboutY) in new[] { (1f, 1f, 0f), (-1f, 1f, 0f), (1f, -1f, 0f), (1f, 1f, 180f), (1f, 1f, 150f) })
            {
                var (harness, map) = CreateMap(device, texture);
                map.LocalScale = new Vector3(scaleX, scaleY, 1f);
                map.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathHelper.ToRadians(aboutY));
                var frame = (RenderFrame)build.Invoke(null, new object[] { map, TargetSize, TargetSize })!;

                device.SetRenderTarget(target);
                device.Clear(Color.Black);
                harness.World.SetCurrentRenderFrame(frame);
                draw.Invoke(map, new object[] { true });
                harness.Renderer.Flush(frame);
                device.SetRenderTarget(null);

                Assert.Equal((scaleX, scaleY, aboutY, TargetSize * TargetSize), (scaleX, scaleY, aboutY, CountLime(target)));
            }
        });
    }

    // Draws the map under a 2D camera centred on it; what it queued is left to flush.
    private static RenderFrame DrawUnderACamera(GraphicsDevice device, RenderTarget2D target, WorldVideoHarness harness,
        TileMapComponent map, bool batched)
    {
        var camera = new Camera2dComponent();
        camera.CentreOn(Vector3.Transform(new Vector3(16f, -16f, 0f), map.WorldMatrixWithScale));
        _ = new Entity { RootComponent = camera };
        camera.FarPlane = 1000f;
        camera.NearPlane = 1f;
        camera.OnScreenResized(TargetSize, TargetSize);
        var frame = RenderFrameFactory.From(camera, new Rectangle(0, 0, TargetSize, TargetSize));

        device.SetRenderTarget(target);
        device.Clear(Color.Black);
        device.RasterizerState = RasterizerState.CullClockwise;
        harness.World.SetCurrentRenderFrame(batched ? frame : null);
        map.Draw(0f);
        if (batched)
        {
            Assert.Same(RasterizerState.CullClockwise, device.RasterizerState);
        }

        return frame;
    }

    private static Texture2D Lime(GraphicsDevice device)
    {
        var texture = new Texture2D(device, TilePixelSize, TilePixelSize);
        var pixels = new Color[TilePixelSize * TilePixelSize];
        Array.Fill(pixels, Color.Lime);
        texture.SetData(pixels);
        return texture;
    }

    private static int CountLime(RenderTarget2D target)
    {
        var pixels = new Color[TargetSize * TargetSize];
        target.GetData(pixels);
        return pixels.Count(pixel => pixel.G > 200);
    }

    private static (WorldVideoHarness Harness, TileMapComponent Map) CreateMap(GraphicsDevice device, Texture2D texture)
    {
        var harness = new WorldVideoHarness(null, device);
        harness.PrepareRendering(GpuDeviceHost.Instance.Game);

        var data = new TileMapData();
        data.Load(new JObject
        {
            ["id"] = Guid.NewGuid().ToString(),
            ["name"] = "mirrored_map",
            ["map_size"] = new JObject { ["w"] = MapSize, ["h"] = MapSize },
            ["tile_set_asset_id"] = Guid.NewGuid().ToString(),
            ["layers"] = new JArray
            {
                new JObject { ["name"] = "l0", ["z_offset"] = 0f, ["tiles"] = new JArray(1, 1, 1, 1) },
            },
        });
        var tileSet = new TileSetData { TileSize = new Size(TilePixelSize, TilePixelSize) };
        var tileData = new StaticTileData { Id = 1, Location = new Rectangle(0, 0, TilePixelSize, TilePixelSize) };
        tileSet.AddTile(tileData);

        var entity = new Entity();
        typeof(Entity).GetProperty(nameof(Entity.World), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(entity, harness.World);
        var map = new TileMapComponent { ChunkTileSize = MapSize };
        entity.RootComponent = map;
        map.TileMapData = data.CreateWorldWorkingCopy();
        map.TileSetData = tileSet;
        Field<List<TileSetData>>(map, "_tileSets").Add(tileSet);
        Field<List<Texture2D>>(map, "_tileSetTextures").Add(texture);
        typeof(TileMapComponent).GetField("_spriteRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(map, harness.Renderer);

        var tile = new StaticTile(texture, tileData);
        typeof(Tile).GetField("_spriteRendererComponent", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(tile, harness.Renderer);
        var layer = new TileMapLayer(map.TileMapData.Layers[0]);
        for (var i = 0; i < MapSize * MapSize; i++)
        {
            layer.Tiles.Add(tile);
        }

        var layers = (List<TileMapLayer>)typeof(TileMapComponent)
            .GetProperty("Layers", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(map)!;
        layers.Add(layer);
        typeof(TileMapComponent).GetMethod("BuildChunks", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(map, new object[] { layer, 0 });

        return (harness, map);
    }

    private static T Field<T>(TileMapComponent map, string name)
        => (T)typeof(TileMapComponent).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(map)!;
}
