
using CasaEngine.Core.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.TileMap;

public class TileSetData : ObjectBase
{
    private readonly Dictionary<int, TileData> _tileById = new();

    public Guid SpriteSheetAssetId { get; set; }
    public CasaEngine.Core.Math.Size TileSize { get; set; }
    public List<TileData> Tiles { get; } = new();

    public TileData GetTileData(int tileId)
    {
        return _tileById[tileId];
    }

    public bool IsKnownTileId(int tileId)
    {
        return _tileById.ContainsKey(tileId);
    }

    public bool TryGetTileData(int tileId, out TileData tileData)
    {
        return _tileById.TryGetValue(tileId, out tileData);
    }

    public bool TryGetTileSourceRectangle(int tileId, out Rectangle sourceRectangle)
    {
        if (_tileById.TryGetValue(tileId, out var tileData))
        {
            switch (tileData)
            {
                case StaticTileData staticTileData:
                    sourceRectangle = staticTileData.Location;
                    return true;

                case AnimatedTileData animatedTileData:
                    sourceRectangle = animatedTileData.Location;
                    return true;
            }
        }

        sourceRectangle = Rectangle.Empty;
        return false;
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        SpriteSheetAssetId = element["sprite_sheet_asset_id"].GetGuid();
        TileSize = element["tile_size"].GetSize();

        foreach (var tileNode in element["tiles"])
        {
            var type = tileNode["type"].GetEnum<TileType>();
            TileData tileData;
            switch (type)
            {
                case TileType.Static:
                    tileData = new StaticTileData();
                    break;
                case TileType.Animated:
                    tileData = new AnimatedTileData();
                    break;
                case TileType.Auto:
                    tileData = new AutoTileData();
                    break;
                default: throw new Exception($"TileSetData.Load() : TileSetData, tile type {type} not supported");
            }

            try
            {
                tileData.Load((JObject)tileNode);
            }
            catch (InvalidDataException exception)
            {
                throw new InvalidDataException($"Tile set '{Name}', tile {tileData.Id}: {exception.Message}", exception);
            }

            AddTile(tileData);
        }
    }

    public void AddTile(TileData tileData)
    {
        ArgumentNullException.ThrowIfNull(tileData);

        if (!_tileById.TryAdd(tileData.Id, tileData))
        {
            throw new InvalidDataException($"Tile set '{Name}' has two tiles numbered {tileData.Id}.");
        }

        Tiles.Add(tileData);
    }
}