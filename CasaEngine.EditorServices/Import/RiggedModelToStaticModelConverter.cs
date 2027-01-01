using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets.Animations;
using CasaEngine.Framework.Assets.Loaders;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Text.RegularExpressions;

namespace CasaEngine.EditorServices.Import;

/// <summary>
/// Builds the static model the editor import writes from a model read by <see cref="GltfRiggedModelReader"/>, the reader of the
/// runtime (ADR-0298). The reader must have read the meshes no node uses and the materials no primitive uses
/// (<see cref="GltfRiggedModelReader.ReadUnplacedMeshes"/>, <see cref="GltfRiggedModelReader.ReadUnusedMaterials"/>).
/// The output is the one the former static glTF reader gave: one mesh per glTF primitive, in the order of the glTF meshes and
/// shared by the nodes that use it, readable mesh and material names, imported material metadata and external texture paths.
/// </summary>
internal static class RiggedModelToStaticModelConverter
{
    private const float DefaultSpecularPower = 16.0f;
    private const float MaxSupportedSpecularPower = 128.0f;
    private const string StaticRootName = "Root";
    private static readonly Regex MaterialPrefixRegex = new(@"^Material_+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex NumericPrefixRegex = new(@"^\d+_+", RegexOptions.Compiled);
    private static readonly Regex MaterialSuffixRegex = new(@"Sub\d+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <param name="riggedModel">The model as read.</param>
    /// <param name="modelFilePath">The file the model was read from: names the model and resolves external texture paths.</param>
    /// <param name="legacyMaterialImportProfile">Applied to each imported material; null for the neutral profile.</param>
    /// <returns>
    /// Null, with the error logged, when a node of the model has a matrix without a translation, rotation and scale form (a skewed
    /// matrix, which glTF forbids): a static model node stores its transform as TRS.
    /// </returns>
    public static StaticModelImportResult? Convert(
        RiggedModel riggedModel,
        string modelFilePath,
        ILegacyMaterialImportProfile? legacyMaterialImportProfile)
    {
        ArgumentNullException.ThrowIfNull(riggedModel);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelFilePath);

        if (FindNodeWithoutSourceTransform(riggedModel.RootNodeOfTree) is { } skewedNode)
        {
            Logs.WriteError($"Static model import of '{modelFilePath}': the matrix of node '{skewedNode.SourceName}' has no translation, rotation and scale form (it is skewed), which a static model node needs. Nothing is imported.");
            return null;
        }

        var model = new StaticModel
        {
            Name = Path.GetFileNameWithoutExtension(modelFilePath),
        };

        var embeddedImages = new Dictionary<string, StaticModelEmbeddedImage>(StringComparer.OrdinalIgnoreCase);
        var importedMaterials = BuildMaterials(riggedModel, modelFilePath, legacyMaterialImportProfile ?? NeutralLegacyMaterialImportProfile.Instance, embeddedImages);
        var engineMeshIndicesBySourceMesh = BuildMeshes(riggedModel, model, importedMaterials);

        var sourceMeshByNode = new Dictionary<RiggedModel.RiggedModelNode, int>();
        foreach (var mesh in riggedModel.Meshes ?? Array.Empty<RiggedModel.RiggedModelMesh>())
        {
            if (mesh.NodeRefContainingAnimatedTransform != null)
            {
                sourceMeshByNode.TryAdd(mesh.NodeRefContainingAnimatedTransform, mesh.SourceMeshIndex);
            }
        }

        var root = riggedModel.RootNodeOfTree;
        var drawnNodes = new Dictionary<RiggedModel.RiggedModelNode, List<StaticModelNode>>();
        if (root != null)
        {
            var usedSlotNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (root.Name == GltfRiggedModelReader.SyntheticRootName && root.Parent == null)
            {
                // The scene has no single top-level node: the reader added a root, the static model names it Root.
                var staticRoot = new StaticModelNode { Name = StaticRootName };
                foreach (var child in root.Children)
                {
                    staticRoot.Children.Add(BuildNode(child, model, sourceMeshByNode, engineMeshIndicesBySourceMesh, importedMaterials, usedSlotNames, drawnNodes));
                }

                model.RootNode = staticRoot;
            }
            else
            {
                model.RootNode = BuildNode(root, model, sourceMeshByNode, engineMeshIndicesBySourceMesh, importedMaterials, usedSlotNames, drawnNodes);
            }
        }

        AddMorphClips(riggedModel, model, drawnNodes, modelFilePath);
        StaticModelMaterialSlots.EnsureMetadata(model);

        var materialList = importedMaterials.Values.OrderBy(material => material.MaterialIndex).ToList();
        return new StaticModelImportResult(model, materialList) { EmbeddedImages = embeddedImages };
    }

    // ------------------------------------------------------------------
    //  Materials
    // ------------------------------------------------------------------

    private static SortedDictionary<int, StaticModelImportedMaterial> BuildMaterials(
        RiggedModel riggedModel,
        string modelFilePath,
        ILegacyMaterialImportProfile legacyMaterialImportProfile,
        Dictionary<string, StaticModelEmbeddedImage> embeddedImages)
    {
        var sourceMaterials = new SortedDictionary<int, RiggedModelMaterial>();
        void Add(RiggedModelMaterial? material)
        {
            if (material != null && material.SourceIndex >= 0)
            {
                sourceMaterials.TryAdd(material.SourceIndex, material);
            }
        }

        foreach (var mesh in riggedModel.Meshes ?? Array.Empty<RiggedModel.RiggedModelMesh>())
        {
            Add(mesh.ImportedMaterial);
        }

        foreach (var mesh in riggedModel.UnplacedMeshes)
        {
            Add(mesh.ImportedMaterial);
        }

        // The static renderer has its own materials: the mark has no effect there (ADR-0607), the author of the model is told.
        foreach (var (index, material) in sourceMaterials)
        {
            if (material.Unlit)
            {
                string name = string.IsNullOrEmpty(material.Name) ? $"#{index}" : $"'{material.Name}'";
                Logs.WriteWarning($"Static model '{modelFilePath}': material {name} is marked unlit (KHR_materials_unlit), but an imported static model stays lit.");
            }
        }

        foreach (var material in riggedModel.UnusedMaterials)
        {
            Add(material);
        }

        var result = new SortedDictionary<int, StaticModelImportedMaterial>();
        foreach (var (index, material) in sourceMaterials)
        {
            var importedMaterial = new StaticModelImportedMaterial
            {
                MaterialIndex = index,
                Name = material.Name ?? string.Empty,
                DisplayName = BuildMaterialDisplayName(material, index, modelFilePath),
                DiffuseTextureFilePath = ResolveTexturePath(material.BaseColorTexture, modelFilePath, embeddedImages),
                NormalTextureFilePath = ResolveTexturePath(material.NormalTexture, modelFilePath, embeddedImages),
                AmbientColor = Vector3.Zero,
                DiffuseColor = new Color(
                    ClampByte(material.BaseColorFactor.X),
                    ClampByte(material.BaseColorFactor.Y),
                    ClampByte(material.BaseColorFactor.Z),
                    ClampByte(material.BaseColorFactor.W)),
                EmissiveColor = material.EmissiveFactor,
                SpecularColor = new Vector3(0.5f),
                SpecularPower = material.HasMetallicRoughness
                    ? ConvertRoughnessToSpecularPower(material.RoughnessFactor)
                    : DefaultSpecularPower,
                MetallicFactor = Math.Clamp(material.MetallicFactor, 0.0f, 1.0f),
                RoughnessFactor = Math.Clamp(material.RoughnessFactor, 0.0f, 1.0f),
                MetallicRoughnessTextureFilePath = ResolveTexturePath(material.MetallicRoughnessTexture, modelFilePath, embeddedImages),
                OcclusionTextureFilePath = ResolveTexturePath(material.OcclusionTexture, modelFilePath, embeddedImages),
                EmissiveTextureFilePath = ResolveTexturePath(material.EmissiveTexture, modelFilePath, embeddedImages),
                NormalScale = material.NormalScale,
                OcclusionStrength = material.OcclusionStrength,
                ClearCoatFactor = Math.Clamp(material.ClearCoatFactor, 0.0f, 1.0f),
                ClearCoatRoughnessFactor = Math.Clamp(material.ClearCoatRoughnessFactor, 0.0f, 1.0f),
                AlphaMode = material.AlphaMode switch
                {
                    RiggedMaterialAlphaMode.Mask => StaticModelAlphaMode.Mask,
                    RiggedMaterialAlphaMode.Blend => StaticModelAlphaMode.Blend,
                    _ => StaticModelAlphaMode.Opaque,
                },
                AlphaCutoff = material.AlphaCutoff,
                DoubleSided = material.DoubleSided,
            };

            ApplyLegacyImportProfile(importedMaterial, modelFilePath, legacyMaterialImportProfile);
            result.Add(index, importedMaterial);
        }

        return result;
    }

    private static float ConvertRoughnessToSpecularPower(float roughness)
    {
        float clampedRoughness = Math.Clamp(roughness, 0.0f, 1.0f);
        if (clampedRoughness <= 0.0001f)
        {
            return MaxSupportedSpecularPower;
        }

        float exponent = (2.0f / (clampedRoughness * clampedRoughness)) - 2.0f;
        return Math.Clamp(exponent, 0.0f, MaxSupportedSpecularPower);
    }

    // An external image: its file. An embedded image (ADR-0299): a path next to the model, '<model>-image-<index>.png' or '.jpg'
    // after its bytes, that names no file; the import writes the bytes there. The display name of a material still comes from an
    // external image only (ResolveTextureFilePath), so it does not change.
    private static string? ResolveTexturePath(
        RiggedMaterialTexture? texture,
        string modelFilePath,
        Dictionary<string, StaticModelEmbeddedImage> embeddedImages)
    {
        var image = texture?.Image;
        if (image == null || !string.IsNullOrWhiteSpace(image.SourcePath))
        {
            return ResolveTextureFilePath(texture, modelFilePath);
        }

        byte[] content = image.CopyContent();
        string? extension = GetEmbeddedImageExtension(content);
        if (extension == null)
        {
            return null;
        }

        string path = Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(modelFilePath))!,
            $"{Path.GetFileNameWithoutExtension(modelFilePath)}-image-{image.ImageIndex}{extension}");
        embeddedImages.TryAdd(path, new StaticModelEmbeddedImage(image.ImageIndex, extension, content));
        return path;
    }

    // The runtime reader keeps only PNG and JPEG images; the signatures tell which.
    private static string? GetEmbeddedImageExtension(byte[] content)
    {
        if (content.Length >= 8 && content[0] == 0x89 && content[1] == 0x50 && content[2] == 0x4E && content[3] == 0x47)
        {
            return ".png";
        }

        if (content.Length >= 3 && content[0] == 0xFF && content[1] == 0xD8 && content[2] == 0xFF)
        {
            return ".jpg";
        }

        return null;
    }

    // Only an external image has a file path; an embedded image has none.
    private static string? ResolveTextureFilePath(RiggedMaterialTexture? texture, string modelFilePath)
    {
        string? sourcePath = texture?.Image?.SourcePath;
        if (string.IsNullOrWhiteSpace(sourcePath))
        {
            return null;
        }

        if (File.Exists(sourcePath))
        {
            return Path.GetFullPath(sourcePath);
        }

        string modelDirectory = Path.GetDirectoryName(modelFilePath)!;
        string candidate = Path.Combine(modelDirectory, Path.GetFileName(sourcePath));
        return File.Exists(candidate) ? Path.GetFullPath(candidate) : null;
    }

    private static string BuildMaterialDisplayName(RiggedModelMaterial material, int materialIndex, string modelFilePath)
    {
        string materialName = SanitizeMaterialDisplayName(material.Name);
        if (!string.IsNullOrWhiteSpace(materialName))
        {
            return materialName;
        }

        string? diffuseTexturePath = ResolveTextureFilePath(material.BaseColorTexture, modelFilePath);
        if (!string.IsNullOrWhiteSpace(diffuseTexturePath))
        {
            return SanitizeDisplayName(Path.GetFileNameWithoutExtension(diffuseTexturePath));
        }

        return $"Material {materialIndex + 1}";
    }

    private static void ApplyLegacyImportProfile(
        StaticModelImportedMaterial importedMaterial,
        string modelFilePath,
        ILegacyMaterialImportProfile legacyMaterialImportProfile)
    {
        string modelName = Path.GetFileNameWithoutExtension(modelFilePath);
        var interpretation = legacyMaterialImportProfile.Interpret(new LegacyMaterialImportContext(
            SourceAssetPath: modelFilePath,
            SourceAssetName: modelName,
            ImportedMaterial: importedMaterial));

        importedMaterial.SurfaceIntent = interpretation.SurfaceIntent;
        importedMaterial.AlphaCutoutHint = interpretation.AlphaCutout;
        importedMaterial.BrightAmbientHint = interpretation.BrightAmbient;
        importedMaterial.UsesReflection |= interpretation.Reflection;
    }

    private static byte ClampByte(float value)
    {
        float scaled = value <= 1.0f ? value * 255.0f : value;
        scaled = Math.Clamp(scaled, 0.0f, 255.0f);
        return (byte)scaled;
    }

    // ------------------------------------------------------------------
    //  Geometry
    // ------------------------------------------------------------------

    // One engine mesh per glTF primitive, in the order of the glTF meshes and primitives; a primitive the reader built for
    // several nodes is kept once.
    private static Dictionary<int, List<int>> BuildMeshes(
        RiggedModel riggedModel,
        StaticModel model,
        IReadOnlyDictionary<int, StaticModelImportedMaterial> importedMaterials)
    {
        var sourceMeshes = new SortedDictionary<(int Mesh, int Primitive), RiggedModel.RiggedModelMesh>();
        foreach (var mesh in (riggedModel.Meshes ?? Array.Empty<RiggedModel.RiggedModelMesh>()).Concat(riggedModel.UnplacedMeshes))
        {
            if (mesh.SourceMeshIndex < 0 || mesh.SourcePrimitiveIndex < 0)
            {
                Logs.WriteWarning("Static model import: a mesh without a glTF source index is left out of the static model.");
                continue;
            }

            sourceMeshes.TryAdd((mesh.SourceMeshIndex, mesh.SourcePrimitiveIndex), mesh);
        }

        var engineMeshIndicesBySourceMesh = new Dictionary<int, List<int>>();
        foreach (var ((sourceMeshIndex, _), mesh) in sourceMeshes)
        {
            if (!engineMeshIndicesBySourceMesh.TryGetValue(sourceMeshIndex, out var indices))
            {
                indices = new List<int>();
                engineMeshIndicesBySourceMesh.Add(sourceMeshIndex, indices);
            }

            indices.Add(model.Meshes.Count);
            model.Meshes.Add(BuildMesh(mesh, importedMaterials));
        }

        return engineMeshIndicesBySourceMesh;
    }

    private static StaticModelMesh BuildMesh(RiggedModel.RiggedModelMesh source, IReadOnlyDictionary<int, StaticModelImportedMaterial> importedMaterials)
    {
        var modelMesh = new StaticModelMesh
        {
            Name = source.NameOfMesh ?? string.Empty,
            MaterialIndex = source.MaterialIndex,
        };

        var sourceVertices = source.Vertices ?? Array.Empty<VertexPositionTextureNormalTangentWeights>();
        var indices = new uint[source.Indices?.Length ?? 0];
        for (int i = 0; i < indices.Length; i++)
        {
            indices[i] = (uint)source.Indices![i];
        }

        if (source.SourceTangents != null && source.SourceTangents.Length == sourceVertices.Length)
        {
            var vertices = new VertexPositionNormalTextureTangent[sourceVertices.Length];
            for (int k = 0; k < vertices.Length; k++)
            {
                var tangent = source.SourceTangents[k];
                var xyz = new Vector3(tangent.X, tangent.Y, tangent.Z);
                if (xyz.LengthSquared() > 1e-12f)
                {
                    xyz = Vector3.Normalize(xyz);
                }

                vertices[k] = new VertexPositionNormalTextureTangent(
                    sourceVertices[k].Position,
                    sourceVertices[k].Normal,
                    sourceVertices[k].TextureCoordinate,
                    new Vector4(xyz, tangent.W));
            }

            modelMesh.SetData(vertices, indices);
        }
        else
        {
            var vertices = new VertexPositionNormalTexture[sourceVertices.Length];
            for (int k = 0; k < vertices.Length; k++)
            {
                vertices[k].Position = sourceVertices[k].Position;
                vertices[k].Normal = sourceVertices[k].Normal;
                vertices[k].TextureCoordinate = sourceVertices[k].TextureCoordinate;
            }

            modelMesh.SetData(vertices, indices);
        }

        if (source.HasVertexColors)
        {
            //  The reader already holds them as display colours (ADR-0157): no other encoding.
            var colors = new Color[sourceVertices.Length];
            for (int k = 0; k < colors.Length; k++)
            {
                colors[k] = VertexColorBytes.Round(sourceVertices[k].Color);
            }

            modelMesh.SetColors(colors);
        }

        // The vertices are those of the source, in the same order: so are the indices of the targets.
        modelMesh.SetMorphTargets(source.MorphTargets.ToArray());

        if (importedMaterials.TryGetValue(modelMesh.MaterialIndex, out var material))
        {
            modelMesh.DiffuseTextureFilePath = material.DiffuseTextureFilePath;
        }

        return modelMesh;
    }

    private static RiggedModel.RiggedModelNode? FindNodeWithoutSourceTransform(RiggedModel.RiggedModelNode? node)
    {
        if (node == null)
        {
            return null;
        }

        if (!node.HasSourceTransform)
        {
            return node;
        }

        foreach (var child in node.Children)
        {
            if (FindNodeWithoutSourceTransform(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static StaticModelNode BuildNode(
        RiggedModel.RiggedModelNode source,
        StaticModel model,
        IReadOnlyDictionary<RiggedModel.RiggedModelNode, int> sourceMeshByNode,
        IReadOnlyDictionary<int, List<int>> engineMeshIndicesBySourceMesh,
        IReadOnlyDictionary<int, StaticModelImportedMaterial> importedMaterials,
        HashSet<string> usedSlotNames,
        Dictionary<RiggedModel.RiggedModelNode, List<StaticModelNode>> drawnNodes)
    {
        var node = new StaticModelNode
        {
            Name = source.SourceName ?? string.Empty,
            Position = source.SourceTranslation,
            Rotation = source.SourceRotation,
            Scale = source.SourceScale,
        };

        if (sourceMeshByNode.TryGetValue(source, out int sourceMeshIndex)
            && engineMeshIndicesBySourceMesh.TryGetValue(sourceMeshIndex, out var meshIndices)
            && meshIndices.Count > 0)
        {
            StaticMorphWeights restWeights = StaticMorphWeights.FromDense(source.MorphWeights);
            var drawn = new List<StaticModelNode> { node };
            drawnNodes.Add(source, drawn);
            node.MeshIndex = meshIndices[0];
            node.MorphWeights = restWeights;
            ApplyReadableMeshName(model, node.MeshIndex, node.Name, usedSlotNames, importedMaterials, 0);

            for (int i = 1; i < meshIndices.Count; i++)
            {
                int meshIndex = meshIndices[i];
                string slotName = ApplyReadableMeshName(model, meshIndex, node.Name, usedSlotNames, importedMaterials, i);
                var primitiveNode = new StaticModelNode { Name = slotName, MeshIndex = meshIndex, MorphWeights = restWeights };
                node.Children.Add(primitiveNode);
                drawn.Add(primitiveNode);
            }
        }

        foreach (var child in source.Children)
        {
            node.Children.Add(BuildNode(child, model, sourceMeshByNode, engineMeshIndicesBySourceMesh, importedMaterials, usedSlotNames, drawnNodes));
        }

        return node;
    }

    // ------------------------------------------------------------------
    //  Morph clips (ADR-0410)
    // ------------------------------------------------------------------

    // A glTF node is one static node a primitive, and all of them follow the weights of the node: one channel names them all.
    private static void AddMorphClips(
        RiggedModel riggedModel,
        StaticModel model,
        IReadOnlyDictionary<RiggedModel.RiggedModelNode, List<StaticModelNode>> drawnNodes,
        string modelFilePath)
    {
        if (riggedModel.MorphWeightClips.Count == 0)
        {
            return;
        }

        var paths = StaticModelNodePaths.Build(model.RootNode).ToDictionary(entry => entry.Node, entry => entry.Path);
        var usedNames = new HashSet<string>(StringComparer.Ordinal);
        for (int index = 0; index < riggedModel.MorphWeightClips.Count; index++)
        {
            RiggedMorphWeightClip source = riggedModel.MorphWeightClips[index];
            var channels = new List<StaticMorphChannel>();
            foreach (RiggedMorphWeightChannel channel in source.Channels)
            {
                if (drawnNodes.TryGetValue(channel.Node, out var nodes))
                {
                    channels.Add(new StaticMorphChannel(
                        nodes.ConvertAll(node => paths[node]), channel.Interpolation, KeepIncreasingKeys(channel, source.Name, modelFilePath)));
                }
            }

            // An effect names the clip it plays: every clip has a name, and its own.
            string name = string.IsNullOrWhiteSpace(source.Name) ? $"clip{index + 1}" : source.Name;
            model.MorphClips.Add(new StaticMorphClip(MakeUnique(name, usedNames), source.DurationSeconds, channels));
        }
    }

    private static StaticMorphKey[] KeepIncreasingKeys(RiggedMorphWeightChannel channel, string clipName, string modelFilePath)
    {
        var keys = new List<StaticMorphKey>(channel.Keys.Length);
        foreach (StaticMorphKey key in channel.Keys)
        {
            if (keys.Count == 0 || key.Time > keys[^1].Time)
            {
                keys.Add(key);
            }
        }

        if (keys.Count != channel.Keys.Length)
        {
            Logs.WriteWarning($"Static model import of '{modelFilePath}': the weights of node '{channel.Node.Name}' in animation '{clipName}' have {channel.Keys.Length - keys.Count} key(s) that do not come after the key before them; they are left out.");
        }

        return keys.ToArray();
    }

    // ------------------------------------------------------------------
    //  Readable naming
    // ------------------------------------------------------------------

    private static string ApplyReadableMeshName(
        StaticModel model,
        int meshIndex,
        string nodeName,
        HashSet<string> usedSlotNames,
        IReadOnlyDictionary<int, StaticModelImportedMaterial> importedMaterials,
        int slotIndex)
    {
        var mesh = model.Meshes[meshIndex];
        string materialName = importedMaterials.TryGetValue(mesh.MaterialIndex, out var material)
            ? material.DisplayName
            : string.Empty;

        string baseSlotName = BuildReadableSlotName(nodeName, mesh.Name, materialName, slotIndex);
        string uniqueSlotName = MakeUnique(baseSlotName, usedSlotNames);
        mesh.Name = uniqueSlotName;
        mesh.SlotName = uniqueSlotName;
        return uniqueSlotName;
    }

    private static string BuildReadableSlotName(string nodeName, string meshName, string materialName, int slotIndex)
    {
        string baseName = SanitizeDisplayName(nodeName);
        if (string.IsNullOrWhiteSpace(baseName) || IsSyntheticMeshSuffix(baseName))
        {
            baseName = SanitizeDisplayName(meshName);
        }

        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = $"Mesh {slotIndex + 1}";
        }

        string cleanedMaterialName = SanitizeMaterialDisplayName(materialName);
        if (string.IsNullOrWhiteSpace(cleanedMaterialName)
            || baseName.Contains(cleanedMaterialName, StringComparison.OrdinalIgnoreCase))
        {
            return baseName;
        }

        return $"{baseName} [{cleanedMaterialName}]";
    }

    private static string SanitizeMaterialDisplayName(string? materialName)
    {
        if (string.IsNullOrWhiteSpace(materialName))
        {
            return string.Empty;
        }

        string sanitized = materialName.Trim();
        sanitized = MaterialPrefixRegex.Replace(sanitized, string.Empty);
        sanitized = NumericPrefixRegex.Replace(sanitized, string.Empty);
        sanitized = MaterialSuffixRegex.Replace(sanitized, string.Empty);
        return SanitizeDisplayName(sanitized);
    }

    private static string SanitizeDisplayName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return value.Replace('_', ' ').Trim();
    }

    private static bool IsSyntheticMeshSuffix(string value)
    {
        int index = value.LastIndexOf(" mesh", StringComparison.OrdinalIgnoreCase);
        if (index < 0 || index == value.Length - 1)
        {
            return false;
        }

        for (int i = index + 5; i < value.Length; i++)
        {
            if (!char.IsDigit(value[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static string MakeUnique(string baseName, HashSet<string> usedNames)
    {
        string candidate = baseName;
        int suffix = 2;

        while (!usedNames.Add(candidate))
        {
            candidate = $"{baseName} {suffix++}";
        }

        return candidate;
    }
}
