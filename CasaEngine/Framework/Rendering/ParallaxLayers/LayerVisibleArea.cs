using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Rendering.ParallaxLayers;

/// <summary>
/// The rectangle of a <see cref="LayerPlane"/> that holds all a view can show of it (ADR-0612 D4), measured from the origin of
/// the plane along its axes, in world units.
/// </summary>
/// <param name="Nearest">The point of the rectangle nearest to the camera.</param>
internal readonly record struct LayerVisibleArea(Vector2 Min, Vector2 Max, Vector2 Nearest);
