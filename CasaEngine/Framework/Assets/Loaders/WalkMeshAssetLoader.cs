using CasaEngine.Framework.Configuration;
using CasaEngine.Framework.Scene.WalkMeshes;

namespace CasaEngine.Framework.Assets.Loaders;

/// <summary>
/// Loads a <c>.walkmesh</c> file as a <see cref="WalkMeshAsset"/>. An invalid mesh throws an
/// <see cref="InvalidDataException"/> that names the file, the triangle, segment or point index and the field.
/// </summary>
public sealed class WalkMeshAssetLoader : IAssetLoader
{
    public bool IsFileSupported(string fileName)
        => Path.GetExtension(fileName).Equals(Constants.FileNameExtensions.WalkMesh, StringComparison.OrdinalIgnoreCase);

    public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        => WalkMeshAsset.Load(fileName);
}
