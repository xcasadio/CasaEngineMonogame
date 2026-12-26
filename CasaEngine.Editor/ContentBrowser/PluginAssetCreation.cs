using System;
using System.IO;
using CasaEngine.Core.Logging;
using CasaEngine.Editor.Extensibility;
using CasaEngine.Editor.Extensibility.Registries;

namespace CasaEngine.Editor.ContentBrowser;

/// <summary>Creates the assets of the plugins from a folder of the content browser.</summary>
internal static class PluginAssetCreation
{
    public static string GetLabel(AssetTypeContribution assetType)
        => string.IsNullOrWhiteSpace(assetType.CreateLabel) ? $"New {assetType.DisplayName}" : assetType.CreateLabel;

    /// <summary>
    /// False, with a message for the author, when the plugin failed or announced a file that does not exist.
    /// <paramref name="createdPath"/> is null when the plugin created nothing.
    /// </summary>
    public static bool TryCreate(PluginAssetTypeEntry entry, string folderPath, out string createdPath, out string error)
    {
        createdPath = null;
        error = null;
        try
        {
            var path = entry.Contribution.CreateAsset(folderPath);
            if (string.IsNullOrWhiteSpace(path))
            {
                return true;
            }

            path = Path.GetFullPath(path, folderPath);
            if (File.Exists(path))
            {
                createdPath = path;
                return true;
            }

            error = $"Plugin '{entry.PluginId}' did not create '{path}'.";
            Logs.WriteError(error);
        }
        catch (Exception exception)
        {
            error = $"Plugin '{entry.PluginId}' could not create the asset: {exception.Message}";
            Logs.WriteError($"{error}{Environment.NewLine}{exception}");
        }

        return false;
    }
}
