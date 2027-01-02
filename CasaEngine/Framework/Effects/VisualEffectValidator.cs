using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

/// <summary>
/// Checks a <see cref="VisualEffectAsset"/> before it is played or saved (ADR-0351): every problem is reported with the path of
/// the offending part (<c>elements[1].tracks.scale.keys[2]</c>) and a message that says what is wrong. The problems the loader
/// found in the file (<see cref="VisualEffectAsset.LoadErrors"/>) are reported first. The asset ids an element names are not
/// looked up here (the validator does not know the catalog); roles are not checked against a cutscene (the effect does not
/// declare any).
/// </summary>
public static partial class VisualEffectValidator
{
    /// <summary>The play parameter that carries the seed of the play (ADR-0351 P11): it cannot be declared.</summary>
    public const string SeedParameterName = "seed";

    public static VisualEffectValidationResult Validate(VisualEffectAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        var result = new VisualEffectValidationResult();
        for (int index = 0; index < asset.LoadErrors.Count; index++)
        {
            result.AddError(asset.LoadErrors[index].Path, asset.LoadErrors[index].Message);
        }

        if (asset.Version <= 0)
        {
            result.AddError("version", "must be greater than zero.");
        }

        if (!double.IsFinite(asset.DurationSeconds))
        {
            result.AddError("duration_seconds", "must be a finite number.");
        }
        else if (asset.DurationSeconds <= 0.0)
        {
            result.AddError("duration_seconds", "must be greater than zero.");
        }

        ValidateParameters(asset, result);
        ValidateBoneWalks(asset, result);
        ValidateCaptures(asset, result);

        if (asset.Elements.Count == 0 && asset.LoadErrors.Count == 0)
        {
            result.AddError("elements", "the effect must contain at least one element.");
        }

        for (int index = 0; index < asset.Elements.Count; index++)
        {
            ValidateElement(asset, asset.Elements[index], $"elements[{index}]", result);
        }

        return result;
    }

    private static void ValidateParameters(VisualEffectAsset asset, VisualEffectValidationResult result)
    {
        for (int index = 0; index < asset.Parameters.Count; index++)
        {
            VisualEffectParameter parameter = asset.Parameters[index];
            string path = $"parameters.{parameter.Name}";
            if (!CutscenePlayParameters.IsValidName(parameter.Name))
            {
                result.AddError(path, $"'{parameter.Name}' is not a parameter name: use ASCII letters, digits, '-' and '_'.");
            }
            else if (parameter.Name == SeedParameterName)
            {
                result.AddError(path, $"'{SeedParameterName}' is reserved for the seed of the play and cannot be declared.");
            }

            for (int other = 0; other < index; other++)
            {
                if (asset.Parameters[other].Name == parameter.Name)
                {
                    result.AddError(path, $"the parameter '{parameter.Name}' is declared twice.");
                    break;
                }
            }

            if (!float.IsFinite(parameter.DefaultValue))
            {
                result.AddError(path, "the default value must be a finite number.");
            }
        }
    }

    // ADR-0385: a target, a law and its bounds, and the candidate joints.
    private static void ValidateBoneWalks(VisualEffectAsset asset, VisualEffectValidationResult result)
    {
        for (int index = 0; index < asset.BoneWalks.Count; index++)
        {
            VisualEffectBoneWalk walk = asset.BoneWalks[index];
            string path = $"bone_walks.{walk.Name}";
            if (string.IsNullOrWhiteSpace(walk.Name))
            {
                result.AddError(path, "a bone walk needs a name.");
            }

            for (int other = 0; other < index; other++)
            {
                if (string.Equals(asset.BoneWalks[other].Name, walk.Name, StringComparison.Ordinal))
                {
                    result.AddError(path, "names another bone walk too.");
                    break;
                }
            }

            ValidateEntityReference(walk.Target, $"{path}.target", result);
            ValidateChildPath(walk.ChildPath, $"{path}.child_path", result);
            if (!Enum.IsDefined(walk.Law))
            {
                result.AddError($"{path}.law", $"{(int)walk.Law} is not a bone walk law.");
            }

            if (walk.Law == VisualEffectBoneWalkLaw.Walk)
            {
                if (walk.StepMin < 0)
                {
                    result.AddError($"{path}.step_min", "must be 0 or more.");
                }

                if (walk.StepMax is not { } stepMax)
                {
                    result.AddError($"{path}.step_max", "is required by the walk law.");
                }
                else if (stepMax < walk.StepMin)
                {
                    result.AddError($"{path}.step_max", $"{stepMax} must be step_min ({walk.StepMin}) or more.");
                }

                if (walk.Initial < 0)
                {
                    result.AddError($"{path}.initial", "must be 0 or more.");
                }
            }
            else
            {
                if (walk.StepMin != VisualEffectBoneWalk.DefaultStepMin)
                {
                    result.AddError($"{path}.step_min", "is only used by the walk law.");
                }

                if (walk.StepMax.HasValue)
                {
                    result.AddError($"{path}.step_max", "is only used by the walk law.");
                }

                if (walk.Initial != 0)
                {
                    result.AddError($"{path}.initial", "is only used by the walk law.");
                }
            }

            if (walk.Bones is { } bones)
            {
                if (bones.Count == 0)
                {
                    result.AddError($"{path}.bones", "must name at least one joint, or be omitted for the skeleton bones of the skin.");
                }

                for (int bone = 0; bone < bones.Count; bone++)
                {
                    if (string.IsNullOrWhiteSpace(bones[bone]))
                    {
                        result.AddError($"{path}.bones[{bone}]", "must name a joint.");
                    }
                    else if (bones.IndexOf(bones[bone]) != bone)
                    {
                        result.AddError($"{path}.bones[{bone}]", $"'{bones[bone]}' is listed twice.");
                    }
                }
            }
        }
    }

    internal static VisualEffectBoneWalk? FindBoneWalk(VisualEffectAsset asset, string? name)
    {
        for (int index = 0; index < asset.BoneWalks.Count; index++)
        {
            if (string.Equals(asset.BoneWalks[index].Name, name, StringComparison.Ordinal))
            {
                return asset.BoneWalks[index];
            }
        }

        return null;
    }

    private static void ValidateElement(VisualEffectAsset asset, VisualEffectElement element, string path, VisualEffectValidationResult result)
    {
        double duration = asset.DurationSeconds;
        bool durationKnown = double.IsFinite(duration) && duration > 0.0;
        bool startFinite = double.IsFinite(element.StartSeconds);

        if (!startFinite)
        {
            result.AddError($"{path}.start_seconds", "must be a finite number.");
        }
        else if (element.StartSeconds < 0.0)
        {
            result.AddError($"{path}.start_seconds", "must be zero or more.");
        }
        else if (durationKnown && element.StartSeconds >= duration)
        {
            result.AddError($"{path}.start_seconds", $"{element.StartSeconds} is not before the end of the effect ({duration}).");
        }

        if (element.EndSeconds is { } end)
        {
            if (!double.IsFinite(end))
            {
                result.AddError($"{path}.end_seconds", "must be a finite number.");
            }
            else if (startFinite && end <= element.StartSeconds)
            {
                result.AddError($"{path}.end_seconds", $"{end} must be after start_seconds ({element.StartSeconds}).");
            }
            else if (durationKnown && end > duration)
            {
                result.AddError($"{path}.end_seconds", $"{end} is after the end of the effect ({duration}).");
            }
        }

        switch (element)
        {
            case VisualEffectMeshElement mesh:
                if (mesh.ModelAssetId == Guid.Empty)
                {
                    result.AddError($"{path}.model", "a mesh element needs the asset id of a static model.");
                }

                if (!Enum.IsDefined(mesh.Blend))
                {
                    result.AddError($"{path}.blend", $"{(int)mesh.Blend} is not a blend mode.");
                }

                if (!IsFinite(mesh.RotationDegrees))
                {
                    result.AddError($"{path}.rotation_degrees", "must be three finite numbers.");
                }

                ValidateAnchor(asset, mesh.Anchor, $"{path}.anchor", result);
                ValidateEndAnchor(asset, mesh, path, result);
                if (mesh.Flipbook != null)
                {
                    ValidateMeshFlipbook(mesh.Flipbook, $"{path}.flipbook", result);
                }

                if (!Enum.IsDefined(mesh.RenderLayer))
                {
                    result.AddError($"{path}.render_layer", $"{(int)mesh.RenderLayer} is not a render layer.");
                }
                else if (mesh.BackgroundPriority != 0 && mesh.RenderLayer != MeshRenderLayer.Background)
                {
                    result.AddError($"{path}.background_priority", "is only used with render_layer background.");
                }

                if (mesh.Morph != null)
                {
                    ValidateMeshMorph(mesh.Morph, $"{path}.morph", result);
                }

                if (!Enum.IsDefined(mesh.Facing))
                {
                    result.AddError($"{path}.facing", $"{(int)mesh.Facing} is not a facing.");
                }
                else if (GetFacingError(mesh, mesh.Anchor) is { } facingError)
                {
                    result.AddError($"{path}.facing", facingError);
                }

                ValidateMeshCapture(asset, mesh, path, result);

                break;
            case VisualEffectParticlesElement particles:
                if (particles.ParticleAssetId == Guid.Empty)
                {
                    result.AddError($"{path}.particle", "a particles element needs the asset id of a particle effect.");
                }

                if (particles.CameraOffsetParameter != null)
                {
                    ValidateParameterReference(asset, particles.CameraOffsetParameter, $"{path}.camera_offset_parameter", result);
                }

                ValidateParticleParameters(asset, particles, path, result);

                ValidateAnchor(asset, particles.Anchor, $"{path}.anchor", result);
                if (particles.Anchor is { Capture: not null })
                {
                    result.AddError($"{path}.anchor.capture", "is only supported on mesh elements.");
                }

                ValidateEndAnchor(asset, particles, path, result);
                if (GetParticlesCameraError(particles, particles.Anchor) is { } cameraError)
                {
                    result.AddError($"{path}.{cameraError.Key}", cameraError.Problem);
                }

                if (particles.VelocityFrame is { } frame)
                {
                    string framePath = $"{path}.velocity_frame";
                    ValidateEntityReference(frame.Target, $"{framePath}.target", result);
                    ValidateChildPath(frame.ChildPath, $"{framePath}.child_path", result);
                    if (frame.Bone != null && string.IsNullOrWhiteSpace(frame.Bone))
                    {
                        result.AddError($"{framePath}.bone", "must name a bone.");
                    }
                }

                break;
            case VisualEffectBoundMeshesElement bound:
                ValidateBoundTarget(bound, path, result);
                if (!float.IsFinite(bound.DissolveNoiseCells) || bound.DissolveNoiseCells <= 0f)
                {
                    result.AddError($"{path}.dissolve_noise_cells", $"{bound.DissolveNoiseCells} must be a finite number above 0.");
                }

                break;
            case VisualEffectTrailElement trail:
                ValidateTrail(asset, trail, path, result);
                break;
            case VisualEffectGroupTintElement groupTint:
                if (string.IsNullOrWhiteSpace(groupTint.Group))
                {
                    result.AddError($"{path}.group", "a group_tint element needs the name of a render group.");
                }

                ValidateRequiredTrack(groupTint, VisualEffectProperty.TintColor, path, result);
                ValidateRequiredTrack(groupTint, VisualEffectProperty.TintAmount, path, result);
                break;
            case VisualEffectScreenVeilElement veil:
                if (VisualEffectScreenVeilElement.GetBlendName(veil.Blend) == null)
                {
                    result.AddError($"{path}.blend", $"{(int)veil.Blend} is not a blend of a screen veil: use alpha, additive or subtractive.");
                }

                if (VisualEffectScreenVeilElement.GetLayerName(veil.Layer) == null)
                {
                    result.AddError($"{path}.layer", $"{(int)veil.Layer} is not a layer: use below_ui or above_ui.");
                }

                ValidateRequiredTrack(veil, VisualEffectProperty.Color, path, result);
                break;
            case VisualEffectBeamElement beam:
                ValidateBeam(asset, beam, path, result);
                break;
        }

        ValidateTracks(asset, element, path, result);
    }

    private static void ValidateRequiredTrack(VisualEffectElement element, VisualEffectProperty property, string path, VisualEffectValidationResult result)
    {
        if (element.FindTrack(property) == null)
        {
            result.AddError($"{path}.tracks.{VisualEffectProperties.GetName(property)}", $"is required by a {DescribeType(element.Type)} element.");
        }
    }

    // ADR-0384: a grid of cells, a cadence and pages made of whole blocks of cells.
    private static void ValidateMeshFlipbook(VisualEffectMeshFlipbook flipbook, string path, VisualEffectValidationResult result)
    {
        if (!double.IsFinite(flipbook.FramesPerSecond) || flipbook.FramesPerSecond <= 0.0)
        {
            result.AddError($"{path}.frames_per_second", "must be a finite number greater than zero.");
        }

        bool gridValid = true;
        if (flipbook.Columns <= 0)
        {
            result.AddError($"{path}.columns", "must be an integer greater than zero.");
            gridValid = false;
        }

        if (flipbook.Rows <= 0)
        {
            result.AddError($"{path}.rows", "must be an integer greater than zero.");
            gridValid = false;
        }

        if (gridValid && flipbook.CellCount == 0)
        {
            result.AddError(path, $"columns × rows ({(long)flipbook.Columns * flipbook.Rows}) is more cells than an atlas can have.");
            gridValid = false;
        }

        if (flipbook.CellsPerPage is <= 0)
        {
            result.AddError($"{path}.cells_per_page", "must be an integer greater than zero.");
        }
        else if (gridValid && flipbook.EffectiveCellsPerPage is var cells && flipbook.CellCount % cells != 0)
        {
            result.AddError($"{path}.cells_per_page", $"{cells} does not divide columns × rows ({flipbook.CellCount}): a page is a whole block of cells.");
        }

        if (flipbook.FramesPerPage is <= 0)
        {
            result.AddError($"{path}.frames_per_page", "must be an integer greater than zero.");
        }

        if (flipbook.StartFrame < 0)
        {
            result.AddError($"{path}.start_frame", "must be zero or more.");
        }
    }

    // ADR-0410: whether the model has the clip is only known when the effect starts, as for a bone.
    private static void ValidateMeshMorph(VisualEffectMeshMorph morph, string path, VisualEffectValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(morph.Clip))
        {
            result.AddError($"{path}.clip", "must name a morph clip of the model.");
        }

        if (!double.IsFinite(morph.Speed) || morph.Speed <= 0.0)
        {
            result.AddError($"{path}.speed", "must be a finite number greater than zero.");
        }

        if (!double.IsFinite(morph.StartSeconds) || morph.StartSeconds < 0.0)
        {
            result.AddError($"{path}.start_seconds", "must be a finite number, zero or more.");
        }
    }

    private static void ValidateTrail(VisualEffectAsset asset, VisualEffectTrailElement trail, string path, VisualEffectValidationResult result)
    {
        if (!Enum.IsDefined(trail.Mode))
        {
            result.AddError($"{path}.mode", $"{(int)trail.Mode} is not a mode of a trail: use band or line.");
        }

        if (trail.Mode == VisualEffectTrailMode.Line)
        {
            ValidateTrailLine(asset, trail, path, result);
        }
        else
        {
            ValidateTrailAnchor(trail.Anchor, $"{path}.anchor", result);
            if (trail.SourceElement != null)
            {
                result.AddError($"{path}.source_element", "is only used with mode line.");
            }

            if (!IsFinite(trail.Base))
            {
                result.AddError($"{path}.base", "must be three finite numbers.");
            }

            if (!IsFinite(trail.Tip))
            {
                result.AddError($"{path}.tip", "must be three finite numbers.");
            }
            else if (IsFinite(trail.Base) && trail.Base == trail.Tip)
            {
                result.AddError($"{path}.tip", "must differ from base: the width of the ribbon is the distance from base to tip.");
            }
        }

        if (trail.Smoothing?.GetConfigurationError() is { } smoothingError)
        {
            int keyEnd = smoothingError.IndexOf(' ', StringComparison.Ordinal);
            result.AddError($"{path}.smoothing.{smoothingError[..keyEnd]}", smoothingError[(keyEnd + 1)..]);
        }

        if (trail.TextureAssetId == Guid.Empty)
        {
            result.AddError($"{path}.texture", "must name a texture, or be left out for a white ribbon.");
        }

        VisualEffectUvRect uv = trail.UvRect;
        if (!float.IsFinite(uv.U0) || !float.IsFinite(uv.V0) || !float.IsFinite(uv.U1) || !float.IsFinite(uv.V1))
        {
            result.AddError($"{path}.uv_rect", "must be four finite numbers.");
        }

        if (!Enum.IsDefined(trail.TextureMode))
        {
            result.AddError($"{path}.texture_mode", $"{(int)trail.TextureMode} is not a texture mode.");
        }

        if (!double.IsFinite(trail.SegmentLifetimeSeconds) || trail.SegmentLifetimeSeconds <= 0.0)
        {
            result.AddError($"{path}.segment_lifetime_seconds", "must be a finite number greater than zero.");
        }

        if (trail.MaxSamples is < VisualEffectTrailElement.MinSamples or > VisualEffectTrailElement.MaxSamplesLimit)
        {
            result.AddError($"{path}.max_samples", $"{trail.MaxSamples} is not from {VisualEffectTrailElement.MinSamples} to {VisualEffectTrailElement.MaxSamplesLimit}.");
        }

        if (!Enum.IsDefined(trail.Blend))
        {
            result.AddError($"{path}.blend", $"{(int)trail.Blend} is not a blend mode.");
        }

        if (trail.AgeColorStart.HasValue != trail.AgeColorEnd.HasValue)
        {
            result.AddError($"{path}.age_color", "needs both start and end.");
        }

        if (trail.AgeColorStart is { } start && !IsFinite(start))
        {
            result.AddError($"{path}.age_color.start", "must be four finite numbers.");
        }

        if (trail.AgeColorEnd is { } end && !IsFinite(end))
        {
            result.AddError($"{path}.age_color.end", "must be four finite numbers.");
        }
    }

    // ADR-0409: a line has a width of its own and follows an anchor, as a mesh does, or another element.
    private static void ValidateTrailLine(VisualEffectAsset asset, VisualEffectTrailElement trail, string path, VisualEffectValidationResult result)
    {
        if (!(float.IsFinite(trail.Width) && trail.Width > 0f))
        {
            result.AddError($"{path}.width", "must be a finite number of metres greater than zero.");
        }

        if (trail.WidthOverTrail is not { Count: > 0 })
        {
            result.AddError($"{path}.width_over_trail", "needs at least one key.");
        }
        else
        {
            for (int index = 0; index < trail.WidthOverTrail.Keys.Count; index++)
            {
                if (!(trail.WidthOverTrail.Keys[index].Value >= 0f))
                {
                    result.AddError($"{path}.width_over_trail.keys[{index}].value", "must be zero or more.");
                }
            }
        }

        if (!(float.IsFinite(trail.MinVertexDistance) && trail.MinVertexDistance >= 0f))
        {
            result.AddError($"{path}.min_vertex_distance", "must be a finite number of metres, zero or more.");
        }

        if (!Enum.IsDefined(trail.Alignment))
        {
            result.AddError($"{path}.alignment", "must be camera or axis.");
        }

        if (!IsFinite(trail.WidthAxis) || trail.WidthAxis == Vector3.Zero)
        {
            result.AddError($"{path}.width_axis", "must be three finite numbers, not all zero.");
        }

        if (!(float.IsFinite(trail.Jitter) && trail.Jitter >= 0f))
        {
            result.AddError($"{path}.jitter", "must be a finite number of metres, zero or more.");
        }

        if (!(float.IsFinite(trail.JitterIntervalSeconds) && trail.JitterIntervalSeconds >= 0f))
        {
            result.AddError($"{path}.jitter_interval_seconds", "must be a finite number, zero or more.");
        }

        if (trail.SourceElement != null)
        {
            if (trail.Anchor != null)
            {
                result.AddError($"{path}.anchor", "is exclusive with source_element: a line follows one of the two.");
            }

            ValidateTrailSource(asset, trail, $"{path}.source_element", result);
            return;
        }

        string anchorPath = $"{path}.anchor";
        if (trail.Anchor is not { } anchor)
        {
            result.AddError(anchorPath, "a line needs an anchor or source_element.");
            return;
        }

        ValidateAnchor(asset, anchor, anchorPath, result);
        if (anchor.Camera != null)
        {
            result.AddError($"{anchorPath}.camera", "is not supported by a line: the frame of a camera has no place in the world.");
        }

        if (anchor.Capture != null)
        {
            result.AddError($"{anchorPath}.capture", "is only supported on mesh elements.");
        }

        if (!anchor.Follow)
        {
            result.AddError($"{anchorPath}.follow", "cannot be false on a line: nothing would move.");
        }
    }

    private static void ValidateTrailSource(VisualEffectAsset asset, VisualEffectTrailElement trail, string path, VisualEffectValidationResult result)
    {
        int first = -1;
        for (int index = 0; index < asset.Elements.Count; index++)
        {
            if (!string.Equals(asset.Elements[index].Name, trail.SourceElement, StringComparison.Ordinal))
            {
                continue;
            }

            if (first >= 0)
            {
                result.AddError(path, $"'{trail.SourceElement}' names elements[{first}] and elements[{index}]: it must name one element.");
                return;
            }

            first = index;
        }

        if (first < 0 || string.IsNullOrEmpty(trail.SourceElement))
        {
            result.AddError(path, $"'{trail.SourceElement}' names no element of the effect.");
            return;
        }

        EffectAnchorData? anchor;
        switch (asset.Elements[first])
        {
            case VisualEffectMeshElement mesh:
                anchor = mesh.Anchor;
                break;
            case VisualEffectParticlesElement particles:
                anchor = particles.Anchor;
                break;
            default:
                result.AddError(path, $"'{trail.SourceElement}' is not a mesh or particles element.");
                return;
        }

        if (anchor?.Camera != null)
        {
            result.AddError(path, $"'{trail.SourceElement}' is anchored to the camera: its frame has no place in the world.");
        }
    }

    // ADR-0380: a band follows a single target, optionally one of its bones; it takes no anchor from the action.
    private static void ValidateTrailAnchor(EffectAnchorData? anchor, string path, VisualEffectValidationResult result)
    {
        if (anchor == null)
        {
            result.AddError(path, "a trail element needs an anchor with a target.");
            return;
        }

        if (anchor.Target == null)
        {
            result.AddError($"{path}.target", "a trail element needs the name of an entity or a $role.");
        }
        else
        {
            ValidateEntityReference(anchor.Target, $"{path}.target", result);
        }

        ValidateChildPath(anchor.ChildPath, $"{path}.child_path", result);
        if (anchor.Bone != null && string.IsNullOrWhiteSpace(anchor.Bone))
        {
            result.AddError($"{path}.bone", "must name a bone.");
        }

        if (GetBonePoseSampleError(anchor) is { } bonePoseSampleError)
        {
            result.AddError($"{path}.bone_pose_sample", bonePoseSampleError);
        }

        const string unsupported = "is not supported in the anchor of a trail element.";
        if (anchor.Position.HasValue)
        {
            result.AddError($"{path}.position", unsupported);
        }

        if (anchor.Targets.Count > 0)
        {
            result.AddError($"{path}.targets", unsupported);
        }

        if (anchor.Camera != null)
        {
            result.AddError($"{path}.camera", unsupported);
        }

        if (anchor.Capture != null)
        {
            result.AddError($"{path}.capture", unsupported);
        }

        if (anchor.Offset != Vector3.Zero)
        {
            result.AddError($"{path}.offset", unsupported + " Use base and tip.");
        }

        if (anchor.OffsetScaleParameters.Count > 0)
        {
            result.AddError($"{path}.offset_scale", unsupported);
        }

        if (anchor.OffsetTurnParameter != null)
        {
            result.AddError($"{path}.offset_turn_degrees", unsupported);
        }

        if (anchor.OffsetAddParameters.Count > 0)
        {
            result.AddError($"{path}.offset_add", unsupported);
        }

        if (anchor.InheritBoneRotation)
        {
            result.AddError($"{path}.inherit_bone_rotation", unsupported);
        }

        if (anchor.OffsetInBoneSpace)
        {
            result.AddError($"{path}.offset_in_bone_space", unsupported);
        }

        if (anchor.Axes != EffectAnchorAxes.Bone)
        {
            result.AddError($"{path}.axes", unsupported + " The base and the tip are in the axes of the bone.");
        }

        if (anchor.GroundHeight.HasValue)
        {
            result.AddError($"{path}.ground_height", unsupported);
        }

        if (anchor.BoneWalk != null)
        {
            result.AddError($"{path}.bone_walk", unsupported);
        }

        if (!anchor.Follow)
        {
            result.AddError($"{path}.follow", unsupported + " A trail follows its anchor at every step.");
        }
    }

    private static void ValidateBoundTarget(VisualEffectBoundMeshesElement bound, string path, VisualEffectValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(bound.Target))
        {
            result.AddError($"{path}.target", "a bound_meshes element needs the name of an entity or a $role.");
        }
        else
        {
            ValidateEntityReference(bound.Target, $"{path}.target", result);
        }

        ValidateChildPath(bound.ChildPath, $"{path}.child_path", result);

        if (bound.ComponentNameFilter != null && string.IsNullOrWhiteSpace(bound.ComponentNameFilter))
        {
            result.AddError($"{path}.component_filter", "must name a component, or be left out to take every skinned mesh of the entity.");
        }
    }

    private static void ValidateEntityReference(string reference, string path, VisualEffectValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            result.AddError(path, "must not be empty.");
        }
        else if (CutsceneRoles.IsRoleReference(reference) && !CutsceneRoles.IsValidName(CutsceneRoles.GetRoleName(reference)))
        {
            result.AddError(path, $"'{reference}' is not a role reference: after '$' use ASCII letters, digits, '-' and '_'.");
        }
    }

    /// <summary>
    /// The reason a mesh cannot face the camera with <paramref name="anchor"/>, its own or the one of the action (ADR-0412), or null.
    /// </summary>
    internal static string? GetFacingError(VisualEffectMeshElement mesh, EffectAnchorData? anchor)
        => mesh.Facing == CameraFacingMode.None ? null
            : anchor is { InheritBoneRotation: true } ? "is exclusive with inherit_bone_rotation: both give the orientation of the mesh."
            : anchor is { Camera: not null } ? "is exclusive with a camera anchor: the mesh already has the axes of the camera."
            : anchor is { Capture: not null } ? "is exclusive with a capture anchor: the mesh already has the axes of the image."
            : null;

    /// <summary>
    /// What is wrong in the camera source of an anchor (ADR-0412), with the key it is about: its own values, and the options that
    /// read an entity or the world. Empty for an anchor with another source.
    /// </summary>
    internal static IEnumerable<(string Key, string Problem)> GetCameraAnchorErrors(EffectAnchorData anchor)
    {
        if (anchor.Camera is not { } camera)
        {
            yield break;
        }

        if (!float.IsFinite(camera.Distance) || camera.Distance <= 0f)
        {
            yield return ("camera.distance", "must be a finite number of metres greater than zero.");
        }

        if (!Enum.IsDefined(camera.Unit))
        {
            yield return ("camera.unit", $"{(int)camera.Unit} is not a unit.");
        }

        const string unsupported = "is not supported with a camera anchor.";
        if (anchor.ChildPath != null)
        {
            yield return ("child_path", unsupported);
        }

        if (anchor.Bone != null)
        {
            yield return ("bone", unsupported);
        }

        if (anchor.BoneWalk != null)
        {
            yield return ("bone_walk", unsupported);
        }

        if (anchor.InheritBoneRotation)
        {
            yield return ("inherit_bone_rotation", unsupported);
        }

        if (anchor.OffsetInBoneSpace)
        {
            yield return ("offset_in_bone_space", unsupported);
        }

        if (anchor.GroundHeight.HasValue)
        {
            yield return ("ground_height", unsupported);
        }

        if (!anchor.Follow)
        {
            yield return ("follow", unsupported + " The element follows the camera of each view.");
        }
    }

    /// <summary>
    /// What a particles element does not take from the camera source of <paramref name="anchor"/>, its own or the one of the action
    /// (ADR-0412), with the key of the element it is about; null when it takes it all.
    /// </summary>
    internal static (string Key, string Problem)? GetParticlesCameraError(VisualEffectParticlesElement particles, EffectAnchorData? anchor)
        => anchor?.Camera is not { } camera ? null
            : camera.Unit != EffectCameraUnit.Meters
                ? ("anchor.camera.unit", "must be meters for a particles element: the size of a particle does not follow the scale of its emitter.")
            : particles.VelocityFrame != null
                ? ("velocity_frame", "is not supported with a camera anchor: it needs emitters in World simulation, a camera anchor needs Local ones.")
            : null;

    /// <summary>The reason the axes source of an anchor of a mesh or particles element is refused (ADR-0396), or null.</summary>
    internal static string? GetAxesError(EffectAnchorData anchor)
        => anchor.Axes switch
        {
            EffectAnchorAxes.Bone => null,
            EffectAnchorAxes.Root or EffectAnchorAxes.RootYaw when !anchor.RequiresBonePose
                => "has no effect without inherit_bone_rotation or offset_in_bone_space.",
            EffectAnchorAxes.Root when anchor.Bone == null && anchor.BoneWalk == null
                => "root needs a bone or a bone walk: without them the anchor already takes the axes of the root.",
            EffectAnchorAxes.Root or EffectAnchorAxes.RootYaw => null,
            _ => "must be bone, root or root_yaw.",
        };

    internal static string? GetBonePoseSampleError(EffectAnchorData anchor)
        => anchor.BonePoseSample switch
        {
            EffectBonePoseSample.CurrentLogicalPose => null,
            EffectBonePoseSample.StepStart => anchor.HasSingleBoneSource ? null : "step_start needs a single target with a named bone or a bone walk.",
            _ => "must select the current logical pose or step_start.",
        };

    // ADR-0411: the second anchor of an element.
    private static void ValidateEndAnchor(VisualEffectAsset asset, IVisualEffectPathElement element, string path, VisualEffectValidationResult result)
    {
        ValidatePath(asset, element, path, result);
        if (element.EndAnchor is not { } end)
        {
            return;
        }

        string endPath = $"{path}.end_anchor";
        ValidateAnchor(asset, end, endPath, result);
        if (end.InheritBoneRotation)
        {
            result.AddError($"{endPath}.inherit_bone_rotation", "is not supported at the end of a path: the element takes its rotation from its first anchor.");
        }

        if (end.BoneWalk != null)
        {
            result.AddError($"{endPath}.bone_walk", "is not supported at the end of a path: an element draws one bone, for its first anchor.");
        }

        if (end.Camera != null)
        {
            result.AddError($"{endPath}.camera", NoPlaceInTheWorld);
        }

        if (end.Capture != null)
        {
            result.AddError($"{endPath}.capture", "is not supported at an end of a path.");
        }

        if (GetPathStartError(element, element.Anchor) is { } startError)
        {
            result.AddError($"{path}.{startError.Key}", startError.Problem);
        }
    }

    // ADR-0411: how the element goes from one anchor to the other.
    private static void ValidatePath(VisualEffectAsset asset, IVisualEffectPathElement element, string path, VisualEffectValidationResult result)
    {
        if (element.Path is not { } way)
        {
            return;
        }

        string wayPath = $"{path}.path";
        if (element.EndAnchor == null)
        {
            result.AddError(wayPath, "needs end_anchor.");
        }

        if (way.Speed is { } speed)
        {
            if (!float.IsFinite(speed) || speed <= 0f)
            {
                result.AddError($"{wayPath}.speed", "must be a finite number of metres per second greater than zero.");
            }

            if (((VisualEffectElement)element).FindTrack(VisualEffectProperty.PathProgress) != null)
            {
                result.AddError($"{wayPath}.speed", "is exclusive with a path_progress track: both give the progress.");
            }
        }

        if (!Enum.IsDefined(way.AtArrival))
        {
            result.AddError($"{wayPath}.at_arrival", $"{(int)way.AtArrival} is not an arrival.");
        }

        if (!Enum.IsDefined(way.Orient))
        {
            result.AddError($"{wayPath}.orient", $"{(int)way.Orient} is not an orientation.");
        }
        else if (way.Orient == EffectPathOrientation.Along && element is VisualEffectMeshElement { Facing: not CameraFacingMode.None })
        {
            result.AddError($"{wayPath}.orient", "along is exclusive with facing: both give the orientation of the mesh.");
        }

        if (way.Arc is { } arc)
        {
            ValidateFinite(arc.Side, $"{wayPath}.arc.side", result);
            ValidateFinite(arc.Up, $"{wayPath}.arc.up", result);
            if (arc.ScaleByParameter != null)
            {
                ValidateParameterReference(asset, arc.ScaleByParameter, $"{wayPath}.arc.scale_by", result);
            }
        }

        if (way.Wave is { } wave)
        {
            ValidateFinite(wave.Side, $"{wayPath}.wave.side", result);
            ValidateFinite(wave.Up, $"{wayPath}.wave.up", result);
            ValidateFinite(wave.PhaseDegrees, $"{wayPath}.wave.phase_degrees", result);
            if (!float.IsFinite(wave.FrequencyHz) || wave.FrequencyHz <= 0f)
            {
                result.AddError($"{wayPath}.wave.frequency_hz", "must be a finite number greater than zero.");
            }

            if (wave.ScaleByParameter != null)
            {
                ValidateParameterReference(asset, wave.ScaleByParameter, $"{wayPath}.wave.scale_by", result);
            }
        }
    }

    private static void ValidateFinite(float value, string path, VisualEffectValidationResult result)
    {
        if (!float.IsFinite(value))
        {
            result.AddError(path, "must be a finite number.");
        }
    }

    private const string NoPlaceInTheWorld = "is not supported at an end of a path: the frame of a camera has no place in the world.";

    /// <summary>
    /// What the path of <paramref name="element"/> does not take from <paramref name="anchor"/>, its first anchor or the one of the action
    /// (ADR-0411), with the key of the element it is about; null when it takes it all or has no path.
    /// </summary>
    internal static (string Key, string Problem)? GetPathStartError(IVisualEffectPathElement element, EffectAnchorData? anchor)
        => element.EndAnchor == null ? null
            : anchor?.Camera != null ? ("anchor.camera", NoPlaceInTheWorld)
            : anchor?.Capture != null ? ("end_anchor", UnsupportedWithCaptureAnchor)
            : element.Path?.Orient == EffectPathOrientation.Along && anchor is { InheritBoneRotation: true }
                ? ("path.orient", "along is exclusive with inherit_bone_rotation: both give the orientation of the element.")
            : null;

    private static void ValidateAnchor(VisualEffectAsset asset, EffectAnchorData? anchor, string path, VisualEffectValidationResult result)
    {
        if (anchor == null)
        {
            return;
        }

        int sources = (anchor.Position.HasValue ? 1 : 0) + (anchor.Target != null ? 1 : 0) + (anchor.Targets.Count > 0 ? 1 : 0) + (anchor.Camera != null ? 1 : 0)
            + (anchor.Capture != null ? 1 : 0);
        if (sources != 1)
        {
            result.AddError(path, "needs exactly one of position, target, targets, camera and capture.");
        }

        foreach ((string key, string problem) in GetCameraAnchorErrors(anchor))
        {
            result.AddError($"{path}.{key}", problem);
        }

        foreach ((string key, string problem) in GetCaptureAnchorErrors(anchor))
        {
            result.AddError($"{path}.{key}", problem);
        }

        if (anchor.Position is { } position && !IsFinite(position))
        {
            result.AddError($"{path}.position", "must be three finite numbers.");
        }

        if (anchor.Bone != null)
        {
            if (anchor.Target == null)
            {
                result.AddError($"{path}.bone", "needs target.");
            }
            else if (string.IsNullOrWhiteSpace(anchor.Bone))
            {
                result.AddError($"{path}.bone", "must name a bone.");
            }
        }

        if (anchor.BoneWalk != null)
        {
            string walkPath = $"{path}.bone_walk";
            if (anchor.Bone != null)
            {
                result.AddError(walkPath, "bone and bone_walk are exclusive.");
            }

            if (!anchor.HasSingleTarget)
            {
                result.AddError(walkPath, "needs a single target.");
            }

            if (FindBoneWalk(asset, anchor.BoneWalk) is not { } walk)
            {
                result.AddError(walkPath, $"'{anchor.BoneWalk}' names no bone walk of the effect.");
            }
            else if (!string.Equals(walk.Target, anchor.Target, StringComparison.Ordinal)
                     || !string.Equals(walk.ChildPath, anchor.ChildPath, StringComparison.Ordinal))
            {
                result.AddError(walkPath, $"the target and child_path of the anchor must be those of the bone walk '{walk.Name}'.");
            }
        }

        // ADR-0385: without a bone, the two options read the rigid axes of the root of the single target.
        if (anchor.RequiresBonePose && !anchor.HasSingleTarget)
        {
            result.AddError(path, "inherit_bone_rotation and offset_in_bone_space need a single target, with or without a bone.");
        }

        if (GetBonePoseSampleError(anchor) is { } bonePoseSampleError)
        {
            result.AddError($"{path}.bone_pose_sample", bonePoseSampleError);
        }

        if (GetAxesError(anchor) is { } axesError)
        {
            result.AddError($"{path}.axes", axesError);
        }

        if (anchor.GroundHeight is { } height && !float.IsFinite(height))
        {
            result.AddError($"{path}.ground_height", "must be a finite number.");
        }

        if (anchor.Target != null)
        {
            ValidateEntityReference(anchor.Target, $"{path}.target", result);
        }

        if (anchor.ChildPath != null)
        {
            if (anchor.Target == null || anchor.Position.HasValue || anchor.Targets.Count > 0)
            {
                result.AddError($"{path}.child_path", "needs a single target.");
            }

            ValidateChildPath(anchor.ChildPath, $"{path}.child_path", result);
        }

        for (int index = 0; index < anchor.Targets.Count; index++)
        {
            ValidateEntityReference(anchor.Targets[index], $"{path}.targets[{index}]", result);
        }

        if (!IsFinite(anchor.Offset))
        {
            result.AddError($"{path}.offset", "must be three finite numbers.");
        }

        ValidateParameterTriple(asset, anchor.OffsetScaleParameters, $"{path}.offset_scale", result);
        ValidateParameterTriple(asset, anchor.OffsetAddParameters, $"{path}.offset_add", result);
        if (anchor.OffsetTurnParameter != null)
        {
            ValidateParameterReference(asset, anchor.OffsetTurnParameter, $"{path}.offset_turn_degrees", result);
        }
    }

    internal static bool IsValidChildPath(string path)
    {
        string[] segments = path.Split('/');
        for (int index = 0; index < segments.Length; index++)
        {
            string segment = segments[index];
            if (string.IsNullOrWhiteSpace(segment) || segment is "." or "..")
            {
                return false;
            }
        }

        return true;
    }

    private static void ValidateChildPath(string? childPath, string path, VisualEffectValidationResult result)
    {
        if (childPath != null && !IsValidChildPath(childPath))
        {
            result.AddError(path, "must contain non-empty child names separated by '/', without '.' or '..' segments.");
        }
    }

    private static void ValidateParameterTriple(VisualEffectAsset asset, List<string> names, string path, VisualEffectValidationResult result)
    {
        if (names.Count == 0)
        {
            return;
        }

        if (names.Count != 3)
        {
            result.AddError(path, $"must list three parameter names (x, y, z), but lists {names.Count}.");
            return;
        }

        for (int index = 0; index < names.Count; index++)
        {
            ValidateParameterReference(asset, names[index], $"{path}[{index}]", result);
        }
    }

    // The types are those of the particle effect, read when the effect starts; the form and the names are checked here.
    private static void ValidateParticleParameters(VisualEffectAsset asset, VisualEffectParticlesElement particles, string path,
        VisualEffectValidationResult result)
    {
        foreach ((string name, VisualEffectParticleParameter parameter) in particles.Parameters)
        {
            string entryPath = $"{path}.parameters.{name}";
            int forms = (parameter.Value != null ? 1 : 0) + (parameter.Parameter != null ? 1 : 0) + (parameter.Parameters != null ? 1 : 0);
            if (forms != 1)
            {
                result.AddError(entryPath, "needs exactly one of value, parameter and parameters.");
            }
            else if (parameter.Value is { } value && (value.Length is not (1 or 3 or 4) || Array.Exists(value, static v => !float.IsFinite(v))))
            {
                result.AddError($"{entryPath}.value", "must hold one, three or four finite numbers.");
            }
            else if (parameter.Parameter is { } single)
            {
                ValidateParameterReference(asset, single, $"{entryPath}.parameter", result);
            }
            else if (parameter.Parameters is { } names)
            {
                if (names.Length is not (3 or 4))
                {
                    result.AddError($"{entryPath}.parameters", "must name three parameters for a vector or four for a colour.");
                }

                for (int index = 0; index < names.Length; index++)
                {
                    if (!string.IsNullOrEmpty(names[index]))
                    {
                        ValidateParameterReference(asset, names[index], $"{entryPath}.parameters[{index}]", result);
                    }
                }
            }
        }
    }

    private static void ValidateParameterReference(VisualEffectAsset asset, string name, string path, VisualEffectValidationResult result)
    {
        if (!CutscenePlayParameters.IsValidName(name))
        {
            result.AddError(path, $"'{name}' is not a parameter name: use ASCII letters, digits, '-' and '_'.");
            return;
        }

        for (int index = 0; index < asset.Parameters.Count; index++)
        {
            if (asset.Parameters[index].Name == name)
            {
                return;
            }
        }

        result.AddError(path, $"the parameter '{name}' is not declared by the effect.");
    }

    private static void ValidateTracks(VisualEffectAsset asset, VisualEffectElement element, string path, VisualEffectValidationResult result)
    {
        for (int index = 0; index < element.Tracks.Count; index++)
        {
            VisualEffectPropertyTrack entry = element.Tracks[index];
            string trackPath = $"{path}.tracks.{VisualEffectProperties.GetName(entry.Property)}";

            for (int other = 0; other < index; other++)
            {
                if (element.Tracks[other].Property == entry.Property)
                {
                    result.AddError(trackPath, "the property has two tracks.");
                    break;
                }
            }

            if (!VisualEffectProperties.IsAllowed(element.Type, entry.Property))
            {
                result.AddError(trackPath, $"a {DescribeType(element.Type)} element cannot animate {VisualEffectProperties.GetName(entry.Property)}.");
            }

            if (entry.Property == VisualEffectProperty.UvOffset && element is VisualEffectMeshElement { Flipbook: not null })
            {
                result.AddError(trackPath, "a texture offset cannot be used with a flipbook: it would show the neighbouring cells.");
            }

            if (entry.Property == VisualEffectProperty.PathProgress && element is IVisualEffectPathElement { EndAnchor: null })
            {
                result.AddError(trackPath, "needs end_anchor.");
            }

            ValidateTrack(asset, element.Type, entry.Property, entry.Track, trackPath, result);
        }
    }

    private static void ValidateTrack(VisualEffectAsset asset, VisualEffectElementType elementType, VisualEffectProperty property, EffectTrack track, string path, VisualEffectValidationResult result)
    {
        EffectTrackKind? fixedKind = VisualEffectProperties.GetFixedKind(property);
        if (fixedKind != null && track.Kind != fixedKind)
        {
            result.AddError(path, $"the track holds {track.Kind} values, but {VisualEffectProperties.GetName(property)} takes {fixedKind}.");
        }
        else if (fixedKind == null && track.Kind is not (EffectTrackKind.Number or EffectTrackKind.Vector3))
        {
            result.AddError(path, $"the track holds {track.Kind} values, but scale takes a number or a vector.");
        }

        if (track.KeyCount == 0)
        {
            result.AddError(path, "the track has no key.");
        }

        double duration = asset.DurationSeconds;
        for (int index = 0; index < track.KeyCount; index++)
        {
            EffectTrackKey key = track.Keys[index];
            if (key.Time < 0.0 || (double.IsFinite(duration) && key.Time > duration))
            {
                result.AddError($"{path}.keys[{index}].t", $"{key.Time} is outside the duration of the effect (0 to {duration}).");
            }

            if (track.Kind == EffectTrackKind.Enum && !VisualEffectProperties.IsEnumValueDefined(property, (int)MathF.Round(key.Value.X)))
            {
                result.AddError($"{path}.keys[{index}].v", $"{key.Value.X} is not a value of {VisualEffectProperties.GetName(property)}: use {VisualEffectProperties.GetEnumValueNamesText(property)}.");
            }
            else if (property is VisualEffectProperty.DissolveAmount or VisualEffectProperty.DissolveEdgeWidth
                && !(key.Value.X >= 0f && key.Value.X <= 1f))
            {
                result.AddError($"{path}.keys[{index}].v", $"{key.Value.X} is outside the range of {VisualEffectProperties.GetName(property)} (0 to 1).");
            }
            else if (property == VisualEffectProperty.DissolveEdgeColor
                && !(key.Value.X >= 0f && key.Value.Y >= 0f && key.Value.Z >= 0f && IsFinite(key.Value)))
            {
                result.AddError($"{path}.keys[{index}].v", "the components of the edge colour must be finite numbers, 0 or more (above 1 is allowed).");
            }
            else if (elementType == VisualEffectElementType.Particles && property == VisualEffectProperty.Color
                && !(key.Value.X >= 0f && key.Value.Y >= 0f && key.Value.Z >= 0f && IsFinite(key.Value)))
            {
                // ADR-0397: the factor of the colour of the particles; the colour track of a mesh keeps its rule (O16).
                result.AddError($"{path}.keys[{index}].v", "the components of the colour of particles must be finite numbers, 0 or more (above 1 is allowed).");
            }
            else if (elementType == VisualEffectElementType.GroupTint && property == VisualEffectProperty.TintAmount
                && !(key.Value.X >= 0f && key.Value.X <= 1f))
            {
                // ADR-0436: the tracks of the base tint of a skinned mesh keep their rule.
                result.AddError($"{path}.keys[{index}].v", $"{key.Value.X} is outside the range of the amount of a group tint (0 to 1).");
            }
            else if (elementType == VisualEffectElementType.GroupTint && property == VisualEffectProperty.TintColor
                && !(key.Value.X >= 0f && key.Value.Y >= 0f && key.Value.Z >= 0f && IsFinite(key.Value)))
            {
                result.AddError($"{path}.keys[{index}].v", "the components of the colour of a group tint must be finite numbers, 0 or more (above 1 is allowed).");
            }
            else if (elementType == VisualEffectElementType.ScreenVeil && property == VisualEffectProperty.Opacity && !IsRatio(key.Value.X))
            {
                // ADR-0434: a veil is drawn in display colours after the tonemapping; nothing above 1 would show.
                result.AddError($"{path}.keys[{index}].v", $"{key.Value.X} is outside the range of the opacity of a screen veil (0 to 1).");
            }
            else if (elementType == VisualEffectElementType.ScreenVeil && property == VisualEffectProperty.Color
                && !(IsRatio(key.Value.X) && IsRatio(key.Value.Y) && IsRatio(key.Value.Z)))
            {
                result.AddError($"{path}.keys[{index}].v", "the components of the colour of a screen veil are display colours, from 0 to 1.");
            }
            else if (elementType == VisualEffectElementType.Beam && GetBeamKeyError(property, key.Value) is { } beamError)
            {
                result.AddError($"{path}.keys[{index}].v", beamError);
            }
        }

        // The smooth curve belongs to the cutscenes (ADR-0638): no version of the visual effect format holds it.
        bool smooth = track.Interpolation == EffectTrackInterpolation.Smooth;
        for (int index = 0; index < track.KeyCount; index++)
        {
            smooth |= track.Keys[index].Interpolation == EffectTrackInterpolation.Smooth;
        }

        if (smooth)
        {
            result.AddError($"{path}.interpolation", $"must be one of {EffectTrackInterpolations.NamesText}, but is \"smooth\".");
        }

        bool steppedKind = track.Kind is EffectTrackKind.Boolean or EffectTrackKind.Enum;
        if (track.ScaleByParameter != null)
        {
            if (steppedKind)
            {
                result.AddError($"{path}.scale_by", "does not apply to a track of booleans or choices.");
            }
            else
            {
                ValidateParameterReference(asset, track.ScaleByParameter, $"{path}.scale_by", result);
            }
        }

        if (track.Min is { } min)
        {
            if (steppedKind)
            {
                result.AddError($"{path}.min", "does not apply to a track of booleans or choices.");
            }
            else if (!float.IsFinite(min))
            {
                result.AddError($"{path}.min", "must be a finite number.");
            }
        }

        if (track.Max is { } max)
        {
            if (steppedKind)
            {
                result.AddError($"{path}.max", "does not apply to a track of booleans or choices.");
            }
            else if (!float.IsFinite(max))
            {
                result.AddError($"{path}.max", "must be a finite number.");
            }
        }

        if (!steppedKind && track.Min is { } low && track.Max is { } high && float.IsFinite(low) && float.IsFinite(high) && low > high)
        {
            result.AddError(path, $"min ({low}) is greater than max ({high}).");
        }
    }

    private static string DescribeType(VisualEffectElementType type)
    {
        return type switch
        {
            VisualEffectElementType.Mesh => "mesh",
            VisualEffectElementType.Particles => "particles",
            VisualEffectElementType.Trail => "trail",
            VisualEffectElementType.GroupTint => "group_tint",
            VisualEffectElementType.ScreenVeil => "screen_veil",
            VisualEffectElementType.Beam => "beam",
            _ => "bound_meshes",
        };
    }

    private static bool IsRatio(float value) => value >= 0f && value <= 1f;

    private static bool IsFinite(Vector3 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
    }

    private static bool IsFinite(Vector4 value)
    {
        return float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) && float.IsFinite(value.W);
    }
}
