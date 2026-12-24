using System.Text;
using CasaEngine.Framework.UI.MGUI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.ScreenEditor.Session;

/// <summary>
/// Puts the <c>world_attachments</c> of an edited screen in the content of its <c>.uiscreen</c> (ADR-0399). Every other key is
/// kept as the file has it, known to the engine or not: <see cref="EditorAssetJsonSerializer"/>, which writes a whole envelope,
/// would drop what it does not know and what another program changed.
/// </summary>
public static class UIScreenWorldAttachmentFileWriter
{
    /// <summary>
    /// The new content of an envelope, without a write. The key is removed when there is no attachment. The byte-order mark and
    /// the line endings are those of <paramref name="envelope"/>.
    /// </summary>
    /// <param name="envelope">The content of the <c>.uiscreen</c> as it is on disk.</param>
    /// <param name="attachments">What the key takes.</param>
    /// <exception cref="InvalidOperationException">The envelope cannot be read, or one of its fields is malformed: writing it
    /// back could lose what its author meant.</exception>
    public static byte[] Prepare(byte[] envelope, IReadOnlyList<UIScreenWorldAttachmentData> attachments)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        ArgumentNullException.ThrowIfNull(attachments);

        bool hasBom = envelope.AsSpan().StartsWith(Encoding.UTF8.Preamble);
        string text = Encoding.UTF8.GetString(envelope, hasBom ? Encoding.UTF8.Preamble.Length : 0, envelope.Length - (hasBom ? Encoding.UTF8.Preamble.Length : 0));
        var document = Read(text);
        // The key is replaced below, so an element the file names twice does not keep it from being repaired.
        RemoveRepeatedEntries(document);
        CheckFields(document);

        if (attachments.Count == 0)
        {
            document.Remove(UIScreenWorldAttachmentReader.FieldName);
        }
        else
        {
            document[UIScreenWorldAttachmentReader.FieldName] = EditorAssetJsonSerializer.SaveUIScreenWorldAttachments(attachments);
        }

        string written = document.ToString(Formatting.Indented).ReplaceLineEndings(text.Contains("\r\n") ? "\r\n" : "\n");
        if (text.EndsWith('\n'))
        {
            written += text.EndsWith("\r\n") ? "\r\n" : "\n";
        }

        byte[] body = Encoding.UTF8.GetBytes(written);
        return hasBom ? [.. Encoding.UTF8.Preamble, .. body] : body;
    }

    /// <summary>
    /// Removes from the <c>world_attachments</c> of <paramref name="envelope"/> the entries whose element an earlier one names:
    /// the game refuses the screen, and the editor only shows the first. Returns whether there was one.
    /// </summary>
    public static bool RemoveRepeatedEntries(JObject envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        if (envelope[UIScreenWorldAttachmentReader.FieldName] is not JArray entries)
        {
            return false;
        }

        var elements = new HashSet<string>(StringComparer.Ordinal);
        bool removed = false;
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i] is JObject entry && entry["element"] is JValue { Value: string element } && !elements.Add(element))
            {
                entries.RemoveAt(i--);
                removed = true;
            }
        }

        return removed;
    }

    private static JObject Read(string text)
    {
        try
        {
            // A text that looks like a date stays the text it is.
            using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
            return JObject.Load(reader);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"it is not a readable JSON object ({exception.Message})", exception);
        }
    }

    /// <summary>The fields <see cref="UIScreenAsset.Load"/> reads without a message that names them.</summary>
    private static readonly (string Name, JTokenType Type)[] BaseFields =
    [
        ("id", JTokenType.String),
        ("name", JTokenType.String),
        ("source_xaml_file", JTokenType.String),
        ("theme_name", JTokenType.String),
        ("preview_resolution", JTokenType.Object),
        ("design_time_data_file", JTokenType.String),
    ];

    private static void CheckFields(JObject document)
    {
        foreach (var (name, type) in BaseFields)
        {
            if (document[name] is { } field && field.Type != type && field.Type != JTokenType.Null)
            {
                throw new InvalidOperationException($"'{name}' must be a {type}, but is a {field.Type}.");
            }
        }

        var asset = new UIScreenAsset();
        try
        {
            asset.Load(document);
        }
        catch (Exception exception)
        {
            // A missing id or name, or a value of the right type that cannot be read: whatever the load throws means the same here.
            throw new InvalidOperationException($"'id', 'name', 'preview_resolution' or 'resource_files' is missing or cannot be read ({exception.Message})", exception);
        }

        var errors = asset.CommandFormatErrors.Concat(asset.WorldAttachmentFormatErrors).ToList();
        if (errors.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", errors));
        }
    }
}
