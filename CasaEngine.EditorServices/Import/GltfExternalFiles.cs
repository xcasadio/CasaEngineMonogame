using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices;

/// <summary>
/// The files a <c>.gltf</c> cites next to itself (buffers and images), to say which one stops the reader when it refuses the file.
/// </summary>
internal static class GltfExternalFiles
{
    /// <summary>
    /// The cited files that are missing, and the buffers shorter than the <c>.gltf</c> declares. Empty for another kind of file and
    /// for a <c>.gltf</c> that cannot be parsed.
    /// </summary>
    public static List<string> FindBroken(string gltfFilePath)
    {
        var broken = new List<string>();
        if (!Path.GetExtension(gltfFilePath).Equals(".gltf", StringComparison.OrdinalIgnoreCase))
        {
            return broken;
        }

        try
        {
            var document = JObject.Parse(File.ReadAllText(gltfFilePath));
            string directory = Path.GetDirectoryName(Path.GetFullPath(gltfFilePath))!;
            AddBroken(document["buffers"] as JArray, directory, broken);
            AddBroken(document["images"] as JArray, directory, broken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException
                                              or ArgumentException or FormatException or InvalidCastException or OverflowException)
        {
            // The reader has already logged why it refuses the file.
        }

        return broken;
    }

    // An entry without a uri is in the file or in a buffer view; a data uri is in the file.
    private static void AddBroken(JArray? entries, string directory, List<string> broken)
    {
        if (entries == null)
        {
            return;
        }

        foreach (var entry in entries.OfType<JObject>())
        {
            string? uri = (string?)entry["uri"];
            if (string.IsNullOrEmpty(uri) || uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string name = Uri.UnescapeDataString(uri);
            var file = new FileInfo(Path.Combine(directory, name));
            if (!file.Exists)
            {
                broken.Add($"'{name}' is missing");
                continue;
            }

            // Only a buffer declares a length.
            long declared = (long?)entry["byteLength"] ?? 0;
            if (file.Length < declared)
            {
                broken.Add($"'{name}' is truncated ({file.Length} bytes instead of {declared})");
            }
        }
    }
}
