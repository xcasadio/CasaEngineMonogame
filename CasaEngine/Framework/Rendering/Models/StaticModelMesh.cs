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
    private Color[] _colors = Array.Empty<Color>();
    private StaticMorphTarget[] _morphTargets = Array.Empty<StaticMorphTarget>();
    private Dictionary<StaticMorphChannel, BoundingBox> _morphBounds;
    private Vector3? _shapeInstanceCenter;
    private Dictionary<SubMesh, SubMeshCenter> _subMeshCenters;

    // Whether the triangles make a closed surface (IsClosedSurface): 0 not established yet, 1 closed, 2 open.
    private int _closedSurface;

    /// <summary>False for a loaded mesh whose indices or ranges leave its buffers: it is never submitted to a draw.</summary>
    internal bool HasValidRanges { get; private set; } = true;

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

    /// <summary>True when the mesh carries one vertex colour per vertex (ADR-0299); its vertex buffer then has a Color element.</summary>
    public bool HasVertexColors => _colors.Length > 0;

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

    /// <summary>
    /// The vertex colours, display colours (ADR-0157), in the order of <see cref="GetVertices"/>. Empty when the mesh has none.
    /// </summary>
    public IReadOnlyList<Color> GetColors() => _colors;

    /// <summary>
    /// The shapes a visual effect can give the mesh (ADR-0410); empty for a mesh that has none. The mesh itself always holds its
    /// base shape.
    /// </summary>
    public IReadOnlyList<StaticMorphTarget> MorphTargets => _morphTargets;

    /// <summary>
    /// Gives the mesh its morph targets, whose indices are those of <see cref="GetVertices"/>; null or empty removes them. Call
    /// after <c>SetData</c>, which removes them.
    /// </summary>
    public void SetMorphTargets(StaticMorphTarget[] targets)
    {
        _morphTargets = targets ?? Array.Empty<StaticMorphTarget>();
        _morphBounds?.Clear();
    }

    /// <summary>
    /// The box, in the space of the mesh, that holds every shape <paramref name="channel"/> gives it (ADR-0410): the union of the
    /// shapes of its keys, since a shape between two keys is a blend of both. Established the first time it is asked, then kept
    /// with the mesh.
    /// </summary>
    internal BoundingBox GetMorphBounds(StaticMorphChannel channel)
    {
        _morphBounds ??= new Dictionary<StaticMorphChannel, BoundingBox>(ReferenceEqualityComparer.Instance);
        if (!_morphBounds.TryGetValue(channel, out BoundingBox bounds))
        {
            var positions = new Vector3[_vertices.Length];
            bounds = GetShapeBounds(new StaticMorphShape(channel.Keys[0].Weights), positions);
            for (int index = 1; index < channel.Keys.Length; index++)
            {
                bounds = BoundingBox.CreateMerged(bounds, GetShapeBounds(new StaticMorphShape(channel.Keys[index].Weights), positions));
            }

            _morphBounds.Add(channel, bounds);
        }

        return bounds;
    }

    /// <summary>The box, in the space of the mesh, of the shape its targets have at <paramref name="weights"/>.</summary>
    internal BoundingBox GetMorphBounds(in StaticMorphWeights weights) => GetShapeBounds(new StaticMorphShape(weights), new Vector3[_vertices.Length]);

    /// <summary>
    /// A mesh that draws the vertices of <paramref name="vertexBuffer"/> with the indices, the sub-meshes, the material and the
    /// slots of this one (ADR-0410); it owns nothing. <paramref name="bounds"/> holds every shape the buffer can take, and its
    /// centre is where the mesh is sorted.
    /// </summary>
    internal StaticModelMesh CreateShapeInstance(VertexBuffer vertexBuffer, in BoundingBox bounds)
    {
        var instance = new StaticModelMesh
        {
            Name = Name,
            SlotName = SlotName,
            MaterialSlotIndex = MaterialSlotIndex,
            PrimitiveType = PrimitiveType,
            MaterialIndex = MaterialIndex,
            TextureAssetId = TextureAssetId,
            MaterialAssetId = MaterialAssetId,
            Material = Material,
            Texture = Texture,
            VertexBuffer = vertexBuffer,
            IndexBuffer = IndexBuffer,
            Min = bounds.Min,
            Max = bounds.Max,
        };
        instance._vertices = _vertices;
        instance._indices = _indices;
        instance._colors = _colors;
        instance._shapeInstanceCenter = (bounds.Min + bounds.Max) * 0.5f;
        instance.HasValidRanges = HasValidRanges;
        instance.SubMeshes.AddRange(SubMeshes);
        return instance;
    }

    private BoundingBox GetShapeBounds(in StaticMorphShape shape, Vector3[] positions)
    {
        StaticMorphBlender.BlendPositions(_vertices, _morphTargets, shape, positions);
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (Vector3 position in positions)
        {
            min = Vector3.Min(min, position);
            max = Vector3.Max(max, position);
        }

        return new BoundingBox(min, max);
    }

    /// <summary>
    /// Gives the mesh one vertex colour per vertex, display colours, in the order of <see cref="GetVertices"/> (ADR-0299); null or
    /// empty removes them. Call after <c>SetData</c>, which removes them, and before <see cref="Initialize"/>.
    /// </summary>
    public void SetColors(Color[] colors)
    {
        if (colors == null || colors.Length == 0)
        {
            _colors = Array.Empty<Color>();
            return;
        }

        if (colors.Length != _vertices.Length)
        {
            throw new ArgumentException($"Static model mesh '{Name}': {colors.Length} vertex colours for {_vertices.Length} vertices.", nameof(colors));
        }

        _colors = colors;
    }

    public void SetData(VertexPositionNormalTexture[] vertices, uint[] indices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(indices);

        _vertices = vertices;
        _tangentVertices = Array.Empty<VertexPositionNormalTextureTangent>();
        _colors = Array.Empty<Color>();
        SetMorphTargets(null);
        _indices = indices;
        _subMeshCenters?.Clear();
        _closedSurface = 0;
        HasValidRanges = true;
        UpdateBounds(vertices);
    }

    public void SetData(VertexPositionNormalTextureTangent[] vertices, uint[] indices)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(indices);

        _tangentVertices = vertices;
        _vertices = ConvertVertices(vertices);
        _colors = Array.Empty<Color>();
        SetMorphTargets(null);
        _indices = indices;
        _subMeshCenters?.Clear();
        _closedSurface = 0;
        HasValidRanges = true;
        UpdateBounds(_vertices);
    }

    public void Initialize(GraphicsDevice graphicsDevice)
    {
        if (HasVertexColors)
        {
            if (!InitializeColoredVertexBuffer(graphicsDevice))
            {
                return;
            }
        }
        else if (HasTangents)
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

    // A mesh with vertex colours: the same vertices as without, plus a Color element (ADR-0299).
    private bool InitializeColoredVertexBuffer(GraphicsDevice graphicsDevice)
    {
        if (HasTangents)
        {
            var vertices = new VertexPositionNormalTextureTangentColor[_tangentVertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var vertex = _tangentVertices[i];
                vertices[i] = new VertexPositionNormalTextureTangentColor(vertex.Position, vertex.Normal, vertex.TextureCoordinate, vertex.Tangent, _colors[i]);
            }

            if (vertices.Length == 0)
            {
                return false;
            }

            VertexBuffer = new VertexBuffer(graphicsDevice, typeof(VertexPositionNormalTextureTangentColor), vertices.Length, BufferUsage.None);
            VertexBuffer.SetData(vertices);
            return true;
        }

        var colored = new VertexPositionNormalTextureColor[_vertices.Length];
        for (int i = 0; i < colored.Length; i++)
        {
            var vertex = _vertices[i];
            colored[i] = new VertexPositionNormalTextureColor(vertex.Position, vertex.Normal, vertex.TextureCoordinate, _colors[i]);
        }

        if (colored.Length == 0)
        {
            return false;
        }

        VertexBuffer = new VertexBuffer(graphicsDevice, typeof(VertexPositionNormalTextureColor), colored.Length, BufferUsage.None);
        VertexBuffer.SetData(colored);
        return true;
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

    /// <summary>
    /// Frees the vertex and index buffers; only for a model that nothing draws any more (ADR-0515, ADR-0637). The mesh is
    /// then skipped by the draws until it is initialized again.
    /// </summary>
    internal void ReleaseGraphicsBuffers()
    {
        VertexBuffer?.Dispose();
        VertexBuffer = null;
        IndexBuffer?.Dispose();
        IndexBuffer = null;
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
        _colors = LoadColors(element, _vertices.Length, Name);
        SetMorphTargets(StaticMorphJsonSerializer.LoadMesh(element, _vertices.Length, Name));
        _indices = element.GetElements("indices", o => o.GetUInt32()).ToArray();
        _subMeshCenters?.Clear();
        _closedSurface = 0;
        UpdateBounds(_vertices);
        HasValidRanges = CheckRanges(out string fault);
        if (!HasValidRanges)
        {
            Logs.WriteError($"Static model mesh '{Name}': {fault}. The mesh is not drawn.");
        }
    }

    // The rules of GetDrawCenter, applied to every range the renderer draws.
    private bool CheckRanges(out string fault)
    {
        if (SubMeshes.Count == 0)
        {
            return CheckIndices(0, _indices.Length, 0, out fault);
        }

        foreach (var subMesh in SubMeshes)
        {
            long indexCount = GetIndexCount(subMesh.PrimitiveCount);
            long end = subMesh.IndexStart + indexCount;
            if (subMesh.PrimitiveCount == 0)
            {
                continue;
            }

            if (indexCount < 0 || subMesh.PrimitiveCount < 0 || subMesh.IndexStart < 0 || end > _indices.Length)
            {
                fault = $"a sub-mesh has an invalid index range (start {subMesh.IndexStart}, {subMesh.PrimitiveCount} primitives, {_indices.Length} indices)";
                return false;
            }

            if (!CheckIndices(subMesh.IndexStart, end, subMesh.VertexOffset, out fault))
            {
                return false;
            }
        }

        fault = null;
        return true;
    }

    private bool CheckIndices(long start, long end, int vertexOffset, out string fault)
    {
        for (long i = start; i < end; i++)
        {
            long vertexIndex = (long)_indices[i] + vertexOffset;
            if (vertexIndex < 0 || vertexIndex >= _vertices.Length)
            {
                fault = $"an index points outside the {_vertices.Length} vertices (index {i} of the index buffer)";
                return false;
            }
        }

        fault = null;
        return true;
    }

    // -1 for a primitive type the renderer does not draw.
    private long GetIndexCount(int primitiveCount) => PrimitiveType switch
    {
        PrimitiveType.TriangleList => (long)primitiveCount * 3,
        PrimitiveType.TriangleStrip => (long)primitiveCount + 2,
        PrimitiveType.LineList => (long)primitiveCount * 2,
        PrimitiveType.LineStrip => (long)primitiveCount + 1,
        _ => -1,
    };

    /// <summary>
    /// True when the indices, read as a triangle list, make a closed surface: once the vertices of the same position are merged,
    /// every edge is shared by an even number of triangles (ADR-0394 D7). A triangle with two corners at the same position is
    /// left out; an empty list, or one with an index past the vertices, is open. Established at the first read and kept with the
    /// mesh, so it costs nothing afterwards; <see cref="SetData(VertexPositionNormalTexture[], uint[])"/>, its tangent overload
    /// and <see cref="Load"/> make it established again. Arrays changed in place after <c>SetData</c> are not seen.
    /// </summary>
    internal bool IsClosedSurface
    {
        get
        {
            if (_closedSurface == 0)
            {
                _closedSurface = IsClosedTriangleList(_vertices, _indices) ? 1 : 2;
            }

            return _closedSurface == 1;
        }
    }

    private static bool IsClosedTriangleList(VertexPositionNormalTexture[] vertices, uint[] indices)
    {
        // One id per position; adding 0 turns -0 into +0, whose hash differs.
        var ids = new Dictionary<Vector3, int>(vertices.Length);
        var merged = new int[vertices.Length];
        for (int index = 0; index < vertices.Length; index++)
        {
            Vector3 position = vertices[index].Position + Vector3.Zero;
            if (!ids.TryGetValue(position, out int id))
            {
                id = ids.Count;
                ids.Add(position, id);
            }

            merged[index] = id;
        }

        // An edge seen an odd number of times stays in the set.
        var oddEdges = new HashSet<(int, int)>();
        int triangles = 0;
        for (int index = 0; index + 2 < indices.Length; index += 3)
        {
            if (indices[index] >= vertices.Length || indices[index + 1] >= vertices.Length || indices[index + 2] >= vertices.Length)
            {
                return false;
            }

            int a = merged[indices[index]];
            int b = merged[indices[index + 1]];
            int c = merged[indices[index + 2]];
            if (a == b || b == c || a == c)
            {
                continue;
            }

            triangles++;
            ToggleEdge(oddEdges, a, b);
            ToggleEdge(oddEdges, b, c);
            ToggleEdge(oddEdges, c, a);
        }

        return triangles > 0 && oddEdges.Count == 0;
    }

    private static void ToggleEdge(HashSet<(int, int)> oddEdges, int a, int b)
    {
        // A tuple key: the hash of a long packing both ids is their exclusive or, which collides for most neighbouring ids.
        (int, int) key = a < b ? (a, b) : (b, a);
        if (!oddEdges.Add(key))
        {
            oddEdges.Remove(key);
        }
    }

    internal Vector3 GetDrawCenter(SubMesh subMesh)
    {
        // The vertices kept here are those of the base shape, not of the one that is drawn.
        if (_shapeInstanceCenter is { } shapeCenter)
        {
            return shapeCenter;
        }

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

        long indexCount = GetIndexCount(subMesh.PrimitiveCount);
        if (indexCount < 0)
        {
            throw new InvalidOperationException($"Static mesh '{Name}' uses unsupported primitive type {PrimitiveType}.");
        }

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

    // The optional "colors" array (ADR-0299): one [r, g, b, a] entry of bytes 0-255 per vertex, a display colour, in the order of
    // "vertices". Absent, the mesh has no vertex colours. With another number of entries, or an entry that is not four bytes,
    // the data is refused: it is reported with the mesh name and the mesh loads without vertex colours.
    private static Color[] LoadColors(JObject element, int vertexCount, string meshName)
    {
        if (element["colors"] is not JArray colorArray)
        {
            return Array.Empty<Color>();
        }

        if (colorArray.Count != vertexCount)
        {
            Logs.WriteError($"Static model mesh '{meshName}': 'colors' holds {colorArray.Count} entries for {vertexCount} vertices. The mesh is loaded without vertex colours.");
            return Array.Empty<Color>();
        }

        var colors = new Color[vertexCount];
        for (int i = 0; i < vertexCount; i++)
        {
            if (colorArray[i] is not JArray { Count: 4 } entry
                || !TryReadByte(entry[0], out byte r)
                || !TryReadByte(entry[1], out byte g)
                || !TryReadByte(entry[2], out byte b)
                || !TryReadByte(entry[3], out byte a))
            {
                Logs.WriteError($"Static model mesh '{meshName}': 'colors' entry {i} is not four bytes [r, g, b, a]. The mesh is loaded without vertex colours.");
                return Array.Empty<Color>();
            }

            colors[i] = new Color(r, g, b, a);
        }

        return colors;
    }

    private static bool TryReadByte(JToken token, out byte value)
    {
        value = 0;
        if (token.Type != JTokenType.Integer)
        {
            return false;
        }

        long number = token.Value<long>();
        if (number < 0 || number > 255)
        {
            return false;
        }

        value = (byte)number;
        return true;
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
