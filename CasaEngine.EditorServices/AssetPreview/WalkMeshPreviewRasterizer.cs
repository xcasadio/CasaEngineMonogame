using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.AssetPreview;

/// <summary>A top-down picture of a walk mesh: row-major RGBA bytes, the first row at the top.</summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Rgba">Four bytes per pixel, <c>Width * Height * 4</c> bytes.</param>
public sealed record WalkMeshPreviewImage(int Width, int Height, byte[] Rgba)
{
    /// <summary>Reads the colour of the pixel (<paramref name="x"/>, <paramref name="y"/>), as R, G, B, A.</summary>
    public (byte R, byte G, byte B, byte A) GetPixel(int x, int y)
    {
        int offset = ((y * Width) + x) * 4;
        return (Rgba[offset], Rgba[offset + 1], Rgba[offset + 2], Rgba[offset + 3]);
    }
}

/// <summary>
/// Draws a <see cref="WalkMeshAsset"/> or a <see cref="CollisionTriangleMesh"/> seen from above for the read-only preview.
/// The two horizontal axes are the ones that follow the up axis in the cycle X, Y, Z (the first goes to the right, the second
/// goes up), so the picture keeps the handedness of the mesh. Triangles are filled from the lowest to the highest, with a
/// colour that follows their height, so stacked floors show the upper one. Shared edges are green, wall edges red, segments
/// cyan (active), magenta (active and without slide) or gray (inactive), points yellow: the colours of the debug draw.
/// Pure: no graphics device.
/// </summary>
public static class WalkMeshPreviewRasterizer
{
    /// <summary>Empty border around the mesh, in pixels.</summary>
    public const int Margin = 8;

    /// <summary>Smallest accepted <c>maxSide</c>.</summary>
    public const int MinSide = 2 * Margin + 2;

    public static readonly Color Background = new(24, 26, 32, 255);
    public static readonly Color SharedEdge = new(60, 190, 90, 255);
    public static readonly Color WallEdge = new(235, 70, 60, 255);
    public static readonly Color ActiveSegment = new(0, 225, 230, 255);
    public static readonly Color NoSlideSegment = new(235, 60, 225, 255);
    public static readonly Color InactiveSegment = new(140, 140, 140, 255);
    public static readonly Color PointColor = new(250, 220, 40, 255);

    private static readonly Color LowFill = new(40, 70, 120, 255);
    private static readonly Color HighFill = new(150, 190, 215, 255);

    /// <summary>
    /// Draws <paramref name="asset"/>. The longest side of the mesh gets <paramref name="maxSide"/> minus the two margins
    /// pixels; the other side is proportional.
    /// </summary>
    public static WalkMeshPreviewImage Render(WalkMeshAsset asset, int maxSide)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxSide, MinSide);

        int upAxis = asset.UpAxis switch
        {
            WalkMeshUpAxis.X => 0,
            WalkMeshUpAxis.Y => 1,
            _ => 2,
        };

        ReadOnlySpan<WalkMeshTriangle> triangles = asset.Triangles;
        var corners = new int[triangles.Length * 3];
        var neighbors = new int[triangles.Length * 3];
        for (int i = 0; i < triangles.Length; i++)
        {
            for (int k = 0; k < 3; k++)
            {
                corners[(3 * i) + k] = triangles[i].GetVertex(k);
                neighbors[(3 * i) + k] = triangles[i].GetNeighbor(k);
            }
        }

        ReadOnlySpan<WalkMeshSegment> segments = asset.Segments;
        var lines = new PreviewLine[segments.Length];
        for (int i = 0; i < segments.Length; i++)
        {
            WalkMeshSegment segment = segments[i];
            Color color = !segment.Active ? InactiveSegment : segment.NoSlide ? NoSlideSegment : ActiveSegment;
            lines[i] = new PreviewLine(segment.Start, segment.End, color);
        }

        ReadOnlySpan<WalkMeshPoint> points = asset.Points;
        var dots = new Vector3[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            dots[i] = points[i].Position;
        }

        return RenderCore(asset.Vertices.ToArray(), corners, neighbors, upAxis, 1.0f, lines, dots, maxSide);
    }

    /// <summary>
    /// Draws <paramref name="mesh"/> the same way, seen from the side its up vector points to: when the up vector is
    /// negative, the two horizontal axes are swapped so the picture keeps the handedness of the mesh, and the heights are
    /// measured along the up vector. The masks of the triangles are not drawn: the engine gives them no meaning of their own.
    /// A collision mesh has no segments and no points.
    /// </summary>
    public static WalkMeshPreviewImage Render(CollisionTriangleMesh mesh, int maxSide)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxSide, MinSide);

        int upAxis = Math.Abs(mesh.Up.X) > 0.5f ? 0 : Math.Abs(mesh.Up.Y) > 0.5f ? 1 : 2;
        float upSign = Component(mesh.Up, upAxis) < 0.0f ? -1.0f : 1.0f;

        var vertices = new Vector3[mesh.VertexCount];
        for (int i = 0; i < vertices.Length; i++)
        {
            vertices[i] = mesh.GetVertex(i);
        }

        var corners = new int[mesh.TriangleCount * 3];
        var neighbors = new int[mesh.TriangleCount * 3];
        for (int i = 0; i < mesh.TriangleCount; i++)
        {
            ref readonly CollisionMeshTriangle triangle = ref mesh.GetTriangle(i);
            for (int k = 0; k < 3; k++)
            {
                corners[(3 * i) + k] = triangle.GetVertex(k);
                neighbors[(3 * i) + k] = triangle.GetNeighbour(k);
            }
        }

        return RenderCore(vertices, corners, neighbors, upAxis, upSign, [], [], maxSide);
    }

    private readonly record struct PreviewLine(Vector3 Start, Vector3 End, Color Color);

    private static WalkMeshPreviewImage RenderCore(Vector3[] vertices, int[] corners, int[] neighbors, int upAxis,
        float upSign, PreviewLine[] lines, Vector3[] dots, int maxSide)
    {
        int axisA = (upAxis + 1) % 3;
        int axisB = (upAxis + 2) % 3;
        if (upSign < 0.0f)
        {
            (axisA, axisB) = (axisB, axisA);
        }

        int triangleCount = corners.Length / 3;

        float minA = float.MaxValue, maxA = float.MinValue, minB = float.MaxValue, maxB = float.MinValue;
        float minUp = float.MaxValue, maxUp = float.MinValue;
        for (int i = 0; i < vertices.Length; i++)
        {
            float a = Component(vertices[i], axisA);
            float b = Component(vertices[i], axisB);
            float up = Component(vertices[i], upAxis) * upSign;
            minA = Math.Min(minA, a);
            maxA = Math.Max(maxA, a);
            minB = Math.Min(minB, b);
            maxB = Math.Max(maxB, b);
            minUp = Math.Min(minUp, up);
            maxUp = Math.Max(maxUp, up);
        }

        // Segments and points may lie outside the triangles: they count in the framing.
        for (int i = 0; i < lines.Length; i++)
        {
            Extend(lines[i].Start, axisA, axisB, ref minA, ref maxA, ref minB, ref maxB);
            Extend(lines[i].End, axisA, axisB, ref minA, ref maxA, ref minB, ref maxB);
        }

        for (int i = 0; i < dots.Length; i++)
        {
            Extend(dots[i], axisA, axisB, ref minA, ref maxA, ref minB, ref maxB);
        }

        float extentA = maxA - minA;
        float extentB = maxB - minB;
        float longest = Math.Max(extentA, extentB);
        float scale = longest > 0.0f ? (maxSide - (2 * Margin)) / longest : 1.0f;
        int width = (int)MathF.Ceiling(extentA * scale) + (2 * Margin);
        int height = (int)MathF.Ceiling(extentB * scale) + (2 * Margin);
        width = Math.Max(width, MinSide);
        height = Math.Max(height, MinSide);

        var rgba = new byte[width * height * 4];
        var canvas = new Canvas(rgba, width, height);
        canvas.Clear(Background);

        // World to pixel: a goes right, b goes up (so the pixel row goes down).
        Vector2 ToPixel(Vector3 world) => new(
            Margin + ((Component(world, axisA) - minA) * scale),
            height - Margin - ((Component(world, axisB) - minB) * scale));

        Vector2 Corner(int triangle, int corner) => ToPixel(vertices[corners[(3 * triangle) + corner]]);

        // Fill from the lowest triangle to the highest; ties keep the asset order.
        var order = new int[triangleCount];
        var keys = new float[triangleCount];
        for (int i = 0; i < triangleCount; i++)
        {
            order[i] = i;
            keys[i] = (Component(vertices[corners[3 * i]], upAxis)
                       + Component(vertices[corners[(3 * i) + 1]], upAxis)
                       + Component(vertices[corners[(3 * i) + 2]], upAxis)) * upSign / 3.0f;
        }

        Array.Sort(order, (left, right) =>
        {
            int byHeight = keys[left].CompareTo(keys[right]);
            return byHeight != 0 ? byHeight : left.CompareTo(right);
        });
        float upRange = maxUp - minUp;
        for (int n = 0; n < order.Length; n++)
        {
            int index = order[n];
            float t = upRange > 0.0f ? (keys[index] - minUp) / upRange : 0.5f;
            Color fill = Color.Lerp(LowFill, HighFill, Math.Clamp(t, 0.0f, 1.0f));

            canvas.FillTriangle(Corner(index, 0), Corner(index, 1), Corner(index, 2), fill);
        }

        // Shared edges once (from the lower triangle index), then the walls on top.
        for (int i = 0; i < triangleCount; i++)
        {
            for (int edge = 0; edge < 3; edge++)
            {
                if (neighbors[(3 * i) + edge] < i)
                {
                    // A wall (-1) is drawn below, and a shared edge is drawn once, from the lower triangle index.
                    continue;
                }

                canvas.DrawLine(Corner(i, edge), Corner(i, (edge + 1) % 3), SharedEdge);
            }
        }

        for (int i = 0; i < triangleCount; i++)
        {
            for (int edge = 0; edge < 3; edge++)
            {
                if (neighbors[(3 * i) + edge] < 0)
                {
                    canvas.DrawLine(Corner(i, edge), Corner(i, (edge + 1) % 3), WallEdge);
                }
            }
        }

        for (int i = 0; i < lines.Length; i++)
        {
            canvas.DrawLine(ToPixel(lines[i].Start), ToPixel(lines[i].End), lines[i].Color);
        }

        for (int i = 0; i < dots.Length; i++)
        {
            canvas.FillSquare(ToPixel(dots[i]), 2, PointColor);
        }

        return new WalkMeshPreviewImage(width, height, rgba);
    }

    private static float Component(in Vector3 v, int axis) => axis switch
    {
        0 => v.X,
        1 => v.Y,
        _ => v.Z,
    };

    private static void Extend(in Vector3 v, int axisA, int axisB, ref float minA, ref float maxA, ref float minB, ref float maxB)
    {
        float a = Component(v, axisA);
        float b = Component(v, axisB);
        minA = Math.Min(minA, a);
        maxA = Math.Max(maxA, a);
        minB = Math.Min(minB, b);
        maxB = Math.Max(maxB, b);
    }

    private readonly struct Canvas
    {
        private readonly byte[] _rgba;
        private readonly int _width;
        private readonly int _height;

        public Canvas(byte[] rgba, int width, int height)
        {
            _rgba = rgba;
            _width = width;
            _height = height;
        }

        public void Clear(Color color)
        {
            for (int i = 0; i < _rgba.Length; i += 4)
            {
                _rgba[i] = color.R;
                _rgba[i + 1] = color.G;
                _rgba[i + 2] = color.B;
                _rgba[i + 3] = color.A;
            }
        }

        public void Set(int x, int y, Color color)
        {
            if ((uint)x >= (uint)_width || (uint)y >= (uint)_height)
            {
                return;
            }

            int offset = ((y * _width) + x) * 4;
            _rgba[offset] = color.R;
            _rgba[offset + 1] = color.G;
            _rgba[offset + 2] = color.B;
            _rgba[offset + 3] = color.A;
        }

        public void FillSquare(Vector2 center, int radius, Color color)
        {
            int cx = (int)MathF.Round(center.X);
            int cy = (int)MathF.Round(center.Y);
            for (int y = cy - radius; y <= cy + radius; y++)
            {
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    Set(x, y, color);
                }
            }
        }

        /// <summary>Bresenham line between two pixel positions.</summary>
        public void DrawLine(Vector2 from, Vector2 to, Color color)
        {
            int x0 = (int)MathF.Round(from.X);
            int y0 = (int)MathF.Round(from.Y);
            int x1 = (int)MathF.Round(to.X);
            int y1 = (int)MathF.Round(to.Y);
            int dx = Math.Abs(x1 - x0);
            int dy = -Math.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1;
            int sy = y0 < y1 ? 1 : -1;
            int error = dx + dy;
            while (true)
            {
                Set(x0, y0, color);
                if (x0 == x1 && y0 == y1)
                {
                    return;
                }

                int doubled = 2 * error;
                if (doubled >= dy)
                {
                    error += dy;
                    x0 += sx;
                }

                if (doubled <= dx)
                {
                    error += dx;
                    y0 += sy;
                }
            }
        }

        /// <summary>Fills the triangle with the pixels whose centre is inside it or on its border.</summary>
        public void FillTriangle(Vector2 p0, Vector2 p1, Vector2 p2, Color color)
        {
            float area = ((p1.X - p0.X) * (p2.Y - p0.Y)) - ((p2.X - p0.X) * (p1.Y - p0.Y));
            if (area == 0.0f)
            {
                return;
            }

            int minX = Math.Max(0, (int)MathF.Floor(Math.Min(p0.X, Math.Min(p1.X, p2.X))));
            int maxX = Math.Min(_width - 1, (int)MathF.Ceiling(Math.Max(p0.X, Math.Max(p1.X, p2.X))));
            int minY = Math.Max(0, (int)MathF.Floor(Math.Min(p0.Y, Math.Min(p1.Y, p2.Y))));
            int maxY = Math.Min(_height - 1, (int)MathF.Ceiling(Math.Max(p0.Y, Math.Max(p1.Y, p2.Y))));
            float sign = area > 0.0f ? 1.0f : -1.0f;
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float w0 = sign * (((p2.X - p1.X) * (p.Y - p1.Y)) - ((p2.Y - p1.Y) * (p.X - p1.X)));
                    float w1 = sign * (((p0.X - p2.X) * (p.Y - p2.Y)) - ((p0.Y - p2.Y) * (p.X - p2.X)));
                    float w2 = sign * (((p1.X - p0.X) * (p.Y - p0.Y)) - ((p1.Y - p0.Y) * (p.X - p0.X)));
                    if (w0 >= 0.0f && w1 >= 0.0f && w2 >= 0.0f)
                    {
                        Set(x, y, color);
                    }
                }
            }
        }
    }
}
