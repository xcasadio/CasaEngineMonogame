using System;
using System.Collections.Generic;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Editor.Runtime.Overlays;

/// <summary>
/// Draws the frustum of the selected perspective camera as wireframe lines (docs/tasks/editor-camera-gizmo-tasks.md, P3).
/// With it, the bounds of the picture of a camera that follows an entity (ADR-0609 D8).
/// Fixed vertex buffer, no depth test, same effect as the light wireframes; nothing is allocated per frame. The 2D camera
/// has no frustum: it keeps only its icon.
/// </summary>
public sealed class EditorCameraFrustumOverlayRenderer : IDisposable
{
    private const int MaxLineVertices = 512;
    private const int LinesPerFrustum = 12;
    private const int LinesPerBounds = 4;

    private static readonly Color FrustumColor = Color.FromNonPremultiplied(255, 214, 92, 230);
    private static readonly Color BoundsColor = Color.FromNonPremultiplied(92, 214, 255, 230);

    private readonly Vector3[] _corners = new Vector3[EditorCameraFrustum.CornerCount];
    private readonly VertexPositionColor[] _vertices = new VertexPositionColor[MaxLineVertices];
    private readonly Effect _effect;
    private int _vertexCount;

    public EditorCameraFrustumOverlayRenderer(ContentManager content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _effect = content.Load<Effect>("Shaders\\DebugPrimitiveColor").Clone();
    }

    public int LastDrawnItemCount { get; internal set; }

    public int LastDrawnLineCount { get; private set; }

    public void Draw(GraphicsDevice graphicsDevice, in RenderFrame frame, IReadOnlyList<EditorCameraOverlayItem> cameras)
    {
        ArgumentNullException.ThrowIfNull(graphicsDevice);
        ArgumentNullException.ThrowIfNull(cameras);

        _vertexCount = 0;
        LastDrawnItemCount = 0;
        LastDrawnLineCount = 0;

        for (int index = 0; index < cameras.Count; index++)
        {
            var item = cameras[index];
            if (!item.IsSelected || item.Camera is not PerspectiveCameraComponent perspective)
            {
                continue;
            }

            if (AddFrustum(perspective))
            {
                LastDrawnItemCount++;
            }

            AddPictureBounds(perspective);
        }

        if (_vertexCount == 0)
        {
            return;
        }

        int primitiveCount = _vertexCount / 2;
        LastDrawnLineCount = primitiveCount;

        using var guard = new GraphicsStateGuard(graphicsDevice);

        graphicsDevice.DepthStencilState = DepthStencilState.None;
        graphicsDevice.RasterizerState = RasterizerState.CullNone;
        graphicsDevice.BlendState = BlendState.AlphaBlend;
        graphicsDevice.Indices = null;

        _effect.Parameters[ShaderParameterNames.WorldViewProj]?.SetValue(frame.View * frame.Projection);
        _effect.Parameters[ShaderParameterNames.ColorMultiplier]?.SetValue(Vector4.One);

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

    private bool AddFrustum(PerspectiveCameraComponent camera)
    {
        if (_vertexCount + LinesPerFrustum * 2 > _vertices.Length)
        {
            return false;
        }

        EditorCameraFrustumShape shape = EditorCameraFrustum.Compute(camera, _corners);
        if (shape == EditorCameraFrustumShape.None)
        {
            return false;
        }

        for (int index = 0; index < 4; index++)
        {
            int next = (index + 1) & 3;
            AddLine(_corners[index], _corners[next], FrustumColor);
            AddLine(_corners[index], _corners[index + 4], FrustumColor);
            if (shape == EditorCameraFrustumShape.Full)
            {
                AddLine(_corners[index + 4], _corners[next + 4], FrustumColor);
            }
        }

        return true;
    }

    private void AddPictureBounds(PerspectiveCameraComponent camera)
    {
        if (_vertexCount + LinesPerBounds * 2 > _vertices.Length || !EditorCameraFrustum.TryComputePictureBounds(camera, _corners))
        {
            return;
        }

        for (int index = 0; index < 4; index++)
        {
            AddLine(_corners[index], _corners[(index + 1) & 3], BoundsColor);
        }
    }

    private void AddLine(Vector3 start, Vector3 end, Color color)
    {
        _vertices[_vertexCount++] = new VertexPositionColor(start, color);
        _vertices[_vertexCount++] = new VertexPositionColor(end, color);
    }
}
