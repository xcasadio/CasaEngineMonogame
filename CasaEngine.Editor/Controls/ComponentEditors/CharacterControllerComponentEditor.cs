using System;
using CasaEngine.Editor.History;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Scene.Entities.Components;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The Inspector of a character controller: its two modes and every setting of <see cref="CharacterControllerSettings"/>, by theme.
/// A setting is written on a copy of the settings, which is validated before it replaces them, so the component never holds a value
/// that a saved world could not load. Every write goes through the editor history.
/// </summary>
public sealed class CharacterControllerComponentEditor : ComponentEditorBase
{
    private static readonly CharacterControllerSettings Defaults = new();
    private static readonly InspectorPropertyMetadata Small = new() { Step = 0.01 };
    private static readonly InspectorPropertyMetadata Medium = new() { Step = 0.1 };
    private static readonly InspectorPropertyMetadata Large = new() { Step = 1 };

    private CharacterControllerComponent Controller => (CharacterControllerComponent)Component;

    public CharacterControllerComponentEditor(MGWindow window, CharacterControllerComponent component)
        : base(window, component)
    {
    }

    protected override void BuildInspector(InspectorBuilder builder)
    {
        AddMovement(builder.Category("Movement"));
        AddFlying(builder.Category("Flying"));
        AddDash(builder.Category("Dash"));
        AddCollision(builder.Category("Collision"));
        AddField(builder.Category("Field", "Collision Field"));
        AddGenericSection(builder, Controller, "Properties");
    }

    private void AddMovement(InspectorNodeBuilder category)
    {
        category.Property(
            nameof(CharacterControllerComponent.MovementMode),
            CreateProperty("Movement Mode", () => Controller.MovementMode, Controller.SetMovementMode).WithDefaultValue(CharacterMovementMode.Walking),
            "Movement Mode",
            "Walking: on the ground, with gravity. Flying: in three dimensions, without gravity nor ground.");
        category.Property(
            nameof(CharacterControllerComponent.ControlMode),
            CreateProperty("Control Mode", () => Controller.ControlMode, Controller.SetControlMode).WithDefaultValue(CharacterControlMode.Player),
            "Control Mode",
            "The source that may command the character.");
        Add(category, nameof(CharacterControllerSettings.MaxHorizontalSpeed), "Max Speed", s => s.MaxHorizontalSpeed, (s, v) => s.MaxHorizontalSpeed = v, Medium, "Units per second.");
        Add(category, nameof(CharacterControllerSettings.Acceleration), "Acceleration", s => s.Acceleration, (s, v) => s.Acceleration = v, Large, "Units per second squared.");
        Add(category, nameof(CharacterControllerSettings.Deceleration), "Deceleration", s => s.Deceleration, (s, v) => s.Deceleration = v, Large, "Units per second squared, without intent.");
        Add(category, nameof(CharacterControllerSettings.Gravity), "Gravity", s => s.Gravity, (s, v) => s.Gravity = v, Medium, "Units per second squared.");
        Add(category, nameof(CharacterControllerSettings.MaxFallSpeed), "Max Fall Speed", s => s.MaxFallSpeed, (s, v) => s.MaxFallSpeed = v, Medium, "Units per second. Zero: no limit.");
        Add(category, nameof(CharacterControllerSettings.JumpSpeed), "Jump Speed", s => s.JumpSpeed, (s, v) => s.JumpSpeed = v, Medium, "Units per second.");
        Add(category, nameof(CharacterControllerSettings.CoyoteTimeSeconds), "Coyote Time", s => s.CoyoteTimeSeconds, (s, v) => s.CoyoteTimeSeconds = v, Small, "Seconds during which a jump is still accepted after leaving the ground.");
        Add(category, nameof(CharacterControllerSettings.JumpBufferSeconds), "Jump Buffer", s => s.JumpBufferSeconds, (s, v) => s.JumpBufferSeconds = v, Small, "Seconds during which a jump asked before landing is remembered.");
        Add(category, nameof(CharacterControllerSettings.MaxSlopeAngle), "Max Slope Angle", s => s.MaxSlopeAngle, (s, v) => s.MaxSlopeAngle = v, Large, "Degrees, from 0 to less than 90.");
        Add(category, nameof(CharacterControllerSettings.GroundSnapDistance), "Ground Snap", s => s.GroundSnapDistance, (s, v) => s.GroundSnapDistance = v, Small, "Largest distance at which the character is put back on the ground.");
        Add(category, nameof(CharacterControllerSettings.StepHeight), "Step Height", s => s.StepHeight, (s, v) => s.StepHeight = v, Small, "Highest step climbed. Zero: none.");
        Add(category, nameof(CharacterControllerSettings.MinMoveDistance), "Min Move", s => s.MinMoveDistance, (s, v) => s.MinMoveDistance = v, Small, "A shorter displacement is dropped.");
    }

    private void AddFlying(InspectorNodeBuilder category)
    {
        Add(category, nameof(CharacterControllerSettings.MaxFlyingSpeed), "Max Speed", s => s.MaxFlyingSpeed, (s, v) => s.MaxFlyingSpeed = v, Medium, "Units per second, in any direction.");
        Add(category, nameof(CharacterControllerSettings.FlyingAcceleration), "Acceleration", s => s.FlyingAcceleration, (s, v) => s.FlyingAcceleration = v, Large, "Units per second squared.");
        Add(category, nameof(CharacterControllerSettings.FlyingDeceleration), "Deceleration", s => s.FlyingDeceleration, (s, v) => s.FlyingDeceleration = v, Large, "Units per second squared, without intent.");
        Add(category, nameof(CharacterControllerSettings.FlyingDashExitSpeed), "Dash Exit Speed", s => s.FlyingDashExitSpeed, (s, v) => s.FlyingDashExitSpeed = v, Medium, "Highest speed kept when a dash ends in flight. Zero: the character stops.");
    }

    private void AddDash(InspectorNodeBuilder category)
    {
        Add(category, nameof(CharacterControllerSettings.DashSpeed), "Dash Speed", s => s.DashSpeed, (s, v) => s.DashSpeed = v, Medium, "Units per second. Zero disables the dash.");
        Add(category, nameof(CharacterControllerSettings.DashDurationSeconds), "Dash Duration", s => s.DashDurationSeconds, (s, v) => s.DashDurationSeconds = v, Small, "Seconds. Zero disables the dash.");
        Add(category, nameof(CharacterControllerSettings.DashCooldownSeconds), "Dash Cooldown", s => s.DashCooldownSeconds, (s, v) => s.DashCooldownSeconds = v, Small, "Seconds between the end of a dash and the next one.");
    }

    private void AddCollision(InspectorNodeBuilder category)
    {
        Add(category, nameof(CharacterControllerSettings.Radius), "Radius", s => s.Radius, (s, v) => s.Radius = v, Small, "Radius of the capsule.");
        Add(category, nameof(CharacterControllerSettings.Height), "Height", s => s.Height, (s, v) => s.Height = v, Small, "Height of the capsule, at least twice the radius.");
        Add(category, nameof(CharacterControllerSettings.SkinWidth), "Skin Width", s => s.SkinWidth, (s, v) => s.SkinWidth = v, Small, "Contact margin, less than the radius.");
        Add(category, nameof(CharacterControllerSettings.ProfileName), "Profile", s => s.ProfileName ?? string.Empty, (s, v) => s.ProfileName = v, null, "Name of a collision profile of the project: what it blocks stops the character.");
        Add(category, nameof(CharacterControllerSettings.HitTriggers), "Hit Triggers", s => s.HitTriggers, (s, v) => s.HitTriggers = v, null, "Triggers stop the character too.");
    }

    private void AddField(InspectorNodeBuilder category)
    {
        Add(category, nameof(CharacterControllerSettings.FieldMoveMode), "Field Move Mode", s => s.FieldMoveMode, (s, v) => s.FieldMoveMode = v, null, "How the character walks on the collision field of the world.");
        Add(category, nameof(CharacterControllerSettings.FieldGroundSelection), "Ground Selection", s => s.FieldGroundSelection, (s, v) => s.FieldGroundSelection = v, null, "Footprint mode: the floor chosen among several.");
        Add(category, nameof(CharacterControllerSettings.WalkabilityMask), "Walkability Mask", s => s.WalkabilityMask, (s, v) => s.WalkabilityMask = v, null, "The classes of cells that are not walkable, as bits.");
        Add(category, nameof(CharacterControllerSettings.RaisesRegionEvents), "Region Events", s => s.RaisesRegionEvents, (s, v) => s.RaisesRegionEvents = v, null, "The ground regions of the world see this character, in any mode.");

        var heading = category.Group("Heading", "Heading Mode");
        Add(heading, nameof(CharacterControllerSettings.GroundOffset), "Ground Offset", s => s.GroundOffset, (s, v) => s.GroundOffset = v, Small, "Distance between the ground and the root.");
        Add(heading, nameof(CharacterControllerSettings.SlopeMode), "Slope Mode", s => s.SlopeMode, (s, v) => s.SlopeMode = v, null, "How a slope shortens a step.");
        Add(heading, nameof(CharacterControllerSettings.ProbeAngle), "Probe Angle", s => s.ProbeAngle, (s, v) => s.ProbeAngle = v, Small, "Radians.");
        Add(heading, nameof(CharacterControllerSettings.DeflectStep), "Deflect Step", s => s.DeflectStep, (s, v) => s.DeflectStep = v, Small, "Radians.");
        Add(heading, nameof(CharacterControllerSettings.MaxPasses), "Max Passes", s => s.MaxPasses, (s, v) => s.MaxPasses = v, null, "At least 1.");
        Add(heading, nameof(CharacterControllerSettings.ObstacleContactStops), "Obstacle Stops", s => s.ObstacleContactStops, (s, v) => s.ObstacleContactStops = v, null, "An obstacle refuses the step instead of deflecting it.");
        Add(heading, nameof(CharacterControllerSettings.FrontWallDeflects), "Wall Deflects", s => s.FrontWallDeflects, (s, v) => s.FrontWallDeflects = v, null, "A wall straight ahead turns the heading.");
        Add(heading, nameof(CharacterControllerSettings.OrientToHeading), "Orient To Heading", s => s.OrientToHeading, (s, v) => s.OrientToHeading = v, null, "The entity turns to its heading.");
        Add(heading, nameof(CharacterControllerSettings.InputHeadingOffset), "Input Offset", s => s.InputHeadingOffset, (s, v) => s.InputHeadingOffset = v, Small, "Radians added to the heading of a player intent.");
        Add(heading, nameof(CharacterControllerSettings.RaisesPushOnContact), "Push Events", s => s.RaisesPushOnContact, (s, v) => s.RaisesPushOnContact = v, null, "The solids touched in a step receive a push event.");
        Add(heading, nameof(CharacterControllerSettings.RaisesSegmentEvents), "Segment Events", s => s.RaisesSegmentEvents, (s, v) => s.RaisesSegmentEvents = v, null, "The trigger segments of the world see this character.");
    }

    // The node has the name of the property. A refused value leaves the component as it was and its reason under the row.
    private void Add<T>(
        InspectorNodeBuilder parent,
        string name,
        string displayName,
        Func<CharacterControllerSettings, T> read,
        Action<CharacterControllerSettings, T> write,
        InspectorPropertyMetadata metadata = null,
        string toolTip = null)
    {
        string description = BuildComponentCommandDescription(name);
        string error = null;
        parent.Property(
            name,
            new InspectorProperty<T>(
                    () => read(Controller.Settings),
                    value =>
                    {
                        if (EditorHistoryService.Current.RefuseWhileSuspended(description))
                        {
                            return false;
                        }

                        error = Validate(value);
                        if (error != null)
                        {
                            return false;
                        }

                        ApplyValueChange(description, () => read(Controller.Settings), Assign, value);
                        return true;
                    })
                .WithDefaultValue(read(Defaults))
                .WithMetadata(metadata ?? InspectorPropertyMetadata.None)
                .WithErrorMessage(() => error),
            displayName,
            toolTip);

        CharacterControllerSettings With(T value)
        {
            var settings = Controller.Settings.Clone();
            write(settings, value);
            return settings;
        }

        string Validate(T value)
        {
            if (value is float number && !float.IsFinite(number))
            {
                return $"{name} must be a finite number.";
            }

            // Checked by the controller only at its first sweep: an unknown name would stop the game there.
            if (name == nameof(CharacterControllerSettings.ProfileName)
                && !string.IsNullOrWhiteSpace(value as string)
                && !GameSettings.PhysicsEngineSettings.CollisionProfiles.TryGetProfileId((string)(object)value, out _))
            {
                return $"Unknown collision profile '{value}'.";
            }

            try
            {
                With(value).Validate();
                return null;
            }
            catch (InvalidOperationException exception)
            {
                return exception.Message;
            }
        }

        void Assign(T value)
        {
            Controller.Settings = With(value);
            error = null;
        }
    }
}
