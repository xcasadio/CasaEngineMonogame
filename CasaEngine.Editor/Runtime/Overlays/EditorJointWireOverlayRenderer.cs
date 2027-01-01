using System;
using System.Collections.Generic;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>
/// Draws the lines of <see cref="EditorJointOverlayCollector"/> on top of the models (ADR-0381): the depth test is off so that the
/// joints show through the skin; a bone, a point and a joint the selection cites each have their color.
/// </summary>
public sealed class EditorJointWireOverlayRenderer : IDisposable
{
    /// <summary>The most lines drawn in one frame; the lines past it are left out.</summary>
    public const int MaxLines = 8192;

    /// <summary>The color of a skeleton bone.</summary>
    public static readonly Color BoneColor = Color.FromNonPremultiplied(90, 200, 255, 230);

    /// <summary>The color of the axes of a point.</summary>
    public static readonly Color PointColor = Color.FromNonPremultiplied(255, 215, 60, 240);

    /// <summary>The color of a joint the selection cites.</summary>
    public static readonly Color HighlightColor = new(255, 70, 200, 255);

    private static readonly EditorJointLine[] NoLine = [];

    private readonly VertexPositionColor[] _vertices = new VertexPositionColor[MaxLines * 2];
    private readonly Effect _effect;

    public EditorJointWireOverlayRenderer(ContentManager content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _effect = content.Load<Effect>("Shaders\\DebugPrimitiveColor").Clone();
    }

    public int LastDrawnLineCount { get; private set; }

    public void Draw(GraphicsDevice graphicsDevice, in RenderFrame frame, IReadOnlyList<EditorJointLine> lines)
        => Draw(graphicsDevice, frame, lines, NoLine);

    /// <summary>Draws <paramref name="lines"/>, then <paramref name="highlights"/> over them; the highlights are never left out for the others.</summary>
    public void Draw(GraphicsDevice graphicsDevice, in RenderFrame frame, IReadOnlyList<EditorJointLine> lines, IReadOnlyList<EditorJointLine> highlights)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(highlights);

        int vertexCount = FillVertices(lines, highlights, _vertices);
        LastDrawnLineCount = vertexCount / 2;
        if (vertexCount == 0)
        {
            return;
        }

        using var guard = new GraphicsStateGuard(graphicsDevice);

        graphicsDevice.DepthStencilState = DepthStencilState.None;
        graphicsDevice.RasterizerState = RasterizerState.CullNone;
        graphicsDevice.BlendState = BlendState.AlphaBlend;
        graphicsDevice.Indices = null;

        _effect.Parameters[ShaderParameterNames.WorldViewProj]?.SetValue(frame.View * frame.Projection);
        _effect.Parameters[ShaderParameterNames.ColorMultiplier]?.SetValue(Vector4.One);

        int primitiveCount = vertexCount / 2;
        for (int index = 0; index < _effect.CurrentTechnique.Passes.Count; index++)
        {
            _effect.CurrentTechnique.Passes[index].Apply();
            graphicsDevice.DrawUserPrimitives(PrimitiveType.LineList, _vertices, 0, primitiveCount);
        }
    }

    public void Dispose()
    {
        _effect.Dispose();
    }

    /// <summary>The color of a line of <paramref name="kind"/>.</summary>
    public static Color GetColor(EditorJointLineKind kind) => kind switch
    {
        EditorJointLineKind.Bone => BoneColor,
        EditorJointLineKind.Highlight => HighlightColor,
        _ => PointColor,
    };

    /// <summary>
    /// Writes two vertices per line into <paramref name="vertices"/>, up to its length, and returns how many were written.
    /// Allocates nothing.
    /// </summary>
    internal static int FillVertices(IReadOnlyList<EditorJointLine> lines, VertexPositionColor[] vertices)
        => FillVertices(lines, NoLine, vertices);

    /// <summary>
    /// Writes <paramref name="lines"/> then <paramref name="highlights"/>, two vertices per line, up to the length of
    /// <paramref name="vertices"/>: the room of the highlights is kept first, so a full buffer leaves out ordinary lines only.
    /// Returns how many vertices were written. Allocates nothing.
    /// </summary>
    internal static int FillVertices(IReadOnlyList<EditorJointLine> lines, IReadOnlyList<EditorJointLine> highlights, VertexPositionColor[] vertices)
    {
        int capacity = vertices.Length / 2;
        int highlightCount = Math.Min(highlights.Count, capacity);
        int lineCount = Math.Min(lines.Count, capacity - highlightCount);
        int vertexCount = 0;
        for (int index = 0; index < lineCount; index++)
        {
            Write(lines[index], vertices, ref vertexCount);
        }

        for (int index = 0; index < highlightCount; index++)
        {
            Write(highlights[index], vertices, ref vertexCount);
        }

        return vertexCount;
    }

    private static void Write(in EditorJointLine line, VertexPositionColor[] vertices, ref int vertexCount)
    {
        Color color = GetColor(line.Kind);
        vertices[vertexCount++] = new VertexPositionColor(line.Start, color);
        vertices[vertexCount++] = new VertexPositionColor(line.End, color);
    }
}
