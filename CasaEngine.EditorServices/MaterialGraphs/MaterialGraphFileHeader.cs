using System.Security.Cryptography;
using System.Text;

namespace CasaEngine.EditorServices.MaterialGraphs;

/// <summary>
/// The first lines of a generated effect: the version of the template, and the hashes that tell what was generated from what
/// and whether a file was changed by hand. Hashes are taken with <c>\n</c> line ends, so that a checkout that changes the
/// line ends changes nothing.
/// </summary>
internal static class MaterialGraphFileHeader
{
    internal const int LineCount = 5;

    private const string Title = "// Generated from a material graph by CasaEngine (ADR-0659): saving the graph replaces this file.";
    private const string TemplateField = "// template: ";
    private const string GraphField = "// graph: ";
    private const string DefinitionField = "// matdef: ";
    private const string ContentField = "// content: ";

    internal static string Normalize(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    internal static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(text))));

    internal static string Write(string effect, string graphHash, string definition)
        => $"{Title}\n{TemplateField}{MaterialSurfaceTemplate.Version}\n{GraphField}{graphHash}\n{DefinitionField}{Hash(definition)}\n{ContentField}{Hash(effect)}\n{effect}";

    /// <summary>
    /// Reads the header of an effect. <paramref name="unchanged"/> tells that what follows it is what was generated.
    /// </summary>
    internal static bool TryRead(string text, out int template, out string definitionHash, out bool unchanged)
    {
        template = 0;
        definitionHash = null;
        unchanged = false;

        var lines = Normalize(text).Split('\n', LineCount + 1);
        if (lines.Length <= LineCount || lines[0] != Title
            || !lines[1].StartsWith(TemplateField, StringComparison.Ordinal)
            || !int.TryParse(lines[1].AsSpan(TemplateField.Length), System.Globalization.CultureInfo.InvariantCulture, out template)
            || !lines[3].StartsWith(DefinitionField, StringComparison.Ordinal)
            || !lines[4].StartsWith(ContentField, StringComparison.Ordinal))
        {
            return false;
        }

        definitionHash = lines[3].Substring(DefinitionField.Length);
        unchanged = lines[4].Substring(ContentField.Length) == Hash(lines[LineCount]);
        return true;
    }
}
