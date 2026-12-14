using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Scene.Cameras;

namespace CasaEngine.Framework.Assets.Loaders;

/// <summary>
/// Loads a <c>.cameratrack</c> file as a <see cref="CameraTrackAsset"/> (ADR-0266). An invalid track throws an
/// <see cref="InvalidDataException"/> that names the file, the key index and the field.
/// </summary>
public sealed class CameraTrackAssetLoader : IAssetLoader
{
    public bool IsFileSupported(string fileName)
        => Path.GetExtension(fileName).Equals(Constants.FileNameExtensions.CameraTrack, StringComparison.OrdinalIgnoreCase);

    public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        => CameraTrackAsset.Load(fileName);
}
