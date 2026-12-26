using Assimp;
using CasaEngine.Core.Logging;
using SharpGLTF.Schema2;
using SharpGLTF.Validation;
using System.Globalization;
using System.Numerics;

namespace CasaEngine.EditorServices.Import;

/// <summary>
/// Editor-only utility that converts a non-glTF 3-D file (FBX, OBJ, COLLADA, .X, …) into a
/// self-contained binary glTF (<c>.glb</c>). The engine runtime only loads glTF/GLB (via
/// SharpGLTF), so every other source format is normalised to <c>.glb</c> first and then read
/// back by the shared SharpGLTF readers.
/// <para/>
/// The conversion is two-stage: AssimpNetter exports an intermediate binary glTF in memory (which
/// may reference textures by external URI), then SharpGLTF re-reads it with a resolver that pulls
/// those textures from the source asset's directory by file name and embeds them, producing a
/// fully self-contained <c>.glb</c>.
/// <para/>
/// The intermediate glTF never goes through a file: Assimp's native file I/O opens files with
/// inheritable handles, so a child process started at that moment by any thread of the editor
/// (a <c>dotnet build</c> of the gameplay scripts, for instance) inherits the write handle and
/// keeps the file locked for its whole lifetime.
/// </summary>
public static class AssimpToGltfConverter
{
    // Assimp's binary glTF 2.0 exporter id.
    private const string GlbExportFormatId = "glb2";

    private static readonly PostProcessSteps ConversionPostProcess =
        PostProcessSteps.Triangulate
        | PostProcessSteps.LimitBoneWeights
        | PostProcessSteps.JoinIdenticalVertices
        | PostProcessSteps.GenerateSmoothNormals;

    /// <summary>
    /// True when <paramref name="fileName"/> is a non-glTF format that must be converted before import.
    /// </summary>
    public static bool RequiresConversion(string fileName)
    {
        string extension = Path.GetExtension(fileName);
        if (extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".glb", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        using var context = new AssimpContext();
        return context.IsImportFormatSupported(extension);
    }

    /// <summary>
    /// Imports <paramref name="sourceFilePath"/> with AssimpNetter and writes a self-contained binary
    /// <c>.glb</c> at <paramref name="destinationGlbPath"/>. Returns the destination path on success.
    /// </summary>
    /// <exception cref="InvalidDataException">The model or one of its materials has invalid or ambiguous data.</exception>
    public static string Convert(string sourceFilePath, string destinationGlbPath) => Convert(sourceFilePath, destinationGlbPath, out _);

    /// <summary>
    /// As <see cref="Convert(string, string)"/>, and says what was left out of the <c>.glb</c>: <paramref name="warning"/> is null
    /// when nothing was. The textures that were not found, and took a white placeholder, are added to <paramref name="missing"/>.
    /// </summary>
    internal static string Convert(string sourceFilePath, string destinationGlbPath, out string? warning,
        ICollection<string>? missing = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationGlbPath);

        if (!File.Exists(sourceFilePath))
        {
            throw new FileNotFoundException("Source model file not found.", sourceFilePath);
        }

        var destinationDirectory = Path.GetDirectoryName(destinationGlbPath);
        if (!string.IsNullOrWhiteSpace(destinationDirectory))
        {
            Directory.CreateDirectory(destinationDirectory);
        }

        string sourceDirectory = Path.GetDirectoryName(Path.GetFullPath(sourceFilePath)) ?? string.Empty;

        ExportDataBlob? intermediateGlb;
        ConvertedMaterial[] sourceMaterials;
        int removedMorphTargets;
        string exportError = string.Empty;
        using (var context = new AssimpContext())
        {
            if (!context.GetSupportedExportFormats().Any(format =>
                    string.Equals(format.FormatId, GlbExportFormatId, StringComparison.OrdinalIgnoreCase)))
            {
                throw new NotSupportedException($"AssimpNetter does not expose the '{GlbExportFormatId}' export format.");
            }

            var scene = context.ImportFile(sourceFilePath, ConversionPostProcess);
            if (scene == null)
            {
                throw new InvalidDataException(
                    $"AssimpNetter failed to import '{sourceFilePath}': {Assimp.Unmanaged.AssimpLibrary.Instance.GetErrorString()}");
            }

            sourceMaterials = ReadMaterialProperties(scene, sourceFilePath);
            removedMorphTargets = RemoveMorphTargets(scene);
            intermediateGlb = ExportToGlb(context, scene);
            if (intermediateGlb == null || !intermediateGlb.HasData)
            {
                exportError = Assimp.Unmanaged.AssimpLibrary.Instance.GetErrorString();
            }
        }

        if (intermediateGlb == null || !intermediateGlb.HasData)
        {
            throw new InvalidOperationException($"AssimpNetter failed to export '{sourceFilePath}' to glb: {exportError}");
        }

        // Re-read with a resolver that embeds external textures (resolved by file name from the
        // source directory) so the final glb is fully self-contained. Validation is skipped
        // because Assimp's exporter emits inverse-bind matrices that fail strict glTF validation
        // yet are correct for linear-blend skinning.
        var missingTextureNames = new List<string>();
        var readContext = ReadContext.Create(assetName => ResolveAsset(assetName, sourceDirectory, missingTextureNames));
        readContext.Validation = ValidationMode.Skip;
        using var intermediateStream = new MemoryStream(intermediateGlb.Data, writable: false);
        var model = readContext.ReadBinarySchema2(intermediateStream);
        RestoreMaterialProperties(model, sourceMaterials, sourceFilePath);
        model.SaveGLB(destinationGlbPath, new WriteSettings { Validation = ValidationMode.Skip });

        for (int i = 0; i < missingTextureNames.Count; i++)
        {
            Logs.WriteWarning($"Model '{sourceFilePath}': texture '{missingTextureNames[i]}' was not found; a white placeholder was embedded in its place.");
            missing?.Add(missingTextureNames[i]);
        }

        warning = null;
        if (removedMorphTargets > 0)
        {
            warning = $"'{Path.GetFileName(sourceFilePath)}': {removedMorphTargets} morph target(s), counted on each mesh, were not imported. "
                      + "Morph targets are kept only from a .gltf or a .glb of a static model.";
            Logs.WriteWarning(warning);
        }

        return destinationGlbPath;
    }

    // The only call of the native export: it is not made with a morph target left, so that a mistake here fails the import
    // instead of ending the process.
    private static ExportDataBlob? ExportToGlb(AssimpContext context, Assimp.Scene scene)
    {
        if (scene.Meshes.Any(mesh => mesh.HasMeshAnimationAttachments))
        {
            throw new InvalidOperationException("The scene still has morph targets, which the Assimp export cannot write.");
        }

        return context.ExportToBlob(scene, GlbExportFormatId);
    }

    // AssimpNetter 6.0 writes the morph targets of a scene as an array of structures where Assimp reads an array of pointers: the
    // export of any of them ends the process with an access violation, which nothing catches. Returns how many were removed.
    internal static int RemoveMorphTargets(Assimp.Scene scene)
    {
        int removed = 0;
        foreach (var mesh in scene.Meshes)
        {
            removed += mesh.MeshAnimationAttachments.Count;
            mesh.MeshAnimationAttachments.Clear();
        }

        if (removed == 0)
        {
            return 0;
        }

        // The channels of the targets go with them, and an animation that had no other channel.
        for (int i = scene.Animations.Count - 1; i >= 0; i--)
        {
            var animation = scene.Animations[i];
            animation.MeshAnimationChannels.Clear();
            animation.MeshMorphAnimationChannels.Clear();
            if (animation.NodeAnimationChannels.Count == 0)
            {
                scene.Animations.RemoveAt(i);
            }
        }

        return removed;
    }

    private static ConvertedMaterial[] ReadMaterialProperties(Assimp.Scene scene, string sourceFilePath)
    {
        string extension = Path.GetExtension(sourceFilePath);
        bool isGltf = extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".glb", StringComparison.OrdinalIgnoreCase);
        var result = new ConvertedMaterial[scene.MaterialCount];

        for (int i = 0; i < result.Length; i++)
        {
            var material = scene.Materials[i];
            string name = string.IsNullOrWhiteSpace(material.Name) ? "<unnamed>" : material.Name;
            string context = $"Model '{sourceFilePath}', material '{name}' (index {i})";
            var baseColorProperty = material.GetNonTextureProperty("$clr.base");
            var diffuseColorProperty = material.GetNonTextureProperty("$clr.diffuse");
            if (baseColorProperty != null && diffuseColorProperty?.PropertyType == Assimp.PropertyType.String)
            {
                ReadNumericProperty(diffuseColorProperty, context);
            }

            var colorProperty = baseColorProperty ?? diffuseColorProperty;
            Vector4 color = Vector4.One;
            if (colorProperty != null)
            {
                float[] values = ReadNumericProperty(colorProperty, context);
                if (values.Length < 3)
                {
                    throw new InvalidDataException($"{context}: colour property '{colorProperty.Name}' has fewer than three components.");
                }

                color = new Vector4(values[0], values[1], values[2], values.Length >= 4 ? values[3] : 1f);
                ValidateUnitValue(color.X, context, "base colour red");
                ValidateUnitValue(color.Y, context, "base colour green");
                ValidateUnitValue(color.Z, context, "base colour blue");
                ValidateUnitValue(color.W, context, "base colour alpha");
            }

            var opacityProperty = material.GetNonTextureProperty("$mat.opacity");
            float opacity = 1f;
            if (opacityProperty != null)
            {
                float[] values = ReadNumericProperty(opacityProperty, context);
                if (values.Length == 0)
                {
                    throw new InvalidDataException($"{context}: opacity has no value.");
                }

                opacity = values[0];
                ValidateUnitValue(opacity, context, "opacity");
            }

            var roughnessProperty = material.GetNonTextureProperty("$mat.roughnessFactor");
            if (roughnessProperty != null)
            {
                float[] values = ReadNumericProperty(roughnessProperty, context);
                if (values.Length == 0 || !float.IsFinite(values[0]))
                {
                    throw new InvalidDataException($"{context}: roughness is missing or not finite.");
                }
            }

            var alphaModeProperty = material.GetNonTextureProperty("$mat.gltf.alphaMode");
            bool gltfDuplicate = isGltf && baseColorProperty != null && opacityProperty != null
                && alphaModeProperty != null && color.W == opacity;
            if (color.W < 1f && opacity < 1f && !gltfDuplicate)
            {
                throw new InvalidDataException(
                    $"{context}: colour alpha {Format(color.W)} and opacity {Format(opacity)} are both below 1; their relationship is ambiguous.");
            }

            color.W = color.W < 1f ? color.W : opacity;
            AlphaMode alphaMode;
            if (alphaModeProperty == null)
            {
                alphaMode = color.W < 1f ? AlphaMode.BLEND : AlphaMode.OPAQUE;
            }
            else
            {
                if (alphaModeProperty.PropertyType != Assimp.PropertyType.String)
                {
                    throw new InvalidDataException($"{context}: alpha mode is not a string.");
                }

                string mode = alphaModeProperty.GetStringValue();
                alphaMode = mode switch
                {
                    "OPAQUE" => AlphaMode.OPAQUE,
                    "MASK" => AlphaMode.MASK,
                    "BLEND" => AlphaMode.BLEND,
                    _ => throw new InvalidDataException($"{context}: unsupported alpha mode '{mode}'.")
                };
            }

            result[i] = new ConvertedMaterial(name, color, alphaMode);
        }

        return result;
    }

    private static void RestoreMaterialProperties(ModelRoot model, ConvertedMaterial[] sourceMaterials, string sourceFilePath)
    {
        if (model.LogicalMaterials.Count != sourceMaterials.Length)
        {
            throw new InvalidDataException(
                $"Model '{sourceFilePath}': Assimp exported {model.LogicalMaterials.Count} materials from {sourceMaterials.Length} source materials.");
        }

        for (int i = 0; i < sourceMaterials.Length; i++)
        {
            var source = sourceMaterials[i];
            var material = model.LogicalMaterials[i];
            var color = material.FindChannel("BaseColor");
            if (color == null && source.BaseColor != Vector4.One)
            {
                // Initializing a missing PBR block clears known extensions; keep their original objects.
                var extensions = material.Extensions.ToArray();
                material.InitializePBRMetallicRoughness();
                foreach (var extension in extensions)
                {
                    if (!material.Extensions.Contains(extension))
                    {
                        material.SetExtension(extension);
                    }
                }

                color = material.FindChannel("BaseColor");
                if (color == null)
                {
                    throw new InvalidOperationException("Failed to create a glTF base colour channel.");
                }
            }

            if (color != null)
            {
                var colorChannel = color.Value;
                colorChannel.Color = source.BaseColor;
            }

            material.Alpha = source.Alpha;
            var metallicRoughness = material.FindChannel("MetallicRoughness");
            if (metallicRoughness == null)
            {
                continue;
            }

            var roughnessChannel = metallicRoughness.Value;
            float roughness = roughnessChannel.GetFactor("RoughnessFactor");
            if (!float.IsFinite(roughness))
            {
                throw new InvalidDataException(
                    $"Model '{sourceFilePath}', material '{source.Name}' (index {i}): roughness is not finite.");
            }

            float boundedRoughness = Math.Clamp(roughness, 0f, 1f);
            if (boundedRoughness != roughness)
            {
                roughnessChannel.SetFactor("RoughnessFactor", boundedRoughness);
                Logs.WriteWarning(
                    $"Model '{sourceFilePath}', material '{source.Name}' (index {i}): roughness {Format(roughness)} was clamped to {Format(boundedRoughness)}.");
            }
        }
    }

    private static float[] ReadNumericProperty(MaterialProperty property, string context)
    {
        if (property.PropertyType == Assimp.PropertyType.String)
        {
            string[] parts = property.GetStringValue().Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                throw new InvalidDataException($"{context}: property '{property.Name}' has no numeric value.");
            }

            var values = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]))
                {
                    throw new InvalidDataException($"{context}: property '{property.Name}' contains invalid numeric value '{parts[i]}'.");
                }
            }

            property.PropertyType = Assimp.PropertyType.Float;
            if (!property.SetFloatArrayValue(values))
            {
                throw new InvalidOperationException($"{context}: failed to normalize property '{property.Name}'.");
            }

            return values;
        }

        int elementSize = property.PropertyType switch
        {
            Assimp.PropertyType.Float or Assimp.PropertyType.Buffer or Assimp.PropertyType.Integer => sizeof(float),
            Assimp.PropertyType.Double => sizeof(double),
            _ => throw new InvalidDataException($"{context}: property '{property.Name}' has unsupported type '{property.PropertyType}'.")
        };
        byte[] data = property.RawData;
        if (data == null || data.Length % elementSize != 0)
        {
            throw new InvalidDataException($"{context}: property '{property.Name}' has invalid numeric data.");
        }

        var result = new float[data.Length / elementSize];
        for (int i = 0; i < result.Length; i++)
        {
            int offset = i * elementSize;
            result[i] = property.PropertyType switch
            {
                Assimp.PropertyType.Float or Assimp.PropertyType.Buffer => BitConverter.ToSingle(data, offset),
                Assimp.PropertyType.Double => (float)BitConverter.ToDouble(data, offset),
                Assimp.PropertyType.Integer => BitConverter.ToInt32(data, offset),
                _ => throw new InvalidOperationException("Unsupported numeric material property.")
            };
        }

        return result;
    }

    private static void ValidateUnitValue(float value, string context, string propertyName)
    {
        if (!float.IsFinite(value) || value < 0f || value > 1f)
        {
            throw new InvalidDataException($"{context}: {propertyName} {Format(value)} is outside the glTF range [0, 1].");
        }
    }

    private static string Format(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    private readonly record struct ConvertedMaterial(string Name, Vector4 BaseColor, AlphaMode Alpha);

    /// <summary>
    /// Returns a glTF/GLB path for <paramref name="sourceFilePath"/>: the file itself when it is
    /// already glTF/GLB, otherwise a converted sibling <c>.glb</c> created next to it.
    /// </summary>
    public static string EnsureGltf(string sourceFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceFilePath);

        string extension = Path.GetExtension(sourceFilePath);
        if (extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".glb", StringComparison.OrdinalIgnoreCase))
        {
            return sourceFilePath;
        }

        string destinationGlbPath = Path.ChangeExtension(sourceFilePath, ".glb");
        return Convert(sourceFilePath, destinationGlbPath);
    }

    // A 1x1 white PNG, embedded in place of a texture file that cannot be found: the glb cannot be
    // written with an image that has no content, and a missing texture must not lose the model.
    private static readonly byte[] MissingTexturePlaceholder = System.Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private static ArraySegment<byte> ResolveAsset(string assetName, string sourceDirectory, List<string> missingTextureNames)
    {
        // External textures referenced by an absolute path, as DCC tools often write them.
        if (Path.IsPathRooted(assetName) && File.Exists(assetName))
        {
            return new ArraySegment<byte>(File.ReadAllBytes(assetName));
        }

        // External textures: Assimp may reference them with an original sub-path (e.g. "kid/Tex.png")
        // that does not exist on disk; resolve by file name from the source asset's directory.
        if (!string.IsNullOrWhiteSpace(sourceDirectory))
        {
            string byNamePath = Path.Combine(sourceDirectory, Path.GetFileName(assetName));
            if (File.Exists(byNamePath))
            {
                return new ArraySegment<byte>(File.ReadAllBytes(byNamePath));
            }
        }

        if (Path.GetExtension(assetName).Equals(".bin", StringComparison.OrdinalIgnoreCase))
        {
            return new ArraySegment<byte>(Array.Empty<byte>());
        }

        missingTextureNames.Add(assetName);
        return new ArraySegment<byte>(MissingTexturePlaceholder);
    }
}
