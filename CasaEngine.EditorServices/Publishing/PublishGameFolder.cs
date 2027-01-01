using CasaEngine.Core.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Publishing;

/// <summary>
/// Writes the <c>Game</c> folder of a published game from a <see cref="PublishPlan"/> (ADR-0602): the files as they are,
/// a cleaned <c>project.json</c>, the catalogued effects compiled and a catalogue without the assets left out, sorted by
/// id. Nothing of the project changes, and two writings of one project give the same bytes.
/// </summary>
public static class PublishGameFolder
{
    public const string ProjectFileName = "project.json";

    // What only the editor or the machine of the author needs.
    private static readonly string[] RemovedProjectKeys = ["GameplayCsprojName", "ExternalToolsDirectory", "ProjectFileOpened"];

    /// <summary>The extension of a compiled effect, which the runtime reads with no source beside it.</summary>
    private const string CompiledEffectExtension = ".mgfxc";

    /// <param name="gameFolder">A folder that does not exist yet, or is empty.</param>
    /// <param name="compileEffect">
    /// Compiles the effect source at a full path; required when the catalogue names an effect source.
    /// </param>
    /// <exception cref="PublishException">An effect does not compile, or its compiled file is already taken.</exception>
    public static void Write(PublishPlan plan, string gameFolder, Func<string, CompiledEffect>? compileEffect = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Directory.CreateDirectory(gameFolder);

        foreach (var file in plan.Files)
        {
            var target = Path.Combine(gameFolder, file);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(Path.Combine(plan.ProjectFolder, file), target);
        }

        WriteEffects(plan, gameFolder, compileEffect);
        WriteProjectFile(plan, gameFolder);
        WriteCatalogue(plan, gameFolder);
    }

    private static void WriteEffects(PublishPlan plan, string gameFolder, Func<string, CompiledEffect>? compileEffect)
    {
        foreach (var effect in plan.Effects)
        {
            if (compileEffect == null)
            {
                throw new PublishException($"'{effect}' is an effect source and no effect compiler is available.");
            }

            var compiledName = Path.ChangeExtension(effect, CompiledEffectExtension);
            var target = Path.Combine(gameFolder, compiledName);
            if (File.Exists(target))
            {
                throw new PublishException($"'{effect}' would be published as '{compiledName}', which the project already holds.");
            }

            var compiled = compileEffect(Path.GetFullPath(Path.Combine(plan.ProjectFolder, effect)));
            if (compiled.ByteCode == null)
            {
                throw new PublishException($"The effect '{effect}' does not compile:{Environment.NewLine}{compiled.Log}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, compiled.ByteCode);
        }
    }

    private static void WriteProjectFile(PublishPlan plan, string gameFolder)
    {
        // The document of the author, not the settings the engine reads: a key it does not know is kept.
        var document = JsonHelper.ParseObject(File.ReadAllText(plan.ProjectFile));
        foreach (var key in RemovedProjectKeys)
        {
            document.Remove(key);
        }

        // The gameplay DLL is published at the root of the game.
        if ((string?)document["GameplayDllName"] is { Length: > 0 } dll)
        {
            document["GameplayDllName"] = Path.GetFileName(dll.Replace('\\', '/'));
        }

        Save(document, Path.Combine(gameFolder, ProjectFileName));
    }

    private static void WriteCatalogue(PublishPlan plan, string gameFolder)
    {
        var source = Path.Combine(plan.ProjectFolder, PublishPlan.CatalogueFileName);
        if (!File.Exists(source))
        {
            return;
        }

        var document = JsonHelper.ParseObject(File.ReadAllText(source));
        var removed = plan.RemovedAssets.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var entries = ((JArray)document["asset_infos"]!)
            .Where(entry => (string?)entry["file_name"] is not { } file || !removed.Contains(file.Replace('\\', '/')))
            .OrderBy(entry => ((string?)entry["id"])?.ToLowerInvariant(), StringComparer.Ordinal)
            .ToList();

        var effects = plan.Effects.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            // Only the file changes: the id, the name and the type stay, and the runtime reads the compiled code.
            if ((string?)entry["file_name"] is { } file && effects.Contains(file.Replace('\\', '/')))
            {
                entry["file_name"] = Path.ChangeExtension(file, CompiledEffectExtension);
            }
        }

        document["asset_infos"] = new JArray(entries);

        Save(document, Path.Combine(gameFolder, PublishPlan.CatalogueFileName));
    }

    private static void Save(JObject document, string path)
    {
        File.WriteAllText(path, document.ToString(Formatting.Indented));
    }
}
