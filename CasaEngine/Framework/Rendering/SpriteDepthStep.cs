using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Separates in depth the parts of a sprite that lie in one plane of the world (ADR-0391). Each part is brought toward the
/// viewer along its lines of sight, by a very small step times its rank: its picture on the screen does not move, only its
/// depth does. The step is the larger of a number of steps of a 24-bit depth buffer at the distance of the sprite and of the
/// rounding of the coordinates of the world.
/// <see cref="BringNearer"/> moves a whole sprite the same way, by a distance the game chooses.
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
    private readonly bool _isPerspective;

    public SpriteDepthStep(in ViewBasis view, in Matrix projection, Vector3 position)
    {
        _viewer = view.Position;
        _backward = view.Backward;
        _isPerspective = projection.M44 == 0f;

        var largest = MathF.Max(MaxCoordinate(position), MaxCoordinate(view.Position));
        //  The distance is the one to the viewer and not to its plane: the origin of a sprite that goes past the camera can lie
        //  in that plane. Nothing nearer than the near plane is drawn.
        _step = ComputeStep(in projection, largest, MathF.Max(Vector3.Distance(view.Position, position), GetNearPlane(in projection)));
    }

    /// <summary>The plane of the part of rank <paramref name="rank"/> (0 is the farthest) of a sprite of plane <paramref name="plane"/>.</summary>
    public Matrix Apply(in Matrix plane, int rank)
    {
        return _isPerspective
            ? Shrink(in plane, _viewer, 1f - MathF.Min(_step * rank, MaxAdvance))
            : Translate(in plane, _backward * (_step * rank));
    }

    /// <summary>
    /// The plane of a sprite brought toward the viewer by <paramref name="offset"/> units of the world, along the lines of sight:
    /// its picture on the screen does not move. The offset is exact at the depth of the origin of the sprite. It is reduced when
    /// it would take a point of the sprite, or the last of its parts, past the near plane of the camera.
    /// </summary>
    /// <param name="plane">The plane of the sprite: x to the right, y up, the scale included.</param>
    /// <param name="offset">Distance to come nearer, 0 or more.</param>
    /// <param name="localRadius">Distance from the origin of the sprite to its farthest corner, in the plane, before the scale.</param>
    /// <param name="partCount">Number of parts that <see cref="Apply"/> separates afterwards.</param>
    public static Matrix BringNearer(in Matrix plane, float offset, float localRadius, int partCount, in ViewBasis view, in Matrix projection)
    {
        var depth = Vector3.Dot(view.Position - plane.Translation, view.Backward);
        var nearest = depth - localRadius * GetDepthPerUnit(in plane, view.Backward);
        var nearPlane = GetNearPlane(in projection);
        var largest = MathF.Max(MaxCoordinate(plane.Translation), MaxCoordinate(view.Position));

        //  The largest step the parts can take between here and the near plane. One more than they need covers the rounding.
        var distance = MathF.Max(Vector3.Distance(view.Position, plane.Translation), nearPlane);
        var step = MathF.Max(ComputeStep(in projection, largest, nearPlane), ComputeStep(in projection, largest, distance));
        var reserve = step * (partCount + 1);
        if (projection.M44 != 0f)
        {
            var available = MathF.Max(nearest - nearPlane - reserve, 0f);
            return Translate(in plane, view.Backward * MathF.Min(offset, available));
        }

        var limit = nearPlane / (1f - MathF.Min(reserve, MaxAdvance));
        return nearest <= limit
            ? plane
            : Shrink(in plane, view.Position, MathF.Max((depth - offset) / depth, limit / nearest));
    }

    //  Depth in the buffer of a perspective: M43 / distance, up to a constant. As a part of the distance, one step is distance / M43.
    //  In an orthographic projection the step is a distance.
    private static float ComputeStep(in Matrix projection, float largestCoordinate, float distance)
    {
        const float depthResolution = DepthBufferSteps / (1 << 24);
        var coordinates = CoordinateSteps * largestCoordinate;
        return projection.M44 == 0f
            ? MathF.Max(depthResolution * distance / MathF.Abs(projection.M43), coordinates / distance)
            : MathF.Max(depthResolution / MathF.Abs(projection.M33), coordinates);
    }

    //  The same in a perspective and in an orthographic projection.
    internal static float GetNearPlane(in Matrix projection) => projection.M43 / projection.M33;

    //  How much nearer to the viewer a point of the plane can be than another one, one unit away in the plane.
    private static float GetDepthPerUnit(in Matrix plane, Vector3 backward)
    {
        var alongX = plane.M11 * backward.X + plane.M12 * backward.Y + plane.M13 * backward.Z;
        var alongY = plane.M21 * backward.X + plane.M22 * backward.Y + plane.M23 * backward.Z;
        return MathF.Sqrt(alongX * alongX + alongY * alongY);
    }

    private static Matrix Translate(in Matrix plane, Vector3 offset)
    {
        var result = plane;
        result.Translation += offset;
        return result;
    }

    //  A reduction centred on the viewer: every point stays on its line of sight.
    private static Matrix Shrink(in Matrix plane, Vector3 viewer, float factor)
    {
        var result = plane;
        result.M11 *= factor;
        result.M12 *= factor;
        result.M13 *= factor;
        result.M21 *= factor;
        result.M22 *= factor;
        result.M23 *= factor;
        result.M31 *= factor;
        result.M32 *= factor;
        result.M33 *= factor;
        result.Translation = viewer + (plane.Translation - viewer) * factor;
        return result;
    }

    private static float MaxCoordinate(Vector3 position)
    {
        return MathF.Max(MathF.Abs(position.X), MathF.Max(MathF.Abs(position.Y), MathF.Abs(position.Z)));
    }
}
