using CasaEngine.Framework.Rendering.Captures;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

// The named images of an effect and the meshes that show them (ADR-0413).
public static partial class VisualEffectValidator
{
    internal const string UnsupportedWithViewCamera = "is not supported with the camera of the view: the image has its orientation and its planes.";
    internal const string UnsupportedWithCaptureAnchor = "is not supported with a capture anchor.";
    internal const string UnsupportedWithOpaqueSurface = "is not supported with an opaque surface.";
    internal const string FollowNeedsEveryFrame = "needs update every_frame: the camera of an image taken once is read once.";

    internal static VisualEffectCapture? FindCapture(VisualEffectAsset asset, string? name)
    {
        for (int index = 0; index < asset.Captures.Count; index++)
        {
            if (string.Equals(asset.Captures[index].Name, name, StringComparison.Ordinal))
            {
                return asset.Captures[index];
            }
        }

        return null;
    }

    private static void ValidateCaptures(VisualEffectAsset asset, VisualEffectValidationResult result)
    {
        for (int index = 0; index < asset.Captures.Count; index++)
        {
            VisualEffectCapture capture = asset.Captures[index];
            string path = $"captures.{capture.Name}";
            if (string.IsNullOrWhiteSpace(capture.Name))
            {
                result.AddError(path, "a capture needs a name.");
            }

            for (int other = 0; other < index; other++)
            {
                if (string.Equals(asset.Captures[other].Name, capture.Name, StringComparison.Ordinal))
                {
                    result.AddError(path, "names another capture too.");
                    break;
                }
            }

            ValidateCapture(asset, capture, path, result);
            ValidateCaptureCamera(asset, capture, $"{path}.camera", result);
        }
    }

    private static void ValidateCapture(VisualEffectAsset asset, VisualEffectCapture capture, string path, VisualEffectValidationResult result)
    {
        if (!Enum.IsDefined(capture.Source))
        {
            result.AddError($"{path}.source", $"{(int)capture.Source} is not a source.");
        }

        if ((capture.Targets.Count > 0) == (capture.Group != null))
        {
            result.AddError(path, "needs exactly one of targets and group.");
        }

        for (int index = 0; index < capture.Targets.Count; index++)
        {
            ValidateEntityReference(capture.Targets[index], $"{path}.targets[{index}]", result);
        }

        if (capture.Group != null && string.IsNullOrWhiteSpace(capture.Group))
        {
            result.AddError($"{path}.group", "must name a render group.");
        }

        if (!double.IsFinite(capture.StartSeconds) || capture.StartSeconds < 0.0)
        {
            result.AddError($"{path}.start_seconds", "must be a finite number, zero or more.");
        }
        else if (capture.StartSeconds >= asset.DurationSeconds)
        {
            result.AddError($"{path}.start_seconds", $"{capture.StartSeconds} is not before the end of the effect ({asset.DurationSeconds}).");
        }

        if (capture.Background is { } background)
        {
            if (capture.Transparent)
            {
                result.AddError($"{path}.background", "is not supported with transparent.");
            }
            else if (!IsUnit(background.X) || !IsUnit(background.Y) || !IsUnit(background.Z))
            {
                result.AddError($"{path}.background", "must be three numbers from 0 to 1.");
            }
        }

        if (!Enum.IsDefined(capture.Update))
        {
            result.AddError($"{path}.update", $"{(int)capture.Update} is not an update.");
        }

        ValidatePixelSize(capture.PixelWidth, $"{path}.pixel_width", result);
        ValidatePixelSize(capture.PixelHeight, $"{path}.pixel_height", result);
    }

    private static bool IsUnit(float value) => value is >= 0f and <= 1f;

    private static void ValidatePixelSize(int size, string path, VisualEffectValidationResult result)
    {
        if (size is < SceneCaptureDescription.MinPixelSize or > SceneCaptureDescription.MaxPixelSize)
        {
            result.AddError(path, $"{size} is not from {SceneCaptureDescription.MinPixelSize} to {SceneCaptureDescription.MaxPixelSize}.");
        }
    }

    private static void ValidateCaptureCamera(VisualEffectAsset asset, VisualEffectCapture capture, string path, VisualEffectValidationResult result)
    {
        VisualEffectCaptureCamera camera = capture.Camera;
        ValidateLength(camera.Width, $"{path}.width", result);
        ValidateLength(camera.Height, $"{path}.height", result);
        switch (camera.Type)
        {
            case VisualEffectCaptureCameraType.Declared:
                if (!IsFinite(camera.RotationDegrees))
                {
                    result.AddError($"{path}.rotation_degrees", "must be three finite numbers.");
                }

                bool nearValid = camera.Near is { } near && float.IsFinite(near) && near >= 0f;
                if (!nearValid)
                {
                    result.AddError($"{path}.near", "must be a finite number of metres, zero or more.");
                }

                if (camera.Far is not { } far || !float.IsFinite(far) || (nearValid && far <= camera.Near))
                {
                    result.AddError($"{path}.far", "must be a finite number of metres greater than near.");
                }

                break;
            case VisualEffectCaptureCameraType.View:
                if (camera.RotationDegrees != Vector3.Zero)
                {
                    result.AddError($"{path}.rotation_degrees", UnsupportedWithViewCamera);
                }

                if (camera.Near.HasValue)
                {
                    result.AddError($"{path}.near", UnsupportedWithViewCamera);
                }

                if (camera.Far.HasValue)
                {
                    result.AddError($"{path}.far", UnsupportedWithViewCamera);
                }

                break;
            default:
                result.AddError($"{path}.type", $"{(int)camera.Type} is not a camera.");
                break;
        }

        string anchorPath = $"{path}.anchor";
        if (camera.Anchor is not { } anchor)
        {
            result.AddError(anchorPath, "is missing: it places the camera, or the frame of the image.");
            return;
        }

        ValidateAnchor(asset, anchor, anchorPath, result);
        const string unsupported = "is not supported in the camera of a capture.";
        if (anchor.BoneWalk != null)
        {
            result.AddError($"{anchorPath}.bone_walk", unsupported);
        }

        if (anchor.Camera != null)
        {
            result.AddError($"{anchorPath}.camera", unsupported);
        }

        if (anchor.Capture != null)
        {
            result.AddError($"{anchorPath}.capture", unsupported);
        }

        if (anchor.BonePoseSample != EffectBonePoseSample.CurrentLogicalPose)
        {
            result.AddError($"{anchorPath}.bone_pose_sample", unsupported);
        }

        if (camera.Type == VisualEffectCaptureCameraType.View && anchor.InheritBoneRotation)
        {
            result.AddError($"{anchorPath}.inherit_bone_rotation", UnsupportedWithViewCamera);
        }

        if (!anchor.Follow && capture.Update == VisualEffectCaptureUpdate.Once)
        {
            result.AddError($"{anchorPath}.follow", FollowNeedsEveryFrame);
        }
    }

    private static void ValidateLength(float value, string path, VisualEffectValidationResult result)
    {
        if (!float.IsFinite(value) || value <= 0f)
        {
            result.AddError(path, "must be a finite number of metres greater than zero.");
        }
    }

    /// <summary>What an anchor on the frame of an image does not take, with the key it is about. Empty for another source.</summary>
    internal static IEnumerable<(string Key, string Problem)> GetCaptureAnchorErrors(EffectAnchorData anchor)
    {
        if (anchor.Capture == null)
        {
            yield break;
        }

        if (anchor.ChildPath != null)
        {
            yield return ("child_path", UnsupportedWithCaptureAnchor);
        }

        if (anchor.Bone != null)
        {
            yield return ("bone", UnsupportedWithCaptureAnchor);
        }

        if (anchor.BoneWalk != null)
        {
            yield return ("bone_walk", UnsupportedWithCaptureAnchor);
        }

        if (anchor.InheritBoneRotation)
        {
            yield return ("inherit_bone_rotation", UnsupportedWithCaptureAnchor);
        }

        if (anchor.OffsetInBoneSpace)
        {
            yield return ("offset_in_bone_space", UnsupportedWithCaptureAnchor);
        }

        if (anchor.GroundHeight.HasValue)
        {
            yield return ("ground_height", UnsupportedWithCaptureAnchor);
        }

        if (!anchor.Follow)
        {
            yield return ("follow", UnsupportedWithCaptureAnchor + " The mesh stays on the frame of the last image.");
        }
    }

    private static void ValidateMeshCapture(VisualEffectAsset asset, VisualEffectMeshElement mesh, string path, VisualEffectValidationResult result)
    {
        VisualEffectCapture? shown = null;
        if (mesh.TextureCapture != null)
        {
            shown = ValidateCaptureReference(asset, mesh, mesh.TextureCapture, $"{path}.texture_capture", result);
        }

        if (mesh.Anchor?.Capture is { } anchorCapture
            && ValidateCaptureReference(asset, mesh, anchorCapture, $"{path}.anchor.capture", result) is { Camera.Type: not VisualEffectCaptureCameraType.View })
        {
            result.AddError($"{path}.anchor.capture", $"'{anchorCapture}' is not taken with the camera of the view.");
        }

        if (!Enum.IsDefined(mesh.Surface))
        {
            result.AddError($"{path}.surface", $"{(int)mesh.Surface} is not a surface.");
        }

        if (mesh.Surface != VisualEffectMeshSurface.Opaque)
        {
            return;
        }

        if (mesh.Blend != RiggedMaterialBlendMode.Alpha)
        {
            result.AddError($"{path}.blend", UnsupportedWithOpaqueSurface);
        }

        if (mesh.FindTrack(VisualEffectProperty.Blend) != null)
        {
            result.AddError($"{path}.tracks.blend", UnsupportedWithOpaqueSurface);
        }

        if (mesh.FindTrack(VisualEffectProperty.Opacity) != null)
        {
            result.AddError($"{path}.tracks.opacity", UnsupportedWithOpaqueSurface);
        }

        if (mesh.RenderLayer == MeshRenderLayer.Background)
        {
            result.AddError($"{path}.render_layer", UnsupportedWithOpaqueSurface);
        }

        if (shown is { Transparent: true })
        {
            result.AddError($"{path}.surface", $"opaque cannot show the transparent image '{shown.Name}'.");
        }

        if (shown is { Camera.Type: VisualEffectCaptureCameraType.View })
        {
            result.AddError($"{path}.surface", $"opaque cannot show '{shown.Name}', taken with the camera of the view: the depth warp of the view would apply twice.");
        }
    }

    private static VisualEffectCapture? ValidateCaptureReference(
        VisualEffectAsset asset, VisualEffectMeshElement mesh, string name, string path, VisualEffectValidationResult result)
    {
        if (FindCapture(asset, name) is not { } capture)
        {
            result.AddError(path, $"'{name}' names no capture of the effect.");
            return null;
        }

        if (mesh.StartSeconds < capture.StartSeconds)
        {
            result.AddError(path, $"'{name}' is taken at {capture.StartSeconds}, after the start of the element ({mesh.StartSeconds}).");
        }

        return capture;
    }
}
