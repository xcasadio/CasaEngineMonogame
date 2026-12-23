using System.ComponentModel;
using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.CameraOcclusion;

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

    private CameraOccluderSystem _registeredSystem;
    private bool _noOwnMeshNoted;
    private bool _missingDitherNoted;
    private bool _boundsOnlyNoted;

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
    [Description("Give way at once when the near plane cuts the meshes or the eye is inside them: inside a closed mesh with the Triangles test, inside its box with Bounds.")]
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

    /// <summary>
    /// The visibility of the meshes of this entity for the view being drawn: 1 drawn, 0 given way. Set by the
    /// <see cref="CameraOccluderSystem"/> at the start of each world draw and set back to 1 at its end.
    /// </summary>
    internal float CurrentViewVisibility { get; private set; } = 1f;

    /// <summary>What touched the meshes in the view being drawn; <see cref="CameraOcclusionHit.None"/> outside a world draw.</summary>
    internal CameraOcclusionHit CurrentViewHit { get; private set; }

    /// <summary>The state of this marker per camera, kept by the system.</summary>
    internal List<CameraOcclusionPair> Pairs { get; } = new();

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        FlushPendingWarnings();
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        System.Diagnostics.Debug.Assert(_registeredSystem == null, "CameraOccluderComponent.OnEnable twice in a row (ADR-0255).");
        CameraOccluderSystem system = Owner?.World?.RuntimeSystems.CameraOccluders;
        if (system == null)
        {
            return;
        }

        system.Register(this);
        _registeredSystem = system;
    }

    protected override void OnDisable()
    {
        _registeredSystem?.Unregister(this);
        _registeredSystem = null;

        base.OnDisable();
    }

    /// <summary>
    /// What touched the meshes in the last game view that tested this marker, kept after the draw for the debug drawing of
    /// <see cref="CasaEngine.Framework.Scene.World.World.DisplayCameraOccluders"/>.
    /// </summary>
    internal CameraOcclusionHit LastTestedHit { get; set; }

    internal void SetViewState(float visibility, CameraOcclusionHit hit)
    {
        CurrentViewVisibility = visibility;
        CurrentViewHit = hit;
        LastTestedHit = hit;
    }

    internal void ResetViewState()
    {
        CurrentViewVisibility = 1f;
        CurrentViewHit = CameraOcclusionHit.None;
    }

    /// <summary>
    /// Called by the renderers when a mesh of this entity fades through a shader without the camera occlusion dither (a project
    /// effect, ADR-0297): the mesh is shown hidden while it fades. One note, the first time, naming the entity and the material.
    /// </summary>
    internal void NoteMissingDither(CasaEngine.Framework.Materials.Runtime.MaterialBase material)
    {
        if (_missingDitherNoted)
        {
            return;
        }

        _missingDitherNoted = true;
        Logs.WriteInfo($"Entity '{Owner?.Name}', CameraOccluderComponent '{Name}': the shader of material '{material?.Name}' has no camera occlusion dither; the mesh is hidden while it fades (ADR-0394).");
    }

    /// <summary>
    /// Called by the system when the entity has no mesh of its own: one note, the first time, when its child entities have
    /// meshes, since the marker does not reach them (ADR-0394 D1).
    /// </summary>
    internal void NoteNoOwnMesh()
    {
        if (_noOwnMeshNoted)
        {
            return;
        }

        _noOwnMeshNoted = true;
        Entity owner = Owner;
        if (owner == null)
        {
            return;
        }

        IReadOnlyList<Entity> children = owner.ChildList;
        for (int index = 0; index < children.Count; index++)
        {
            if (HasMeshes(children[index]))
            {
                Logs.WriteInfo($"Entity '{owner.Name}', CameraOccluderComponent '{Name}': the entity has no mesh of its own, only its child entities have; a camera occluder does not reach child entities, mark each of them (ADR-0394).");
                return;
            }
        }
    }

    /// <summary>One note, the first time a mesh cannot be tested by its triangles and is tested by its box (ADR-0394 D7).</summary>
    internal void NoteBoundsOnly(string meshName)
    {
        if (_boundsOnlyNoted)
        {
            return;
        }

        _boundsOnlyNoted = true;
        Logs.WriteInfo($"Entity '{Owner?.Name}', CameraOccluderComponent '{Name}': mesh '{meshName}' is not a static triangle list and is tested by its box (ADR-0394).");
    }

    private static bool HasMeshes(Entity entity)
    {
        if (HasMeshes(entity.RootComponent))
        {
            return true;
        }

        IReadOnlyList<EntityComponent> components = entity.ComponentList;
        for (int index = 0; index < components.Count; index++)
        {
            if (components[index] is SceneComponent sceneComponent && HasMeshes(sceneComponent))
            {
                return true;
            }
        }

        IReadOnlyList<Entity> children = entity.ChildList;
        for (int index = 0; index < children.Count; index++)
        {
            if (HasMeshes(children[index]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasMeshes(SceneComponent component)
    {
        if (component == null)
        {
            return false;
        }

        if (component is StaticModelSubMeshComponent { ModelMesh: not null } or SkinnedMeshComponent { SkinnedMesh: not null })
        {
            return true;
        }

        for (int index = 0; index < component.Children.Count; index++)
        {
            if (HasMeshes(component.Children[index]))
            {
                return true;
            }
        }

        return false;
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
