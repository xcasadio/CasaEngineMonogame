using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CasaEngine.Editor.ContentBrowser.Models;
using CasaEngine.Framework.Configuration;

namespace CasaEngine.Editor.Extensibility.Registries;

internal sealed record PluginAssetTypeEntry(string PluginId, AssetTypeContribution Contribution);

/// <summary>The asset types of every plugin: one per extension, apart from those the engine and the editor know.</summary>
internal sealed class PluginAssetTypes
{
    private static readonly HashSet<string> EngineExtensions = typeof(Constants.FileNameExtensions)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(field => field.IsLiteral)
        .Select(field => (string)field.GetRawConstantValue())
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, PluginAssetTypeEntry> _entries = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Raised when a type is added or removed: the items shown in the content browser may change type.</summary>
    public event Action Changed;

    public IReadOnlyCollection<PluginAssetTypeEntry> Entries => _entries.Values;

    public IDisposable Register(string pluginId, AssetTypeContribution assetType)
    {
        ArgumentNullException.ThrowIfNull(assetType);
        ArgumentException.ThrowIfNullOrWhiteSpace(assetType.DisplayName);

        var extension = assetType.Extension;
        if (string.IsNullOrWhiteSpace(extension) || extension.Length < 2 || !string.Equals(Path.GetExtension("asset" + extension), extension, StringComparison.Ordinal))
        {
            throw new ArgumentException($"Plugin '{pluginId}': '{extension}' is not an extension of the form '.name'.", nameof(assetType));
        }

        if (EngineExtensions.Contains(extension) || ContentItem.IsBuiltInExtension(extension))
        {
            throw new InvalidOperationException($"Plugin '{pluginId}' cannot register the extension '{extension}': the editor already uses it.");
        }

        if (_entries.TryGetValue(extension, out var existing))
        {
            throw new InvalidOperationException(
                $"Plugin '{pluginId}' cannot register the extension '{extension}': plugin '{existing.PluginId}' already did.");
        }

        _entries.Add(extension, new PluginAssetTypeEntry(pluginId, assetType));
        Changed?.Invoke();
        return new PluginRegistrationToken(() =>
        {
            _entries.Remove(extension);
            Changed?.Invoke();
        });
    }

    public PluginAssetTypeEntry Find(string extension)
        => extension != null && _entries.TryGetValue(extension, out var entry) ? entry : null;
}
