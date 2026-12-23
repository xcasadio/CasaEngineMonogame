using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Splines;

namespace CasaEngine.Framework.Assets.Loaders;

/// <summary>
/// Loads a <c>.spline</c> file as a <see cref="SplineAsset"/> (ADR-0391). An invalid file throws an
/// <see cref="InvalidDataException"/> that names the file, the element and the field.
/// </summary>
public sealed class SplineAssetLoader : IAssetLoader
{
    public bool IsFileSupported(string fileName)
        => Path.GetExtension(fileName).Equals(Constants.FileNameExtensions.Spline, StringComparison.OrdinalIgnoreCase);

    public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        => SplineAsset.LoadFromFile(fileName);
}
