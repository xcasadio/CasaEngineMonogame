using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using EngineInterpolationMode = CasaEngine.Framework.Animations.AnimationInterpolationMode;
using GltfAnimation = SharpGLTF.Schema2.Animation;
using GltfInterpolationMode = SharpGLTF.Schema2.AnimationInterpolationMode;
using GltfMaterial = SharpGLTF.Schema2.Material;
using GltfMesh = SharpGLTF.Schema2.Mesh;
using GltfModelRoot = SharpGLTF.Schema2.ModelRoot;
using GltfNode = SharpGLTF.Schema2.Node;
using GltfPrimitive = SharpGLTF.Schema2.MeshPrimitive;
using GltfSkin = SharpGLTF.Schema2.Skin;
using Quaternion = Microsoft.Xna.Framework.Quaternion;
using Vector2 = Microsoft.Xna.Framework.Vector2;
using Vector3 = Microsoft.Xna.Framework.Vector3;
using Vector4 = Microsoft.Xna.Framework.Vector4;

namespace CasaEngine.Framework.Assets.Animations;

/// <summary>
/// Reads a glTF/GLB file into a <see cref="RiggedModel"/> using SharpGLTF.
/// Populates the same raw structures the legacy Assimp <see cref="RiggedModelLoader"/>
/// produces (node tree, flat node/bone lists, inverse-bind offset matrices, skinned
/// mesh vertices, and <see cref="RiggedModel.OriginalAnimations"/>), then calls
/// <see cref="RiggedModel.InitializeRuntimeAnimation"/> so the existing skeleton/clip
/// construction is reused unchanged.
/// <para/>
/// Conventions: SharpGLTF exposes <see cref="System.Numerics.Matrix4x4"/> in the same
/// row-vector layout as XNA, so matrices are copied field-for-field with NO transpose
/// (unlike the Assimp path which used <c>ToMonoGameTransposed()</c>). Triangle winding
/// is reversed once to match the legacy <c>FlipWindingOrder</c>; UVs are not flipped.
/// Non-glTF formats must be converted to glTF first (editor side, AssimpNetter).
/// </summary>
public sealed class GltfRiggedModelReader
{
    private readonly AssetContentManager _assetContentManager;
    private readonly Effect _effectToUse;
    private const int DefaultAnimatedFramesPerSecondLod = 24;
    private const float AddedLoopingDuration = 0.5f;

    /// <summary>
    /// Key of an animation's <c>extras</c> that gives its duration in seconds (ADR-0350), when it differs from the time of
    /// its last key: N keys sampled at a rate then loop N - 1 to 0 without a repeated end key.
    /// </summary>
    public const string DurationSecondsKey = "duration_seconds";

    /// <summary>
    /// Key of the optional <c>extras</c> of a glTF node: a boolean, true for an attach point (ADR-0395). A joint of the skin
    /// that declares it keeps its palette index and is not a skeleton bone. Absent, or false, declares nothing.
    /// </summary>
    public const string AttachPointKey = "attach_point";

    /// <summary>The name of the root the reader adds when the scene has no single top-level node.</summary>
    internal const string SyntheticRootName = "__GltfRoot__";

    public GltfRiggedModelReader(AssetContentManager content = null, Effect defaultEffect = null)
    {
        _assetContentManager = content;
        _effectToUse = defaultEffect;
    }

    /// <summary>
    /// Also reads the meshes no node of the scene uses, into <see cref="RiggedModel.UnplacedMeshes"/>. False by default: the
    /// runtime does not draw them. A mesh whose material the reader refuses is left out with a warning.
    /// </summary>
    public bool ReadUnplacedMeshes { get; set; }

    /// <summary>
    /// Also reads the materials no read primitive uses, into <see cref="RiggedModel.UnusedMaterials"/>. False by default. A
    /// material the reader refuses is left out with a warning: the file stays readable, as it is without this option.
    /// </summary>
    public bool ReadUnusedMaterials { get; set; }

    /// <summary>
    /// Also reads the morph targets of the meshes and the animations of their weights (ADR-0410), into
    /// <see cref="RiggedModel.RiggedModelMesh.MorphTargets"/> and <see cref="RiggedModel.MorphWeightClips"/>, for a file that has no
    /// skeleton and no animation of anything but weights; its animations are then not in
    /// <see cref="RiggedModel.OriginalAnimations"/>. Any other file is read as without this option, with a warning when it has
    /// targets. False by default.
    /// </summary>
    public bool ReadMorphTargets { get; set; }

    public bool IsFileSupported(string fileName)
    {
        string extension = Path.GetExtension(fileName);
        return extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".glb", StringComparison.OrdinalIgnoreCase);
    }

    public RiggedModel LoadAsset(string filePath, AssetContentManager content)
    {
        return LoadAssetInternal(filePath, content ?? _assetContentManager);
    }

    public RiggedModel LoadAsset(string filePath)
    {
        return LoadAssetInternal(filePath, _assetContentManager);
    }

    private RiggedModel LoadAssetInternal(string filePath, AssetContentManager content)
    {
        filePath = ResolveModelPath(filePath);

        GltfModelRoot root;
        try
        {
            root = GltfModelRoot.Load(filePath, new SharpGLTF.Schema2.ReadSettings
            {
                Validation = SharpGLTF.Validation.ValidationMode.Skip
            });
        }
        catch (Exception ex)
        {
            Logs.WriteException(ex);
            return null;
        }

        if (!GltfRiggedMaterialReader.ValidateExtensions(root, filePath))
        {
            return null;
        }

        var model = new RiggedModel();
        if (_effectToUse != null)
        {
            model.Effect = _effectToUse;
        }

        var materials = new GltfRiggedMaterialReader(filePath, content?.GraphicsDevice, model, root);
        bool loaded = false;
        try
        {
            if (!PopulateModel(model, root, materials, filePath))
            {
                return null;
            }

            loaded = true;
            return model;
        }
        finally
        {
            if (!loaded)
            {
                model.Dispose();
            }
        }
    }

    private bool PopulateModel(RiggedModel model, GltfModelRoot root, GltfRiggedMaterialReader materials, string filePath)
    {
        // Collect every skin joint and its inverse-bind matrix (first occurrence wins).
        var inverseBindByJoint = new Dictionary<GltfNode, Matrix>();
        foreach (var skin in root.LogicalSkins)
        {
            for (int jointIndex = 0; jointIndex < skin.JointsCount; jointIndex++)
            {
                var (joint, inverseBind) = skin.GetJoint(jointIndex);
                if (joint != null && !inverseBindByJoint.ContainsKey(joint))
                {
                    inverseBindByJoint[joint] = ToXna(inverseBind);
                }
            }
        }

        // Index 0 of the palette is a dummy bone, so it holds one joint less than it has slots. Checked before anything
        // writes into the arrays of that size.
        int jointLimit = model.MaxGlobalBones - 1;
        if (inverseBindByJoint.Count > jointLimit)
        {
            Logs.WriteError($"glTF model \"{filePath}\" has {inverseBindByJoint.Count} joints; a skinned model holds at most {jointLimit}.");
            return false;
        }

        // Bone palette index 0 is a dummy, exactly like the Assimp loader.
        CreateDummyFlatListNodeZero(model);

        var nodeNames = NameNodes(root, filePath);
        var nodeMap = new Dictionary<GltfNode, RiggedModel.RiggedModelNode>();
        var meshNodes = new List<(GltfNode GltfNode, RiggedModel.RiggedModelNode ModelNode)>();

        var scene = root.DefaultScene ?? (root.LogicalScenes.Count > 0 ? root.LogicalScenes[0] : null);
        var topLevelNodes = scene != null ? scene.VisualChildren.ToList() : new List<GltfNode>();

        if (topLevelNodes.Count == 1)
        {
            // Use the single top-level node as the model root directly (Assimp wraps scenes in one
            // "RootNode"); adding a synthetic wrapper would duplicate that node's name.
            var rootNode = new RiggedModel.RiggedModelNode { IsTheRootNode = true };
            model.RootNodeOfTree = rootNode;
            if (!BuildNodeRecursive(model, rootNode, topLevelNodes[0], inverseBindByJoint, nodeNames, nodeMap, meshNodes, filePath))
            {
                return false;
            }
        }
        else
        {
            // Multiple top-level nodes: wrap them under a synthetic, uniquely-named root.
            var rootNode = new RiggedModel.RiggedModelNode
            {
                Name = SyntheticRootName,
                IsTheRootNode = true,
            };
            model.RootNodeOfTree = rootNode;
            model.FlatListToAllNodes.Add(rootNode);
            model.NumberOfNodesInUse++;

            foreach (var gltfNode in topLevelNodes)
            {
                var childNode = new RiggedModel.RiggedModelNode { Parent = rootNode };
                rootNode.Children.Add(childNode);
                if (!BuildNodeRecursive(model, childNode, gltfNode, inverseBindByJoint, nodeNames, nodeMap, meshNodes, filePath))
                {
                    return false;
                }
            }
        }

        GltfMorphReader morph = null;
        if (ReadMorphTargets && GltfMorphReader.HasTargets(root))
        {
            if (model.NumberOfBonesInUse > 1 || !root.LogicalAnimations.All(GltfMorphReader.IsWeightsOnly))
            {
                Logs.WriteWarning($"glTF model \"{filePath}\" has a skeleton or an animation of its nodes: its morph targets are not read.");
            }
            else
            {
                morph = new GltfMorphReader(filePath);
            }
        }

        // Meshes are built after the whole tree so every bone already owns a palette index.
        var meshList = new List<RiggedModel.RiggedModelMesh>();
        foreach (var (gltfNode, modelNode) in meshNodes)
        {
            if (!BuildMeshesForNode(gltfNode, modelNode, nodeMap, meshList, materials, morph))
            {
                return false;
            }
        }
        model.Meshes = meshList.ToArray();

        if (ReadUnplacedMeshes)
        {
            ReadMeshesWithoutNode(model, root, meshNodes, materials, morph, filePath);
        }

        if (ReadUnusedMaterials)
        {
            ReadMaterialsWithoutPrimitive(model, root, materials, filePath);
        }

        if (morph != null)
        {
            // Every animation of the file moves weights only: none of them is an animation of the nodes.
            morph.ReportIgnoredAttributes();
            if (morph.ReadClips(root, nodeMap) is not { } clips)
            {
                return false;
            }

            model.MorphWeightClips.AddRange(clips);
        }
        else if (!BuildOriginalAnimations(model, root, nodeMap, filePath))
        {
            return false;
        }

        model.InitializeRuntimeAnimation();
        return true;
    }

    private void ReadMeshesWithoutNode(
        RiggedModel model,
        GltfModelRoot root,
        List<(GltfNode GltfNode, RiggedModel.RiggedModelNode ModelNode)> meshNodes,
        GltfRiggedMaterialReader materials,
        GltfMorphReader morph,
        string filePath)
    {
        var placedMeshes = new HashSet<int>(meshNodes.Select(meshNode => meshNode.GltfNode.Mesh.LogicalIndex));
        foreach (var gltfMesh in root.LogicalMeshes)
        {
            if (placedMeshes.Contains(gltfMesh.LogicalIndex))
            {
                continue;
            }

            foreach (var primitive in gltfMesh.Primitives)
            {
                var mesh = BuildMesh(gltfMesh.Name, primitive, Array.Empty<int>(), materials, morph);
                if (mesh == null)
                {
                    Logs.WriteWarning($"glTF model \"{filePath}\": mesh {gltfMesh.LogicalIndex}, primitive {primitive.LogicalIndex}, that no node uses, is left out: its material is refused.");
                    continue;
                }

                model.UnplacedMeshes.Add(mesh);
            }
        }
    }

    private static void ReadMaterialsWithoutPrimitive(RiggedModel model, GltfModelRoot root, GltfRiggedMaterialReader materials, string filePath)
    {
        foreach (var gltfMaterial in root.LogicalMaterials)
        {
            if (materials.IsRead(gltfMaterial))
            {
                continue;
            }

            if (materials.TryRead(gltfMaterial, out var material))
            {
                model.UnusedMaterials.Add(material);
            }
            else
            {
                Logs.WriteWarning($"glTF model \"{filePath}\": material {gltfMaterial.LogicalIndex}, that no primitive uses, is left out: it is refused.");
            }
        }
    }

    /// <summary>
    /// The name of every node of the file (ADR-0291). The skeleton finds its joints by name and refuses an empty or duplicated
    /// one, but glTF does not require a node to have a name: a node with no name (absent, empty or white space) is named
    /// <c>node-&lt;index&gt;</c>, its index in the file, with <c>_&lt;n&gt;</c> appended when a name of the file or an earlier
    /// generated name already holds it. Named nodes keep their name.
    /// </summary>
    private static Dictionary<GltfNode, string> NameNodes(GltfModelRoot root, string filePath)
    {
        var names = new Dictionary<GltfNode, string>(root.LogicalNodes.Count);
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in root.LogicalNodes)
        {
            if (!string.IsNullOrWhiteSpace(node.Name))
            {
                names[node] = node.Name;
                taken.Add(node.Name);
            }
        }

        int unnamedCount = 0;
        foreach (var node in root.LogicalNodes)
        {
            if (names.ContainsKey(node))
            {
                continue;
            }

            string baseName = "node-" + node.LogicalIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string name = baseName;
            for (int suffix = 1; !taken.Add(name); suffix++)
            {
                name = baseName + "_" + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            names[node] = name;
            unnamedCount++;
        }

        if (unnamedCount > 0)
        {
            Logs.WriteInfo($"glTF model \"{filePath}\" has {unnamedCount} node(s) with no name; named them node-<index> (ADR-0291).");
        }

        return names;
    }

    private static void CreateDummyFlatListNodeZero(RiggedModel model)
    {
        var dummy = new RiggedModel.RiggedModelNode
        {
            Name = "DummyBone0",
            BoneShaderFinalTransformIndex = model.FlatListToBoneNodes.Count,
        };
        model.FlatListToBoneNodes.Add(dummy);
        model.NumberOfBonesInUse++;
    }

    private static bool TryReadSourceTransform(GltfNode gltfNode, RiggedModel.RiggedModelNode modelNode)
    {
        SharpGLTF.Transforms.AffineTransform sourceTransform;
        try
        {
            sourceTransform = gltfNode.LocalTransform.GetDecomposed();
        }
        catch (InvalidOperationException)
        {
            return false;
        }

        modelNode.SourceTranslation = new Vector3(sourceTransform.Translation.X, sourceTransform.Translation.Y, sourceTransform.Translation.Z);
        modelNode.SourceRotation = new Quaternion(sourceTransform.Rotation.X, sourceTransform.Rotation.Y, sourceTransform.Rotation.Z, sourceTransform.Rotation.W);
        modelNode.SourceScale = new Vector3(sourceTransform.Scale.X, sourceTransform.Scale.Y, sourceTransform.Scale.Z);
        return true;
    }

    private bool BuildNodeRecursive(
        RiggedModel model,
        RiggedModel.RiggedModelNode modelNode,
        GltfNode gltfNode,
        IReadOnlyDictionary<GltfNode, Matrix> inverseBindByJoint,
        IReadOnlyDictionary<GltfNode, string> nodeNames,
        Dictionary<GltfNode, RiggedModel.RiggedModelNode> nodeMap,
        List<(GltfNode, RiggedModel.RiggedModelNode)> meshNodes,
        string filePath)
    {
        modelNode.Name = nodeNames[gltfNode];
        modelNode.SourceName = gltfNode.Name ?? string.Empty;
        if (!TryReadAttachPoint(gltfNode, modelNode.Name, filePath, out bool isAttachPoint))
        {
            return false;
        }

        modelNode.IsDeclaredAttachPoint = isAttachPoint;

        // The TRS of the file (a matrix node: its decomposition), kept as read: decomposing LocalMatrix again would not give
        // back the same values. A matrix that has no TRS form (skewed; glTF forbids it) still loads through LocalMatrix, as
        // before: it only has no source TRS, which the static model import needs.
        modelNode.HasSourceTransform = TryReadSourceTransform(gltfNode, modelNode);

        var localMatrix = ToXna(gltfNode.LocalMatrix);
        modelNode.BindLocalTransformMg = localMatrix;
        modelNode.LocalTransformMg = localMatrix;
        nodeMap[gltfNode] = modelNode;

        if (inverseBindByJoint.TryGetValue(gltfNode, out var inverseBind))
        {
            modelNode.IsThisARealBone = true;
            modelNode.IsANodeAlongTheBoneRoute = true;
            modelNode.OffsetMatrixMg = inverseBind;
            MarkParentsNecessary(modelNode);
            modelNode.BoneShaderFinalTransformIndex = model.FlatListToBoneNodes.Count;
            model.FlatListToBoneNodes.Add(modelNode);
            model.NumberOfBonesInUse++;
        }

        if (gltfNode.Mesh != null && gltfNode.Mesh.Primitives.Count > 0)
        {
            modelNode.IsThisAMeshNode = true;
            modelNode.InvOffsetMatrixMg = Matrix.Invert(modelNode.LocalTransformMg);
            meshNodes.Add((gltfNode, modelNode));
        }

        model.FlatListToAllNodes.Add(modelNode);
        model.NumberOfNodesInUse++;

        foreach (var childGltfNode in gltfNode.VisualChildren)
        {
            var childNode = new RiggedModel.RiggedModelNode { Parent = modelNode };
            if (modelNode.IsANodeAlongTheBoneRoute)
            {
                childNode.IsANodeAlongTheBoneRoute = true;
            }

            modelNode.Children.Add(childNode);
            if (!BuildNodeRecursive(model, childNode, childGltfNode, inverseBindByJoint, nodeNames, nodeMap, meshNodes, filePath))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Whether <c>extras.attach_point</c> of <paramref name="node"/> declares an attach point (ADR-0395): false when absent. A
    /// value that is not a boolean is an error.
    /// </summary>
    private static bool TryReadAttachPoint(GltfNode node, string nodeName, string filePath, out bool isAttachPoint)
    {
        isAttachPoint = false;
        if (node.Extras is not System.Text.Json.Nodes.JsonObject extras
            || !extras.TryGetPropertyValue(AttachPointKey, out System.Text.Json.Nodes.JsonNode declared))
        {
            return true;
        }

        if (declared is not System.Text.Json.Nodes.JsonValue value || !value.TryGetValue(out isAttachPoint))
        {
            Logs.WriteError($"Rigged model '{filePath}', node '{nodeName}': extras.{AttachPointKey} '{declared?.ToJsonString()}' is not a boolean.");
            return false;
        }

        return true;
    }

    private static void MarkParentsNecessary(RiggedModel.RiggedModelNode node)
    {
        var parent = node.Parent;
        while (parent != null)
        {
            parent.IsThisNodeTransformNecessary = true;
            parent.IsANodeAlongTheBoneRoute = true;
            parent = parent.Parent;
        }
    }

    // ------------------------------------------------------------------
    //  Geometry + skinning
    // ------------------------------------------------------------------

    private bool BuildMeshesForNode(
        GltfNode gltfNode,
        RiggedModel.RiggedModelNode modelNode,
        IReadOnlyDictionary<GltfNode, RiggedModel.RiggedModelNode> nodeMap,
        List<RiggedModel.RiggedModelMesh> meshList,
        GltfRiggedMaterialReader materials,
        GltfMorphReader morph)
    {
        if (morph != null)
        {
            modelNode.MorphWeights = (gltfNode.MorphWeights.Count > 0 ? gltfNode.MorphWeights : gltfNode.Mesh.MorphWeights).ToArray();
        }

        int[] jointPalette = BuildJointPalette(gltfNode.Skin, nodeMap);

        foreach (var primitive in gltfNode.Mesh.Primitives)
        {
            var mesh = BuildMesh(gltfNode.Mesh.Name, primitive, jointPalette, materials, morph);
            if (mesh == null)
            {
                return false;
            }

            mesh.NodeRefContainingAnimatedTransform = modelNode;
            mesh.MeshInitialTransformFromNodeMg = modelNode.LocalTransformMg;
            mesh.MeshCombinedFinalTransformMg = Matrix.Identity;
            meshList.Add(mesh);
        }

        return true;
    }

    private static int[] BuildJointPalette(GltfSkin skin, IReadOnlyDictionary<GltfNode, RiggedModel.RiggedModelNode> nodeMap)
    {
        if (skin == null)
        {
            return Array.Empty<int>();
        }

        var palette = new int[skin.JointsCount];
        for (int jointIndex = 0; jointIndex < skin.JointsCount; jointIndex++)
        {
            var (joint, _) = skin.GetJoint(jointIndex);
            palette[jointIndex] = joint != null && nodeMap.TryGetValue(joint, out var node)
                ? node.BoneShaderFinalTransformIndex
                : 0;
        }

        return palette;
    }

    private RiggedModel.RiggedModelMesh BuildMesh(string gltfMeshName, GltfPrimitive primitive, int[] jointPalette, GltfRiggedMaterialReader materials, GltfMorphReader morph)
    {
        if (!materials.TryRead(primitive.Material, out var importedMaterial))
        {
            return null;
        }

        var mesh = new RiggedModel.RiggedModelMesh
        {
            NameOfMesh = gltfMeshName ?? string.Empty,
            SourceMeshIndex = primitive.LogicalParent.LogicalIndex,
            SourcePrimitiveIndex = primitive.LogicalIndex,
            MaterialIndex = primitive.Material?.LogicalIndex ?? -1,
            ImportedMaterial = importedMaterial,
            Texture = importedMaterial.BaseColorTexture?.LegacyTexture,
        };
        if (mesh.Texture != null)
        {
            mesh.TextureName = string.IsNullOrWhiteSpace(importedMaterial.Name) ? mesh.NameOfMesh : importedMaterial.Name;
        }

        var positions = primitive.GetVertexAccessor("POSITION")?.AsVector3Array();
        int vertexCount = positions?.Count ?? 0;
        var vertices = new VertexPositionTextureNormalTangentWeights[vertexCount];

        var normals = primitive.GetVertexAccessor("NORMAL")?.AsVector3Array();
        var uvs = primitive.GetVertexAccessor("TEXCOORD_0")?.AsVector2Array();
        var tangents = primitive.GetVertexAccessor("TANGENT")?.AsVector4Array();
        var colors = primitive.GetVertexAccessor("COLOR_0")?.AsVector4Array();
        var joints = primitive.GetVertexAccessor("JOINTS_0")?.AsVector4Array();
        var weights = primitive.GetVertexAccessor("WEIGHTS_0")?.AsVector4Array();

        bool hasColors = colors != null && colors.Count == vertexCount;
        mesh.HasVertexColors = hasColors;

        if (tangents != null && vertexCount > 0 && tangents.Count == vertexCount)
        {
            var sourceTangents = new Vector4[vertexCount];
            for (int k = 0; k < vertexCount; k++)
            {
                sourceTangents[k] = new Vector4(tangents[k].X, tangents[k].Y, tangents[k].Z, tangents[k].W);
            }

            mesh.SourceTangents = sourceTangents;
        }

        for (int k = 0; k < vertexCount; k++)
        {
            var p = positions![k];
            vertices[k].Position = new Vector3(p.X, p.Y, p.Z);

            if (normals != null && k < normals.Count)
            {
                var n = normals[k];
                vertices[k].Normal = new Vector3(n.X, n.Y, n.Z);
            }

            if (uvs != null && k < uvs.Count)
            {
                var uv = uvs[k];
                vertices[k].TextureCoordinate = new Vector2(uv.X, uv.Y);
            }

            if (tangents != null && k < tangents.Count)
            {
                var t = tangents[k];
                vertices[k].Tangent = new Vector3(t.X, t.Y, t.Z);
            }

            // COLOR_0 is linear in glTF; the engine's vertex colours are display colours (ADR-0106, ADR-0112): the RGB is encoded
            // here, the alpha is kept.
            vertices[k].Color = hasColors
                ? ColorSpace.Encode(new Vector4(colors![k].X, colors[k].Y, colors[k].Z, colors[k].W))
                : new Vector4(1.0f, 1.0f, 1.0f, 1.0f);

            AssignVertexSkinning(ref vertices[k], joints, weights, jointPalette, k);
        }

        bool hasNormals = normals != null && normals.Count == vertexCount;
        if (!hasNormals && vertexCount > 0)
        {
            GenerateSmoothNormals(vertices, primitive, gltfMeshName);
        }

        BuildBounds(mesh, vertices);

        // Normalize to a triangle list, reversing winding (legacy FlipWindingOrder parity).
        var indexList = new List<int>(vertexCount);
        foreach (var triangle in primitive.GetTriangleIndices())
        {
            indexList.Add(triangle.A);
            indexList.Add(triangle.C);
            indexList.Add(triangle.B);
        }

        mesh.Vertices = vertices;
        mesh.Indices = indexList.ToArray();

        if (morph != null)
        {
            mesh.MorphTargets = morph.ReadTargets(primitive);
        }

        ApplyMaterialFlags(mesh, primitive.Material);
        return mesh;
    }

    /// <summary>
    /// Generates smooth, area-weighted vertex normals for a primitive that ships without a
    /// NORMAL accessor (common in PSX-style glTF exports). Normals are accumulated in the same
    /// space as the positions (bind space) from the glTF triangle order BEFORE this reader's
    /// winding reversal, so a spec-compliant CCW triangle yields an outward-facing normal.
    /// </summary>
    private static void GenerateSmoothNormals(VertexPositionTextureNormalTangentWeights[] vertices, GltfPrimitive primitive, string meshName)
    {
        var accumulated = new Vector3[vertices.Length];

        foreach (var triangle in primitive.GetTriangleIndices())
        {
            if (triangle.A >= vertices.Length || triangle.B >= vertices.Length || triangle.C >= vertices.Length)
            {
                continue;
            }

            var a = vertices[triangle.A].Position;
            var b = vertices[triangle.B].Position;
            var c = vertices[triangle.C].Position;
            var faceNormal = Vector3.Cross(b - a, c - a);

            accumulated[triangle.A] += faceNormal;
            accumulated[triangle.B] += faceNormal;
            accumulated[triangle.C] += faceNormal;
        }

        for (int k = 0; k < vertices.Length; k++)
        {
            var n = accumulated[k];
            vertices[k].Normal = n.LengthSquared() > 1e-12f ? Vector3.Normalize(n) : Vector3.Up;
        }

        Logs.WriteInfo($"glTF mesh \"{meshName}\" has no NORMAL attribute; generated smooth vertex normals.");
    }

    /// <summary>
    /// Fills the PSX-style material flags used by the renderer to disable back-face culling,
    /// alpha-test cutout meshes, and pick a point-sampled texture filter.
    /// </summary>
    private static void ApplyMaterialFlags(RiggedModel.RiggedModelMesh mesh, GltfMaterial material)
    {
        if (material == null)
        {
            return;
        }

        mesh.IsDoubleSided = mesh.ImportedMaterial.DoubleSided;
        mesh.AlphaCutoff = mesh.ImportedMaterial.AlphaMode == RiggedMaterialAlphaMode.Mask
            ? mesh.ImportedMaterial.AlphaCutoff
            : -1f;

        var sampler = material.FindChannel("BaseColor")?.Texture?.Sampler;
        mesh.UseNearestFiltering = IsNearestFilter(sampler);
    }

    private static bool IsNearestFilter(SharpGLTF.Schema2.TextureSampler sampler)
    {
        if (sampler == null)
        {
            return false;
        }

        bool magNearest = sampler.MagFilter == SharpGLTF.Schema2.TextureInterpolationFilter.NEAREST;
        bool minNearest = sampler.MinFilter is SharpGLTF.Schema2.TextureMipMapFilter.NEAREST
            or SharpGLTF.Schema2.TextureMipMapFilter.NEAREST_MIPMAP_NEAREST
            or SharpGLTF.Schema2.TextureMipMapFilter.NEAREST_MIPMAP_LINEAR;

        return magNearest || minNearest;
    }

    private static void AssignVertexSkinning(
        ref VertexPositionTextureNormalTangentWeights vertex,
        IList<System.Numerics.Vector4> joints,
        IList<System.Numerics.Vector4> weights,
        int[] jointPalette,
        int vertexIndex)
    {
        if (joints == null || weights == null || jointPalette.Length == 0
            || vertexIndex >= joints.Count || vertexIndex >= weights.Count)
        {
            // No skin: bind fully to the dummy bone 0 (identity), matching the Assimp loader.
            vertex.BlendIndices = new Vector4(0f, 0f, 0f, 0f);
            vertex.BlendWeights = new Vector4(1f, 0f, 0f, 0f);
            return;
        }

        var localJoints = joints[vertexIndex];
        var jointWeights = weights[vertexIndex];

        vertex.BlendIndices = new Vector4(
            MapJoint(jointPalette, localJoints.X),
            MapJoint(jointPalette, localJoints.Y),
            MapJoint(jointPalette, localJoints.Z),
            MapJoint(jointPalette, localJoints.W));
        vertex.BlendWeights = new Vector4(jointWeights.X, jointWeights.Y, jointWeights.Z, jointWeights.W);
    }

    private static float MapJoint(int[] jointPalette, float localJointIndex)
    {
        int index = (int)localJointIndex;
        return index >= 0 && index < jointPalette.Length ? jointPalette[index] : 0;
    }

    private static void BuildBounds(RiggedModel.RiggedModelMesh mesh, VertexPositionTextureNormalTangentWeights[] vertices)
    {
        var min = vertices.Length > 0 ? vertices[0].Position : Vector3.Zero;
        var max = min;
        var centroid = Vector3.Zero;

        foreach (var vertex in vertices)
        {
            if (vertex.Position.X < min.X) { min.X = vertex.Position.X; }
            if (vertex.Position.Y < min.Y) { min.Y = vertex.Position.Y; }
            if (vertex.Position.Z < min.Z) { min.Z = vertex.Position.Z; }
            if (vertex.Position.X > max.X) { max.X = vertex.Position.X; }
            if (vertex.Position.Y > max.Y) { max.Y = vertex.Position.Y; }
            if (vertex.Position.Z > max.Z) { max.Z = vertex.Position.Z; }
            centroid += vertex.Position;
        }

        mesh.Min = min;
        mesh.Max = max;
        mesh.Centroid = vertices.Length > 0 ? centroid / vertices.Length : Vector3.Zero;
    }

    // ------------------------------------------------------------------
    //  Animations
    // ------------------------------------------------------------------

    private bool BuildOriginalAnimations(
        RiggedModel model,
        GltfModelRoot root,
        IReadOnlyDictionary<GltfNode, RiggedModel.RiggedModelNode> nodeMap,
        string filePath)
    {
        var cubicWarningLogged = false;
        foreach (var animation in root.LogicalAnimations)
        {
            if (!TryReadAnimationDuration(animation, filePath, out double duration))
            {
                return false;
            }

            var modelAnim = new RiggedModel.RiggedAnimation
            {
                AnimationName = animation.Name ?? string.Empty,
                TicksPerSecond = 1.0,
                DurationInTicks = duration,
                DurationInSeconds = duration,
                DurationInSecondsLooping = duration + AddedLoopingDuration,
                HasNodeAnimations = true,
                HasMeshAnimations = false,
                TotalFrames = (int)(duration * DefaultAnimatedFramesPerSecondLod),
                SecondsPerFrame = 1.0 / DefaultAnimatedFramesPerSecondLod,
                AnimatedNodes = new List<RiggedModel.RiggedAnimationNodes>(),
            };

            foreach (var (gltfNode, modelNode) in EnumerateNodeMap(nodeMap))
            {
                var nodeAnim = BuildAnimatedNode(animation, gltfNode, modelNode, ref cubicWarningLogged);
                if (nodeAnim != null)
                {
                    modelAnim.AnimatedNodes.Add(nodeAnim);
                }
            }

            model.OriginalAnimations.Add(modelAnim);
        }

        return true;
    }

    /// <summary>
    /// The duration of <paramref name="animation"/>: <c>extras.duration_seconds</c> when present (ADR-0350), otherwise the
    /// time of its last key. A duration that is not a finite number, or that is shorter than the last key, is an error.
    /// </summary>
    internal static bool TryReadAnimationDuration(GltfAnimation animation, string filePath, out double duration)
    {
        duration = animation.Duration;
        if (animation.Extras is not System.Text.Json.Nodes.JsonObject extras
            || !extras.TryGetPropertyValue(DurationSecondsKey, out System.Text.Json.Nodes.JsonNode node))
        {
            return true;
        }

        if (node is not System.Text.Json.Nodes.JsonValue value
            || !value.TryGetValue(out double declared)
            || !double.IsFinite(declared))
        {
            Logs.WriteError($"Rigged model '{filePath}', animation '{animation.Name}': extras.{DurationSecondsKey} '{node?.ToJsonString()}' is not a finite number.");
            return false;
        }

        if (declared < animation.Duration)
        {
            Logs.WriteError($"Rigged model '{filePath}', animation '{animation.Name}': extras.{DurationSecondsKey} {declared} is shorter than its last key at {animation.Duration} s.");
            return false;
        }

        duration = declared;
        return true;
    }

    private static IEnumerable<KeyValuePair<GltfNode, RiggedModel.RiggedModelNode>> EnumerateNodeMap(
        IReadOnlyDictionary<GltfNode, RiggedModel.RiggedModelNode> nodeMap)
    {
        return nodeMap;
    }

    private static RiggedModel.RiggedAnimationNodes BuildAnimatedNode(
        GltfAnimation animation,
        GltfNode gltfNode,
        RiggedModel.RiggedModelNode modelNode,
        ref bool cubicWarningLogged)
    {
        var translationChannel = animation.FindTranslationChannel(gltfNode);
        var rotationChannel = animation.FindRotationChannel(gltfNode);
        var scaleChannel = animation.FindScaleChannel(gltfNode);

        if (translationChannel == null && rotationChannel == null && scaleChannel == null)
        {
            return null;
        }

        var nodeAnim = new RiggedModel.RiggedAnimationNodes
        {
            Name = modelNode.Name,
            NodeRef = modelNode,
        };

        // A node written as a matrix has no rotation or scale to read until it is decomposed.
        var bindTransform = gltfNode.LocalTransform.GetDecomposed();

        if (rotationChannel != null)
        {
            var keys = new List<(float Time, System.Numerics.Quaternion Value)>();
            nodeAnim.RotationInterpolation = ReadChannelKeys(rotationChannel.GetRotationSampler(), animation.Name, modelNode.Name, "rotation", ref cubicWarningLogged, keys);
            foreach (var (key, value) in keys)
            {
                nodeAnim.RotationTime.Add(key);
                nodeAnim.Rotation.Add(new Quaternion(value.X, value.Y, value.Z, value.W));
            }
        }
        if (nodeAnim.Rotation.Count == 0)
        {
            nodeAnim.RotationTime.Add(0.0);
            nodeAnim.Rotation.Add(new Quaternion(bindTransform.Rotation.X, bindTransform.Rotation.Y, bindTransform.Rotation.Z, bindTransform.Rotation.W));
        }

        if (translationChannel != null)
        {
            var keys = new List<(float Time, System.Numerics.Vector3 Value)>();
            nodeAnim.PositionInterpolation = ReadChannelKeys(translationChannel.GetTranslationSampler(), animation.Name, modelNode.Name, "translation", ref cubicWarningLogged, keys);
            foreach (var (key, value) in keys)
            {
                nodeAnim.PositionTime.Add(key);
                nodeAnim.Position.Add(new Vector3(value.X, value.Y, value.Z));
            }
        }
        if (nodeAnim.Position.Count == 0)
        {
            nodeAnim.PositionTime.Add(0.0);
            nodeAnim.Position.Add(new Vector3(bindTransform.Translation.X, bindTransform.Translation.Y, bindTransform.Translation.Z));
        }

        if (scaleChannel != null)
        {
            var keys = new List<(float Time, System.Numerics.Vector3 Value)>();
            nodeAnim.ScaleInterpolation = ReadChannelKeys(scaleChannel.GetScaleSampler(), animation.Name, modelNode.Name, "scale", ref cubicWarningLogged, keys);
            foreach (var (key, value) in keys)
            {
                nodeAnim.ScaleTime.Add(key);
                nodeAnim.Scale.Add(new Vector3(value.X, value.Y, value.Z));
            }
        }
        if (nodeAnim.Scale.Count == 0)
        {
            nodeAnim.ScaleTime.Add(0.0);
            nodeAnim.Scale.Add(new Vector3(bindTransform.Scale.X, bindTransform.Scale.Y, bindTransform.Scale.Z));
        }

        return nodeAnim;
    }

    /// <summary>
    /// Reads the keys of one channel and returns how the clip must interpolate them: glTF STEP stays
    /// <see cref="EngineInterpolationMode.Step"/>, LINEAR is linear. CUBICSPLINE is not supported: its key
    /// values are kept without their tangents and played linearly, with one warning per model load.
    /// </summary>
    internal static EngineInterpolationMode ReadChannelKeys<T>(
        SharpGLTF.Schema2.IAnimationSampler<T> sampler,
        string animationName,
        string nodeName,
        string channelName,
        ref bool cubicWarningLogged,
        List<(float Time, T Value)> keys)
    {
        switch (sampler.InterpolationMode)
        {
            case GltfInterpolationMode.CUBICSPLINE:
                if (!cubicWarningLogged)
                {
                    cubicWarningLogged = true;
                    Logs.WriteWarning(
                        $"glTF animation \"{animationName}\" node \"{nodeName}\" {channelName} channel uses CUBICSPLINE interpolation, which is not supported; " +
                        "its keyframe values are played with linear interpolation and the tangents are ignored. " +
                        "Further CUBICSPLINE channels of this model are converted without another warning.");
                }

                foreach (var (time, cubicKey) in sampler.GetCubicKeys())
                {
                    keys.Add((time, cubicKey.Value));
                }

                return EngineInterpolationMode.Linear;

            case GltfInterpolationMode.STEP:
                foreach (var (time, value) in sampler.GetLinearKeys())
                {
                    keys.Add((time, value));
                }

                return EngineInterpolationMode.Step;

            default:
                foreach (var (time, value) in sampler.GetLinearKeys())
                {
                    keys.Add((time, value));
                }

                return EngineInterpolationMode.Linear;
        }
    }

    /// <summary>
    /// Mirrors the legacy loader's lookup: tries the path as given, then under the working
    /// directory's <c>Content</c>/<c>Assets</c> folders (the project asset path does not include
    /// the <c>Content</c> prefix that the content pipeline copies assets into).
    /// </summary>
    private static string ResolveModelPath(string filePathOrFileName)
    {
        if (string.IsNullOrWhiteSpace(filePathOrFileName) || File.Exists(filePathOrFileName))
        {
            return filePathOrFileName;
        }

        string relativeName = filePathOrFileName
            .Replace(Environment.CurrentDirectory, string.Empty)
            .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        foreach (var prefix in new[] { "Content", "Assets", Path.Combine("Content", "Assets") })
        {
            string candidate = Path.Combine(Environment.CurrentDirectory, prefix, relativeName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return filePathOrFileName;
    }

    private static Matrix ToXna(System.Numerics.Matrix4x4 m)
    {
        return new Matrix(
            m.M11, m.M12, m.M13, m.M14,
            m.M21, m.M22, m.M23, m.M24,
            m.M31, m.M32, m.M33, m.M34,
            m.M41, m.M42, m.M43, m.M44);
    }
}
