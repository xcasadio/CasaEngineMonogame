using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Animations;

namespace CasaEngine.Framework.Assets.Loaders;

public sealed class TextureFlipbooksAssetLoader : IAssetLoader
{
    public bool IsFileSupported(string fileName)
        => Path.GetExtension(fileName).Equals(Constants.FileNameExtensions.TextureFlipbooks, StringComparison.OrdinalIgnoreCase);

    public object LoadAsset(string fileName, AssetContentManager assetContentManager)
    {
        try
        {
            var asset = new TextureFlipbooksAsset();
            asset.Load(JsonHelper.ParseObject(File.ReadAllText(fileName)));
            return asset;
        }
        catch (Exception exception)
        {
            Logs.WriteException(new Exception($"[TextureFlipbooksAssetLoader] Cannot load texture flipbooks asset '{fileName}'", exception));
            return null;
        }
    }
}
