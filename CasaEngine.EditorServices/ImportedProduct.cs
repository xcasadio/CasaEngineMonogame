namespace CasaEngine.EditorServices;

/// <summary>
/// One thing a model import produced, or reused: the asset, what it is for, and the name it has in the source. A
/// <see cref="ImportedProductRole.Part"/> names no file of its own: it is the material the import gave to a part.
/// <paramref name="Created"/> is true when the import created the file of the asset; a reimport never writes over the others.
/// </summary>
public sealed record ImportedProduct(Guid AssetId, string Role, string SourceName, bool Created);

/// <summary>The values of <see cref="ImportedProduct.Role"/>, as they are written in <c>ImportSources.json</c>.</summary>
public static class ImportedProductRole
{
    public const string StaticModel = "static_model";
    public const string Model = "model";
    public const string Geometry = "geometry";
    public const string Skeleton = "skeleton";
    public const string Clip = "clip";
    public const string Material = "material";
    public const string Part = "part";
    public const string Image = "image";
    public const string Texture = "texture";
}
