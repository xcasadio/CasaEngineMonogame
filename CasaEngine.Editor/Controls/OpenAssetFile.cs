using System;
using CasaEngine.Framework.Assets;

namespace CasaEngine.Editor.Controls;

/// <summary>
/// The file of an open asset document, followed by the asset id: the content browser can give the asset another path while
/// the document is open (a restore under a free name, a rename) and give the old one to another file.
/// </summary>
internal static class OpenAssetFile
{
    /// <summary>The id of the catalog entry of <paramref name="relativePath"/>, read when the document is loaded.</summary>
    public static Guid CatalogIdOf(string relativePath) => Find(relativePath)?.Id ?? Guid.Empty;

    /// <summary>Puts in <paramref name="relativePath"/> the path the asset has now. False, with a message, when it cannot be
    /// told: the asset left the catalog, or a document outside it whose path another asset has taken.</summary>
    public static bool TryFollow(Guid catalogId, ref string relativePath, out string errorMessage)
    {
        errorMessage = null;
        if (catalogId == Guid.Empty)
        {
            if (Find(relativePath) == null)
            {
                return true;
            }

            errorMessage = $"Cannot use {relativePath}: another asset has this file now. Open the asset again from the Content Browser.";
            return false;
        }

        var assetInfo = AssetCatalog.Get(catalogId);
        if (assetInfo == null)
        {
            errorMessage = $"Cannot use {relativePath}: the asset is no longer in the project. Restore it, then try again.";
            return false;
        }

        relativePath = assetInfo.FileName;
        return true;
    }

    private static AssetInfo Find(string relativePath)
        => AssetCatalog.GetByFileName(relativePath)
           ?? AssetCatalog.GetByFileName(relativePath.Replace('\\', '/'))
           ?? AssetCatalog.GetByFileName(relativePath.Replace('/', '\\'));
}
