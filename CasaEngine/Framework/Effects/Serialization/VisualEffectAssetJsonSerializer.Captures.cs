using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Effects.Serialization;

// The named images of an effect and the meshes that show them (ADR-0413).
public static partial class VisualEffectAssetJsonSerializer
{
    private const string CapturesKey = "captures";
    private const string TextureCaptureKey = "texture_capture";
    private const string SurfaceKey = "surface";
    private const string CaptureKey = "capture";
    private const string EntitiesSourceName = "entities";

    public static string GetSurfaceName(VisualEffectMeshSurface surface)
        => surface switch
        {
            VisualEffectMeshSurface.Transparent => "transparent",
            VisualEffectMeshSurface.Opaque => "opaque",
            _ => throw new ArgumentOutOfRangeException(nameof(surface), surface, "Unknown surface."),
        };

    public static string GetCaptureCameraTypeName(VisualEffectCaptureCameraType type)
        => type switch
        {
            VisualEffectCaptureCameraType.Declared => "declared",
            VisualEffectCaptureCameraType.View => "view",
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown capture camera."),
        };

    public static string GetCaptureUpdateName(VisualEffectCaptureUpdate update)
        => update switch
        {
            VisualEffectCaptureUpdate.Once => "once",
            VisualEffectCaptureUpdate.EveryFrame => "every_frame",
            _ => throw new ArgumentOutOfRangeException(nameof(update), update, "Unknown capture update."),
        };

    private static bool UsesCapture(VisualEffectElement element)
        => element is VisualEffectMeshElement mesh && (mesh.TextureCapture != null || mesh.Surface != VisualEffectMeshSurface.Transparent)
            || GetAnyAnchor(element) is { Capture: not null }
            || element is IVisualEffectPathElement { EndAnchor.Capture: not null };

    // Read from the file, as the keys of version 12: a key at its default is refused in an older version too.
    private static void ValidateCaptureKeys(VisualEffectElement element, JObject elementNode, string path, int version, List<VisualEffectValidationMessage> errors)
    {
        bool isMesh = element is VisualEffectMeshElement;
        ValidateVersionedKey(elementNode, TextureCaptureKey, path, version, VisualEffectAsset.CaptureVersion, errors, isMesh, "mesh");
        ValidateVersionedKey(elementNode, SurfaceKey, path, version, VisualEffectAsset.CaptureVersion, errors, isMesh, "mesh");
        if (elementNode["anchor"] is JObject anchorNode)
        {
            // The validator refuses it itself in the anchors it reads.
            bool isRead = GetAnyAnchor(element) != null;
            ValidateVersionedKey(anchorNode, CaptureKey, Join(path, "anchor"), version, VisualEffectAsset.CaptureVersion, errors, isRead, "mesh");
        }
    }

    // ---------------------------------------------------------------- save

    private static JObject SaveCaptures(List<VisualEffectCapture> captures)
    {
        var node = new JObject();
        for (int index = 0; index < captures.Count; index++)
        {
            node[captures[index].Name] = SaveCapture(captures[index]);
        }

        return node;
    }

    private static JObject SaveCapture(VisualEffectCapture capture)
    {
        var node = new JObject
        {
            ["source"] = capture.Source == VisualEffectCaptureSource.Entities
                ? EntitiesSourceName
                : throw new ArgumentOutOfRangeException(nameof(capture), capture.Source, "Unknown capture source."),
        };
        if (capture.Targets.Count > 0)
        {
            node["targets"] = new JArray(capture.Targets);
        }

        if (capture.Group != null)
        {
            node["group"] = capture.Group;
        }

        if (capture.StartSeconds != 0.0)
        {
            node["start_seconds"] = capture.StartSeconds;
        }

        node[CameraKey] = SaveCaptureCamera(capture.Camera);
        if (capture.Transparent)
        {
            node["transparent"] = true;
        }

        // Black is the default; with a transparent image it is written, so the file shows what is wrong.
        if (capture.Background is { } background && (background != Vector3.Zero || capture.Transparent))
        {
            node["background"] = new JObject { ["r"] = background.X, ["g"] = background.Y, ["b"] = background.Z };
        }

        if (capture.Update != VisualEffectCaptureUpdate.Once)
        {
            node["update"] = GetCaptureUpdateName(capture.Update);
        }

        node["pixel_width"] = capture.PixelWidth;
        node["pixel_height"] = capture.PixelHeight;
        return node;
    }

    private static JObject SaveCaptureCamera(VisualEffectCaptureCamera camera)
    {
        var node = new JObject();
        if (camera.Type != VisualEffectCaptureCameraType.Declared)
        {
            node["type"] = GetCaptureCameraTypeName(camera.Type);
        }

        if (camera.Anchor != null)
        {
            node["anchor"] = SaveAnchor(camera.Anchor);
        }

        if (camera.RotationDegrees != Vector3.Zero)
        {
            node["rotation_degrees"] = SaveVector3(camera.RotationDegrees);
        }

        node["width"] = camera.Width;
        node["height"] = camera.Height;
        if (camera.Near is { } near)
        {
            node["near"] = near;
        }

        if (camera.Far is { } far)
        {
            node["far"] = far;
        }

        return node;
    }

    // ---------------------------------------------------------------- load

    private static void LoadCaptures(VisualEffectAsset asset, JObject node, int version, List<VisualEffectValidationMessage> errors)
    {
        if (node[CapturesKey] is not { } token)
        {
            return;
        }

        if (version < VisualEffectAsset.CaptureVersion)
        {
            AddError(errors, CapturesKey, $"requires visual effect version {VisualEffectAsset.CaptureVersion}.");
        }

        if (token is not JObject capturesNode)
        {
            AddError(errors, CapturesKey, $"must be an object of image names and images, but is {Describe(token)}.");
            return;
        }

        foreach (JProperty property in capturesNode.Properties())
        {
            asset.Captures.Add(LoadCapture(property, errors));
        }
    }

    private static VisualEffectCapture LoadCapture(JProperty property, List<VisualEffectValidationMessage> errors)
    {
        string path = $"{CapturesKey}.{property.Name}";
        var capture = new VisualEffectCapture { Name = property.Name };
        if (ReadSettings(property.Value, path, errors, "a capture", "source", "targets", "group", "start_seconds", CameraKey,
                "transparent", "background", "update", "pixel_width", "pixel_height") is not { } node)
        {
            return capture;
        }

        if (ReadString(node, "source", path, errors) is var source && source != EntitiesSourceName && (source != null || node["source"] == null))
        {
            AddError(errors, Join(path, "source"), $"must be \"{EntitiesSourceName}\", but is {Describe(node["source"])}.");
        }

        ReadStringList(node, "targets", path, errors, capture.Targets);
        capture.Group = ReadString(node, "group", path, errors);
        capture.StartSeconds = ReadNumber(node, "start_seconds", path, errors) ?? 0.0;
        capture.Transparent = ReadBoolean(node, "transparent", path, errors) ?? false;
        capture.Background = ReadRgb(node, "background", path, errors);
        switch (ReadString(node, "update", path, errors))
        {
            case null:
            case "once":
                break;
            case "every_frame":
                capture.Update = VisualEffectCaptureUpdate.EveryFrame;
                break;
            case { } updateName:
                AddError(errors, Join(path, "update"), $"must be one of once, every_frame, but is \"{updateName}\".");
                break;
        }

        capture.PixelWidth = ReadInteger(node, "pixel_width", path, errors) ?? 0;
        capture.PixelHeight = ReadInteger(node, "pixel_height", path, errors) ?? 0;
        LoadCaptureCamera(capture, node, path, errors);
        return capture;
    }

    private static void LoadCaptureCamera(VisualEffectCapture capture, JObject captureNode, string path, List<VisualEffectValidationMessage> errors)
    {
        string cameraPath = Join(path, CameraKey);
        if (captureNode[CameraKey] is not { } token)
        {
            AddError(errors, cameraPath, "is missing.");
            return;
        }

        if (ReadSettings(token, cameraPath, errors, "the camera of a capture", "type", "anchor", "rotation_degrees", "width", "height", "near", "far") is not { } node)
        {
            return;
        }

        VisualEffectCaptureCamera camera = capture.Camera;
        switch (ReadString(node, "type", cameraPath, errors))
        {
            case null:
            case "declared":
                break;
            case "view":
                camera.Type = VisualEffectCaptureCameraType.View;
                break;
            case { } typeName:
                AddError(errors, Join(cameraPath, "type"), $"must be one of declared, view, but is \"{typeName}\".");
                break;
        }

        camera.Anchor = ReadAnchor(node, "anchor", cameraPath, errors);
        camera.RotationDegrees = ReadVector3(node, "rotation_degrees", cameraPath, errors) ?? Vector3.Zero;
        camera.Width = ReadFloat(node, "width", cameraPath, errors) ?? 0f;
        camera.Height = ReadFloat(node, "height", cameraPath, errors) ?? 0f;
        camera.Near = ReadFloat(node, "near", cameraPath, errors);
        camera.Far = ReadFloat(node, "far", cameraPath, errors);

        // The validator reports the values that change something; the same keys at their default are reported here.
        if (camera.Type == VisualEffectCaptureCameraType.View && node["rotation_degrees"] != null && camera.RotationDegrees == Vector3.Zero)
        {
            AddError(errors, Join(cameraPath, "rotation_degrees"), VisualEffectValidator.UnsupportedWithViewCamera);
        }

        if (capture.Update == VisualEffectCaptureUpdate.Once && node["anchor"] is JObject anchorNode && anchorNode["follow"] is JValue { Value: true })
        {
            AddError(errors, Join(cameraPath, "anchor.follow"), VisualEffectValidator.FollowNeedsEveryFrame);
        }
    }

    private static VisualEffectMeshSurface ReadSurface(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        switch (ReadString(node, SurfaceKey, path, errors))
        {
            case null:
            case "transparent":
                return VisualEffectMeshSurface.Transparent;
            case "opaque":
                return VisualEffectMeshSurface.Opaque;
            case { } name:
                AddError(errors, Join(path, SurfaceKey), $"must be one of transparent, opaque, but is \"{name}\".");
                return VisualEffectMeshSurface.Transparent;
        }
    }

    private static Vector3? ReadRgb(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] is not { } token)
        {
            return null;
        }

        if (token is JObject { Count: 3 } color
            && TryGetNumber(color["r"], out double r)
            && TryGetNumber(color["g"], out double g)
            && TryGetNumber(color["b"], out double b))
        {
            return new Vector3((float)r, (float)g, (float)b);
        }

        AddError(errors, Join(path, key), $"must be {{ \"r\", \"g\", \"b\" }}, three finite numbers, but is {Describe(token)}.");
        return null;
    }
}
