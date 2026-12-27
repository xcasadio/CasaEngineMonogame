using CasaEngine.Core.Serialization;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Effects;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Loaders;

public sealed class VisualEffectAssetLoader : IAssetLoader
{
    public bool IsFileSupported(string fileName)
        => Path.GetExtension(fileName).Equals(Constants.FileNameExtensions.VisualEffect, StringComparison.OrdinalIgnoreCase);

    public object LoadAsset(string fileName, AssetContentManager assetContentManager)
    {
        try
        {
            var jsonDocument = JsonHelper.ParseObject(File.ReadAllText(fileName));
            var asset = new VisualEffectAsset();
            asset.Load(jsonDocument);
            return asset;
        }
        catch (Exception exception)
        {
            Logs.WriteException(new Exception($"[VisualEffectAssetLoader] Cannot load visual effect asset '{fileName}'", exception));
            return null;
        }
    }
}
