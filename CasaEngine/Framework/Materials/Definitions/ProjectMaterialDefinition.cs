namespace CasaEngine.Framework.Materials.Definitions;

/// <summary>What replaces a texture parameter that has no texture.</summary>
public enum ProjectMaterialEmptyTexture
{
    White,
    Black,
}

/// <summary>One parameter of a <c>.matdef</c> file. A null member is a field the file does not write.</summary>
public sealed record ProjectMaterialParameter(
    string Key,
    string Name,
    MaterialPropertyType Type,
    string ShaderParameter,
    MaterialValue Default = null,
    float? Min = null,
    float? Max = null,
    ProjectMaterialEmptyTexture? EmptyTexture = null);

/// <summary>A material type that a project declares in a <c>.matdef</c> file (ADR-0658).</summary>
public sealed class ProjectMaterialDefinition
{
    public const int CurrentVersion = 1;

    public ProjectMaterialDefinition(
        string name,
        Guid shaderAssetId,
        IReadOnlyList<ProjectMaterialParameter> parameters,
        MaterialSurfaceMode? surface = null,
        bool? twoSided = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(parameters);

        Name = name;
        ShaderAssetId = shaderAssetId;
        Parameters = parameters;
        Surface = surface;
        TwoSided = twoSided;
    }

    public string Name { get; }

    public Guid ShaderAssetId { get; }

    public IReadOnlyList<ProjectMaterialParameter> Parameters { get; }

    /// <summary>The surface mode of every material of the type, or null when each <c>.material</c> decides.</summary>
    public MaterialSurfaceMode? Surface { get; }

    /// <summary>The faces of every material of the type, or null when each <c>.material</c> decides.</summary>
    public bool? TwoSided { get; }
}
