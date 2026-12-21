using System;
using System.Collections.Generic;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>
/// Draws the lines of <see cref="EditorJointOverlayCollector"/> on top of the models (ADR-0354): the depth test is off so that the
/// joints show through the skin; a bone and a point each have their color.
/// </summary>
public sealed class EditorJointWireOverlayRenderer : IDisposable
{
    /// <summary>The most lines drawn in one frame; the lines past it are left out.</summary>
    public const int MaxLines = 8192;

    /// <summary>The color of a bone of the skin.</summary>
    public static readonly Color BoneColor = new(90, 200, 255, 230);

    /// <summary>The color of the axes of a point.</summary>
    public static readonly Color PointColor = new(255, 215, 60, 240);

    private readonly VertexPositionColor[] _vertices = new VertexPositionColor[MaxLines * 2];
    private readonly Effect _effect;

    public EditorJointWireOverlayRenderer(ContentManager content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _effect = content.Load<Effect>("Shaders\\DebugPrimitiveColor").Clone();
    }

    public int LastDrawnLineCount { get; private set; }

    public void Draw(GraphicsDevice graphicsDevice, in RenderFrame frame, IReadOnlyList<EditorJointLine> lines)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(lines);

        int vertexCount = FillVertices(lines, _vertices);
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
    public static Color GetColor(EditorJointLineKind kind) => kind == EditorJointLineKind.Bone ? BoneColor : PointColor;

    /// <summary>
    /// Writes two vertices per line into <paramref name="vertices"/>, up to its length, and returns how many were written.
    /// Allocates nothing.
    /// </summary>
    internal static int FillVertices(IReadOnlyList<EditorJointLine> lines, VertexPositionColor[] vertices)
    {
        int count = Math.Min(lines.Count, vertices.Length / 2);
        int vertexCount = 0;
        for (int index = 0; index < count; index++)
        {
            EditorJointLine line = lines[index];
            Color color = GetColor(line.Kind);
            vertices[vertexCount++] = new VertexPositionColor(line.Start, color);
            vertices[vertexCount++] = new VertexPositionColor(line.End, color);
        }

        return vertexCount;
    }
}
