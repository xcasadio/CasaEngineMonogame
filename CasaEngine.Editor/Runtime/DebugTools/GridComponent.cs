using System;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using CasaEngine.Framework.Scene.Cameras;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Application.Components.DebugTools
{
    public class GridComponent : DrawableGameComponent
    {
        /// <summary>Default spacing of the 2d grid, in world pixels.</summary>
        public const int DefaultTileSizeInPixels = 32;

        private VertexPositionColor[] _linesVertices;
        private VertexPositionColor[] _linesVerticesZUp;
        private VertexPositionColor[] _lines2dVertices;
        private int _lines2dTileSize;
        private const int Size = 50;
        private const float MaxSpacing = 1.0e9f;
        private Effect _gridEffect;
        private CasaEngineGame _game;

        public GridComponent(Game game) : base(game)
        {
            _game = game as CasaEngineGame;
            game.Components.Add(this);
        }

        protected override void Dispose(bool disposing)
        {
            // NOTE: Do NOT call Game.RemoveGameComponent<DebugGridComponent>() here.
            // That helper removes ALL components of type DebugGridComponent from the collection,
            // which would silently destroy every other per-view grid.
            // EngineHost.UnregisterEditorView calls game.Components.Remove(specificInstance)
            // before disposing the EditorViewContext.
            base.Dispose(disposing);
        }

        protected override void LoadContent()
        {
            _gridEffect = Game.Content.Load<Effect>("Shaders\\DebugPrimitiveColor").Clone();
            _linesVertices = BuildLines(ViewportUpAxis.Y);
            _linesVerticesZUp = BuildLines(ViewportUpAxis.Z);

            // Drawing is handled by OverlayViewPipeline per-view.
            Visible = false;

            base.LoadContent();
        }

        public override void Draw(GameTime gameTime)
        {
            // Visible = false — this override is never called from DrawWithEditor.
            // Drawing is done by DrawForView() called from OverlayViewPipeline.
            base.Draw(gameTime);
        }

        /// <summary>
        /// Draws the grid for a specific view using the supplied camera frame.
        /// Called by <see cref="OverlayViewPipeline"/> with the view's render target active.
        /// </summary>
        public void DrawForView(GraphicsDevice gd, in RenderFrame frame, ViewportUpAxis upAxis = ViewportUpAxis.Y)
        {
            DrawForView(gd, in frame, upAxis, GridPlacement.Default);
        }

        /// <summary>
        /// Draws the grid for a specific view at the given <paramref name="placement"/>: the unit lines are scaled to the
        /// spacing and moved to the origin of the placement (ADR-0275), with no new vertex array.
        /// </summary>
        public void DrawForView(GraphicsDevice gd, in RenderFrame frame, ViewportUpAxis upAxis, in GridPlacement placement)
        {
            DrawLines(gd, in frame, upAxis == ViewportUpAxis.Z ? _linesVerticesZUp : _linesVertices, placement.ToWorldMatrix());
        }

        /// <summary>
        /// The spacing of the 3d grid for a camera at <paramref name="distance"/> from its pivot: 1 up to a distance of 100,
        /// then multiplied by 10 each time the distance reaches ten times the next spacing (10 up to 1000, 100 up to
        /// 10 000...). Powers of 10, so the lines of a spacing are among those of the next.
        /// </summary>
        internal static float ComputeSpacing(float distance)
        {
            float spacing = 1.0f;
            // Written as a loop on exact powers of 10: no logarithm to round at the edge of a decade. The bound only
            // keeps an infinite distance from looping.
            while (distance >= spacing * 100.0f && spacing < MaxSpacing)
            {
                spacing *= 10.0f;
            }

            return spacing;
        }

        /// <summary>
        /// The origin of the grid: the pivot projected on the horizon plane of <paramref name="upAxis"/> (Z = 0 when Z is
        /// up, Y = 0 when Y is up), rounded to the nearest multiple of 10 times <paramref name="spacing"/>, so the major
        /// lines stay fixed in the world while the camera moves.
        /// </summary>
        internal static Vector3 ComputeOrigin(Vector3 pivot, float spacing, ViewportUpAxis upAxis)
        {
            float cell = spacing * 10.0f;
            float a = MathF.Round(pivot.X / cell, MidpointRounding.AwayFromZero) * cell;

            if (upAxis == ViewportUpAxis.Z)
            {
                float b = MathF.Round(pivot.Y / cell, MidpointRounding.AwayFromZero) * cell;
                return new Vector3(a, b, 0.0f);
            }

            float c = MathF.Round(pivot.Z / cell, MidpointRounding.AwayFromZero) * cell;
            return new Vector3(a, 0.0f, c);
        }

        /// <summary>
        /// The spacing and the origin of the 3d grid of a view. A front 2d view, whose distance comes from the pixels per
        /// unit, and a 2d view get the default placement (spacing 1 at the origin); any other view scales and follows its
        /// camera. Play mode also gets the default placement, but no view draws its grid then
        /// (<c>GridViewRules.ShouldDrawGrid</c>).
        /// </summary>
        internal static GridPlacement ComputeGridPlacement(
            bool isPlayModeActive,
            bool usesFront2dCamera,
            bool usesCamera2d,
            float distance,
            Vector3 pivot,
            ViewportUpAxis upAxis)
        {
            if (isPlayModeActive || usesFront2dCamera || usesCamera2d)
            {
                return GridPlacement.Default;
            }

            float spacing = ComputeSpacing(distance);
            return new GridPlacement(spacing, ComputeOrigin(pivot, spacing, upAxis));
        }

        /// <summary>
        /// The lines of the 3d grid, on the horizon of <paramref name="upAxis"/>: the XZ plane at Y = 0 when Y is up, the
        /// XY plane at Z = 0 when Z is up. The Z-up grid is the Y-up one with the Y and Z coordinates exchanged.
        /// </summary>
        internal static VertexPositionColor[] BuildLines(ViewportUpAxis upAxis)
        {
            int nbVertices = Size * 8 + 4;
            var vertices = new VertexPositionColor[nbVertices];
            int i = 0;

            for (int x = Size; x > 0; x--)
            {
                Color color;
                if (x % 10 == 0)
                {
                    color = Color.DarkBlue;
                }
                else if (x % 5 == 0)
                {
                    color = Color.DarkGray;
                }
                else
                {
                    color = Color.DimGray;
                }

                vertices[i++] = new VertexPositionColor(OnHorizon(x, Size, upAxis), color);
                vertices[i++] = new VertexPositionColor(OnHorizon(x, -Size, upAxis), color);

                vertices[i++] = new VertexPositionColor(OnHorizon(-x, Size, upAxis), color);
                vertices[i++] = new VertexPositionColor(OnHorizon(-x, -Size, upAxis), color);

                vertices[i++] = new VertexPositionColor(OnHorizon(Size, x, upAxis), color);
                vertices[i++] = new VertexPositionColor(OnHorizon(-Size, x, upAxis), color);

                vertices[i++] = new VertexPositionColor(OnHorizon(Size, -x, upAxis), color);
                vertices[i++] = new VertexPositionColor(OnHorizon(-Size, -x, upAxis), color);
            }

            vertices[i++] = new VertexPositionColor(OnHorizon(-Size, 0, upAxis), Color.DarkBlue);
            vertices[i++] = new VertexPositionColor(OnHorizon(Size, 0, upAxis), Color.DarkBlue);
            vertices[i++] = new VertexPositionColor(OnHorizon(0, Size, upAxis), Color.DarkBlue);
            vertices[i] = new VertexPositionColor(OnHorizon(0, -Size, upAxis), Color.DarkBlue);

            return vertices;
        }

        /// <summary>A point of the horizon plane: (a, 0, b) when Y is up, (a, b, 0) when Z is up.</summary>
        private static Vector3 OnHorizon(float a, float b, ViewportUpAxis upAxis)
        {
            return upAxis == ViewportUpAxis.Z ? new Vector3(a, b, 0.0f) : new Vector3(a, 0.0f, b);
        }

        /// <summary>
        /// Draws a grid graduated in tiles on the XY plane, for viewports running in 2d mode
        /// where world units are pixels. Lines are spaced by <paramref name="tileSizeInPixels"/>,
        /// every eighth line is emphasized and the X/Y axes are highlighted.
        /// The vertex buffer is rebuilt only when the tile size changes.
        /// </summary>
        public void DrawForView2d(GraphicsDevice gd, in RenderFrame frame, int tileSizeInPixels = DefaultTileSizeInPixels)
        {
            if (tileSizeInPixels <= 0)
            {
                tileSizeInPixels = DefaultTileSizeInPixels;
            }

            if (_lines2dVertices == null || _lines2dTileSize != tileSizeInPixels)
            {
                Build2dLines(tileSizeInPixels);
            }

            DrawLines(gd, in frame, _lines2dVertices, Matrix.Identity);
        }

        private void Build2dLines(int tileSizeInPixels)
        {
            _lines2dTileSize = tileSizeInPixels;
            _lines2dVertices = new VertexPositionColor[Size * 8 + 4];
            float extent = Size * tileSizeInPixels;
            int i = 0;

            for (int step = Size; step > 0; step--)
            {
                Color color = step % 8 == 0 ? Color.DarkGray : Color.DimGray;
                float offset = step * tileSizeInPixels;

                _lines2dVertices[i++] = new VertexPositionColor(new Vector3(offset, extent, 0.0f), color);
                _lines2dVertices[i++] = new VertexPositionColor(new Vector3(offset, -extent, 0.0f), color);

                _lines2dVertices[i++] = new VertexPositionColor(new Vector3(-offset, extent, 0.0f), color);
                _lines2dVertices[i++] = new VertexPositionColor(new Vector3(-offset, -extent, 0.0f), color);

                _lines2dVertices[i++] = new VertexPositionColor(new Vector3(extent, offset, 0.0f), color);
                _lines2dVertices[i++] = new VertexPositionColor(new Vector3(-extent, offset, 0.0f), color);

                _lines2dVertices[i++] = new VertexPositionColor(new Vector3(extent, -offset, 0.0f), color);
                _lines2dVertices[i++] = new VertexPositionColor(new Vector3(-extent, -offset, 0.0f), color);
            }

            _lines2dVertices[i++] = new VertexPositionColor(new Vector3(-extent, 0.0f, 0.0f), Color.DarkRed);
            _lines2dVertices[i++] = new VertexPositionColor(new Vector3(extent, 0.0f, 0.0f), Color.DarkRed);
            _lines2dVertices[i++] = new VertexPositionColor(new Vector3(0.0f, extent, 0.0f), Color.DarkGreen);
            _lines2dVertices[i] = new VertexPositionColor(new Vector3(0.0f, -extent, 0.0f), Color.DarkGreen);
        }

        private void DrawLines(GraphicsDevice gd, in RenderFrame frame, VertexPositionColor[] vertices, in Matrix world)
        {
            if (_gridEffect == null || vertices == null)
            {
                return;
            }

            var previousDepthStencilState = gd.DepthStencilState;
            var previousRasterizerState = gd.RasterizerState;
            var previousBlendState = gd.BlendState;
            try
            {
                gd.DepthStencilState = DepthStencilState.Default;
                gd.RasterizerState = RasterizerState.CullCounterClockwise;
                gd.BlendState = BlendState.Opaque;
                gd.Indices = null;
                gd.SetVertexBuffer(null);

                _gridEffect.Parameters[ShaderParameterNames.WorldViewProj]?.SetValue(world * frame.View * frame.Projection);
                _gridEffect.Parameters[ShaderParameterNames.ColorMultiplier]?.SetValue(Vector4.One);

                foreach (EffectPass pass in _gridEffect.CurrentTechnique.Passes)
                {
                    pass.Apply();
                    gd.DrawUserPrimitives(PrimitiveType.LineList, vertices, 0, vertices.Length / 2);
                }
            }
            finally
            {
                gd.DepthStencilState = previousDepthStencilState;
                gd.RasterizerState = previousRasterizerState;
                gd.BlendState = previousBlendState;
            }
        }
    }
}
