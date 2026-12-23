using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Separates in depth the parts of a sprite that lie in one plane of the world (ADR-0411). Each part is brought toward the
/// viewer along its lines of sight, by a very small step times its rank: its picture on the screen does not move, only its
/// depth does. The step is the larger of a number of steps of a 24-bit depth buffer at the distance of the sprite and of the
/// rounding of the coordinates of the world.
/// </summary>
internal readonly struct SpriteDepthStep
{
    /// <summary>Steps of a 24-bit depth buffer between two parts, measured by <c>SpriteOrientationGpuTests</c>.</summary>
    internal const float DepthBufferSteps = 16f;

    /// <summary>Part of the largest coordinate that two parts are apart at least: eight times its single-precision rounding.</summary>
    internal const float CoordinateSteps = 1f / (1 << 20);

    //  A sprite never comes closer than this part of its distance, however many parts it has.
    private const float MaxAdvance = 0.5f;

    private readonly Vector3 _viewer;
    private readonly Vector3 _backward;
    private readonly float _step;
    private readonly float _rounding;
    private readonly bool _isPerspective;

    public SpriteDepthStep(in ViewBasis view, in Matrix projection, Vector3 position)
    {
        _viewer = view.Position;
        _backward = view.Backward;
        _isPerspective = projection.M44 == 0f;

        const float depthResolution = DepthBufferSteps / (1 << 24);
        var coordinates = CoordinateSteps * MathF.Max(MaxCoordinate(position), MaxCoordinate(view.Position));
        _rounding = coordinates;
        if (_isPerspective)
        {
            //  Depth in the buffer: M43 / distance, up to a constant. As a part of the distance, one step is distance / M43.
            //  The distance is the one to the viewer and not to its plane: the origin of a sprite that goes past the camera can lie
            //  in that plane. Nothing nearer than the near plane, M43 / M33, is drawn.
            var distance = MathF.Max(Vector3.Distance(view.Position, position), projection.M43 / projection.M33);
            _step = MathF.Max(depthResolution * distance / MathF.Abs(projection.M43), coordinates / distance);
        }
        else
        {
            _step = MathF.Max(depthResolution / MathF.Abs(projection.M33), coordinates);
        }
    }

    /// <summary>The plane of the part of rank <paramref name="rank"/> (0 is the farthest) of a sprite of plane <paramref name="plane"/>.</summary>
    public Matrix Apply(in Matrix plane, int rank)
    {
        if (!_isPerspective)
        {
            var result = plane;
            result.Translation += _backward * (_step * rank);
            return result;
        }

        var factor = 1f - MathF.Min(_step * rank, MaxAdvance);
        var advanced = plane;
        advanced.M11 *= factor;
        advanced.M12 *= factor;
        advanced.M13 *= factor;
        advanced.M21 *= factor;
        advanced.M22 *= factor;
        advanced.M23 *= factor;
        advanced.M31 *= factor;
        advanced.M32 *= factor;
        advanced.M33 *= factor;
        advanced.Translation = _viewer + (plane.Translation - _viewer) * factor;
        return advanced;
    }

    /// <summary>
    /// The least distance of a sprite of <paramref name="partCount"/> parts whose first one is no nearer than
    /// <paramref name="depth"/>, the rounding of its coordinates included. One part more than there is gives a margin.
    /// </summary>
    internal float GetNearestDepth(float depth, int partCount)
    {
        return _isPerspective
            ? (depth - _rounding) * (1f - MathF.Min(_step * (partCount + 1), MaxAdvance))
            : depth - _step * (partCount + 1);
    }

    private static float MaxCoordinate(Vector3 position)
    {
        return MathF.Max(MathF.Abs(position.X), MathF.Max(MathF.Abs(position.Y), MathF.Abs(position.Z)));
    }
}
