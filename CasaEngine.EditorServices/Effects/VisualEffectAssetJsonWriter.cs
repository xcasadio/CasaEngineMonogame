using CasaEngine.Core.Serialization;
using CasaEngine.EditorServices.Particles;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Serialization;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using static CasaEngine.Framework.Effects.Serialization.VisualEffectAssetJsonSerializer;

namespace CasaEngine.EditorServices.Effects;

/// <summary>
/// Writes a <see cref="VisualEffectAsset"/> as JSON (ADR-0351, ADR-0527). Each key is written only when it differs from its
/// default, so a file is written back as it was read.
/// </summary>
public static partial class VisualEffectAssetJsonWriter
{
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

        if (asset.Captures.Count > 0 || asset.Elements.Exists(UsesCapture))
        {
            version = VisualEffectAsset.CaptureVersion;
        }

        // The last condition met gives the version: a newer version goes below.
        if (asset.RandomSeed || asset.Elements.Exists(static element => element is VisualEffectBeamElement))
        {
            version = VisualEffectAsset.BeamVersion;
        }

        if (asset.DrawOrder != 0)
        {
            version = VisualEffectAsset.DrawOrderVersion;
        }

        if (asset.Elements.Exists(UsesLineTrail))
        {
            version = VisualEffectAsset.LineTrailVersion;
        }

        if (asset.Elements.Exists(static element => element is VisualEffectParticlesElement { Parameters.Count: > 0 }))
        {
            version = VisualEffectAsset.ParticleParameterVersion;
        }

        node["version"] = version;
        node["schema_version"] = version;
        node["duration_seconds"] = asset.DurationSeconds;

        if (asset.Seed != VisualEffectAsset.DefaultSeed)
        {
            node["seed"] = asset.Seed;
        }

        if (asset.RandomSeed)
        {
            node["random_seed"] = true;
        }

        if (asset.DrawOrder != 0)
        {
            node["draw_order"] = asset.DrawOrder;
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

    // ADR-0415: a mesh in the background layer. ADR-0410: a mesh that plays a morph clip. ADR-0412: a mesh that faces the camera, an
    // anchor in its frame. ADR-0411: a second anchor and its path. ADR-0414: a texture offset track (on any element, so that the validator reports it where it is not allowed).
    private static bool UsesElementView(VisualEffectElement element)
        => element is VisualEffectMeshElement mesh && (mesh.RenderLayer != MeshRenderLayer.Default || mesh.BackgroundPriority != 0 || mesh.Morph != null
                || mesh.Facing != CameraFacingMode.None)
            || GetAnyAnchor(element) is { Camera: not null }
            || element is IVisualEffectPathElement { EndAnchor: not null } or IVisualEffectPathElement { Path: not null }
            || element.FindTrack(VisualEffectProperty.UvOffset) != null
            || element.FindTrack(VisualEffectProperty.PathProgress) != null;

    private static bool UsesDissolve(VisualEffectElement element)
        => element is VisualEffectBoundMeshesElement { DissolveNoiseCells: not SkinnedDissolve.DefaultNoiseCells }
            || element.Tracks.Exists(static track => VisualEffectProperties.IsDissolve(track.Property));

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

                if (particles.Parameters.Count > 0)
                {
                    node["parameters"] = SaveParticleParameters(particles);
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
            case VisualEffectBeamElement beam:
                SaveBeam(beam, node);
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
            VisualEffectElementType.Beam => BeamTypeName,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown element type."),
        };
    }

    private static bool UsesLineTrail(VisualEffectElement element)
        => element is VisualEffectTrailElement trail
            && (trail.Mode == VisualEffectTrailMode.Line || trail.SourceElement != null || trail.Smoothing != null || trail.Blend == RiggedMaterialBlendMode.Subtractive
                || VisualEffectAssetJsonSerializer.UsesSubtractiveKey(trail));

    private static void SaveSmoothing(VisualEffectTrailElement trail, JObject node)
    {
        if (trail.Smoothing is { } smoothing)
        {
            node["smoothing"] = new JObject { ["max_segment_length"] = smoothing.MaxSegmentLength, ["max_subdivisions"] = smoothing.MaxSubdivisions };
        }
    }

    // A line writes its width and what differs from the defaults in place of base and tip (ADR-0409).
    private static void SaveTrailLine(VisualEffectTrailElement trail, JObject node)
    {
        node["width"] = trail.Width;
        if (!trail.WidthOverTrail.IsOne)
        {
            node["width_over_trail"] = ParticleEffectAssetJsonWriter.SaveFloatCurve(trail.WidthOverTrail);
        }

        if (trail.MinVertexDistance != VisualEffectTrailElement.DefaultMinVertexDistance)
        {
            node["min_vertex_distance"] = trail.MinVertexDistance;
        }

        if (trail.Alignment != RibbonAlignment.Camera)
        {
            node["alignment"] = Array.Find(ParticleEffectAssetJsonSerializer.RibbonAlignmentNames, entry => entry.Value == trail.Alignment).Name;
        }

        if (trail.WidthAxis != Vector3.Up)
        {
            node["width_axis"] = SaveVector3(trail.WidthAxis);
        }

        if (trail.Jitter != 0f)
        {
            node["jitter"] = trail.Jitter;
        }

        if (trail.JitterIntervalSeconds != 0f)
        {
            node["jitter_interval_seconds"] = trail.JitterIntervalSeconds;
        }
    }

    private static void SaveTrail(VisualEffectTrailElement trail, JObject node)
    {
        if (trail.Mode != VisualEffectTrailMode.Band)
        {
            node["mode"] = VisualEffectAssetJsonSerializer.GetTrailModeName(trail.Mode);
        }

        if (trail.SourceElement != null)
        {
            node["source_element"] = trail.SourceElement;
        }

        if (trail.Anchor != null)
        {
            node["anchor"] = SaveAnchor(trail.Anchor);
        }

        if (trail.Mode == VisualEffectTrailMode.Line)
        {
            SaveTrailLine(trail, node);
        }
        else
        {
            node["base"] = SaveVector3(trail.Base);
            node["tip"] = SaveVector3(trail.Tip);
        }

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

        SaveSmoothing(trail, node);
    }

    private static void SaveBeam(VisualEffectBeamElement beam, JObject node)
    {
        if (beam.Anchor != null)
        {
            node["anchor"] = SaveAnchor(beam.Anchor);
        }

        if (beam.EndAnchor != null)
        {
            node[EndAnchorKey] = SaveAnchor(beam.EndAnchor);
        }

        if (beam.Segments != VisualEffectBeamElement.DefaultSegments)
        {
            node["segments"] = beam.Segments;
        }

        node["width"] = beam.Width;
        if (beam.WidthOverLength != null)
        {
            node["width_over_length"] = ParticleEffectAssetJsonWriter.SaveFloatCurve(beam.WidthOverLength);
        }

        if (beam.ColorOverLength != null)
        {
            node["color_over_length"] = ParticleEffectAssetJsonWriter.SaveColorGradient(beam.ColorOverLength);
        }

        SaveUnlessZero(node, "jitter", beam.Jitter);
        if (beam.JitterIntervalSeconds != 0.0)
        {
            node["jitter_interval_seconds"] = beam.JitterIntervalSeconds;
        }

        if (beam.JitterSmooth)
        {
            node["jitter_smooth"] = true;
        }

        SaveUnlessZero(node, "jitter_scroll_speed", beam.JitterScrollSpeed);
        if (beam.Branches is { } branches)
        {
            node["branches"] = SaveBeamBranches(branches);
        }

        if (beam.TextureAssetId is { } texture)
        {
            node["texture"] = texture.ToString();
        }

        if (beam.TextureMode != VisualEffectBeamTextureMode.Stretch)
        {
            node["texture_mode"] = GetTextureModeName(beam.TextureMode);
        }

        if (beam.TextureTileLength is { } tileLength)
        {
            node["texture_tile_length"] = tileLength;
        }

        if (beam.Blend != RiggedMaterialBlendMode.Alpha)
        {
            node["blend"] = VisualEffectProperties.GetBlendName(beam.Blend);
        }
    }

    private static JObject SaveBeamBranches(VisualEffectBeamBranches branches)
    {
        var node = new JObject { ["count"] = branches.Count };
        if (branches.LengthMin != VisualEffectBeamBranches.DefaultLengthMin)
        {
            node["length_min"] = branches.LengthMin;
        }

        if (branches.LengthMax != VisualEffectBeamBranches.DefaultLengthMax)
        {
            node["length_max"] = branches.LengthMax;
        }

        if (branches.AngleDegrees != VisualEffectBeamBranches.DefaultAngleDegrees)
        {
            node["angle_degrees"] = branches.AngleDegrees;
        }

        if (branches.Segments != VisualEffectBeamBranches.DefaultSegments)
        {
            node["segments"] = branches.Segments;
        }

        if (branches.WidthScale != VisualEffectBeamBranches.DefaultWidthScale)
        {
            node["width_scale"] = branches.WidthScale;
        }

        return node;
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

    /// <summary>A keyed track as a file holds it, shared with the cutscene actions that have tracks (ADR-0437).</summary>
    internal static JObject SaveTrack(VisualEffectProperty property, EffectTrack track)
    {
        var node = new JObject();
        bool continuous = track.Kind is EffectTrackKind.Number or EffectTrackKind.Vector2 or EffectTrackKind.Vector3 or EffectTrackKind.Color;
        if (continuous && track.Interpolation != EffectTrackInterpolation.Linear)
        {
            node[TrackInterpolationKey] = EffectTrackInterpolations.GetName(track.Interpolation);
        }

        if (track.ScaleByParameter != null)
        {
            node[TrackScaleByKey] = track.ScaleByParameter;
        }

        if (track.Min is { } min)
        {
            node[TrackMinKey] = min;
        }

        if (track.Max is { } max)
        {
            node[TrackMaxKey] = max;
        }

        var keys = new JArray();
        for (int index = 0; index < track.KeyCount; index++)
        {
            EffectTrackKey key = track.Keys[index];
            var keyNode = new JObject
            {
                [TrackKeyTimeKey] = key.Time,
                [TrackKeyValueKey] = SaveKeyValue(property, track.Kind, key.Value),
            };
            if (key.Interpolation is { } curve)
            {
                keyNode[TrackInterpolationKey] = EffectTrackInterpolations.GetName(curve);
            }

            keys.Add(keyNode);
        }

        node[TrackKeysKey] = keys;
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

    // In the order of the names, so that two saves of the same effect give the same bytes.
    private static JObject SaveParticleParameters(VisualEffectParticlesElement particles)
    {
        var node = new JObject();
        foreach ((string name, VisualEffectParticleParameter parameter) in particles.Parameters.OrderBy(static entry => entry.Key, StringComparer.Ordinal))
        {
            var entry = new JObject();
            if (parameter.Value is { Length: 1 } number)
            {
                entry["value"] = number[0];
            }
            else if (parameter.Value is { } value)
            {
                var constant = new JObject();
                string keys = value.Length == 3 ? "xyz" : "rgba";
                for (int index = 0; index < value.Length; index++)
                {
                    constant[keys[index].ToString()] = value[index];
                }

                entry["value"] = constant;
            }
            else if (parameter.Parameter != null)
            {
                entry["parameter"] = parameter.Parameter;
            }
            else if (parameter.Parameters != null)
            {
                entry["parameters"] = new JArray(parameter.Parameters);
            }

            node[name] = entry;
        }

        return node;
    }
}
