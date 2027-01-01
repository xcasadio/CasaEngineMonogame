#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

/// <summary>
/// The white brackets at the corners of the selected objects, over the world, in one draw. Up to
/// <see cref="MaxThickBoxes"/> objects they are thick and smooth; beyond, they are plain lines that the graphics card
/// projects, because widening thousands of brackets on the processor would take more than a frame.
/// </summary>
public sealed class SelectionBracketRenderer : IDisposable
{
    /// <summary>The length of a bracket, in parts of the side of the box.</summary>
    private const float BracketLength = 1f / 5f;

    private const float HalfWidth = 0.6f;

    // Eight corners of three brackets of three quads each.
    private const int VerticesPerBox = 8 * 3 * 3 * 6;

    // Eight corners of three brackets of one line each.
    private const int LineVerticesPerBox = 8 * 3 * 2;

    private const int MaxThickBoxes = 128;

    private readonly GizmoTriangles _triangles;
    private VertexPositionColor[] _lines = [];
    private int _lineCount;

    public SelectionBracketRenderer(ContentManager content)
    {
        _triangles = new GizmoTriangles(content, 16 * VerticesPerBox);
    }

    internal ReadOnlySpan<VertexPositionColor> Vertices
        => _lineCount > 0 ? _lines.AsSpan(0, _lineCount) : _triangles.Vertices;

    public void Draw(GraphicsDevice device, in RenderFrame frame, IReadOnlyList<BoundingBox> boxes)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(boxes);
        _triangles.Clear();
        _lineCount = 0;
        if (boxes.Count > MaxThickBoxes)
        {
            DrawPlainLines(device, in frame, boxes);
            return;
        }

        _triangles.EnsureRoom(boxes.Count * VerticesPerBox);
        var camera = new GizmoCamera(frame.View, frame.Projection, new Viewport(frame.ViewportRect));
        for (int index = 0; index < boxes.Count; index++)
        {
            Write(in camera, boxes[index]);
        }

        _triangles.Draw(device, in frame);
    }

    public void Dispose() => _triangles.Dispose();

    private void DrawPlainLines(GraphicsDevice device, in RenderFrame frame, IReadOnlyList<BoundingBox> boxes)
    {
        if (boxes.Count * LineVerticesPerBox > _lines.Length)
        {
            _lines = new VertexPositionColor[Math.Max(boxes.Count * LineVerticesPerBox, _lines.Length * 2)];
        }

        for (int index = 0; index < boxes.Count; index++)
        {
            for (int corner = 0; corner < 8; corner++)
            {
                for (int axis = 0; axis < 3; axis++)
                {
                    Bracket(boxes[index], corner, axis, out Vector3 from, out Vector3 to);
                    _lines[_lineCount++] = new VertexPositionColor(from, Color.White);
                    _lines[_lineCount++] = new VertexPositionColor(to, Color.White);
                }
            }
        }

        _triangles.DrawWorldLines(device, in frame, _lines, _lineCount);
    }

    // The bracket that leaves a corner of the box along an axis.
    private static void Bracket(BoundingBox box, int corner, int axis, out Vector3 from, out Vector3 to)
    {
        from = new Vector3(
            (corner & 1) == 0 ? box.Min.X : box.Max.X,
            (corner & 2) == 0 ? box.Min.Y : box.Max.Y,
            (corner & 4) == 0 ? box.Min.Z : box.Max.Z);
        to = from;
        Vector3 size = box.Max - box.Min;
        float step = (corner & (1 << axis)) == 0 ? BracketLength : -BracketLength;
        if (axis == 0)
        {
            to.X += size.X * step;
        }
        else if (axis == 1)
        {
            to.Y += size.Y * step;
        }
        else
        {
            to.Z += size.Z * step;
        }
    }

    private void Write(in GizmoCamera camera, BoundingBox box)
    {
        Span<Vector2> line = stackalloc Vector2[2];
        for (int corner = 0; corner < 8; corner++)
        {
            for (int axis = 0; axis < 3; axis++)
            {
                Bracket(box, corner, axis, out Vector3 from, out Vector3 to);
                if (camera.TryProjectSegment(from, to, out line[0], out line[1]))
                {
                    _triangles.Line(line, HalfWidth, Color.White);
                }
            }
        }
    }
}
