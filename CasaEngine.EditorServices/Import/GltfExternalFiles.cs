using System.Buffers.Binary;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices;

/// <summary>
/// The files a <c>.gltf</c> cites next to itself (buffers and images): which of them stop its import, and the
/// packing of all of them with the <c>.gltf</c> into one <c>.glb</c> (ADR-0517).
/// </summary>
internal static class GltfExternalFiles
{
    /// <summary>
    /// The cited files that cannot be imported: cited by an absolute path, missing or unreadable, a buffer shorter than the
    /// <c>.gltf</c> declares, or the source image of a texture that is not a whole PNG or JPEG. The content of another image is not
    /// checked, and a WebP, KTX2 or DDS source is left to the reader (<see cref="FindUnsupported"/>). Each file is named once. Empty for
    /// another kind of file and for a <c>.gltf</c> that cannot be parsed.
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
            var document = Parse(gltfFilePath);
            string directory = Path.GetDirectoryName(Path.GetFullPath(gltfFilePath))!;
            var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var buffer in Entries(document, "buffers"))
            {
                if (ExternalName(buffer) is { } name)
                {
                    AddOnce(broken, named, name, CheckBuffer(name, directory, (long?)buffer["byteLength"] ?? 0));
                }
            }

            // What the reader takes from a texture is its source; an extension or nothing cites the other images.
            var sources = Entries(document, "textures").Select(texture => (int?)texture["source"]).ToHashSet();
            int index = 0;
            foreach (var image in Entries(document, "images"))
            {
                if (ExternalName(image) is { } name)
                {
                    AddOnce(broken, named, name, sources.Contains(index) ? CheckImage(name, directory) : CheckBuffer(name, directory, 0));
                }

                index++;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException
                                              or ArgumentException or FormatException or InvalidCastException or OverflowException)
        {
            // The reader refuses such a file and logs why.
        }

        return broken;
    }

    /// <summary>
    /// The cited images that are empty or are of no image format, to name them when the reader refuses the file for one of them.
    /// </summary>
    public static List<string> FindNotImages(string gltfFilePath)
    {
        var notImages = new List<string>();
        if (!Path.GetExtension(gltfFilePath).Equals(".gltf", StringComparison.OrdinalIgnoreCase))
        {
            return notImages;
        }

        try
        {
            string directory = Path.GetDirectoryName(Path.GetFullPath(gltfFilePath))!;
            var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var image in Entries(Parse(gltfFilePath), "images"))
            {
                if (ExternalName(image) is not { } name || CheckPath(name, directory, out string path) != null)
                {
                    continue;
                }

                var content = File.ReadAllBytes(path).AsSpan();
                if (content.Length == 0)
                {
                    AddOnce(notImages, named, name, "is empty");
                }
                else if (!content.StartsWith(PngSignature) && content is not [0xFF, 0xD8, ..] && UnsupportedFormat(content) == null)
                {
                    string? other = OtherImageFormat(content, name);
                    AddOnce(notImages, named, name, other == null ? "is not an image" : NotSupported(other));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException
                                              or ArgumentException or FormatException or InvalidCastException or OverflowException)
        {
            // The reader has already logged why it refuses the file.
        }

        return notImages;
    }

    /// <summary>
    /// The cited WebP, KTX2 and DDS images that are the only image of a texture, to say why the reader refused the file.
    /// </summary>
    public static List<string> FindUnsupported(string gltfFilePath)
    {
        var unsupported = new List<string>();
        if (!Path.GetExtension(gltfFilePath).Equals(".gltf", StringComparison.OrdinalIgnoreCase))
        {
            return unsupported;
        }

        try
        {
            var document = Parse(gltfFilePath);
            string directory = Path.GetDirectoryName(Path.GetFullPath(gltfFilePath))!;
            var images = Entries(document, "images").ToList();
            var named = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var texture in Entries(document, "textures"))
            {
                var cited = new[] { (int?)texture["source"] }
                    .Concat((texture["extensions"] as JObject)?.PropertyValues().OfType<JObject>().Select(value => (int?)value["source"])
                        ?? Enumerable.Empty<int?>())
                    .Where(index => index >= 0 && index < images.Count)
                    .Select(index => ExternalName(images[index!.Value]))
                    .ToList();
                if (cited.Count > 0 && cited.All(name => name != null && UnsupportedFormat(name, directory) != null))
                {
                    AddOnce(unsupported, named, cited[0]!, NotSupported(UnsupportedFormat(cited[0]!, directory)!));
                }
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException
                                              or ArgumentException or FormatException or InvalidCastException or OverflowException)
        {
            // The reader has already logged why it refuses the file.
        }

        return unsupported;
    }

    private static string NotSupported(string format) => $"is a {format} image, which is not supported";

    // The image formats that neither glTF nor an extension of it allows. A TGA file starts with no signature.
    private static string? OtherImageFormat(ReadOnlySpan<byte> content, string name)
    {
        if (content.StartsWith("GIF87a"u8) || content.StartsWith("GIF89a"u8))
        {
            return "GIF";
        }

        if (content.StartsWith("BM"u8))
        {
            return "BMP";
        }

        return name.EndsWith(".tga", StringComparison.OrdinalIgnoreCase) ? "TGA" : null;
    }

    private static string? UnsupportedFormat(string name, string directory)
    {
        if (CheckPath(name, directory, out string path) != null)
        {
            return null;
        }

        Span<byte> start = stackalloc byte[12];
        using var stream = File.OpenRead(path);
        int read = stream.ReadAtLeast(start, start.Length, throwOnEndOfStream: false);
        return read == start.Length ? UnsupportedFormat(start) : null;
    }

    private static string? UnsupportedFormat(ReadOnlySpan<byte> content)
    {
        if (content.Length >= 12 && content.StartsWith("RIFF"u8) && content.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return "WebP";
        }

        if (content.StartsWith("DDS "u8))
        {
            return "DDS";
        }

        return content.StartsWith(Ktx2Signature) ? "KTX2" : null;
    }

    private static ReadOnlySpan<byte> Ktx2Signature => [0xAB, (byte)'K', (byte)'T', (byte)'X', (byte)' ', (byte)'2', (byte)'0', 0xBB];

    private static void AddOnce(List<string> broken, HashSet<string> named, string name, string? fault)
    {
        if (fault != null && named.Add(name))
        {
            broken.Add($"'{name}' {fault}");
        }
    }

    private static string? CheckBuffer(string name, string directory, long declared)
    {
        if (CheckPath(name, directory, out string path) is { } fault)
        {
            return fault;
        }

        try
        {
            using var stream = File.OpenRead(path);
            return stream.Length < declared ? $"is truncated ({stream.Length} bytes instead of {declared})" : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "cannot be read";
        }
    }

    // By content, not by extension: the reader takes PNG and JPEG images only.
    private static string? CheckImage(string name, string directory)
    {
        if (CheckPath(name, directory, out string path) is { } fault)
        {
            return fault;
        }

        byte[] content;
        try
        {
            content = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "cannot be read";
        }

        if (content.Length == 0)
        {
            return "is empty";
        }

        if (content.AsSpan().StartsWith(PngSignature))
        {
            return HasPngEnd(content) ? null : "is truncated";
        }

        if (content is [0xFF, 0xD8, ..])
        {
            return HasJpegEnd(content) ? null : "is truncated";
        }

        if (UnsupportedFormat(content) != null)
        {
            return null;
        }

        return OtherImageFormat(content, name) is { } other ? NotSupported(other) : "is not a PNG or JPEG image";
    }

    private static string? CheckPath(string name, string directory, out string path)
    {
        path = string.Empty;
        if (Path.IsPathRooted(name) || name.StartsWith("file:", StringComparison.OrdinalIgnoreCase) || name.Contains("://"))
        {
            return "is not a path relative to the .gltf";
        }

        path = Path.Combine(directory, name);
        return File.Exists(path) ? null : "is missing";
    }

    private static ReadOnlySpan<byte> PngSignature => [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];

    // Each chunk is its length, its type, its data and a checksum; IEND is the last one. Bytes may follow it.
    private static bool HasPngEnd(byte[] content)
    {
        long position = PngSignature.Length;
        while (position + 12 <= content.Length)
        {
            int at = (int)position;
            if (content.AsSpan(at + 4, 4).SequenceEqual("IEND"u8))
            {
                return true;
            }

            position += 12L + BinaryPrimitives.ReadUInt32BigEndian(content.AsSpan(at));
        }

        return false;
    }

    // The end marker is looked for after the first scan: before it, a thumbnail has an end marker of its own. Bytes may follow.
    private static bool HasJpegEnd(byte[] content)
    {
        int position = 2;
        while (position + 4 <= content.Length)
        {
            byte marker = content[position + 1];
            if (content[position] != 0xFF || marker == 0xFF)
            {
                position++;
            }
            else if (marker is 0x01 or >= 0xD0 and <= 0xD7)
            {
                position += 2;
            }
            else
            {
                int next = position + 2 + BinaryPrimitives.ReadUInt16BigEndian(content.AsSpan(position + 2));
                if (marker == 0xDA)
                {
                    return next < content.Length && content.AsSpan(next).IndexOf<byte>([0xFF, 0xD9]) >= 0;
                }

                position = next;
            }
        }

        return false;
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
            image["mimeType"] ??= MimeType(content);
            image["bufferView"] = views.Count;
            image.Remove("uri");
            views.Add(new JObject { ["buffer"] = 0, ["byteOffset"] = start, ["byteLength"] = content.Length });
        }

        Pad(binary, 0);
        document["buffers"] = new JArray(new JObject { ["byteLength"] = binary.Length });
        WriteGlb(glbFilePath, document.ToString(Formatting.None), binary);
    }

    private static string MimeType(byte[] content) => UnsupportedFormat(content) switch
    {
        "WebP" => "image/webp",
        "KTX2" => "image/ktx2",
        "DDS" => "image/vnd-ms.dds",
        _ => content is [0x89, (byte)'P', ..] ? "image/png" : "image/jpeg",
    };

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
}
