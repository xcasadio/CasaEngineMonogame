using System.Diagnostics;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Shaders;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Application.Components;

public class Line3dRendererComponent : DrawableGameComponent, IViewFlushableRenderer, IIsolatedSubmissions
{
    private readonly record struct Line3d(Vector3 Start, Vector3 End, Color Color);

    private const int BatchLineCount = 5000;

    /// <summary>How many lines one flush draws, both lists together. The lines beyond it are dropped and counted.</summary>
    public const int MaximumLinesPerView = 50_000;

    private List<Line3d> _lines = new(BatchLineCount);
    private List<Line3d> _overlayLines = new();
    private readonly VertexPositionColor[] _vertices = new VertexPositionColor[BatchLineCount * 2];

    private VertexBuffer _vertexBuffer;
    private Effect _effect;
    private readonly CasaEngineGame _game;

    // The pending lines while an off-screen capture runs, empty lists otherwise.
    private List<Line3d> _asideLines = new();
    private List<Line3d> _asideOverlayLines = new();
    private bool _submissionsIsolated;

    public int PendingLineCount => _lines.Count + _overlayLines.Count;

    /// <summary>The lines refused since the last update because <see cref="MaximumLinesPerView"/> were already waiting.</summary>
    public int FrameDroppedLineCount { get; private set; }

    /// <summary>The lines refused during the frame before the last update.</summary>
    public int LastFrameDroppedLineCount { get; private set; }

    public int FrameFlushedLineCount { get; private set; }

    public double FrameFlushDurationMs { get; private set; }

    public int FramePeakPendingLineCount { get; private set; }

    public Line3dRendererComponent(Game game) : base(game)
    {
        if (game == null)
        {
            throw new ArgumentNullException(nameof(game));
        }

        _game = Game as CasaEngineGame;
        game.Components.Add(this);

        UpdateOrder = (int)ComponentUpdateOrder.Line3dComponent;
        DrawOrder = (int)ComponentDrawOrder.Line3dComponent;
    }

    protected override void LoadContent()
    {
        _vertexBuffer = new VertexBuffer(GraphicsDevice, typeof(VertexPositionColor), BatchLineCount * 2, BufferUsage.None);
        _effect = Game.Content.Load<Effect>(BuiltInShaderCatalog.DebugPrimitiveColorContentName).Clone();
    }

    public bool TryReloadBuiltInShader(string contentName, Effect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);

        if (!string.Equals(
                BuiltInShaderCatalog.NormalizeContentName(contentName),
                BuiltInShaderCatalog.DebugPrimitiveColorContentName,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        _effect.Dispose();
        _effect = effect;
        return true;
    }

    public override void Update(GameTime gameTime)
    {
        FrameFlushedLineCount = 0;
        FrameFlushDurationMs = 0.0;
        LastFrameDroppedLineCount = FrameDroppedLineCount;
        FrameDroppedLineCount = 0;
        FramePeakPendingLineCount = PendingLineCount;
        base.Update(gameTime);
    }

    /// <inheritdoc/>
    public void Flush(in RenderFrame frame, RenderStats stats = null)
    {
        int lineCount = PendingLineCount;
        if (lineCount == 0)
        {
            return;
        }

        long startTimestamp = Stopwatch.GetTimestamp();

        Draw(Matrix.Identity, frame.View, frame.Projection, stats, lineCount, frame.Environment.LinearColorActive);

        FrameFlushedLineCount += lineCount;
        FrameFlushDurationMs += (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;

        Clear();
    }

    /// <summary>The lines are a debugging aid of the views: a captured image does not hold them.</summary>
    bool IIsolatedSubmissions.DrawsIsolatedSubmissions => false;

    /// <inheritdoc/>
    void IIsolatedSubmissions.BeginIsolatedSubmissions()
    {
        if (_submissionsIsolated)
        {
            throw new InvalidOperationException("The submissions of this renderer are already isolated.");
        }

        _submissionsIsolated = true;
        SwapSubmissions();
    }

    /// <inheritdoc/>
    void IIsolatedSubmissions.EndIsolatedSubmissions()
    {
        Clear();
        SwapSubmissions();
        _submissionsIsolated = false;
    }

    private void SwapSubmissions()
    {
        (_lines, _asideLines) = (_asideLines, _lines);
        (_overlayLines, _asideOverlayLines) = (_asideOverlayLines, _overlayLines);
    }

    private void Draw(Matrix world, Matrix view, Matrix projection, RenderStats stats, int lineCount, bool linearColor)
    {
        if (_effect == null)
        {
            return;
        }

        _effect.Parameters[ShaderParameterNames.WorldViewProj]?.SetValue(world * view * projection);
        _effect.Parameters[ShaderParameterNames.ColorMultiplier]?.SetValue(Vector4.One);
        _effect.Parameters[ShaderParameterNames.ColorPipelineIsLinear]?.SetValue(linearColor ? 1.0f : 0.0f);

        Draw(_effect, stats, lineCount);
    }

    private void Draw(Effect effect, RenderStats stats, int lineCount)
    {
        var graphicsDevice = effect.GraphicsDevice;
        DepthStencilState previousDepthStencilState = graphicsDevice.DepthStencilState;
        RasterizerState previousRasterizerState = graphicsDevice.RasterizerState;
        BlendState previousBlendState = graphicsDevice.BlendState;
        IndexBuffer previousIndexBuffer = graphicsDevice.Indices;
        int drawCalls = 0;

        try
        {
            graphicsDevice.RasterizerState = RasterizerState.CullNone;
            graphicsDevice.BlendState = BlendState.Opaque;
            graphicsDevice.SetVertexBuffer(_vertexBuffer);
            graphicsDevice.Indices = null;

            graphicsDevice.DepthStencilState = DepthStencilState.Default;
            drawCalls += DrawBatches(effect, _lines);
            graphicsDevice.DepthStencilState = DepthStencilState.None;
            drawCalls += DrawBatches(effect, _overlayLines);
        }
        finally
        {
            graphicsDevice.Indices = previousIndexBuffer;
            graphicsDevice.BlendState = previousBlendState;
            graphicsDevice.RasterizerState = previousRasterizerState;
            graphicsDevice.DepthStencilState = previousDepthStencilState;
        }

        if (stats != null)
        {
            stats.LineCount += lineCount;
            stats.DrawCalls += drawCalls;
            stats.EffectBinds += drawCalls;
            stats.StateChanges += 8;
        }
    }

    // One draw call per pass and per batch: the buffer holds one batch.
    private int DrawBatches(Effect effect, List<Line3d> lines)
    {
        int drawCalls = 0;
        for (int first = 0; first < lines.Count; first += BatchLineCount)
        {
            int count = Math.Min(BatchLineCount, lines.Count - first);
            for (int index = 0; index < count; index++)
            {
                Line3d line = lines[first + index];
                _vertices[index * 2 + 0].Position = line.Start;
                _vertices[index * 2 + 0].Color = line.Color;
                _vertices[index * 2 + 1].Position = line.End;
                _vertices[index * 2 + 1].Color = line.Color;
            }

            _vertexBuffer.SetData(_vertices, 0, count * 2);
            foreach (var effectPass in effect.CurrentTechnique.Passes)
            {
                effectPass.Apply();
                effect.GraphicsDevice.DrawPrimitives(PrimitiveType.LineList, 0, count);
                drawCalls++;
            }
        }

        return drawCalls;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AddLine(Vector3 start, Vector3 end, Color color)
    {
        AddLine(ref start, ref end, ref color);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AddLine(ref Vector3 start, ref Vector3 end, ref Color color)
    {
        Add(_lines, new Line3d(start, end, color));
    }

    /// <summary>A line drawn without depth test: it shows through what stands in front of it.</summary>
    public void AddOverlayLine(Vector3 start, Vector3 end, Color color)
    {
        Add(_overlayLines, new Line3d(start, end, color));
    }

    private void Add(List<Line3d> lines, in Line3d line)
    {
        if (PendingLineCount >= MaximumLinesPerView)
        {
            FrameDroppedLineCount++;
            return;
        }

        lines.Add(line);
        FramePeakPendingLineCount = Math.Max(FramePeakPendingLineCount, PendingLineCount);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawCross(Vector2 pos, float z, int size, Color color)
    {
        AddLine(new Vector3(pos.X - size, pos.Y, z), new Vector3(pos.X + size, pos.Y, z), color);
        AddLine(new Vector3(pos.X, pos.Y - size, z), new Vector3(pos.X, pos.Y + size, z), color);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawRectangle(Rectangle rectangle, Color color, float z)
    {
        DrawRectangle(ref rectangle, color, z);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawRectangle(ref Rectangle rectangle, Color color, float z)
    {
        DrawRectangle(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height, color, z);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void DrawRectangle(float x, float y, float width, float height, Color color, float z)
    {
        var topLeft = new Vector3(x, y, z);
        var topRight = new Vector3(x + width, y, z);
        var bottomLeft = new Vector3(x, y + height, z);
        var bottomRight = new Vector3(x + width, y + height, z);

        AddLine(topLeft, topRight, color);
        AddLine(topLeft, bottomLeft, color);
        AddLine(topRight, bottomRight, color);
        AddLine(bottomLeft, bottomRight, color);
    }

    private void Clear()
    {
        _lines.Clear();
        _overlayLines.Clear();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            lock (this)
            {
                Game.RemoveGameComponent<Line3dRendererComponent>();
            }
        }

        base.Dispose(disposing);
    }
}