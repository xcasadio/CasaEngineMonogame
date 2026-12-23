using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>How the slope of the current walk mesh triangle shortens a character step.</summary>
public enum WalkMeshSlopeMode
{
    /// <summary>The slope changes nothing.</summary>
    None,

    /// <summary>The step length is multiplied by |n_up| / |n|, <c>n</c> being the normal of the triangle.</summary>
    Uniform,

    /// <summary>
    /// Each horizontal component <c>k</c> of the step is multiplied by |n_up| / sqrt(n_k^2 + n_up^2).
    /// </summary>
    PerAxis,
}

public sealed class CharacterControllerSettings
{
    private string _resolvedProfileName;
    private uint _sweepChannelMask;

    public CharacterControllerSettings()
    {
    }

    public CharacterControllerSettings(CharacterControllerSettings other)
    {
        ArgumentNullException.ThrowIfNull(other);

        Radius = other.Radius;
        Height = other.Height;
        SkinWidth = other.SkinWidth;
        MaxHorizontalSpeed = other.MaxHorizontalSpeed;
        Acceleration = other.Acceleration;
        Deceleration = other.Deceleration;
        Gravity = other.Gravity;
        JumpSpeed = other.JumpSpeed;
        CoyoteTimeSeconds = other.CoyoteTimeSeconds;
        JumpBufferSeconds = other.JumpBufferSeconds;
        DashSpeed = other.DashSpeed;
        DashDurationSeconds = other.DashDurationSeconds;
        DashCooldownSeconds = other.DashCooldownSeconds;
        MaxSlopeAngle = other.MaxSlopeAngle;
        GroundSnapDistance = other.GroundSnapDistance;
        StepHeight = other.StepHeight;
        ProfileName = other.ProfileName;
        HitTriggers = other.HitTriggers;
        WalkabilityMask = other.WalkabilityMask;
        MaxFallSpeed = other.MaxFallSpeed;
        MinMoveDistance = other.MinMoveDistance;
        GroundOffset = other.GroundOffset;
        SlopeMode = other.SlopeMode;
        ProbeAngle = other.ProbeAngle;
        DeflectStep = other.DeflectStep;
        MaxPasses = other.MaxPasses;
        ObstacleContactStops = other.ObstacleContactStops;
        FrontWallDeflects = other.FrontWallDeflects;
        OrientToHeading = other.OrientToHeading;
        InputHeadingOffset = other.InputHeadingOffset;
        RaisesPushOnContact = other.RaisesPushOnContact;
        RaisesSegmentEvents = other.RaisesSegmentEvents;
        FieldMoveMode = other.FieldMoveMode;
        FieldGroundSelection = other.FieldGroundSelection;
        RaisesRegionEvents = other.RaisesRegionEvents;
        MaxFlyingSpeed = other.MaxFlyingSpeed;
        FlyingAcceleration = other.FlyingAcceleration;
        FlyingDeceleration = other.FlyingDeceleration;
        FlyingDashExitSpeed = other.FlyingDashExitSpeed;
    }

    public float Radius { get; set; } = 0.35f;

    public float Height { get; set; } = 1.8f;

    public float SkinWidth { get; set; } = 0.03f;

    public float MaxHorizontalSpeed { get; set; } = 5f;

    public float Acceleration { get; set; } = 30f;

    public float Deceleration { get; set; } = 35f;

    public float Gravity { get; set; } = 9.81f;

    public float JumpSpeed { get; set; } = 5f;

    public float CoyoteTimeSeconds { get; set; }

    public float JumpBufferSeconds { get; set; }

    public float DashSpeed { get; set; }

    public float DashDurationSeconds { get; set; }

    public float DashCooldownSeconds { get; set; }

    public float MaxSlopeAngle { get; set; } = 45f;

    public float GroundSnapDistance { get; set; } = 0.15f;

    public float StepHeight { get; set; }

    /// Collision profile of the character. Its blocked channels drive the ground and step sweeps.
    public string ProfileName { get; set; } = CollisionProfileNames.Pawn;

    public bool HitTriggers { get; set; }

    /// <summary>
    /// Opaque walkability mask a field-backed ground probe is queried with (see
    /// <see cref="ICollisionField"/>). Default 0 blocks nothing, matching the Alundra field's
    /// polarity where a class bit set in the mask is what makes a cell non-walkable.
    /// </summary>
    public uint WalkabilityMask { get; set; }

    /// <summary>Terminal fall speed. Zero (the default) leaves the fall unbounded.</summary>
    public float MaxFallSpeed { get; set; }

    /// <summary>
    /// A requested displacement this long or shorter (same unit as the position) is dropped instead of
    /// applied. The default, 0.001, keeps the historical behaviour. A controller whose owner needs
    /// every step applied, however small (a script-driven body stepping by one fixed-point unit), sets
    /// it to 0: a zero displacement is still dropped.
    /// </summary>
    public float MinMoveDistance { get; set; } = 0.001f;

    /// <summary>How the controller moves against the collision field of its world (ADR-0168, ADR-0283). Serialized as <c>field_move_mode</c>.</summary>
    public CharacterFieldMoveMode FieldMoveMode { get; set; } = CharacterFieldMoveMode.Footprint;

    /// <summary>
    /// <see cref="CharacterFieldMoveMode.Footprint"/> mode on a triangle field only: which floor of stacked floors the corners
    /// of the footprint take (ADR-0326). Default <see cref="CharacterFieldGroundSelection.AtOrBelowProbe"/>, the behaviour of
    /// before. Serialized as <c>field_ground_selection</c>, omitted at its default.
    /// </summary>
    public CharacterFieldGroundSelection FieldGroundSelection { get; set; } = CharacterFieldGroundSelection.AtOrBelowProbe;

    /// <summary>
    /// Heading mode only (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>): distance, along the up axis, between the plane under the character's center and the root of its
    /// entity. Default 0: the root rests on the plane.
    /// </summary>
    public float GroundOffset { get; set; }

    /// <summary>Heading mode only (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>): how the slope of the current triangle shortens a step. Default <see cref="WalkMeshSlopeMode.None"/>.</summary>
    public WalkMeshSlopeMode SlopeMode { get; set; } = WalkMeshSlopeMode.None;

    /// <summary>
    /// Heading mode only (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>): angle, in radians, between the heading and each of the left and right wall probes. Default 45 degrees.
    /// </summary>
    public float ProbeAngle { get; set; } = MathF.PI / 4f;

    /// <summary>Heading mode only (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>): angle, in radians, the heading turns by at each deflection pass. Default 11.25 degrees.</summary>
    public float DeflectStep { get; set; } = MathF.PI / 16f;

    /// <summary>Heading mode only (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>): number of deflection passes tried before a step is refused. Default 16.</summary>
    public int MaxPasses { get; set; } = 16;

    /// <summary>Heading mode only (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>): when true, a step that touches an obstacle is refused instead of deflected. Default false.</summary>
    public bool ObstacleContactStops { get; set; }

    /// <summary>Heading mode only (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>): when true, a wall or an obstacle straight ahead turns the heading. Default true.</summary>
    public bool FrontWallDeflects { get; set; } = true;

    /// <summary>
    /// Heading mode only (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>): when true, the controller writes the entity orientation from the heading (a clockwise rotation of the
    /// heading angle around the up axis, the first horizontal axis being heading 0). Default false.
    /// </summary>
    public bool OrientToHeading { get; set; }

    /// <summary>
    /// Heading mode only (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>): angle, in radians, added to the heading drawn from a move intent that comes from the player
    /// (<see cref="MoveIntentSource.Player"/>), for example to line the input up with a camera. An intent from any other source is
    /// not turned. Default 0.
    /// </summary>
    public float InputHeadingOffset { get; set; }

    /// <summary>
    /// Heading mode only (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>): when true, the controller raises <see cref="SolidCylinderComponent.Pushed"/> on every solid it touched
    /// during a step, once per step, after the move was tried. Default false.
    /// </summary>
    public bool RaisesPushOnContact { get; set; }

    /// <summary>
    /// Heading mode only (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>): when true, the trigger segments of the world (<see cref="Scene.World.World.SegmentTriggers"/>) are
    /// evaluated against this character after each step and raise their events for it. Default false.
    /// </summary>
    public bool RaisesSegmentEvents { get; set; }

    /// <summary>
    /// When true, the ground regions of the world (<see cref="Scene.World.World.GroundRegions"/>) are evaluated against the
    /// position of the root of this character after each step and raise their enter, inside and exit events for it, whatever the
    /// collision field of the world. Default false.
    /// </summary>
    public bool RaisesRegionEvents { get; set; }

    /// <summary>Flying mode only (<see cref="CharacterMovementMode.Flying"/>): maximum speed, in any direction, in units per second.</summary>
    public float MaxFlyingSpeed { get; set; } = 5f;

    /// <summary>Flying mode only: how fast the velocity reaches the one the move intent asks for, in units per second squared.</summary>
    public float FlyingAcceleration { get; set; } = 30f;

    /// <summary>Flying mode only: how fast the character brakes without a move intent, in units per second squared.</summary>
    public float FlyingDeceleration { get; set; } = 35f;

    /// <summary>
    /// Flying mode only: the highest speed the character keeps when a dash ends or is cancelled, in units per second. Default 0:
    /// it stops.
    /// </summary>
    public float FlyingDashExitSpeed { get; set; }

    /// <summary>
    /// Channels the character sweeps against: what its own collision profile blocks.
    /// Resolved once per profile name, never looked up again while the name does not change.
    /// </summary>
    public uint GetSweepChannelMask()
    {
        if (!ReferenceEquals(_resolvedProfileName, ProfileName))
        {
            _sweepChannelMask = GameSettings.PhysicsEngineSettings.CollisionProfiles.GetResolved(ProfileName).BlockMask;
            _resolvedProfileName = ProfileName;
        }

        return _sweepChannelMask;
    }

    public CharacterControllerSettings Clone()
    {
        return new CharacterControllerSettings(this);
    }

    public void Load(JObject element)
    {
        ArgumentNullException.ThrowIfNull(element);

        Radius = ReadSingle(element, "radius", Radius);
        Height = ReadSingle(element, "height", Height);
        SkinWidth = ReadSingle(element, "skin_width", SkinWidth);
        MaxHorizontalSpeed = ReadSingle(element, "max_horizontal_speed", MaxHorizontalSpeed);
        Acceleration = ReadSingle(element, "acceleration", Acceleration);
        Deceleration = ReadSingle(element, "deceleration", Deceleration);
        Gravity = ReadSingle(element, "gravity", Gravity);
        JumpSpeed = ReadSingle(element, "jump_speed", JumpSpeed);
        CoyoteTimeSeconds = ReadSingle(element, "coyote_time_seconds", CoyoteTimeSeconds);
        JumpBufferSeconds = ReadSingle(element, "jump_buffer_seconds", JumpBufferSeconds);
        DashSpeed = ReadSingle(element, "dash_speed", DashSpeed);
        DashDurationSeconds = ReadSingle(element, "dash_duration_seconds", DashDurationSeconds);
        DashCooldownSeconds = ReadSingle(element, "dash_cooldown_seconds", DashCooldownSeconds);
        MaxSlopeAngle = ReadSingle(element, "max_slope_angle", MaxSlopeAngle);
        GroundSnapDistance = ReadSingle(element, "ground_snap_distance", GroundSnapDistance);
        StepHeight = ReadSingle(element, "step_height", StepHeight);
        ProfileName = element["collision_profile"]?.Value<string>() ?? ProfileName;
        HitTriggers = ReadBoolean(element, "hit_triggers", HitTriggers);
        WalkabilityMask = ReadUInt32(element, "walkability_mask", WalkabilityMask);
        MaxFallSpeed = ReadSingle(element, "max_fall_speed", MaxFallSpeed);
        MinMoveDistance = ReadSingle(element, "min_move_distance", MinMoveDistance);
        GroundOffset = ReadSingle(element, "ground_offset", GroundOffset);
        SlopeMode = element["slope_mode"]?.Value<string>() is { } slopeMode
            ? Enum.Parse<WalkMeshSlopeMode>(slopeMode, ignoreCase: true)
            : SlopeMode;
        ProbeAngle = ReadSingle(element, "probe_angle", ProbeAngle);
        DeflectStep = ReadSingle(element, "deflect_step", DeflectStep);
        MaxPasses = element["max_passes"]?.Value<int>() ?? MaxPasses;
        ObstacleContactStops = ReadBoolean(element, "obstacle_contact_stops", ObstacleContactStops);
        FrontWallDeflects = ReadBoolean(element, "front_wall_deflects", FrontWallDeflects);
        OrientToHeading = ReadBoolean(element, "orient_to_heading", OrientToHeading);
        InputHeadingOffset = ReadSingle(element, "input_heading_offset", InputHeadingOffset);
        RaisesPushOnContact = ReadBoolean(element, "raises_push_on_contact", RaisesPushOnContact);
        RaisesSegmentEvents = ReadBoolean(element, "raises_segment_events", RaisesSegmentEvents);
        FieldMoveMode = ReadFieldMoveMode(element, "field_move_mode", FieldMoveMode);
        FieldGroundSelection = ReadFieldGroundSelection(element, "field_ground_selection", FieldGroundSelection);
        RaisesRegionEvents = ReadBoolean(element, "raises_region_events", RaisesRegionEvents);
        MaxFlyingSpeed = ReadSingle(element, "max_flying_speed", MaxFlyingSpeed);
        FlyingAcceleration = ReadSingle(element, "flying_acceleration", FlyingAcceleration);
        FlyingDeceleration = ReadSingle(element, "flying_deceleration", FlyingDeceleration);
        FlyingDashExitSpeed = ReadSingle(element, "flying_dash_exit_speed", FlyingDashExitSpeed);

        Validate();
    }

    public void Validate()
    {
        if (Radius <= 0f)
        {
            throw new InvalidOperationException("Character controller radius must be greater than zero.");
        }

        if (Height < Radius * 2f)
        {
            throw new InvalidOperationException("Character controller height must be at least twice the radius.");
        }

        if (SkinWidth < 0f || SkinWidth >= Radius)
        {
            throw new InvalidOperationException("Character controller skin width must be positive and smaller than the radius.");
        }

        if (MaxHorizontalSpeed < 0f)
        {
            throw new InvalidOperationException("Character controller max horizontal speed cannot be negative.");
        }

        if (Acceleration < 0f || Deceleration < 0f)
        {
            throw new InvalidOperationException("Character controller acceleration values cannot be negative.");
        }

        if (Gravity < 0f || JumpSpeed < 0f)
        {
            throw new InvalidOperationException("Character controller gravity and jump speed cannot be negative.");
        }

        if (CoyoteTimeSeconds < 0f || JumpBufferSeconds < 0f)
        {
            throw new InvalidOperationException("Character controller jump assist timings cannot be negative.");
        }

        if (DashSpeed < 0f || DashDurationSeconds < 0f || DashCooldownSeconds < 0f)
        {
            throw new InvalidOperationException("Character controller dash settings cannot be negative.");
        }

        if (MaxSlopeAngle < 0f || MaxSlopeAngle >= 90f)
        {
            throw new InvalidOperationException("Character controller max slope angle must be in [0, 90).");
        }

        if (GroundSnapDistance < 0f)
        {
            throw new InvalidOperationException("Character controller ground snap distance cannot be negative.");
        }

        if (StepHeight < 0f)
        {
            throw new InvalidOperationException("Character controller step height cannot be negative.");
        }

        if (string.IsNullOrEmpty(ProfileName))
        {
            throw new InvalidOperationException("Character controller collision profile name cannot be empty.");
        }

        if (MaxFallSpeed < 0f)
        {
            throw new InvalidOperationException("Character controller max fall speed cannot be negative.");
        }

        if (MinMoveDistance < 0f)
        {
            throw new InvalidOperationException("Character controller min move distance cannot be negative.");
        }

        if (ProbeAngle < 0f || DeflectStep < 0f)
        {
            throw new InvalidOperationException("Character controller probe angle and deflect step cannot be negative.");
        }

        if (MaxPasses < 1)
        {
            throw new InvalidOperationException("Character controller max passes must be at least 1.");
        }

        if (!IsFiniteAndNotNegative(MaxFlyingSpeed)
            || !IsFiniteAndNotNegative(FlyingAcceleration)
            || !IsFiniteAndNotNegative(FlyingDeceleration)
            || !IsFiniteAndNotNegative(FlyingDashExitSpeed))
        {
            throw new InvalidOperationException("Character controller flying speeds and accelerations must be finite and cannot be negative.");
        }

        // Explicit members, not Enum.IsDefined, for both enumerations: Validate runs at every step, and Enum.IsDefined
        // allocates on its first call after each GC (240 bytes measured on .NET 9).
        if (FieldMoveMode != CharacterFieldMoveMode.Footprint
            && FieldMoveMode != CharacterFieldMoveMode.TriangleMover
            && FieldMoveMode != CharacterFieldMoveMode.HeadingDeflect)
        {
            throw new InvalidOperationException($"Character controller field move mode {(int)FieldMoveMode} is unknown.");
        }

        if (FieldGroundSelection != CharacterFieldGroundSelection.AtOrBelowProbe
            && FieldGroundSelection != CharacterFieldGroundSelection.NearestToFoot)
        {
            throw new InvalidOperationException($"Character controller field ground selection {(int)FieldGroundSelection} is unknown.");
        }
    }

    private static bool IsFiniteAndNotNegative(float value) => float.IsFinite(value) && value >= 0f;

    /// <summary>Reads a movement mode by its name, case ignored; a number or an unknown name is refused, like the field move mode.</summary>
    internal static CharacterMovementMode ReadMovementMode(JObject element, string propertyName, CharacterMovementMode defaultValue)
    {
        var value = element[propertyName]?.Value<string>();

        if (value == null)
        {
            return defaultValue;
        }

        if (!Enum.TryParse<CharacterMovementMode>(value, ignoreCase: true, out var mode) || !Enum.IsDefined(mode) || int.TryParse(value, out _))
        {
            throw new InvalidOperationException($"Character controller movement mode '{value}' is unknown.");
        }

        return mode;
    }

    private static CharacterFieldGroundSelection ReadFieldGroundSelection(JObject element, string propertyName, CharacterFieldGroundSelection defaultValue)
    {
        var value = element[propertyName]?.Value<string>();

        if (value == null)
        {
            return defaultValue;
        }

        if (!Enum.TryParse<CharacterFieldGroundSelection>(value, ignoreCase: true, out var selection) || !Enum.IsDefined(selection) || int.TryParse(value, out _))
        {
            throw new InvalidOperationException($"Character controller field ground selection '{value}' is unknown.");
        }

        return selection;
    }

    private static CharacterFieldMoveMode ReadFieldMoveMode(JObject element, string propertyName, CharacterFieldMoveMode defaultValue)
    {
        var value = element[propertyName]?.Value<string>();

        if (value == null)
        {
            return defaultValue;
        }

        if (!Enum.TryParse<CharacterFieldMoveMode>(value, ignoreCase: true, out var mode) || !Enum.IsDefined(mode) || int.TryParse(value, out _))
        {
            throw new InvalidOperationException($"Character controller field move mode '{value}' is unknown.");
        }

        return mode;
    }

    private static float ReadSingle(JObject element, string propertyName, float defaultValue)
    {
        return element[propertyName]?.Value<float>() ?? defaultValue;
    }

    private static uint ReadUInt32(JObject element, string propertyName, uint defaultValue)
    {
        return element[propertyName]?.Value<uint>() ?? defaultValue;
    }

    private static bool ReadBoolean(JObject element, string propertyName, bool defaultValue)
    {
        return element[propertyName]?.Value<bool>() ?? defaultValue;
    }
}