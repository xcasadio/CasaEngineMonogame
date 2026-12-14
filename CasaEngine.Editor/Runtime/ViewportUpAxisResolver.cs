using System;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Scene.Cameras;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime;

/// <summary>
/// The up axis the world viewport follows (ADR-0273): the one of the render space of the space policy of the world, so
/// that a world whose simulation space is Z-up and is rendered as it is shows upright. Y for every other case.
/// </summary>
internal static class ViewportUpAxisResolver
{
    private const float AxisTolerance = 1e-4f;

    /// <summary>
    /// The up axis of a world that names <paramref name="spacePolicyName"/>. An empty name means the policy of the
    /// project (<paramref name="projectPolicy"/>), as the physics world resolves it. A name the engine does not know
    /// gives <see cref="ViewportUpAxis.Y"/> and a <paramref name="warning"/>.
    /// </summary>
    public static ViewportUpAxis Resolve(string spacePolicyName, SimulationSpacePolicy projectPolicy, out string warning)
    {
        warning = null;

        SimulationSpacePolicy policy;
        if (string.IsNullOrEmpty(spacePolicyName))
        {
            policy = projectPolicy;
        }
        else
        {
            try
            {
                policy = SimulationSpacePolicy.CreateByName(spacePolicyName);
            }
            catch (ArgumentException ex)
            {
                warning = $"The viewport keeps the Y axis up: {ex.Message}";
                return ViewportUpAxis.Y;
            }
        }

        return FromRenderSpace(policy, out warning);
    }

    /// <summary>
    /// The up axis of the render space of <paramref name="policy"/>: the direction its up vector takes once derived to a
    /// render position. +Z gives <see cref="ViewportUpAxis.Z"/>, +Y gives <see cref="ViewportUpAxis.Y"/>, any other
    /// direction gives <see cref="ViewportUpAxis.Y"/> and a <paramref name="warning"/>.
    /// </summary>
    public static ViewportUpAxis FromRenderSpace(SimulationSpacePolicy policy, out string warning)
    {
        warning = null;
        if (policy == null)
        {
            return ViewportUpAxis.Y;
        }

        Vector3 direction = policy.DeriveRenderPosition(policy.Up) - policy.DeriveRenderPosition(Vector3.Zero);
        float length = direction.Length();
        if (length > 0f)
        {
            direction /= length;
            if (Vector3.Dot(direction, Vector3.UnitZ) > 1f - AxisTolerance)
            {
                return ViewportUpAxis.Z;
            }

            if (Vector3.Dot(direction, Vector3.UnitY) > 1f - AxisTolerance)
            {
                return ViewportUpAxis.Y;
            }
        }

        warning = $"The viewport keeps the Y axis up: the render space of the policy '{policy.Name}' has no up axis among +Y and +Z.";
        return ViewportUpAxis.Y;
    }
}
