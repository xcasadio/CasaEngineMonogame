#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

/// <summary>The white brackets at the corners of the selected objects, over the world, in one draw.</summary>
public sealed class SelectionBracketRenderer : IDisposable
{
    /// <summary>The length of a bracket, in parts of the side of the box.</summary>
    private const float BracketLength = 1f / 5f;

    private const float HalfWidth = 0.6f;

    // Eight corners of three brackets of three quads each.
    private const int VerticesPerBox = 8 * 3 * 3 * 6;

    private readonly GizmoTriangles _triangles;

    public SelectionBracketRenderer(ContentManager content)
    {
        _triangles = new GizmoTriangles(content, 16 * VerticesPerBox);
    }

    internal ReadOnlySpan<VertexPositionColor> Vertices => _triangles.Vertices;

    public void Draw(GraphicsDevice device, in RenderFrame frame, IReadOnlyList<BoundingBox> boxes)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(boxes);
        _triangles.Clear();
        _triangles.EnsureRoom(boxes.Count * VerticesPerBox);
        var camera = new GizmoCamera(frame.View, frame.Projection, new Viewport(frame.ViewportRect));
        for (int index = 0; index < boxes.Count; index++)
        {
            Write(in camera, boxes[index]);
        }

        _triangles.Draw(device, in frame);
    }

    public void Dispose() => _triangles.Dispose();

    private void Write(in GizmoCamera camera, BoundingBox box)
    {
        Vector3 size = box.Max - box.Min;
        Span<Vector2> line = stackalloc Vector2[2];
        for (int corner = 0; corner < 8; corner++)
        {
            var from = new Vector3(
                (corner & 1) == 0 ? box.Min.X : box.Max.X,
                (corner & 2) == 0 ? box.Min.Y : box.Max.Y,
                (corner & 4) == 0 ? box.Min.Z : box.Max.Z);
            if (!camera.TryProject(from, out line[0]))
            {
                continue;
            }

            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 to = from;
                float step = ((corner & (1 << axis)) == 0 ? BracketLength : -BracketLength);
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

                if (camera.TryProject(to, out line[1]))
                {
                    _triangles.Line(line, HalfWidth, Color.White);
                }
            }
        }
    }
}
