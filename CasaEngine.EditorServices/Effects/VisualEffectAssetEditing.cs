#nullable enable

using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Models;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Effects;

/// <summary>
/// The edits an editor makes to a <see cref="VisualEffectAsset"/> (ADR-0351), without any UI: adding, moving and removing
/// elements, parameters, tracks and keys. A track keeps its kind, its interpolation and its keys read-only, so an edit builds
/// a new <see cref="EffectTrack"/> that takes the place of the old one in its element. Every method either makes the whole edit
/// or none of it. The asset is not validated here: an edit may leave a problem that <see cref="VisualEffectValidator"/> reports.
/// </summary>
public static partial class VisualEffectAssetEditing
{
    /// <summary>The time, in seconds, a key is added after the last one of its track when there is room.</summary>
    public const double DefaultKeySpacingSeconds = 0.1;

    /// <summary>The element of a given type, with its defaults: it starts with the effect and lasts as long as the effect.</summary>
    public static VisualEffectElement AddElement(VisualEffectAsset asset, VisualEffectElementType type)
    {
        ArgumentNullException.ThrowIfNull(asset);

        VisualEffectElement element = type switch
        {
            VisualEffectElementType.Mesh => new VisualEffectMeshElement(),
            VisualEffectElementType.Particles => new VisualEffectParticlesElement(),
            VisualEffectElementType.BoundMeshes => new VisualEffectBoundMeshesElement(),

            // ADR-0380: on the root of the actor, from its origin to one metre above it, each segment drawn a tenth of a second.
            VisualEffectElementType.Trail => new VisualEffectTrailElement
            {
                Anchor = new EffectAnchorData { Target = "$actor" },
                Base = Vector3.Zero,
                Tip = new Vector3(0f, 1f, 0f),
                SegmentLifetimeSeconds = 0.1,
            },
            VisualEffectElementType.GroupTint => CreateGroupTint(),
            VisualEffectElementType.ScreenVeil => CreateScreenVeil(),

            // ADR-0416: from the anchor of the action to its first target, a little off the straight line.
            VisualEffectElementType.Beam => new VisualEffectBeamElement
            {
                EndAnchor = new EffectAnchorData { Target = DefaultEndAnchorTarget },
                Width = 0.05f,
                Jitter = 0.1f,
            },
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown element type."),
        };
        asset.Elements.Add(element);
        return element;
    }

    private const string DefaultTintedGroup = "scenery";

    // ADR-0436: both tracks are required, so the new element has them, black at an amount of 0, on a group to rename.
    private static VisualEffectGroupTintElement CreateGroupTint()
    {
        var element = new VisualEffectGroupTintElement { Group = DefaultTintedGroup };
        var color = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Linear);
        color.AddVectorKey(0.0, Vector3.Zero);
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintColor, color));
        var amount = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        amount.AddNumberKey(0.0, 0f);
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.TintAmount, amount));
        return element;
    }

    // ADR-0434: the colour is required and the opacity is what a flash or a held veil animates: a new one is half white.
    private static VisualEffectScreenVeilElement CreateScreenVeil()
    {
        var element = new VisualEffectScreenVeilElement();
        var color = new EffectTrack(EffectTrackKind.Color, EffectTrackInterpolation.Linear);
        color.AddVectorKey(0.0, Vector3.One);
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Color, color));
        var opacity = new EffectTrack(EffectTrackKind.Number, EffectTrackInterpolation.Linear);
        opacity.AddNumberKey(0.0, 0.5f);
        element.Tracks.Add(new VisualEffectPropertyTrack(VisualEffectProperty.Opacity, opacity));
        return element;
    }

    /// <summary>
    /// Edits the trail element at <paramref name="index"/> (ADR-0380): <paramref name="change"/> is made on a copy of the element,
    /// kept only when the format accepts it. A refused edit leaves the effect as it was and gives, in <paramref name="error"/>, the
    /// first problem it would add to the element; problems the element already had do not refuse an edit.
    /// </summary>
    public static bool TryEditTrail(VisualEffectAsset asset, int index, Action<VisualEffectTrailElement> change, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(change);

        if (index < 0 || index >= asset.Elements.Count || asset.Elements[index] is not VisualEffectTrailElement trail)
        {
            error = "There is no trail element at this place.";
            return false;
        }

        string path = $"elements[{index}]";
        var before = new HashSet<VisualEffectValidationMessage>(ElementProblems(asset.Validate(), path));
        var trial = new VisualEffectTrailElement();
        CopyTrail(trail, trial);
        change(trial);
        VisualEffectValidationResult after;
        asset.Elements[index] = trial;
        try
        {
            after = asset.Validate();
        }
        finally
        {
            asset.Elements[index] = trail;
        }

        foreach (VisualEffectValidationMessage problem in ElementProblems(after, path))
        {
            if (!before.Contains(problem))
            {
                error = $"{problem.Path}: {problem.Message}";
                return false;
            }
        }

        CopyTrail(trial, trail);
        error = string.Empty;
        return true;
    }

    /// <summary>The length of a texture the editor gives a beam whose texture mode becomes <c>tile</c> (ADR-0416): the format requires one.</summary>
    public const float DefaultBeamTileLength = 1f;

    /// <summary>The branches the editor gives a beam (ADR-0416): the format requires a count.</summary>
    public const int DefaultBeamBranchCount = 3;

    /// <summary>
    /// Edits the beam element at <paramref name="index"/> (ADR-0416), as <see cref="TryEditTrail"/> edits a trail: <paramref name="change"/>
    /// is made on a copy, kept only when it adds no problem to the element; a refused edit leaves the effect as it was and gives the first
    /// problem in <paramref name="error"/>. A curve or a gradient is replaced, not changed in place.
    /// </summary>
    public static bool TryEditBeam(VisualEffectAsset asset, int index, Action<VisualEffectBeamElement> change, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(change);

        if (index < 0 || index >= asset.Elements.Count || asset.Elements[index] is not VisualEffectBeamElement beam)
        {
            error = "There is no beam element at this place.";
            return false;
        }

        VisualEffectBeamElement trial = CopyBeam(beam);
        change(trial);
        return TryReplace(asset, index, () => asset.Elements[index] = trial, () => asset.Elements[index] = beam, out error);
    }

    /// <summary>The frames per second of a flipbook the editor gives a mesh element (ADR-0384): the format requires a value.</summary>
    public const double DefaultMeshFlipbookFramesPerSecond = 10.0;

    /// <summary>
    /// Gives the mesh element at <paramref name="index"/> a flipbook of one cell at <see cref="DefaultMeshFlipbookFramesPerSecond"/>,
    /// or removes its flipbook (ADR-0384). False when there is no mesh element at this place, when nothing changes, or when the
    /// mesh has a texture offset track, which a flipbook does not go with (ADR-0414).
    /// </summary>
    public static bool TrySetMeshFlipbook(VisualEffectAsset asset, int index, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.Elements.Count || asset.Elements[index] is not VisualEffectMeshElement mesh
            || (mesh.Flipbook != null) == enabled
            || (enabled && mesh.FindTrack(VisualEffectProperty.UvOffset) != null))
        {
            return false;
        }

        mesh.Flipbook = enabled ? new VisualEffectMeshFlipbook { FramesPerSecond = DefaultMeshFlipbookFramesPerSecond } : null;
        return true;
    }

    /// <summary>
    /// Edits the flipbook of the mesh element at <paramref name="index"/> (ADR-0384), as <see cref="TryEditTrail"/> edits a trail:
    /// <paramref name="change"/> is made on a copy, kept only when it adds no problem to the element; a refused edit leaves the
    /// effect as it was and gives the first problem in <paramref name="error"/>.
    /// </summary>
    public static bool TryEditMeshFlipbook(VisualEffectAsset asset, int index, Action<VisualEffectMeshFlipbook> change, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(change);

        if (index < 0 || index >= asset.Elements.Count || asset.Elements[index] is not VisualEffectMeshElement { Flipbook: { } flipbook } mesh)
        {
            error = "There is no mesh flipbook at this place.";
            return false;
        }

        string path = $"elements[{index}]";
        var before = new HashSet<VisualEffectValidationMessage>(ElementProblems(asset.Validate(), path));
        var trial = new VisualEffectMeshFlipbook();
        CopyFlipbook(flipbook, trial);
        change(trial);
        VisualEffectValidationResult after;
        mesh.Flipbook = trial;
        try
        {
            after = asset.Validate();
        }
        finally
        {
            mesh.Flipbook = flipbook;
        }

        foreach (VisualEffectValidationMessage problem in ElementProblems(after, path))
        {
            if (!before.Contains(problem))
            {
                error = $"{problem.Path}: {problem.Message}";
                return false;
            }
        }

        CopyFlipbook(trial, flipbook);
        error = string.Empty;
        return true;
    }

    private static void CopyFlipbook(VisualEffectMeshFlipbook source, VisualEffectMeshFlipbook target)
    {
        target.Columns = source.Columns;
        target.Rows = source.Rows;
        target.FramesPerSecond = source.FramesPerSecond;
        target.CellsPerPage = source.CellsPerPage;
        target.FramesPerPage = source.FramesPerPage;
        target.StartFrame = source.StartFrame;
    }

    /// <summary>
    /// Makes the mesh element at <paramref name="index"/> play the morph clip <paramref name="clip"/> (ADR-0410), its speed, its
    /// loop and its start being kept when it already plays one; null or empty makes it play none. False when there is no mesh
    /// element at this place or when nothing changes.
    /// </summary>
    public static bool TrySetMeshMorphClip(VisualEffectAsset asset, int index, string? clip)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.Elements.Count || asset.Elements[index] is not VisualEffectMeshElement mesh
            || string.Equals(mesh.Morph?.Clip ?? string.Empty, clip ?? string.Empty, StringComparison.Ordinal))
        {
            return false;
        }

        if (string.IsNullOrEmpty(clip))
        {
            mesh.Morph = null;
        }
        else
        {
            (mesh.Morph ??= new VisualEffectMeshMorph()).Clip = clip;
        }

        return true;
    }

    /// <summary>
    /// Edits the morph of the mesh element at <paramref name="index"/> (ADR-0410), as <see cref="TryEditMeshFlipbook"/> edits a
    /// flipbook: a refused edit leaves the effect as it was and gives the first problem in <paramref name="error"/>.
    /// </summary>
    public static bool TryEditMeshMorph(VisualEffectAsset asset, int index, Action<VisualEffectMeshMorph> change, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(change);

        if (index < 0 || index >= asset.Elements.Count || asset.Elements[index] is not VisualEffectMeshElement { Morph: { } morph } mesh)
        {
            error = "There is no morph at this place.";
            return false;
        }

        var trial = new VisualEffectMeshMorph { Clip = morph.Clip, Speed = morph.Speed, Loop = morph.Loop, StartSeconds = morph.StartSeconds };
        change(trial);
        return TryReplace(asset, index, () => mesh.Morph = trial, () => mesh.Morph = morph, out error);
    }

    /// <summary>
    /// Sets how the mesh at <paramref name="index"/> faces the camera (ADR-0412), or refuses a value the format refuses with its anchor:
    /// the element is left as it was and <paramref name="error"/> gives the reason.
    /// </summary>
    public static bool TrySetMeshFacing(VisualEffectAsset asset, int index, CameraFacingMode facing, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.Elements.Count || asset.Elements[index] is not VisualEffectMeshElement mesh)
        {
            error = "There is no mesh element at this place.";
            return false;
        }

        CameraFacingMode previous = mesh.Facing;
        return TryReplace(asset, index, () => mesh.Facing = facing, () => mesh.Facing = previous, out error);
    }

    /// <summary>The distance of a new camera anchor, in metres.</summary>
    public const float DefaultCameraAnchorDistance = 5f;

    /// <summary>
    /// Puts <paramref name="anchor"/>, the one of <paramref name="element"/>, in the frame of the camera of each view (ADR-0412). What the format
    /// refuses with this source goes back to its default: the rotation and the axes of a bone, the projection to a height, a
    /// source read once, and the facing of the mesh.
    /// </summary>
    public static void SetCameraAnchor(VisualEffectElement element, EffectAnchorData anchor)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(anchor);

        ClearAnchorSource(anchor);
        anchor.Camera = new EffectCameraAnchorData { Distance = DefaultCameraAnchorDistance };
        if (element is VisualEffectMeshElement mesh)
        {
            mesh.Facing = CameraFacingMode.None;
        }
    }

    // No source, and the options that read an entity or the world at their default.
    private static void ClearAnchorSource(EffectAnchorData anchor)
    {
        anchor.Position = null;
        anchor.Target = null;
        anchor.Targets.Clear();
        anchor.ChildPath = null;
        anchor.Bone = null;
        anchor.BoneWalk = null;
        anchor.BonePoseSample = EffectBonePoseSample.CurrentLogicalPose;
        anchor.Axes = EffectAnchorAxes.Bone;
        anchor.InheritBoneRotation = false;
        anchor.OffsetInBoneSpace = false;
        anchor.GroundHeight = null;
        anchor.Follow = true;
        anchor.Camera = null;
        anchor.Capture = null;
    }

    /// <summary>
    /// Changes the camera anchor of the element at <paramref name="index"/> (ADR-0412), or refuses a value the format refuses: the anchor is
    /// left as it was and <paramref name="error"/> gives the reason.
    /// </summary>
    public static bool TryEditCameraAnchor(VisualEffectAsset asset, int index, Action<EffectCameraAnchorData> change, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(change);

        if (index < 0 || index >= asset.Elements.Count || GetAnchor(asset.Elements[index]) is not { Camera: { } camera } anchor)
        {
            error = "There is no camera anchor at this place.";
            return false;
        }

        var trial = new EffectCameraAnchorData { Distance = camera.Distance, Unit = camera.Unit };
        change(trial);
        return TryReplace(asset, index, () => anchor.Camera = trial, () => anchor.Camera = camera, out error);
    }

    /// <summary>The end anchor the editor gives an element (ADR-0411): the first target of the action.</summary>
    public const string DefaultEndAnchorTarget = "$target";

    /// <summary>
    /// Gives the element at <paramref name="index"/> the end anchor <paramref name="anchor"/>, or with null takes away its end anchor and
    /// what the format refuses without one: its path and its <c>path_progress</c> track (ADR-0411). A change the format refuses leaves
    /// the element as it was and gives the reason in <paramref name="error"/>. The end anchor of a beam can be replaced, not taken away.
    /// </summary>
    public static bool TrySetEndAnchor(VisualEffectAsset asset, int index, EffectAnchorData? anchor, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.Elements.Count || asset.Elements[index] is not IVisualEffectTwoAnchorElement element)
        {
            error = "There is no mesh, particles or beam element at this place.";
            return false;
        }

        if (anchor == null && element is IVisualEffectPathElement path)
        {
            path.EndAnchor = null;
            path.Path = null;
            TryRemoveTrack(asset.Elements[index], VisualEffectProperty.PathProgress);
            error = string.Empty;
            return true;
        }

        EffectAnchorData? previous = element.EndAnchor;
        return TryReplace(asset, index, () => element.EndAnchor = anchor, () => element.EndAnchor = previous, out error);
    }

    /// <summary>
    /// Edits the path of the element at <paramref name="index"/> (ADR-0411), or refuses a value the format refuses: the element is left as it
    /// was and <paramref name="error"/> gives the reason. A path that says nothing more than a straight line over the life of the
    /// element is not kept.
    /// </summary>
    public static bool TryEditPath(VisualEffectAsset asset, int index, Action<EffectPathData> change, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(change);

        if (index < 0 || index >= asset.Elements.Count || asset.Elements[index] is not IVisualEffectPathElement { EndAnchor: not null } element)
        {
            error = "This element has no end anchor.";
            return false;
        }

        EffectPathData? previous = element.Path;
        EffectPathData trial = Copy(previous);
        change(trial);
        bool isDefault = trial is { Speed: null, AtArrival: EffectPathArrival.Hold, Orient: EffectPathOrientation.None, Arc: null, Wave: null };
        return TryReplace(asset, index, () => element.Path = isDefault ? null : trial, () => element.Path = previous, out error);

        static EffectPathData Copy(EffectPathData? source) => new()
        {
            Speed = source?.Speed,
            AtArrival = source?.AtArrival ?? EffectPathArrival.Hold,
            Orient = source?.Orient ?? EffectPathOrientation.None,
            Arc = source?.Arc is { } arc ? new EffectPathArcData { Side = arc.Side, Up = arc.Up, ScaleByParameter = arc.ScaleByParameter } : null,
            Wave = source?.Wave is { } wave
                ? new EffectPathWaveData
                {
                    Side = wave.Side,
                    Up = wave.Up,
                    FrequencyHz = wave.FrequencyHz,
                    PhaseDegrees = wave.PhaseDegrees,
                    Taper = wave.Taper,
                    ScaleByParameter = wave.ScaleByParameter,
                }
                : null,
        };
    }

    // Makes a change that is kept only when it adds no problem to the element, or to what is at a path; otherwise it is put back.
    private static bool TryReplace(VisualEffectAsset asset, int index, Action replace, Action putBack, out string error)
        => TryReplace(asset, $"elements[{index}]", replace, putBack, out error);

    private static bool TryReplace(VisualEffectAsset asset, string path, Action replace, Action putBack, out string error)
    {
        var before = new HashSet<VisualEffectValidationMessage>(ElementProblems(asset.Validate(), path));
        replace();
        foreach (VisualEffectValidationMessage problem in ElementProblems(asset.Validate(), path))
        {
            if (!before.Contains(problem))
            {
                putBack();
                error = $"{problem.Path}: {problem.Message}";
                return false;
            }
        }

        error = string.Empty;
        return true;
    }

    /// <summary>Moves the element at <paramref name="index"/> by <paramref name="delta"/> places. False when the target place does not exist.</summary>
    public static bool TryMoveElement(VisualEffectAsset asset, int index, int delta)
    {
        ArgumentNullException.ThrowIfNull(asset);

        int target = index + delta;
        if (index < 0 || index >= asset.Elements.Count || target < 0 || target >= asset.Elements.Count)
        {
            return false;
        }

        VisualEffectElement element = asset.Elements[index];
        asset.Elements.RemoveAt(index);
        asset.Elements.Insert(target, element);
        return true;
    }

    public static bool TryRemoveElement(VisualEffectAsset asset, int index)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.Elements.Count)
        {
            return false;
        }

        asset.Elements.RemoveAt(index);
        return true;
    }

    /// <summary>Adds a parameter under a name no other parameter has (<c>parameter1</c>, <c>parameter2</c>...) with a default of 1.</summary>
    public static VisualEffectParameter AddParameter(VisualEffectAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        int number = asset.Parameters.Count + 1;
        string name;
        do
        {
            name = $"parameter{number++}";
        }
        while (asset.Parameters.Exists(parameter => parameter.Name == name));

        var added = new VisualEffectParameter(name, 1f);
        asset.Parameters.Add(added);
        return added;
    }

    /// <summary>
    /// Renames a parameter. Refused when no parameter has that index or when another parameter already has the name: the .vfx
    /// file keys the parameters by name, so two of them under one name would merge into one when the effect is written.
    /// </summary>
    public static bool TryRenameParameter(VisualEffectAsset asset, int index, string name, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.Parameters.Count)
        {
            error = "There is no such parameter.";
            return false;
        }

        for (int other = 0; other < asset.Parameters.Count; other++)
        {
            if (other != index && asset.Parameters[other].Name == name)
            {
                error = $"Another parameter is already named '{name}'.";
                return false;
            }
        }

        asset.Parameters[index].Name = name;
        error = string.Empty;
        return true;
    }

    public static bool TryRemoveParameter(VisualEffectAsset asset, int index)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.Parameters.Count)
        {
            return false;
        }

        asset.Parameters.RemoveAt(index);
        return true;
    }

    // ---- Bone walks (ADR-0385) -----------------------------------------------------------------------------

    /// <summary>
    /// Adds a bone walk under a name no other walk has (<c>walk1</c>, <c>walk2</c>...): on <c>$target</c>, law <c>walk</c>, one bone
    /// per draw (step 1 to 1) from rank 0, over the skeleton bones of the skin.
    /// </summary>
    public static VisualEffectBoneWalk AddBoneWalk(VisualEffectAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        int number = asset.BoneWalks.Count + 1;
        string name;
        do
        {
            name = $"walk{number++}";
        }
        while (asset.BoneWalks.Exists(walk => walk.Name == name));

        var added = new VisualEffectBoneWalk { Name = name, Target = "$target", Law = VisualEffectBoneWalkLaw.Walk, StepMax = VisualEffectBoneWalk.DefaultStepMin };
        asset.BoneWalks.Add(added);
        return added;
    }

    /// <summary>
    /// Renames a bone walk and the anchors that cite it. Refused for an empty name or a name another walk has: the .vfx file keys
    /// the walks by name.
    /// </summary>
    public static bool TryRenameBoneWalk(VisualEffectAsset asset, int index, string name, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.BoneWalks.Count)
        {
            error = "There is no such bone walk.";
            return false;
        }

        name = name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            error = "A bone walk needs a name.";
            return false;
        }

        for (int other = 0; other < asset.BoneWalks.Count; other++)
        {
            if (other != index && asset.BoneWalks[other].Name == name)
            {
                error = $"Another bone walk is already named '{name}'.";
                return false;
            }
        }

        string previous = asset.BoneWalks[index].Name;
        foreach (EffectAnchorData anchor in CitingAnchors(asset, previous))
        {
            anchor.BoneWalk = name;
        }

        asset.BoneWalks[index].Name = name;
        error = string.Empty;
        return true;
    }

    /// <summary>Removes a bone walk. Refused while an anchor cites it: the element would lose its bone.</summary>
    public static bool TryRemoveBoneWalk(VisualEffectAsset asset, int index, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);

        if (index < 0 || index >= asset.BoneWalks.Count)
        {
            error = "There is no such bone walk.";
            return false;
        }

        for (int element = 0; element < asset.Elements.Count; element++)
        {
            if (GetAnchor(asset.Elements[element]) is { } anchor && anchor.BoneWalk == asset.BoneWalks[index].Name)
            {
                error = $"Element {element + 1} cites this bone walk: give its anchor another bone source first.";
                return false;
            }
        }

        asset.BoneWalks.RemoveAt(index);
        error = string.Empty;
        return true;
    }

    /// <summary>
    /// Changes a bone walk through <paramref name="change"/>, applied to a copy that the validator checks first: the walk is left
    /// as it was when the change adds a problem to the effect. The anchors that cite the walk take its new target and child path,
    /// which they must share (ADR-0385).
    /// </summary>
    public static bool TryEditBoneWalk(VisualEffectAsset asset, int index, Action<VisualEffectBoneWalk> change, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(change);

        if (index < 0 || index >= asset.BoneWalks.Count)
        {
            error = "There is no such bone walk.";
            return false;
        }

        VisualEffectBoneWalk walk = asset.BoneWalks[index];
        var before = new HashSet<VisualEffectValidationMessage>(asset.Validate().Errors);
        var trial = new VisualEffectBoneWalk();
        CopyBoneWalk(walk, trial);
        change(trial);
        trial.Name = walk.Name;
        List<EffectAnchorData> citing = CitingAnchors(asset, walk.Name);
        var targets = new (string? Target, string? ChildPath)[citing.Count];
        for (int anchor = 0; anchor < citing.Count; anchor++)
        {
            targets[anchor] = (citing[anchor].Target, citing[anchor].ChildPath);
            citing[anchor].Target = trial.Target;
            citing[anchor].ChildPath = trial.ChildPath;
        }

        VisualEffectValidationResult after;
        asset.BoneWalks[index] = trial;
        try
        {
            after = asset.Validate();
        }
        finally
        {
            asset.BoneWalks[index] = walk;
        }

        foreach (VisualEffectValidationMessage problem in after.Errors)
        {
            if (!before.Contains(problem))
            {
                for (int anchor = 0; anchor < citing.Count; anchor++)
                {
                    citing[anchor].Target = targets[anchor].Target;
                    citing[anchor].ChildPath = targets[anchor].ChildPath;
                }

                error = $"{problem.Path}: {problem.Message}";
                return false;
            }
        }

        CopyBoneWalk(trial, walk);
        error = string.Empty;
        return true;
    }

    private static List<EffectAnchorData> CitingAnchors(VisualEffectAsset asset, string walkName)
    {
        var anchors = new List<EffectAnchorData>();
        foreach (VisualEffectElement element in asset.Elements)
        {
            if (GetAnchor(element) is { } anchor && anchor.BoneWalk == walkName)
            {
                anchors.Add(anchor);
            }
        }

        return anchors;
    }

    private static EffectAnchorData? GetAnchor(VisualEffectElement element)
        => element switch
        {
            VisualEffectMeshElement mesh => mesh.Anchor,
            VisualEffectParticlesElement particles => particles.Anchor,
            _ => null,
        };

    private static void CopyBoneWalk(VisualEffectBoneWalk source, VisualEffectBoneWalk target)
    {
        target.Name = source.Name;
        target.Target = source.Target;
        target.ChildPath = source.ChildPath;
        target.Law = source.Law;
        target.StepMin = source.StepMin;
        target.StepMax = source.StepMax;
        target.Initial = source.Initial;
        target.Bones = source.Bones == null ? null : new List<string>(source.Bones);
    }

    // ---- Anchor axes (ADR-0396) -----------------------------------------------------------------------------

    /// <summary>
    /// True when the axes of <paramref name="anchor"/> can be chosen: a single target with <c>inherit_bone_rotation</c> or
    /// <c>offset_in_bone_space</c> on. Without these options the anchor takes no axes and only <see cref="EffectAnchorAxes.Bone"/> is valid.
    /// </summary>
    public static bool HasAnchorAxesChoice(EffectAnchorData anchor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        return anchor.RequiresBonePose && anchor.HasSingleTarget;
    }

    /// <summary>
    /// Sets the axes source of <paramref name="anchor"/>, or refuses a value the format refuses: the anchor is left as it was and
    /// <paramref name="error"/> gives the reason.
    /// </summary>
    public static bool TrySetAnchorAxes(EffectAnchorData anchor, EffectAnchorAxes axes, out string error)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        EffectAnchorAxes previous = anchor.Axes;
        anchor.Axes = axes;
        if (VisualEffectValidator.GetAxesError(anchor) is { } reason)
        {
            anchor.Axes = previous;
            error = $"Axes {reason}";
            return false;
        }

        error = string.Empty;
        return true;
    }

    /// <summary>
    /// Puts the axes of <paramref name="anchor"/> back to <see cref="EffectAnchorAxes.Bone"/> when an edit of its bone, of its
    /// source or of its options left a value the format refuses. True when it changed the anchor.
    /// </summary>
    public static bool ResetAnchorAxesIfUnusable(EffectAnchorData anchor)
    {
        ArgumentNullException.ThrowIfNull(anchor);
        if (VisualEffectValidator.GetAxesError(anchor) == null)
        {
            return false;
        }

        anchor.Axes = EffectAnchorAxes.Bone;
        return true;
    }

    // ---- Tracks --------------------------------------------------------------------------------------------

    /// <summary>The properties <paramref name="element"/> can still animate: the ones its type allows that have no track yet, in enum order.</summary>
    public static List<VisualEffectProperty> GetAddableProperties(VisualEffectElement element)
    {
        ArgumentNullException.ThrowIfNull(element);

        var properties = new List<VisualEffectProperty>();
        foreach (VisualEffectProperty property in Enum.GetValues<VisualEffectProperty>())
        {
            if (CanAnimate(element, property) && element.FindTrack(property) == null)
            {
                properties.Add(property);
            }
        }

        return properties;
    }

    // A flipbook owns the texture coordinates of its mesh: a texture offset would show the neighbouring cells (ADR-0414). A progress
    // needs a path, whose speed is not already one (ADR-0411). An opaque surface is not blended (ADR-0568).
    private static bool CanAnimate(VisualEffectElement element, VisualEffectProperty property)
        => VisualEffectProperties.IsAllowed(element.Type, property)
            && !(property is VisualEffectProperty.Opacity or VisualEffectProperty.Blend && element is VisualEffectMeshElement { Surface: VisualEffectMeshSurface.Opaque })
            && !(property == VisualEffectProperty.UvOffset && element is VisualEffectMeshElement { Flipbook: not null })
            && !(property == VisualEffectProperty.PathProgress && element is IVisualEffectPathElement { EndAnchor: null } or IVisualEffectPathElement { Path.Speed: not null });

    /// <summary>
    /// Gives <paramref name="element"/> a track for <paramref name="property"/> with one key at time 0 that holds the value the
    /// property has without a track (a scale of 1, a white colour, an opacity of 1, no tint, alpha blending, all layers, visible,
    /// no rotation added to <c>rotation_degrees</c>, no dissolve, the pivot on the anchor, no texture offset, the start of the path, the whole beam), or, for the edge of the dissolve, a suggested orange edge
    /// 0.09 wide (ADR-0386).
    /// False when the element cannot animate the property or already has a track for it.
    /// </summary>
    public static bool TryAddTrack(VisualEffectElement element, VisualEffectProperty property)
    {
        ArgumentNullException.ThrowIfNull(element);

        return CanAnimate(element, property) && EffectTrackEditing.TryAddTrack(element.Tracks, property);
    }

    public static bool TryRemoveTrack(VisualEffectElement element, VisualEffectProperty property)
    {
        ArgumentNullException.ThrowIfNull(element);

        return EffectTrackEditing.TryRemoveTrack(element.Tracks, property);
    }

    /// <summary>
    /// Changes how the track of <paramref name="property"/> goes from key to key. False when the element has no such track, or when
    /// the track holds booleans or choices, which are always read as steps.
    /// </summary>
    public static bool TrySetInterpolation(VisualEffectElement element, VisualEffectProperty property, EffectTrackInterpolation interpolation)
    {
        ArgumentNullException.ThrowIfNull(element);

        return interpolation != EffectTrackInterpolation.Smooth && EffectTrackEditing.TrySetInterpolation(element.Tracks, property, interpolation);
    }

    /// <summary>
    /// Makes the scale track a number (one value for the three axes: the first axis is kept) or a vector (the number on every axis).
    /// False when the property is not the scale, the element has no scale track or the track already is of that kind.
    /// </summary>
    public static bool TrySetScaleKind(VisualEffectElement element, EffectTrackKind kind)
    {
        ArgumentNullException.ThrowIfNull(element);

        return EffectTrackEditing.TrySetScaleKind(element.Tracks, kind);
    }

    /// <summary>
    /// Adds a key to the track of <paramref name="property"/>, holding the value the track has at the time of the new key: after the
    /// last key by <see cref="DefaultKeySpacingSeconds"/> when that is within the effect, else half way between the last key and
    /// the end of the effect, else half way between the last two keys.
    /// </summary>
    public static bool TryAddKey(VisualEffectAsset asset, VisualEffectElement element, VisualEffectProperty property, out double time, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(element);

        double duration = double.IsFinite(asset.DurationSeconds) && asset.DurationSeconds > 0.0 ? asset.DurationSeconds : DefaultKeySpacingSeconds;
        return EffectTrackEditing.TryAddKey(element.Tracks, property, duration, out time, out error);
    }

    internal static bool TryAddKeyAt(VisualEffectAsset asset, VisualEffectElement element, VisualEffectProperty property,
        double time, out int keyIndex, out string error)
    {
        keyIndex = -1;
        return ValidateKeyTime(asset, time, out error)
            && EffectTrackEditing.TryAddKeyAt(element.Tracks, property, time, out keyIndex, out error);
    }

    internal static bool TrySetKeyTimeInEffect(VisualEffectAsset asset, VisualEffectElement element, VisualEffectProperty property,
        int keyIndex, double time, out int newIndex, out string error)
    {
        newIndex = keyIndex;
        return ValidateKeyTime(asset, time, out error)
            && TrySetKeyTime(element, property, keyIndex, time, out newIndex, out error);
    }

    internal static bool TrySetLifetime(VisualEffectAsset asset, VisualEffectElement element, double start, double? end, out string error)
    {
        double duration = asset.DurationSeconds;
        if (!double.IsFinite(start) || start < 0 || !double.IsFinite(duration) || start >= duration)
        {
            error = $"The element must start at or after 0 and before the effect ends ({duration} s).";
            return false;
        }

        if (end.HasValue && (!double.IsFinite(end.Value) || end.Value <= start || end.Value > duration))
        {
            error = $"The element must end after its start and no later than the effect ends ({duration} s).";
            return false;
        }

        element.StartSeconds = start;
        element.EndSeconds = end;
        error = string.Empty;
        return true;
    }

    /// <summary>Removes the key at <paramref name="keyIndex"/>. A track keeps at least one key: remove the track to remove the last one.</summary>
    public static bool TryRemoveKey(VisualEffectElement element, VisualEffectProperty property, int keyIndex, out string error)
    {
        ArgumentNullException.ThrowIfNull(element);

        return EffectTrackEditing.TryRemoveKey(element.Tracks, property, keyIndex, out error);
    }

    /// <summary>
    /// Moves the key at <paramref name="keyIndex"/> to <paramref name="time"/>. The keys stay sorted, so the index of the key may change;
    /// <paramref name="newIndex"/> is where it is now. False for a time that is not finite or that another key already has.
    /// </summary>
    public static bool TrySetKeyTime(VisualEffectElement element, VisualEffectProperty property, int keyIndex, double time, out int newIndex, out string error)
    {
        ArgumentNullException.ThrowIfNull(element);

        return EffectTrackEditing.TrySetKeyTime(element.Tracks, property, keyIndex, time, out newIndex, out error);
    }

    /// <summary>Sets the value of the key at <paramref name="keyIndex"/>. False for a value with a component that is not finite.</summary>
    public static bool TrySetKeyValue(VisualEffectElement element, VisualEffectProperty property, int keyIndex, Vector4 value, out string error)
    {
        ArgumentNullException.ThrowIfNull(element);

        return EffectTrackEditing.TrySetKeyValue(element.Tracks, property, keyIndex, value, out error);
    }

    /// <summary>The value a property has when no track animates it (the first key of a new track).</summary>
    public static Vector4 GetDefaultValue(VisualEffectProperty property)
    {
        return property switch
        {
            VisualEffectProperty.Scale => new Vector4(1f, 0f, 0f, 0f),
            VisualEffectProperty.Color => new Vector4(1f, 1f, 1f, 0f),
            VisualEffectProperty.Opacity => new Vector4(1f, 0f, 0f, 0f),
            VisualEffectProperty.TintColor => new Vector4(1f, 1f, 1f, 0f),
            VisualEffectProperty.TintAmount => new Vector4(0f, 0f, 0f, 0f),
            VisualEffectProperty.Blend => new Vector4((float)RiggedMaterialBlendMode.Alpha, 0f, 0f, 0f),
            VisualEffectProperty.Layering => new Vector4((float)SkinnedBlendLayering.AllLayers, 0f, 0f, 0f),
            VisualEffectProperty.Visible => new Vector4(1f, 0f, 0f, 0f),
            VisualEffectProperty.Rotation => Vector4.Zero,
            VisualEffectProperty.DissolveAmount => new Vector4(0f, 0f, 0f, 0f),
            VisualEffectProperty.DissolveEdgeColor => new Vector4(1f, 0.43f, 0.2f, 0f),
            VisualEffectProperty.DissolveEdgeWidth => new Vector4(0.09f, 0f, 0f, 0f),
            VisualEffectProperty.Position => Vector4.Zero,
            VisualEffectProperty.UvOffset => Vector4.Zero,
            VisualEffectProperty.PathProgress => Vector4.Zero,
            VisualEffectProperty.VisibleLength => new Vector4(1f, 0f, 0f, 0f),
            _ => throw new ArgumentOutOfRangeException(nameof(property), property, "Unknown effect property."),
        };
    }

    // ---- Roles and snapshots -------------------------------------------------------------------------------

    /// <summary>The names of the roles (<c>$name</c>) the elements and the images reference, without the prefix, each once, in order of first use, those only an end anchor references last.</summary>
    public static List<string> CollectRoles(VisualEffectAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        List<string> roles = CollectOwnRoles(asset);
        foreach (VisualEffectElement element in asset.Elements)
        {
            if (element is IVisualEffectTwoAnchorElement { EndAnchor: { } end })
            {
                AddAnchorRoles(roles, end);
            }
        }

        return roles;
    }

    /// <summary>
    /// The names of the roles only an end anchor references (ADR-0411, ADR-0416), without the prefix, each once, in order of first use: the
    /// preview binds them to an entity of their own, so that a path or a beam has a length there.
    /// </summary>
    public static List<string> CollectEndRoles(VisualEffectAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        int own = CollectOwnRoles(asset).Count;
        List<string> roles = CollectRoles(asset);
        roles.RemoveRange(0, own);
        return roles;
    }

    private static List<string> CollectOwnRoles(VisualEffectAsset asset)
    {
        var roles = new List<string>();
        foreach (VisualEffectElement element in asset.Elements)
        {
            switch (element)
            {
                case VisualEffectBoundMeshesElement bound:
                    AddRole(roles, bound.Target);
                    break;
                case VisualEffectMeshElement { Anchor: { } meshAnchor }:
                    AddAnchorRoles(roles, meshAnchor);
                    break;
                case VisualEffectParticlesElement particles:
                    if (particles.Anchor is { } particlesAnchor)
                    {
                        AddAnchorRoles(roles, particlesAnchor);
                    }

                    AddRole(roles, particles.VelocityFrame?.Target);
                    break;
                case VisualEffectTrailElement { Anchor: { } trailAnchor }:
                    AddAnchorRoles(roles, trailAnchor);
                    break;
                case VisualEffectBeamElement { Anchor: { } beamAnchor }:
                    AddAnchorRoles(roles, beamAnchor);
                    break;
            }
        }

        AddCaptureRoles(roles, asset);
        return roles;
    }

    /// <summary>The effect as its file would hold it, in one line of JSON: the snapshot an editor keeps for its history.</summary>
    public static string Capture(VisualEffectAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);

        return EditorAssetWriterService.TrySerializeAsset(asset, out JObject document)
            ? document.ToString(Newtonsoft.Json.Formatting.None)
            : string.Empty;
    }

    /// <summary>A new effect read from a snapshot of <see cref="Capture"/>, keeping the file name and the catalogue id of <paramref name="original"/>.</summary>
    public static VisualEffectAsset Restore(string snapshot, VisualEffectAsset original)
    {
        ArgumentException.ThrowIfNullOrEmpty(snapshot);
        ArgumentNullException.ThrowIfNull(original);

        var restored = new VisualEffectAsset();
        restored.Load(JsonHelper.ParseObject(snapshot));
        restored.FileName = original.FileName;
        restored.AssetId = original.AssetId;
        return restored;
    }

    // ---- Private -------------------------------------------------------------------------------------------

    private static bool ValidateKeyTime(VisualEffectAsset asset, double time, out string error)
    {
        double duration = asset.DurationSeconds;
        if (!double.IsFinite(duration) || duration <= 0 || !double.IsFinite(time) || time < 0 || time > duration)
        {
            error = $"A key time must be between 0 and the effect duration ({duration} s), inclusive.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static IEnumerable<VisualEffectValidationMessage> ElementProblems(VisualEffectValidationResult result, string path)
    {
        foreach (VisualEffectValidationMessage problem in result.Errors)
        {
            if (problem.Path == path
                || problem.Path.StartsWith(path + ".", StringComparison.Ordinal)
                || problem.Path.StartsWith(path + "[", StringComparison.Ordinal))
            {
                yield return problem;
            }
        }
    }

    /// <summary>The role the editor gives the anchor of a trail that gets one back (ADR-0409).</summary>
    private const string DefaultTrailTarget = "$actor";

    /// <summary>
    /// Changes the mode of a trail (ADR-0409) in one edit. A band keeps of the anchor what its format reads, gets an anchor in place
    /// of a source element, and gets a tip when base and tip do not give it a width.
    /// </summary>
    public static bool TrySetTrailMode(VisualEffectAsset asset, int index, VisualEffectTrailMode mode, out string error)
        => TryEditTrail(asset, index, trail =>
        {
            trail.Mode = mode;
            if (mode != VisualEffectTrailMode.Band)
            {
                return;
            }

            EffectAnchorData anchor = trail.Anchor;
            trail.Anchor = new EffectAnchorData
            {
                Target = anchor?.Target ?? DefaultTrailTarget,
                ChildPath = anchor?.ChildPath,
                Bone = anchor?.Bone,
            };
            if (anchor != null)
            {
                trail.Anchor.BonePoseSample = anchor.BonePoseSample;
            }

            trail.SourceElement = null;
            if (trail.Base == trail.Tip)
            {
                trail.Tip = trail.Base + Vector3.UnitY;
            }
        }, out error);

    /// <summary>
    /// Makes a line follow the element <paramref name="name"/> instead of its anchor (ADR-0409), or an anchor again when the name is
    /// empty.
    /// </summary>
    public static bool TrySetTrailSource(VisualEffectAsset asset, int index, string name, out string error)
        => TryEditTrail(asset, index, trail =>
        {
            trail.SourceElement = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
            trail.Anchor = trail.SourceElement != null ? null : trail.Anchor ?? new EffectAnchorData { Target = DefaultTrailTarget };
        }, out error);

    /// <summary>
    /// Renames the element at <paramref name="index"/>, and with it the lines that follow it (ADR-0409). A name that those lines
    /// could not tell from another one is refused; an element that no line follows takes any name.
    /// </summary>
    public static bool TryRenameElement(VisualEffectAsset asset, int index, string name, out string error)
    {
        ArgumentNullException.ThrowIfNull(asset);
        if (index < 0 || index >= asset.Elements.Count)
        {
            error = "There is no element at this place.";
            return false;
        }

        VisualEffectElement renamed = asset.Elements[index];
        string old = renamed.Name;
        var followers = new List<VisualEffectTrailElement>();

        // A reference by a name two elements have designates neither: nothing says which one it meant.
        if (!string.IsNullOrEmpty(old) && asset.Elements.Count(element => string.Equals(element.Name, old, StringComparison.Ordinal)) == 1)
        {
            followers.AddRange(asset.Elements.OfType<VisualEffectTrailElement>()
                .Where(trail => trail != renamed && string.Equals(trail.SourceElement, old, StringComparison.Ordinal)));
        }

        if (followers.Count > 0)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                error = $"A line follows '{old}': the element needs a name.";
                return false;
            }

            if (asset.Elements.Any(element => element != renamed && string.Equals(element.Name, name, StringComparison.Ordinal)))
            {
                error = $"A line follows '{old}', and another element is already named '{name}'.";
                return false;
            }
        }

        // Nor may it take the name another element is followed by.
        if (!string.Equals(name, old, StringComparison.Ordinal)
            && asset.Elements.OfType<VisualEffectTrailElement>().Any(trail => string.Equals(trail.SourceElement, name, StringComparison.Ordinal))
            && asset.Elements.Any(element => element != renamed && string.Equals(element.Name, name, StringComparison.Ordinal)))
        {
            error = $"A line follows '{name}': no other element can take this name.";
            return false;
        }

        renamed.Name = name;
        foreach (VisualEffectTrailElement follower in followers)
        {
            follower.SourceElement = name;
        }

        error = string.Empty;
        return true;
    }

    private static void CopyTrail(VisualEffectTrailElement source, VisualEffectTrailElement target)
    {
        target.Name = source.Name;
        target.StartSeconds = source.StartSeconds;
        target.EndSeconds = source.EndSeconds;
        target.Tracks.Clear();
        target.Tracks.AddRange(source.Tracks);
        target.Anchor = CopyAnchor(source.Anchor);
        target.Mode = source.Mode;
        target.Smoothing = source.Smoothing is { } smoothing
            ? new RibbonSmoothing { MaxSegmentLength = smoothing.MaxSegmentLength, MaxSubdivisions = smoothing.MaxSubdivisions }
            : null;
        target.SourceElement = source.SourceElement;
        target.Width = source.Width;
        var widths = new FloatCurve();
        foreach (FloatCurveKey key in source.WidthOverTrail.Keys)
        {
            widths.AddKey(key.Time, key.Value);
        }

        target.WidthOverTrail = widths;
        target.MinVertexDistance = source.MinVertexDistance;
        target.Alignment = source.Alignment;
        target.WidthAxis = source.WidthAxis;
        target.Jitter = source.Jitter;
        target.JitterIntervalSeconds = source.JitterIntervalSeconds;
        target.Base = source.Base;
        target.Tip = source.Tip;
        target.TextureAssetId = source.TextureAssetId;
        target.UvRect = source.UvRect;
        target.TextureMode = source.TextureMode;
        target.SegmentLifetimeSeconds = source.SegmentLifetimeSeconds;
        target.MaxSamples = source.MaxSamples;
        target.Blend = source.Blend;
        target.AgeColorStart = source.AgeColorStart;
        target.AgeColorEnd = source.AgeColorEnd;
    }

    private static VisualEffectBeamElement CopyBeam(VisualEffectBeamElement source)
    {
        var copy = new VisualEffectBeamElement
        {
            Name = source.Name,
            StartSeconds = source.StartSeconds,
            EndSeconds = source.EndSeconds,
            Anchor = CopyAnchor(source.Anchor),
            EndAnchor = CopyAnchor(source.EndAnchor),
            Segments = source.Segments,
            Width = source.Width,
            WidthOverLength = source.WidthOverLength,
            ColorOverLength = source.ColorOverLength,
            Jitter = source.Jitter,
            JitterIntervalSeconds = source.JitterIntervalSeconds,
            JitterSmooth = source.JitterSmooth,
            JitterScrollSpeed = source.JitterScrollSpeed,
            Branches = source.Branches is not { } branches ? null : new VisualEffectBeamBranches
            {
                Count = branches.Count,
                LengthMin = branches.LengthMin,
                LengthMax = branches.LengthMax,
                AngleDegrees = branches.AngleDegrees,
                Segments = branches.Segments,
                WidthScale = branches.WidthScale,
            },
            TextureAssetId = source.TextureAssetId,
            TextureMode = source.TextureMode,
            TextureTileLength = source.TextureTileLength,
            Blend = source.Blend,
        };
        copy.Tracks.AddRange(source.Tracks);
        return copy;
    }

    private static EffectAnchorData? CopyAnchor(EffectAnchorData? source)
    {
        if (source == null)
        {
            return null;
        }

        var copy = new EffectAnchorData
        {
            Position = source.Position,
            Target = source.Target,
            ChildPath = source.ChildPath,
            Bone = source.Bone,
            BoneWalk = source.BoneWalk,
            BonePoseSample = source.BonePoseSample,
            InheritBoneRotation = source.InheritBoneRotation,
            OffsetInBoneSpace = source.OffsetInBoneSpace,
            Axes = source.Axes,
            GroundHeight = source.GroundHeight,
            Offset = source.Offset,
            Follow = source.Follow,
            OffsetTurnParameter = source.OffsetTurnParameter,
        };
        copy.Targets.AddRange(source.Targets);
        copy.OffsetScaleParameters.AddRange(source.OffsetScaleParameters);
        copy.OffsetAddParameters.AddRange(source.OffsetAddParameters);
        return copy;
    }

    private static void AddAnchorRoles(List<string> roles, EffectAnchorData anchor)
    {
        AddRole(roles, anchor.Target);
        foreach (string target in anchor.Targets)
        {
            AddRole(roles, target);
        }
    }

    private static void AddRole(List<string> roles, string? reference)
    {
        if (!CutsceneRoles.IsRoleReference(reference))
        {
            return;
        }

        string role = CutsceneRoles.GetRoleName(reference!);
        if (!roles.Contains(role))
        {
            roles.Add(role);
        }
    }
}
