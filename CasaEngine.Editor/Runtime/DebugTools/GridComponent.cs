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

            // Drawing is handled by OverlayViewPipeline.RenderGrid per-view.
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
            DrawLines(gd, in frame, upAxis == ViewportUpAxis.Z ? _linesVerticesZUp : _linesVertices);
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

            DrawLines(gd, in frame, _lines2dVertices);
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

        private void DrawLines(GraphicsDevice gd, in RenderFrame frame, VertexPositionColor[] vertices)
        {
            if (_gridEffect == null || vertices == null)
            {
                return;
            }

            gd.DepthStencilState = DepthStencilState.Default;
            gd.RasterizerState = RasterizerState.CullCounterClockwise;
            gd.BlendState = BlendState.Opaque;
            gd.Indices = null;
            gd.SetVertexBuffer(null);

            _gridEffect.Parameters[ShaderParameterNames.WorldViewProj]?.SetValue(frame.View * frame.Projection);
            _gridEffect.Parameters[ShaderParameterNames.ColorMultiplier]?.SetValue(Vector4.One);

            foreach (EffectPass pass in _gridEffect.CurrentTechnique.Passes)
            {
                pass.Apply();
                gd.DrawUserPrimitives(PrimitiveType.LineList, vertices, 0, vertices.Length / 2);
            }
        }
    }
}
