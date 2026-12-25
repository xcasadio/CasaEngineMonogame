using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Effects.Serialization;

/// <summary>
/// Reads and writes a <see cref="VisualEffectAsset"/> as JSON (ADR-0351). Each key is written only when it differs from its
/// default, so a file is written back as it was read. The reader never throws on malformed data: it keeps the valid part and
/// records each problem in <see cref="VisualEffectAsset.LoadErrors"/> under the path of the key, and the validator reports
/// them.
/// </summary>
public static partial class VisualEffectAssetJsonSerializer
{
    private const string BonePoseSampleKey = "bone_pose_sample";
    private const string DissolveNoiseCellsKey = "dissolve_noise_cells";
    private const string TrailTypeName = "trail";
    private const string GroupTintTypeName = "group_tint";
    private const string ScreenVeilTypeName = "screen_veil";
    private const string RenderLayerKey = "render_layer";
    private const string BackgroundPriorityKey = "background_priority";
    private const string MorphKey = "morph";
    private const string FacingKey = "facing";
    private const string CameraKey = "camera";
    private const string EndAnchorKey = "end_anchor";
    private const string PathKey = "path";

    public static void Save(VisualEffectAsset asset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(node);

        node["id"] = asset.Id.ToString();
        node["name"] = asset.Name;
        node["type"] = nameof(VisualEffectAsset);
        int version = asset.Elements.Exists(static element => element is VisualEffectParticlesElement { VelocityFrame: not null })
            ? VisualEffectAsset.VelocityFrameVersion
            : asset.Elements.Exists(UsesExtendedPlacement)
                ? VisualEffectAsset.ExtendedAnchorVersion
                : VisualEffectAsset.LegacyWriteVersion;
        if (asset.Elements.Exists(static element => element is
                VisualEffectMeshElement { Anchor.BonePoseSample: EffectBonePoseSample.StepStart }
                or VisualEffectParticlesElement { Anchor.BonePoseSample: EffectBonePoseSample.StepStart }))
        {
            version = VisualEffectAsset.BonePoseSampleVersion;
        }

        if (asset.Elements.Exists(static element => element is VisualEffectTrailElement))
        {
            version = VisualEffectAsset.TrailVersion;
        }

        if (asset.Elements.Exists(UsesMeshMotion))
        {
            version = VisualEffectAsset.MeshMotionVersion;
        }

        if (asset.BoneWalks.Count > 0 || asset.Elements.Exists(UsesAnchorDraw))
        {
            version = VisualEffectAsset.AnchorDrawVersion;
        }

        if (asset.Elements.Exists(UsesDissolve))
        {
            version = VisualEffectAsset.DissolveVersion;
        }

        if (asset.Elements.Exists(UsesPlacement))
        {
            version = VisualEffectAsset.PlacementVersion;
        }

        if (asset.Elements.Exists(UsesParticleColor))
        {
            version = VisualEffectAsset.ParticleColorVersion;
        }

        if (asset.Elements.Exists(static element => element is VisualEffectGroupTintElement))
        {
            version = VisualEffectAsset.GroupTintVersion;
        }

        if (asset.Elements.Exists(static element => element is VisualEffectScreenVeilElement))
        {
            version = VisualEffectAsset.ScreenVeilVersion;
        }

        if (asset.Elements.Exists(static element => element.Tracks.Exists(static track => UsesKeyCurves(track.Track))))
        {
            version = VisualEffectAsset.KeyCurveVersion;
        }

        if (asset.Elements.Exists(UsesElementView))
        {
            version = VisualEffectAsset.ElementViewVersion;
        }

        // The last one wins: the newest version stays after the others.
        if (asset.Captures.Count > 0 || asset.Elements.Exists(UsesCapture))
        {
            version = VisualEffectAsset.CaptureVersion;
        }

        node["version"] = version;
        node["schema_version"] = version;
        node["duration_seconds"] = asset.DurationSeconds;

        if (asset.Seed != VisualEffectAsset.DefaultSeed)
        {
            node["seed"] = asset.Seed;
        }

        if (asset.Parameters.Count > 0)
        {
            var parameters = new JObject();
            for (int index = 0; index < asset.Parameters.Count; index++)
            {
                parameters[asset.Parameters[index].Name] = asset.Parameters[index].DefaultValue;
            }

            node["parameters"] = parameters;
        }

        if (asset.BoneWalks.Count > 0)
        {
            var walks = new JObject();
            for (int index = 0; index < asset.BoneWalks.Count; index++)
            {
                walks[asset.BoneWalks[index].Name] = SaveBoneWalk(asset.BoneWalks[index]);
            }

            node["bone_walks"] = walks;
        }

        if (asset.Captures.Count > 0)
        {
            node[CapturesKey] = SaveCaptures(asset.Captures);
        }

        if (asset.Elements.Count > 0)
        {
            var elements = new JArray();
            for (int index = 0; index < asset.Elements.Count; index++)
            {
                elements.Add(SaveElement(asset.Elements[index]));
            }

            node["elements"] = elements;
        }
    }

    public static void Load(VisualEffectAsset asset, JObject node)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(node);

        int version = node["version"]?.GetInt32() ?? VisualEffectAsset.LegacyWriteVersion;
        if (!CanMigrate(version))
        {
            throw new InvalidOperationException($"Visual effect asset version {version} is newer than supported version {VisualEffectAsset.CurrentVersion}.");
        }

        asset.Version = VisualEffectAsset.CurrentVersion;
        asset.Parameters.Clear();
        asset.BoneWalks.Clear();
        asset.Captures.Clear();
        asset.Elements.Clear();
        asset.LoadErrors.Clear();
        List<VisualEffectValidationMessage> errors = asset.LoadErrors;

        ValidateBonePoseSampleKeys(node, version, errors);
        asset.DurationSeconds = ReadNumber(node, "duration_seconds", string.Empty, errors) ?? 1.0;
        asset.Seed = ReadSeed(node, errors) ?? VisualEffectAsset.DefaultSeed;
        LoadParameters(asset, node, errors);
        LoadBoneWalks(asset, node, version, errors);
        LoadCaptures(asset, node, version, errors);

        if (node["elements"] is not { } elementsToken)
        {
            return;
        }

        if (elementsToken is not JArray elementsNode)
        {
            AddError(errors, "elements", $"must be an array, but is {Describe(elementsToken)}.");
            return;
        }

        for (int index = 0; index < elementsNode.Count; index++)
        {
            string path = $"elements[{index}]";
            if (elementsNode[index] is not JObject elementNode)
            {
                AddError(errors, path, $"must be an object, but is {Describe(elementsNode[index])}.");
                continue;
            }

            VisualEffectElement? element = LoadElement(elementNode, path, errors);
            if (elementNode["velocity_frame"] != null)
            {
                string framePath = Join(path, "velocity_frame");
                if (element is not VisualEffectParticlesElement)
                {
                    AddError(errors, framePath, "is only supported on particles elements.");
                }

                if (version < VisualEffectAsset.VelocityFrameVersion)
                {
                    AddError(errors, framePath, "requires visual effect version 3.");
                }
            }

            if (element is VisualEffectTrailElement && version < VisualEffectAsset.TrailVersion)
            {
                AddError(errors, Join(path, "type"), "trail requires visual effect version 5.");
            }

            if (element != null && version < VisualEffectAsset.MeshMotionVersion)
            {
                if (element.FindTrack(VisualEffectProperty.Rotation) != null)
                {
                    AddError(errors, Join(path, "tracks.rotation"), "requires visual effect version 6.");
                }

                if (element is VisualEffectMeshElement { Flipbook: not null })
                {
                    AddError(errors, Join(path, "flipbook"), "requires visual effect version 6.");
                }
            }

            if (element != null && version < VisualEffectAsset.AnchorDrawVersion && GetAnchor(element) is { } anchor)
            {
                if (anchor.BoneWalk != null)
                {
                    AddError(errors, Join(path, "anchor.bone_walk"), "requires visual effect version 7.");
                }

                if (anchor.UsesRootAxes)
                {
                    AddError(errors, Join(path, "anchor"), "inherit_bone_rotation and offset_in_bone_space without a bone require visual effect version 7.");
                }
            }

            ValidateDissolveKeys(element, elementNode, path, version, errors);

            if (element != null && version < VisualEffectAsset.PlacementVersion)
            {
                if (GetAnyAnchor(element) is { Axes: not EffectAnchorAxes.Bone })
                {
                    AddError(errors, Join(path, "anchor.axes"), "requires visual effect version 9.");
                }

                if (element.FindTrack(VisualEffectProperty.Position) != null)
                {
                    AddError(errors, Join(path, "tracks.position"), "requires visual effect version 9.");
                }
            }

            if (element != null && version < VisualEffectAsset.ParticleColorVersion && UsesParticleColor(element))
            {
                AddError(errors, Join(path, "tracks.color"), "on a particles element requires visual effect version 10.");
            }

            if (element is VisualEffectGroupTintElement && version < VisualEffectAsset.GroupTintVersion)
            {
                AddError(errors, Join(path, "type"), "group_tint requires visual effect version 11.");
            }

            if (element is VisualEffectScreenVeilElement && version < VisualEffectAsset.ScreenVeilVersion)
            {
                AddError(errors, Join(path, "type"), "screen_veil requires visual effect version 11.");
            }

            if (element != null && version < VisualEffectAsset.KeyCurveVersion)
            {
                foreach (VisualEffectPropertyTrack track in element.Tracks)
                {
                    if (UsesKeyCurves(track.Track))
                    {
                        AddError(errors, Join(path, $"tracks.{VisualEffectProperties.GetName(track.Property)}"), "an interpolation on a key, accelerate and decelerate require visual effect version 11.");
                    }
                }
            }

            if (element != null)
            {
                ValidateElementViewKeys(element, elementNode, path, version, errors);
                ValidateCaptureKeys(element, elementNode, path, version, errors);
                if (version < VisualEffectAsset.ExtendedAnchorVersion && UsesExtendedPlacement(element))
                {
                    AddError(errors, Join(path, "anchor"), "bone rotation, bone-space offsets and ground projection require visual effect version 2.");
                }

                asset.Elements.Add(element);
            }
        }
    }

    public static bool CanMigrate(int version)
        => version > 0 && version <= VisualEffectAsset.CurrentVersion;

    // ADR-0384: a rotation track (on any element, so that the validator reports it where it is not allowed) or a mesh flipbook.
    private static bool UsesMeshMotion(VisualEffectElement element)
        => element.FindTrack(VisualEffectProperty.Rotation) != null || element is VisualEffectMeshElement { Flipbook: not null };

    // ADR-0385: an anchor on the rigid axes of the target root, or one that draws its bone from a bone walk.
    private static bool UsesAnchorDraw(VisualEffectElement element)
        => GetAnchor(element) is { } anchor && (anchor.BoneWalk != null || anchor.UsesRootAxes);

    // ADR-0396: an anchor that takes its axes from another source than its bone, or a position track (on any element, so that the
    // validator reports them where they are not allowed).
    private static bool UsesPlacement(VisualEffectElement element)
        => GetAnyAnchor(element) is { Axes: not EffectAnchorAxes.Bone } || element.FindTrack(VisualEffectProperty.Position) != null;

    // ADR-0397: the colour track of a particles element (a mesh and a trail have had theirs since version 1 and 5).
    private static bool UsesParticleColor(VisualEffectElement element)
        => element is VisualEffectParticlesElement && element.FindTrack(VisualEffectProperty.Color) != null;

    // ADR-0415: a mesh in the background layer. ADR-0410: a mesh that plays a morph clip. ADR-0412: a mesh that faces the camera, an
    // anchor in its frame. ADR-0411: a second anchor and its path. ADR-0414: a texture offset track (on any element, so that the validator reports it where it is not allowed).
    private static bool UsesElementView(VisualEffectElement element)
        => element is VisualEffectMeshElement mesh && (mesh.RenderLayer != MeshRenderLayer.Default || mesh.BackgroundPriority != 0 || mesh.Morph != null
                || mesh.Facing != CameraFacingMode.None)
            || GetAnyAnchor(element) is { Camera: not null }
            || element is IVisualEffectPathElement { EndAnchor: not null } or IVisualEffectPathElement { Path: not null }
            || element.FindTrack(VisualEffectProperty.UvOffset) != null
            || element.FindTrack(VisualEffectProperty.PathProgress) != null;

    // The keys of version 12, read from the file: a key at its default value is refused in an older version too, and a key on an
    // element that does not take it is reported instead of being ignored.
    private static void ValidateElementViewKeys(VisualEffectElement element, JObject elementNode, string path, int version, List<VisualEffectValidationMessage> errors)
    {
        ValidateElementViewKey(elementNode, RenderLayerKey, path, version, errors, element is VisualEffectMeshElement, "mesh");
        ValidateElementViewKey(elementNode, BackgroundPriorityKey, path, version, errors, element is VisualEffectMeshElement, "mesh");
        ValidateElementViewKey(elementNode, MorphKey, path, version, errors, element is VisualEffectMeshElement, "mesh");
        ValidateElementViewKey(elementNode, FacingKey, path, version, errors, element is VisualEffectMeshElement, "mesh");
        ValidateElementViewKey(elementNode, EndAnchorKey, path, version, errors, element is IVisualEffectPathElement, "mesh and particles");
        ValidateElementViewKey(elementNode, PathKey, path, version, errors, element is IVisualEffectPathElement, "mesh and particles");
        if (elementNode["anchor"] is JObject anchorNode)
        {
            ValidateElementViewKey(anchorNode, CameraKey, Join(path, "anchor"), version, errors,
                element is VisualEffectMeshElement or VisualEffectParticlesElement, "mesh and particles");
        }

        if (version < VisualEffectAsset.ElementViewVersion && element.FindTrack(VisualEffectProperty.UvOffset) != null)
        {
            AddError(errors, Join(path, "tracks.uv_offset"), "requires visual effect version 12.");
        }

        if (version < VisualEffectAsset.ElementViewVersion && element.FindTrack(VisualEffectProperty.PathProgress) != null)
        {
            AddError(errors, Join(path, "tracks.path_progress"), "requires visual effect version 12.");
        }
    }

    private static void ValidateElementViewKey(JObject node, string key, string path, int version, List<VisualEffectValidationMessage> errors, bool allowed, string allowedOn)
        => ValidateVersionedKey(node, key, path, version, VisualEffectAsset.ElementViewVersion, errors, allowed, allowedOn);

    private static void ValidateVersionedKey(
        JObject node, string key, string path, int version, int requiredVersion, List<VisualEffectValidationMessage> errors, bool allowed, string allowedOn)
    {
        if (node[key] == null)
        {
            return;
        }

        if (!allowed)
        {
            AddError(errors, Join(path, key), $"is only supported on {allowedOn} elements.");
        }

        if (version < requiredVersion)
        {
            AddError(errors, Join(path, key), $"requires visual effect version {requiredVersion}.");
        }
    }

    private static EffectAnchorData? GetAnyAnchor(VisualEffectElement element)
        => element is VisualEffectTrailElement trail ? trail.Anchor : GetAnchor(element);

    private static EffectAnchorData? GetAnchor(VisualEffectElement element)
        => element switch
        {
            VisualEffectMeshElement mesh => mesh.Anchor,
            VisualEffectParticlesElement particles => particles.Anchor,
            _ => null,
        };

    private static bool UsesDissolve(VisualEffectElement element)
        => element is VisualEffectBoundMeshesElement { DissolveNoiseCells: not SkinnedDissolve.DefaultNoiseCells }
            || element.Tracks.Exists(static track => VisualEffectProperties.IsDissolve(track.Property));

    private static void ValidateDissolveKeys(VisualEffectElement element, JObject elementNode, string path, int version, List<VisualEffectValidationMessage> errors)
    {
        if (elementNode[DissolveNoiseCellsKey] != null)
        {
            string cellsPath = Join(path, DissolveNoiseCellsKey);
            if (element is not (null or VisualEffectBoundMeshesElement))
            {
                AddError(errors, cellsPath, "is only supported on bound_meshes elements.");
            }

            if (version < VisualEffectAsset.DissolveVersion)
            {
                AddError(errors, cellsPath, "requires visual effect version 8.");
            }
        }

        if (element == null || version >= VisualEffectAsset.DissolveVersion)
        {
            return;
        }

        for (int index = 0; index < element.Tracks.Count; index++)
        {
            VisualEffectProperty property = element.Tracks[index].Property;
            if (VisualEffectProperties.IsDissolve(property))
            {
                AddError(errors, Join(Join(path, "tracks"), VisualEffectProperties.GetName(property)), "requires visual effect version 8.");
            }
        }
    }

    private static bool UsesExtendedPlacement(VisualEffectElement element)
        => element is VisualEffectMeshElement { Anchor.HasExtendedPlacement: true }
            or VisualEffectParticlesElement { Anchor.HasExtendedPlacement: true };

    private static void ValidateBonePoseSampleKeys(JObject node, int version, List<VisualEffectValidationMessage> errors)
    {
        JToken? elements = node["elements"];
        JToken? parameters = node["parameters"];
        foreach (JToken token in node.Descendants())
        {
            if (token is not JProperty { Name: BonePoseSampleKey } property || ReferenceEquals(property.Parent, parameters))
            {
                continue;
            }

            if (property.Parent?.Parent is not JProperty { Name: "anchor" or EndAnchorKey, Parent: JObject element }
                || elements is not JArray || !ReferenceEquals(element.Parent, elements)
                || element["type"] is not JValue { Value: "mesh" or "particles" or TrailTypeName })
            {
                AddError(errors, property.Path, "is only supported in the anchor of mesh, particles and trail elements.");
            }
            else if (version < VisualEffectAsset.BonePoseSampleVersion)
            {
                AddError(errors, property.Path, "requires visual effect version 4.");
            }
        }
    }

    // ---------------------------------------------------------------- save

    private static JObject SaveElement(VisualEffectElement element)
    {
        var node = new JObject { ["type"] = SaveElementType(element.Type) };
        if (element.Name.Length > 0)
        {
            node["name"] = element.Name;
        }

        if (element.StartSeconds != 0.0)
        {
            node["start_seconds"] = element.StartSeconds;
        }

        if (element.EndSeconds is { } end)
        {
            node["end_seconds"] = end;
        }

        switch (element)
        {
            case VisualEffectMeshElement mesh:
                if (mesh.ModelAssetId != Guid.Empty)
                {
                    node["model"] = mesh.ModelAssetId.ToString();
                }

                if (mesh.Blend != RiggedMaterialBlendMode.Alpha)
                {
                    node["blend"] = VisualEffectProperties.GetBlendName(mesh.Blend);
                }

                if (mesh.DoubleSided)
                {
                    node["double_sided"] = true;
                }

                if (mesh.RotationDegrees != Vector3.Zero)
                {
                    node["rotation_degrees"] = SaveVector3(mesh.RotationDegrees);
                }

                if (mesh.Anchor != null)
                {
                    node["anchor"] = SaveAnchor(mesh.Anchor);
                }

                SaveEndAnchorAndPath(node, mesh);

                if (mesh.Flipbook != null)
                {
                    node["flipbook"] = SaveMeshFlipbook(mesh.Flipbook);
                }

                if (mesh.RenderLayer != MeshRenderLayer.Default)
                {
                    node[RenderLayerKey] = GetRenderLayerName(mesh.RenderLayer);
                }

                if (mesh.BackgroundPriority != 0)
                {
                    node[BackgroundPriorityKey] = mesh.BackgroundPriority;
                }

                if (mesh.Morph != null)
                {
                    node[MorphKey] = SaveMeshMorph(mesh.Morph);
                }

                if (mesh.Facing != CameraFacingMode.None)
                {
                    node[FacingKey] = GetFacingName(mesh.Facing);
                }

                if (mesh.TextureCapture != null)
                {
                    node[TextureCaptureKey] = mesh.TextureCapture;
                }

                if (mesh.Surface != VisualEffectMeshSurface.Transparent)
                {
                    node[SurfaceKey] = GetSurfaceName(mesh.Surface);
                }

                break;
            case VisualEffectParticlesElement particles:
                if (particles.ParticleAssetId != Guid.Empty)
                {
                    node["particle"] = particles.ParticleAssetId.ToString();
                }

                if (particles.CameraOffsetParameter != null)
                {
                    node["camera_offset_parameter"] = particles.CameraOffsetParameter;
                }

                if (particles.Anchor != null)
                {
                    node["anchor"] = SaveAnchor(particles.Anchor);
                }

                SaveEndAnchorAndPath(node, particles);

                if (particles.VelocityFrame is { } frame)
                {
                    var frameNode = new JObject { ["target"] = frame.Target };
                    if (frame.ChildPath != null)
                    {
                        frameNode["child_path"] = frame.ChildPath;
                    }

                    if (frame.Bone != null)
                    {
                        frameNode["bone"] = frame.Bone;
                    }

                    if (!frame.Follow)
                    {
                        frameNode["follow"] = false;
                    }

                    node["velocity_frame"] = frameNode;
                }

                break;
            case VisualEffectBoundMeshesElement bound:
                if (bound.Target.Length > 0)
                {
                    node["target"] = bound.Target;
                }

                if (bound.ChildPath != null)
                {
                    node["child_path"] = bound.ChildPath;
                }

                if (bound.ComponentNameFilter != null)
                {
                    node["component_filter"] = bound.ComponentNameFilter;
                }

                if (bound.KeepAtEnd)
                {
                    node["keep_at_end"] = true;
                }

                if (bound.DissolveNoiseCells != SkinnedDissolve.DefaultNoiseCells)
                {
                    node[DissolveNoiseCellsKey] = bound.DissolveNoiseCells;
                }

                break;
            case VisualEffectTrailElement trail:
                SaveTrail(trail, node);
                break;
            case VisualEffectGroupTintElement groupTint:
                if (groupTint.Group.Length > 0)
                {
                    node["group"] = groupTint.Group;
                }

                break;
            case VisualEffectScreenVeilElement veil:
                // An undefined value is written as the number the reader refuses, so the file shows what is wrong.
                if (veil.Blend != SpriteBlendMode.AlphaBlend)
                {
                    node["blend"] = VisualEffectScreenVeilElement.GetBlendName(veil.Blend) is { } blend ? new JValue(blend) : new JValue((int)veil.Blend);
                }

                if (veil.Layer != ScreenEffectLayer.BelowUI)
                {
                    node["layer"] = VisualEffectScreenVeilElement.GetLayerName(veil.Layer) is { } layer ? new JValue(layer) : new JValue((int)veil.Layer);
                }

                if (veil.SortOrder is { } sortOrder)
                {
                    node["sort_order"] = sortOrder;
                }

                break;
        }

        if (element.Tracks.Count > 0)
        {
            var tracks = new JObject();
            for (int index = 0; index < element.Tracks.Count; index++)
            {
                VisualEffectPropertyTrack entry = element.Tracks[index];
                tracks[VisualEffectProperties.GetName(entry.Property)] = SaveTrack(entry.Property, entry.Track);
            }

            node["tracks"] = tracks;
        }

        return node;
    }

    private static string SaveElementType(VisualEffectElementType type)
    {
        return type switch
        {
            VisualEffectElementType.Mesh => "mesh",
            VisualEffectElementType.Particles => "particles",
            VisualEffectElementType.BoundMeshes => "bound_meshes",
            VisualEffectElementType.Trail => TrailTypeName,
            VisualEffectElementType.GroupTint => GroupTintTypeName,
            VisualEffectElementType.ScreenVeil => ScreenVeilTypeName,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown element type."),
        };
    }

    private static void SaveTrail(VisualEffectTrailElement trail, JObject node)
    {
        if (trail.Anchor != null)
        {
            node["anchor"] = SaveAnchor(trail.Anchor);
        }

        node["base"] = SaveVector3(trail.Base);
        node["tip"] = SaveVector3(trail.Tip);
        if (trail.TextureAssetId is { } texture)
        {
            node["texture"] = texture.ToString();
        }

        if (trail.UvRect != VisualEffectUvRect.Full)
        {
            node["uv_rect"] = new JObject
            {
                ["u0"] = trail.UvRect.U0,
                ["v0"] = trail.UvRect.V0,
                ["u1"] = trail.UvRect.U1,
                ["v1"] = trail.UvRect.V1,
            };
        }

        if (trail.TextureMode != VisualEffectTrailTextureMode.Stretch)
        {
            node["texture_mode"] = GetTextureModeName(trail.TextureMode);
        }

        node["segment_lifetime_seconds"] = trail.SegmentLifetimeSeconds;
        if (trail.MaxSamples != VisualEffectTrailElement.DefaultMaxSamples)
        {
            node["max_samples"] = trail.MaxSamples;
        }

        if (trail.Blend != RiggedMaterialBlendMode.Alpha)
        {
            node["blend"] = VisualEffectProperties.GetBlendName(trail.Blend);
        }

        if (trail.AgeColorStart.HasValue || trail.AgeColorEnd.HasValue)
        {
            var ageColor = new JObject();
            if (trail.AgeColorStart is { } start)
            {
                ageColor["start"] = SaveColor(start);
            }

            if (trail.AgeColorEnd is { } end)
            {
                ageColor["end"] = SaveColor(end);
            }

            node["age_color"] = ageColor;
        }
    }

    private static JObject SaveMeshFlipbook(VisualEffectMeshFlipbook flipbook)
    {
        var node = new JObject();
        if (flipbook.Columns != 1)
        {
            node["columns"] = flipbook.Columns;
        }

        if (flipbook.Rows != 1)
        {
            node["rows"] = flipbook.Rows;
        }

        if (flipbook.CellsPerPage is { } cells)
        {
            node["cells_per_page"] = cells;
        }

        if (flipbook.FramesPerPage is { } frames)
        {
            node["frames_per_page"] = frames;
        }

        node["frames_per_second"] = flipbook.FramesPerSecond;
        if (flipbook.StartFrame != 0)
        {
            node["start_frame"] = flipbook.StartFrame;
        }

        return node;
    }

    private static JObject SaveMeshMorph(VisualEffectMeshMorph morph)
    {
        var node = new JObject { ["clip"] = morph.Clip };
        if (morph.Speed != 1.0)
        {
            node["speed"] = morph.Speed;
        }

        if (morph.Loop)
        {
            node["loop"] = true;
        }

        if (morph.StartSeconds != 0.0)
        {
            node["start_seconds"] = morph.StartSeconds;
        }

        return node;
    }

    /// <summary>The name of a render layer in a <c>.vfx</c> file, the one of the model components.</summary>
    public static string GetFacingName(CameraFacingMode facing)
    {
        return facing switch
        {
            CameraFacingMode.None => "none",
            CameraFacingMode.CameraPlane => "camera_plane",
            CameraFacingMode.CameraPosition => "camera_position",
            CameraFacingMode.CameraYaw => "camera_yaw",
            _ => throw new ArgumentOutOfRangeException(nameof(facing), facing, "Unknown facing."),
        };
    }

    public static string GetCameraUnitName(EffectCameraUnit unit)
    {
        return unit switch
        {
            EffectCameraUnit.Meters => "meters",
            EffectCameraUnit.ViewHeight => "view_height",
            EffectCameraUnit.View => "view",
            _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "Unknown camera unit."),
        };
    }

    public static string GetRenderLayerName(MeshRenderLayer layer)
    {
        return layer switch
        {
            MeshRenderLayer.Default => "default",
            MeshRenderLayer.Background => "background",
            _ => throw new ArgumentOutOfRangeException(nameof(layer), layer, "Unknown render layer."),
        };
    }

    /// <summary>The name of a texture mode in a <c>.vfx</c> file.</summary>
    public static string GetTextureModeName(VisualEffectTrailTextureMode mode)
    {
        return mode switch
        {
            VisualEffectTrailTextureMode.Stretch => "stretch",
            VisualEffectTrailTextureMode.RepeatPerSegment => "repeat_per_segment",
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown trail texture mode."),
        };
    }

    private static JObject SaveColor(Vector4 color)
    {
        return new JObject
        {
            ["r"] = color.X,
            ["g"] = color.Y,
            ["b"] = color.Z,
            ["a"] = color.W,
        };
    }

    private static void SaveEndAnchorAndPath(JObject node, IVisualEffectPathElement element)
    {
        if (element.EndAnchor != null)
        {
            node[EndAnchorKey] = SaveAnchor(element.EndAnchor);
        }

        if (element.Path != null)
        {
            node[PathKey] = SavePath(element.Path);
        }
    }

    private static JObject SavePath(EffectPathData way)
    {
        var node = new JObject();
        if (way.Speed is { } speed)
        {
            node["speed"] = speed;
        }

        if (way.AtArrival != EffectPathArrival.Hold)
        {
            node["at_arrival"] = "end";
        }

        if (way.Orient != EffectPathOrientation.None)
        {
            node["orient"] = "along";
        }

        if (way.Arc is { } arc)
        {
            var arcNode = new JObject();
            SaveUnlessZero(arcNode, "side", arc.Side);
            SaveUnlessZero(arcNode, "up", arc.Up);
            if (arc.ScaleByParameter != null)
            {
                arcNode["scale_by"] = arc.ScaleByParameter;
            }

            node["arc"] = arcNode;
        }

        if (way.Wave is { } wave)
        {
            var waveNode = new JObject();
            SaveUnlessZero(waveNode, "side", wave.Side);
            SaveUnlessZero(waveNode, "up", wave.Up);
            waveNode["frequency_hz"] = wave.FrequencyHz;
            SaveUnlessZero(waveNode, "phase_degrees", wave.PhaseDegrees);
            if (wave.Taper)
            {
                waveNode["taper"] = true;
            }

            if (wave.ScaleByParameter != null)
            {
                waveNode["scale_by"] = wave.ScaleByParameter;
            }

            node["wave"] = waveNode;
        }

        return node;
    }

    private static void SaveUnlessZero(JObject node, string key, float value)
    {
        if (value != 0f)
        {
            node[key] = value;
        }
    }

    private static JObject SaveCameraAnchor(EffectCameraAnchorData camera)
    {
        var node = new JObject { ["distance"] = camera.Distance };
        if (camera.Unit != EffectCameraUnit.Meters)
        {
            node["unit"] = GetCameraUnitName(camera.Unit);
        }

        return node;
    }

    private static JObject SaveAnchor(EffectAnchorData anchor)
    {
        var node = new JObject();
        if (anchor.Position is { } position)
        {
            node["position"] = SaveVector3(position);
        }

        if (anchor.Target != null)
        {
            node["target"] = anchor.Target;
        }

        if (anchor.ChildPath != null)
        {
            node["child_path"] = anchor.ChildPath;
        }

        if (anchor.Targets.Count > 0)
        {
            node["targets"] = new JArray(anchor.Targets);
        }

        if (anchor.Camera is { } camera)
        {
            node[CameraKey] = SaveCameraAnchor(camera);
        }

        if (anchor.Capture != null)
        {
            node[CaptureKey] = anchor.Capture;
        }

        if (anchor.Bone != null)
        {
            node["bone"] = anchor.Bone;
        }

        if (anchor.BoneWalk != null)
        {
            node["bone_walk"] = anchor.BoneWalk;
        }

        if (anchor.BonePoseSample != EffectBonePoseSample.CurrentLogicalPose)
        {
            node[BonePoseSampleKey] = anchor.BonePoseSample == EffectBonePoseSample.StepStart
                ? "step_start"
                : throw new ArgumentOutOfRangeException(nameof(anchor.BonePoseSample), anchor.BonePoseSample, "Unknown bone pose sample.");
        }

        if (anchor.InheritBoneRotation)
        {
            node["inherit_bone_rotation"] = true;
        }

        if (anchor.Axes != EffectAnchorAxes.Bone)
        {
            node["axes"] = anchor.Axes switch
            {
                EffectAnchorAxes.Root => "root",
                EffectAnchorAxes.RootYaw => "root_yaw",
                _ => throw new ArgumentOutOfRangeException(nameof(anchor.Axes), anchor.Axes, "Unknown anchor axes."),
            };
        }

        if (anchor.OffsetInBoneSpace)
        {
            node["offset_in_bone_space"] = true;
        }

        if (anchor.GroundHeight is { } height)
        {
            node["ground_height"] = height;
        }

        if (anchor.Offset != Vector3.Zero)
        {
            node["offset"] = SaveVector3(anchor.Offset);
        }

        if (!anchor.Follow)
        {
            node["follow"] = false;
        }

        if (anchor.OffsetScaleParameters.Count > 0)
        {
            node["offset_scale"] = new JArray(anchor.OffsetScaleParameters);
        }

        if (anchor.OffsetTurnParameter != null)
        {
            node["offset_turn_degrees"] = anchor.OffsetTurnParameter;
        }

        if (anchor.OffsetAddParameters.Count > 0)
        {
            node["offset_add"] = new JArray(anchor.OffsetAddParameters);
        }

        return node;
    }

    private static JObject SaveBoneWalk(VisualEffectBoneWalk walk)
    {
        var node = new JObject { ["target"] = walk.Target };
        if (walk.ChildPath != null)
        {
            node["child_path"] = walk.ChildPath;
        }

        node["law"] = GetBoneWalkLawName(walk.Law);
        if (walk.StepMin != VisualEffectBoneWalk.DefaultStepMin)
        {
            node["step_min"] = walk.StepMin;
        }

        if (walk.StepMax is { } stepMax)
        {
            node["step_max"] = stepMax;
        }

        if (walk.Initial != 0)
        {
            node["initial"] = walk.Initial;
        }

        if (walk.Bones != null)
        {
            node["bones"] = new JArray(walk.Bones);
        }

        return node;
    }

    public static string GetBoneWalkLawName(VisualEffectBoneWalkLaw law)
        => law switch
        {
            VisualEffectBoneWalkLaw.Uniform => "uniform",
            VisualEffectBoneWalkLaw.Walk => "walk",
            _ => throw new ArgumentOutOfRangeException(nameof(law), law, "Unknown bone walk law."),
        };

    // A curve on a key, or a curve the versions before 11 do not know (ADR-0437 D3).
    private static bool UsesKeyCurves(EffectTrack track)
    {
        if (track.Interpolation is EffectTrackInterpolation.Accelerate or EffectTrackInterpolation.Decelerate)
        {
            return true;
        }

        for (int index = 0; index < track.KeyCount; index++)
        {
            if (track.Keys[index].Interpolation.HasValue)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A keyed track as a file holds it, shared with the cutscene actions that have tracks (ADR-0437).</summary>
    internal static JObject SaveTrack(VisualEffectProperty property, EffectTrack track)
    {
        var node = new JObject();
        bool continuous = track.Kind is EffectTrackKind.Number or EffectTrackKind.Vector2 or EffectTrackKind.Vector3 or EffectTrackKind.Color;
        if (continuous && track.Interpolation != EffectTrackInterpolation.Linear)
        {
            node["interpolation"] = EffectTrackInterpolations.GetName(track.Interpolation);
        }

        if (track.ScaleByParameter != null)
        {
            node["scale_by"] = track.ScaleByParameter;
        }

        if (track.Min is { } min)
        {
            node["min"] = min;
        }

        if (track.Max is { } max)
        {
            node["max"] = max;
        }

        var keys = new JArray();
        for (int index = 0; index < track.KeyCount; index++)
        {
            EffectTrackKey key = track.Keys[index];
            var keyNode = new JObject
            {
                ["t"] = key.Time,
                ["v"] = SaveKeyValue(property, track.Kind, key.Value),
            };
            if (key.Interpolation is { } curve)
            {
                keyNode["interpolation"] = EffectTrackInterpolations.GetName(curve);
            }

            keys.Add(keyNode);
        }

        node["keys"] = keys;
        return node;
    }

    private static JToken SaveKeyValue(VisualEffectProperty property, EffectTrackKind kind, Vector4 value)
    {
        switch (kind)
        {
            case EffectTrackKind.Vector2:
                return new JObject { ["x"] = value.X, ["y"] = value.Y };
            case EffectTrackKind.Vector3:
                return SaveVector3(new Vector3(value.X, value.Y, value.Z));
            case EffectTrackKind.Color:
                return new JArray(value.X, value.Y, value.Z);
            case EffectTrackKind.Boolean:
                return new JValue(value.X >= 0.5f);
            case EffectTrackKind.Enum:
                // An undefined value is written as the number the reader refuses, so the file shows what is wrong.
                int integer = (int)MathF.Round(value.X);
                return VisualEffectProperties.IsEnumValueDefined(property, integer)
                    ? new JValue(VisualEffectProperties.GetEnumValueName(property, integer))
                    : new JValue(integer);
            default:
                return new JValue(value.X);
        }
    }

    private static JObject SaveVector3(Vector3 value)
    {
        return new JObject
        {
            ["x"] = value.X,
            ["y"] = value.Y,
            ["z"] = value.Z,
        };
    }

    // ---------------------------------------------------------------- load

    private static void LoadParameters(VisualEffectAsset asset, JObject node, List<VisualEffectValidationMessage> errors)
    {
        if (node["parameters"] is not { } token)
        {
            return;
        }

        if (token is not JObject parametersNode)
        {
            AddError(errors, "parameters", $"must be an object of parameter names and default values, but is {Describe(token)}.");
            return;
        }

        foreach (JProperty property in parametersNode.Properties())
        {
            string path = $"parameters.{property.Name}";
            if (TryGetNumber(property.Value, out double number))
            {
                asset.Parameters.Add(new VisualEffectParameter(property.Name, (float)number));
            }
            else
            {
                AddError(errors, path, NumberMessage(property.Value));
                asset.Parameters.Add(new VisualEffectParameter(property.Name, 0f));
            }
        }
    }

    private static void LoadBoneWalks(VisualEffectAsset asset, JObject node, int version, List<VisualEffectValidationMessage> errors)
    {
        if (node["bone_walks"] is not { } token)
        {
            return;
        }

        if (version < VisualEffectAsset.AnchorDrawVersion)
        {
            AddError(errors, "bone_walks", "requires visual effect version 7.");
        }

        if (token is not JObject walksNode)
        {
            AddError(errors, "bone_walks", $"must be an object of walk names and walks, but is {Describe(token)}.");
            return;
        }

        foreach (JProperty property in walksNode.Properties())
        {
            string path = $"bone_walks.{property.Name}";
            var walk = new VisualEffectBoneWalk { Name = property.Name };
            asset.BoneWalks.Add(walk);
            if (property.Value is not JObject walkNode)
            {
                AddError(errors, path, $"must be an object, but is {Describe(property.Value)}.");
                continue;
            }

            foreach (JProperty key in walkNode.Properties())
            {
                if (key.Name is not ("target" or "child_path" or "law" or "step_min" or "step_max" or "initial" or "bones"))
                {
                    AddError(errors, Join(path, key.Name), "is not supported in a bone walk.");
                }
            }

            walk.Target = ReadString(walkNode, "target", path, errors) ?? string.Empty;
            walk.ChildPath = ReadString(walkNode, "child_path", path, errors);
            string? law = ReadString(walkNode, "law", path, errors);
            if (law == "uniform")
            {
                walk.Law = VisualEffectBoneWalkLaw.Uniform;
            }
            else if (law != "walk")
            {
                AddError(errors, Join(path, "law"), $"must be \"uniform\" or \"walk\", but is {Describe(walkNode["law"])}.");
            }

            walk.StepMin = ReadInteger(walkNode, "step_min", path, errors) ?? VisualEffectBoneWalk.DefaultStepMin;
            walk.StepMax = ReadInteger(walkNode, "step_max", path, errors);
            walk.Initial = ReadInteger(walkNode, "initial", path, errors) ?? 0;
            // "skin" (the default, not written) or the names of the candidate joints in rank order.
            if (walkNode["bones"] is { } bonesToken && !(bonesToken.Type == JTokenType.String && bonesToken.GetString() == "skin"))
            {
                walk.Bones = new List<string>();
                if (bonesToken.Type == JTokenType.String)
                {
                    AddError(errors, Join(path, "bones"), $"must be \"skin\" or an array of joint names, but is {Describe(bonesToken)}.");
                }
                else
                {
                    ReadStringList(walkNode, "bones", path, errors, walk.Bones);
                }
            }
        }
    }

    private static VisualEffectElement? LoadElement(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        string? typeName = ReadString(node, "type", path, errors);
        VisualEffectElement element;
        switch (typeName)
        {
            case "mesh":
                element = LoadMesh(node, path, errors);
                break;
            case "particles":
                element = LoadParticles(node, path, errors);
                break;
            case "bound_meshes":
                element = LoadBoundMeshes(node, path, errors);
                break;
            case TrailTypeName:
                element = LoadTrail(node, path, errors);
                break;
            case GroupTintTypeName:
                element = new VisualEffectGroupTintElement { Group = ReadString(node, "group", path, errors) ?? string.Empty };
                break;
            case ScreenVeilTypeName:
                element = LoadScreenVeil(node, path, errors);
                break;
            default:
                if (typeName != null)
                {
                    AddError(errors, Join(path, "type"), $"must be one of mesh, particles, bound_meshes, trail, group_tint, screen_veil, but is \"{typeName}\".");
                }
                else if (node["type"] == null)
                {
                    AddError(errors, Join(path, "type"), "is missing: use mesh, particles, bound_meshes, trail, group_tint or screen_veil.");
                }

                return null;
        }

        element.Name = ReadString(node, "name", path, errors) ?? string.Empty;
        element.StartSeconds = ReadNumber(node, "start_seconds", path, errors) ?? 0.0;
        element.EndSeconds = ReadNumber(node, "end_seconds", path, errors);
        LoadTracks(element, node, path, errors);
        return element;
    }

    private static VisualEffectScreenVeilElement LoadScreenVeil(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        var veil = new VisualEffectScreenVeilElement { SortOrder = ReadInteger(node, "sort_order", path, errors) };
        if (ReadString(node, "blend", path, errors) is { } blendName)
        {
            bool found = false;
            foreach (SpriteBlendMode blend in VisualEffectScreenVeilElement.Blends)
            {
                if (string.Equals(VisualEffectScreenVeilElement.GetBlendName(blend), blendName, StringComparison.Ordinal))
                {
                    veil.Blend = blend;
                    found = true;
                }
            }

            if (!found)
            {
                AddError(errors, Join(path, "blend"), $"must be one of alpha, additive, subtractive, but is \"{blendName}\".");
            }
        }

        switch (ReadString(node, "layer", path, errors))
        {
            case null or "below_ui":
                break;
            case "above_ui":
                veil.Layer = ScreenEffectLayer.AboveUI;
                break;
            case var layerName:
                AddError(errors, Join(path, "layer"), $"must be below_ui or above_ui, but is \"{layerName}\".");
                break;
        }

        return veil;
    }

    private static VisualEffectMeshElement LoadMesh(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        var mesh = new VisualEffectMeshElement
        {
            ModelAssetId = ReadGuid(node, "model", path, errors) ?? Guid.Empty,
            DoubleSided = ReadBoolean(node, "double_sided", path, errors) ?? false,
            RotationDegrees = ReadVector3(node, "rotation_degrees", path, errors) ?? Vector3.Zero,
            Anchor = ReadAnchor(node, "anchor", path, errors),
            EndAnchor = ReadAnchor(node, EndAnchorKey, path, errors),
            Path = ReadPath(node, path, errors),
            Flipbook = ReadMeshFlipbook(node, path, errors),
            BackgroundPriority = ReadInteger(node, BackgroundPriorityKey, path, errors) ?? 0,
            Morph = ReadMeshMorph(node, path, errors),
            TextureCapture = ReadString(node, TextureCaptureKey, path, errors),
            Surface = ReadSurface(node, path, errors),
        };

        switch (ReadString(node, FacingKey, path, errors))
        {
            case null:
            case "none":
                break;
            case "camera_plane":
                mesh.Facing = CameraFacingMode.CameraPlane;
                break;
            case "camera_position":
                mesh.Facing = CameraFacingMode.CameraPosition;
                break;
            case "camera_yaw":
                mesh.Facing = CameraFacingMode.CameraYaw;
                break;
            case { } facingName:
                AddError(errors, Join(path, FacingKey), $"must be one of none, camera_plane, camera_position, camera_yaw, but is \"{facingName}\".");
                break;
        }

        switch (ReadString(node, RenderLayerKey, path, errors))
        {
            case null:
            case "default":
                break;
            case "background":
                mesh.RenderLayer = MeshRenderLayer.Background;
                break;
            case { } layerName:
                AddError(errors, Join(path, RenderLayerKey), $"must be one of default, background, but is \"{layerName}\".");
                break;
        }

        string? blendName = ReadString(node, "blend", path, errors);
        if (blendName != null)
        {
            if (VisualEffectProperties.TryParseEnumValue(VisualEffectProperty.Blend, blendName, out int blend))
            {
                mesh.Blend = (RiggedMaterialBlendMode)blend;
            }
            else
            {
                AddError(errors, Join(path, "blend"), $"must be one of {VisualEffectProperties.GetEnumValueNamesText(VisualEffectProperty.Blend)}, but is \"{blendName}\".");
            }

            // The validator reports another blend mode; the same key at its default is reported here.
            if (mesh is { Surface: VisualEffectMeshSurface.Opaque, Blend: RiggedMaterialBlendMode.Alpha })
            {
                AddError(errors, Join(path, "blend"), VisualEffectValidator.UnsupportedWithOpaqueSurface);
            }
        }

        return mesh;
    }

    private static VisualEffectMeshFlipbook? ReadMeshFlipbook(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node["flipbook"] is not { } token)
        {
            return null;
        }

        string flipbookPath = Join(path, "flipbook");
        var flipbook = new VisualEffectMeshFlipbook();
        if (token is not JObject flipbookNode)
        {
            AddError(errors, flipbookPath, $"must be an object, but is {Describe(token)}.");
            return flipbook;
        }

        foreach (JProperty property in flipbookNode.Properties())
        {
            if (property.Name is not ("columns" or "rows" or "cells_per_page" or "frames_per_page" or "frames_per_second" or "start_frame"))
            {
                AddError(errors, Join(flipbookPath, property.Name), "is not supported in a flipbook: use columns, rows, cells_per_page, frames_per_page, frames_per_second and start_frame.");
            }
        }

        flipbook.Columns = ReadInteger(flipbookNode, "columns", flipbookPath, errors) ?? 1;
        flipbook.Rows = ReadInteger(flipbookNode, "rows", flipbookPath, errors) ?? 1;
        flipbook.CellsPerPage = ReadInteger(flipbookNode, "cells_per_page", flipbookPath, errors);
        flipbook.FramesPerPage = ReadInteger(flipbookNode, "frames_per_page", flipbookPath, errors);
        flipbook.StartFrame = ReadInteger(flipbookNode, "start_frame", flipbookPath, errors) ?? 0;
        if (ReadNumber(flipbookNode, "frames_per_second", flipbookPath, errors) is { } framesPerSecond)
        {
            flipbook.FramesPerSecond = framesPerSecond;
        }
        else if (flipbookNode["frames_per_second"] == null)
        {
            AddError(errors, Join(flipbookPath, "frames_per_second"), "is missing.");
        }

        return flipbook;
    }

    private static VisualEffectMeshMorph? ReadMeshMorph(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[MorphKey] is not { } token)
        {
            return null;
        }

        string morphPath = Join(path, MorphKey);
        var morph = new VisualEffectMeshMorph();
        if (token is not JObject morphNode)
        {
            AddError(errors, morphPath, $"must be an object, but is {Describe(token)}.");
            return morph;
        }

        foreach (JProperty property in morphNode.Properties())
        {
            if (property.Name is not ("clip" or "speed" or "loop" or "start_seconds"))
            {
                AddError(errors, Join(morphPath, property.Name), "is not supported in a morph: use clip, speed, loop and start_seconds.");
            }
        }

        morph.Clip = ReadString(morphNode, "clip", morphPath, errors) ?? string.Empty;
        morph.Speed = ReadNumber(morphNode, "speed", morphPath, errors) ?? 1.0;
        morph.Loop = ReadBoolean(morphNode, "loop", morphPath, errors) ?? false;
        morph.StartSeconds = ReadNumber(morphNode, "start_seconds", morphPath, errors) ?? 0.0;
        return morph;
    }

    private static VisualEffectParticlesElement LoadParticles(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        return new VisualEffectParticlesElement
        {
            ParticleAssetId = ReadGuid(node, "particle", path, errors) ?? Guid.Empty,
            CameraOffsetParameter = ReadString(node, "camera_offset_parameter", path, errors),
            Anchor = ReadAnchor(node, "anchor", path, errors),
            EndAnchor = ReadAnchor(node, EndAnchorKey, path, errors),
            Path = ReadPath(node, path, errors),
            VelocityFrame = ReadVelocityFrame(node, path, errors),
        };
    }

    private static EffectVelocityFrameData? ReadVelocityFrame(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node["velocity_frame"] is not { } token)
        {
            return null;
        }

        string framePath = Join(path, "velocity_frame");
        if (token is not JObject frame)
        {
            AddError(errors, framePath, $"must be an object, but is {Describe(token)}.");
            return null;
        }

        foreach (JProperty property in frame.Properties())
        {
            if (property.Name is not ("target" or "child_path" or "bone" or "follow"))
            {
                AddError(errors, Join(framePath, property.Name), "is not supported in a velocity_frame.");
            }
        }

        return new EffectVelocityFrameData
        {
            Target = ReadString(frame, "target", framePath, errors) ?? string.Empty,
            ChildPath = ReadString(frame, "child_path", framePath, errors),
            Bone = ReadString(frame, "bone", framePath, errors),
            Follow = ReadBoolean(frame, "follow", framePath, errors) ?? true,
        };
    }

    private static VisualEffectBoundMeshesElement LoadBoundMeshes(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        return new VisualEffectBoundMeshesElement
        {
            Target = ReadString(node, "target", path, errors) ?? string.Empty,
            ChildPath = ReadString(node, "child_path", path, errors),
            ComponentNameFilter = ReadString(node, "component_filter", path, errors),
            KeepAtEnd = ReadBoolean(node, "keep_at_end", path, errors) ?? false,
            DissolveNoiseCells = ReadFloat(node, DissolveNoiseCellsKey, path, errors) ?? SkinnedDissolve.DefaultNoiseCells,
        };
    }

    private static VisualEffectTrailElement LoadTrail(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        var trail = new VisualEffectTrailElement
        {
            Anchor = ReadTrailAnchor(node, path, errors),
            Base = ReadRequiredVector3(node, "base", path, errors),
            Tip = ReadRequiredVector3(node, "tip", path, errors),
            TextureAssetId = ReadGuid(node, "texture", path, errors),
            UvRect = ReadUvRect(node, path, errors),
        };

        string? modeName = ReadString(node, "texture_mode", path, errors);
        if (modeName != null)
        {
            if (modeName == "stretch")
            {
                trail.TextureMode = VisualEffectTrailTextureMode.Stretch;
            }
            else if (modeName == "repeat_per_segment")
            {
                trail.TextureMode = VisualEffectTrailTextureMode.RepeatPerSegment;
            }
            else
            {
                AddError(errors, Join(path, "texture_mode"), $"must be one of stretch, repeat_per_segment, but is \"{modeName}\".");
            }
        }

        if (ReadNumber(node, "segment_lifetime_seconds", path, errors) is { } lifetime)
        {
            trail.SegmentLifetimeSeconds = lifetime;
        }
        else if (node["segment_lifetime_seconds"] == null)
        {
            AddError(errors, Join(path, "segment_lifetime_seconds"), "is missing.");
        }

        if (node["max_samples"] is { } samplesToken)
        {
            if (samplesToken is JValue { Value: long samples } && samples is >= int.MinValue and <= int.MaxValue)
            {
                trail.MaxSamples = (int)samples;
            }
            else
            {
                AddError(errors, Join(path, "max_samples"), $"must be an integer, but is {Describe(samplesToken)}.");
            }
        }

        string? blendName = ReadString(node, "blend", path, errors);
        if (blendName != null)
        {
            if (blendName == "alpha")
            {
                trail.Blend = RiggedMaterialBlendMode.Alpha;
            }
            else if (blendName == "additive")
            {
                trail.Blend = RiggedMaterialBlendMode.Additive;
            }
            else
            {
                AddError(errors, Join(path, "blend"), $"must be one of alpha, additive, but is \"{blendName}\".");
            }
        }

        ReadAgeColor(node, path, errors, trail);
        return trail;
    }

    // A trail anchor only reads its target, child path, bone and pose sample: every other key is reported, and is not read, so that
    // the validator does not report it twice (ADR-0380).
    private static EffectAnchorData? ReadTrailAnchor(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node["anchor"] is not { } token)
        {
            return null;
        }

        string anchorPath = Join(path, "anchor");
        var anchor = new EffectAnchorData();
        if (token is not JObject anchorNode)
        {
            AddError(errors, anchorPath, $"must be an object, but is {Describe(token)}.");
            return anchor;
        }

        foreach (JProperty property in anchorNode.Properties())
        {
            if (property.Name is not ("target" or "child_path" or "bone" or BonePoseSampleKey))
            {
                AddError(errors, Join(anchorPath, property.Name), "is not supported in the anchor of a trail element: use target, child_path, bone and bone_pose_sample.");
            }
        }

        anchor.Target = ReadString(anchorNode, "target", anchorPath, errors);
        anchor.ChildPath = ReadString(anchorNode, "child_path", anchorPath, errors);
        anchor.Bone = ReadString(anchorNode, "bone", anchorPath, errors);
        ReadBonePoseSample(anchorNode, anchorPath, errors, anchor);
        return anchor;
    }

    private static void ReadAxes(JObject anchorNode, string anchorPath, List<VisualEffectValidationMessage> errors, EffectAnchorData anchor)
    {
        switch (ReadString(anchorNode, "axes", anchorPath, errors))
        {
            case null:
            case "bone":
                break;
            case "root":
                anchor.Axes = EffectAnchorAxes.Root;
                break;
            case "root_yaw":
                anchor.Axes = EffectAnchorAxes.RootYaw;
                break;
            default:
                AddError(errors, Join(anchorPath, "axes"), "must be \"bone\", \"root\" or \"root_yaw\".");
                break;
        }
    }

    private static void ReadBonePoseSample(JObject anchorNode, string anchorPath, List<VisualEffectValidationMessage> errors, EffectAnchorData anchor)
    {
        if (ReadString(anchorNode, BonePoseSampleKey, anchorPath, errors) is { } poseSample)
        {
            if (poseSample == "step_start")
            {
                anchor.BonePoseSample = EffectBonePoseSample.StepStart;
            }
            else
            {
                AddError(errors, Join(anchorPath, BonePoseSampleKey), "must be \"step_start\" or be omitted.");
            }
        }
    }

    private static Vector3 ReadRequiredVector3(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] == null)
        {
            AddError(errors, Join(path, key), "is missing.");
            return Vector3.Zero;
        }

        return ReadVector3(node, key, path, errors) ?? Vector3.Zero;
    }

    private static VisualEffectUvRect ReadUvRect(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node["uv_rect"] is not { } token)
        {
            return VisualEffectUvRect.Full;
        }

        if (token is JObject rect
            && TryGetNumber(rect["u0"], out double u0)
            && TryGetNumber(rect["v0"], out double v0)
            && TryGetNumber(rect["u1"], out double u1)
            && TryGetNumber(rect["v1"], out double v1))
        {
            return new VisualEffectUvRect((float)u0, (float)v0, (float)u1, (float)v1);
        }

        AddError(errors, Join(path, "uv_rect"), $"must be {{ \"u0\", \"v0\", \"u1\", \"v1\" }}, four finite numbers, but is {Describe(token)}.");
        return VisualEffectUvRect.Full;
    }

    private static void ReadAgeColor(JObject node, string path, List<VisualEffectValidationMessage> errors, VisualEffectTrailElement trail)
    {
        if (node["age_color"] is not { } token)
        {
            return;
        }

        string colorPath = Join(path, "age_color");
        if (token is not JObject colors)
        {
            AddError(errors, colorPath, $"must be an object with start and end, but is {Describe(token)}.");
            return;
        }

        trail.AgeColorStart = ReadColor(colors, "start", colorPath, errors);
        trail.AgeColorEnd = ReadColor(colors, "end", colorPath, errors);
    }

    private static Vector4? ReadColor(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] is not { } token)
        {
            AddError(errors, Join(path, key), "is missing.");
            return null;
        }

        if (token is JObject color
            && TryGetNumber(color["r"], out double r)
            && TryGetNumber(color["g"], out double g)
            && TryGetNumber(color["b"], out double b)
            && TryGetNumber(color["a"], out double a))
        {
            return new Vector4((float)r, (float)g, (float)b, (float)a);
        }

        AddError(errors, Join(path, key), $"must be {{ \"r\", \"g\", \"b\", \"a\" }}, four finite numbers, but is {Describe(token)}.");
        return null;
    }

    private static EffectAnchorData? ReadAnchor(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] is not { } token)
        {
            return null;
        }

        string anchorPath = Join(path, key);
        var anchor = new EffectAnchorData();
        if (token is not JObject anchorNode)
        {
            AddError(errors, anchorPath, $"must be an object, but is {Describe(token)}.");
            return anchor;
        }

        anchor.Position = ReadVector3(anchorNode, "position", anchorPath, errors);
        anchor.Target = ReadString(anchorNode, "target", anchorPath, errors);
        anchor.ChildPath = ReadString(anchorNode, "child_path", anchorPath, errors);
        anchor.Bone = ReadString(anchorNode, "bone", anchorPath, errors);
        anchor.BoneWalk = ReadString(anchorNode, "bone_walk", anchorPath, errors);
        ReadBonePoseSample(anchorNode, anchorPath, errors, anchor);
        anchor.InheritBoneRotation = ReadBoolean(anchorNode, "inherit_bone_rotation", anchorPath, errors) ?? false;
        anchor.OffsetInBoneSpace = ReadBoolean(anchorNode, "offset_in_bone_space", anchorPath, errors) ?? false;
        ReadAxes(anchorNode, anchorPath, errors, anchor);
        anchor.GroundHeight = ReadFloat(anchorNode, "ground_height", anchorPath, errors);
        ReadStringList(anchorNode, "targets", anchorPath, errors, anchor.Targets);
        anchor.Camera = ReadCameraAnchor(anchorNode, anchorPath, errors);
        anchor.Capture = ReadString(anchorNode, CaptureKey, anchorPath, errors);
        if (anchor.Capture != null && anchorNode["follow"] is JValue { Value: true })
        {
            AddError(errors, Join(anchorPath, "follow"), VisualEffectValidator.UnsupportedWithCaptureAnchor);
        }

        anchor.Offset = ReadVector3(anchorNode, "offset", anchorPath, errors) ?? Vector3.Zero;
        anchor.Follow = ReadBoolean(anchorNode, "follow", anchorPath, errors) ?? true;
        ReadStringList(anchorNode, "offset_scale", anchorPath, errors, anchor.OffsetScaleParameters);
        anchor.OffsetTurnParameter = ReadString(anchorNode, "offset_turn_degrees", anchorPath, errors);
        ReadStringList(anchorNode, "offset_add", anchorPath, errors, anchor.OffsetAddParameters);
        return anchor;
    }

    private static EffectPathData? ReadPath(JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[PathKey] is not { } token)
        {
            return null;
        }

        string wayPath = Join(path, PathKey);
        var way = new EffectPathData();
        if (ReadSettings(token, wayPath, errors, "a path", "speed", "at_arrival", "orient", "arc", "wave") is not { } wayNode)
        {
            return way;
        }

        way.Speed = ReadFloat(wayNode, "speed", wayPath, errors);
        switch (ReadString(wayNode, "at_arrival", wayPath, errors))
        {
            case null:
            case "hold":
                break;
            case "end":
                way.AtArrival = EffectPathArrival.End;
                break;
            case { } arrival:
                AddError(errors, Join(wayPath, "at_arrival"), $"must be one of hold, end, but is \"{arrival}\".");
                break;
        }

        switch (ReadString(wayNode, "orient", wayPath, errors))
        {
            case null:
            case "none":
                break;
            case "along":
                way.Orient = EffectPathOrientation.Along;
                break;
            case { } orient:
                AddError(errors, Join(wayPath, "orient"), $"must be one of none, along, but is \"{orient}\".");
                break;
        }

        if (wayNode["arc"] is { } arcToken)
        {
            string arcPath = Join(wayPath, "arc");
            way.Arc = new EffectPathArcData();
            if (ReadSettings(arcToken, arcPath, errors, "an arc", "side", "up", "scale_by") is { } arcNode)
            {
                way.Arc.Side = ReadFloat(arcNode, "side", arcPath, errors) ?? 0f;
                way.Arc.Up = ReadFloat(arcNode, "up", arcPath, errors) ?? 0f;
                way.Arc.ScaleByParameter = ReadString(arcNode, "scale_by", arcPath, errors);
            }
        }

        if (wayNode["wave"] is { } waveToken)
        {
            string wavePath = Join(wayPath, "wave");
            way.Wave = new EffectPathWaveData();
            if (ReadSettings(waveToken, wavePath, errors, "a wave", "side", "up", "frequency_hz", "phase_degrees", "taper", "scale_by") is { } waveNode)
            {
                way.Wave.Side = ReadFloat(waveNode, "side", wavePath, errors) ?? 0f;
                way.Wave.Up = ReadFloat(waveNode, "up", wavePath, errors) ?? 0f;
                way.Wave.FrequencyHz = ReadFloat(waveNode, "frequency_hz", wavePath, errors) ?? 0f;
                way.Wave.PhaseDegrees = ReadFloat(waveNode, "phase_degrees", wavePath, errors) ?? 0f;
                way.Wave.Taper = ReadBoolean(waveNode, "taper", wavePath, errors) ?? false;
                way.Wave.ScaleByParameter = ReadString(waveNode, "scale_by", wavePath, errors);
            }
        }

        return way;
    }

    // The object of a group of settings, a key that is none of them being reported; null, reported too, when it is no object.
    private static JObject? ReadSettings(JToken token, string path, List<VisualEffectValidationMessage> errors, string owner, params string[] keys)
    {
        if (token is not JObject node)
        {
            AddError(errors, path, $"must be an object, but is {Describe(token)}.");
            return null;
        }

        foreach (JProperty property in node.Properties())
        {
            if (Array.IndexOf(keys, property.Name) < 0)
            {
                AddError(errors, Join(path, property.Name), $"is not supported in {owner}: use {string.Join(", ", keys)}.");
            }
        }

        return node;
    }

    private static EffectCameraAnchorData? ReadCameraAnchor(JObject anchorNode, string anchorPath, List<VisualEffectValidationMessage> errors)
    {
        if (anchorNode[CameraKey] is not { } token)
        {
            return null;
        }

        string cameraPath = Join(anchorPath, CameraKey);
        var camera = new EffectCameraAnchorData();
        if (token is not JObject cameraNode)
        {
            AddError(errors, cameraPath, $"must be an object, but is {Describe(token)}.");
            return camera;
        }

        foreach (JProperty property in cameraNode.Properties())
        {
            if (property.Name is not ("distance" or "unit"))
            {
                AddError(errors, Join(cameraPath, property.Name), "is not supported in a camera anchor: use distance and unit.");
            }
        }

        // The validator reports the values that change something; the same key at its default is reported here.
        if (anchorNode["follow"] is JValue { Value: true })
        {
            AddError(errors, Join(anchorPath, "follow"), "is not supported with a camera anchor.");
        }

        camera.Distance = ReadFloat(cameraNode, "distance", cameraPath, errors) ?? 0f;
        switch (ReadString(cameraNode, "unit", cameraPath, errors))
        {
            case null:
            case "meters":
                break;
            case "view_height":
                camera.Unit = EffectCameraUnit.ViewHeight;
                break;
            case "view":
                camera.Unit = EffectCameraUnit.View;
                break;
            case { } unitName:
                AddError(errors, Join(cameraPath, "unit"), $"must be one of meters, view_height, view, but is \"{unitName}\".");
                break;
        }

        return camera;
    }

    private static void LoadTracks(VisualEffectElement element, JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node["tracks"] is not { } token)
        {
            return;
        }

        string tracksPath = Join(path, "tracks");
        if (token is not JObject tracksNode)
        {
            AddError(errors, tracksPath, $"must be an object of properties and tracks, but is {Describe(token)}.");
            return;
        }

        foreach (JProperty property in tracksNode.Properties())
        {
            string trackPath = Join(tracksPath, property.Name);
            if (!VisualEffectProperties.TryParse(property.Name, out VisualEffectProperty effectProperty))
            {
                AddError(errors, trackPath, $"is not an effect property: use {VisualEffectProperties.NamesText}.");
                continue;
            }

            if (property.Value is not JObject trackNode)
            {
                AddError(errors, trackPath, $"must be an object, but is {Describe(property.Value)}.");
                continue;
            }

            element.Tracks.Add(new VisualEffectPropertyTrack(effectProperty, LoadTrack(effectProperty, trackNode, trackPath, errors)));
        }
    }

    /// <summary>Reads what <see cref="SaveTrack"/> writes; what is malformed is added to <paramref name="errors"/> under <paramref name="path"/>.</summary>
    internal static EffectTrack LoadTrack(VisualEffectProperty property, JObject node, string path, List<VisualEffectValidationMessage> errors)
    {
        JArray? keysNode = null;
        if (node["keys"] is { } keysToken)
        {
            if (keysToken is JArray array)
            {
                keysNode = array;
            }
            else
            {
                AddError(errors, Join(path, "keys"), $"must be an array, but is {Describe(keysToken)}.");
            }
        }

        EffectTrackKind kind = VisualEffectProperties.GetFixedKind(property) ?? GetScaleKind(keysNode);
        bool alwaysStep = kind is EffectTrackKind.Boolean or EffectTrackKind.Enum;
        EffectTrackInterpolation interpolation = ReadInterpolation(node, path, alwaysStep, errors);
        var track = new EffectTrack(kind, interpolation);

        track.ScaleByParameter = ReadString(node, "scale_by", path, errors);
        track.Min = ReadFloat(node, "min", path, errors);
        track.Max = ReadFloat(node, "max", path, errors);

        if (keysNode == null)
        {
            return track;
        }

        for (int index = 0; index < keysNode.Count; index++)
        {
            string keyPath = $"{Join(path, "keys")}[{index}]";
            if (keysNode[index] is not JObject keyNode)
            {
                AddError(errors, keyPath, $"must be an object with t and v, but is {Describe(keysNode[index])}.");
                continue;
            }

            double? time = ReadNumber(keyNode, "t", keyPath, errors);
            if (time == null && keyNode["t"] == null)
            {
                AddError(errors, Join(keyPath, "t"), "is missing.");
            }

            EffectTrackInterpolation? curve = ReadKeyInterpolation(keyNode, keyPath, alwaysStep, errors);
            if (!TryReadKeyValue(property, kind, keyNode, keyPath, errors, out Vector4 value) || time == null)
            {
                continue;
            }

            if (HasKeyAt(track, time.Value))
            {
                AddError(errors, Join(keyPath, "t"), $"{time.Value} is already the time of another key of this track.");
                continue;
            }

            track.AddKey(time.Value, value, curve);
        }

        return track;
    }

    private static EffectTrackKind GetScaleKind(JArray? keysNode)
    {
        if (keysNode != null)
        {
            for (int index = 0; index < keysNode.Count; index++)
            {
                if (keysNode[index] is JObject keyNode && keyNode["v"] is { } value)
                {
                    return value is JObject ? EffectTrackKind.Vector3 : EffectTrackKind.Number;
                }
            }
        }

        return EffectTrackKind.Number;
    }

    private static EffectTrackInterpolation ReadInterpolation(JObject node, string path, bool alwaysStep, List<VisualEffectValidationMessage> errors)
    {
        EffectTrackInterpolation interpolation = alwaysStep ? EffectTrackInterpolation.Step : EffectTrackInterpolation.Linear;
        if (node["interpolation"] is not { } token)
        {
            return interpolation;
        }

        string interpolationPath = Join(path, "interpolation");
        if (!TryReadInterpolationName(token, interpolationPath, errors, out EffectTrackInterpolation read))
        {
            return interpolation;
        }

        if (alwaysStep && read != EffectTrackInterpolation.Step)
        {
            AddError(errors, interpolationPath, $"\"{EffectTrackInterpolations.GetName(read)}\" does not apply: this track is always read as steps.");
            return interpolation;
        }

        return read;
    }

    /// <summary>The curve of a key (ADR-0437 D3), or null when the key has none. A track always read as steps refuses one.</summary>
    private static EffectTrackInterpolation? ReadKeyInterpolation(JObject keyNode, string keyPath, bool alwaysStep, List<VisualEffectValidationMessage> errors)
    {
        if (keyNode["interpolation"] is not { } token)
        {
            return null;
        }

        string path = Join(keyPath, "interpolation");
        if (alwaysStep)
        {
            AddError(errors, path, "does not apply: this track is always read as steps.");
            return null;
        }

        return TryReadInterpolationName(token, path, errors, out EffectTrackInterpolation interpolation) ? interpolation : null;
    }

    private static bool TryReadInterpolationName(JToken token, string path, List<VisualEffectValidationMessage> errors, out EffectTrackInterpolation interpolation)
    {
        if (EffectTrackInterpolations.TryParse(token.Type == JTokenType.String ? token.GetString() : null, out interpolation))
        {
            return true;
        }

        AddError(errors, path, $"must be one of {EffectTrackInterpolations.NamesText}, but is {Describe(token)}.");
        return false;
    }

    private static bool HasKeyAt(EffectTrack track, double time)
    {
        for (int index = 0; index < track.KeyCount; index++)
        {
            if (track.Keys[index].Time == time)
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryReadKeyValue(VisualEffectProperty property, EffectTrackKind kind, JObject keyNode, string keyPath, List<VisualEffectValidationMessage> errors, out Vector4 value)
    {
        value = default;
        string valuePath = Join(keyPath, "v");
        if (keyNode["v"] is not { } token)
        {
            AddError(errors, valuePath, "is missing.");
            return false;
        }

        switch (kind)
        {
            case EffectTrackKind.Number:
                if (TryGetNumber(token, out double number))
                {
                    value = new Vector4((float)number, 0f, 0f, 0f);
                    return true;
                }

                AddError(errors, valuePath, property == VisualEffectProperty.Scale && token is JObject
                    ? $"must be a number, the same kind as the other keys of the track (a scale track holds numbers or vectors, not both), but is {Describe(token)}."
                    : NumberMessage(token));
                return false;
            case EffectTrackKind.Vector2:
                if (token is JObject pairNode
                    && TryGetNumber(pairNode["x"], out double pairX)
                    && TryGetNumber(pairNode["y"], out double pairY))
                {
                    value = new Vector4((float)pairX, (float)pairY, 0f, 0f);
                    return true;
                }

                AddError(errors, valuePath, $"must be {{ \"x\", \"y\" }}, two finite numbers, but is {Describe(token)}.");
                return false;
            case EffectTrackKind.Vector3:
                if (token is JObject vectorNode
                    && TryGetNumber(vectorNode["x"], out double x)
                    && TryGetNumber(vectorNode["y"], out double y)
                    && TryGetNumber(vectorNode["z"], out double z))
                {
                    value = new Vector4((float)x, (float)y, (float)z, 0f);
                    return true;
                }

                AddError(errors, valuePath, $"must be {{ \"x\", \"y\", \"z\" }}, three finite numbers, and the same kind as the other keys of the track, but is {Describe(token)}.");
                return false;
            case EffectTrackKind.Color:
                if (token is JArray { Count: 3 } channels
                    && TryGetNumber(channels[0], out double red)
                    && TryGetNumber(channels[1], out double green)
                    && TryGetNumber(channels[2], out double blue))
                {
                    value = new Vector4((float)red, (float)green, (float)blue, 0f);
                    return true;
                }

                AddError(errors, valuePath, $"must be [r, g, b], three finite numbers, but is {Describe(token)}.");
                return false;
            case EffectTrackKind.Boolean:
                if (token.Type == JTokenType.Boolean)
                {
                    value = new Vector4(token.GetBoolean() ? 1f : 0f, 0f, 0f, 0f);
                    return true;
                }

                AddError(errors, valuePath, $"must be true or false, but is {Describe(token)}.");
                return false;
            default:
                if (token.Type == JTokenType.String && VisualEffectProperties.TryParseEnumValue(property, token.GetString(), out int enumValue))
                {
                    value = new Vector4(enumValue, 0f, 0f, 0f);
                    return true;
                }

                AddError(errors, valuePath, $"must be one of {VisualEffectProperties.GetEnumValueNamesText(property)}, but is {Describe(token)}.");
                return false;
        }
    }

    // ------------------------------------------------------------- readers

    private static uint? ReadSeed(JObject node, List<VisualEffectValidationMessage> errors)
    {
        if (node["seed"] is not { } token)
        {
            return null;
        }

        // A literal larger than a long is a BigInteger, which is not a long: it falls through to the error below.
        if (token is JValue { Value: long seed } && seed is >= 0L and <= uint.MaxValue)
        {
            return (uint)seed;
        }

        AddError(errors, "seed", $"must be an integer from 0 to {uint.MaxValue}, but is {Describe(token)}.");
        return null;
    }

    private static bool TryGetNumber(JToken? token, out double number)
    {
        number = 0.0;
        if (token is not { Type: JTokenType.Integer or JTokenType.Float })
        {
            return false;
        }

        // A literal larger than a long is a BigInteger, which cannot be read as a double through Value<double>().
        number = ((JValue)token).Value is System.Numerics.BigInteger big ? (double)big : token.Value<double>();

        // The value is cast to float further on, and a double beyond the float range would become an infinity.
        return double.IsFinite(number) && Math.Abs(number) <= float.MaxValue;
    }

    private static string NumberMessage(JToken token)
    {
        return token.Type is JTokenType.Integer or JTokenType.Float
            ? $"must be a finite number within the range of a float, but is {Describe(token)}."
            : $"must be a number, but is {Describe(token)}.";
    }

    private static double? ReadNumber(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] is not { } token)
        {
            return null;
        }

        if (TryGetNumber(token, out double number))
        {
            return number;
        }

        AddError(errors, Join(path, key), NumberMessage(token));
        return null;
    }

    private static int? ReadInteger(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] is not { } token)
        {
            return null;
        }

        if (token is JValue { Value: long value } && value is >= int.MinValue and <= int.MaxValue)
        {
            return (int)value;
        }

        AddError(errors, Join(path, key), $"must be an integer, but is {Describe(token)}.");
        return null;
    }

    private static float? ReadFloat(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        double? number = ReadNumber(node, key, path, errors);
        return number == null ? null : (float)number.Value;
    }

    private static bool? ReadBoolean(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] is not { } token)
        {
            return null;
        }

        if (token.Type == JTokenType.Boolean)
        {
            return token.GetBoolean();
        }

        AddError(errors, Join(path, key), $"must be true or false, but is {Describe(token)}.");
        return null;
    }

    private static string? ReadString(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] is not { } token)
        {
            return null;
        }

        if (token.Type == JTokenType.String)
        {
            return token.GetString();
        }

        AddError(errors, Join(path, key), $"must be a string, but is {Describe(token)}.");
        return null;
    }

    private static Guid? ReadGuid(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] is not { } token)
        {
            return null;
        }

        if (token.Type == JTokenType.String && Guid.TryParse(token.GetString(), out Guid guid))
        {
            return guid;
        }

        AddError(errors, Join(path, key), $"must be an asset id (a GUID string), but is {Describe(token)}.");
        return null;
    }

    private static Vector3? ReadVector3(JObject node, string key, string path, List<VisualEffectValidationMessage> errors)
    {
        if (node[key] is not { } token)
        {
            return null;
        }

        if (token is JObject components
            && TryGetNumber(components["x"], out double x)
            && TryGetNumber(components["y"], out double y)
            && TryGetNumber(components["z"], out double z))
        {
            return new Vector3((float)x, (float)y, (float)z);
        }

        AddError(errors, Join(path, key), $"must be {{ \"x\", \"y\", \"z\" }}, three finite numbers, but is {Describe(token)}.");
        return null;
    }

    private static void ReadStringList(JObject node, string key, string path, List<VisualEffectValidationMessage> errors, List<string> list)
    {
        if (node[key] is not { } token)
        {
            return;
        }

        if (token is JArray array)
        {
            bool allStrings = true;
            for (int index = 0; index < array.Count; index++)
            {
                allStrings &= array[index].Type == JTokenType.String;
            }

            if (allStrings)
            {
                for (int index = 0; index < array.Count; index++)
                {
                    list.Add(array[index].GetString());
                }

                return;
            }
        }

        AddError(errors, Join(path, key), $"must be an array of strings, but is {Describe(token)}.");
    }

    private static string Describe(JToken? token)
    {
        return token == null ? "missing" : token.ToString(Formatting.None);
    }

    private static string Join(string path, string key)
    {
        return path.Length == 0 ? key : path + "." + key;
    }

    private static void AddError(List<VisualEffectValidationMessage> errors, string path, string message)
    {
        errors.Add(new VisualEffectValidationMessage(path, message));
    }
}
