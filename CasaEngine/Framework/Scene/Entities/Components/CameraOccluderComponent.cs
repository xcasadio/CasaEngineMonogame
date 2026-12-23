using System.ComponentModel;
using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>How the meshes of a <see cref="CameraOccluderComponent"/> give way to a camera (ADR-0394 D2).</summary>
public enum CameraOccluderResponse
{
    /// <summary>The meshes leave the colour and depth passes at once; their shadow stays.</summary>
    Hide,

    /// <summary>The meshes fade out and in through a screen-door dither, over the fade times; their shadow stays.</summary>
    Dither,
}

/// <summary>How precisely a <see cref="CameraOccluderComponent"/> is tested against the camera (ADR-0394 D7).</summary>
public enum CameraOccluderTest
{
    /// <summary>The boxes of the meshes only.</summary>
    Bounds,

    /// <summary>The boxes, then the triangles of the static triangle-list meshes whose box was touched.</summary>
    Triangles,
}

/// <summary>
/// Marks the scenery of its entity as able to occlude the camera (ADR-0394): the meshes of this entity (the sub-meshes of
/// its static models and its skinned meshes, not those of its child entities) give way, in each view, when they cross the
/// segment from the eye to the point the camera aims at, or touch the volume of the camera (the eye and its near plane).
/// They are hidden, or faded by a dither, and keep their shadow; the entity itself stays visible for the game.
/// <para/>
/// Every duration is in seconds. A value that is not finite, is negative or is not a known enum value goes back to its
/// default, with one warning per key that names the entity.
/// </summary>
[DisplayName("Camera Occluder")]
public class CameraOccluderComponent : EntityComponent
{
    public const float DefaultTargetClearance = 0.5f;
    public const float DefaultFadeOutSeconds = 0.15f;
    public const float DefaultFadeInSeconds = 0.3f;

    private const string CategoryName = "Camera Occlusion";

    private CameraOccluderResponse _response = CameraOccluderResponse.Hide;
    private CameraOccluderTest _test = CameraOccluderTest.Triangles;
    private float _cameraRadius;
    private float _targetClearance = DefaultTargetClearance;
    private float _showDelaySeconds;
    private float _fadeOutSeconds = DefaultFadeOutSeconds;
    private float _fadeInSeconds = DefaultFadeInSeconds;

    // Keys already reported as invalid (one warning per key), and the warnings given before the component had an entity.
    private readonly HashSet<string> _reportedKeys = new(StringComparer.Ordinal);
    private List<string> _pendingWarnings;

    public CameraOccluderComponent()
    {
    }

    public CameraOccluderComponent(CameraOccluderComponent other) : base(other)
    {
        SerializedProperties.Copy(other, this);
    }

    public override CameraOccluderComponent Clone() => new(this);

    /// <summary>Hide the meshes (the default), or fade them with a dither.</summary>
    [SerializedProperty("response"), Category(CategoryName), DisplayName("Response"), DefaultValue(CameraOccluderResponse.Hide)]
    [Description("Hide: the meshes are hidden at once. Dither: they fade out and in over the fade times. The shadow always stays.")]
    public CameraOccluderResponse Response
    {
        get => _response;
        set => _response = Enum.IsDefined(value) ? value : ReportInvalid("response", value.ToString(), CameraOccluderResponse.Hide);
    }

    /// <summary>Boxes only, or boxes then triangles (the default) for the static triangle-list meshes.</summary>
    [SerializedProperty("test"), Category(CategoryName), DisplayName("Test"), DefaultValue(CameraOccluderTest.Triangles)]
    [Description("Bounds: the boxes of the meshes. Triangles: the boxes, then the triangles of the static meshes whose box is touched.")]
    public CameraOccluderTest Test
    {
        get => _test;
        set => _test = Enum.IsDefined(value) ? value : ReportInvalid("test", value.ToString(), CameraOccluderTest.Triangles);
    }

    /// <summary>Give way when the segment from the eye to the aimed point is crossed.</summary>
    [SerializedProperty("block_segment"), Category(CategoryName), DisplayName("Between Camera And Target"), DefaultValue(true)]
    [Description("Give way when the meshes cross the segment from the eye to the point the camera aims at.")]
    public bool BlockSegment { get; set; } = true;

    /// <summary>Give way, at once, when the volume of the camera (the eye and its near plane) touches the meshes.</summary>
    [SerializedProperty("block_camera_volume"), Category(CategoryName), DisplayName("Camera Volume"), DefaultValue(true)]
    [Description("Give way at once when the eye is inside the meshes or the near plane cuts them.")]
    public bool BlockCameraVolume { get; set; } = true;

    /// <summary>World units added to the radius of the camera volume; 0 or more.</summary>
    [SerializedProperty("camera_radius"), Category(CategoryName), DisplayName("Camera Radius"), DefaultValue(0f)]
    [Description("World units added to the radius of the camera volume, which reaches the corners of the near plane.")]
    public float CameraRadius
    {
        get => _cameraRadius;
        set => _cameraRadius = Sanitize("camera_radius", value, 0f);
    }

    /// <summary>World units removed from the segment at the aimed point, measured along the segment; 0 or more.</summary>
    [SerializedProperty("target_clearance"), Category(CategoryName), DisplayName("Target Clearance"), DefaultValue(DefaultTargetClearance)]
    [Description("World units of the segment, from the aimed point, that do not count: scenery that only touches the target does not give way.")]
    public float TargetClearance
    {
        get => _targetClearance;
        set => _targetClearance = Sanitize("target_clearance", value, DefaultTargetClearance);
    }

    /// <summary>Seconds without a hit before the meshes are shown again; 0 or more.</summary>
    [SerializedProperty("show_delay_seconds"), Category(CategoryName), DisplayName("Show Delay (s)"), DefaultValue(0f)]
    [Description("Seconds without a hit before the meshes come back. A delay before hiding does not exist: it would show the occluded picture.")]
    public float ShowDelaySeconds
    {
        get => _showDelaySeconds;
        set => _showDelaySeconds = Sanitize("show_delay_seconds", value, 0f);
    }

    /// <summary>Seconds to fade out with <see cref="CameraOccluderResponse.Dither"/>; 0 or more.</summary>
    [SerializedProperty("fade_out_seconds"), Category(CategoryName), DisplayName("Fade Out (s)"), DefaultValue(DefaultFadeOutSeconds)]
    [Description("Dither only: seconds to fade out. The camera volume always hides at once.")]
    public float FadeOutSeconds
    {
        get => _fadeOutSeconds;
        set => _fadeOutSeconds = Sanitize("fade_out_seconds", value, DefaultFadeOutSeconds);
    }

    /// <summary>Seconds to fade in with <see cref="CameraOccluderResponse.Dither"/>; 0 or more.</summary>
    [SerializedProperty("fade_in_seconds"), Category(CategoryName), DisplayName("Fade In (s)"), DefaultValue(DefaultFadeInSeconds)]
    [Description("Dither only: seconds to fade back in.")]
    public float FadeInSeconds
    {
        get => _fadeInSeconds;
        set => _fadeInSeconds = Sanitize("fade_in_seconds", value, DefaultFadeInSeconds);
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        FlushPendingWarnings();
    }

    private float Sanitize(string key, float value, float defaultValue)
    {
        if (float.IsFinite(value) && value >= 0f)
        {
            return value;
        }

        return ReportInvalid(key, value.ToString(CultureInfo.InvariantCulture), defaultValue);
    }

    private T ReportInvalid<T>(string key, string value, T defaultValue)
    {
        if (!_reportedKeys.Add(key))
        {
            return defaultValue;
        }

        string message = string.Format(
            CultureInfo.InvariantCulture,
            "{0} '{1}': {2} = {3} is not valid; the default {4} is used (ADR-0394).",
            nameof(CameraOccluderComponent),
            Name,
            key,
            value,
            defaultValue);
        if (Owner == null)
        {
            (_pendingWarnings ??= new List<string>()).Add(message);
        }
        else
        {
            Logs.WriteWarning($"Entity '{Owner.Name}', {message}");
        }

        return defaultValue;
    }

    private void FlushPendingWarnings()
    {
        if (_pendingWarnings == null || Owner == null)
        {
            return;
        }

        for (int i = 0; i < _pendingWarnings.Count; i++)
        {
            Logs.WriteWarning($"Entity '{Owner.Name}', {_pendingWarnings[i]}");
        }

        _pendingWarnings = null;
    }
}
