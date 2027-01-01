using CasaEngine.Core.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Publishing;

/// <summary>
/// The fields of a project file whose name says they hold a key or a password. The file is published: they are reported,
/// by name only, and the publication goes on.
/// </summary>
internal static class ProjectSecrets
{
    // The end of a field name, without '_' and '-' and whatever the case. "PasswordMinLength" or "SecretLevel" say something else.
    private static readonly string[] Endings =
    [
        "password", "passwords", "passwd", "passphrase", "secret", "secretkey", "apikey", "apikeys", "privatekey",
        "accesskey", "accesstoken", "authtoken", "apitoken",
    ];

    /// <returns>The paths of the fields, in the order of the file.</returns>
    public static IReadOnlyList<string> Find(string projectFile)
    {
        JObject document;
        try
        {
            document = JsonHelper.ParseObject(File.ReadAllText(projectFile));
        }
        catch (JsonException)
        {
            // A project file that cannot be read is refused elsewhere.
            return [];
        }

        return document.Descendants()
            .OfType<JProperty>()
            .Where(property => property.Value.Type == JTokenType.String
                               && !string.IsNullOrWhiteSpace((string?)property.Value)
                               && NamesASecret(property.Name))
            .Select(property => property.Value.Path)
            .ToList();
    }

    private static bool NamesASecret(string name)
    {
        var plain = name.Replace("_", string.Empty).Replace("-", string.Empty);
        return Endings.Any(ending => plain.EndsWith(ending, StringComparison.OrdinalIgnoreCase));
    }
}
