using System;
using System.Collections.Generic;

namespace CasaEngine.Editor.Runtime;

/// <summary>Mouse and camera preferences of the editor's 3D viewports (ADR-0091).</summary>
internal sealed record Camera3dPreferences
{
    public float RotationSensitivity { get; init; } = 0.005f;
    public float PanSensitivity { get; init; } = 0.01f;
    public float WheelStepRatio { get; init; } = 0.1f;
    public float FlySpeed { get; init; } = 10f;
    public float FlySpeedWheelFactor { get; init; } = 1.25f;

    /// <summary>The fly speed grows with the distance to the pivot, from the speed set here at the start distance of the view (ADR-0275).</summary>
    public bool FlySpeedFollowsDistance { get; init; } = true;

    public float FieldOfViewRateDegrees { get; init; } = 45f;
    public float DragThresholdPixels { get; init; } = 4f;

    /// <summary>Distance under which the 3D view cuts what it draws. A smaller value costs depth precision far from the camera.</summary>
    public float NearPlane { get; init; } = EditorCameraFactory.DefaultNearPlane;

    public bool InvertY { get; init; }
}

/// <summary>Mouse and camera preferences of the editor's 2D viewport (ADR-0091).</summary>
internal sealed record Camera2dPreferences
{
    public float PanSpeed { get; init; } = 1f;
    public int ZoomStepsPerNotch { get; init; } = 1;
    public bool InvertY { get; init; }
}

/// <summary>Display preferences of the world viewport.</summary>
internal sealed record ViewportPreferences
{
    /// <summary>Draws, marks and picks the entities whose <c>is_visible</c> is false, in the world viewport of the edited world.</summary>
    public bool ShowHiddenEntities { get; init; } = true;

    /// <summary>Draws the grid of the main world viewport (the toolbar "Grid" button). The asset previews always draw theirs.</summary>
    public bool ShowGrid { get; init; } = true;

    /// <summary>Shows, in a corner of the main world viewport, what the selected camera sees (the toolbar "Camera preview" button).</summary>
    public bool ShowCameraPreview { get; init; } = true;

    /// <summary>Draws the bones and the points of the skinned models of the shown world (the toolbar "Joints" button, ADR-0381).</summary>
    public bool ShowJoints { get; init; }

    /// <summary>
    /// Moves the parallax layers with the edit view, as the game does (the toolbar "Parallax" button, ADR-0612). Off, the edit view
    /// shows each layer at the place of its sprite.
    /// </summary>
    public bool ShowParallax { get; init; }
}

/// <summary>The gizmo of the viewports (ADR-0599): its size on the screen and the steps of its snapping.</summary>
internal sealed record GizmoPreferences
{
    /// <summary>The length of an axis on the screen, in pixels.</summary>
    public float Size { get; init; } = 100f;

    public float TranslationStep { get; init; } = 5f;

    /// <summary>In degrees.</summary>
    public float RotationStep { get; init; } = 30f;

    /// <summary>Of the scale factor.</summary>
    public float ScaleStep { get; init; } = 0.5f;
}

/// <summary>Per-user editor preferences, saved in <c>%APPDATA%/CasaEngine/editor.preferences.json</c> (ADR-0091).</summary>
internal sealed record EditorPreferences
{
    public const int CurrentVersion = 1;

    public static EditorPreferences Default { get; } = new();

    public Camera3dPreferences Camera3d { get; init; } = new();
    public Camera2dPreferences Camera2d { get; init; } = new();
    public ViewportPreferences Viewport { get; init; } = new();
    public GizmoPreferences Gizmo { get; init; } = new();

    /// <summary>Returns a copy with every value inside its bounds; <paramref name="warn"/> receives one message per clamped value.</summary>
    public EditorPreferences Clamp(Action<string> warn = null)
    {
        Camera3dPreferences c3 = Camera3d ?? new Camera3dPreferences();
        Camera2dPreferences c2 = Camera2d ?? new Camera2dPreferences();
        ViewportPreferences viewport = Viewport ?? new ViewportPreferences();
        GizmoPreferences gizmo = Gizmo ?? new GizmoPreferences();

        return new EditorPreferences
        {
            Camera3d = c3 with
            {
                RotationSensitivity = EditorPreferenceBounds.RotationSensitivity.Clamp(c3.RotationSensitivity, warn),
                PanSensitivity = EditorPreferenceBounds.PanSensitivity.Clamp(c3.PanSensitivity, warn),
                WheelStepRatio = EditorPreferenceBounds.WheelStepRatio.Clamp(c3.WheelStepRatio, warn),
                FlySpeed = EditorPreferenceBounds.FlySpeed.Clamp(c3.FlySpeed, warn),
                FlySpeedWheelFactor = EditorPreferenceBounds.FlySpeedWheelFactor.Clamp(c3.FlySpeedWheelFactor, warn),
                FieldOfViewRateDegrees = EditorPreferenceBounds.FieldOfViewRateDegrees.Clamp(c3.FieldOfViewRateDegrees, warn),
                DragThresholdPixels = EditorPreferenceBounds.DragThresholdPixels.Clamp(c3.DragThresholdPixels, warn),
                NearPlane = EditorPreferenceBounds.NearPlane.Clamp(c3.NearPlane, warn),
            },
            Camera2d = c2 with
            {
                PanSpeed = EditorPreferenceBounds.PanSpeed2d.Clamp(c2.PanSpeed, warn),
                ZoomStepsPerNotch = (int)EditorPreferenceBounds.ZoomStepsPerNotch2d.Clamp(c2.ZoomStepsPerNotch, warn),
            },
            Viewport = viewport,
            Gizmo = gizmo with
            {
                Size = EditorPreferenceBounds.GizmoSize.Clamp(gizmo.Size, warn),
                TranslationStep = EditorPreferenceBounds.TranslationStep.Clamp(gizmo.TranslationStep, warn),
                RotationStep = EditorPreferenceBounds.RotationStep.Clamp(gizmo.RotationStep, warn),
                ScaleStep = EditorPreferenceBounds.ScaleStep.Clamp(gizmo.ScaleStep, warn),
            },
        };
    }
}

/// <summary>Allowed range of one preference, named by its JSON key.</summary>
internal readonly struct EditorPreferenceRange
{
    public EditorPreferenceRange(string key, float min, float max)
    {
        Key = key;
        Min = min;
        Max = max;
    }

    public string Key { get; }
    public float Min { get; }
    public float Max { get; }

    public float Clamp(float value, Action<string> warn)
    {
        if (float.IsNaN(value) || value < Min || value > Max)
        {
            float clamped = float.IsNaN(value) ? Min : Math.Clamp(value, Min, Max);
            warn?.Invoke(FormattableString.Invariant($"Editor preference '{Key}' = {value} is outside [{Min}, {Max}]: {clamped} is used."));
            return clamped;
        }

        return value;
    }
}

/// <summary>Bounds of the editor preferences (ADR-0091).</summary>
internal static class EditorPreferenceBounds
{
    public static readonly EditorPreferenceRange RotationSensitivity = new("rotation_sensitivity", 0.0005f, 0.05f);
    public static readonly EditorPreferenceRange PanSensitivity = new("pan_sensitivity", 0.001f, 0.1f);
    public static readonly EditorPreferenceRange WheelStepRatio = new("wheel_step_ratio", 0.01f, 0.5f);
    public static readonly EditorPreferenceRange FlySpeed = new("fly_speed", 0.1f, 1000f);
    public static readonly EditorPreferenceRange FlySpeedWheelFactor = new("fly_speed_wheel_factor", 1.05f, 3f);
    public static readonly EditorPreferenceRange FieldOfViewRateDegrees = new("field_of_view_rate_degrees", 5f, 180f);
    public static readonly EditorPreferenceRange DragThresholdPixels = new("drag_threshold_pixels", 1f, 20f);
    public static readonly EditorPreferenceRange NearPlane = new("near_plane", 0.01f, 10f);
    public static readonly EditorPreferenceRange PanSpeed2d = new("pan_speed", 0.1f, 10f);
    public static readonly EditorPreferenceRange ZoomStepsPerNotch2d = new("zoom_steps_per_notch", 1f, 5f);
    public static readonly EditorPreferenceRange GizmoSize = new("size", 50f, 200f);

    /// <summary>The steps the toolbar offers; a preference stays between the first and the last.</summary>
    public static readonly IReadOnlyList<float> TranslationSteps = [0.1f, 0.25f, 0.5f, 1f, 5f, 10f, 50f];
    public static readonly IReadOnlyList<float> RotationSteps = [1f, 5f, 10f, 15f, 30f, 45f, 90f];
    public static readonly IReadOnlyList<float> ScaleSteps = [0.1f, 0.25f, 0.5f];

    public static readonly EditorPreferenceRange TranslationStep = new("translation_step", 0.1f, 50f);
    public static readonly EditorPreferenceRange RotationStep = new("rotation_step", 1f, 90f);
    public static readonly EditorPreferenceRange ScaleStep = new("scale_step", 0.1f, 0.5f);
}
