using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>
/// The shape one visual effect element gives a mesh of a shared static model (ADR-0410): a mesh of its own, with a dynamic vertex
/// buffer that holds the blended shape, and the indices, sub-meshes and materials of the source. Every pass that draws
/// <see cref="Mesh"/> therefore draws the shape, without anything to know about it. The source is never changed.
/// </summary>
internal sealed class StaticMorphMeshInstance : IDisposable
{
    private readonly StaticModelMesh _source;
    private readonly StaticMorphClip _clip;
    private readonly StaticMorphChannel _channel;
    private readonly bool _loop;
    private readonly StaticMorphWeights _restWeights;
    private readonly VertexPositionNormalTexture[] _baseVertices;
    private readonly StaticMorphTarget[] _targets;
    private readonly Vector3[] _positions;
    private readonly Color[] _baseColors;
    private readonly Color[] _colors;
    private readonly Vector4[] _colorWork;
    private readonly VertexPositionNormalTexture[] _vertices;
    private readonly VertexPositionNormalTextureColor[] _coloredVertices;
    private readonly DynamicVertexBuffer _vertexBuffer;
    private StaticMorphSample _shown;
    private bool _hasShape;

    /// <param name="source">The mesh of the model. Its own shape is the base of the targets.</param>
    /// <param name="clip">The clip that is played.</param>
    /// <param name="channel">The channel of the clip that moves the node of the mesh, or null: the mesh then keeps <paramref name="restWeights"/>.</param>
    /// <param name="restWeights">The weights the node has when nothing moves it.</param>
    /// <param name="loop">True plays the clip again when it ends.</param>
    public StaticMorphMeshInstance(StaticModelMesh source, StaticMorphClip clip, StaticMorphChannel channel, StaticMorphWeights restWeights, bool loop)
    {
        _source = source;
        _clip = clip;
        _channel = channel;
        _restWeights = restWeights;
        _loop = loop;
        _baseVertices = source.GetVertices().ToArray();
        _targets = source.MorphTargets.ToArray();
        _positions = new Vector3[_baseVertices.Length];
        Bounds = channel != null ? source.GetMorphBounds(channel) : source.GetMorphBounds(restWeights);
        GraphicsDevice device = source.VertexBuffer?.GraphicsDevice;
        if (source.HasVertexColors)
        {
            _baseColors = source.GetColors().ToArray();
            _colors = new Color[_baseColors.Length];
            _colorWork = new Vector4[_baseColors.Length];
            _coloredVertices = Array.ConvertAll(_baseVertices, static vertex => new VertexPositionNormalTextureColor(vertex.Position, vertex.Normal, vertex.TextureCoordinate, default));
            _vertexBuffer = device == null ? null : new DynamicVertexBuffer(device, typeof(VertexPositionNormalTextureColor), _baseVertices.Length, BufferUsage.WriteOnly);
        }
        else
        {
            _vertices = (VertexPositionNormalTexture[])_baseVertices.Clone();
            _vertexBuffer = device == null ? null : new DynamicVertexBuffer(device, typeof(VertexPositionNormalTexture), _baseVertices.Length, BufferUsage.WriteOnly);
        }

        Mesh = source.CreateShapeInstance(_vertexBuffer, Bounds);
    }

    /// <summary>The mesh to draw, with the shape of the last <see cref="Show"/>. It has no tangents: an effect is not lit.</summary>
    public StaticModelMesh Mesh { get; }

    /// <summary>The box, in the space of the mesh, that holds every shape of the clip.</summary>
    public BoundingBox Bounds { get; }

    /// <summary>How many times a shape was blended and sent.</summary>
    internal int BlendCount { get; private set; }

    /// <summary>The position of every vertex of the shape shown.</summary>
    internal ReadOnlySpan<Vector3> Positions => _positions;

    /// <summary>
    /// Gives the mesh the shape of the clip at <paramref name="time"/>, seconds that go on past the end of the clip. Blends and
    /// sends the vertices only when the shape changes, so the views that draw the same instant share the work of the first one.
    /// Allocates nothing.
    /// </summary>
    public void Show(double time)
    {
        // The materials of the model can be resolved again while the effect plays.
        Mesh.Material = _source.Material;
        StaticMorphSample sample = _channel == null ? default : StaticMorphSampler.Sample(_channel, StaticMorphSampler.GetClipTime(_clip, time, _loop));
        if (_hasShape && sample == _shown)
        {
            return;
        }

        _hasShape = true;
        _shown = sample;
        BlendCount++;
        StaticMorphShape shape = _channel == null ? new StaticMorphShape(_restWeights) : StaticMorphSampler.GetShape(_channel, sample);
        StaticMorphBlender.BlendPositions(_baseVertices, _targets, shape, _positions);
        if (_coloredVertices != null)
        {
            StaticMorphBlender.BlendColors(_baseColors, _targets, shape, _colorWork, _colors);
            for (int index = 0; index < _coloredVertices.Length; index++)
            {
                ref VertexPositionNormalTextureColor vertex = ref _coloredVertices[index];
                vertex.Position = _positions[index];
                vertex.Color = _colors[index];
            }

            _vertexBuffer?.SetData(_coloredVertices, 0, _coloredVertices.Length, SetDataOptions.Discard);
            return;
        }

        for (int index = 0; index < _vertices.Length; index++)
        {
            _vertices[index].Position = _positions[index];
        }

        _vertexBuffer?.SetData(_vertices, 0, _vertices.Length, SetDataOptions.Discard);
    }

    /// <summary>Frees the vertex buffer of the instance; what it shares with the model stays.</summary>
    public void Dispose() => _vertexBuffer?.Dispose();
}
