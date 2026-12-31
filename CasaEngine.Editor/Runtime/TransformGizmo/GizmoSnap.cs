#nullable enable
using System;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

/// <summary>
/// The steps of a gesture, taken at the press (ADR-0596). A result advances by steps from the start; with the grid, a move in the
/// world axes puts the gizmo on a multiple of the step instead. Shift divides the step by ten, as it slows the hand.
/// </summary>
/// <param name="Grid">Snap the place of the gizmo to the world grid, for a move in the world axes.</param>
/// <param name="TranslationStep">In units.</param>
/// <param name="RotationStep">In radians.</param>
/// <param name="ScaleStep">Of the factor.</param>
public readonly record struct GizmoSnap(bool Enabled, bool Grid, float TranslationStep, float RotationStep, float ScaleStep)
{
    public static GizmoSnap Off => default;

    /// <summary>The value brought back to the step before it, towards zero: the same both ways.</summary>
    public float Distance(float value, bool precise) => Stepped(value, TranslationStep, precise);

    public float Angle(float value, bool precise) => Stepped(value, RotationStep, precise);

    /// <summary>A change of a factor, brought back to the step before it, towards zero.</summary>
    public float ScaleChange(float value, bool precise) => Stepped(value, ScaleStep, precise);

    /// <summary>A factor of one plus whole steps. A factor above zero stays above zero.</summary>
    public float Factor(float factor, bool precise) => Enabled ? 1f + Stepped(factor - 1f, ScaleStep, precise) : factor;

    /// <summary>The nearest line of the grid.</summary>
    public float GridLine(float place, bool precise)
    {
        float step = Step(TranslationStep, precise);
        return step > 0f ? MathF.Round(place / step) * step : place;
    }

    private float Stepped(float value, float step, bool precise)
    {
        step = Step(step, precise);
        if (!Enabled || step <= 0f)
        {
            return value;
        }

        // A value a rounding away from a step has reached it.
        float steps = value / step;
        return MathF.Truncate(steps + MathF.CopySign(1e-4f, steps)) * step;
    }

    private static float Step(float step, bool precise) => precise ? step * GizmoPrecision.Factor : step;
}
