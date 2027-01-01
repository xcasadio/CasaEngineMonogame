#nullable enable
using System;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

/// <summary>
/// Triangles in pixels of a viewport, with a transparent fringe of one pixel on their edges: smooth whatever the target is. The
/// colours are not premultiplied. No allocation unless <see cref="EnsureRoom"/> has to grow.
/// </summary>
internal sealed class GizmoTriangles : IDisposable
{
    // The alpha of the target stays whole where the picture is composed with it.
    private static readonly BlendState Blend = new()
    {
        ColorSourceBlend = Microsoft.Xna.Framework.Graphics.Blend.SourceAlpha,
        ColorDestinationBlend = Microsoft.Xna.Framework.Graphics.Blend.InverseSourceAlpha,
        AlphaSourceBlend = Microsoft.Xna.Framework.Graphics.Blend.One,
        AlphaDestinationBlend = Microsoft.Xna.Framework.Graphics.Blend.InverseSourceAlpha,
    };

    private const float Half = 0.5f;
    private const float MaxMiter = 2f;

    private readonly Effect _effect;
    private VertexPositionColor[] _vertices;
    private int _count;

    public GizmoTriangles(ContentManager content, int capacity)
    {
        ArgumentNullException.ThrowIfNull(content);
        _effect = content.Load<Effect>("Shaders\\DebugPrimitiveColor").Clone();
        _vertices = new VertexPositionColor[capacity];
    }

    public ReadOnlySpan<VertexPositionColor> Vertices => _vertices.AsSpan(0, _count);

    public void Clear() => _count = 0;

    public void EnsureRoom(int vertices)
    {
        if (vertices > _vertices.Length)
        {
            Array.Resize(ref _vertices, Math.Max(vertices, _vertices.Length * 2));
        }
    }

    /// <summary>A thick line through the points, closed when the last point is the first.</summary>
    public void Line(ReadOnlySpan<Vector2> points, float halfWidth, Color color)
    {
        if (points.Length < 2)
        {
            return;
        }

        bool isClosed = points.Length > 2 && Vector2.DistanceSquared(points[0], points[^1]) < 1e-4f;
        float inner = MathF.Max(halfWidth - Half, 0f);
        float outer = halfWidth + Half;
        var clear = new Color(color.R, color.G, color.B, (byte)0);
        for (int index = 0; index < points.Length - 1; index++)
        {
            Vector2 from = points[index];
            Vector2 to = points[index + 1];
            Vector2 start = Join(points, index, isClosed);
            Vector2 end = Join(points, index + 1, isClosed);
            Quad(from - start * outer, to - end * outer, to - end * inner, from - start * inner, clear, clear, color, color);
            if (inner > 0f)
            {
                Quad(from - start * inner, to - end * inner, to + end * inner, from + start * inner, color, color, color, color);
            }

            Quad(from + start * inner, to + end * inner, to + end * outer, from + start * outer, color, color, clear, clear);
        }
    }

    /// <summary>A filled convex polygon.</summary>
    public void Polygon(ReadOnlySpan<Vector2> points, Color color)
    {
        if (points.Length < 3 || points.Length > 32)
        {
            return;
        }

        float area = 0f;
        for (int index = 0; index < points.Length; index++)
        {
            Vector2 a = points[index];
            Vector2 b = points[(index + 1) % points.Length];
            area += a.X * b.Y - b.X * a.Y;
        }

        float outward = area >= 0f ? 1f : -1f;
        Span<Vector2> inner = stackalloc Vector2[points.Length];
        Span<Vector2> outer = stackalloc Vector2[points.Length];
        for (int index = 0; index < points.Length; index++)
        {
            Vector2 before = Normal(points[(index + points.Length - 1) % points.Length], points[index]);
            Vector2 after = Normal(points[index], points[(index + 1) % points.Length]);
            Vector2 miter = Miter(before, after) * outward;
            inner[index] = points[index] - miter * Half;
            outer[index] = points[index] + miter * Half;
        }

        var clear = new Color(color.R, color.G, color.B, (byte)0);
        for (int index = 1; index < points.Length - 1; index++)
        {
            Triangle(inner[0], inner[index], inner[index + 1], color, color, color);
        }

        for (int index = 0; index < points.Length; index++)
        {
            int next = (index + 1) % points.Length;
            Quad(inner[index], inner[next], outer[next], outer[index], color, color, clear, clear);
        }
    }

    public void Disc(Vector2 centre, float radius, Color color)
    {
        Span<Vector2> points = stackalloc Vector2[24];
        for (int index = 0; index < points.Length; index++)
        {
            (float sin, float cos) = MathF.SinCos(index * MathHelper.TwoPi / points.Length);
            points[index] = centre + new Vector2(cos, sin) * radius;
        }

        Polygon(points, color);
    }

    /// <summary>One draw of everything written since <see cref="Clear"/>. The states of the device are given back.</summary>
    public void Draw(GraphicsDevice device, in RenderFrame frame)
    {
        if (_count == 0)
        {
            return;
        }

        Rectangle area = frame.ViewportRect;
        Matrix pixels = Matrix.CreateOrthographicOffCenter(area.X, area.X + area.Width, area.Y + area.Height, area.Y, 0f, 1f);
        Submit(device, in frame, pixels, PrimitiveType.TriangleList, _vertices, _count / 3);
    }

    /// <summary>One draw of lines given in the world, one pixel wide. The states of the device are given back.</summary>
    public void DrawWorldLines(GraphicsDevice device, in RenderFrame frame, VertexPositionColor[] vertices, int count)
    {
        if (count == 0)
        {
            return;
        }

        Submit(device, in frame, frame.View * frame.Projection, PrimitiveType.LineList, vertices, count / 2);
    }

    private void Submit(
        GraphicsDevice device,
        in RenderFrame frame,
        Matrix transform,
        PrimitiveType type,
        VertexPositionColor[] vertices,
        int primitives)
    {
        // By hand: GraphicsStateGuard allocates, and the render target is not changed here.
        BlendState blend = device.BlendState;
        DepthStencilState depthStencil = device.DepthStencilState;
        RasterizerState rasterizer = device.RasterizerState;
        device.DepthStencilState = DepthStencilState.None;
        device.RasterizerState = RasterizerState.CullNone;
        device.BlendState = Blend;

        _effect.Parameters[ShaderParameterNames.WorldViewProj]?.SetValue(transform);
        _effect.Parameters[ShaderParameterNames.ColorMultiplier]?.SetValue(Vector4.One);
        _effect.Parameters[ShaderParameterNames.ColorPipelineIsLinear]?.SetValue(frame.Environment.LinearColorActive ? 1f : 0f);
        for (int index = 0; index < _effect.CurrentTechnique.Passes.Count; index++)
        {
            _effect.CurrentTechnique.Passes[index].Apply();
            device.DrawUserPrimitives(type, vertices, 0, primitives);
        }

        device.BlendState = blend;
        device.DepthStencilState = depthStencil;
        device.RasterizerState = rasterizer;
    }

    public void Dispose() => _effect.Dispose();

    private static Vector2 Normal(Vector2 from, Vector2 to)
    {
        Vector2 edge = to - from;
        float length = edge.Length();
        return length > 1e-6f ? new Vector2(edge.Y, -edge.X) / length : Vector2.Zero;
    }

    private static Vector2 Miter(Vector2 before, Vector2 after)
    {
        Vector2 sum = before + after;
        float length = sum.LengthSquared();

        // The miter of two edges: their normals, lengthened so that both edges move by one; bounded at sharp corners.
        return length > 1e-6f ? sum * MathF.Min(2f / length, MaxMiter / MathF.Sqrt(length)) : before;
    }

    private static Vector2 Join(ReadOnlySpan<Vector2> points, int index, bool isClosed)
    {
        int last = points.Length - 1;
        Vector2 before = index > 0 ? Normal(points[index - 1], points[index])
            : isClosed ? Normal(points[last - 1], points[last])
            : Normal(points[0], points[1]);
        Vector2 after = index < last ? Normal(points[index], points[index + 1])
            : isClosed ? Normal(points[0], points[1])
            : Normal(points[last - 1], points[last]);
        return Miter(before, after);
    }

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colorA, Color colorB, Color colorC, Color colorD)
    {
        Triangle(a, b, c, colorA, colorB, colorC);
        Triangle(a, c, d, colorA, colorC, colorD);
    }

    private void Triangle(Vector2 a, Vector2 b, Vector2 c, Color colorA, Color colorB, Color colorC)
    {
        if (_count + 3 > _vertices.Length)
        {
            return;
        }

        _vertices[_count++] = new VertexPositionColor(new Vector3(a, 0f), colorA);
        _vertices[_count++] = new VertexPositionColor(new Vector3(b, 0f), colorB);
        _vertices[_count++] = new VertexPositionColor(new Vector3(c, 0f), colorC);
    }
}

/// <summary>Draws the handles of a <see cref="GizmoLayout"/> over the world, the farthest first, in one draw.</summary>
public sealed class GizmoRenderer : IDisposable
{
    public static readonly Color XColor = new(244, 97, 92);
    public static readonly Color YColor = new(116, 201, 79);
    public static readonly Color ZColor = new(91, 155, 255);
    public static readonly Color CentreColor = new(232, 232, 234);
    public static readonly Color ViewRingColor = new(190, 190, 196);
    public static readonly Color HighlightColor = new(255, 215, 68);
    private static readonly Color CentreOutline = new(34, 34, 34);

    /// <summary>The opacity of the handles that are not the held one, during a gesture.</summary>
    public const float DimmedOpacity = 0.25f;

    private const float PlaneOpacity = 0.42f;
    private const float PlaneEdgeHalfWidth = 0.75f;
    private const float FullDiscOpacity = 0.12f;
    private const float SectorOpacity = 0.3f;
    private const float MarkHalfWidth = 0.75f;
    private const float OutlineHalfWidth = 1.75f;
    private const float DashLength = 6f;
    private const float DashGap = 4f;
    private const float MaxDashedLength = 2000f;

    private readonly GizmoTriangles _triangles;
    private readonly int[] _order = new int[64];
    private int _orderCount;

    public GizmoRenderer(ContentManager content)
    {
        _triangles = new GizmoTriangles(content, 16384);
    }

    internal ReadOnlySpan<VertexPositionColor> Vertices => _triangles.Vertices;

    /// <summary>The shapes of the last draw, in the order they were written: indexes in <see cref="GizmoLayout.Shapes"/>.</summary>
    internal ReadOnlySpan<int> DrawOrder => _order.AsSpan(0, _orderCount);

    /// <param name="layout">The layout built with the camera and the viewport of the frame.</param>
    /// <param name="hovered">The handle under the pointer.</param>
    /// <param name="held">The handle of the gesture in progress, or None.</param>
    /// <param name="readout">The marks of the gesture in progress, or null.</param>
    internal void Draw(
        GraphicsDevice device, in RenderFrame frame, GizmoLayout layout, GizmoHandle hovered, GizmoHandle held, GizmoReadout? readout = null)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(layout);
        _triangles.Clear();
        _orderCount = 0;
        ReadOnlySpan<GizmoShape> shapes = layout.Shapes;
        Sort(shapes);
        if (readout != null)
        {
            WriteSector(readout);
        }

        for (int index = 0; index < _orderCount; index++)
        {
            Write(in shapes[_order[index]], layout, held == GizmoHandle.None ? hovered : held, held);
        }

        if (readout != null)
        {
            WriteLines(readout);
        }

        _triangles.Draw(device, in frame);
    }

    public void Dispose() => _triangles.Dispose();

    // Under the handles: the sector of a turn, over a lighter disc from more than one turn.
    private void WriteSector(GizmoReadout readout)
    {
        ReadOnlySpan<Vector2> disc = readout.FullDisc;
        for (int index = 1; index < disc.Length; index++)
        {
            Span<Vector2> slice = [readout.Sector[0], disc[index - 1], disc[index]];
            _triangles.Polygon(slice, WithOpacity(Color.White, FullDiscOpacity, 1f));
        }

        ReadOnlySpan<Vector2> sector = readout.Sector;
        for (int index = 2; index < sector.Length; index++)
        {
            Span<Vector2> slice = [sector[0], sector[index - 1], sector[index]];
            _triangles.Polygon(slice, WithOpacity(HighlightColor, SectorOpacity, 1f));
        }
    }

    // Over the handles: the old place, the dashed way and the steps, white with a dark outline.
    private void WriteLines(GizmoReadout readout)
    {
        ReadOnlySpan<Vector2> ticks = readout.Ticks;
        for (int index = 0; index + 1 < ticks.Length; index += 2)
        {
            Outlined(ticks[index], ticks[index + 1]);
        }

        if (!readout.HasLine)
        {
            return;
        }

        Vector2 way = readout.LineEnd - readout.LineStart;
        float length = way.Length();
        if (length > 1e-3f)
        {
            way /= length;
            for (float at = readout.StartCircleRadius; at < length && at < MaxDashedLength; at += DashLength + DashGap)
            {
                Outlined(readout.LineStart + way * at, readout.LineStart + way * MathF.Min(at + DashLength, length));
            }
        }

        Span<Vector2> circle = stackalloc Vector2[17];
        for (int index = 0; index < circle.Length; index++)
        {
            (float sin, float cos) = MathF.SinCos(index * MathHelper.TwoPi / (circle.Length - 1));
            circle[index] = readout.LineStart + new Vector2(cos, sin) * readout.StartCircleRadius;
        }

        _triangles.Line(circle, OutlineHalfWidth, CentreOutline);
        _triangles.Line(circle, MarkHalfWidth, Color.White);
    }

    private void Outlined(Vector2 from, Vector2 to)
    {
        Span<Vector2> line = [from, to];
        _triangles.Line(line, OutlineHalfWidth, CentreOutline);
        _triangles.Line(line, MarkHalfWidth, Color.White);
    }

    // The farthest first; shapes at the same depth keep the order of the layout.
    private void Sort(ReadOnlySpan<GizmoShape> shapes)
    {
        for (int index = 0; index < shapes.Length && index < _order.Length; index++)
        {
            int at = _orderCount;
            while (at > 0 && shapes[_order[at - 1]].Depth < shapes[index].Depth)
            {
                _order[at] = _order[at - 1];
                at--;
            }

            _order[at] = index;
            _orderCount++;
        }
    }

    private void Write(in GizmoShape shape, GizmoLayout layout, GizmoHandle marked, GizmoHandle held)
    {
        bool isMarked = shape.Handle != GizmoHandle.None && shape.Handle == marked;
        float opacity = shape.Opacity * (held != GizmoHandle.None && shape.Handle != held ? DimmedOpacity : 1f);
        Color color = isMarked ? HighlightColor : ColorOf(shape.Handle);
        ReadOnlySpan<Vector2> points = layout.Points.Slice(shape.First, shape.Count);
        bool isPlane = shape.Handle is GizmoHandle.XY or GizmoHandle.YZ or GizmoHandle.ZX;

        switch (shape.Kind)
        {
            case GizmoShapeKind.Line:
                _triangles.Line(points, shape.Radius, WithOpacity(color, opacity, 1f));
                break;

            case GizmoShapeKind.Disc:
                if (shape.Handle == GizmoHandle.Center)
                {
                    _triangles.Disc(points[0], shape.Radius + 1f, WithOpacity(CentreOutline, opacity, 1f));
                }

                _triangles.Disc(points[0], shape.Radius, WithOpacity(color, opacity, 1f));
                break;

            case GizmoShapeKind.Polygon when isPlane:
                _triangles.Polygon(points, WithOpacity(color, opacity * PlaneOpacity, 1f));
                Span<Vector2> edge = stackalloc Vector2[5];
                points.CopyTo(edge);
                edge[4] = points[0];
                _triangles.Line(edge, PlaneEdgeHalfWidth, WithOpacity(color, opacity, 1f));
                break;

            default:
                _triangles.Polygon(points, WithOpacity(color, opacity, shape.Shade));
                break;
        }
    }

    private static Color ColorOf(GizmoHandle handle) => handle switch
    {
        GizmoHandle.X or GizmoHandle.YZ => XColor,
        GizmoHandle.Y or GizmoHandle.ZX => YColor,
        GizmoHandle.Z or GizmoHandle.XY => ZColor,
        GizmoHandle.ViewRing => ViewRingColor,
        _ => CentreColor,
    };

    private static Color WithOpacity(Color color, float opacity, float shade)
        => new((byte)(color.R * shade), (byte)(color.G * shade), (byte)(color.B * shade), (byte)MathF.Round(255f * opacity));
}
