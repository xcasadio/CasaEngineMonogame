using CasaEngine.Core.Logging;
using CasaEngine.Core.Math.Extensions;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Assets.Sprites;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Creates and places the physics bodies of the collision volumes authored on a sprite.
/// The shape is lowered by the simulation space policy of the project; the pose comes from the volume.
/// </summary>
public static class SpriteCollisionHelper
{
    public static PhysicsBody CreateCollisionBody(Collision2d collision2d, Vector3 localScale, Matrix worldMatrix,
        IPhysicsWorld physicsWorldContext, ICollideableComponent collideableComponent)
    {
        ArgumentNullException.ThrowIfNull(collision2d);

        var shape = physicsWorldContext.SpacePolicy.Lower(collision2d.Shape);
        if (!TryResolveProfileId(collision2d, out int profileId))
        {
            Logs.WriteWarning($"A sprite collision volume names the collision profile '{collision2d.ProfileName}', which the project does not declare: the Trigger profile is used.");
        }

        return physicsWorldContext.CreateGhostObject(worldMatrix, collideableComponent, shape, localScale, profileId,
            color: GetProfileDebugColor(profileId));
    }

    /// <summary>
    /// Places a body along the world axes from a position and a scale: the volume is not turned around the origin, and
    /// the matrix of the body carries the scale. The engine components do not use it.
    /// </summary>
    public static void UpdateBodyTransformation(Vector3 position, Quaternion rotation, Vector3 scale,
        PhysicsBody collisionObject, Collision2d collision2d, Point origin, Rectangle spriteBounds)
    {
        GetShapeHalfExtents(collision2d.Shape, out float halfWidth, out float halfHeight);

        var translation = new Vector3(
            position.X + (collision2d.LocalPosition.X - origin.X + halfWidth) * scale.X,
            position.Y - (collision2d.LocalPosition.Y - origin.Y + halfHeight) * scale.Y,
            position.Z);
        collisionObject.WorldTransform = MatrixExtensions.Transformation(scale, rotation, translation);
    }

    /// <summary>
    /// Places the body of a drawn sprite: the centre of the volume goes through the matrix the
    /// sprite is drawn with, the body takes <paramref name="rotation"/> and no scale (ADR-0432). A volume with a rotation of
    /// its own takes its axes from that matrix instead (ADR-0443).
    /// </summary>
    internal static void UpdateBodyTransformation(in Matrix drawnWorld, Quaternion rotation,
        PhysicsBody collisionObject, Collision2d collision2d, Point origin)
    {
        GetShapeHalfExtents(collision2d.Shape, out float halfWidth, out float halfHeight);

        var localCenter = new Vector3(
            collision2d.LocalPosition.X - origin.X + halfWidth,
            -(collision2d.LocalPosition.Y - origin.Y + halfHeight),
            0f);
        var world = Matrix.CreateFromQuaternion(rotation);
        if (collision2d.Rotation != 0f && collision2d.Shape is ShapeRectangle
            && TryGetTurnedBox(in drawnWorld, Vector3.One, collision2d.Rotation, out var turned, out _))
        {
            world = turned;
        }

        world.Translation = Vector3.Transform(localCenter, drawnWorld);
        collisionObject.WorldTransform = world;
    }

    /// <summary>
    /// The pose and the size scale of the box of a volume turned by <paramref name="degrees"/>, clockwise on the image. Its
    /// axes go through the matrix the image is drawn with, mirrors and parents included; its size takes the scale of the
    /// component, as an unturned volume does, measured along the turned axes. Under an uneven scale a turned image is a
    /// parallelogram: the box follows its width edge. False when the matrix gives no plane, on a flat axis.
    /// </summary>
    internal static bool TryGetTurnedBox(in Matrix drawnWorld, Vector3 localScale, float degrees, out Matrix orientation,
        out Vector3 scale)
    {
        var (sin, cos) = MathF.SinCos(MathHelper.ToRadians(degrees));
        var across = new Vector3(cos, -sin, 0f);
        var upward = new Vector3(sin, cos, 0f);
        scale = new Vector3(
            new Vector2(localScale.X * across.X, localScale.Y * across.Y).Length(),
            new Vector2(localScale.X * upward.X, localScale.Y * upward.Y).Length(),
            MathF.Abs(localScale.Z));
        orientation = Matrix.Identity;

        var right = Vector3.TransformNormal(across, drawnWorld);
        var up = Vector3.TransformNormal(upward, drawnWorld);
        var upLengthSquared = up.LengthSquared();
        if (right.LengthSquared() <= 0f || upLengthSquared <= 0f)
        {
            return false;
        }

        right.Normalize();
        up -= right * Vector3.Dot(right, up);
        if (up.LengthSquared() <= upLengthSquared * FlatAxisRatioSquared)
        {
            return false;
        }

        up.Normalize();
        orientation.Right = right;
        orientation.Up = up;
        orientation.Backward = Vector3.Cross(right, up);
        return true;
    }

    /// <summary>
    /// The orientation of a body under a mirroring parent. <see cref="SceneComponent.WorldMatrixNoScale"/> leaves out the
    /// scale of the parents, so it then turns the other way from what is drawn: the axes are taken from the drawn matrix,
    /// <paramref name="signX"/> and <paramref name="signY"/> taking back the mirrors that the shapes of the body carry
    /// themselves. False without a mirroring parent, or when the matrix gives no plane: the body keeps its own orientation.
    /// </summary>
    internal static bool TryGetMirroredParentOrientation(SceneComponent component, in Matrix drawnWorld, float signX,
        float signY, out Matrix orientation)
    {
        orientation = Matrix.Identity;
        return HasMirroringParent(component) && TryGetDrawnOrientation(in drawnWorld, signX, signY, out orientation);
    }

    /// <summary>
    /// The proper rotation made of the axes of a drawn matrix, its mirrors taken back by <paramref name="signX"/> and
    /// <paramref name="signY"/>. False when the matrix gives no plane: a flat axis.
    /// </summary>
    internal static bool TryGetDrawnOrientation(in Matrix drawnWorld, float signX, float signY, out Matrix orientation)
    {
        orientation = Matrix.Identity;
        var right = drawnWorld.Right * signX;
        var up = drawnWorld.Up * signY;
        if (right.LengthSquared() <= 0f || up.LengthSquared() <= 0f)
        {
            return false;
        }

        right.Normalize();
        var upLengthSquared = up.LengthSquared();
        up -= right * Vector3.Dot(right, up);
        // A flat parent axis folds a turned image onto a line: the drawn matrix then gives no second axis.
        if (up.LengthSquared() <= upLengthSquared * FoldedAxisRatioSquared)
        {
            return false;
        }

        up.Normalize();
        orientation.Right = right;
        orientation.Up = up;
        orientation.Backward = Vector3.Cross(right, up);
        return true;
    }

    /// <summary>
    /// For each axis, -1 when the scales of the spatial parents that the drawn matrix carries hold an odd number of negative
    /// values on it.
    /// </summary>
    internal static Vector3 GetParentMirrorSigns(SceneComponent component)
    {
        var signs = Vector3.One;
        for (var parent = component.SpatialParent; parent != null; parent = GetScaleParent(parent))
        {
            if (CarriesScale(parent))
            {
                signs *= GetMirrorSigns(parent.LocalScale);
            }
        }

        return signs;
    }

    /// <summary>-1 on the axes of a negative scale, 1 on the others.</summary>
    internal static Vector3 GetMirrorSigns(Vector3 scale)
        => new(scale.X < 0f ? -1f : 1f, scale.Y < 0f ? -1f : 1f, scale.Z < 0f ? -1f : 1f);

    internal static bool HasMirroringParent(SceneComponent component)
    {
        for (var parent = component.SpatialParent; parent != null; parent = GetScaleParent(parent))
        {
            var scale = parent.LocalScale;
            if (CarriesScale(parent) && (scale.X < 0f || scale.Y < 0f || scale.Z < 0f))
            {
                return true;
            }
        }

        return false;
    }

    // A bone attachment that takes its scale or its rotation in world space (ADR-0402) cuts the scales above it out of the
    // drawn matrix. With its rotation alone, the scale read back from the matrix is positive: its own mirrors are lost too.
    private static SceneComponent GetScaleParent(SceneComponent parent)
        => parent is BoneAttachmentComponent { AbsoluteScale: true } or BoneAttachmentComponent { AbsoluteRotation: true }
            ? null
            : parent.SpatialParent;

    private static bool CarriesScale(SceneComponent parent)
        => parent is not BoneAttachmentComponent { AbsoluteRotation: true, AbsoluteScale: false };

    /// <summary>
    /// The turn of a component as the mirrors the drawn matrix carries above it turn it, with no stretch: the rotations of
    /// the chain, each mirrored by the scales above it. Under parents scaled alike on the three axes it is the turn of the
    /// drawn matrix, and unlike that matrix it can be read back into a local rotation under any scale (ADR-0461).
    /// </summary>
    internal static Matrix GetMirroredOrientation(SceneComponent component)
    {
        var frame = GetMirroredFrame(component, out var signs);
        return Conjugate(Matrix.CreateFromQuaternion(component.LocalOrientation), signs) * frame;
    }

    /// <summary>
    /// What <see cref="GetMirroredOrientation"/> composes the local rotation of a component with: the result is that rotation,
    /// conjugated by <paramref name="signs"/>, times this.
    /// </summary>
    internal static Matrix GetMirroredFrame(SceneComponent component, out Vector3 signs)
    {
        var parent = component.SpatialParent;
        if (component is BoneAttachmentComponent attachment)
        {
            signs = Vector3.One;
            if (attachment.AbsoluteRotation)
            {
                return Matrix.Identity;
            }

            // In world space for its scale only: its turn is that of the chain without scales.
            if (attachment.AbsoluteScale)
            {
                var chain = parent?.WorldMatrixNoScale ?? Matrix.Identity;
                chain.Translation = Vector3.Zero;
                return attachment.FollowedBoneRotation * chain;
            }

            signs = GetParentMirrorSigns(component);
            var above = parent == null ? Matrix.Identity : GetMirroredOrientation(parent);
            return Conjugate(attachment.FollowedBoneRotation, signs) * above;
        }

        signs = GetParentMirrorSigns(component);
        return parent == null ? Matrix.Identity : GetMirroredOrientation(parent);
    }

    /// <summary>A rotation seen through the mirrors of <paramref name="signs"/>; it is its own inverse.</summary>
    internal static Matrix Conjugate(Matrix rotation, Vector3 signs)
    {
        var mirror = Matrix.CreateScale(signs);
        return mirror * rotation * mirror;
    }

    // Under this squared ratio a mirroring parent has folded the drawn image onto a line.
    private const float FoldedAxisRatioSquared = 1e-10f;

    // Under this squared ratio the second axis of a turned box is flat against the first one.
    private const float FlatAxisRatioSquared = 1e-6f;

    /// <summary>
    /// Half extents used to center a lowered volume on the authored top-left corner of the shape.
    /// A circle is placed by its radius, exactly like a rectangle is placed by its half size.
    /// </summary>
    private static void GetShapeHalfExtents(Shape2d shape, out float halfWidth, out float halfHeight)
    {
        switch (shape)
        {
            case ShapeRectangle rectangle:
                halfWidth = rectangle.Width / 2f;
                halfHeight = rectangle.Height / 2f;
                break;

            case ShapeCircle circle:
                halfWidth = circle.Radius;
                halfHeight = circle.Radius;
                break;

            default:
                throw new NotSupportedException(
                    $"A sprite collision volume of type '{shape?.Type}' cannot be placed in the world.");
        }
    }

    /// <summary>
    /// Profile of a collision volume: the profile it names, the reserved Trigger when it names none or names one the
    /// project does not declare. <see cref="CreateCollisionBody"/> warns about the second case.
    /// </summary>
    public static int ResolveProfileId(Collision2d collision2d)
    {
        TryResolveProfileId(collision2d, out int profileId);
        return profileId;
    }

    /// <summary>False when the volume names an unknown profile; <paramref name="profileId"/> is then the Trigger profile.</summary>
    private static bool TryResolveProfileId(Collision2d collision2d, out int profileId)
    {
        profileId = CollisionProfileIds.Trigger;

        if (string.IsNullOrEmpty(collision2d.ProfileName))
        {
            return true;
        }

        if (GameSettings.PhysicsEngineSettings.CollisionProfiles.TryGetProfileId(collision2d.ProfileName, out int namedProfileId))
        {
            profileId = namedProfileId;
            return true;
        }

        return false;
    }

    /// <summary>Debug color of a collision volume: the color of <see cref="ResolveProfileId"/>.</summary>
    public static Color GetDebugColor(Collision2d collision2d)
    {
        return GetProfileDebugColor(ResolveProfileId(collision2d));
    }

    private static Color GetProfileDebugColor(int profileId)
    {
        return GameSettings.PhysicsEngineSettings.CollisionProfiles.GetProfile(profileId).DebugColor ?? Color.Green;
    }
}
