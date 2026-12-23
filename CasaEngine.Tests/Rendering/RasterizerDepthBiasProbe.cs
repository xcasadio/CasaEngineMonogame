using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Tests.Rendering;

/// <summary>
/// Measures the depth offset that a <see cref="RasterizerState"/> applies on the current graphics backend (ADR-0329). It only uses
/// MonoGame, so the same file can be compiled against another backend. A red reference plane is drawn without bias; then each
/// column of the target receives a green strip of the same plane pushed back by <c>column x step</c> in window depth, drawn with
/// the measured state and a less-or-equal depth test. A green column is one where the bias brought the strip in front of the
/// reference: the number of green columns, times the step, is the size of the offset toward the camera.
/// </summary>
internal static class RasterizerDepthBiasProbe
{
    public const int Columns = 64;
    public const int Rows = 8;
    public const float ReferenceDepth = 0.5f;

    private static readonly Color ReferenceColor = new(255, 0, 0);
    private static readonly Color StripColor = new(0, 255, 0);

    /// <summary>
    /// Draws the probe in a fresh target of <paramref name="depthFormat"/> and returns the number of green columns, scanned
    /// from the first one. <paramref name="planeSlope"/> is the change of window depth from the left edge to the right edge of
    /// the target, so that the depth slope per pixel is <c>planeSlope / Columns</c>.
    /// </summary>
    public static int CountWinningColumns(
        GraphicsDevice device,
        DepthFormat depthFormat,
        RasterizerState stripState,
        float step,
        float planeSlope)
    {
        using var target = new RenderTarget2D(device, Columns, Rows, false, SurfaceFormat.Color, depthFormat);
        using var effect = new BasicEffect(device)
        {
            VertexColorEnabled = true,
            World = Matrix.Identity,
            View = Matrix.Identity,
            Projection = Matrix.Identity,
        };

        RenderTargetBinding[] savedTargets = device.GetRenderTargets();
        BlendState savedBlend = device.BlendState;
        DepthStencilState savedDepth = device.DepthStencilState;
        RasterizerState savedRasterizer = device.RasterizerState;
        try
        {
            device.SetRenderTarget(target);
            device.Clear(ClearOptions.Target | ClearOptions.DepthBuffer, Color.Black, 1.0f, 0);
            device.BlendState = BlendState.Opaque;
            device.DepthStencilState = DepthStencilState.Default;

            device.RasterizerState = RasterizerState.CullNone;
            DrawPlane(device, effect, -1.0f, 1.0f, ReferenceDepth, planeSlope, 0.0f, ReferenceColor);

            device.RasterizerState = stripState;
            for (int column = 0; column < Columns; column++)
            {
                float left = -1.0f + 2.0f * column / Columns;
                float right = -1.0f + 2.0f * (column + 1) / Columns;
                DrawPlane(device, effect, left, right, ReferenceDepth, planeSlope, column * step, StripColor);
            }

            device.SetRenderTarget(null);

            var pixels = new Color[Columns * Rows];
            target.GetData(pixels);
            int row = Rows / 2;
            int winning = 0;
            while (winning < Columns && pixels[row * Columns + winning] == StripColor)
            {
                winning++;
            }

            return winning;
        }
        finally
        {
            device.SetRenderTargets(savedTargets);
            device.BlendState = savedBlend;
            device.DepthStencilState = savedDepth;
            device.RasterizerState = savedRasterizer;
        }
    }

    /// <summary>The size of the offset toward the camera, in window depth, that <paramref name="winningColumns"/> stands for.</summary>
    public static float OffsetOf(int winningColumns, float step) => winningColumns * step;

    // A rectangle covering the target vertically, between two clip-space x, on the plane depth(x) = depth + slope * (x + 1) / 2,
    // pushed back by `push`. The projection is the identity, so the clip-space depth is the window depth.
    private static void DrawPlane(GraphicsDevice device, BasicEffect effect, float left, float right, float depth, float slope, float push, Color color)
    {
        float leftDepth = depth + slope * (left + 1.0f) * 0.5f + push;
        float rightDepth = depth + slope * (right + 1.0f) * 0.5f + push;
        var vertices = new[]
        {
            new VertexPositionColor(new Vector3(left, -1.0f, leftDepth), color),
            new VertexPositionColor(new Vector3(left, 1.0f, leftDepth), color),
            new VertexPositionColor(new Vector3(right, -1.0f, rightDepth), color),
            new VertexPositionColor(new Vector3(right, -1.0f, rightDepth), color),
            new VertexPositionColor(new Vector3(left, 1.0f, leftDepth), color),
            new VertexPositionColor(new Vector3(right, 1.0f, rightDepth), color),
        };

        effect.CurrentTechnique.Passes[0].Apply();
        device.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, 0, 2);
    }
}
