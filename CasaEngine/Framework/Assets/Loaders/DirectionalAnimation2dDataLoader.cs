using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Loaders;

/// <summary>
/// Loads a <c>.directionalAnim2d</c> file as a <see cref="DirectionalAnimation2dData"/>. An invalid set throws an
/// <see cref="InvalidDataException"/> that names the file, the asset and the direction.
/// </summary>
public sealed class DirectionalAnimation2dDataLoader : IAssetLoader
{
    public bool IsFileSupported(string fileName)
        => Path.GetExtension(fileName).Equals(Constants.FileNameExtensions.DirectionalAnimation2d, StringComparison.OrdinalIgnoreCase);

    public object LoadAsset(string fileName, AssetContentManager assetContentManager)
    {
        var data = new DirectionalAnimation2dData();
        try
        {
            data.Load(JObject.Parse(File.ReadAllText(fileName)));
        }
        catch (Exception exception) when (exception is InvalidDataException or JsonException)
        {
            throw new InvalidDataException($"Cannot load '{fileName}': {exception.Message}", exception);
        }

        var errors = new List<string>();
        data.CollectErrors(id => IsAnimation(assetContentManager.FindAssetInfo(id)), errors);
        if (errors.Count > 0)
        {
            throw new InvalidDataException($"Cannot load '{fileName}': {string.Join(" ", errors)}");
        }

        return data;
    }

    /// <summary>True for the catalog entry of a <c>.anim2d</c> asset.</summary>
    public static bool IsAnimation(AssetInfo assetInfo)
        => assetInfo != null
           && Path.GetExtension(assetInfo.FileName).Equals(Constants.FileNameExtensions.Animation2d, StringComparison.OrdinalIgnoreCase);
}
