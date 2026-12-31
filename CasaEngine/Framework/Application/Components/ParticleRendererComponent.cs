using CasaEngine.Core.Logging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Rendering;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Diagnostics;
using System.Runtime.InteropServices;
using TextureAsset = CasaEngine.Framework.Assets.Textures.Texture;

namespace CasaEngine.Framework.Application.Components;

public sealed class ParticleRendererComponent : DrawableGameComponent, IViewFlushableRenderer, IIsolatedSubmissions
{
    private const int InitialPacketCapacity = 1024;
    private const int InitialGroupCapacity = 64;
    private const int FallbackTextureSize = 2;
    private static readonly Comparison<ParticlePacketGroup> GroupComparison = ParticlePacketGroup.Compare;
    private static readonly BlendState MultiplyBlendState = new()
    {
        ColorSourceBlend = Blend.DestinationColor,
        ColorDestinationBlend = Blend.Zero,
        AlphaSourceBlend = Blend.DestinationAlpha,
        AlphaDestinationBlend = Blend.Zero,
        ColorBlendFunction = BlendFunction.Add,
        AlphaBlendFunction = BlendFunction.Add,
    };

    // ReverseSubtract computes target - source. The quads are not premultiplied by their alpha, unlike the models
    // (SkinnedMaterialCoverage), so the source is scaled by it here, as BlendState.Additive does (ADR-0438).
    private static readonly BlendState SubtractiveBlendState = new()
    {
        Name = "Particle.Subtractive",
        ColorBlendFunction = BlendFunction.ReverseSubtract,
        ColorSourceBlend = Blend.SourceAlpha,
        ColorDestinationBlend = Blend.One,
        AlphaBlendFunction = BlendFunction.Add,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
    };

    private List<ParticleRenderPacket> _packets = new(InitialPacketCapacity);

    // The objects the packets belong to (ADR-0590), in the order of the submission until the flush sorts them. The packets stay in
    // place: the sort keys give, group after group, the order they are drawn in.
    private List<ParticlePacketGroup> _groups = new(InitialGroupCapacity);
    private int _openGroupStart = -1;
    private int _openGroupDrawOrder;

    // Set while the objects of the view are sorted and their quads sent, until the flush. The first ones may already be drawn,
    // among the translucent meshes and sprites.
    private bool _prepared;
    private int _nextGroup;
    private ParticleRenderPacketSorter.SortKey[] _sortKeys = new ParticleRenderPacketSorter.SortKey[InitialPacketCapacity];
    private readonly Dictionary<Guid, AssetHandle<TextureAsset>> _textureHandles = new();
    private readonly CasaEngineGame _casaEngineGame;
    internal const string BaseTechniqueName = "TexturedPrimitive";
    internal const string HdrScaleTechniqueName = "TexturedPrimitive_HdrScale";

    private ParticleVertex[] _vertices = new ParticleVertex[InitialPacketCapacity * 4];

    // The quads of the view, sent once for all its draws, and the indices of the quads, that only depend on their rank.
    private DynamicVertexBuffer _vertexBuffer;
    private IndexBuffer _indexBuffer;
    private Effect _effect;
    private EffectTechnique _baseTechnique;
    private EffectTechnique _hdrScaleTechnique;
    private ShaderWrapper _meshShader;
    private Texture2D _fallbackTexture;
    private Texture2D _whiteTexture;

    // The pending submissions while an off-screen capture draws (ADR-0568); empty otherwise.
    private List<ParticleRenderPacket> _asidePackets = new();
    private List<ParticlePacketGroup> _asideGroups = new();
    private ParticleExplicitQuadBuffer _asideExplicitQuads = new();
    private bool _submissionsIsolated;

    private int _reservedPackets;
    private int _reservedQuads;
    private int _reservedExplicitQuads;
    private int _reservedGroups;

    private readonly SamplerState _wrapAlongSampler = new()
    {
        Name = "ParticleRenderer.LinearWrapAlong",
        Filter = TextureFilter.Linear,
        AddressU = TextureAddressMode.Wrap,
        AddressV = TextureAddressMode.Clamp,
        AddressW = TextureAddressMode.Clamp,
    };

    public int PendingPacketCount => _packets.Count;

    /// <summary>The explicit quads of the packets waiting to be drawn (ADR-0380, ADR-0409): written by those who submit the packets.</summary>
    internal ParticleExplicitQuadBuffer ExplicitQuads { get; private set; } = new();

    public int FrameFlushedParticleCount { get; private set; }

    public int FrameDrawCallCount { get; private set; }

    public int FrameTextureBindCount { get; private set; }

    public int FrameStateChangeCount { get; private set; }

    public double FrameFlushCpuMilliseconds { get; private set; }

    public ParticleRendererComponent(Game game) : base(game)
    {
        ArgumentNullException.ThrowIfNull(game);

        _casaEngineGame = game as CasaEngineGame;
        game.Components.Add(this);
        UpdateOrder = (int)ComponentUpdateOrder.ParticleComponent;
        DrawOrder = (int)ComponentDrawOrder.ParticleComponent;
    }

    protected override void LoadContent()
    {
        //  Cloned: the shared Game.Content cache hands out one instance per content name, and this component disposes its own.
        _effect = Game.Content.Load<Effect>(BuiltInShaderCatalog.TexturedPrimitiveContentName).Clone();

        // The clone draws the quads of the factor 1 with the base technique, so that they keep their pixels bit for bit, and the
        // others with the HDR colour factor (ADR-0397). The UI keeps the first technique of its own instance.
        _baseTechnique = _effect.Techniques[BaseTechniqueName];
        _hdrScaleTechnique = _effect.Techniques[HdrScaleTechniqueName];
        _effect.CurrentTechnique = _baseTechnique;
        _meshShader = new ShaderWrapper(Game.Content.Load<Effect>(BuiltInShaderCatalog.UnlitTextureContentName).Clone());
        foreach (string parameter in new[] { ShaderParameterNames.WorldViewProj, ShaderParameterNames.World,
            ShaderParameterNames.TintColor, ShaderParameterNames.Alpha, ShaderParameterNames.EffectBaseTintColor,
            ShaderParameterNames.EffectBaseTintAmount, ShaderParameterNames.EffectColorIntensity, ShaderParameterNames.BasColorTexture,
            ShaderParameterNames.ColorPipelineIsLinear })
        {
            _meshShader.GetParameter(parameter);
        }
        _fallbackTexture = CreateFallbackTexture(GraphicsDevice);
        _whiteTexture = new Texture2D(GraphicsDevice, 1, 1, false, SurfaceFormat.Color);
        _whiteTexture.SetData(new[] { Color.White });
    }

    public override void Update(GameTime gameTime)
    {
        FrameFlushedParticleCount = 0;
        FrameDrawCallCount = 0;
        FrameTextureBindCount = 0;
        FrameStateChangeCount = 0;
        FrameFlushCpuMilliseconds = 0.0;
        base.Update(gameTime);
    }

    /// <summary>
    /// Submits packets sorted as one object among the translucent ones of the view (ADR-0590), of draw order 0, at the middle of
    /// their positions. The render queue, the layer and the distance order them inside this object only.
    /// </summary>
    public void Submit(IReadOnlyList<ParticleRenderPacket> packets)
    {
        ArgumentNullException.ThrowIfNull(packets);

        int start = _packets.Count;
        EnsurePacketCapacity(checked(_packets.Count + packets.Count));
        for (int packetIndex = 0; packetIndex < packets.Count; packetIndex++)
        {
            _packets.Add(packets[packetIndex]);
        }

        if (_openGroupStart < 0)
        {
            AddGroup(start, 0);
        }
    }

    /// <summary>Submits a packet that is one object by itself, as <see cref="Submit(IReadOnlyList{ParticleRenderPacket})"/> does.</summary>
    public void Submit(in ParticleRenderPacket packet)
    {
        EnsurePacketCapacity(checked(_packets.Count + 1));
        _packets.Add(packet);
        if (_openGroupStart < 0)
        {
            AddGroup(_packets.Count - 1, 0);
        }
    }

    /// <summary>
    /// Makes one object (ADR-0590) of the packets submitted until the scope is disposed. The smaller <paramref name="drawOrder"/>
    /// is drawn first, whatever the distance. Without a packet there is no object.
    /// </summary>
    internal GroupScope OpenGroup(int drawOrder)
    {
        if (_openGroupStart >= 0)
        {
            throw new InvalidOperationException("A group of particle packets is already open.");
        }

        _openGroupStart = _packets.Count;
        _openGroupDrawOrder = drawOrder;
        return new GroupScope(this);
    }

    /// <summary>The scope of <see cref="OpenGroup"/>.</summary>
    internal readonly ref struct GroupScope(ParticleRendererComponent renderer)
    {
        public void Dispose()
        {
            int start = renderer._openGroupStart;
            renderer._openGroupStart = -1;
            renderer.AddGroup(start, renderer._openGroupDrawOrder);
        }
    }

    private void AddGroup(int start, int drawOrder)
    {
        int count = _packets.Count - start;
        if (count == 0)
        {
            return;
        }

        _groups.Add(new ParticlePacketGroup
        {
            Start = start,
            Count = count,
            DrawOrder = drawOrder,
            Center = ParticlePacketGroup.GetCenter(CollectionsMarshal.AsSpan(_packets).Slice(start, count)),
        });
    }

    /// <summary>
    /// Submits a quad whose four corners, texture coordinates and colours are given (ADR-0380), sorted and batched with the other
    /// packets by the values of <paramref name="packet"/>; its size, rotation, pivot, flipbook and 8-bit colour are not read, its
    /// HDR factor scales the colours of the corners. Without a texture it is drawn white. Allocates nothing within the capacity
    /// reserved with <see cref="ReserveExplicitQuads"/>.
    /// </summary>
    internal void SubmitExplicitQuad(in ParticleRenderPacket packet, in ParticleExplicitQuad quad)
    {
        WriteExplicitVertices(in quad, ExplicitQuads.Add(1, out int first));
        ParticleRenderPacket explicitPacket = packet;
        explicitPacket.SetExplicitQuads(first, 1);
        Submit(in explicitPacket);
    }

    internal void ReserveExplicitQuads(int quads)
    {
        int total = checked(_reservedExplicitQuads + quads);
        ExplicitQuads.EnsureCapacity(total);
        _reservedExplicitQuads = total;
    }

    internal void ReleaseExplicitQuads(int quads)
    {
        _reservedExplicitQuads -= quads;
    }

    internal static void WriteExplicitVertices(in ParticleExplicitQuad quad, Span<VertexPositionColorTexture> vertices)
    {
        vertices[0] = new VertexPositionColorTexture(quad.Position0, quad.Color0, quad.TextureCoordinate0);
        vertices[1] = new VertexPositionColorTexture(quad.Position1, quad.Color1, quad.TextureCoordinate1);
        vertices[2] = new VertexPositionColorTexture(quad.Position2, quad.Color2, quad.TextureCoordinate2);
        vertices[3] = new VertexPositionColorTexture(quad.Position3, quad.Color3, quad.TextureCoordinate3);
    }

    /// <inheritdoc/>
    void IIsolatedSubmissions.BeginIsolatedSubmissions()
    {
        if (_submissionsIsolated)
        {
            throw new InvalidOperationException("The submissions of this renderer are already isolated.");
        }

        _submissionsIsolated = true;
        SwapAsideSubmissions();
    }

    /// <inheritdoc/>
    void IIsolatedSubmissions.EndIsolatedSubmissions()
    {
        ClearSubmissions();
        SwapAsideSubmissions();
        _submissionsIsolated = false;
    }

    private void SwapAsideSubmissions()
    {
        (_packets, _asidePackets) = (_asidePackets, _packets);
        (_groups, _asideGroups) = (_asideGroups, _groups);
        (ExplicitQuads, _asideExplicitQuads) = (_asideExplicitQuads, ExplicitQuads);
    }

    internal bool HasSubmissions => _packets.Count > 0;

    internal void ClearSubmissions()
    {
        _packets.Clear();
        _groups.Clear();
        ExplicitQuads.Clear();
        _prepared = false;
        _nextGroup = 0;
    }

    /// <summary>
    /// Sorts the objects of the view and sends their quads, once for each view: <see cref="Flush"/> does it when nothing did
    /// before. Returns the number of objects to draw, 0 when the debug tools hide them.
    /// </summary>
    internal int PrepareGroups(in RenderFrame frame, RenderStats stats)
    {
        if (_packets.Count == 0 || _effect == null || frame.DebugState is { HideParticles: true })
        {
            return 0;
        }

        if (!_prepared)
        {
            long startTimestamp = Stopwatch.GetTimestamp();
            SortGroups(frame.View);
            UploadQuads(BuildBillboardVertices(in frame));
            _prepared = true;
            AddCpuTime(stats, startTimestamp);
        }

        return _groups.Count;
    }

    /// <summary>An object of the view, in the order they are drawn in, once <see cref="PrepareGroups"/> has sorted them.</summary>
    internal ref readonly ParticlePacketGroup GetGroup(int index) => ref CollectionsMarshal.AsSpan(_groups)[index];

    /// <summary>
    /// Draws the objects from the first one not drawn yet to <paramref name="end"/>, excluded. <see cref="Flush"/> draws the ones
    /// left.
    /// </summary>
    internal void DrawGroups(in RenderFrame frame, RenderStats stats, int end)
    {
        if (_nextGroup >= end)
        {
            return;
        }

        long startTimestamp = Stopwatch.GetTimestamp();
        DrawPackets(in frame, stats, _nextGroup, end);
        _nextGroup = end;
        AddCpuTime(stats, startTimestamp);
    }

    /// <summary>
    /// Draws the objects from the first to the last of their order (<see cref="ParticlePacketGroup.Compare"/>), each with its
    /// packets sorted, except those already drawn among the translucent meshes and sprites of the view (ADR-0590). This pass owns
    /// vertex bindings and leaves them empty.
    /// </summary>
    public void Flush(in RenderFrame frame, RenderStats stats = null)
    {
        GraphicsDevice.SetVertexBuffer(null);
        if (_packets.Count == 0 || _effect == null)
        {
            if (_packets.Count == 0)
            {
                ExplicitQuads.Clear();
            }

            return;
        }

        // Hidden by the debug tools (ADR-0508): the queue is emptied all the same.
        if (frame.DebugState is { HideParticles: true })
        {
            ClearSubmissions();
            return;
        }

        int particleCount = _packets.Count;
        try
        {
            DrawGroups(in frame, stats, PrepareGroups(in frame, stats));
        }
        finally
        {
            ClearSubmissions();
        }
        FrameFlushedParticleCount += particleCount;
        if (stats != null)
        {
            stats.ParticleCount += particleCount;
            stats.TransparentItems += particleCount;
        }
    }

    private void AddCpuTime(RenderStats stats, long startTimestamp)
    {
        double milliseconds = GetElapsedMilliseconds(startTimestamp);
        FrameFlushCpuMilliseconds += milliseconds;
        if (stats != null)
        {
            stats.ParticleRenderCpuMilliseconds += milliseconds;
        }
    }

    private void SortGroups(Matrix view)
    {
        Span<ParticlePacketGroup> groups = CollectionsMarshal.AsSpan(_groups);
        foreach (ref ParticlePacketGroup group in groups)
        {
            float depth = Vector3.Transform(group.Center, view).Z;
            group.ViewDepth = float.IsFinite(depth) ? depth : float.NaN;
        }

        _groups.Sort(GroupComparison);
        ReadOnlySpan<ParticleRenderPacket> packets = CollectionsMarshal.AsSpan(_packets);
        int sorted = 0;
        foreach (ref ParticlePacketGroup group in groups)
        {
            group.FirstSorted = sorted;
            ParticleRenderPacketSorter.SortKeys(packets, group.Start, group.Count, _sortKeys.AsSpan(sorted, group.Count));
            sorted += group.Count;
        }
    }

    /// <summary>Reserves the room of one component: its packets, its quads and the object they make.</summary>
    internal void ReserveCapacity(int packets, int quads)
    {
        int totalPackets = checked(_reservedPackets + packets);
        int totalQuads = checked(_reservedQuads + quads);
        EnsurePacketCapacity(totalPackets);
        EnsureQuadCapacity(totalQuads);
        _groups.EnsureCapacity(_reservedGroups + 1);
        _reservedPackets = totalPackets;
        _reservedQuads = totalQuads;
        _reservedGroups++;
    }

    internal void ReleaseCapacity(int packets, int quads)
    {
        _reservedPackets -= packets;
        _reservedQuads -= quads;
        _reservedGroups--;
    }

    private void EnsurePacketCapacity(int packetCount)
    {
        // The two grow apart: the sort keys serve the queue and the one set aside by an isolated pass (ADR-0568).
        int capacity = _packets.EnsureCapacity(packetCount);
        if (_sortKeys.Length < packetCount)
        {
            _sortKeys = new ParticleRenderPacketSorter.SortKey[capacity];
        }
    }

    private void EnsureQuadCapacity(int quadCount)
    {
        int vertexCount = checked(quadCount * 4);
        if (_vertices.Length < vertexCount)
        {
            _vertices = new ParticleVertex[Math.Max(vertexCount, _vertices.Length * 2)];
        }
    }

    // The buffers follow the size of the array, that at least doubles when it grows: new ones are made only when a view or the
    // reservations need more quads than ever before, by effects born while the world runs included.
    private void UploadQuads(int quadCount)
    {
        if (quadCount == 0)
        {
            return;
        }

        if (_vertexBuffer == null || _vertexBuffer.VertexCount < _vertices.Length)
        {
            _vertexBuffer?.Dispose();
            _indexBuffer?.Dispose();
            int quads = _vertices.Length / 4;
            _vertexBuffer = new DynamicVertexBuffer(GraphicsDevice, ParticleVertex.VertexDeclaration, quads * 4, BufferUsage.WriteOnly);
            _indexBuffer = new IndexBuffer(GraphicsDevice, IndexElementSize.ThirtyTwoBits, quads * 6, BufferUsage.WriteOnly);
            _indexBuffer.SetData(CreateQuadIndices(quads));
        }

        _vertexBuffer.SetData(_vertices, 0, quadCount * 4, SetDataOptions.Discard);
    }

    private static int[] CreateQuadIndices(int quads)
    {
        var indices = new int[quads * 6];
        for (int quad = 0; quad < quads; quad++)
        {
            int vertex = quad * 4;
            int index = quad * 6;
            indices[index + 0] = vertex + 0;
            indices[index + 1] = vertex + 1;
            indices[index + 2] = vertex + 2;
            indices[index + 3] = vertex + 0;
            indices[index + 4] = vertex + 2;
            indices[index + 5] = vertex + 3;
        }

        return indices;
    }

    private int BuildBillboardVertices(in RenderFrame frame)
    {
        Vector3 cameraRight = new(frame.View.M11, frame.View.M21, frame.View.M31);
        Vector3 cameraUp = new(frame.View.M12, frame.View.M22, frame.View.M32);
        ReadOnlySpan<ParticleRenderPacket> packets = CollectionsMarshal.AsSpan(_packets);
        if (packets.Length + ExplicitQuads.Count > _vertices.Length / 4)
        {
            int quadCount = 0;
            for (int i = 0; i < packets.Length; i++)
            {
                quadCount += packets[i].QuadCount;
            }
            EnsureQuadCapacity(quadCount); // For callers submitting packets without a component reservation.
        }

        int quadIndex = 0;
        Span<VertexPositionColorTexture> corners = stackalloc VertexPositionColorTexture[4];
        foreach (ref ParticlePacketGroup group in CollectionsMarshal.AsSpan(_groups))
        {
            group.FirstQuad = quadIndex;
            for (int sorted = group.FirstSorted; sorted < group.FirstSorted + group.Count; sorted++)
            {
                ref readonly ParticleRenderPacket packet = ref packets[_sortKeys[sorted].PacketIndex];
                if (packet.RenderMode == ParticleRenderMode.Mesh)
                {
                    continue;
                }

                Vector4 scale = ParticleVertex.HdrScale(packet.ColorScale);
                if (packet.ExplicitQuadIndex < 0)
                {
                    WriteBillboardVertices(in packet, cameraRight, cameraUp, corners);
                    WriteQuad(quadIndex++, corners, scale);
                    continue;
                }

                for (int quad = 0; quad < packet.QuadCount; quad++)
                {
                    WriteQuad(quadIndex++, ExplicitQuads.Get(packet.ExplicitQuadIndex + quad), scale);
                }
            }
        }
        return quadIndex;
    }

    private void WriteQuad(int quadIndex, ReadOnlySpan<VertexPositionColorTexture> corners, Vector4 scale)
    {
        int vertexOffset = quadIndex * 4;
        for (int corner = 0; corner < 4; corner++)
        {
            _vertices[vertexOffset + corner] = new ParticleVertex(in corners[corner], scale);
        }
    }

    internal static void WriteBillboardVertices(in ParticleRenderPacket packet, Vector3 cameraRight, Vector3 cameraUp,
        Span<VertexPositionColorTexture> vertices)
    {
        float halfWidth = packet.Size.X * 0.5f;
        float halfHeight = packet.Size.Y * 0.5f;
        float rotationCos = MathF.Cos(packet.Rotation);
        float rotationSin = MathF.Sin(packet.Rotation);
        Vector3 rotatedRight = (cameraRight * rotationCos + cameraUp * rotationSin) * halfWidth;
        Vector3 rotatedUp = (-cameraRight * rotationSin + cameraUp * rotationCos) * halfHeight;
        GetFlipbookTextureCoordinates(packet, out Vector2 uvTopLeft, out Vector2 uvTopRight, out Vector2 uvBottomRight, out Vector2 uvBottomLeft);

        Vector3 center = packet.Position;
        if (packet.BillboardPivot != Vector2.Zero)
        {
            float pivotX = packet.FlipX ? -packet.BillboardPivot.X : packet.BillboardPivot.X;
            float pivotY = packet.FlipY ? -packet.BillboardPivot.Y : packet.BillboardPivot.Y;
            center -= (rotatedRight * pivotX + rotatedUp * pivotY) * 2f;
        }

        vertices[0] = new VertexPositionColorTexture(center - rotatedRight + rotatedUp, packet.Color, uvTopLeft);
        vertices[1] = new VertexPositionColorTexture(center + rotatedRight + rotatedUp, packet.Color, uvTopRight);
        vertices[2] = new VertexPositionColorTexture(center + rotatedRight - rotatedUp, packet.Color, uvBottomRight);
        vertices[3] = new VertexPositionColorTexture(center - rotatedRight - rotatedUp, packet.Color, uvBottomLeft);
    }

    // Neighbouring objects of the same state are drawn in one call.
    private void DrawPackets(in RenderFrame frame, RenderStats stats, int startGroup, int endGroup)
    {
        GraphicsDevice graphicsDevice = GraphicsDevice;
        BlendState previousBlendState = graphicsDevice.BlendState;
        DepthStencilState previousDepthStencilState = graphicsDevice.DepthStencilState;
        RasterizerState previousRasterizerState = graphicsDevice.RasterizerState;
        SamplerState previousSamplerState = graphicsDevice.SamplerStates[0];
        IndexBuffer previousIndexBuffer = graphicsDevice.Indices;
        Texture previousTexture = graphicsDevice.Textures[0];

        try
        {
            graphicsDevice.RasterizerState = RasterizerState.CullNone;
            graphicsDevice.SamplerStates[0] = SamplerState.LinearClamp;
            AddStateChanges(stats, 2);

            //  Row-vector convention: world * view * projection, with an identity world.
            _effect.Parameters[ShaderParameterNames.WorldViewProj].SetValue(frame.View * frame.Projection);
            _effect.Parameters[ShaderParameterNames.ColorPipelineIsLinear]?.SetValue(frame.Environment.LinearColorActive ? 1.0f : 0.0f);
            _meshShader.SetParameter(ShaderParameterNames.ColorPipelineIsLinear, frame.Environment.LinearColorActive ? 1.0f : 0.0f);
            var meshContext = new RenderContext { Device = graphicsDevice, Frame = frame, Environment = frame.Environment };

            ReadOnlySpan<ParticleRenderPacket> packets = CollectionsMarshal.AsSpan(_packets);
            ref readonly ParticlePacketGroup first = ref GetGroup(startGroup);
            ref readonly ParticlePacketGroup last = ref GetGroup(endGroup - 1);
            int segmentStartPacketIndex = first.FirstSorted;
            int packetEnd = last.FirstSorted + last.Count;
            int quadStart = first.FirstQuad;
            bool quadsBound = false;
            bool afterMesh = false;
            bool wrapsAlong = false;
            while (segmentStartPacketIndex < packetEnd)
            {
                ref readonly ParticleRenderPacket segmentPacket = ref packets[_sortKeys[segmentStartPacketIndex].PacketIndex];
                if (segmentPacket.RenderMode == ParticleRenderMode.Mesh)
                {
                    DrawMesh(in segmentPacket, in meshContext, stats);
                    segmentStartPacketIndex++;
                    afterMesh = true;
                    quadsBound = false;
                    continue;
                }

                // A segment keeps one technique: the base one when every quad has the factor 1, the HDR one otherwise.
                bool unitFactor = HasUnitColorFactor(in segmentPacket);
                int segmentEndPacketIndex = segmentStartPacketIndex + 1;
                int segmentQuads = segmentPacket.QuadCount;
                while (segmentEndPacketIndex < packetEnd)
                {
                    ref readonly ParticleRenderPacket next = ref packets[_sortKeys[segmentEndPacketIndex].PacketIndex];
                    if (next.RenderMode == ParticleRenderMode.Mesh || !HasSameRenderState(in segmentPacket, in next)
                        || HasUnitColorFactor(in next) != unitFactor)
                    {
                        break;
                    }

                    segmentQuads += next.QuadCount;
                    segmentEndPacketIndex++;
                }

                _effect.CurrentTechnique = unitFactor ? _baseTechnique : _hdrScaleTechnique;

                if (afterMesh)
                {
                    graphicsDevice.RasterizerState = RasterizerState.CullNone;
                    graphicsDevice.SamplerStates[0] = SamplerState.LinearClamp;
                    AddStateChanges(stats, 2);
                    afterMesh = false;
                    wrapsAlong = false;
                }

                if (!quadsBound)
                {
                    graphicsDevice.SetVertexBuffer(_vertexBuffer);
                    graphicsDevice.Indices = _indexBuffer;
                    quadsBound = true;
                }

                if (segmentPacket.WrapsTextureAlong != wrapsAlong)
                {
                    wrapsAlong = segmentPacket.WrapsTextureAlong;
                    graphicsDevice.SamplerStates[0] = wrapsAlong ? _wrapAlongSampler : SamplerState.LinearClamp;
                    AddStateChanges(stats, 1);
                }

                graphicsDevice.BlendState = GetBlendState(segmentPacket.BlendMode);
                graphicsDevice.DepthStencilState = GetDepthStencilState(segmentPacket.DepthTest, segmentPacket.DepthWrite);
                _effect.Parameters[ShaderParameterNames.BasColorTexture].SetValue(UsesWhiteTexture(segmentPacket)
                    ? _whiteTexture
                    : ResolveTexture(segmentPacket.TextureAssetId));
                AddStateChanges(stats, 2);
                AddTextureBind(stats);

                int primitiveCount = segmentQuads * 2;
                int startIndex = quadStart * 6;
                int passCount = _effect.CurrentTechnique.Passes.Count;
                foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, startIndex, primitiveCount);
                }

                AddDrawCalls(stats, passCount);
                quadStart += segmentQuads;
                segmentStartPacketIndex = segmentEndPacketIndex;
            }
        }
        finally
        {
            graphicsDevice.BlendState = previousBlendState;
            graphicsDevice.DepthStencilState = previousDepthStencilState;
            graphicsDevice.RasterizerState = previousRasterizerState;
            graphicsDevice.SamplerStates[0] = previousSamplerState;
            graphicsDevice.Textures[0] = previousTexture;
            graphicsDevice.Indices = previousIndexBuffer;
            graphicsDevice.SetVertexBuffer(null);
        }
    }

    /// <summary>
    /// True when the quads of the packet have the HDR factor 1, exactly (1, 1, 1). They are drawn with the base technique: on
    /// OpenGL the factor is interpolated across the triangle, and an interpolated 1 can differ from 1 by a rounding step, which
    /// would move a pixel by one level (ADR-0397).
    /// </summary>
    internal static bool HasUnitColorFactor(in ParticleRenderPacket packet)
        => packet.ColorScale == Vector3.One;

    private void DrawMesh(in ParticleRenderPacket packet, in RenderContext context, RenderStats stats)
    {
        ParticleMeshResources resources = packet.MeshResources
            ?? throw new InvalidOperationException("A mesh particle render packet must have prepared model resources.");
        var draw = resources.EffectDraw;
        draw.Opacity = packet.Alpha;
        draw.ColorMultiplier = new Vector3(packet.Color.R, packet.Color.G, packet.Color.B) / 255f;
        draw.ColorIntensity = packet.ColorScale;
        Matrix transform = ParticleMeshResources.Transform(packet.Position, packet.MeshOrientation, packet.Size.X);
        GraphicsDevice device = context.Device;
        for (int i = 0; i < resources.Parts.Length; i++)
        {
            ref readonly var part = ref resources.Parts[i];
            var material = draw.Resolve(part.Source);
            device.SetVertexBuffer(part.Mesh.VertexBuffer);
            device.Indices = part.Mesh.IndexBuffer;
            device.BlendState = material.BlendState;
            device.DepthStencilState = material.DepthStencilState;
            device.RasterizerState = material.RasterizerState ?? RasterizerState.CullCounterClockwise;
            device.SamplerStates[0] = material.SamplerState ?? SamplerState.LinearClamp;
            AddStateChanges(stats, 4);
            material.SelectTechnique(_meshShader, in context, part.Mesh.HasVertexColors ? ShaderFeature.VertexColor : ShaderFeature.None);
            material.Bind(_meshShader, in context, part.ModelTransform * transform);
            if (material.BasColor != null)
            {
                AddTextureBind(stats);
            }

            int passes = _meshShader.PassCount;
            for (int pass = 0; pass < passes; pass++)
            {
                _meshShader.ApplyPass(pass);
                device.DrawIndexedPrimitives(PrimitiveType.TriangleList, part.BaseVertex, part.StartIndex, part.PrimitiveCount);
            }
            AddDrawCalls(stats, passes);
        }
    }

    private void AddDrawCalls(RenderStats stats, int count)
    {
        FrameDrawCallCount += count;
        if (stats != null)
        {
            stats.DrawCalls += count;
            stats.EffectBinds += count;
        }
    }

    private void AddTextureBind(RenderStats stats)
    {
        FrameTextureBindCount++;
        if (stats != null)
        {
            stats.TextureBinds++;
        }
    }

    private void AddStateChanges(RenderStats stats, int count)
    {
        FrameStateChangeCount += count;
        if (stats != null)
        {
            stats.StateChanges += count;
        }
    }

    private static bool HasSameRenderState(in ParticleRenderPacket left, in ParticleRenderPacket right)
        => left.BlendMode == right.BlendMode
            && left.DepthTest == right.DepthTest
            && left.DepthWrite == right.DepthWrite
            && left.TextureAssetId == right.TextureAssetId
            && left.WrapsTextureAlong == right.WrapsTextureAlong
            && UsesWhiteTexture(left) == UsesWhiteTexture(right);

    // An explicit quad without a texture is drawn white (ADR-0380); a billboard without a texture, stretched or not, keeps the fallback texture.
    private static bool UsesWhiteTexture(in ParticleRenderPacket packet)
        => packet.ExplicitQuadIndex >= 0 && packet.TextureAssetId == Guid.Empty && !packet.KeepsFallbackTexture;

    internal static void GetFlipbookTextureCoordinates(
        in ParticleRenderPacket packet,
        out Vector2 uvTopLeft,
        out Vector2 uvTopRight,
        out Vector2 uvBottomRight,
        out Vector2 uvBottomLeft)
    {
        int columns = Math.Max(1, packet.FlipbookColumns);
        int rows = Math.Max(1, packet.FlipbookRows);
        long atlasFrameCountLong = (long)columns * rows;
        int atlasFrameCount = atlasFrameCountLong > int.MaxValue ? int.MaxValue : (int)atlasFrameCountLong;
        int frameIndex = Math.Clamp(packet.FlipbookFrameIndex, 0, atlasFrameCount - 1);
        int column = frameIndex % columns;
        int row = frameIndex / columns;
        float inverseColumns = 1.0f / columns;
        float inverseRows = 1.0f / rows;
        float left = column * inverseColumns;
        float top = row * inverseRows;
        float right = left + inverseColumns;
        float bottom = top + inverseRows;

        if (packet.FlipX)
        {
            (left, right) = (right, left);
        }

        if (packet.FlipY)
        {
            (top, bottom) = (bottom, top);
        }

        uvTopLeft = new Vector2(left, top);
        uvTopRight = new Vector2(right, top);
        uvBottomRight = new Vector2(right, bottom);
        uvBottomLeft = new Vector2(left, bottom);
    }

    internal Texture2D ResolveTexture(Guid textureAssetId)
    {
        if (textureAssetId == Guid.Empty || _casaEngineGame == null)
        {
            return _fallbackTexture!;
        }

        if (!_textureHandles.TryGetValue(textureAssetId, out AssetHandle<TextureAsset> handle))
        {
            handle = TryAcquireTexture(textureAssetId);
            _textureHandles[textureAssetId] = handle;
        }

        return handle?.Asset.Resource ?? _fallbackTexture!;
    }

    internal void ForgetFailedTextures()
    {
        foreach (var entry in _textureHandles)
        {
            if (entry.Value == null)
            {
                _textureHandles.Remove(entry.Key);
            }
        }
    }

    // ADR-0037: successful handles are held until Dispose.
    private AssetHandle<TextureAsset> TryAcquireTexture(Guid textureAssetId)
    {
        AssetHandle<TextureAsset> handle = null;
        try
        {
            handle = _casaEngineGame!.AssetContentManager.Acquire<TextureAsset>(textureAssetId);
            handle.Asset.Load(_casaEngineGame.AssetContentManager);
            return handle;
        }
        catch (Exception exception)
        {
            // Once for each id: the null is kept until the failures are forgotten.
            Logs.WriteWarning($"The particle texture {textureAssetId} cannot be loaded: {exception.Message} A placeholder is drawn.");
            handle?.Dispose();
            return null;
        }
    }

    private static Texture2D CreateFallbackTexture(GraphicsDevice graphicsDevice)
    {
        var texture = new Texture2D(graphicsDevice, FallbackTextureSize, FallbackTextureSize, false, SurfaceFormat.Color);
        texture.SetData(new[]
        {
            Color.Magenta,
            Color.White,
            Color.White,
            Color.Magenta,
        });
        return texture;
    }

    private static BlendState GetBlendState(ParticleBlendMode blendMode)
        => blendMode switch
        {
            ParticleBlendMode.Additive => BlendState.Additive,
            ParticleBlendMode.Multiply => MultiplyBlendState,
            ParticleBlendMode.Subtractive => SubtractiveBlendState,
            _ => BlendState.AlphaBlend,
        };

    private static DepthStencilState GetDepthStencilState(bool depthTest, bool depthWrite)
    {
        if (!depthTest)
        {
            return DepthStencilState.None;
        }

        return depthWrite ? DepthStencilState.Default : DepthStencilState.DepthRead;
    }

    private static double GetElapsedMilliseconds(long startTimestamp)
        => (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _vertexBuffer?.Dispose();
            _indexBuffer?.Dispose();
            _effect?.Dispose();
            _meshShader?.Effect.Dispose();
            _fallbackTexture?.Dispose();
            _whiteTexture?.Dispose();
            _wrapAlongSampler.Dispose();
            foreach (AssetHandle<TextureAsset> handle in _textureHandles.Values)
            {
                handle?.Dispose();
            }
            _textureHandles.Clear();
            lock (this)
            {
                Game.RemoveGameComponent<ParticleRendererComponent>();
            }
        }

        base.Dispose(disposing);
    }
}