using CasaEngine.Core.Serialization;
using System.Text.RegularExpressions;
using CasaEngine.Core.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Engine.Plugins;

/// <summary>Reads and validates <c>.casaplugin</c> manifests (ADR-0406). Every error names the file and the field.</summary>
public static partial class PluginManifestReader
{
    /// <summary>The only format version this engine reads.</summary>
    public const int SupportedFormatVersion = 1;

    internal const string EditorSection = "Editor";
    private const string RuntimeSection = "Runtime";

    private static readonly string[] ManifestKeys = { "FormatVersion", "Id", "DisplayName", "Dependencies", RuntimeSection, EditorSection };
    private static readonly string[] ModuleKeys = { "Assembly", "Csproj" };

    /// <exception cref="InvalidDataException">The file is missing, is not JSON, or breaks a rule of the format.</exception>
    public static PluginManifest Read(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        var fullPath = Path.GetFullPath(filePath);
        var root = ReadRoot(fullPath);
        ReadFormatVersion(fullPath, root);
        WarnAboutUnknownKeys(fullPath, root, ManifestKeys, string.Empty);

        var id = ReadString(fullPath, root["Id"], "Id");
        ValidateId(fullPath, id, "Id");

        var hasEditorModule = root[EditorSection] != null;
        if (root[RuntimeSection] == null && !hasEditorModule)
        {
            throw Error(fullPath, $"{RuntimeSection}' or '{EditorSection}", "at least one module is required.");
        }

        return new PluginManifest(
            fullPath,
            id,
            root["DisplayName"] == null ? id : ReadString(fullPath, root["DisplayName"], "DisplayName"),
            ReadDependencies(fullPath, root["Dependencies"]),
            root[RuntimeSection] == null ? null : ReadModule(fullPath, root[RuntimeSection], RuntimeSection),
            hasEditorModule);
    }

    internal static JObject ReadRoot(string fullPath)
    {
        if (!File.Exists(fullPath))
        {
            throw new InvalidDataException($"Plugin manifest not found: '{fullPath}'.");
        }

        try
        {
            return JsonHelper.ParseObject(File.ReadAllText(fullPath), new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Plugin manifest '{fullPath}' is not a valid JSON object: {exception.Message}", exception);
        }
    }

    /// <summary>Reads one module section; its assembly must stay in the folder of the plugin.</summary>
    internal static PluginModuleDescriptor ReadModule(string manifestPath, JToken token, string section)
    {
        if (token is not JObject module)
        {
            throw Error(manifestPath, section, "an object with 'Assembly' and an optional 'Csproj' is expected.");
        }

        WarnAboutUnknownKeys(manifestPath, module, ModuleKeys, section + ".");
        var directory = Path.GetDirectoryName(manifestPath)!;
        var assemblyField = section + ".Assembly";
        var assembly = ReadString(manifestPath, module["Assembly"], assemblyField);
        if (Path.IsPathRooted(assembly))
        {
            throw Error(manifestPath, assemblyField, $"'{assembly}' must be relative to the manifest.");
        }

        var assemblyPath = Path.GetFullPath(Path.Combine(directory, assembly));
        if (!IsInside(directory, assemblyPath))
        {
            throw Error(manifestPath, assemblyField, $"'{assembly}' leaves the folder of the plugin.");
        }

        var csprojPath = module["Csproj"] == null
            ? null
            : Path.GetFullPath(Path.Combine(directory, ReadString(manifestPath, module["Csproj"], section + ".Csproj")));
        return new PluginModuleDescriptor(assemblyPath, csprojPath);
    }

    internal static bool IsInside(string directory, string path)
        => path.StartsWith(Path.TrimEndingDirectorySeparator(directory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    internal static InvalidDataException Error(string manifestPath, string field, string problem)
        => new($"Plugin manifest '{manifestPath}', field '{field}': {problem}");

    private static void ReadFormatVersion(string manifestPath, JObject root)
    {
        var token = root["FormatVersion"];
        if (token is not JValue { Type: JTokenType.Integer } version)
        {
            throw Error(manifestPath, "FormatVersion", "an integer is required.");
        }

        if (!string.Equals(version.ToString(), SupportedFormatVersion.ToString(), StringComparison.Ordinal))
        {
            throw Error(manifestPath, "FormatVersion", $"version {version} is not supported; this engine reads version {SupportedFormatVersion}.");
        }
    }

    private static IReadOnlyList<string> ReadDependencies(string manifestPath, JToken token)
    {
        if (token == null)
        {
            return Array.Empty<string>();
        }

        if (token is not JArray array)
        {
            throw Error(manifestPath, "Dependencies", "an array of plugin ids is expected.");
        }

        var dependencies = new List<string>();
        for (var i = 0; i < array.Count; i++)
        {
            var field = $"Dependencies[{i}]";
            var dependency = ReadString(manifestPath, array[i], field);
            ValidateId(manifestPath, dependency, field);
            if (!dependencies.Contains(dependency, StringComparer.OrdinalIgnoreCase))
            {
                dependencies.Add(dependency);
            }
        }

        return dependencies;
    }

    private static string ReadString(string manifestPath, JToken token, string field)
    {
        if (token?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)token))
        {
            throw Error(manifestPath, field, "a non-empty string is required.");
        }

        return (string)token;
    }

    private static void ValidateId(string manifestPath, string id, string field)
    {
        if (!IdPattern().IsMatch(id))
        {
            throw Error(manifestPath, field, $"'{id}' is not a plugin id: a letter, then letters, digits, '_', '.' or '-'.");
        }
    }

    private static void WarnAboutUnknownKeys(string manifestPath, JObject element, string[] knownKeys, string prefix)
    {
        foreach (var property in element.Properties())
        {
            if (!knownKeys.Contains(property.Name))
            {
                Logs.WriteWarning($"Plugin manifest '{manifestPath}', field '{prefix}{property.Name}': unknown, ignored.");
            }
        }
    }

    [GeneratedRegex(@"\A[A-Za-z][A-Za-z0-9_.\-]*\z")]
    private static partial Regex IdPattern();
}
