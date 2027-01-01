#nullable enable
using System;
using System.Collections.Generic;
using CasaEngine.Editor.ViewportHandles;
using CasaEngine.EditorServices.ViewportHandles;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>
/// Draws the lines and the handles of <see cref="EditorHandleOverlayCollector"/> over the world, without depth test (ADR-0398). A
/// handle has a constant size on screen: a square, or a diamond for a secondary one, with a dark outline.
/// </summary>
internal sealed class EditorHandleOverlayRenderer : IDisposable
{
    /// <summary>The most lines drawn in one frame; the lines past it are left out.</summary>
    public const int MaxLines = 8192;

    /// <summary>The most handles drawn in one frame; the handles past it are left out.</summary>
    public const int MaxHandles = 4096;

    /// <summary>Half the size on screen of a handle, outline not included.</summary>
    public const float PrimaryHalfSizePixels = 4.0f;

    public const float SecondaryHalfSizePixels = 5.0f;

    public const float OutlinePixels = 1.5f;

    /// <summary>Half the size on screen of a mark.</summary>
    public const float MarkHalfSizePixels = 2.0f;

    public static readonly Color MarkColor = new(90, 200, 255, 255);

    internal const int VerticesPerHandle = 12;

    public static readonly Color LineColor = new(90, 200, 255, 255);
    public static readonly Color HighlightLineColor = new(255, 150, 40, 255);
    public static readonly Color GuideLineColor = new(170, 170, 170, 255);
    public static readonly Color PrimaryColor = new(255, 255, 255, 255);
    public static readonly Color SecondaryColor = new(120, 230, 140, 255);
    public static readonly Color SelectedColor = new(255, 215, 60, 255);
    public static readonly Color FixedColor = new(130, 130, 130, 255);
    public static readonly Color OutlineColor = new(20, 20, 20, 255);

    private readonly VertexPositionColor[] _lineVertices = new VertexPositionColor[MaxLines * 2];
    private VertexPositionColor[] _handleVertices = new VertexPositionColor[64 * VerticesPerHandle];
    private readonly Effect _effect;

    public EditorHandleOverlayRenderer(ContentManager content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _effect = content.Load<Effect>("Shaders\\DebugPrimitiveColor").Clone();
    }

    public int LastDrawnLineCount { get; private set; }

    public int LastDrawnHandleCount { get; private set; }

    /// <param name="selectedTarget">The target of the selected handle, or null.</param>
    /// <param name="selectedHandle">The selected handle, drawn over the others in its own color.</param>
    public void Draw(
        GraphicsDevice graphicsDevice,
        in RenderFrame frame,
        IReadOnlyList<ViewportHandleItem> items,
        IReadOnlyList<ViewportHandleLine> lines,
        IViewportHandleContent? selectedTarget,
        ViewportHandleId? selectedHandle,
        IReadOnlyList<Vector3>? marks = null)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);

        int lineVertexCount = FillLineVertices(lines, _lineVertices);
        int markCount = marks?.Count ?? 0;
        EnsureHandleCapacity(ref _handleVertices, items.Count + markCount);
        var viewport = new Viewport(frame.ViewportRect);
        // The marks first, under the handles.
        int markVertexCount = markCount == 0
            ? 0
            : FillMarkVertices(marks!, viewport, frame.View, frame.Projection, _handleVertices);
        int handleVertexCount = FillHandleVertices(
            items, viewport, frame.View, frame.Projection, selectedTarget, selectedHandle,
            _handleVertices.AsSpan(markVertexCount));
        LastDrawnLineCount = lineVertexCount / 2;
        LastDrawnHandleCount = handleVertexCount / VerticesPerHandle;
        int triangleVertexCount = markVertexCount + handleVertexCount;
        if (lineVertexCount == 0 && triangleVertexCount == 0)
        {
            return;
        }

        using var guard = new GraphicsStateGuard(graphicsDevice);

        graphicsDevice.DepthStencilState = DepthStencilState.None;
        graphicsDevice.RasterizerState = RasterizerState.CullNone;
        graphicsDevice.BlendState = BlendState.AlphaBlend;
        graphicsDevice.Indices = null;
        _effect.Parameters[ShaderParameterNames.ColorMultiplier]?.SetValue(Vector4.One);

        if (lineVertexCount > 0)
        {
            DrawPrimitives(graphicsDevice, frame.View * frame.Projection, PrimitiveType.LineList, _lineVertices, lineVertexCount / 2);
        }

        if (triangleVertexCount > 0)
        {
            Matrix pixels = Matrix.CreateOrthographicOffCenter(0f, viewport.Width, viewport.Height, 0f, 0f, 1f);
            DrawPrimitives(graphicsDevice, pixels, PrimitiveType.TriangleList, _handleVertices, triangleVertexCount / 3);
        }
    }

    public void Dispose() => _effect.Dispose();

    /// <summary>Writes two vertices per line, up to the length of <paramref name="vertices"/>, and returns how many. Allocates nothing.</summary>
    internal static int FillLineVertices(IReadOnlyList<ViewportHandleLine> lines, VertexPositionColor[] vertices)
    {
        int count = Math.Min(lines.Count, vertices.Length / 2);
        for (int index = 0; index < count; index++)
        {
            ViewportHandleLine line = lines[index];
            Color color = GetColor(line.Style);
            vertices[index * 2] = new VertexPositionColor(line.Start, color);
            vertices[index * 2 + 1] = new VertexPositionColor(line.End, color);
        }

        return count * 2;
    }

    /// <summary>Writes the visible marks as squares in pixels and returns the number of vertices. Allocates nothing.</summary>
    internal static int FillMarkVertices(
        IReadOnlyList<Vector3> marks, Viewport viewport, in Matrix view, in Matrix projection, VertexPositionColor[] vertices)
    {
        const int VerticesPerMark = VerticesPerHandle / 2;
        int written = 0;
        for (int index = 0; index < marks.Count && written + VerticesPerMark <= vertices.Length; index++)
        {
            if (ViewportHandlePicker.TryProject(viewport, in view, in projection, marks[index], out Vector3 projected))
            {
                var center = new Vector2(projected.X - viewport.X, projected.Y - viewport.Y);
                WriteShape(center, MarkHalfSizePixels, isSquare: true, MarkColor, vertices, written);
                written += VerticesPerMark;
            }
        }

        return written;
    }

    /// <summary>
    /// Writes the visible handles as triangles in pixels from the top left corner of the viewport, the selected one last so that it
    /// stays on top. Returns the number of vertices. Allocates nothing.
    /// </summary>
    internal static int FillHandleVertices(
        IReadOnlyList<ViewportHandleItem> items,
        Viewport viewport,
        in Matrix view,
        in Matrix projection,
        IViewportHandleContent? selectedTarget,
        ViewportHandleId? selectedHandle,
        Span<VertexPositionColor> vertices)
    {
        int capacity = vertices.Length / VerticesPerHandle;
        int selectedIndex = -1;
        for (int index = 0; index < items.Count && selectedHandle.HasValue; index++)
        {
            if (ReferenceEquals(items[index].Target, selectedTarget) && items[index].Handle.Id == selectedHandle.Value)
            {
                selectedIndex = index;
                break;
            }
        }

        // The room of the selected handle is kept first.
        int ordinaryCapacity = selectedIndex >= 0 ? capacity - 1 : capacity;
        int written = 0;
        for (int index = 0; index < items.Count && written < ordinaryCapacity; index++)
        {
            if (index != selectedIndex
                && WriteHandle(items[index].Handle, viewport, in view, in projection, isSelected: false, vertices, written * VerticesPerHandle))
            {
                written++;
            }
        }

        if (selectedIndex >= 0
            && WriteHandle(items[selectedIndex].Handle, viewport, in view, in projection, isSelected: true, vertices, written * VerticesPerHandle))
        {
            written++;
        }

        return written * VerticesPerHandle;
    }

    internal static Color GetColor(ViewportHandleLineStyle style) => style switch
    {
        ViewportHandleLineStyle.Highlight => HighlightLineColor,
        ViewportHandleLineStyle.Guide => GuideLineColor,
        _ => LineColor,
    };

    private static void EnsureHandleCapacity(ref VertexPositionColor[] vertices, int handleCount)
    {
        int needed = Math.Min(handleCount, MaxHandles) * VerticesPerHandle;
        if (vertices.Length < needed)
        {
            vertices = new VertexPositionColor[Math.Min(Math.Max(needed, vertices.Length * 2), MaxHandles * VerticesPerHandle)];
        }
    }

    private static bool WriteHandle(
        in ViewportHandle handle,
        Viewport viewport,
        in Matrix view,
        in Matrix projection,
        bool isSelected,
        Span<VertexPositionColor> vertices,
        int offset)
    {
        if (!ViewportHandlePicker.TryProject(viewport, in view, in projection, handle.WorldPosition, out Vector3 projected))
        {
            return false;
        }

        bool isPrimary = handle.Style == ViewportHandleStyle.Primary;
        var center = new Vector2(projected.X - viewport.X, projected.Y - viewport.Y);
        float halfSize = isPrimary ? PrimaryHalfSizePixels : SecondaryHalfSizePixels;
        Color color = isSelected ? SelectedColor : !handle.CanMove ? FixedColor : isPrimary ? PrimaryColor : SecondaryColor;
        WriteShape(center, halfSize + OutlinePixels, isPrimary, OutlineColor, vertices, offset);
        WriteShape(center, halfSize, isPrimary, color, vertices, offset + VerticesPerHandle / 2);
        return true;
    }

    private static void WriteShape(Vector2 center, float halfSize, bool isSquare, Color color, Span<VertexPositionColor> vertices, int offset)
    {
        // The four corners in turn: of a square, or of a square standing on a corner.
        Vector2 first = isSquare ? new Vector2(-halfSize, -halfSize) : new Vector2(0f, -halfSize);
        Vector2 second = new(-first.Y, first.X);
        VertexPositionColor a = new(new Vector3(center + first, 0f), color);
        VertexPositionColor b = new(new Vector3(center + second, 0f), color);
        VertexPositionColor c = new(new Vector3(center - first, 0f), color);
        VertexPositionColor d = new(new Vector3(center - second, 0f), color);
        vertices[offset] = a;
        vertices[offset + 1] = b;
        vertices[offset + 2] = c;
        vertices[offset + 3] = a;
        vertices[offset + 4] = c;
        vertices[offset + 5] = d;
    }

    private void DrawPrimitives(GraphicsDevice graphicsDevice, Matrix worldViewProjection, PrimitiveType type, VertexPositionColor[] vertices, int primitiveCount)
    {
        _effect.Parameters[ShaderParameterNames.WorldViewProj]?.SetValue(worldViewProjection);
        for (int index = 0; index < _effect.CurrentTechnique.Passes.Count; index++)
        {
            _effect.CurrentTechnique.Passes[index].Apply();
            graphicsDevice.DrawUserPrimitives(type, vertices, 0, primitiveCount);
        }
    }
}
