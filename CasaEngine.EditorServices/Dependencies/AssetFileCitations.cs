using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text;

namespace CasaEngine.EditorServices.Dependencies;

/// <summary>
/// What one file says that may cite an asset: the ids written in it and its quoted texts. It does not depend on the
/// catalogue, so it stays good as long as the file does not change.
/// </summary>
internal sealed record AssetFileCitations(Guid[] Ids, string[] Texts)
{
    private const int LongestText = 512;
    private const int SniffedBytes = 8000;
    private const uint GlbMagic = 0x46546C67;
    private const uint GlbJsonChunk = 0x4E4F534A;

    public static readonly AssetFileCitations None = new([], []);

    /// <exception cref="IOException">The file cannot be read, or is not what its extension says.</exception>
    public static AssetFileCitations ReadFile(string path)
    {
        switch (AssetFileFormats.Of(path))
        {
            case AssetFileFormat.Binary:
                return None;
            case AssetFileFormat.Glb:
                return ReadText(ReadGlbJson(path));
            case AssetFileFormat.Unknown when IsBinary(path):
                return None;
            default:
                return ReadText(File.ReadAllText(path), path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>The strings written in the code of an assembly, which is not loaded.</summary>
    /// <exception cref="IOException">The assembly cannot be read.</exception>
    public static AssetFileCitations ReadAssembly(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            var metadata = pe.GetMetadataReader();
            var ids = new HashSet<Guid>();
            var texts = new HashSet<string>(StringComparer.Ordinal);
            var handle = MetadataTokens.UserStringHandle(0);
            while (!(handle = metadata.GetNextHandle(handle)).IsNil)
            {
                var text = metadata.GetUserString(handle);
                AddIds(text, ids);
                if (text.Length is > 0 and <= LongestText)
                {
                    texts.Add(Normalize(text));
                }
            }

            return new AssetFileCitations([.. ids], [.. texts]);
        }
        catch (Exception exception) when (exception is BadImageFormatException or InvalidOperationException)
        {
            throw new IOException($"'{path}' is not a .NET assembly: {exception.Message}", exception);
        }
    }

    /// <summary>A path or a name as the index compares it: <c>/</c> only, none doubled.</summary>
    public static string Normalize(string text)
    {
        text = text.Replace('\\', '/');
        while (text.Contains("//", StringComparison.Ordinal))
        {
            text = text.Replace("//", "/", StringComparison.Ordinal);
        }

        return text.StartsWith("./", StringComparison.Ordinal) ? text[2..] : text;
    }

    private static AssetFileCitations ReadText(string content, bool xml = false)
    {
        var ids = new HashSet<Guid>();
        var texts = new HashSet<string>(StringComparer.Ordinal);
        AddIds(content, ids);
        AddQuoted(content, '"', xml, texts);
        AddQuoted(content, '\'', xml, texts);
        return new AssetFileCitations([.. ids], [.. texts]);
    }

    // The D form, 8-4-4-4-12, found from its first dash.
    private static void AddIds(string content, HashSet<Guid> ids)
    {
        for (var dash = content.IndexOf('-'); dash >= 0; dash = content.IndexOf('-', dash + 1))
        {
            var start = dash - 8;
            if (start >= 0 && start + 36 <= content.Length && content[start + 13] == '-' && content[start + 18] == '-'
                && content[start + 23] == '-' && Guid.TryParseExact(content.AsSpan(start, 36), "D", out var id))
            {
                ids.Add(id);
                dash = start + 35;
            }
        }
    }

    // A text between two quotes of one line. A quote with a backslash before it does not close.
    private static void AddQuoted(string content, char quote, bool xml, HashSet<string> texts)
    {
        var open = content.IndexOf(quote);
        while (open >= 0)
        {
            var close = open + 1;
            while (close < content.Length && content[close] != quote && content[close] != '\n')
            {
                close += content[close] == '\\' && close + 1 < content.Length && content[close + 1] != '\n' ? 2 : 1;
            }

            if (close >= content.Length || content[close] != quote)
            {
                open = content.IndexOf(quote, open + 1);
                continue;
            }

            var length = close - open - 1;
            if (length is > 0 and <= LongestText)
            {
                var text = content.Substring(open + 1, length);
                texts.Add(Normalize(text));
                // The same text as a JSON or C# literal means it; a Windows path written as it is keeps the first form.
                if (text.Contains('\\'))
                {
                    texts.Add(Normalize(Unescape(text)));
                }

                // The same text as XML means it, once the quotes are found: &quot; does not close one.
                if (xml && text.Contains('&'))
                {
                    texts.Add(Normalize(WebUtility.HtmlDecode(text)));
                }
            }

            open = content.IndexOf(quote, close + 1);
        }
    }

    private static string Unescape(string text)
    {
        var result = new StringBuilder(text.Length);
        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (character == '\\' && index + 1 < text.Length)
            {
                var next = text[index + 1];
                if (next == 'u' && index + 5 < text.Length
                    && ushort.TryParse(text.AsSpan(index + 2, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code))
                {
                    result.Append((char)code);
                    index += 5;
                    continue;
                }

                if (next is '\\' or '/' or '"' or '\'')
                {
                    result.Append(next);
                    index++;
                    continue;
                }
            }

            result.Append(character);
        }

        return result.ToString();
    }

    private static bool IsBinary(string path)
    {
        using var stream = File.OpenRead(path);
        Span<byte> head = stackalloc byte[SniffedBytes];
        head = head[..stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false)];
        // UTF-16 text is full of zeros and starts with its mark.
        var utf16 = head.Length >= 2 && (head[0] == 0xFF && head[1] == 0xFE || head[0] == 0xFE && head[1] == 0xFF);
        return !utf16 && head.Contains((byte)0);
    }

    private static string ReadGlbJson(string path)
    {
        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[20];
        stream.ReadExactly(header);
        var length = BinaryPrimitives.ReadUInt32LittleEndian(header[12..]);
        if (BinaryPrimitives.ReadUInt32LittleEndian(header) != GlbMagic
            || BinaryPrimitives.ReadUInt32LittleEndian(header[16..]) != GlbJsonChunk
            || length > stream.Length - header.Length)
        {
            throw new IOException($"'{path}' is not a binary glTF.");
        }

        var json = new byte[length];
        stream.ReadExactly(json);
        return Encoding.UTF8.GetString(json);
    }
}
