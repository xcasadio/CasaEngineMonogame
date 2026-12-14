using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Configuration;

namespace CasaEngine.Framework.Assets.Loaders;

/// <summary>
/// Loads a <c>.collisionMesh</c> file as a <see cref="CollisionTriangleMesh"/> (ADR-0166). An invalid
/// file throws an <see cref="InvalidDataException"/> naming the file and the field.
/// </summary>
public sealed class CollisionTriangleMeshLoader : IAssetLoader
{
    public object LoadAsset(string fileName, AssetContentManager assetContentManager)
        => CollisionTriangleMeshFormat.Load(fileName);

    public bool IsFileSupported(string fileName)
        => Path.GetExtension(fileName).Equals(Constants.FileNameExtensions.CollisionMesh, StringComparison.OrdinalIgnoreCase);
}
