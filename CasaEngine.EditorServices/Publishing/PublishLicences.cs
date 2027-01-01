using Newtonsoft.Json.Linq;
using CasaEngine.Core.Serialization;

namespace CasaEngine.EditorServices.Publishing;

/// <summary>
/// The licence texts a published game carries (ADR-0602). Every package and runtime pack the launcher ships has its text
/// in <c>Licences/ThirdParty/&lt;id&gt;.txt</c> of the engine: a publication that ships one without it stops.
/// </summary>
internal static class PublishLicences
{
    public const string TargetFolderName = "Licences";

    private const string ThirdPartyFolder = "ThirdParty";
    private const string RuntimePackPrefix = "runtimepack.";

    // Shipped from a source folder or a content folder, not from a package: the file that holds its licence, and what
    // shows it is shipped (null: always).
    private static readonly (string Source, string Target, string? ShippedAs)[] Others =
    [
        ("LICENSE", "LICENSE", null),
        ("MGUI/LICENSE.txt", "MGUI.txt", "MGUI.Core.dll"),
        ("NvgSharp/LICENSE.txt", "NvgSharp.txt", "NvgSharp.dll"),
        ("CasaEngine/Content/Fonts/JetBrainsMono/OFL.txt", "JetBrainsMono-OFL.txt", "Content/Fonts/JetBrainsMono"),
        ("CasaEngine/Content/Fonts/JetBrainsMono/AUTHORS.txt", "JetBrainsMono-AUTHORS.txt", "Content/Fonts/JetBrainsMono"),
        // Liberation Sans goes out as the font of the engine content, and compiled as the Sans family of MGUI (ADR-0600).
        ("Licences/LiberationSans.txt", "LiberationSans.txt", "Content/Fonts/LiberationSans-Regular.ttf"),
        ("Licences/LiberationSans.txt", "LiberationSans.txt", "Content/Fonts/Sans"),
    ];

    /// <exception cref="PublishException">A licence of something <paramref name="game"/> ships cannot be found.</exception>
    public static void Copy(string engine, string game)
    {
        var target = Path.Combine(game, TargetFolderName);
        Directory.CreateDirectory(target);

        foreach (var (source, name, shippedAs) in Others)
        {
            if (shippedAs != null && !File.Exists(Path.Combine(game, shippedAs)) && !Directory.Exists(Path.Combine(game, shippedAs)))
            {
                continue;
            }

            var file = Path.Combine(engine, source);
            if (!File.Exists(file))
            {
                throw new PublishException($"The licence of what the game ships is missing: {file}");
            }

            File.Copy(file, Path.Combine(target, name), overwrite: true);
        }

        var folder = Path.Combine(engine, TargetFolderName);
        foreach (var file in Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories) : [])
        {
            var copy = Path.Combine(target, Path.GetRelativePath(folder, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy, overwrite: true);
        }

        var dependencies = Directory.GetFiles(game, "*.deps.json");
        if (dependencies.Length == 0)
        {
            throw new PublishException($"The published launcher has no list of dependencies: their licences cannot be checked. {game}");
        }

        var missing = Missing(engine, dependencies.SelectMany(ShippedLibraries));
        if (missing.Count > 0)
        {
            throw new PublishException(
                $"No licence text for what the game ships: add {string.Join(", ", missing.Select(id => $"{TargetFolderName}/{ThirdPartyFolder}/{id}.txt"))} to the engine.");
        }
    }

    /// <summary>The libraries of <paramref name="libraryIds"/> that have no licence text in the engine.</summary>
    public static IReadOnlyList<string> Missing(string engine, IEnumerable<string> libraryIds)
    {
        return libraryIds
            .Where(id => !File.Exists(Path.Combine(engine, TargetFolderName, ThirdPartyFolder, id + ".txt")))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// The packages and runtime packs that put a file in the output, as a <c>.deps.json</c> or a
    /// <c>project.assets.json</c> lists them.
    /// </summary>
    public static IEnumerable<string> ShippedLibraries(string dependencyFile)
    {
        var document = JsonHelper.ParseObject(File.ReadAllText(dependencyFile));
        var libraries = document["libraries"] as JObject;
        foreach (var target in ((JObject)document["targets"]!).Properties().Where(property => property.Name.Contains('/')))
        {
            foreach (var library in ((JObject)target.Value).Properties())
            {
                var type = (string?)library.Value["type"] ?? (string?)libraries?[library.Name]?["type"];
                if (type is not ("package" or "runtimepack") || !HasFiles(library.Value))
                {
                    continue;
                }

                var id = library.Name.Split('/')[0];
                yield return id.StartsWith(RuntimePackPrefix, StringComparison.OrdinalIgnoreCase) ? id[RuntimePackPrefix.Length..] : id;
            }
        }
    }

    // "_._" stands for nothing in an assets file.
    private static bool HasFiles(JToken library)
    {
        return new[] { "runtime", "native", "resource", "resources", "runtimeTargets" }
            .SelectMany(section => (library[section] as JObject)?.Properties() ?? [])
            .Any(file => !file.Name.EndsWith("_._", StringComparison.Ordinal));
    }
}
