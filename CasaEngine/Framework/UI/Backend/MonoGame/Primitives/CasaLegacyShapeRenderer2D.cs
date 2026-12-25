using MGUI.Shared.Helpers;
using MGUI.Shared.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoGame.Extended;
using MonoGame.Extended.Triangulation;
using MonoGame.Extended.VectorDraw;
using WindingOrder = MonoGame.Extended.Triangulation.WindingOrder;

namespace CasaEngine.Framework.UI.Backend.MonoGame.Primitives;

internal sealed class CasaLegacyShapeRenderer2D : IShapeRenderer2D
{
    private readonly CasaDrawTransaction _owner;

    private const int CircleMaxSides = 256;

    public CasaLegacyShapeRenderer2D(CasaDrawTransaction owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        _owner = owner;
    }

    public void StrokeAndFillRectangle(Vector2 origin, RectangleF destination, Color strokeColor, Color fillColor, Thickness strokeThickness, DrawContext? preferredContext = null)
    {
        FillRectangle(origin, destination.GetCompressed(strokeThickness), fillColor, preferredContext);
        StrokeRectangle(origin, destination, strokeColor, strokeThickness, preferredContext);
    }

    public void StrokeRectangle(Vector2 origin, RectangleF destination, Color color, Thickness thickness, DrawContext? preferredContext = null)
    {
        if (destination.Width.IsAlmostZero() || destination.Height.IsAlmostZero() || thickness.IsEmpty())
        {
            return;
        }

        DrawContext context = _owner.ResolveDrawContext(preferredContext, DrawContext.Sprites);
        _owner.EnsureDrawContext(context);

        float leftEdgeWidth = Math.Min(thickness.Left, destination.Width);
        float topEdgeHeight = Math.Min(thickness.Top, destination.Height);
        float rightEdgeWidth = Math.Min(thickness.Right, destination.Width);
        float bottomEdgeHeight = Math.Min(thickness.Bottom, destination.Height);

        if (leftEdgeWidth > 0.0f && !leftEdgeWidth.IsAlmostZero())
        {
            RectangleF leftEdge = new(destination.Left, destination.Top + topEdgeHeight, leftEdgeWidth, destination.Height - topEdgeHeight - bottomEdgeHeight);
            FillRectangle(origin, leftEdge, color, context);
        }

        if (topEdgeHeight > 0.0f && !topEdgeHeight.IsAlmostZero())
        {
            RectangleF topEdge = new(destination.Left, destination.Top, destination.Width, topEdgeHeight);
            FillRectangle(origin, topEdge, color, context);
        }

        if (rightEdgeWidth > 0.0f && !rightEdgeWidth.IsAlmostZero())
        {
            RectangleF rightEdge = new(destination.Right - rightEdgeWidth, destination.Top + topEdgeHeight, rightEdgeWidth, destination.Height - topEdgeHeight - bottomEdgeHeight);
            FillRectangle(origin, rightEdge, color, context);
        }

        if (bottomEdgeHeight > 0.0f && !bottomEdgeHeight.IsAlmostZero())
        {
            RectangleF bottomEdge = new(destination.Left, destination.Bottom - bottomEdgeHeight, destination.Width, bottomEdgeHeight);
            FillRectangle(origin, bottomEdge, color, context);
        }
    }

    public void FillRectangle(Vector2 origin, RectangleF destination, Color color, DrawContext? preferredContext = null)
    {
        if (destination.Width.IsAlmostZero() || destination.Height.IsAlmostZero() || color.A == 0)
        {
            return;
        }

        DrawContext context = _owner.ResolveDrawContext(preferredContext, DrawContext.Sprites);
        _owner.EnsureDrawContext(context);

        switch (context)
        {
            case DrawContext.Sprites:
                _owner.SpriteBatch.FillRectangle(destination.GetTranslated(origin), color);
                break;

            case DrawContext.Primitives:
                _rectangleVertices[0] = new Vector2(0, 0);
                _rectangleVertices[1] = new Vector2(destination.Width, 0);
                _rectangleVertices[2] = new Vector2(destination.Width, destination.Height);
                _rectangleVertices[3] = new Vector2(0, destination.Height);
                FillPolygonPrimitive(destination.Position + origin, _rectangleVertices, color);
                break;

            default:
                throw new NotImplementedException($"Unrecognized {nameof(DrawContext)}: {context}");
        }
    }

    public void StrokeAndFillCircle(Vector2 center, Color strokeColor, Color fillColor, float radius, float strokeThickness = 1.0f, int numSides = 32, DrawContext? preferredContext = null)
    {
        if (radius <= 0.0f || radius.IsAlmostZero())
        {
            return;
        }

        if (radius.IsAlmostEqual(strokeThickness))
        {
            FillCircle(center, strokeColor, radius, numSides, preferredContext);
            return;
        }

        FillCircle(center, fillColor, radius, numSides, preferredContext);
        StrokeCircle(center, strokeColor, radius, strokeThickness, numSides, preferredContext);
    }

    public void StrokeCircle(Vector2 center, Color color, float radius, float thickness = 1.0f, int numSides = 32, DrawContext? preferredContext = null)
    {
        if (radius <= 0.0f || radius.IsAlmostZero() || thickness <= 0.0f || thickness.IsAlmostZero())
        {
            return;
        }

        ValidateCircleSides(nameof(StrokeCircle), numSides);

        DrawContext context = _owner.ResolveDrawContext(preferredContext, DrawContext.Sprites);
        _owner.EnsureDrawContext(context);

        switch (context)
        {
            case DrawContext.Sprites:
                _owner.SpriteBatch.DrawCircle(center, radius, numSides, color, thickness, 0.0f);
                break;

            case DrawContext.Primitives:
                Span<Vector2> vertices = GetOutlineBuffer(numSides);
                CasaShapeGeometry.FillEllipseVertices(vertices, center, radius, radius);
                for (int i = 0; i < vertices.Length; i++)
                {
                    vertices[i] += (center - vertices[i]).NormalizedCopy().Scale(thickness / 2f);
                }

                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector2 currentStart = vertices[i];
                    Vector2 currentEnd = vertices[(i + 1) % vertices.Length];
                    Vector2 previousStart = vertices[(i - 1 + vertices.Length) % vertices.Length];

                    StrokeLineSegment(Vector2.Zero, currentStart, currentEnd, color, thickness, context);

                    Vector2 v0 = currentStart;
                    Vector2 v1 = v0 + (currentEnd - currentStart).RightNormal().NormalizedCopy().Scale(thickness / 2f);
                    Vector2 v2 = v0 + (previousStart - currentStart).LeftNormal().NormalizedCopy().Scale(thickness / 2f);
                    FillTrianglePrimitive(Vector2.Zero, v0, v1, v2, color);
                }
                break;

            default:
                throw new NotImplementedException($"Unrecognized {nameof(DrawContext)}: {context}");
        }
    }

    public void FillCircle(Vector2 center, Color color, float radius, int numSides = 32, DrawContext? preferredContext = null)
    {
        if (radius <= 0.0f || radius.IsAlmostZero())
        {
            return;
        }

        ValidateCircleSides(nameof(FillCircle), numSides);

        DrawContext context = _owner.ResolveDrawContext(preferredContext, DrawContext.Sprites);
        _owner.EnsureDrawContext(context);

        switch (context)
        {
            case DrawContext.Sprites:
                Texture2D circleTexture = _owner.Renderer.GetOrCreateWhiteCircleTexture(radius, null, null);
                float scale = radius * 2 / circleTexture.Width;
                _owner.DrawTextureAt(circleTexture, null, center - new Vector2(radius), color, Vector2.Zero, 0, scale, scale);
                break;

            case DrawContext.Primitives:
                _owner.PrimitiveDrawing.DrawSolidEllipse(center, new Vector2(radius), numSides, color, false);
                break;

            default:
                throw new NotImplementedException($"Unrecognized {nameof(DrawContext)}: {context}");
        }
    }

    public void FillEllipse(Vector2 center, float radiusX, float radiusY, Color color, int numSides = 32, DrawContext? preferredContext = null)
    {
        if (radiusX <= 0.0f || radiusX.IsAlmostZero() || radiusY <= 0.0f || radiusY.IsAlmostZero())
        {
            return;
        }

        ValidateCircleSides(nameof(FillEllipse), numSides);
        _owner.EnsureDrawContext(DrawContext.Primitives);
        _owner.PrimitiveDrawing.DrawSolidEllipse(center, new Vector2(radiusX, radiusY), numSides, color, false);
    }

    public void StrokeEllipse(Vector2 center, float radiusX, float radiusY, Color color, float thickness = 1.0f, int numSides = 32, DrawContext? preferredContext = null)
    {
        if (radiusX <= 0.0f || radiusX.IsAlmostZero() || radiusY <= 0.0f || radiusY.IsAlmostZero() || thickness <= 0.0f || thickness.IsAlmostZero())
        {
            return;
        }

        ValidateCircleSides(nameof(StrokeEllipse), numSides);

        DrawContext context = _owner.ResolveDrawContext(preferredContext, DrawContext.Sprites);
        _owner.EnsureDrawContext(context);

        Span<Vector2> vertices = GetOutlineBuffer(numSides);
        CasaShapeGeometry.FillEllipseVertices(vertices, center, radiusX, radiusY);
        for (int i = 0; i < numSides; i++)
        {
            StrokeLineSegment(Vector2.Zero, vertices[i], vertices[(i + 1) % numSides], color, thickness, context);
        }
    }

    public void StrokeAndFillEllipse(Vector2 center, float radiusX, float radiusY, Color strokeColor, Color fillColor, float strokeThickness = 1.0f, int numSides = 32, DrawContext? preferredContext = null)
    {
        if (radiusX <= 0.0f || radiusX.IsAlmostZero() || radiusY <= 0.0f || radiusY.IsAlmostZero())
        {
            return;
        }

        if (radiusX.IsAlmostEqual(strokeThickness) || radiusY.IsAlmostEqual(strokeThickness))
        {
            FillEllipse(center, radiusX, radiusY, strokeColor, numSides, preferredContext);
            return;
        }

        FillEllipse(center, radiusX, radiusY, fillColor, numSides, preferredContext);
        StrokeEllipse(center, radiusX, radiusY, strokeColor, strokeThickness, numSides, preferredContext);
    }

    public void StrokeAndFillPolygon(Vector2 origin, IReadOnlyList<Vector2> vertices, Color strokeColor, Color fillColor, float strokeThickness = 1.0f, bool centerLinesOnVertices = true, WindingOrder? order = null)
    {
        if (vertices == null || vertices.Count == 0)
        {
            throw new ArgumentException(null, nameof(vertices));
        }

        if (!centerLinesOnVertices && strokeColor == fillColor)
        {
            FillPolygon(origin, vertices, strokeColor);
            return;
        }

        FillPolygon(origin, vertices, fillColor);
        StrokePolygon(origin, vertices, strokeColor, strokeThickness, centerLinesOnVertices, order, DrawContext.Primitives);
    }

    public void StrokePolygon(Vector2 origin, IReadOnlyList<Vector2> vertices, Color color, float thickness = 1.0f, bool centerLinesOnVertices = true, WindingOrder? order = null, DrawContext? preferredContext = null)
    {
        if (thickness <= 0.0f || thickness.IsAlmostZero())
        {
            return;
        }

        if (vertices == null || vertices.Count == 0)
        {
            throw new ArgumentException(null, nameof(vertices));
        }

        DrawContext context = _owner.ResolveDrawContext(preferredContext, DrawContext.Sprites);
        _owner.EnsureDrawContext(context);

        //  The edges are the consecutive pairs of vertices, and the last vertex paired with the first one when there are more than two vertices
        //  (what GeneralUtils.SelectConsecutivePairs(true) enumerates), walked by index: a contour allocates nothing.
        int count = vertices.Count;
        int edgeCount = count < 3 ? count - 1 : count;

        if (centerLinesOnVertices)
        {
            for (int i = 0; i < edgeCount; i++)
            {
                StrokeLineSegment(origin, vertices[i], vertices[i + 1 == count ? 0 : i + 1], color, thickness, context);
            }

            return;
        }

        switch (context)
        {
            case DrawContext.Sprites:
                //  DrawPolygon draws the polygon counter-clockwise: the polygon of the caller as it is, or a view of it in the opposite order. It reads the polygon during the call and neither modifies nor keeps it.
                if (GetWindingOrder(vertices, false) == WindingOrder.CounterClockwise)
                {
                    _owner.SpriteBatch.DrawPolygon(origin, vertices, color, thickness, 0.0f);
                }
                else
                {
                    _reversedPolygon.Source = vertices;
                    _owner.SpriteBatch.DrawPolygon(origin, _reversedPolygon, color, thickness, 0.0f);
                    _reversedPolygon.Source = null;
                }
                break;

            case DrawContext.Primitives:
                switch (order ?? GetWindingOrder(vertices, true))
                {
                    case WindingOrder.Clockwise:
                        for (int i = 0; i < edgeCount; i++)
                        {
                            Vector2 start = vertices[i];
                            Vector2 end = vertices[i + 1 == count ? 0 : i + 1];
                            Vector2 offset = (end - start).RightNormal().NormalizedCopy().Scale(thickness);
                            FillTrianglePrimitive(origin, start, end, end + offset, color);
                            FillTrianglePrimitive(origin, end + offset, start + offset, start, color);
                        }
                        break;

                    case WindingOrder.CounterClockwise:
                        for (int i = 0; i < edgeCount; i++)
                        {
                            Vector2 start = vertices[i];
                            Vector2 end = vertices[i + 1 == count ? 0 : i + 1];
                            Vector2 offset = (end - start).LeftNormal().NormalizedCopy().Scale(thickness);
                            FillTrianglePrimitive(origin, start, end, end + offset, color);
                            FillTrianglePrimitive(origin, end + offset, start + offset, start, color);
                        }
                        break;

                    default:
                        throw new NotImplementedException($"Unrecognized {nameof(WindingOrder)}: {order}");
                }
                break;

            default:
                throw new NotImplementedException($"Unrecognized {nameof(DrawContext)}: {context}");
        }
    }

    /// <summary>The winding order that <see cref="Triangulator.DetermineWindingOrder"/> gives, by the same sum in the same order, without the array it takes.
    /// <paramref name="closed"/> true: the polygon closed by its first vertex, as <c>Triangulator.DetermineWindingOrder(vertices.Append(vertices[0]).ToArray())</c> (the winding of the lines inside the vertices).
    /// <paramref name="closed"/> false: the polygon as it is, as <c>Triangulator.DetermineWindingOrder(vertices.ToArray())</c> (the winding that <c>EnsureWindingOrder</c> tests in the sprites context).</summary>
    private static WindingOrder GetWindingOrder(IReadOnlyList<Vector2> vertices, bool closed)
    {
        int count = vertices.Count;
        Vector2 previous = closed ? vertices[0] : vertices[count - 1];
        float sum = 0f;
        for (int i = 0; i <= (closed ? count : count - 1); i++)
        {
            Vector2 current = i == count ? vertices[0] : vertices[i];
            sum += (current.X - previous.X) * (current.Y + previous.Y);
            previous = current;
        }

        return sum > 0f ? WindingOrder.Clockwise : WindingOrder.CounterClockwise;
    }

    /// <summary>The polygon that <c>Triangulator.ReverseWindingOrder</c> gives (the first vertex, then the others in the opposite order), read through the polygon it reverses instead of copied.
    /// The renderer keeps one: <see cref="StrokePolygon"/> sets <see cref="Source"/> for the duration of one call.</summary>
    private sealed class ReversedPolygonView : IReadOnlyList<Vector2>
    {
        public IReadOnlyList<Vector2> Source;

        public int Count => Source.Count;
        public Vector2 this[int index] => index == 0 ? Source[0] : Source[Source.Count - index];

        public IEnumerator<Vector2> GetEnumerator()
        {
            for (int i = 0; i < Count; i++)
            {
                yield return this[i];
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private readonly ReversedPolygonView _reversedPolygon = new();

    /// <summary>Triangulates the polygons that <see cref="FillPolygon"/> and <see cref="FillRectangle"/> (primitives context) fill: it keeps its buffers, so a fill allocates nothing
    /// once they have grown to the biggest polygon seen (MGUI ADR-0038). It gives the triangles that <c>PrimitiveDrawing.DrawSolidPolygon</c> would give.</summary>
    private readonly PolygonTriangulator _fillTriangulator = new();

    /// <summary>The four vertices of the rectangle that <see cref="FillRectangle"/> fills in the primitives context. Rewritten at each call, read during it.</summary>
    /// <summary>The points of the outline <see cref="StrokeCircle"/> or <see cref="StrokeEllipse"/> is drawing.</summary>
    private readonly Vector2[] _outlineVertices = new Vector2[CircleMaxSides];

    private Span<Vector2> GetOutlineBuffer(int numSides) => _outlineVertices.AsSpan(0, Math.Max(numSides, 0));

    private readonly Vector2[] _rectangleVertices = new Vector2[4];

    /// <summary>The array of <see cref="FillPolygonPrimitive"/> for a polygon of two vertices that does not come as an array (<c>DrawSolidPolygon</c> takes an array).</summary>
    private readonly Vector2[] _twoVertices = new Vector2[2];

    public void FillPolygon(Vector2 origin, IEnumerable<Vector2> vertices, Color color)
    {
        IReadOnlyList<Vector2> polygon = GetPolygonVertices(vertices);

        _owner.EnsureDrawContext(DrawContext.Primitives);
        FillPolygonPrimitive(origin, polygon, color);
    }

    /// <summary>An array or a list is returned as it is, and only another enumeration is copied to a new array.</summary>
    private static IReadOnlyList<Vector2> GetPolygonVertices(IEnumerable<Vector2> vertices)
    {
        if (vertices is IReadOnlyList<Vector2> vertexList)
        {
            if (vertexList.Count == 0)
            {
                throw new ArgumentException(null, nameof(vertices));
            }

            return vertexList;
        }

        if (vertices == null || !vertices.Any())
        {
            throw new ArgumentException(null, nameof(vertices));
        }

        return vertices.ToArray();
    }

    /// <summary>What <c>PrimitiveDrawing.DrawSolidPolygon(origin, polygon, color, false)</c> of MonoGame.Extended does, without its allocations (it triangulates with a
    /// <c>Triangulator</c> that allocates at each call): the same guard when the batch is not ready, the same outline for a polygon of two vertices (it is still delegated to
    /// <c>DrawSolidPolygon</c>), otherwise the same triangles, each vertex added to the batch as <c>DrawSolidPolygon</c> adds it (<c>FillPolygonGpuTests</c> reads the batch to prove it).</summary>
    private void FillPolygonPrimitive(Vector2 origin, IReadOnlyList<Vector2> polygon, Color color)
    {
        PrimitiveBatch batch = _owner.PrimitiveBatchInternal;
        if (!batch.IsReady())
        {
            throw new InvalidOperationException("BeginCustomDraw must be called before drawing anything.");
        }

        if (polygon is Vector2[] polygonArray)
        {
            if (polygonArray.Length == 2)
            {
                _owner.PrimitiveDrawing.DrawSolidPolygon(origin, polygonArray, color, false);
                return;
            }

            _fillTriangulator.Triangulate(polygonArray);
        }
        else
        {
            if (polygon.Count == 2)
            {
                _twoVertices[0] = polygon[0];
                _twoVertices[1] = polygon[1];
                _owner.PrimitiveDrawing.DrawSolidPolygon(origin, _twoVertices, color, false);
                return;
            }

            _fillTriangulator.Triangulate(polygon);
        }

        ReadOnlySpan<Vector2> orderedVertices = _fillTriangulator.Vertices;
        ReadOnlySpan<int> indices = _fillTriangulator.Indices;
        for (int i = 0; i < indices.Length; i++)
        {
            Vector2 vertex = orderedVertices[indices[i]];
            batch.AddVertex(new Vector2(vertex.X + origin.X, vertex.Y + origin.Y), color, PrimitiveType.TriangleList);
        }
    }

    public void StrokeAndFillPoint(Vector2 position, Color strokeColor, Color fillColor, float radius = 3.0f, int strokeThickness = 1, CasaDrawTransaction.PointShape shape = CasaDrawTransaction.PointShape.Circle, DrawContext? preferredContext = null)
    {
        if (radius.IsAlmostEqual(strokeThickness))
        {
            FillPoint(position, strokeColor, radius, shape, preferredContext);
            return;
        }

        FillPoint(position, fillColor, radius, shape, preferredContext);
        StrokePoint(position, strokeColor, radius, strokeThickness, shape, preferredContext);
    }

    public void StrokePoint(Vector2 position, Color color, float radius = 1.0f, int thickness = 1, CasaDrawTransaction.PointShape shape = CasaDrawTransaction.PointShape.Circle, DrawContext? preferredContext = null)
    {
        if (radius <= 0.0f || radius.IsAlmostZero() || thickness <= 0)
        {
            return;
        }

        if (radius.IsAlmostEqual(thickness))
        {
            FillPoint(position, color, radius, shape, preferredContext);
            return;
        }

        switch (shape)
        {
            case CasaDrawTransaction.PointShape.Circle:
                StrokeCircle(position, color, radius, thickness, 32, preferredContext);
                break;

            case CasaDrawTransaction.PointShape.Square:
                StrokeRectangle(Vector2.Zero, new RectangleF(position.X - radius, position.Y - radius, radius * 2, radius * 2), color, new Thickness(thickness), preferredContext);
                break;

            default:
                throw new NotImplementedException($"Unrecognized {nameof(CasaDrawTransaction.PointShape)}: {shape}");
        }
    }

    public void FillPoint(Vector2 position, Color color, float radius = 1.0f, CasaDrawTransaction.PointShape shape = CasaDrawTransaction.PointShape.Circle, DrawContext? preferredContext = null)
    {
        if (radius <= 0.0f || radius.IsAlmostZero())
        {
            return;
        }

        switch (shape)
        {
            case CasaDrawTransaction.PointShape.Circle:
                FillCircle(position, color, radius, 32, preferredContext);
                break;

            case CasaDrawTransaction.PointShape.Square:
                FillRectangle(Vector2.Zero, new RectangleF(position.X - radius, position.Y - radius, radius * 2, radius * 2), color, preferredContext);
                break;

            default:
                throw new NotImplementedException($"Unrecognized {nameof(CasaDrawTransaction.PointShape)}: {shape}");
        }
    }

    public void StrokeLineSegment(Vector2 origin, Vector2 start, Vector2 end, Color color, float thickness = 1.0f, DrawContext? preferredContext = null)
    {
        if (start.IsAlmostEqualTo(end) || thickness <= 0.0f || thickness.IsAlmostZero())
        {
            return;
        }

        DrawContext context = _owner.ResolveDrawContext(preferredContext, DrawContext.Sprites);
        _owner.EnsureDrawContext(context);

        switch (context)
        {
            case DrawContext.Sprites:
                _owner.SpriteBatch.DrawLine(origin + start, origin + end, color, thickness, 0.0f);
                break;

            case DrawContext.Primitives:
                Vector2 offset = (end - start).LeftNormal().NormalizedCopy().Scale(thickness / 2f);
                FillTrianglePrimitive(origin, start - offset, end + offset, end - offset, color);
                FillTrianglePrimitive(origin, start + offset, end + offset, start - offset, color);
                break;

            default:
                throw new NotImplementedException($"Unrecognized {nameof(DrawContext)}: {context}");
        }
    }

    public void FillTriangle(Vector2 origin, Vector2 v0, Color c0, Vector2 v1, Color c1, Vector2 v2, Color c2)
        => _owner.FillTriangleCore(origin, v0, c0, v1, c1, v2, c2);

    public void FillQuadrilateralLinearClamp(Vector2 origin, Vector2 v0, Color c0, Vector2 v1, Color c1, Vector2 v2, Color c2, Vector2 v3, Color c3)
        => _owner.FillQuadrilateralLinearClampCore(origin, v0, c0, v1, c1, v2, c2, v3, c3);

    private void FillTrianglePrimitive(Vector2 origin, Vector2 v0, Vector2 v1, Vector2 v2, Color color)
        => _owner.FillTrianglePrimitiveCore(origin, v0, v1, v2, color);

    private static void ValidateCircleSides(string methodName, int numSides)
    {
        if (numSides > CircleMaxSides)
        {
            throw new ArgumentException($"{methodName}.{nameof(numSides)} cannot exceed {CircleMaxSides}.");
        }
    }
}