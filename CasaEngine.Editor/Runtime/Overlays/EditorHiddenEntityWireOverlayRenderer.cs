using System;
using System.Collections.Generic;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>Draws a wire box of one color around each of the given bounds: by default the entities the game would not draw, to
/// tell them from a visible one.</summary>
public sealed class EditorHiddenEntityWireOverlayRenderer : IDisposable
{
    private const int LinesPerBox = 12;
    private const int VerticesPerBox = LinesPerBox * 2;
    private const int MaxBoxes = 512;

    /// <summary>The color of the wire box of a hidden entity.</summary>
    public static readonly Color MarkColor = Color.FromNonPremultiplied(255, 140, 40, 230);

    private readonly VertexPositionColor[] _vertices = new VertexPositionColor[MaxBoxes * VerticesPerBox];
    private readonly Effect _effect;
    private int _vertexCount;

    public EditorHiddenEntityWireOverlayRenderer(ContentManager content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _effect = content.Load<Effect>("Shaders\\DebugPrimitiveColor").Clone();
    }

    public int LastDrawnBoxCount { get; private set; }

    public void Draw(GraphicsDevice graphicsDevice, in RenderFrame frame, IReadOnlyList<BoundingBox> bounds, Color? color = null)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(bounds);

        _vertexCount = 0;
        int count = Math.Min(bounds.Count, MaxBoxes);
        for (int index = 0; index < count; index++)
        {
            AddBox(bounds[index], color ?? MarkColor);
        }

        LastDrawnBoxCount = count;
        if (_vertexCount == 0)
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

        int primitiveCount = _vertexCount / 2;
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

    private void AddBox(BoundingBox box, Color color)
    {
        Vector3 min = box.Min;
        Vector3 max = box.Max;

        Vector3 nearLeftBottom = new(min.X, min.Y, min.Z);
        Vector3 nearRightBottom = new(max.X, min.Y, min.Z);
        Vector3 nearRightTop = new(max.X, max.Y, min.Z);
        Vector3 nearLeftTop = new(min.X, max.Y, min.Z);
        Vector3 farLeftBottom = new(min.X, min.Y, max.Z);
        Vector3 farRightBottom = new(max.X, min.Y, max.Z);
        Vector3 farRightTop = new(max.X, max.Y, max.Z);
        Vector3 farLeftTop = new(min.X, max.Y, max.Z);

        AddLine(nearLeftBottom, nearRightBottom, color);
        AddLine(nearRightBottom, nearRightTop, color);
        AddLine(nearRightTop, nearLeftTop, color);
        AddLine(nearLeftTop, nearLeftBottom, color);
        AddLine(farLeftBottom, farRightBottom, color);
        AddLine(farRightBottom, farRightTop, color);
        AddLine(farRightTop, farLeftTop, color);
        AddLine(farLeftTop, farLeftBottom, color);
        AddLine(nearLeftBottom, farLeftBottom, color);
        AddLine(nearRightBottom, farRightBottom, color);
        AddLine(nearRightTop, farRightTop, color);
        AddLine(nearLeftTop, farLeftTop, color);
    }

    private void AddLine(Vector3 start, Vector3 end, Color color)
    {
        _vertices[_vertexCount++] = new VertexPositionColor(start, color);
        _vertices[_vertexCount++] = new VertexPositionColor(end, color);
    }
}
