#nullable enable

using System.Globalization;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Rendering;
using Microsoft.Xna.Framework;

namespace CasaEngine.EditorServices.Effects;

// The images of an effect (ADR-0568) and what a mesh says of them.
public static partial class VisualEffectAssetEditing
{
    /// <summary>The side of a new image, in pixels, and of the square it shows, in metres.</summary>
    public const int DefaultCapturePixelSize = 512;
    public const float DefaultCaptureSize = 2f;

    /// <summary>The planes a declared camera gets, in metres; a new image is taken from above, half-way between them.</summary>
    public const float DefaultCaptureNear = 0.1f;
    public const float DefaultCaptureFar = 10f;

    /// <summary>
    /// Adds an image under a name no other has (<c>capture1</c>, <c>capture2</c>...): <c>$target</c> seen from above, taken once when the
    /// effect starts.
    /// </summary>
    public static VisualEffectCapture AddCapture(VisualEffectAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        var capture = new VisualEffectCapture
        {
            Name = GetFreeCaptureName(asset, "capture", asset.Captures.Count + 1),
            PixelWidth = DefaultCapturePixelSize,
            PixelHeight = DefaultCapturePixelSize,
            Camera =
            {
                Anchor = new EffectAnchorData { Target = "$target", Offset = new Vector3(0f, DefaultCaptureFar * 0.5f, 0f) },
                RotationDegrees = new Vector3(-90f, 0f, 0f),
                Width = DefaultCaptureSize,
                Height = DefaultCaptureSize,
                Near = DefaultCaptureNear,
                Far = DefaultCaptureFar,
            },
        };
        capture.Targets.Add("$target");
        asset.Captures.Add(capture);
        return capture;
    }

    /// <summary>Adds a copy of an image after it, under a name no other has. No element cites the copy.</summary>
    public static bool TryDuplicateCapture(VisualEffectAsset asset, int index)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.Captures.Count)
        {
            return false;
        }

        VisualEffectCapture copy = CopyCapture(asset.Captures[index]);
        copy.Name = GetFreeCaptureName(asset, copy.Name.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9'), 2);
        asset.Captures.Insert(index + 1, copy);
        return true;
    }

    /// <summary>
    /// Renames an image and the meshes that cite it. Refused for an empty name or a name another image has: the .vfx file keys the
    /// images by name.
    /// </summary>
    public static bool TryRenameCapture(VisualEffectAsset asset, int index, string name, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.Captures.Count)
        {
            error = "There is no such capture.";
            return false;
        }

        name = name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            error = "A capture needs a name.";
            return false;
        }

        for (int other = 0; other < asset.Captures.Count; other++)
        {
            if (other != index && asset.Captures[other].Name == name)
            {
                error = $"Another capture is already named '{name}'.";
                return false;
            }
        }

        string previous = asset.Captures[index].Name;
        foreach (VisualEffectElement element in asset.Elements)
        {
            if (element is not VisualEffectMeshElement mesh)
            {
                continue;
            }

            if (mesh.TextureCapture == previous)
            {
                mesh.TextureCapture = name;
            }

            if (mesh.Anchor?.Capture == previous)
            {
                mesh.Anchor.Capture = name;
            }
        }

        asset.Captures[index].Name = name;
        error = string.Empty;
        return true;
    }

    /// <summary>Removes an image. The meshes that cite it keep its name, which the validator then reports.</summary>
    public static bool TryRemoveCapture(VisualEffectAsset asset, int index)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.Captures.Count)
        {
            return false;
        }

        asset.Captures.RemoveAt(index);
        return true;
    }

    /// <summary>
    /// Changes an image, or refuses a value the format refuses in it: the image is left as it was and <paramref name="error"/> gives
    /// the reason. A problem the change gives to an element that cites the image is not refused: the validator reports it there.
    /// </summary>
    public static bool TryEditCapture(VisualEffectAsset asset, int index, Action<VisualEffectCapture> change, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(change);

        if (index < 0 || index >= asset.Captures.Count)
        {
            error = "There is no such capture.";
            return false;
        }

        VisualEffectCapture capture = asset.Captures[index];
        VisualEffectCapture trial = CopyCapture(capture);
        change(trial);
        trial.Name = capture.Name;
        return TryReplace(asset, $"captures.{capture.Name}", () => asset.Captures[index] = trial, () => asset.Captures[index] = capture, out error);
    }

    /// <summary>
    /// Gives <paramref name="capture"/> the camera <paramref name="type"/>. What the format refuses with the camera of the view is taken away, and a
    /// declared camera gets its planes back.
    /// </summary>
    public static void SetCaptureCameraType(VisualEffectCapture capture, VisualEffectCaptureCameraType type)
    {
        ArgumentNullException.ThrowIfNull(capture);

        VisualEffectCaptureCamera camera = capture.Camera;
        camera.Type = type;
        if (type == VisualEffectCaptureCameraType.View)
        {
            camera.RotationDegrees = Vector3.Zero;
            camera.Near = null;
            camera.Far = null;
            if (camera.Anchor is { } anchor)
            {
                anchor.InheritBoneRotation = false;
                ResetAnchorAxesIfUnusable(anchor);
            }
        }
        else
        {
            camera.Near ??= DefaultCaptureNear;
            camera.Far ??= DefaultCaptureFar;
        }
    }

    /// <summary>Sets how often <paramref name="capture"/> is drawn. An image taken once has a camera read once: <c>follow</c> goes back to its default.</summary>
    public static void SetCaptureUpdate(VisualEffectCapture capture, VisualEffectCaptureUpdate update)
    {
        ArgumentNullException.ThrowIfNull(capture);

        capture.Update = update;
        if (update == VisualEffectCaptureUpdate.Once && capture.Camera.Anchor is { } anchor)
        {
            anchor.Follow = true;
        }
    }

    /// <summary>
    /// Puts <paramref name="anchor"/>, the one of <paramref name="mesh"/>, on the frame of the image <paramref name="capture"/>. What the format refuses
    /// with this source goes back to its default, as with <see cref="SetCameraAnchor"/>.
    /// </summary>
    public static void SetCaptureAnchor(VisualEffectMeshElement mesh, EffectAnchorData anchor, string capture)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(anchor);

        ClearAnchorSource(anchor);
        anchor.Capture = capture;
        mesh.Facing = CameraFacingMode.None;
    }

    /// <summary>
    /// Sets how the mesh at <paramref name="index"/> is drawn, or refuses a value the format refuses with its blend, its tracks, its layer or its
    /// image: the element is left as it was and <paramref name="error"/> gives the reason.
    /// </summary>
    public static bool TrySetMeshSurface(VisualEffectAsset asset, int index, VisualEffectMeshSurface surface, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.Elements.Count || asset.Elements[index] is not VisualEffectMeshElement mesh)
        {
            error = "There is no mesh element at this place.";
            return false;
        }

        VisualEffectMeshSurface previous = mesh.Surface;
        return TryReplace(asset, $"elements[{index}]", () => mesh.Surface = surface, () => mesh.Surface = previous, out error);
    }

    private static string GetFreeCaptureName(VisualEffectAsset asset, string prefix, int number)
    {
        string name;
        do
        {
            name = prefix + number++.ToString(CultureInfo.InvariantCulture);
        }
        while (asset.Captures.Exists(capture => capture.Name == name));

        return name;
    }

    private static VisualEffectCapture CopyCapture(VisualEffectCapture source)
    {
        var copy = new VisualEffectCapture
        {
            Name = source.Name,
            Source = source.Source,
            Group = source.Group,
            StartSeconds = source.StartSeconds,
            Transparent = source.Transparent,
            Background = source.Background,
            Update = source.Update,
            PixelWidth = source.PixelWidth,
            PixelHeight = source.PixelHeight,
            Camera = new VisualEffectCaptureCamera
            {
                Type = source.Camera.Type,
                Anchor = CopyAnchor(source.Camera.Anchor),
                RotationDegrees = source.Camera.RotationDegrees,
                Width = source.Camera.Width,
                Height = source.Camera.Height,
                Near = source.Camera.Near,
                Far = source.Camera.Far,
            },
        };
        copy.Targets.AddRange(source.Targets);
        return copy;
    }

    /// <summary>
    /// The names of the roles the targets of the images reference (ADR-0568), without the prefix, each once, in order of first use: the
    /// entities the preview can replace by a floor.
    /// </summary>
    public static List<string> CollectCapturedRoles(VisualEffectAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        var roles = new List<string>();
        foreach (VisualEffectCapture capture in asset.Captures)
        {
            foreach (string target in capture.Targets)
            {
                AddRole(roles, target);
            }
        }

        return roles;
    }

    private static void AddCaptureRoles(List<string> roles, VisualEffectAsset asset)
    {
        foreach (VisualEffectCapture capture in asset.Captures)
        {
            foreach (string target in capture.Targets)
            {
                AddRole(roles, target);
            }

            if (capture.Camera.Anchor is { } anchor)
            {
                AddAnchorRoles(roles, anchor);
            }
        }
    }
}
