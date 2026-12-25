using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.DebugTools.Internal;

/// <summary>
/// The drawings asked through <see cref="DebugDraw"/>. Their room is taken at the first one; each lives for its frame of the
/// game or its seconds of game time, and is given to every view of the game before the lines of the view are drawn.
/// </summary>
internal sealed class DebugDrawStore
{
    public const int Capacity = 4096;
    public const string CategoryPrefix = "draw.script.";

    private const string OtherCategory = "other";
    private const int CircleSegments = 24;

    private enum Shape : byte
    {
        Line,
        Box,
        Sphere,
        Axes,
        Text,
    }

    private struct Entry
    {
        public Shape Shape;
        public bool ThroughWalls;
        public Color Color;
        public Vector3 A;
        public Vector3 B;
        public Matrix Pose;
        public float Size;
        public string Text;
        public Category Category;
        public long Frame;
        public float Until;
    }

    private sealed class Category
    {
        public DebugToggle Tool;
        public bool IsOn = true;
    }

    private readonly CasaEngineGame _game;
    private readonly Dictionary<string, Category> _categories = new(StringComparer.Ordinal);
    private readonly HashSet<string> _refusedNames = new(StringComparer.Ordinal);
    private Entry[] _entries;
    private int _count;
    private int _lost;
    private long _lostFrame = -1;

    public DebugDrawStore(CasaEngineGame game)
    {
        _game = game;
    }

    public int Count => _count;

    public void Register(DebugToolRegistry registry)
        => registry.Register(new DebugReadout(
            "draw.lost_shapes", "Lost shapes", "Drawing", "The drawings of scripts the last frame had no room for.",
            () => (_game.GameManager is { } manager && manager.LastFrameTime.FrameIndex - _lostFrame <= 1 ? _lost : 0)
                .ToString(CultureInfo.InvariantCulture)));

    /// <summary>Forgets every drawing and every category.</summary>
    public void Clear()
    {
        if (_entries != null)
        {
            Array.Clear(_entries, 0, _count);
        }

        _count = 0;
        _lost = 0;
        _lostFrame = -1;
        _categories.Clear();
    }

    public void Line(Vector3 start, Vector3 end, Color color, in DebugDrawOptions options)
        => Add(new Entry { Shape = Shape.Line, A = start, B = end, Color = color }, in options);

    public void Box(in BoundingBox box, Color color, in DebugDrawOptions options)
        => Add(new Entry { Shape = Shape.Box, A = box.Min, B = box.Max, Color = color }, in options);

    public void Sphere(Vector3 center, float radius, Color color, in DebugDrawOptions options)
        => Add(new Entry { Shape = Shape.Sphere, A = center, Size = radius, Color = color }, in options);

    public void Axes(in Matrix pose, float size, in DebugDrawOptions options)
        => Add(new Entry { Shape = Shape.Axes, Pose = pose, Size = size }, in options);

    public void Text(Vector3 position, string text, Color color, in DebugDrawOptions options)
        => Add(new Entry { Shape = Shape.Text, A = position, Text = text, Color = color }, in options);

    private void Add(Entry entry, in DebugDrawOptions options)
    {
        if (_game.GameManager is not { } manager)
        {
            return;
        }

        var time = manager.LastFrameTime;
        if (_count >= Capacity)
        {
            Prune(time.FrameIndex, time.TotalTime);
        }

        if (_count >= Capacity)
        {
            if (_lostFrame != time.FrameIndex)
            {
                _lost = 0;
                _lostFrame = time.FrameIndex;
            }

            _lost++;
            return;
        }

        _entries ??= new Entry[Capacity];
        entry.ThroughWalls = options.ThroughWalls;
        entry.Category = options.Category == null ? null : CategoryOf(options.Category);
        entry.Frame = time.FrameIndex;
        entry.Until = options.Seconds > 0f ? time.TotalTime + options.Seconds : 0f;
        _entries[_count++] = entry;
    }

    // A category is a switch of the tools, gone with the session and made again at its next drawing.
    private Category CategoryOf(string name)
    {
        var tools = _game.DebugTools;
        if (_categories.TryGetValue(name, out var known))
        {
            if (!tools.TryFind(known.Tool.Id, out _))
            {
                known.IsOn = true;
                tools.Register(known.Tool);
            }

            return known;
        }

        if (tools.TryFind(CategoryPrefix + name, out _) || _refusedNames.Contains(name))
        {
            return CategoryOf(OtherCategory);
        }

        var category = new Category();
        category.Tool = new DebugToggle(
            CategoryPrefix + name, name, "Drawing", $"Shows the drawings scripts put in the category '{name}'.",
            () => category.IsOn, value => category.IsOn = value);
        if (category.Tool.Validate() is { } invalid)
        {
            _refusedNames.Add(name);
            Logs.WriteWarning($"[DebugDraw] '{name}' cannot name a category, its drawings go to '{OtherCategory}': {invalid}");
            return CategoryOf(OtherCategory);
        }

        tools.Register(category.Tool);
        _categories.Add(name, category);
        return category;
    }

    private void Prune(long frame, float totalTime)
    {
        int kept = 0;
        for (int i = 0; i < _count; i++)
        {
            if (IsAlive(in _entries[i], frame, totalTime))
            {
                _entries[kept++] = _entries[i];
            }
        }

        Array.Clear(_entries, kept, _count - kept);
        _count = kept;
    }

    private static bool IsAlive(in Entry entry, long frame, float totalTime)
        => entry.Until > 0f ? totalTime < entry.Until : entry.Frame == frame;

    /// <summary>The lines of the drawings, for one view of the game.</summary>
    public void RenderForView(RenderView view)
    {
        if (_count == 0 || _game.Line3dRendererComponent is not { } lines || !IsGameView(view))
        {
            return;
        }

        var time = _game.GameManager.LastFrameTime;
        Prune(time.FrameIndex, time.TotalTime);
        for (int i = 0; i < _count; i++)
        {
            ref readonly var entry = ref _entries[i];
            if (entry.Category is { IsOn: false })
            {
                continue;
            }

            switch (entry.Shape)
            {
                case Shape.Line:
                    Add(lines, entry.A, entry.B, entry.Color, entry.ThroughWalls);
                    break;
                case Shape.Box:
                    AddBox(lines, in entry);
                    break;
                case Shape.Sphere:
                    AddSphere(lines, in entry);
                    break;
                case Shape.Axes:
                    var origin = entry.Pose.Translation;
                    Add(lines, origin, origin + Vector3.Normalize(entry.Pose.Right) * entry.Size, Color.Red, entry.ThroughWalls);
                    Add(lines, origin, origin + Vector3.Normalize(entry.Pose.Up) * entry.Size, Color.Lime, entry.ThroughWalls);
                    Add(lines, origin, origin + Vector3.Normalize(entry.Pose.Backward) * entry.Size, Color.Blue, entry.ThroughWalls);
                    break;
            }
        }
    }

    /// <summary>The texts of the drawings, over the picture of a view of the game, once it is drawn and its surface bound.</summary>
    public void DrawTexts(RenderView view, in RenderFrame frame, DebugOverlay overlay)
    {
        if (_count == 0 || overlay == null || !IsGameView(view))
        {
            return;
        }

        var time = _game.GameManager.LastFrameTime;
        var viewport = view.Surface.ViewportRect;
        bool begun = false;
        for (int i = 0; i < _count; i++)
        {
            ref readonly var entry = ref _entries[i];
            if (entry.Shape != Shape.Text || entry.Category is { IsOn: false }
                || !IsAlive(in entry, time.FrameIndex, time.TotalTime)
                || !TryProject(entry.A, frame.ViewProjection, viewport.Width, viewport.Height, out var position))
            {
                continue;
            }

            if (!begun)
            {
                overlay.BeginLabels();
                begun = true;
            }

            overlay.DrawLabel(entry.Text, position, entry.Color);
        }

        if (begun)
        {
            overlay.EndLabels();
        }
    }

    /// <summary>Where a position of the world is in a viewport, in its own pixels; false behind the camera.</summary>
    internal static bool TryProject(Vector3 position, Matrix viewProjection, int width, int height, out Vector2 pixel)
    {
        var clip = Vector4.Transform(new Vector4(position, 1f), viewProjection);
        if (clip.W <= 0f)
        {
            pixel = default;
            return false;
        }

        pixel = new Vector2((clip.X / clip.W * 0.5f + 0.5f) * width, (0.5f - clip.Y / clip.W * 0.5f) * height);
        return true;
    }

    private bool IsGameView(RenderView view)
    {
        if (_game.GameManager is not { } manager)
        {
            return false;
        }

        var views = manager.GameViews;
        for (int i = 0; i < views.Count; i++)
        {
            if (ReferenceEquals(views[i], view))
            {
                return true;
            }
        }

        return false;
    }

    private static void Add(Line3dRendererComponent lines, Vector3 start, Vector3 end, Color color, bool throughWalls)
    {
        if (throughWalls)
        {
            lines.AddOverlayLine(start, end, color);
        }
        else
        {
            lines.AddLine(start, end, color);
        }
    }

    private static void AddBox(Line3dRendererComponent lines, in Entry entry)
    {
        var min = entry.A;
        var max = entry.B;
        for (int i = 0; i < 4; i++)
        {
            float y = (i & 1) == 0 ? min.Y : max.Y;
            float z = (i & 2) == 0 ? min.Z : max.Z;
            Add(lines, new Vector3(min.X, y, z), new Vector3(max.X, y, z), entry.Color, entry.ThroughWalls);
            float x = (i & 1) == 0 ? min.X : max.X;
            Add(lines, new Vector3(x, min.Y, z), new Vector3(x, max.Y, z), entry.Color, entry.ThroughWalls);
            y = (i & 2) == 0 ? min.Y : max.Y;
            Add(lines, new Vector3(x, y, min.Z), new Vector3(x, y, max.Z), entry.Color, entry.ThroughWalls);
        }
    }

    private static void AddSphere(Line3dRendererComponent lines, in Entry entry)
    {
        var previousX = new Vector3(0f, entry.Size, 0f);
        var previousY = new Vector3(entry.Size, 0f, 0f);
        var previousZ = new Vector3(entry.Size, 0f, 0f);
        for (int i = 1; i <= CircleSegments; i++)
        {
            float angle = MathHelper.TwoPi * i / CircleSegments;
            float cos = MathF.Cos(angle) * entry.Size;
            float sin = MathF.Sin(angle) * entry.Size;
            var x = new Vector3(0f, cos, sin);
            var y = new Vector3(cos, 0f, sin);
            var z = new Vector3(cos, sin, 0f);
            Add(lines, entry.A + previousX, entry.A + x, entry.Color, entry.ThroughWalls);
            Add(lines, entry.A + previousY, entry.A + y, entry.Color, entry.ThroughWalls);
            Add(lines, entry.A + previousZ, entry.A + z, entry.Color, entry.ThroughWalls);
            previousX = x;
            previousY = y;
            previousZ = z;
        }
    }
}
