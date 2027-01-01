#nullable enable
using System;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Runtime.TransformGizmos;

/// <summary>
/// The steps of a gesture, taken at the press (ADR-0596). A result goes to the nearest step from the start; with the grid, a move in the
/// world axes puts the gizmo on a multiple of the step instead. Shift divides the step by ten, as it slows the hand.
/// </summary>
/// <param name="Grid">Snap the place of the gizmo to the world grid, for a move in the world axes.</param>
/// <param name="TranslationStep">In units.</param>
/// <param name="RotationStep">In radians.</param>
/// <param name="ScaleStep">Of the factor.</param>
public readonly record struct GizmoSnap(bool Enabled, bool Grid, float TranslationStep, float RotationStep, float ScaleStep)
{
    public static GizmoSnap Off => default;

    /// <summary>The nearest step of the value. Half a step goes away from zero: the same both ways.</summary>
    public float Distance(float value, bool precise) => Stepped(value, TranslationStep, precise);

    public float Angle(float value, bool precise) => Stepped(value, RotationStep, precise);

    /// <summary>The nearest step of a change of a factor.</summary>
    public float ScaleChange(float value, bool precise) => Stepped(value, ScaleStep, precise);

    /// <summary>The step of a factor, divided with Shift.</summary>
    public float ScaleStepTaken(bool precise) => Step(ScaleStep, precise);

    /// <summary>The move from which an axis goes to the grid: half a step.</summary>
    public float GridReach(bool precise) => Step(TranslationStep, precise) * 0.5f;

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

        // A value a rounding short of half a step has reached it.
        float steps = value / step;
        return MathF.CopySign(MathF.Floor(MathF.Abs(steps) + 0.5f + 1e-4f), steps) * step;
    }

    private static float Step(float step, bool precise) => precise ? step * GizmoPrecision.Factor : step;
}
