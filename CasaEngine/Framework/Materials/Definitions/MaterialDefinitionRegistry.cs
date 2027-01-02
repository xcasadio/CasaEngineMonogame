using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Materials.Serialization;

namespace CasaEngine.Framework.Materials.Definitions;

public static class MaterialDefinitionRegistry
{
    private static readonly object Sync = new();
    private static readonly List<MaterialDefinition> Definitions = new();
    private static readonly Dictionary<string, MaterialDefinition> DefinitionsById = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<Type, MaterialDefinition> DefinitionsByRuntimeType = new();
    private static IReadOnlyList<MaterialDefinition> DefinitionsSnapshot = Array.Empty<MaterialDefinition>();

    // The types of the .matdef files of the project, read on first demand and dropped with the catalog.
    private static readonly Dictionary<Guid, MaterialDefinition> ProjectDefinitions = new();
    private static readonly Dictionary<Guid, string> ProjectFailures = new();
    private static readonly HashSet<(Guid, string)> WarnedValues = new();
    private static readonly HashSet<(Guid, string, bool, Guid)> WarnedClamps = new();

    static MaterialDefinitionRegistry()
    {
        var builtInDefinitions = BuiltInMaterialDefinitions.CreateAll();
        for (int i = 0; i < builtInDefinitions.Count; i++)
        {
            AddDefinition(builtInDefinitions[i]);
        }
    }

    public static IReadOnlyList<MaterialDefinition> All => DefinitionsSnapshot;

    public static IDisposable Register(
        MaterialDefinition definition,
        MaterialCompiler.RuntimeMaterialFactory runtimeMaterialFactory = null,
        MaterialInstancePropertyBlockMapper.OverrideMapper overrideMapper = null)
    {
        ArgumentNullException.ThrowIfNull(definition);

        lock (Sync)
        {
            AddDefinition(definition);
        }

        IDisposable runtimeFactoryRegistration = null;
        IDisposable overrideMapperRegistration = null;

        try
        {
            runtimeFactoryRegistration = runtimeMaterialFactory is null
                ? null
                : MaterialCompiler.RegisterRuntimeMaterialFactory(definition.Id, runtimeMaterialFactory);
            overrideMapperRegistration = overrideMapper is null
                ? null
                : MaterialInstancePropertyBlockMapper.RegisterOverrideMapper(definition.Id, overrideMapper);

            return new ScopedRegistration(() =>
            {
                overrideMapperRegistration?.Dispose();
                runtimeFactoryRegistration?.Dispose();

                lock (Sync)
                {
                    RemoveDefinition(definition);
                }
            });
        }
        catch
        {
            overrideMapperRegistration?.Dispose();
            runtimeFactoryRegistration?.Dispose();

            lock (Sync)
            {
                RemoveDefinition(definition);
            }

            throw;
        }
    }

    public static bool TryGetById(string id, out MaterialDefinition definition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);

        lock (Sync)
        {
            return DefinitionsById.TryGetValue(id, out definition!) || TryGetProjectDefinition(id, out definition, out _);
        }
    }

    /// <summary>
    /// Forgets the types read from <c>.matdef</c> files: they are read again on the next demand. Called when the asset catalog
    /// is cleared or loaded.
    /// </summary>
    public static void ForgetProjectDefinitions()
    {
        lock (Sync)
        {
            ProjectDefinitions.Clear();
            ProjectFailures.Clear();
            WarnedValues.Clear();
            WarnedClamps.Clear();
        }
    }

    /// <summary>
    /// Reads again the type of the <c>.matdef</c> file <paramref name="assetId"/>. When the file cannot be read, the last
    /// valid type stays in use and <paramref name="failure"/> says why.
    /// </summary>
    /// <returns>True when a type was read.</returns>
    public static bool ReloadProjectDefinition(Guid assetId, out string failure)
    {
        lock (Sync)
        {
            ProjectDefinitions.Remove(assetId, out var previous);
            ProjectFailures.Remove(assetId);
            WarnedValues.Clear();
            WarnedClamps.Clear();

            if (TryGetProjectDefinition(assetId.ToString(), out _, out failure))
            {
                return true;
            }

            if (previous != null)
            {
                ProjectDefinitions.Add(assetId, previous);
                ProjectFailures.Remove(assetId);
            }

            return false;
        }
    }

    // A tuple key: a value out of bounds is met at every draw, which must not allocate.
    internal static bool ShouldWarnClampedValue(Guid materialAssetId, string key, bool fromObject, Guid componentId)
    {
        lock (Sync)
        {
            return WarnedClamps.Add((materialAssetId, key, fromObject, componentId));
        }
    }

    internal static bool ShouldWarnIgnoredValue(Guid materialAssetId, string key)
    {
        lock (Sync)
        {
            return WarnedValues.Add((materialAssetId, key));
        }
    }

    // The id of a project type is the asset id of its .matdef file. A file that cannot be read is reported once.
    private static bool TryGetProjectDefinition(string id, out MaterialDefinition definition, out string failure)
    {
        definition = null;
        failure = null;
        if (!Guid.TryParse(id, out var assetId))
        {
            return false;
        }

        var assetInfo = AssetCatalog.Get(assetId);
        if (assetInfo == null
            || !Path.GetExtension(assetInfo.FileName).Equals(Constants.FileNameExtensions.MaterialDefinition, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (ProjectDefinitions.TryGetValue(assetId, out definition))
        {
            return true;
        }

        if (ProjectFailures.TryGetValue(assetId, out failure))
        {
            return false;
        }

        var fileName = Path.Combine(EngineEnvironment.ResolveProjectPath(EngineEnvironment.ProjectPath), assetInfo.FileName);
        try
        {
            var node = JsonHelper.ParseObject(File.ReadAllText(fileName));
            var project = ProjectMaterialDefinitionJsonSerializer.Load(node, assetInfo.FileName);
            definition = new MaterialDefinition(assetId.ToString(), project);
            ProjectDefinitions.Add(assetId, definition);
            return true;
        }
        // Whatever a file of the project holds, it is reported and refused: it never stops the editor or the game.
        catch (Exception exception)
        {
            failure = $"Material definition '{assetInfo.FileName}' cannot be read: {exception.Message}";
            ProjectFailures.Add(assetId, failure);
            Logs.WriteError(failure);
            return false;
        }
    }

    public static bool TryGetByRuntimeType(Type runtimeMaterialType, out MaterialDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(runtimeMaterialType);

        lock (Sync)
        {
            return DefinitionsByRuntimeType.TryGetValue(runtimeMaterialType, out definition!);
        }
    }

    public static MaterialDefinition GetRequiredById(string id)
    {
        if (TryGetById(id, out var definition))
        {
            return definition;
        }

        lock (Sync)
        {
            if (!TryGetProjectDefinition(id, out _, out var failure) && failure != null)
            {
                throw new InvalidDataException(failure);
            }
        }

        throw new KeyNotFoundException($"Unknown material definition '{id}'.");
    }

    private static void AddDefinition(MaterialDefinition definition)
    {
        if (!DefinitionsById.TryAdd(definition.Id, definition))
        {
            throw new InvalidOperationException($"Duplicate material definition id '{definition.Id}'.");
        }

        if (!DefinitionsByRuntimeType.TryAdd(definition.RuntimeMaterialType, definition))
        {
            DefinitionsById.Remove(definition.Id);
            throw new InvalidOperationException(
                $"Duplicate runtime material type '{definition.RuntimeMaterialType.FullName}' in material definition registry.");
        }

        Definitions.Add(definition);
        DefinitionsSnapshot = Definitions.ToArray();
    }

    private static void RemoveDefinition(MaterialDefinition definition)
    {
        RemoveDefinitionLookups(definition);
        Definitions.Remove(definition);
        DefinitionsSnapshot = Definitions.ToArray();
    }

    private static void RemoveDefinitionLookups(MaterialDefinition definition)
    {
        DefinitionsById.Remove(definition.Id);
        DefinitionsByRuntimeType.Remove(definition.RuntimeMaterialType);
    }
}