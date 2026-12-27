using System.Diagnostics;
using System.Runtime.CompilerServices;
using CasaEngine.Framework.Scene.Entities.Components;
using FontStashSharp;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Framework.Rendering;

/// <summary>
/// Draws a per-view debug overlay with performance statistics.
///
/// Statistics shown:
/// <list type="bullet">
///   <item>Smoothed FPS (frames per second).</item>
///   <item>Global game Update and Draw timings with a rolling 10-second history.</item>
///   <item>View name and update mode.</item>
///   <item>View resolution and camera position.</item>
///   <item>Per-view render stats: draw calls, shader binds, texture binds, state changes.</item>
///   <item>Per-view opaque and transparent item counts.</item>
///   <item>Active RT count from <see cref="RenderTargetPool"/> (if available).</item>
/// </list>
///
/// The text of a view is built twice a second and kept in between, so that the overlay does not allocate each frame.
///
/// Enable per view by setting <see cref="RenderView.ShowDebugOverlay"/> = true.
/// The overlay is drawn by <see cref="RenderPipeline"/> after each view's render pass.
/// </summary>
public sealed class DebugOverlay
{
    private const int Padding     = 6;
    private const int LineSpacing = 18;
    private const int BarWidth = 2;
    private const int CurveHeight = 80;

    private readonly SpriteBatch   _spriteBatch;
    private readonly DynamicSpriteFont _font;
    private readonly Texture2D     _background;
    private readonly Texture2D     _white;
    private readonly FrameTimingHistory _updateHistory = new();
    private readonly FrameTimingHistory _drawHistory = new();
    private readonly ConditionalWeakTable<RenderView, ViewText> _texts = new();
    private readonly Func<long> _timestamp;

    // FPS tracking
    private float _fpsAccum;
    private int   _fpsFrames;
    private float _fps;

    public DebugOverlay(SpriteBatch spriteBatch, FontSystem fontSystem)
        : this(spriteBatch, fontSystem, Stopwatch.GetTimestamp)
    {
    }

    // The clock is a parameter so that a test decides when half a second has passed.
    internal DebugOverlay(SpriteBatch spriteBatch, FontSystem fontSystem, Func<long> timestamp)
    {
        _timestamp   = timestamp;
        _spriteBatch = spriteBatch;
        _font        = fontSystem.GetFont(13);

        // 1×1 semi-transparent background
        _background = new Texture2D(spriteBatch.GraphicsDevice, 1, 1);
        _background.SetData([new Color(0, 0, 0, 160)]);
        _white = new Texture2D(spriteBatch.GraphicsDevice, 1, 1);
        _white.SetData([Color.White]);
    }

    /// <summary>Starts the texts of the debug drawings on the bound surface.</summary>
    internal void BeginLabels() => _spriteBatch.Begin();

    /// <summary>A text centred on a pixel of the viewport, on a dark ground.</summary>
    internal void DrawLabel(string text, Vector2 position, Color color)
    {
        var size = _font.MeasureString(text);
        var origin = new Vector2(position.X - size.X * 0.5f, position.Y - size.Y * 0.5f);
        _spriteBatch.Draw(_background, new Rectangle((int)origin.X - 2, (int)origin.Y - 1, (int)size.X + 4, (int)size.Y + 2), Color.White);
        _spriteBatch.DrawString(_font, text, origin, color);
    }

    internal void EndLabels() => _spriteBatch.End();

    internal void RecordUpdate(double milliseconds)
    {
        _updateHistory.AddSample(milliseconds);
    }

    internal void RecordDraw(double milliseconds, float deltaSeconds)
    {
        _drawHistory.AddSample(milliseconds);

        if (deltaSeconds <= 0f)
        {
            return;
        }

        _fpsAccum += deltaSeconds;
        _fpsFrames++;
        if (_fpsAccum >= 0.5f)
        {
            _fps = _fpsFrames / _fpsAccum;
            _fpsAccum = 0f;
            _fpsFrames = 0;
        }
    }

    /// <summary>
    /// Draws the debug overlay for <paramref name="view"/> into the current render target.
    /// Call after the view's pipeline has finished (surface still bound).
    /// </summary>
    public void Draw(RenderView view, Rectangle viewportRect, float deltaSeconds)
    {
        _ = deltaSeconds;

        ViewText text = RefreshText(view, viewportRect);
        var lines = text.Lines;

        // Background rect
        int bgW = (int)MathF.Ceiling(text.Width) + Padding * 2;
        int bgH = Padding * 2 + lines.Count * LineSpacing;
        var bgRect = new Rectangle(
            Padding,
            Padding,
            bgW, bgH);

        _spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend,
            null, DepthStencilState.None, RasterizerState.CullNone);

        _spriteBatch.Draw(_background, bgRect, Color.White);

        for (int i = 0; i < lines.Count; i++)
        {
            var pos = new Vector2(
                bgRect.X + Padding,
                bgRect.Y + Padding + i * LineSpacing);
            _font.DrawText(_spriteBatch, lines[i], pos, Color.White);
        }

        _spriteBatch.End();
    }

    /// <summary>
    /// The curve of the last frame times in the lower left corner, the newest on the right, with a line at
    /// <paramref name="limitMilliseconds"/> and <paramref name="text"/> above. Allocates nothing for a text it already drew.
    /// </summary>
    internal void DrawCurve(ReadOnlySpan<float> milliseconds, int capacity, float limitMilliseconds, string text,
        Rectangle viewportRect)
    {
        // The limit stands at two thirds of the height; a longer frame stops at the top.
        float scale = CurveHeight / (limitMilliseconds * 1.5f);
        int width = capacity * BarWidth;
        var area = new Rectangle(Padding, viewportRect.Height - CurveHeight - Padding, width, CurveHeight);

        _spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend,
            null, DepthStencilState.None, RasterizerState.CullNone);
        _spriteBatch.Draw(_background, new Rectangle(area.X, area.Y - LineSpacing, width, CurveHeight + LineSpacing), Color.White);

        int first = capacity - milliseconds.Length;
        for (int i = 0; i < milliseconds.Length; i++)
        {
            int height = Math.Clamp((int)(milliseconds[i] * scale), 1, CurveHeight);
            var bar = new Rectangle(area.X + (first + i) * BarWidth, area.Bottom - height, BarWidth, height);
            _spriteBatch.Draw(_white, bar, milliseconds[i] > limitMilliseconds ? Color.OrangeRed : Color.LimeGreen);
        }

        int limit = area.Bottom - (int)(limitMilliseconds * scale);
        _spriteBatch.Draw(_white, new Rectangle(area.X, limit, width, 1), Color.Yellow);
        _font.DrawText(_spriteBatch, text, new Vector2(area.X + Padding, area.Y - LineSpacing), Color.White);
        _spriteBatch.End();
    }

    internal IReadOnlyList<string> LinesOf(RenderView view)
        => _texts.TryGetValue(view, out var text) ? text.Lines : Array.Empty<string>();

    private ViewText RefreshText(RenderView view, Rectangle viewportRect)
    {
        if (!_texts.TryGetValue(view, out ViewText text))
        {
            text = new ViewText();
            _texts.Add(view, text);
        }

        long now = _timestamp();
        if (text.Lines.Count > 0 && now - text.BuiltAt < Stopwatch.Frequency / 2)
        {
            return text;
        }

        text.BuiltAt = now;

        // Collect stat lines
        FrameTimingSummary updateSummary = _updateHistory.GetSummary();
        FrameTimingSummary drawSummary = _drawHistory.GetSummary();
        var pool      = RenderTargetPool.Shared;
        var cam       = view.Camera;
        var camPos    = cam?.Position ?? Vector3.Zero;
        var stats     = view.RenderStats;
        var policies  = view.World.PolicyDiagnostics;
        var viewName  = string.IsNullOrEmpty(view.Name) ? "unnamed" : view.Name;
        var lines     = text.Lines;
        lines.Clear();
        lines.AddRange(new[]
        {
            $"View: {viewName}",
            $"FPS: {_fps:F1}  Mode: {view.UpdateMode}",
            $"Game Update: {updateSummary.LatestMilliseconds:F2} ms  avg10: {updateSummary.AverageMilliseconds:F2}  max10: {updateSummary.MaxMilliseconds:F2}",
            $"Game Draw: {drawSummary.LatestMilliseconds:F2} ms  avg10: {drawSummary.AverageMilliseconds:F2}  max10: {drawSummary.MaxMilliseconds:F2}",
            $"Size: {viewportRect.Width}x{viewportRect.Height}  Scale: {view.ResolutionScale:P0}",
            $"Cam: {camPos.X:F1}, {camPos.Y:F1}, {camPos.Z:F1}",
            $"Draws: {stats.DrawCalls}  FX: {stats.EffectBinds}  Tex: {stats.TextureBinds}",
            $"State: {stats.StateChanges}  O: {stats.OpaqueItems}  T: {stats.TransparentItems}",
            $"Particles: {stats.ParticleCount}  Lines: {stats.LineCount}  PRender: {stats.ParticleRenderCpuMilliseconds:F2} ms",
            $"Policies: total {policies.TotalEntities}  explicit {policies.ExplicitPolicyEntities}  defaults {policies.DefaultPolicyEntities}  updated {policies.UpdatedEntities}",
            $"Tick N/C/E {policies.TickNeverEntities}/{policies.TickConditionalEntities}/{policies.TickEveryFrameEntities}  Spatial S/D {policies.SpatialStaticEntities}/{policies.SpatialDynamicEntities}",
            $"Render S/M/G {policies.RenderStaticEntities}/{policies.RenderMaterialAnimatedEntities}/{policies.RenderGeometryAnimatedEntities}  Mobility S/M {policies.MobilityStaticEntities}/{policies.MobilityMovableEntities}  Warn {policies.SuspectCombinationCount}",
        });

        if (cam is Camera2dComponent)
        {
            lines.Add(PixelPerfectDiagnostics.DescribeOverlayLine(
                PixelPerfectDiagnostics.Evaluate(cam, view.ResolutionScale)));
        }

        if (pool != null)
        {
            lines.Add($"RT pool: {pool.TotalCount - pool.FreeCount} active / {pool.FreeCount} free");
        }

        text.Width = 0f;
        foreach (var line in lines)
        {
            text.Width = MathF.Max(text.Width, _font.MeasureString(line).X);
        }

        return text;
    }

    /// <summary>Disposes the 1×1 background texture.</summary>
    public void Dispose()
    {
        _background.Dispose();
        _white.Dispose();
    }

    private sealed class ViewText
    {
        public readonly List<string> Lines = new(16);
        public float Width;
        public long BuiltAt;
    }

    private readonly struct FrameTimingSummary
    {
        public static readonly FrameTimingSummary Empty = new(0.0, 0.0, 0.0, 0);

        public FrameTimingSummary(double latestMilliseconds, double averageMilliseconds, double maxMilliseconds, int sampleCount)
        {
            LatestMilliseconds = latestMilliseconds;
            AverageMilliseconds = averageMilliseconds;
            MaxMilliseconds = maxMilliseconds;
            SampleCount = sampleCount;
        }

        public double LatestMilliseconds { get; }
        public double AverageMilliseconds { get; }
        public double MaxMilliseconds { get; }
        public int SampleCount { get; }
    }

    private sealed class FrameTimingHistory
    {
        private const int MaxSamples = 4096;
        private static readonly long WindowTicks = (long)(10.0 * Stopwatch.Frequency);

        private readonly long[] _timestamps = new long[MaxSamples];
        private readonly double[] _values = new double[MaxSamples];

        private int _startIndex;
        private int _count;
        private FrameTimingSummary _summary = FrameTimingSummary.Empty;

        public void AddSample(double milliseconds)
        {
            long timestamp = Stopwatch.GetTimestamp();

            if (_count == MaxSamples)
            {
                _startIndex = (_startIndex + 1) % MaxSamples;
                _count--;
            }

            int insertIndex = (_startIndex + _count) % MaxSamples;
            _timestamps[insertIndex] = timestamp;
            _values[insertIndex] = milliseconds;
            _count++;

            TrimExpired(timestamp);
            RebuildSummary();
        }

        public FrameTimingSummary GetSummary()
        {
            if (TrimExpired(Stopwatch.GetTimestamp()))
            {
                RebuildSummary();
            }

            return _summary;
        }

        private bool TrimExpired(long timestamp)
        {
            bool trimmed = false;
            long minTimestamp = timestamp - WindowTicks;

            while (_count > 0 && _timestamps[_startIndex] < minTimestamp)
            {
                _startIndex = (_startIndex + 1) % MaxSamples;
                _count--;
                trimmed = true;
            }

            if (_count == 0)
            {
                _summary = FrameTimingSummary.Empty;
            }

            return trimmed;
        }

        private void RebuildSummary()
        {
            if (_count == 0)
            {
                _summary = FrameTimingSummary.Empty;
                return;
            }

            double sum = 0.0;
            double max = 0.0;
            double latest = 0.0;

            for (int i = 0; i < _count; i++)
            {
                int index = (_startIndex + i) % MaxSamples;
                double value = _values[index];
                sum += value;
                if (value > max)
                {
                    max = value;
                }

                latest = value;
            }

            _summary = new FrameTimingSummary(latest, sum / _count, max, _count);
        }
    }
}
