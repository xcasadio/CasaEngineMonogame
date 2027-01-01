using System.ComponentModel;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Keeps an entity at a place of the picture of the perspective camera of its entity by shifting the picture, so the camera does not
/// move (ADR-0609): for a 3D scene set on a large painted backdrop, whose picture scrolls. <see cref="PerspectiveCameraComponent.PictureOffset"/>
/// says where the target is kept, (0, 0) being the middle, and is never written. To move the camera itself in 2D, use
/// <see cref="Follow2dCameraComponent"/>.
/// <para/>
/// The shift is derived each time the projection is read, from the view of the camera and the place of the target, drawn places
/// inside a render scope; the shakes of the camera are left out. When the followed point cannot be computed (no target, or a target
/// behind the camera), the picture stays on the last point <see cref="Update"/> kept.
/// </summary>
/// <remarks>Nothing is allocated by an update or a read.</remarks>
[DisplayName("Follow Camera (picture)")]
public class PictureFollowCameraComponent : EntityComponent, IPictureShift
{
    // Under this depth a point is at the camera or behind it.
    private const float MinimumDepth = 1e-6f;

    private string _targetEntityName = string.Empty;
    private Vector3 _targetOffset;
    private Vector2 _boundsMin = new(-2f, -0.5f);
    private Vector2 _boundsMax = new(2f, 0.5f);

    private Entity _givenTarget;
    private Entity _namedTarget;

    // The last update of the world this component had its search in: a read does not search again before the next one.
    private int _searchedUpdate = -1;
    private bool _missingTargetReported;

    // The last followed point, in picture heights from the axis of the camera, before the bounds.
    private Vector2 _lastPoint;
    private bool _hasLastPoint;

    /// <summary>Name of the entity of the world to follow. Used when no <see cref="Target"/> is given by code.</summary>
    [SerializedProperty("target_entity_name")]
    public string TargetEntityName
    {
        get => _targetEntityName;
        set
        {
            _targetEntityName = value ?? string.Empty;
            _searchedUpdate = -1;
            _missingTargetReported = false;
        }
    }

    /// <summary>Added to the position of the target, in world units and axes: a target that turns does not turn it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    [SerializedProperty("target_offset")]
    public Vector3 TargetOffset
    {
        get => _targetOffset;
        set
        {
            if (!IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The offset of the target must be finite.");
            }

            _targetOffset = value;
        }
    }

    /// <summary>True to keep the picture inside <see cref="BoundsMin"/> and <see cref="BoundsMax"/>.</summary>
    [SerializedProperty("has_bounds")]
    public bool HasBounds { get; set; }

    /// <summary>
    /// The top left corner of the backdrop, measured from the axis of the camera in heights of the picture, y down, so that it holds
    /// for every size and shape of window: a backdrop two screens high goes from -1 to 1. A height is the one of the field of view
    /// of the camera, before <see cref="PerspectiveCameraComponent.PictureScale"/>.
    /// </summary>
    /// <remarks>
    /// On an axis where the window shows more than the bounds, or where the maximum is not above the minimum, the picture is centred
    /// between them.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    [SerializedProperty("bounds_min")]
    public Vector2 BoundsMin
    {
        get => _boundsMin;
        set => _boundsMin = CheckBound(value);
    }

    /// <summary>The bottom right corner of the backdrop, as <see cref="BoundsMin"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    [SerializedProperty("bounds_max")]
    public Vector2 BoundsMax
    {
        get => _boundsMax;
        set => _boundsMax = CheckBound(value);
    }

    /// <summary>
    /// The followed entity: the one given by code while it lives, else the one named <see cref="TargetEntityName"/>, else null.
    /// Setting it frames the new entity at once; null gives the hand back to the name. Not saved, not cloned.
    /// </summary>
    [Browsable(false)]
    public Entity Target
    {
        get => ResolveTarget(isUpdate: false);
        set => _givenTarget = value;
    }

    /// <summary>
    /// The whole offset the picture is shown with, <see cref="PerspectiveCameraComponent.PictureOffset"/> included; zero without a
    /// perspective camera.
    /// </summary>
    public Vector2 CurrentOffset => FindCamera()?.ShownPictureOffset ?? Vector2.Zero;

    public PictureFollowCameraComponent()
    {
    }

    // A clone finds its own target: the entity found or given belongs to the world of the original.
    public PictureFollowCameraComponent(PictureFollowCameraComponent other) : base(other)
    {
        _targetEntityName = other._targetEntityName;
        _targetOffset = other._targetOffset;
        HasBounds = other.HasBounds;
        _boundsMin = other._boundsMin;
        _boundsMax = other._boundsMax;
    }

    public override PictureFollowCameraComponent Clone()
    {
        return new PictureFollowCameraComponent(this);
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);

        if (FindCamera() == null)
        {
            Logs.WriteWarning($"{MessageOwner}: the entity has no perspective camera whose picture could follow.");
        }

        if (HasBounds)
        {
            ReportEmptyAxis("x", _boundsMin.X, _boundsMax.X);
            ReportEmptyAxis("y", _boundsMin.Y, _boundsMax.Y);
        }
    }

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);

        if (_givenTarget is { ToBeRemoved: true })
        {
            _givenTarget = null;
        }

        Entity target = ResolveTarget(isUpdate: true);
        _searchedUpdate = Owner?.World?.UpdateSequence ?? -1;
        if (FindCamera() is { } camera && TryProject(camera, target, _targetOffset, out Vector2 point))
        {
            _lastPoint = point;
            _hasLastPoint = true;
        }
    }

    Vector2 IPictureShift.ShiftPicture(PerspectiveCameraComponent camera, Vector2 pictureOffset)
    {
        Viewport viewport = camera.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0 || !ReferenceEquals(camera, FindCamera()))
        {
            return pictureOffset;
        }

        if (!TryProject(camera, ResolveTarget(isUpdate: false), _targetOffset, out Vector2 point))
        {
            if (!_hasLastPoint)
            {
                return pictureOffset;
            }

            point = _lastPoint;
        }

        // What a height of the picture is worth, in fractions of the width and of the height of the window.
        var window = new Vector2(camera.PictureScale.X / viewport.AspectRatio, camera.PictureScale.Y);

        // The point of the picture in the middle of the window, in heights from the axis of the camera.
        Vector2 centre = point - pictureOffset / window;
        if (HasBounds)
        {
            centre.X = KeepInside(centre.X, 0.5f / window.X, _boundsMin.X, _boundsMax.X);
            centre.Y = KeepInside(centre.Y, 0.5f / window.Y, _boundsMin.Y, _boundsMax.Y);
        }

        return -centre * window;
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        // The marked properties are read after this method: a value that is not finite is refused here, with what it belongs to.
        RefuseNotFinite(element, "target_offset");
        RefuseNotFinite(element, "bounds_min");
        RefuseNotFinite(element, "bounds_max");
    }

    private static float KeepInside(float centre, float halfWindow, float minimum, float maximum)
    {
        float lowest = minimum + halfWindow;
        float highest = maximum - halfWindow;
        return lowest < highest ? Math.Clamp(centre, lowest, highest) : (minimum + maximum) * 0.5f;
    }

    /// <summary>
    /// The place of a target in the picture of the camera without its shakes, in heights of the picture from its axis, y down. False
    /// for no target, or a target that is not in front of the camera.
    /// </summary>
    private static bool TryProject(PerspectiveCameraComponent camera, Entity target, Vector3 offset, out Vector2 point)
    {
        point = default;
        if (target?.RootComponent is not { } root)
        {
            return false;
        }

        Vector3 seen = Vector3.Transform(root.Position + offset, camera.UnshakenViewMatrix);
        float depth = -seen.Z;
        if (!(depth > MinimumDepth))
        {
            return false;
        }

        float height = 2f * depth * MathF.Tan(camera.FieldOfView * 0.5f);
        point = new Vector2(seen.X / height, -seen.Y / height);
        return float.IsFinite(point.X) && float.IsFinite(point.Y);
    }

    private PerspectiveCameraComponent FindCamera() => Owner?.GetComponent<PerspectiveCameraComponent>();

    /// <summary>
    /// The entity to follow. The update searches the world for the name once at most; a read searches only in a world whose update did
    /// not, such as the one open in the editor, which is not updated.
    /// </summary>
    private Entity ResolveTarget(bool isUpdate)
    {
        var world = Owner?.World;
        if (_givenTarget != null && IsInWorld(_givenTarget, world))
        {
            return _givenTarget;
        }

        if (_targetEntityName.Length == 0)
        {
            return null;
        }

        if (_namedTarget != null && IsInWorld(_namedTarget, world) && BearsTheName(_namedTarget))
        {
            return _namedTarget;
        }

        if (world == null || (!isUpdate && _searchedUpdate == world.UpdateSequence))
        {
            return null;
        }

        _namedTarget = null;
        IList<Entity> entities = world.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            if (IsInWorld(entities[index], world) && BearsTheName(entities[index]))
            {
                _namedTarget = entities[index];
                _missingTargetReported = false;
                return _namedTarget;
            }
        }

        if (isUpdate && !_missingTargetReported)
        {
            _missingTargetReported = true;
            Logs.WriteWarning($"{MessageOwner}: no entity named '{_targetEntityName}' in world '{world.Name}'. The picture does not follow anything.");
        }

        return null;
    }

    private bool BearsTheName(Entity entity) => string.Equals(entity.Name, _targetEntityName, StringComparison.Ordinal);

    private static bool IsInWorld(Entity entity, CasaEngine.Framework.Scene.World.World world)
        => !entity.ToBeRemoved
           && (world == null
               || (ReferenceEquals(entity.World, world) && entity.WorldPhase is EntityWorldPhase.Entering or EntityWorldPhase.Entered));

    private string MessageOwner => $"{nameof(PictureFollowCameraComponent)} '{Name}' of entity '{Owner?.Name}'";

    private void ReportEmptyAxis(string axis, float minimum, float maximum)
    {
        if (!(maximum > minimum))
        {
            Logs.WriteWarning($"{MessageOwner}: 'bounds_max' ({axis} {maximum}) is not above 'bounds_min' ({axis} {minimum}). The picture is centred between them on this axis.");
        }
    }

    private static void RefuseNotFinite(JObject element, string key)
    {
        if (element[key] is not JObject node)
        {
            return;
        }

        foreach (KeyValuePair<string, JToken> component in node)
        {
            if (component.Value is { Type: JTokenType.Float } value && !float.IsFinite(value.Value<float>()))
            {
                throw new InvalidDataException(
                    $"The {nameof(PictureFollowCameraComponent)} '{element["name"]}' of entity '{Entity.LoadingEntity}' has a '{key}' whose {component.Key} is not finite: {value}.");
            }
        }
    }

    private static Vector2 CheckBound(Vector2 value)
        => float.IsFinite(value.X) && float.IsFinite(value.Y)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "A bound of the picture must be finite.");

    private static bool IsFinite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
}
