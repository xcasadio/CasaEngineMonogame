using CasaEngine.Framework.Application;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.DebugTools;

/// <summary>How long a drawing of <see cref="DebugDraw"/> stays, the switch that hides it, and whether walls hide it.</summary>
/// <param name="Seconds">Game time the drawing stays; 0 for the frame of the game it was asked in.</param>
/// <param name="Category">Its switch, <c>draw.script.&lt;category&gt;</c>: lower case words; null for none.</param>
/// <param name="ThroughWalls">True to show it through what stands in front of it.</param>
public readonly record struct DebugDrawOptions(float Seconds = 0f, string Category = null, bool ThroughWalls = false);

/// <summary>
/// Shapes and texts drawn in the world by the code of a game (ADR-0510), in every view of the game. While the debug tools
/// are off, or left out of the build, the calls do nothing and allocate nothing: test <see cref="IsActive"/> before
/// building a text.
/// </summary>
public sealed class DebugDraw
{
    private readonly CasaEngineGame _game;

    internal DebugDraw(CasaEngineGame game)
    {
        _game = game;
    }

    /// <summary>False while the calls do nothing.</summary>
    public bool IsActive
#if CASAENGINE_DEBUG_TOOLS
        => _game.DebugTools.IsEnabled;
#else
        => false;
#endif

    /// <summary>A line.</summary>
    public void Line(Vector3 start, Vector3 end, Color color, in DebugDrawOptions options = default)
    {
#if CASAENGINE_DEBUG_TOOLS
        if (IsActive)
        {
            _game.DebugDrawStore?.Line(start, end, color, in options);
        }
#endif
    }

    /// <summary>The edges of a box.</summary>
    public void Box(in BoundingBox box, Color color, in DebugDrawOptions options = default)
    {
#if CASAENGINE_DEBUG_TOOLS
        if (IsActive)
        {
            _game.DebugDrawStore?.Box(in box, color, in options);
        }
#endif
    }

    /// <summary>Three circles around a centre.</summary>
    public void Sphere(Vector3 center, float radius, Color color, in DebugDrawOptions options = default)
    {
#if CASAENGINE_DEBUG_TOOLS
        if (IsActive)
        {
            _game.DebugDrawStore?.Sphere(center, radius, color, in options);
        }
#endif
    }

    /// <summary>The axes of a pose: X red, Y green, Z blue.</summary>
    public void Axes(in Matrix pose, float size, in DebugDrawOptions options = default)
    {
#if CASAENGINE_DEBUG_TOOLS
        if (IsActive)
        {
            _game.DebugDrawStore?.Axes(in pose, size, in options);
        }
#endif
    }

    /// <summary>A text written over the picture at the place a position of the world is seen.</summary>
    public void Text(Vector3 position, string text, Color color, in DebugDrawOptions options = default)
    {
#if CASAENGINE_DEBUG_TOOLS
        if (IsActive && !string.IsNullOrEmpty(text))
        {
            _game.DebugDrawStore?.Text(position, text, color, in options);
        }
#endif
    }
}
