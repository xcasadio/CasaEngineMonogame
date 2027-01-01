using CasaEngine.Core.Serialization;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Publishing;

/// <summary>
/// What a publication wrote, recorded in its <c>publication.json</c>, and the only things a later one removes (ADR-0602):
/// each entry with the hash of what it held. Entries are relative to the folder, with <c>/</c>; a folder ends with
/// <c>/</c> and has no hash. Links are never followed.
/// </summary>
internal static class PublicationFolder
{
    public const string MarkerFileName = "publication.json";

    private const int FormatVersion = 3;
    private const int NamedAtMost = 10;

    public static void WriteMarker(string folder, string gameName)
    {
        var files = new JObject();
        foreach (var entry in ListEntries(folder))
        {
            files[entry] = Hash(folder, entry);
        }

        var marker = new JObject
        {
            ["Name"] = gameName, ["FormatVersion"] = FormatVersion, ["Files"] = files,
        };
        File.WriteAllText(Path.Combine(folder, MarkerFileName), marker.ToString(Formatting.Indented));
    }

    /// <summary>Every entry of <paramref name="folder"/> but the marker, in a stable order.</summary>
    private static IReadOnlyList<string> ListEntries(string folder) =>
        Walk(folder).Where(entry => entry != MarkerFileName).Order(StringComparer.Ordinal).ToList();

    /// <summary>The entries the publication of <paramref name="gameName"/> in <paramref name="output"/> wrote.</summary>
    /// <returns>Nothing when the folder is absent or empty.</returns>
    /// <exception cref="PublishException">The folder holds anything a publication of this game did not write.</exception>
    public static IReadOnlyDictionary<string, string> ReadReplaceable(string output, string gameName)
    {
        ThrowIfLink(output);
        if (!Directory.Exists(output) || !Directory.EnumerateFileSystemEntries(output).Any())
        {
            return new Dictionary<string, string>();
        }

        var marker = Path.Combine(output, MarkerFileName);
        var written = ReadMarker(marker, gameName)
            ?? throw new PublishException(ReadOtherFormat(marker, gameName) is { } other
                ? $"The output folder is a publication of '{gameName}' written in another format (version {other}; this tool writes {FormatVersion}): it is not replaced. Empty it, or choose another folder: {output}"
                : $"The output folder is not empty and is not a publication of '{gameName}' made by this tool: {output}");

        var unknown = Walk(output)
            .Where(entry => entry != MarkerFileName && !written.ContainsKey(entry))
            .Order(StringComparer.Ordinal)
            .ToList();
        // A folder that is not known is named once, not with everything it holds.
        var roots = unknown
            .Where(entry => !unknown.Any(folder => folder != entry && folder.EndsWith('/') && entry.StartsWith(folder, StringComparison.Ordinal)))
            .ToList();
        if (roots.Count > 0)
        {
            var more = roots.Count > NamedAtMost ? $" (and {roots.Count - NamedAtMost} more)" : string.Empty;
            throw new PublishException(
                $"The output folder holds what the previous publication did not write; move it first: {string.Join(", ", roots.Take(NamedAtMost))}{more}. Folder: {output}");
        }

        var changed = Walk(output)
            .Where(entry => entry != MarkerFileName && Hash(output, entry) != written[entry])
            .Order(StringComparer.Ordinal)
            .ToList();
        if (changed.Count > 0)
        {
            var more = changed.Count > NamedAtMost ? $" (and {changed.Count - NamedAtMost} more)" : string.Empty;
            throw new PublishException(
                $"The output folder holds files changed since they were published; move them first: {string.Join(", ", changed.Take(NamedAtMost))}{more}. Folder: {output}");
        }

        return written;
    }

    /// <exception cref="PublishException"><paramref name="folder"/> is a junction or a symbolic link.</exception>
    public static void ThrowIfLink(string folder)
    {
        if (new DirectoryInfo(folder).LinkTarget != null)
        {
            throw new PublishException($"'{folder}' is a link: the publication does not write through it.");
        }
    }

    /// <summary>
    /// Removes from <paramref name="folder"/> the entries a publication wrote, and the folder if nothing else is left.
    /// A folder that still holds something stays.
    /// </summary>
    /// <returns>True when the folder is gone.</returns>
    public static bool Remove(string folder, IReadOnlyDictionary<string, string> written)
    {
        try
        {
            ThrowIfLink(folder);
            // Deepest first, so a folder is emptied before it is looked at.
            foreach (var entry in Walk(folder).OrderByDescending(entry => entry.Length).ToList())
            {
                // What was added or changed in the meantime stays.
                if (entry != MarkerFileName && (!written.TryGetValue(entry, out var hash) || Hash(folder, entry) != hash))
                {
                    continue;
                }

                var path = Path.Combine(folder, entry);
                if (!entry.EndsWith('/'))
                {
                    File.Delete(path);
                }
                else if (!Directory.EnumerateFileSystemEntries(path).Any())
                {
                    Directory.Delete(path);
                }
            }

            if (Directory.EnumerateFileSystemEntries(folder).Any())
            {
                return false;
            }

            Directory.Delete(folder);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or PublishException)
        {
            return false;
        }
    }

    // The version of a marker this tool wrote for the same game in another format, or null.
    private static string? ReadOtherFormat(string path, string gameName)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        JObject marker;
        try
        {
            marker = JsonHelper.ParseObject(File.ReadAllText(path));
        }
        catch (JsonException)
        {
            return null;
        }

        return marker["Name"] is { Type: JTokenType.String } name && (string)name! == gameName
               && marker["FormatVersion"] is { Type: JTokenType.Integer } version
               && version.ToString(Formatting.None) != FormatVersion.ToString()
               && marker["Files"] is JArray or JObject
            ? version.ToString(Formatting.None)
            : null;
    }

    private static Dictionary<string, string>? ReadMarker(string path, string gameName)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        JObject marker;
        try
        {
            marker = JsonHelper.ParseObject(File.ReadAllText(path));
        }
        catch (JsonException)
        {
            return null;
        }

        if (marker.Count != 3
            || marker["Name"] is not { Type: JTokenType.String } name || (string)name! != gameName
            || marker["FormatVersion"] is not { Type: JTokenType.Integer } version || version.ToString(Formatting.None) != FormatVersion.ToString()
            || marker["Files"] is not JObject files || files.Properties().Any(file => file.Value.Type != JTokenType.String))
        {
            return null;
        }

        return files.Properties().ToDictionary(file => file.Name, file => (string)file.Value!, StringComparer.Ordinal);
    }

    // Empty for a folder.
    private static string Hash(string folder, string entry)
    {
        if (entry.EndsWith('/'))
        {
            return string.Empty;
        }

        using var stream = File.OpenRead(Path.Combine(folder, entry));
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static IEnumerable<string> Walk(string folder)
    {
        var pending = new Stack<string>();
        pending.Push(string.Empty);
        while (pending.Count > 0)
        {
            var relative = pending.Pop();
            foreach (var entry in new DirectoryInfo(Path.Combine(folder, relative)).EnumerateFileSystemInfos())
            {
                if (entry.LinkTarget != null)
                {
                    throw new PublishException($"'{entry.FullName}' is a link: the publication does not go through it.");
                }

                var path = relative + entry.Name;
                if (entry is DirectoryInfo)
                {
                    pending.Push(path + "/");
                    yield return path + "/";
                }
                else
                {
                    yield return path;
                }
            }
        }
    }
}
