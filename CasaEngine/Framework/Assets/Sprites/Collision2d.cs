
using CasaEngine.Core.Serialization;
using CasaEngine.Engine.Geometry;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Assets.Sprites;

/// <summary>
/// An authoring collision volume attached to a sprite or a tile: a local pose, a shape and the
/// collision profile the lowered body must use.
/// </summary>
public class Collision2d
{
    /// Top left corner of the unturned volume, in the pixels of the sprite or of the tile, Y down.
    public Vector2 LocalPosition;

    /// Degrees, clockwise on the image, around the centre of the volume. Applied to rectangles.
    public float Rotation;

    /// Name of the collision profile of the body. Empty means the reserved Trigger profile.
    public string ProfileName = string.Empty;

    /// Free gameplay tag carried by the volume.
    public string Tag = string.Empty;

    public Shape2d Shape;

    public void Load(JObject JObject)
    {
        const string owner = "collision";
        LocalPosition = JObject.ReadRequired("location", owner, JsonHelper.GetVector2);
        Rotation = JObject.ReadRequired("orientation", owner, JsonHelper.GetSingle);
        ProfileName = JObject["collision_profile"]?.ToString() ?? string.Empty;
        Tag = JObject["tag"]?.ToString() ?? string.Empty;
        _ = JObject.ReadRequired("shape_type", owner, token => token);
        Shape = ShapeLoader.LoadShape2d(JObject);
    }

    /// <summary>
    /// The turn the volume is drawn with, in degrees clockwise on the screen: a single flip or mirror of the image
    /// reverses it, two keep it.
    /// </summary>
    public float GetDrawnRotation(bool flipHorizontal, bool flipVertical)
        => flipHorizontal ^ flipVertical ? -Rotation : Rotation;

    /// <summary>
    /// The four corners of a rectangle turned around its centre, in pixels with Y down, in the order top left, top right,
    /// bottom right and bottom left of the unturned rectangle. Allocation free.
    /// </summary>
    /// <param name="degrees">Clockwise on the image.</param>
    /// <param name="corners">Receives the four corners.</param>
    public static void GetRectangleCorners(float left, float top, float width, float height, float degrees, Span<Vector2> corners)
    {
        if (degrees == 0f)
        {
            corners[0] = new Vector2(left, top);
            corners[1] = new Vector2(left + width, top);
            corners[2] = new Vector2(left + width, top + height);
            corners[3] = new Vector2(left, top + height);
            return;
        }

        var (sin, cos) = MathF.SinCos(MathHelper.ToRadians(degrees));
        var centre = new Vector2(left + width / 2f, top + height / 2f);
        var across = new Vector2(cos, sin) * (width / 2f);
        var down = new Vector2(-sin, cos) * (height / 2f);
        corners[0] = centre - across - down;
        corners[1] = centre + across - down;
        corners[2] = centre + across + down;
        corners[3] = centre - across + down;
    }

    public override string ToString()
    {
        return $"{Shape} {ProfileName}";
    }
}
