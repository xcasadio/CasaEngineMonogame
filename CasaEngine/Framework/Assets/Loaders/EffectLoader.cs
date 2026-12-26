using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Assets.Loaders;

/// <summary>
/// Loads an <see cref="Effect"/> asset. A compiled <c>.mgfxc</c> is read as it is. An effect catalogued as its text source
/// <c>.fx</c> (ADR-0297) is never compiled here: its compiled code is read from the derived file the tooling wrote under the
/// project's <c>.cache/effects/</c>, after checking that the sources did not change (<see cref="CompiledEffectCacheFile"/>).
/// </summary>
public class EffectLoader : IAssetLoader
{
    private const string SourceExtension = ".fx";
    private static readonly string[] _extensionSupported = { ".mgfxc", SourceExtension };

    public object LoadAsset(string fileName, AssetContentManager assetContentManager)
    {
        if (string.Equals(Path.GetExtension(fileName), SourceExtension, StringComparison.OrdinalIgnoreCase))
        {
            byte[] byteCode = CompiledEffectCacheFile.ReadByteCode(
                assetContentManager.ProjectRootPath,
                fileName,
                CompiledEffectCacheFile.DesktopGLProfile);
            return new Effect(assetContentManager.GraphicsDevice, byteCode);
        }

        using var fileStream = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var binaryReader = new BinaryReader(fileStream);

        return new Effect(assetContentManager.GraphicsDevice, binaryReader.ReadBytes((int)fileStream.Length));
    }

    public bool IsFileSupported(string fileName)
    {
        return IsEffectFile(fileName);
    }

    public static bool IsEffectFile(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        return _extensionSupported.Any(x => string.Equals(extension, x, StringComparison.InvariantCultureIgnoreCase));
    }
}