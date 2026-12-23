using System.ComponentModel;
using System.Globalization;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Put on the entity of a camera: names the point the camera aims at for the camera occluders (ADR-0394 D4). The point is
/// the origin of <see cref="Bone"/> in the pose of the entity's mesh, or the world position of the entity's root, plus
/// <see cref="Offset"/> in world axes. It comes before the kept target of the camera; an entity or a bone that cannot be
/// found gives one warning and no point. It does not move or turn the camera.
/// </summary>
[DisplayName("Camera Occlusion Target")]
public class CameraOcclusionTargetComponent : EntityComponent
{
    private const string CategoryName = "Camera Occlusion";

    private Vector3 _offset;
    private bool _offsetReported;
    private string _pendingWarning;

    public CameraOcclusionTargetComponent()
    {
    }

    public CameraOcclusionTargetComponent(CameraOcclusionTargetComponent other) : base(other)
    {
        SerializedProperties.Copy(other, this);
    }

    public override CameraOcclusionTargetComponent Clone() => new(this);

    /// <summary>Name of the entity of the world the camera aims at; blank means no point.</summary>
    [SerializedProperty("target_entity_name"), Category(CategoryName), DisplayName("Target Entity"), DefaultValue("")]
    [Description("Name of the entity the camera aims at, for the camera occluders.")]
    public string TargetEntityName { get; set; } = string.Empty;

    /// <summary>Optional bone of the target's mesh; blank means the root of the entity.</summary>
    [SerializedProperty("bone"), Category(CategoryName), DisplayName("Bone"), DefaultValue("")]
    [Description("Optional bone of the target's mesh. Blank: the world position of the target's root.")]
    public string Bone { get; set; } = string.Empty;

    /// <summary>Added to the point, in world axes (to aim at the chest rather than at the feet, for example).</summary>
    [SerializedProperty("offset"), Category(CategoryName), DisplayName("Offset")]
    [Description("World units added to the point, in world axes.")]
    public Vector3 Offset
    {
        get => _offset;
        set
        {
            if (float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z))
            {
                _offset = value;
                return;
            }

            _offset = Vector3.Zero;
            ReportInvalidOffset(value);
        }
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);
        if (_pendingWarning != null && Owner != null)
        {
            Logs.WriteWarning($"Entity '{Owner.Name}', {_pendingWarning}");
            _pendingWarning = null;
        }
    }

    private void ReportInvalidOffset(Vector3 value)
    {
        if (_offsetReported)
        {
            return;
        }

        _offsetReported = true;
        string message = string.Format(
            CultureInfo.InvariantCulture,
            "{0} '{1}': offset = ({2}, {3}, {4}) is not valid; the default (0, 0, 0) is used (ADR-0394).",
            nameof(CameraOcclusionTargetComponent),
            Name,
            value.X,
            value.Y,
            value.Z);
        if (Owner == null)
        {
            _pendingWarning = message;
        }
        else
        {
            Logs.WriteWarning($"Entity '{Owner.Name}', {message}");
        }
    }
}
