using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices;

/// <summary>
/// The files a <c>.gltf</c> cites next to itself (buffers and images): which one stops the reader when it refuses the file, and the
/// packing of all of them with the <c>.gltf</c> into one <c>.glb</c> (ADR-0517).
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

    /// <summary>Whether <paramref name="gltfFilePath"/> is a <c>.gltf</c> with at least one buffer or image in another file.</summary>
    public static bool CitesFiles(string gltfFilePath)
    {
        if (!Path.GetExtension(gltfFilePath).Equals(".gltf", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var document = Parse(gltfFilePath);
        return Entries(document, "buffers").Concat(Entries(document, "images")).Any(entry => ExternalName(entry) != null);
    }

    /// <summary>
    /// Writes the content of a <c>.gltf</c> the reader accepts as one <c>.glb</c>: its buffers and its external images go into the
    /// binary chunk, and the rest of the JSON, extensions and extras included, is written as it was. The source files are only read.
    /// </summary>
    public static void PackIntoGlb(string gltfFilePath, string glbFilePath)
    {
        var document = Parse(gltfFilePath);
        string directory = Path.GetDirectoryName(Path.GetFullPath(gltfFilePath))!;
        using var binary = new MemoryStream();

        var bufferStarts = new List<long>();
        foreach (var buffer in Entries(document, "buffers"))
        {
            bufferStarts.Add(Append(binary, Read(buffer, directory), (int)(long)buffer["byteLength"]!));
        }

        var views = document["bufferViews"] as JArray;
        if (views == null)
        {
            document["bufferViews"] = views = new JArray();
        }

        foreach (var view in views.OfType<JObject>())
        {
            view["byteOffset"] = bufferStarts[(int)view["buffer"]!] + ((long?)view["byteOffset"] ?? 0);
            view["buffer"] = 0;
        }

        // A data uri image is already in the file.
        foreach (var image in Entries(document, "images").Where(image => ExternalName(image) != null))
        {
            byte[] content = Read(image, directory);
            long start = Append(binary, content, content.Length);
            image["mimeType"] ??= content is [0x89, (byte)'P', ..] ? "image/png" : "image/jpeg";
            image["bufferView"] = views.Count;
            image.Remove("uri");
            views.Add(new JObject { ["buffer"] = 0, ["byteOffset"] = start, ["byteLength"] = content.Length });
        }

        Pad(binary, 0);
        document["buffers"] = new JArray(new JObject { ["byteLength"] = binary.Length });
        WriteGlb(glbFilePath, document.ToString(Formatting.None), binary);
    }

    // Dates stay the strings the file holds.
    private static JObject Parse(string gltfFilePath)
    {
        using var reader = new JsonTextReader(File.OpenText(gltfFilePath)) { DateParseHandling = DateParseHandling.None };
        return JObject.Load(reader);
    }

    private static IEnumerable<JObject> Entries(JObject document, string name)
        => (document[name] as JArray)?.OfType<JObject>() ?? Enumerable.Empty<JObject>();

    // The file an entry names; null for a data uri and for an entry without a uri.
    private static string? ExternalName(JObject entry)
    {
        string? uri = (string?)entry["uri"];
        return string.IsNullOrEmpty(uri) || uri.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
            ? null
            : Uri.UnescapeDataString(uri);
    }

    private static byte[] Read(JObject entry, string directory)
    {
        if (ExternalName(entry) is { } name)
        {
            return File.ReadAllBytes(Path.Combine(directory, name));
        }

        string uri = (string)entry["uri"]!;
        return Convert.FromBase64String(uri[(uri.IndexOf(',') + 1)..]);
    }

    // Every block starts on a multiple of four, as the accessors of a buffer expect.
    private static long Append(MemoryStream binary, byte[] content, int length)
    {
        Pad(binary, 0);
        long start = binary.Length;
        binary.Write(content, 0, length);
        return start;
    }

    private static void Pad(MemoryStream stream, byte filler)
    {
        while (stream.Length % 4 != 0)
        {
            stream.WriteByte(filler);
        }
    }

    // The binary glTF container: a header, the JSON chunk padded with spaces, the binary chunk padded with zeros.
    private static void WriteGlb(string glbFilePath, string json, MemoryStream binary)
    {
        using var text = new MemoryStream();
        text.Write(Encoding.UTF8.GetBytes(json));
        Pad(text, (byte)' ');

        using var writer = new BinaryWriter(File.Create(glbFilePath));
        writer.Write(0x46546C67u);
        writer.Write(2u);
        writer.Write((uint)(12 + 8 + text.Length + 8 + binary.Length));
        writer.Write((uint)text.Length);
        writer.Write(0x4E4F534Au);
        writer.Write(text.GetBuffer(), 0, (int)text.Length);
        writer.Write((uint)binary.Length);
        writer.Write(0x004E4942u);
        writer.Write(binary.GetBuffer(), 0, (int)binary.Length);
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
            if (ExternalName(entry) is not { } name)
            {
                continue;
            }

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
