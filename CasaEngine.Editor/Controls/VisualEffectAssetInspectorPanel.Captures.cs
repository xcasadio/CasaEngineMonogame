#nullable enable

using CasaEngine.Editor.Inspector;
using System;
using System.Collections.Generic;
using CasaEngine.EditorServices.Cutscenes;
using CasaEngine.EditorServices.Effects;
using CasaEngine.Framework.Effects;
using MGUI.Core.UI;
using MGUI.Core.UI.Containers;
using MGUI.Core.UI.Inspector;
using MGUI.Core.UI.Text;
using Microsoft.Xna.Framework;

namespace CasaEngine.Editor.Controls;

/// <summary>What an image of an effect shows (ADR-0568).</summary>
internal enum VisualEffectCaptureSubject
{
    Targets,
    Group,
}

/// <summary>Where the camera of an image is, or the centre of its frame.</summary>
internal enum VisualEffectCaptureAnchorSource
{
    Position,
    Target,
    Targets,
}

// The images of the effect (ADR-0568), and the rows of a mesh that shows one or stands on its frame.
internal sealed partial class VisualEffectAssetInspectorPanel
{
    private const string CapturesCategory = "captures";
    private const string DefaultCapturedGroup = "party";

    /// <summary>What each image shows in the preview, in the order of the images; empty without a preview.</summary>
    private readonly List<MGTextBlock> _captureDescriptions = [];

    internal bool AddCapture()
        => TryEdit("Add capture", () =>
        {
            VisualEffectAssetEditing.AddCapture(_asset!);
            return null;
        }, rebuildInspector: true);

    internal bool DuplicateCapture(int index)
        => TryEdit("Duplicate capture", () => VisualEffectAssetEditing.TryDuplicateCapture(_asset!, index) ? null : "There is no such capture.", rebuildInspector: true);

    internal bool RenameCapture(int index, string name)
        => TryEdit("Capture name", () => VisualEffectAssetEditing.TryRenameCapture(_asset!, index, name, out string error) ? null : error, rebuildInspector: true);

    internal bool RemoveCapture(int index)
        => TryEdit("Remove capture", () => VisualEffectAssetEditing.TryRemoveCapture(_asset!, index) ? null : "There is no such capture.", rebuildInspector: true);

    private VisualEffectCapture? CaptureAt(int index)
        => _asset != null && index >= 0 && index < _asset.Captures.Count ? _asset.Captures[index] : null;

    private void BuildCapturesCategory(InspectorBuilder builder)
    {
        var captures = builder.Category(CapturesCategory, "Captures");
        _captureDescriptions.Clear();
        if (_asset!.Captures.Count == 0)
        {
            captures.Header("none", "This effect takes no image of the scene.");
        }

        for (int index = 0; index < _asset.Captures.Count; index++)
        {
            BuildCapture(captures, index);
        }

        UpdateCaptureDescriptions();
        captures.CustomRow("add", CreateButton("Add capture", () => AddCapture(), preferredWidth: null), spansRow: true);
    }

    private void BuildCapture(InspectorNodeBuilder captures, int index)
    {
        VisualEffectCapture capture = _asset!.Captures[index];
        var group = captures.Group($"capture{index}", $"Capture {index + 1}  {capture.Name}");
        group.Property(
            "name",
            new InspectorProperty<string>(
                    () => CaptureAt(index)?.Name ?? string.Empty,
                    value =>
                    {
                        RenameCapture(index, value);
                        return true;
                    })
                .WithDefaultValue(string.Empty),
            "Name",
            "The name the meshes cite; renaming the capture renames their citations.");
        group.Property(
            "start",
            CaptureProperty(index, "Capture start", c => c.StartSeconds, (c, value) => c.StartSeconds = Math.Round(value, 6), 0.0)
                .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Maximum = 3600.0, Step = 0.05 }),
            "Start (s)",
            "When the image is taken. A mesh that shows it does not start before.");
        group.Property(
            "subject",
            CaptureProperty(index, "Capture subject", c => c.Group == null ? VisualEffectCaptureSubject.Targets : VisualEffectCaptureSubject.Group, (c, value) =>
            {
                bool isGroup = value == VisualEffectCaptureSubject.Group;
                c.Group = isGroup ? c.Group ?? DefaultCapturedGroup : null;
                c.Targets.Clear();
                if (!isGroup)
                {
                    c.Targets.Add("$target");
                }
            }, VisualEffectCaptureSubject.Targets, rebuild: true),
            "Shows",
            "Targets: the entities named below, with their children. Group: the members of a render group at that instant. Both are drawn even when they are hidden.");
        if (capture.Group == null)
        {
            group.Property(
                "targets",
                CaptureProperty(index, "Capture targets", c => string.Join(", ", c.Targets), (c, value) => SetList(c.Targets, value), string.Empty),
                "Targets",
                "Entity names or $roles, separated by commas.");
        }
        else
        {
            group.Property(
                "group",
                CaptureProperty(index, "Capture group", c => c.Group ?? string.Empty, (c, value) => c.Group = value.Trim(), string.Empty),
                "Group",
                "The name of a render group, as the Group of the Render Group components of the world writes it.");
        }

        group.Property(
            "update",
            CaptureProperty(index, "Capture update", c => c.Update, VisualEffectAssetEditing.SetCaptureUpdate, VisualEffectCaptureUpdate.Once, rebuild: true),
            "Update",
            "Once: the picture of one instant. Every frame: drawn again at each frame while a mesh shows it, at the cost of its entities each time.");
        group.Property(
            "transparent",
            CaptureProperty(index, "Capture transparent", c => c.Transparent, (c, value) =>
            {
                c.Transparent = value;
                c.Background = null;
            }, false, rebuild: true),
            "Transparent background",
            "On: only the entities are seen where a mesh shows the image. Their pixels are drawn twice.");
        if (!capture.Transparent)
        {
            group.Property(
                "background",
                CaptureProperty(index, "Capture background", c => c.Background ?? Vector3.Zero, (c, value) => c.Background = value == Vector3.Zero ? null : value, Vector3.Zero)
                    .WithEditorKey(InspectorEditorRegistry.ColorEditorKey),
                "Background");
        }

        group.Property("pixel_width", PixelProperty(index, "Capture pixel width", c => c.PixelWidth, (c, value) => c.PixelWidth = value), "Pixel width");
        group.Property(
            "pixel_height",
            PixelProperty(index, "Capture pixel height", c => c.PixelHeight, (c, value) => c.PixelHeight = value),
            "Pixel height",
            "As dense as the picture is seen: a coarser image looks blurred or flickers from near.");
        BuildCaptureCameraRows(group.Group("camera", "Camera"), index);
        if (_viewport != null)
        {
            var description = new MGTextBlock(_window, string.Empty) { WrapText = true, Opacity = 0.85f };
            _captureDescriptions.Add(description);
            group.CustomRow("shown", description, spansRow: true);
            group.CustomRow("picture", new VisualEffectCaptureThumbnail(_window, () => CaptureAt(index), _viewport.Playback.GetCaptureTexture), spansRow: true);
        }

        var buttons = new MGStackPanel(_window, Orientation.Horizontal) { Spacing = 4 };
        buttons.TryAddChild(CreateButton("Duplicate", () => DuplicateCapture(index), preferredWidth: null));
        buttons.TryAddChild(CreateButton("Remove capture", () => RemoveCapture(index), preferredWidth: null));
        group.CustomRow("actions", buttons, spansRow: true);
    }

    // Read again at each frame: the preview takes the images as it draws.
    private void UpdateCaptureDescriptions()
    {
        for (int index = 0; index < _captureDescriptions.Count; index++)
        {
            string text = CaptureAt(index) is { } capture ? FTTokenizer.EscapeMarkdown(_viewport!.DescribeCaptured(capture)) : string.Empty;
            if (!string.Equals(_captureDescriptions[index].Text, text, StringComparison.Ordinal))
            {
                _captureDescriptions[index].Text = text;
            }
        }
    }

    private void BuildPreviewCaptureRows(InspectorNodeBuilder preview)
    {
        preview.Property(
            "captured_stand_in",
            new InspectorProperty<VisualEffectCapturedStandIn>(
                    () => _previewCapturedStandIn,
                    value =>
                    {
                        _previewCapturedStandIn = value;
                        ApplyPreviewCapture();
                        return true;
                    })
                .WithDefaultValue(VisualEffectCapturedStandIn.Entity),
            "Captured stand-in",
            "What the images of the effect show here. Entity: the preview entity. Floor: a floor under the origin, for the roles an image names. For an image of a render group, the stand-in is put in that group. Not saved.");
        preview.Property(
            "hide_original",
            new InspectorProperty<bool>(
                    () => _previewHideOriginal,
                    value =>
                    {
                        _previewHideOriginal = value;
                        ApplyPreviewCapture();
                        return true;
                    })
                .WithDefaultValue(true),
            "Hide the original",
            "Hides the captured stand-in from the first image on, as the cutscene that plays the effect would: the effect does not do it. Not saved.");
    }

    private void ApplyPreviewCapture()
    {
        if (_viewport == null)
        {
            return;
        }

        _viewport.CapturedStandIn = _previewCapturedStandIn;
        _viewport.HideOriginal = _previewHideOriginal;
        RestartPreview(true);
        // The bones offered on a captured role are those of its stand-in.
        _inspectorRebuildPending = true;
        _highlightRefreshPending = true;
    }

    private void BuildCaptureCameraRows(InspectorNodeBuilder group, int index)
    {
        VisualEffectCaptureCamera camera = _asset!.Captures[index].Camera;
        group.Property(
            "type",
            CaptureProperty(index, "Capture camera", c => c.Camera.Type, VisualEffectAssetEditing.SetCaptureCameraType, VisualEffectCaptureCameraType.Declared, rebuild: true),
            "Type",
            "Declared: an orthographic camera placed below. View: the camera of the view, on a rectangle that faces it; a mesh can stand on this frame.");
        group.Property(
            "width",
            LengthProperty(index, "Capture width", c => c.Camera.Width, (c, value) => c.Camera.Width = value, VisualEffectAssetEditing.DefaultCaptureSize),
            "Width (m)");
        group.Property(
            "height",
            LengthProperty(index, "Capture height", c => c.Camera.Height, (c, value) => c.Camera.Height = value, VisualEffectAssetEditing.DefaultCaptureSize),
            "Height (m)",
            "What leaves the rectangle is cut.");
        if (camera.Type == VisualEffectCaptureCameraType.Declared)
        {
            group.Property(
                "rotation",
                CaptureProperty(index, "Capture rotation", c => c.Camera.RotationDegrees, (c, value) => c.Camera.RotationDegrees = RoundVector(value), Vector3.Zero),
                "Rotation (degrees)",
                "Without rotation the camera looks towards -Z. At -90 about X it looks down, and the top of the image is towards -Z.");
            group.Property(
                "near",
                LengthProperty(index, "Capture near plane", c => c.Camera.Near ?? 0f, (c, value) => c.Camera.Near = value, VisualEffectAssetEditing.DefaultCaptureNear),
                "Near (m)");
            group.Property(
                "far",
                LengthProperty(index, "Capture far plane", c => c.Camera.Far ?? 0f, (c, value) => c.Camera.Far = value, VisualEffectAssetEditing.DefaultCaptureFar),
                "Far (m)");
        }

        var anchor = group.Group(AnchorGroup, "Anchor");
        anchor.Property(
            "source",
            CaptureProperty(index, "Capture anchor source", c => GetCaptureAnchorSource(c.Camera.Anchor), (c, value) =>
            {
                var placed = new EffectAnchorData { Offset = c.Camera.Anchor?.Offset ?? Vector3.Zero, Follow = c.Camera.Anchor?.Follow ?? true };
                switch (value)
                {
                    case VisualEffectCaptureAnchorSource.Position:
                        placed.Position = Vector3.Zero;
                        break;
                    case VisualEffectCaptureAnchorSource.Target:
                        placed.Target = "$target";
                        break;
                    default:
                        placed.Targets.Add("$target");
                        break;
                }

                c.Camera.Anchor = placed;
            }, VisualEffectCaptureAnchorSource.Target, rebuild: true),
            "Place on",
            "Where the eye of a declared camera is, or the centre of the frame of the camera of the view.");
        if (camera.Anchor is { } data)
        {
            BuildPlaceRows(anchor, new AnchorRef(index, IsEnd: false, IsCapture: true), data);
        }
    }

    // What the format refuses is refused here with its reason, and the capture stays as it was.
    private InspectorProperty<T> CaptureProperty<T>(int index, string label, Func<VisualEffectCapture, T> read, Action<VisualEffectCapture, T> write, T defaultValue, bool rebuild = false)
        => new InspectorProperty<T>(
                () => CaptureAt(index) is { } capture ? read(capture) : defaultValue,
                value => TryEdit(
                    label,
                    () => VisualEffectAssetEditing.TryEditCapture(_asset!, index, capture => write(capture, value), out string error) ? null : error,
                    rebuild))
            .WithDefaultValue(defaultValue);

    private InspectorProperty<int> PixelProperty(int index, string label, Func<VisualEffectCapture, int> read, Action<VisualEffectCapture, int> write)
        => CaptureProperty(index, label, read, write, VisualEffectAssetEditing.DefaultCapturePixelSize)
            .WithMetadata(new InspectorPropertyMetadata { Minimum = VisualEffectCapture.MinPixelSize, Maximum = VisualEffectCapture.MaxPixelSize, Step = 16 });

    private InspectorProperty<float> LengthProperty(int index, string label, Func<VisualEffectCapture, float> read, Action<VisualEffectCapture, float> write, float defaultValue)
        => CaptureProperty(index, label, read, (capture, value) => write(capture, MathF.Round(value, 4)), defaultValue)
            .WithMetadata(new InspectorPropertyMetadata { Minimum = 0.0, Step = 0.1 });

    private static VisualEffectCaptureAnchorSource GetCaptureAnchorSource(EffectAnchorData? anchor)
        => anchor?.Position != null ? VisualEffectCaptureAnchorSource.Position
            : anchor is { Targets.Count: > 0 } ? VisualEffectCaptureAnchorSource.Targets
            : VisualEffectCaptureAnchorSource.Target;

    // ---- The mesh ------------------------------------------------------------------------------------------

    private void BuildMeshCaptureRows(InspectorNodeBuilder group, int index)
    {
        group.Property(
            "texture_capture",
            CaptureChoice(
                viewOnly: false,
                () => ElementAt<VisualEffectMeshElement>(index)?.TextureCapture,
                value => Edit("Mesh image", () =>
                {
                    if (ElementAt<VisualEffectMeshElement>(index) is { } mesh)
                    {
                        mesh.TextureCapture = value;
                    }
                })),
            "Image",
            "A capture of the effect shown in place of the texture of the model. The mesh is not drawn while the image is missing.");
        group.Property(
            "surface",
            new InspectorProperty<VisualEffectMeshSurface>(
                    () => ElementAt<VisualEffectMeshElement>(index)?.Surface ?? VisualEffectMeshSurface.Transparent,
                    value => TryEdit(
                        "Mesh surface",
                        () => VisualEffectAssetEditing.TrySetMeshSurface(_asset!, index, value, out string error) ? null : error,
                        rebuildInspector: true))
                .WithDefaultValue(VisualEffectMeshSurface.Transparent),
            "Surface",
            "Transparent: blended over the scene. Opaque: hides and is hidden as the scenery is, for a mesh that replaces the ground or overlaps itself.");
    }

    private void BuildCaptureAnchorRows(InspectorNodeBuilder anchor, int index)
    {
        anchor.Property(
            "capture",
            CaptureChoice(
                viewOnly: true,
                () => AnchorAt(index)?.Capture,
                value => TryEdit("Anchor capture", () =>
                {
                    if (value == null)
                    {
                        return "This anchor needs a capture: place the mesh on something else to leave its frame.";
                    }

                    if (AnchorAt(index) is { } data)
                    {
                        data.Capture = value;
                    }

                    return null;
                })),
            "Capture",
            "An image taken by the camera of the view. The mesh stands on its frame, where the image was last taken.");
        anchor.Property(
            "offset",
            AnchorProperty(index, "Anchor offset", a => a.Offset, (a, value) => a.Offset = RoundVector(value), Vector3.Zero),
            "Offset (m)",
            "In the frame of the image, from its centre: x to the right, y to the top, z towards the eye.");
    }

    private PreviewJointProperty CaptureChoice(bool viewOnly, Func<string?> read, Action<string?> write)
    {
        var names = new List<PreviewJoint>(_asset!.Captures.Count);
        foreach (VisualEffectCapture capture in _asset.Captures)
        {
            if (!viewOnly || capture.Camera.Type == VisualEffectCaptureCameraType.View)
            {
                names.Add(new PreviewJoint(capture.Name, names.Count, IsSkinBone: true));
            }
        }

        return new PreviewJointProperty(names, read, write);
    }

    private string? FindViewCapture()
        => _asset?.Captures.Find(capture => capture.Camera.Type == VisualEffectCaptureCameraType.View)?.Name;

    private string? GetCaptureAnchorRefusal(VisualEffectElement element)
        => element is not VisualEffectMeshElement mesh ? "Only a mesh stands on the frame of an image."
            : mesh.EndAnchor != null ? "The frame of an image is known when it is taken, so it cannot start a path: remove the end anchor first."
            : FindViewCapture() == null ? "Add a capture taken by the camera of the view first."
            : null;
}
