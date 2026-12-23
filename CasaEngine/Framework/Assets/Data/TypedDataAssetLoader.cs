namespace CasaEngine.Framework.Assets.Data;

internal sealed class TypedDataAssetLoader : IAssetLoader
{
    public bool IsFileSupported(string fileName) => AssetInfo.InferAssetType(fileName) == TypedDataAsset.AssetType;

    public object LoadAsset(string fileName, AssetContentManager assetContentManager)
    {
        try
        {
            var document = TypedDataJson.ParseObject(File.ReadAllText(fileName));
            return assetContentManager.TypedDataSchemas.ReadDocument(document);
        }
        catch (Exception ex) when (ex is System.Text.Json.JsonException or InvalidDataException)
        {
            throw new InvalidDataException($"Cannot load typed data asset '{fileName}': {ex.Message}", ex);
        }
    }
}
