using System;
using System.Collections.Generic;
using CasaEngine.Editor.History;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using MGUI.Core.UI;
using MGUI.Core.UI.Inspector;

namespace CasaEngine.Editor.Controls.ComponentEditors;

/// <summary>
/// The Inspector of a physics component: the simulation and the body definition, then, for a collision component, one group per
/// collision fixture (shape, local pose, profile, tag). Every value is a property written through the editor history.
/// </summary>
public sealed class PhysicsComponentEditor : TransformComponentEditor
{
    private static readonly HashSet<string> PhysicsExcludedPropertyNames = new(TransformExcludedPropertyNames, StringComparer.OrdinalIgnoreCase)
    {
        nameof(PhysicsBaseComponent.PhysicsDefinition),
        nameof(PhysicsBaseComponent.PhysicsType),
        nameof(PhysicsBaseComponent.Velocity),
        nameof(PhysicsBaseComponent.Bodies),
        nameof(CollisionComponent.Fixtures),
    };

    private PhysicsBaseComponent PhysicsComponent => (PhysicsBaseComponent)Component;

    public PhysicsComponentEditor(MGWindow window, PhysicsBaseComponent component)
        : base(window, component)
    {
    }

    protected override void AddAdditionalSections(InspectorBuilder builder)
    {
        AddPhysicsCategory(builder);
        AddFixturesCategory(builder);
        AddGenericSection(builder, PhysicsComponent, "Properties", PhysicsExcludedPropertyNames);
    }

    private void AddPhysicsCategory(InspectorBuilder builder)
    {
        var category = builder.Category("Physics");
        category.Property(
            "SimulatePhysics",
            CreateProperty("Simulate Physics", () => PhysicsComponent.SimulatePhysics, value => PhysicsComponent.SimulatePhysics = value),
            "Simulate Physics");
        category.Property("PhysicsType", CreatePhysicsTypeProperty(), "Physics Type");
        category.Property(
            "Mass",
            CreateProperty("Mass", () => PhysicsComponent.PhysicsDefinition.Mass, value => PhysicsComponent.PhysicsDefinition.Mass = value)
                .WithMetadata(NonNegative(0.1, 0.0)),
            "Mass");
        category.Property(
            "Friction",
            CreateProperty("Friction", () => PhysicsComponent.PhysicsDefinition.Friction, value => PhysicsComponent.PhysicsDefinition.Friction = value)
                .WithMetadata(NonNegative(0.05, 0.0)),
            "Friction");
        category.Property(
            "Restitution",
            CreateProperty("Restitution", () => PhysicsComponent.PhysicsDefinition.Restitution, value => PhysicsComponent.PhysicsDefinition.Restitution = value)
                .WithMetadata(NonNegative(0.05, 0.0)),
            "Restitution");
        // A negative threshold means the body never sleeps.
        category.Property(
            "SleepThreshold",
            CreateProperty("Sleep Threshold", () => PhysicsComponent.PhysicsDefinition.SleepThreshold, value => PhysicsComponent.PhysicsDefinition.SleepThreshold = value)
                .WithMetadata(NonNegative(0.01, -1.0)),
            "Sleep Threshold");
        category.Property(
            "ApplyGravity",
            CreateProperty("Apply Gravity", () => PhysicsComponent.PhysicsDefinition.ApplyGravity, value => PhysicsComponent.PhysicsDefinition.ApplyGravity = value),
            "Apply Gravity");

        // The definition has no debug color until one is picked: the row shows white, and an undo puts "none" back.
        string description = BuildComponentCommandDescription("Debug Color");
        category.Property(
            "DebugColor",
            new InspectorProperty<Color>(
                () => PhysicsComponent.PhysicsDefinition.DebugColor ?? Color.White,
                value =>
                {
                    if (EditorHistoryService.Current.RefuseWhileSuspended(description))
                    {
                        return false;
                    }

                    ApplyValueChange<Color?>(description, () => PhysicsComponent.PhysicsDefinition.DebugColor, nextValue => PhysicsComponent.PhysicsDefinition.DebugColor = nextValue, value);
                    return true;
                }),
            "Debug Color");
    }

    // A body switched to dynamic without a mass would not move: it gets a mass of 1 in the same history entry.
    private InspectorProperty<PhysicsType> CreatePhysicsTypeProperty()
    {
        string description = BuildComponentCommandDescription("Physics Type");
        PhysicsDefinition definition = PhysicsComponent.PhysicsDefinition;
        return new InspectorProperty<PhysicsType>(
            () => definition.PhysicsType,
            value =>
            {
                if (EditorHistoryService.Current.RefuseWhileSuspended(description))
                {
                    return false;
                }

                if (value == definition.PhysicsType)
                {
                    return true;
                }

                float mass = value == PhysicsType.Dynamic && definition.Mass == 0f ? 1f : definition.Mass;
                ApplyValueChange(
                    description,
                    () => (definition.PhysicsType, definition.Mass),
                    state => (definition.PhysicsType, definition.Mass) = state,
                    (value, mass));
                return true;
            });
    }

    private void AddFixturesCategory(InspectorBuilder builder)
    {
        if (PhysicsComponent is not CollisionComponent collisionComponent || collisionComponent.Fixtures.Count == 0)
        {
            return;
        }

        var category = builder.Category("CollisionFixtures", "Collision Fixtures");
        for (int fixtureIndex = 0; fixtureIndex < collisionComponent.Fixtures.Count; fixtureIndex++)
        {
            ColliderFixture fixture = collisionComponent.Fixtures[fixtureIndex];
            string prefix = $"Fixture {fixtureIndex}";
            var group = category.Group($"Fixture{fixtureIndex}", prefix);

            string shapeLabel = GetShapeTypeLabel(fixture);
            group.Property("Shape", new InspectorProperty<string>(() => shapeLabel), "Shape");
            AddShapeProperties(group, fixture, prefix);

            group.Property(
                "LocalPosition",
                CreateProperty($"{prefix} Local Position", () => fixture.LocalPosition, value => fixture.LocalPosition = value).WithDefaultValue(Vector3.Zero),
                "Local Position");

            // Euler angles in degrees, edited as the quaternion of the fixture. No default value: the angles of the identity do not
            // always read back as zero.
            InspectorProperty<Quaternion> rotation = CreateProperty($"{prefix} Local Rotation", () => fixture.LocalRotation, value => fixture.LocalRotation = value);
            group.Property(
                "LocalRotation",
                new InspectorProperty<Vector3>(
                    () => ToEulerDegrees(fixture.LocalRotation),
                    value => rotation.TrySetValue(FromEulerDegrees(value))),
                "Local Rotation");

            group.Property(
                "CollisionProfile",
                CreateOptionalTextProperty($"{prefix} Collision Profile", () => fixture.ProfileName, value => fixture.ProfileName = value),
                "Collision Profile");
            group.Property(
                "Tag",
                CreateOptionalTextProperty($"{prefix} Tag", () => fixture.Tag, value => fixture.Tag = value),
                "Tag");
        }
    }

    private void AddShapeProperties(InspectorNodeBuilder group, ColliderFixture fixture, string prefix)
    {
        switch (fixture.Shape)
        {
            case Box box:
                group.Property(
                    "BoxSize",
                    CreateProperty($"{prefix} Box Size", () => box.Size, value => box.Size = value),
                    "Box Size");
                break;

            case Sphere sphere:
                AddNumericShapeProperty(group, "Radius", $"{prefix} Radius", () => sphere.Radius, value => sphere.Radius = value);
                break;

            case Capsule capsule:
                AddNumericShapeProperty(group, "Radius", $"{prefix} Capsule Radius", () => capsule.Radius, value => capsule.Radius = value);
                AddNumericShapeProperty(group, "Length", $"{prefix} Capsule Length", () => capsule.Length, value => capsule.Length = value);
                break;

            case Cylinder cylinder:
                AddNumericShapeProperty(group, "Radius", $"{prefix} Cylinder Radius", () => cylinder.Radius, value => cylinder.Radius = value);
                AddNumericShapeProperty(group, "Length", $"{prefix} Cylinder Length", () => cylinder.Length, value => cylinder.Length = value);
                break;
        }
    }

    private void AddNumericShapeProperty(InspectorNodeBuilder group, string name, string commandSubject, Func<float> getter, Action<float> setter)
    {
        group.Property(
            name,
            CreateProperty(commandSubject, getter, setter).WithMetadata(NonNegative(0.1, 0.0)),
            name);
    }

    /// <summary>A text that may be null in the component (no profile, no tag): the row shows it empty, and an undo puts null back.</summary>
    private InspectorProperty<string> CreateOptionalTextProperty(string subject, Func<string> getter, Action<string> setter)
    {
        string description = BuildComponentCommandDescription(subject);
        return new InspectorProperty<string>(
            () => getter() ?? string.Empty,
            value =>
            {
                if (EditorHistoryService.Current.RefuseWhileSuspended(description))
                {
                    return false;
                }

                ApplyValueChange(description, getter, setter, value);
                return true;
            });
    }

    private static InspectorPropertyMetadata NonNegative(double step, double minimum) => new() { Minimum = minimum, Step = step };

    private static string GetShapeTypeLabel(ColliderFixture fixture)
    {
        return fixture.Shape == null ? "<none>" : Enum.GetName(fixture.Shape.Type);
    }

    private static Vector3 ToEulerDegrees(Quaternion rotation)
    {
        var matrix = Matrix.CreateFromQuaternion(rotation);
        float pitch = (float)Math.Asin(-Math.Clamp(matrix.M32, -1.0f, 1.0f));
        float yaw = (float)Math.Atan2(matrix.M31, matrix.M33);
        float roll = (float)Math.Atan2(matrix.M12, matrix.M22);
        return new Vector3(MathHelper.ToDegrees(pitch), MathHelper.ToDegrees(yaw), MathHelper.ToDegrees(roll));
    }

    private static Quaternion FromEulerDegrees(Vector3 eulerDegrees)
    {
        return Quaternion.CreateFromYawPitchRoll(
            MathHelper.ToRadians(eulerDegrees.Y),
            MathHelper.ToRadians(eulerDegrees.X),
            MathHelper.ToRadians(eulerDegrees.Z));
    }
}
