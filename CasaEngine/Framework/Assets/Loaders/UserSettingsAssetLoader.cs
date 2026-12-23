using CasaEngine.Framework.UserSettings;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Loaders;

/// <summary>
/// Loads a <c>.userSettings</c> declaration (ADR-0396). Unlike the generic loader it does not turn a refused file into a
/// null: the declaration is the developer's, and the game stops at startup with the reason.
/// </summary>
public sealed class UserSettingsAssetLoader : IAssetLoader
{
    public bool IsFileSupported(string fileName)
        => Path.GetExtension(fileName).Equals(Constants.FileNameExtensions.UserSettings, StringComparison.OrdinalIgnoreCase);

    public object LoadAsset(string fileName, AssetContentManager assetContentManager)
    {
        try
        {
            var asset = new UserSettingsAsset();
            asset.Load(JObject.Parse(File.ReadAllText(fileName)));
            return asset;
        }
        // ArgumentException and FormatException: an id or a name that is absent or malformed.
        catch (Exception exception) when (exception is JsonException or InvalidDataException or ArgumentException or FormatException)
        {
            throw new InvalidDataException($"Cannot load the user settings asset '{fileName}': {exception.Message}", exception);
        }
    }
}
