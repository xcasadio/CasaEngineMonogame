using CasaEngine.Framework.Assets;
using XnaTextureCube = Microsoft.Xna.Framework.Graphics.TextureCube;

namespace CasaEngine.Framework.Rendering.Environment;

/// <summary>
/// ADR-0630: the cubemaps built from procedural sky and atmosphere settings are kept up to <see cref="Limit"/>, the most
/// recently displayed first. A cube displayed since the last <see cref="Trim"/> is never freed, whatever the limit. The cubes of
/// panorama files are kept, as there are no more of them than files and sizes in the project.
/// </summary>
internal static class GeneratedSkies
{
    public const int Limit = 4;

    /// <summary>Records that the environment is displayed, so that its generated cubes are the last to be freed.</summary>
    public static void MarkDisplayed(AssetContentManager assetContentManager, in ResolvedEnvironmentSettings environment)
    {
        GeneratedAssetHandleCache<XnaTextureCube>.MarkUsed(assetContentManager, environment.BackgroundCubemap);
        GeneratedAssetHandleCache<XnaTextureCube>.MarkUsed(assetContentManager, environment.SpecularEnvironmentCubemap);
    }

    /// <summary>Frees the oldest cubes beyond the limit. Called between two draws; returns how many it freed.</summary>
    public static int Trim(AssetContentManager assetContentManager)
        => GeneratedAssetHandleCache<XnaTextureCube>.Trim(assetContentManager, Limit);
}
