using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Scene.Transform;

namespace CasaEngine.Framework.Assets.Loaders;

/// <summary>
/// Loads a <c>.transformtrack</c> file as a <see cref="TransformTrackAsset"/> (ADR-0478). An invalid track throws an
/// <see cref="InvalidDataException"/> that names the file, the channel, the key index and the reason.
/// </summary>
public sealed class TransformTrackAssetLoader : IAssetLoader
{
    public bool IsFileSupported(string fileName)
        => Path.GetExtension(fileName).Equals(Constants.FileNameExtensions.TransformTrack, StringComparison.OrdinalIgnoreCase);

    public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        => TransformTrackAsset.Load(fileName);
}
