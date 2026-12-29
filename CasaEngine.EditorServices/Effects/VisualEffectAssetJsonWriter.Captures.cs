using CasaEngine.Framework.Effects;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using static CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer;

namespace CasaEngine.EditorServices.Effects;

// Writes the named images of an effect (ADR-0568).
public static partial class VisualEffectAssetJsonWriter
{
    private static bool UsesCapture(VisualEffectElement element)
        => element is VisualEffectMeshElement mesh && (mesh.TextureCapture != null || mesh.Surface != VisualEffectMeshSurface.Transparent)
            || GetAnyAnchor(element) is { Capture: not null }
            || element is IVisualEffectPathElement { EndAnchor.Capture: not null };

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
}
