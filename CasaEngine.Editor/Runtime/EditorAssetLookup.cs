using System;
using System.IO;
using CasaEngine.EditorServices;
using CasaEngine.Framework.Assets;

namespace CasaEngine.Editor.Runtime;

/// <summary>Finds the catalog asset of a file of the project, for what the panels receive from the content browser.</summary>
internal static class EditorAssetLookup
{
    private const string ContentFolder = "Content\\";

    /// <summary>False when there is no project, or when <paramref name="fullPath"/> is outside it.</summary>
    public static bool TryGetProjectRelativePath(string fullPath, out string relativePath)
    {
        relativePath = string.Empty;

        string projectPath = EngineEnvironment.ResolveProjectPath(EngineEnvironment.ProjectPath);
        if (string.IsNullOrWhiteSpace(projectPath))
        {
            return false;
        }

        string normalizedProjectPath = Path.GetFullPath(projectPath);
        string normalizedFullPath = Path.GetFullPath(fullPath);
        string projectRootWithSeparator = normalizedProjectPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        if (!normalizedFullPath.StartsWith(projectRootWithSeparator, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(normalizedFullPath, normalizedProjectPath, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        relativePath = Path.GetRelativePath(normalizedProjectPath, normalizedFullPath);
        return !string.IsNullOrWhiteSpace(relativePath);
    }

    /// <param name="alsoWithoutContentFolder">Also looks for a path under <c>Content\</c> without that folder.</param>
    public static AssetInfo FindByRelativePath(string relativePath, bool alsoWithoutContentFolder = false)
    {
        AssetInfo assetInfo = FindByFileName(relativePath);

        if (assetInfo == null && alsoWithoutContentFolder && relativePath.StartsWith(ContentFolder, StringComparison.OrdinalIgnoreCase))
        {
            assetInfo = FindByFileName(relativePath.Substring(ContentFolder.Length));
        }

        if (assetInfo == null)
        {
            string normalizedRelativePath = Normalize(relativePath);
            foreach (var candidate in AssetCatalog.AssetInfos)
            {
                if (string.Equals(Normalize(candidate.FileName), normalizedRelativePath, StringComparison.OrdinalIgnoreCase))
                {
                    return candidate;
                }
            }
        }

        return assetInfo;
    }

    private static AssetInfo FindByFileName(string relativePath)
        => AssetCatalog.GetByFileName(relativePath)
           ?? AssetCatalog.GetByFileName(relativePath.Replace(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

    private static string Normalize(string path)
        => path.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
            .TrimStart(Path.DirectorySeparatorChar);
}
