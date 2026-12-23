using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// The plane of a sprite that faces the camera of a view (ADR-0411). It is computed when the sprite is drawn, for each view, and
/// written nowhere: the transform of the component does not change.
/// </summary>
internal static class SpriteOrientation
{
    public static bool FacesCamera(SpriteOrientationMode mode)
    {
        return mode is SpriteOrientationMode.FaceCamera or SpriteOrientationMode.FaceCameraUpright;
    }

    /// <summary>Reads the 'orientation_mode' of a component: the exact name of one of <paramref name="supportedModes"/>.</summary>
    /// <exception cref="InvalidDataException">The value is anything else.</exception>
    public static SpriteOrientationMode ReadMode(JToken token, string componentName, SpriteOrientationMode[] supportedModes)
    {
        if (token.Type == JTokenType.String)
        {
            var name = token.Value<string>();
            foreach (var mode in supportedModes)
            {
                if (string.Equals(mode.ToString(), name, StringComparison.Ordinal))
                {
                    return mode;
                }
            }
        }

        throw new InvalidDataException(
            $"{componentName}: invalid 'orientation_mode' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected one of {string.Join(", ", supportedModes)}.");
    }

    /// <summary>Reads the 'depth_offset' key of a sprite component; 0 without it (ADR-0414).</summary>
    /// <exception cref="InvalidDataException">The value is not a number, or not a finite distance of 0 or more.</exception>
    public static float ReadDepthOffset(JObject element, string componentName)
    {
        if (!element.TryGetValue("depth_offset", out var token))
        {
            return 0f;
        }

        if (token.Type is JTokenType.Integer or JTokenType.Float)
        {
            var value = (float)token.Value<double>();
            if (IsValidDepthOffset(value))
            {
                return value;
            }
        }

        throw new InvalidDataException(
            $"{componentName}: invalid 'depth_offset' {token.ToString(Newtonsoft.Json.Formatting.None)}: expected a JSON number, 0 or more.");
    }

    /// <summary>
    /// The matrix that takes a point of the sprite (x to the right, y up, z toward the viewer) to the world, for
    /// <see cref="SpriteOrientationMode.FaceCamera"/> and <see cref="SpriteOrientationMode.FaceCameraUpright"/>.
    /// </summary>
    /// <param name="mode">One of the two modes that face the camera.</param>
    /// <param name="position">World position of the origin of the sprite.</param>
    /// <param name="scale">World scale of the sprite, parents included.</param>
    /// <param name="view">The camera of the view being drawn.</param>
    /// <param name="verticalAxis">Vertical axis of the world, unit length.</param>
    public static Matrix ComputeFacingPlane(SpriteOrientationMode mode, Vector3 position, Vector3 scale, in ViewBasis view, Vector3 verticalAxis)
    {
        Vector3 right;
        Vector3 up;
        Vector3 normal;
        switch (mode)
        {
            case SpriteOrientationMode.FaceCamera:
                right = view.Right;
                up = view.Up;
                normal = view.Backward;
                break;

            case SpriteOrientationMode.FaceCameraUpright:
                up = verticalAxis;
                normal = view.GetHorizontalDirection(view.Backward, verticalAxis);
                right = Vector3.Cross(up, normal);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "The mode does not face the camera.");
        }

        right *= scale.X;
        up *= scale.Y;
        normal *= scale.Z;
        return new Matrix(
            right.X, right.Y, right.Z, 0f,
            up.X, up.Y, up.Z, 0f,
            normal.X, normal.Y, normal.Z, 0f,
            position.X, position.Y, position.Z, 1f);
    }

    /// <summary>
    /// The matrix that takes a point of the sprite of <paramref name="component"/> to the world, for any mode but
    /// <see cref="SpriteOrientationMode.Planar"/>. Without a view, a sprite that faces the camera keeps the axes of the world.
    /// </summary>
    public static Matrix ComputePlane(SpriteOrientationMode mode, SceneComponent component, in RenderFrame? frame)
    {
        var world = component.WorldMatrixWithScale;
        if (mode == SpriteOrientationMode.World)
        {
            return world;
        }

        if (frame is not { } view)
        {
            return Matrix.CreateScale(component.Scale) * Matrix.CreateTranslation(world.Translation);
        }

        var verticalAxis = component.Owner?.World?.VerticalAxis ?? Vector3.Up;
        return ComputeFacingPlane(mode, world.Translation, component.Scale, new ViewBasis(view.View), verticalAxis);
    }

    /// <summary>True for a finite distance, 0 or more: the values a depth offset takes (ADR-0414).</summary>
    public static bool IsValidDepthOffset(float value) => float.IsFinite(value) && value >= 0f;

    /// <summary>Distance from the origin of a sprite to the farthest corner of its local bounds, once scaled.</summary>
    public static float ComputeRadius(in BoundingBox localBounds, Vector2 scale)
    {
        return new Vector2(
            MathF.Max(MathF.Abs(localBounds.Min.X), MathF.Abs(localBounds.Max.X)) * scale.X,
            MathF.Max(MathF.Abs(localBounds.Min.Y), MathF.Abs(localBounds.Max.Y)) * scale.Y).Length();
    }

    /// <summary>
    /// The bounds of a sprite that faces the camera: they are asked before any view is known, so they hold the sprite turned any
    /// way about its origin.
    /// </summary>
    public static BoundingBox ComputeFacingBounds(SceneComponent component, float radius)
    {
        var position = component.WorldMatrixWithScale.Translation;
        var extent = new Vector3(radius);
        return new BoundingBox(position - extent, position + extent);
    }

    /// <summary>
    /// True when the viewer is on the visible side of the plane: the side a rectangle of this plane is drawn on by the culling
    /// of the renderer, so a plane mirrored by its scale is seen from its other side.
    /// </summary>
    public static bool IsSeenFromTheFront(in Matrix plane, in ViewBasis view, in Matrix projection)
    {
        var normal = Vector3.Cross(new Vector3(plane.M11, plane.M12, plane.M13), new Vector3(plane.M21, plane.M22, plane.M23));
        var toViewer = projection.M44 == 0f ? view.Position - plane.Translation : view.Backward;
        return Vector3.Dot(normal, toViewer) > 0f;
    }

    /// <summary>
    /// The offset, in texels, of the texture coordinates of a part with corners drawn in a plane of the world. The data of such
    /// a part names the window of a mirrored axis one texel back (ADR-0068): the offset is 1 on an axis whose texels run to the
    /// left or to the top, 0 on one whose texels run to the right or to the bottom, and in between when the part is turned.
    /// </summary>
    public static Vector2 ComputeCornerTexelOffset(Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft, Vector2 bottomRight)
    {
        //  The sides of the quad, y down as the texels.
        var alongU = topRight - topLeft + bottomRight - bottomLeft;
        var alongV = bottomLeft - topLeft + bottomRight - topRight;
        alongU.Y = -alongU.Y;
        alongV.Y = -alongV.Y;
        var determinant = alongU.X * alongV.Y - alongU.Y * alongV.X;
        if (determinant == 0f)
        {
            return Vector2.Zero;
        }

        var sign = MathF.Sign(determinant);
        return new Vector2(
            ReversedPart(alongV.Y * sign, -alongV.X * sign),
            ReversedPart(-alongU.Y * sign, alongU.X * sign));
    }

    //  0 for a gradient toward the right or the bottom, 1 for the left or the top.
    private static float ReversedPart(float gradientX, float gradientY)
    {
        return 0.5f - 0.5f * (gradientX + gradientY) / (MathF.Abs(gradientX) + MathF.Abs(gradientY));
    }
}
