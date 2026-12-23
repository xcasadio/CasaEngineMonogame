using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Application.Components.DebugTools
{
    public class AxisComponent : DrawableGameComponent, IGameComponentResizable
    {
        private readonly CasaEngineGame _game;
        private VertexBuffer _vertexBuffer;
        private Effect _effect;
        private int _width;
        private int _height;

        public AxisComponent(Game game) : base(game)
        {
            _game = game as CasaEngineGame;
            game.Components.Add(this);
            UpdateOrder = (int)ComponentUpdateOrder.Manipulator;
            DrawOrder = (int)ComponentDrawOrder.Manipulator;
        }

        protected override void LoadContent()
        {
            base.LoadContent();

            _effect = Game.Content.Load<Effect>("Shaders\\DebugPrimitiveColor").Clone();

            _vertexBuffer = new VertexBuffer(GraphicsDevice, VertexPositionColor.VertexDeclaration, 6, BufferUsage.None);
            _vertexBuffer.SetData(new VertexPositionColor[]
            {
                new(Vector3.Zero, Color.Red), new(Vector3.UnitX, Color.Red),
                new(Vector3.Zero, Color.Green), new(Vector3.UnitY, Color.Green),
                new(Vector3.Zero, Color.Blue), new(Vector3.UnitZ, Color.Blue)
            });

            _width = _game.ScreenSizeWidth;
            _height = _game.ScreenSizeHeight;

            // Drawing is handled by OverlayViewPipeline.RenderAxis per-view.
            Visible = false;
        }

        /// <summary>
        /// Draws the axis orientation indicator for a specific view.
        /// Uses <paramref name="frame"/>.ViewportRect for the pixel dimensions so the
        /// indicator is always scaled correctly regardless of the viewport size.
        /// Called by <see cref="OverlayViewPipeline"/> with the view's render target active.
        /// </summary>
        public void DrawForView(GraphicsDevice graphicsDevice, in RenderFrame frame)
        {
            if (_effect == null || _vertexBuffer == null)
            {
                return;
            }

            int width  = frame.ViewportRect.Width;
            int height = frame.ViewportRect.Height;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            graphicsDevice.DepthStencilState = DepthStencilState.None;
            graphicsDevice.RasterizerState   = RasterizerState.CullNone;
            graphicsDevice.BlendState        = BlendState.Opaque;
            graphicsDevice.SetVertexBuffer(_vertexBuffer);
            graphicsDevice.Indices = null;

            _effect.Parameters[ShaderParameterNames.WorldViewProj]?.SetValue(ComputeTriadTransform(frame.View, width, height));
            _effect.Parameters[ShaderParameterNames.ColorMultiplier]?.SetValue(Vector4.One);

            for (var i = 0; i < _effect.CurrentTechnique.Passes.Count; i++)
            {
                _effect.CurrentTechnique.Passes[i].Apply();
                graphicsDevice.DrawPrimitives(PrimitiveType.LineList, 0, 3);
            }
        }

        /// <summary>Length on screen of one axis, in pixels, in a view large enough for it.</summary>
        private const float AxisLengthInPixels = 30f;

        /// <summary>
        /// Distance of the triad from its eye, in axis lengths, and the direction it is looked at (x and y per unit of
        /// depth): the slight perspective of the triad, the same in every view.
        /// </summary>
        private const float EyeDistance = 30f;
        private const float EyeTangentX = -0.65f;
        private const float EyeTangentY = -0.28f;

        /// <summary>
        /// The matrix that takes the three unit axes to the clip space of a view of <paramref name="width"/> by
        /// <paramref name="height"/> pixels: the triad at the bottom left, turned like the camera of
        /// <paramref name="view"/>. It takes nothing from the projection of that camera, so the triad stays whole at any
        /// aspect, field of view or depth range, and in an orthographic view.
        /// </summary>
        internal static Matrix ComputeTriadTransform(Matrix view, int width, int height)
        {
            float axisLength = MathHelper.Min(AxisLengthInPixels, MathHelper.Min(width, height) / 5f);
            float margin = 2f * axisLength;

            view.Translation = new Vector3(EyeTangentX, EyeTangentY, -1f) * EyeDistance;

            // A perspective projection whose window is moved so that the origin of the axes lands "margin" pixels from the
            // left and bottom edges. The depth is constant: the triad is drawn without a depth test.
            float scaleX = 2f * axisLength * EyeDistance / width;
            float scaleY = 2f * axisLength * EyeDistance / height;
            float anchorX = 2f * margin / width - 1f;
            float anchorY = 2f * margin / height - 1f;
            var projection = new Matrix(
                scaleX, 0f, 0f, 0f,
                0f, scaleY, 0f, 0f,
                scaleX * EyeTangentX - anchorX, scaleY * EyeTangentY - anchorY, -0.5f, -1f,
                0f, 0f, 0f, 0f);

            return view * projection;
        }

        public void OnScreenResized(int width, int height)
        {
            _height = height;
            _width = width;
        }
    }
}