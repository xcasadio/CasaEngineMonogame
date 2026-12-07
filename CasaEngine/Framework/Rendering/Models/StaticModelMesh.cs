using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>
/// A single sub-mesh that belongs to a <see cref="StaticModel"/>.
/// Contains GPU-ready vertex/index buffers plus texture reference.
/// </summary>
public class StaticModelMesh
{
    private VertexPositionNormalTexture[] _vertices = Array.Empty<VertexPositionNormalTexture>();
    private VertexPositionNormalTextureTangent[] _tangentVertices = Array.Empty<VertexPositionNormalTextureTangent>();
    private uint[] _indices = Array.Empty<uint>();
    private Dictionary<SubMesh, SubMeshCenter> _subMeshCenters;

    public string Name { get; set; } = string.Empty;

    public string SlotName { get; set; } = string.Empty;

    public int MaterialSlotIndex { get; set; } = -1;

    public PrimitiveType PrimitiveType { get; set; } = PrimitiveType.TriangleList;

    /// <summary>Index into the parent <see cref="StaticModel.Meshes"/> table (not used at mesh level — kept for info).</summary>
    public int MaterialIndex { get; set; } = -1;

    /// <summary>Asset ID of the texture bound to this mesh (legacy fallback).</summary>
    public Guid TextureAssetId { get; set; } = Guid.Empty;

    /// <summary>Asset ID of the <see cref="MaterialBase"/> to use. Overrides TextureAssetId when set.</summary>
    public Guid MaterialAssetId { get; set; } = Guid.Empty;

    /// <summary>Runtime material instance. Resolved from <see cref="MaterialAssetId"/> at load time.</summary>
    public MaterialBase Material { get; set; }

    /// <summary>
    /// Optional sub-mesh ranges when a single mesh uses multiple materials.
    /// If empty, the entire mesh is drawn as one primitive range.
    /// </summary>
    public List<SubMesh> SubMeshes { get; } = new();

    /// <summary>
    /// Diffuse texture file path as resolved at import time (editor only).
    /// Used by ContentBrowserControl to link the imported texture asset.
    /// Not serialized.
    /// </summary>
    public string DiffuseTextureFilePath { get; set; }

    /// <summary>Runtime texture (loaded via <see cref="LoadTexture"/>).</summary>
    public Assets.Textures.Texture Texture { get; set; }

    // ADR-0037: the legacy fallback texture (used when the mesh has no material) is a shared asset,
    // held through a counted handle for as long as this mesh references it. The owning StaticModel gives
    // it back in ReleaseTextureHandle, called from its own Dispose (P10).
    private Assets.AssetHandle<Assets.Textures.Texture> _textureHandle;

    // --- GPU resources (created inside Initialize) ---
    public VertexBuffer VertexBuffer { get; private set; }
    public IndexBuffer IndexBuffer { get; private set; }
    public bool HasTangents => _tangentVertices.Length > 0;

    // --- Bounding info ---
    public Vector3 Min { get; set; }
    public Vector3 Max { get; set; }

    public IReadOnlyList<VertexPositionNormalTexture> GetVertices() => _vertices;

    /// <summary>
    /// The vertices with their tangents (xyz, and w the sign of the bitangent), in the order of <see cref="GetVertices"/>.
    /// Empty when the mesh has no tangents (<see cref="HasTangents"/> false).
    /// </summary>
    public IReadOnlyList<VertexPositionNormalTextureTangent> GetTangentVertices() => _tangentVertices;

    public IReadOnlyList<uint> GetIndices() => _indices;

    public void SetData(VertexPositionNormalTexture[] vertices, uint[] indices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(indices);

        _vertices = vertices;
        _tangentVertices = Array.Empty<VertexPositionNormalTextureTangent>();
        _indices = indices;
        _subMeshCenters?.Clear();
        UpdateBounds(vertices);
    }

    public void SetData(VertexPositionNormalTextureTangent[] vertices, uint[] indices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(indices);

        _tangentVertices = vertices;
        _vertices = ConvertVertices(vertices);
        _indices = indices;
        _subMeshCenters?.Clear();
        UpdateBounds(_vertices);
    }

    public void Initialize(GraphicsDevice graphicsDevice)
    {
        if (HasTangents)
        {
            if (_tangentVertices.Length == 0)
            {
                return;
            }

            VertexBuffer = new VertexBuffer(graphicsDevice, typeof(VertexPositionNormalTextureTangent), _tangentVertices.Length, BufferUsage.None);
            VertexBuffer.SetData(_tangentVertices);
        }
        else
        {
            if (_vertices.Length == 0)
            {
                return;
            }

            VertexBuffer = new VertexBuffer(graphicsDevice, typeof(VertexPositionNormalTexture), _vertices.Length, BufferUsage.None);
            VertexBuffer.SetData(_vertices);
        }

        IndexBuffer = new IndexBuffer(graphicsDevice, typeof(uint), _indices.Length, BufferUsage.None);
        IndexBuffer.SetData(_indices);
    }

    public void LoadTexture(Guid textureAssetId, Assets.AssetContentManager assetContentManager)
    {
        if (textureAssetId != Guid.Empty)
        {
            TextureAssetId = textureAssetId;
            _textureHandle?.Dispose();
            _textureHandle = assetContentManager.Acquire<Assets.Textures.Texture>(TextureAssetId);
            Texture = _textureHandle.Asset;
            Texture.Load(assetContentManager);
        }
    }

    /// <summary>Gives back the texture handle taken by <see cref="LoadTexture"/> (ADR-0037). No-op if none was taken.</summary>
    public void ReleaseTextureHandle()
    {
        _textureHandle?.Dispose();
        _textureHandle = null;
        Texture = null;
    }

    public void Load(JObject element)
    {
        Name = element["name"].GetString();
        SlotName = element["slot_name"]?.GetString() ?? Name;
        MaterialSlotIndex = element["material_slot_index"]?.GetInt32() ?? -1;
        PrimitiveType = element["primitive_type"].GetEnum<PrimitiveType>();
        MaterialIndex = element["material_index"].GetInt32();
        TextureAssetId = element["texture_asset_id"].GetGuid();
        if (element["material_asset_id"] is { } matToken)
        {
            MaterialAssetId = Guid.Parse(matToken.Value<string>()!);
        }

        SubMeshes.Clear();
        if (element["sub_meshes"] is JArray subMeshArray)
        {
            foreach (var smToken in subMeshArray)
            {
                var sm = new SubMesh();
                sm.Load((JObject)smToken);
                SubMeshes.Add(sm);
            }
}
        _vertices = element.GetElements("vertices", o => o.GetVertexPositionNormalTexture()).ToArray();
        _tangentVertices = LoadTangentVertices(element, _vertices, Name);
        _indices = element.GetElements("indices", o => o.GetUInt32()).ToArray();
        _subMeshCenters?.Clear();
        UpdateBounds(_vertices);
    }

    internal Vector3 GetDrawCenter(SubMesh subMesh)
    {
        if (subMesh is null || subMesh.PrimitiveCount == 0)
        {
            return (Min + Max) * 0.5f;
        }

        if (_subMeshCenters is not null
            && _subMeshCenters.TryGetValue(subMesh, out var cached)
            && cached.IndexStart == subMesh.IndexStart
            && cached.PrimitiveCount == subMesh.PrimitiveCount
            && cached.VertexOffset == subMesh.VertexOffset
            && cached.PrimitiveType == PrimitiveType)
        {
            return cached.Center;
        }

        long indexCount = PrimitiveType switch
        {
            PrimitiveType.TriangleList => (long)subMesh.PrimitiveCount * 3,
            PrimitiveType.TriangleStrip => (long)subMesh.PrimitiveCount + 2,
            PrimitiveType.LineList => (long)subMesh.PrimitiveCount * 2,
            PrimitiveType.LineStrip => (long)subMesh.PrimitiveCount + 1,
            _ => throw new InvalidOperationException($"Static mesh '{Name}' uses unsupported primitive type {PrimitiveType}."),
        };
        long end = (long)subMesh.IndexStart + indexCount;
        if (subMesh.PrimitiveCount < 0 || subMesh.IndexStart < 0 || end > _indices.Length)
        {
            throw new InvalidOperationException($"Static mesh '{Name}' has an invalid sub-mesh index range.");
        }

        Vector3 min = new(float.PositiveInfinity);
        Vector3 max = new(float.NegativeInfinity);
        for (int i = subMesh.IndexStart; i < end; i++)
        {
            long vertexIndex = (long)_indices[i] + subMesh.VertexOffset;
            if (vertexIndex < 0 || vertexIndex >= _vertices.Length)
            {
                throw new InvalidOperationException($"Static mesh '{Name}' has a sub-mesh index outside its vertex buffer.");
            }

            var position = _vertices[(int)vertexIndex].Position;
            min = Vector3.Min(min, position);
            max = Vector3.Max(max, position);
        }

        Vector3 center = (min + max) * 0.5f;
        _subMeshCenters ??= new Dictionary<SubMesh, SubMeshCenter>();
        _subMeshCenters[subMesh] = new SubMeshCenter(
            subMesh.IndexStart, subMesh.PrimitiveCount, subMesh.VertexOffset, PrimitiveType, center);
        return center;
    }

    private readonly record struct SubMeshCenter(
        int IndexStart,
        int PrimitiveCount,
        int VertexOffset,
        PrimitiveType PrimitiveType,
        Vector3 Center);

    // The optional "tangents" array (ADR-0123): one entry per vertex, in the order of "vertices". Absent, the mesh has
    // no tangents. With another number of entries the data is wrong: it is reported and the mesh loads without tangents.
    private static VertexPositionNormalTextureTangent[] LoadTangentVertices(JObject element, VertexPositionNormalTexture[] vertices, string meshName)
    {
        if (element["tangents"] is not JArray tangentArray)
        {
            return Array.Empty<VertexPositionNormalTextureTangent>();
        }

        if (tangentArray.Count != vertices.Length)
        {
            Logs.WriteError($"Static model mesh '{meshName}': 'tangents' holds {tangentArray.Count} entries for {vertices.Length} vertices. The mesh is loaded without tangents.");
            return Array.Empty<VertexPositionNormalTextureTangent>();
        }

        var tangentVertices = new VertexPositionNormalTextureTangent[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            tangentVertices[i] = new VertexPositionNormalTextureTangent(
                vertices[i].Position,
                vertices[i].Normal,
                vertices[i].TextureCoordinate,
                tangentArray[i].GetVector4());
        }

        return tangentVertices;
    }

    private static VertexPositionNormalTexture[] ConvertVertices(VertexPositionNormalTextureTangent[] vertices)
    {
        var converted = new VertexPositionNormalTexture[vertices.Length];

        for (int i = 0; i < vertices.Length; i++)
        {
            converted[i] = new VertexPositionNormalTexture(
                vertices[i].Position,
                vertices[i].Normal,
                vertices[i].TextureCoordinate);
        }

        return converted;
    }

    private void UpdateBounds(IReadOnlyList<VertexPositionNormalTexture> vertices)
    {
        if (vertices.Count == 0)
        {
            Min = Vector3.Zero;
            Max = Vector3.Zero;
            return;
        }

        Min = vertices[0].Position;
        Max = vertices[0].Position;

        for (int i = 1; i < vertices.Count; i++)
        {
            Min = Vector3.Min(Min, vertices[i].Position);
            Max = Vector3.Max(Max, vertices[i].Position);
        }
    }
}
