namespace CasaEngine.Framework.Materials.Definitions;

public sealed class MaterialDefinition
{
    private readonly Dictionary<string, MaterialPropertyDefinition> _propertiesByKey;
    private readonly Dictionary<string, MaterialPropertyDefinition> _propertiesBySerializedName;

    public MaterialDefinition(
        string id,
        string displayName,
        Type runtimeMaterialType,
        IEnumerable<MaterialPropertyDefinition> properties,
        string description = "",
        IEnumerable<string> legacyTypeNames = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentNullException.ThrowIfNull(runtimeMaterialType);
        ArgumentNullException.ThrowIfNull(properties);

        if (!typeof(MaterialBase).IsAssignableFrom(runtimeMaterialType))
        {
            throw new ArgumentException(
                $"Runtime material type '{runtimeMaterialType.FullName}' must derive from {nameof(MaterialBase)}.",
                nameof(runtimeMaterialType));
        }

        Id = id;
        DisplayName = displayName;
        RuntimeMaterialType = runtimeMaterialType;
        Description = description;
        LegacyTypeNames = BuildLegacyTypeNames(runtimeMaterialType, legacyTypeNames);
        Properties = BuildProperties(properties);

        _propertiesByKey = BuildPropertyLookupByKey(Properties);
        _propertiesBySerializedName = BuildPropertyLookupBySerializedName(Properties);
    }

    // A type of a .matdef file: no class of its own, and it may have no property at all.
    internal MaterialDefinition(string id, ProjectMaterialDefinition project)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(project);

        Id = id;
        DisplayName = project.Name;
        Description = string.Empty;
        RuntimeMaterialType = typeof(ParameterMaterial);
        LegacyTypeNames = Array.Empty<string>();
        Project = project;

        var properties = new MaterialPropertyDefinition[project.Parameters.Count];
        for (int i = 0; i < properties.Length; i++)
        {
            properties[i] = ToProperty(project.Parameters[i]);
        }

        Properties = properties;
        _propertiesByKey = BuildPropertyLookupByKey(Properties);
        _propertiesBySerializedName = BuildPropertyLookupBySerializedName(Properties);
    }

    /// <summary>The <c>.matdef</c> file the type comes from, or null for a type declared in code.</summary>
    public ProjectMaterialDefinition Project { get; }

    public string Id { get; }
    public string DisplayName { get; }
    public string Description { get; }
    public Type RuntimeMaterialType { get; }
    public IReadOnlyList<string> LegacyTypeNames { get; }
    public IReadOnlyList<MaterialPropertyDefinition> Properties { get; }

    private static MaterialPropertyDefinition ToProperty(ProjectMaterialParameter parameter)
    {
        bool texture = parameter.Type == MaterialPropertyType.Texture;
        var value = parameter.Default ?? parameter.Type switch
        {
            MaterialPropertyType.Float => MaterialValue.FromFloat(Math.Clamp(0f, parameter.Min ?? float.MinValue, parameter.Max ?? float.MaxValue)),
            MaterialPropertyType.Boolean => MaterialValue.FromBoolean(false),
            MaterialPropertyType.Color => MaterialValue.FromColor(Microsoft.Xna.Framework.Color.White),
            MaterialPropertyType.Vector2 => MaterialValue.FromVector2(default),
            MaterialPropertyType.Vector3 => MaterialValue.FromVector3(default),
            MaterialPropertyType.Vector4 => MaterialValue.FromVector4(default),
            _ => MaterialValue.FromTextureId(Guid.Empty),
        };

        return new MaterialPropertyDefinition(
            parameter.Key,
            parameter.Name,
            parameter.Type,
            texture ? MaterialPropertyGroup.Textures : MaterialPropertyGroup.Surface,
            texture ? MaterialPropertyFlags.AssetReference : MaterialPropertyFlags.SupportsOverrides,
            value.ToObject(),
            assetKind: texture ? "texture" : null,
            minValue: parameter.Min,
            maxValue: parameter.Max);
    }

    public bool TryGetProperty(string key, out MaterialPropertyDefinition propertyDefinition)
        => _propertiesByKey.TryGetValue(key, out propertyDefinition!);

    public bool TryGetPropertyBySerializedName(string keyOrAlias, out MaterialPropertyDefinition propertyDefinition)
        => _propertiesBySerializedName.TryGetValue(keyOrAlias, out propertyDefinition!);

    public MaterialPropertyDefinition GetRequiredProperty(string key)
    {
        if (TryGetProperty(key, out var propertyDefinition))
        {
            return propertyDefinition;
        }

        throw new KeyNotFoundException(
            $"Material definition '{Id}' does not expose a property named '{key}'.");
    }

    private static IReadOnlyList<string> BuildLegacyTypeNames(Type runtimeMaterialType, IEnumerable<string> legacyTypeNames)
    {
        var typeNames = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            runtimeMaterialType.Name,
        };

        typeNames.Add(runtimeMaterialType.Name);

        if (legacyTypeNames is null)
        {
            return typeNames.ToArray();
        }

        foreach (var typeName in legacyTypeNames)
        {
            if (string.IsNullOrWhiteSpace(typeName))
            {
                throw new ArgumentException(
                    $"Material definition for '{runtimeMaterialType.Name}' contains an empty legacy type name.");
            }

            if (!seen.Add(typeName))
            {
                continue;
            }

            typeNames.Add(typeName);
        }

        return typeNames.ToArray();
    }

    private static IReadOnlyList<MaterialPropertyDefinition> BuildProperties(IEnumerable<MaterialPropertyDefinition> properties)
    {
        var materialProperties = properties.ToArray();
        if (materialProperties.Length == 0)
        {
            throw new ArgumentException("A material definition must expose at least one property.", nameof(properties));
        }

        return materialProperties;
    }

    private static Dictionary<string, MaterialPropertyDefinition> BuildPropertyLookupByKey(
        IReadOnlyList<MaterialPropertyDefinition> properties)
    {
        var lookup = new Dictionary<string, MaterialPropertyDefinition>(StringComparer.OrdinalIgnoreCase);

        foreach (var property in properties)
        {
            if (!lookup.TryAdd(property.Key, property))
            {
                throw new ArgumentException(
                    $"Material definition contains duplicate property key '{property.Key}'.");
            }
        }

        return lookup;
    }

    private static Dictionary<string, MaterialPropertyDefinition> BuildPropertyLookupBySerializedName(
        IReadOnlyList<MaterialPropertyDefinition> properties)
    {
        var lookup = new Dictionary<string, MaterialPropertyDefinition>(StringComparer.OrdinalIgnoreCase);

        foreach (var property in properties)
        {
            AddSerializedName(lookup, property.Key, property);

            foreach (var alias in property.LegacyAliases)
            {
                AddSerializedName(lookup, alias, property);
            }
        }

        return lookup;
    }

    private static void AddSerializedName(
        Dictionary<string, MaterialPropertyDefinition> lookup,
        string name,
        MaterialPropertyDefinition property)
    {
        if (!lookup.TryAdd(name, property))
        {
            throw new ArgumentException(
                $"Material definition contains duplicate serialized property name '{name}'.");
        }
    }
}