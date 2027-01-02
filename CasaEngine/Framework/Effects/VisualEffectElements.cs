using CasaEngine.Framework.Particles;
using CasaEngine.Framework.Particles.Authoring;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Depth;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Rendering.ScreenEffects;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Effects;

/// <summary>The kinds of element of a visual effect (ADR-0351 P2).</summary>
public enum VisualEffectElementType
{
    /// <summary>A static model with an effect material.</summary>
    Mesh,

    /// <summary>A particle system (<c>.particle</c>).</summary>
    Particles,

    /// <summary>The skinned meshes carried by an entity of the world.</summary>
    BoundMeshes,

    /// <summary>A ribbon swept between two points of a bone, sampled at each step of the effect (ADR-0380).</summary>
    Trail,

    /// <summary>The tint of a render group of the world (ADR-0436).</summary>
    GroupTint,

    /// <summary>A full-view colour veil over the views of the world (ADR-0434).</summary>
    ScreenVeil,

    /// <summary>A ribbon between two anchors at the same instant (ADR-0416).</summary>
    Beam,
}

/// <summary>The properties a track of an element can animate (ADR-0351 P4).</summary>
public enum VisualEffectProperty
{
    /// <summary>Scale of the element: a number (uniform) or a vector.</summary>
    Scale,

    /// <summary>A color (rgb) that multiplies the color of the element.</summary>
    Color,

    /// <summary>Opacity, 0 to 1.</summary>
    Opacity,

    /// <summary>The color of the base tint (ADR-0296).</summary>
    TintColor,

    /// <summary>How much of the base tint replaces the base color, 0 to 1 (ADR-0296).</summary>
    TintAmount,

    /// <summary>The blend mode, a <see cref="RiggedMaterialBlendMode"/>.</summary>
    Blend,

    /// <summary>The blend layering, a <see cref="SkinnedBlendLayering"/> (skinned meshes only).</summary>
    Layering,

    /// <summary>Visibility, a boolean.</summary>
    Visible,

    /// <summary>
    /// Degrees about the three axes, a vector added axis by axis to the fixed rotation of a mesh (meshes only, ADR-0384).
    /// </summary>
    Rotation,
    /// <summary>How much of a skinned mesh is dissolved, 0 to 1 (ADR-0386, bound meshes only).</summary>
    DissolveAmount,

    /// <summary>The colour of the edge band of the dissolve, components 0 or more, above 1 allowed (ADR-0386, bound meshes only).</summary>
    DissolveEdgeColor,

    /// <summary>The width of the edge band of the dissolve, in noise units, 0 to 1 (ADR-0386, bound meshes only).</summary>
    DissolveEdgeWidth,

    /// <summary>
    /// Metres added to the position of the anchor, a vector in the axes of the offset of the anchor (meshes only, ADR-0396): the
    /// model is placed at this pivot and grows and turns about it.
    /// </summary>
    Position,

    /// <summary>
    /// An offset added to the texture coordinates, a vector of two numbers in texture sizes: 1 is one full turn (meshes without a
    /// flipbook, ADR-0414, and beams, where x runs along the beam, ADR-0416).
    /// </summary>
    UvOffset,

    /// <summary>
    /// How far an element is between its two anchors, 0 on the first and 1 on the second, outside allowed (elements with an end anchor
    /// only, ADR-0411).
    /// </summary>
    PathProgress,

    /// <summary>The part of a beam that is drawn, from its first anchor, 0 to 1 (beams only, ADR-0416).</summary>
    VisibleLength,
}

/// <summary>A property and the track that animates it.</summary>
public sealed class VisualEffectPropertyTrack
{
    public VisualEffectPropertyTrack(VisualEffectProperty property, EffectTrack track)
    {
        ArgumentNullException.ThrowIfNull(track);
        Property = property;
        Track = track;
    }

    public VisualEffectProperty Property { get; }

    public EffectTrack Track { get; }
}

/// <summary>
/// The names, kinds and allowed uses of the properties of an effect element: the one table the serializer, the validator and
/// the player share.
/// </summary>
public static class VisualEffectProperties
{
    /// <summary>The name of the property in a <c>.vfx</c> file.</summary>
    public static string GetName(VisualEffectProperty property)
    {
        return property switch
        {
            VisualEffectProperty.Scale => "scale",
            VisualEffectProperty.Color => "color",
            VisualEffectProperty.Opacity => "opacity",
            VisualEffectProperty.TintColor => "tint_color",
            VisualEffectProperty.TintAmount => "tint_amount",
            VisualEffectProperty.Blend => "blend",
            VisualEffectProperty.Layering => "layering",
            VisualEffectProperty.Visible => "visible",
            VisualEffectProperty.Rotation => "rotation",
            VisualEffectProperty.DissolveAmount => "dissolve_amount",
            VisualEffectProperty.DissolveEdgeColor => "dissolve_edge_color",
            VisualEffectProperty.DissolveEdgeWidth => "dissolve_edge_width",
            VisualEffectProperty.Position => "position",
            VisualEffectProperty.UvOffset => "uv_offset",
            VisualEffectProperty.PathProgress => "path_progress",
            VisualEffectProperty.VisibleLength => "visible_length",
            _ => throw new ArgumentOutOfRangeException(nameof(property), property, "Unknown effect property."),
        };
    }

    /// <summary>The property of a file name, or false when the name is none of them.</summary>
    public static bool TryParse(string name, out VisualEffectProperty property)
    {
        foreach (VisualEffectProperty candidate in Enum.GetValues<VisualEffectProperty>())
        {
            if (string.Equals(GetName(candidate), name, StringComparison.Ordinal))
            {
                property = candidate;
                return true;
            }
        }

        property = default;
        return false;
    }

    /// <summary>The property names, comma separated, for messages.</summary>
    public static string NamesText { get; } = string.Join(", ", Enum.GetValues<VisualEffectProperty>().Select(GetName));

    /// <summary>
    /// The kind of track of the property, or null for <see cref="VisualEffectProperty.Scale"/>, which is a
    /// <see cref="EffectTrackKind.Number"/> or a <see cref="EffectTrackKind.Vector3"/> as the file writes it.
    /// </summary>
    public static EffectTrackKind? GetFixedKind(VisualEffectProperty property)
    {
        return property switch
        {
            VisualEffectProperty.Scale => null,
            VisualEffectProperty.Color => EffectTrackKind.Color,
            VisualEffectProperty.Opacity => EffectTrackKind.Number,
            VisualEffectProperty.TintColor => EffectTrackKind.Color,
            VisualEffectProperty.TintAmount => EffectTrackKind.Number,
            VisualEffectProperty.Blend => EffectTrackKind.Enum,
            VisualEffectProperty.Layering => EffectTrackKind.Enum,
            VisualEffectProperty.Visible => EffectTrackKind.Boolean,
            VisualEffectProperty.Rotation => EffectTrackKind.Vector3,
            VisualEffectProperty.DissolveAmount => EffectTrackKind.Number,
            VisualEffectProperty.DissolveEdgeColor => EffectTrackKind.Color,
            VisualEffectProperty.DissolveEdgeWidth => EffectTrackKind.Number,
            VisualEffectProperty.Position => EffectTrackKind.Vector3,
            VisualEffectProperty.UvOffset => EffectTrackKind.Vector2,
            VisualEffectProperty.PathProgress => EffectTrackKind.Number,
            VisualEffectProperty.VisibleLength => EffectTrackKind.Number,
            _ => throw new ArgumentOutOfRangeException(nameof(property), property, "Unknown effect property."),
        };
    }

    /// <summary>
    /// True when an element of this type can animate the property: a mesh takes every property but the layering and the
    /// dissolve (the rotation, the position and the texture offset only on a mesh, ADR-0384, ADR-0396, ADR-0414); the meshes of an entity take every property
    /// but the scale, the colour, the rotation, the position and the texture offset (a skinned mesh has the base tint, not a colour multiplier: use
    /// <c>tint_color</c> and <c>tint_amount</c>),
    /// and they alone take the dissolve (ADR-0386); a particle element takes the scale, the visibility and the colour, a factor
    /// of the colour of its particles above 1 allowed (ADR-0397); a trail takes the
    /// colour, the opacity, the blend mode and the visibility (ADR-0380); the tint of a render group takes the colour and the
    /// amount of the tint (ADR-0436); a screen veil takes the colour, the opacity and the visibility (ADR-0434). The progress of
    /// a path is for the elements that can have one, a mesh and particles (ADR-0411). A beam takes the colour, the opacity, the
    /// blend mode, the visibility and the texture offset, and it alone takes the visible length (ADR-0416).
    /// </summary>
    public static bool IsAllowed(VisualEffectElementType elementType, VisualEffectProperty property)
    {
        return elementType switch
        {
            VisualEffectElementType.Mesh => property is not (VisualEffectProperty.Layering or VisualEffectProperty.VisibleLength) && !IsDissolve(property),
            VisualEffectElementType.Particles => property is VisualEffectProperty.Scale or VisualEffectProperty.Visible or VisualEffectProperty.Color
                or VisualEffectProperty.PathProgress,
            VisualEffectElementType.BoundMeshes => property is not (VisualEffectProperty.Scale or VisualEffectProperty.Color
                or VisualEffectProperty.Rotation or VisualEffectProperty.Position or VisualEffectProperty.UvOffset
                or VisualEffectProperty.PathProgress or VisualEffectProperty.VisibleLength),
            VisualEffectElementType.Trail => property is VisualEffectProperty.Color or VisualEffectProperty.Opacity
                or VisualEffectProperty.Blend or VisualEffectProperty.Visible,
            VisualEffectElementType.GroupTint => property is VisualEffectProperty.TintColor or VisualEffectProperty.TintAmount,
            VisualEffectElementType.ScreenVeil => property is VisualEffectProperty.Color or VisualEffectProperty.Opacity
                or VisualEffectProperty.Visible,
            VisualEffectElementType.Beam => property is VisualEffectProperty.Color or VisualEffectProperty.Opacity
                or VisualEffectProperty.Blend or VisualEffectProperty.Visible or VisualEffectProperty.UvOffset
                or VisualEffectProperty.VisibleLength,
            _ => false,
        };
    }

    /// <summary>True for the properties of the dissolve of a skinned mesh (ADR-0386), which only bound meshes animate.</summary>
    public static bool IsDissolve(VisualEffectProperty property)
        => property is VisualEffectProperty.DissolveAmount or VisualEffectProperty.DissolveEdgeColor or VisualEffectProperty.DissolveEdgeWidth;

    /// <summary>The names of an enum track, in the order of the enum values.</summary>
    public static string GetEnumValueName(VisualEffectProperty property, int value)
    {
        return property switch
        {
            VisualEffectProperty.Blend => GetBlendName((RiggedMaterialBlendMode)value),
            VisualEffectProperty.Layering => GetLayeringName((SkinnedBlendLayering)value),
            _ => throw new ArgumentOutOfRangeException(nameof(property), property, "Not an enum property."),
        };
    }

    /// <summary>The value of an enum track from its file name, or false when the name is unknown.</summary>
    public static bool TryParseEnumValue(VisualEffectProperty property, string name, out int value)
    {
        switch (property)
        {
            case VisualEffectProperty.Blend:
                foreach (RiggedMaterialBlendMode mode in Enum.GetValues<RiggedMaterialBlendMode>())
                {
                    if (string.Equals(GetBlendName(mode), name, StringComparison.Ordinal))
                    {
                        value = (int)mode;
                        return true;
                    }
                }

                break;
            case VisualEffectProperty.Layering:
                foreach (SkinnedBlendLayering layering in Enum.GetValues<SkinnedBlendLayering>())
                {
                    if (string.Equals(GetLayeringName(layering), name, StringComparison.Ordinal))
                    {
                        value = (int)layering;
                        return true;
                    }
                }

                break;
        }

        value = 0;
        return false;
    }

    /// <summary>The names an enum property accepts, comma separated, for messages.</summary>
    public static string GetEnumValueNamesText(VisualEffectProperty property)
    {
        return property == VisualEffectProperty.Blend
            ? string.Join(", ", Enum.GetValues<RiggedMaterialBlendMode>().Select(GetBlendName))
            : string.Join(", ", Enum.GetValues<SkinnedBlendLayering>().Select(GetLayeringName));
    }

    /// <summary>True when <paramref name="value"/> is a value of the enum of the property.</summary>
    public static bool IsEnumValueDefined(VisualEffectProperty property, int value)
    {
        return property switch
        {
            VisualEffectProperty.Blend => Enum.IsDefined((RiggedMaterialBlendMode)value),
            VisualEffectProperty.Layering => Enum.IsDefined((SkinnedBlendLayering)value),
            _ => false,
        };
    }

    public static string GetBlendName(RiggedMaterialBlendMode mode)
    {
        return mode switch
        {
            RiggedMaterialBlendMode.Alpha => "alpha",
            RiggedMaterialBlendMode.Additive => "additive",
            RiggedMaterialBlendMode.Subtractive => "subtractive",
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown blend mode."),
        };
    }

    public static string GetLayeringName(SkinnedBlendLayering layering)
    {
        return layering switch
        {
            SkinnedBlendLayering.AllLayers => "all_layers",
            SkinnedBlendLayering.NearestLayer => "nearest_layer",
            _ => throw new ArgumentOutOfRangeException(nameof(layering), layering, "Unknown blend layering."),
        };
    }
}

/// <summary>When a visual effect anchor samples the selected bone.</summary>
public enum EffectBonePoseSample
{
    CurrentLogicalPose,
    StepStart,
}

/// <summary>
/// Where an anchor reads the rigid axes that <see cref="EffectAnchorData.InheritBoneRotation"/> and
/// <see cref="EffectAnchorData.OffsetInBoneSpace"/> use (ADR-0396). The position of the anchor does not change source.
/// </summary>
public enum EffectAnchorAxes
{
    /// <summary>The axes of the bone (fixed or drawn), or of the root of the target without a bone: the default.</summary>
    Bone,

    /// <summary>The rigid axes of the root of the resolved entity, while the position follows the bone.</summary>
    Root,

    /// <summary>Only the heading of the root about the up of the world.</summary>
    RootYaw,
}

/// <summary>What a length of 1 is in the frame of a camera (ADR-0412).</summary>
public enum EffectCameraUnit
{
    /// <summary>One metre: the default.</summary>
    Meters,

    /// <summary>The height of the view at the distance of the element, on every axis.</summary>
    ViewHeight,

    /// <summary>
    /// The width of the view at the distance of the element for x, its height for y and z: a panel of 1 by 1 covers the image
    /// exactly, whatever its format and its field of view.
    /// </summary>
    View,
}

/// <summary>
/// An anchor in the frame of the camera of each view that draws the element (ADR-0412): the origin is on the axis of the camera, at
/// <see cref="Distance"/> metres in front of the eye, x goes to the right, y to the top and z towards the eye. The offset of the
/// anchor and the tracks of the element apply in this frame. The element keeps the true depth of its distance, and is drawn in
/// every view.
/// </summary>
public sealed class EffectCameraAnchorData
{
    /// <summary>The distance to the eye along the axis of the camera, in metres, between its near and far planes. Required, above 0.</summary>
    public float Distance { get; set; }

    /// <summary>What a length of 1 is. Metres by default, and always for a particles element.</summary>
    public EffectCameraUnit Unit { get; set; }
}

/// <summary>
/// Where an element of an effect is placed: the anchor of a camera shot point (ADR-0355) without its transition. It has
/// exactly one source: <see cref="Position"/> (fixed), <see cref="Target"/> (an entity or a <c>$role</c>, optionally a
/// <see cref="Bone"/> of it), <see cref="Targets"/> (the centre of the roots of several entities), <see cref="Camera"/>
/// (the frame of the camera of each view) or <see cref="Capture"/> (the frame of an image of the effect), plus an <see cref="Offset"/> in world axes by default. The play parameters named by <see cref="OffsetScaleParameters"/>,
/// <see cref="OffsetTurnParameter"/> and <see cref="OffsetAddParameters"/> adjust the offset, in that order. An element
/// with no anchor takes the anchor of the action that plays the effect.
/// </summary>
public sealed class EffectAnchorData
{
    /// <summary>A fixed position of the world, or null when the anchor follows entities.</summary>
    public Vector3? Position { get; set; }

    /// <summary>The entity the anchor reads, by name or <c>$role</c>, or null.</summary>
    public string? Target { get; set; }

    /// <summary>A slash-separated path to a descendant of <see cref="Target"/>, or null for the target itself.</summary>
    public string? ChildPath { get; set; }

    /// <summary>A bone of the resolved entity: the anchor reads the origin of that joint instead of the root. Needs <see cref="Target"/>.</summary>
    public string? Bone { get; set; }

    /// <summary>
    /// The name of a <see cref="VisualEffectAsset.BoneWalks"/> entry: the element draws its bone from that walk when it is
    /// activated, then reads it as a fixed <see cref="Bone"/> (ADR-0385). Exclusive with <see cref="Bone"/>; the target of the
    /// anchor is the target of the walk.
    /// </summary>
    public string? BoneWalk { get; set; }

    /// <summary>Sample the logical pose (default) or the start of the last valid driven clip step (ADR-0376).</summary>
    public EffectBonePoseSample BonePoseSample { get; set; }

    /// <summary>
    /// Orient the element with the rigid rotation of <see cref="Bone"/>, or of the root of the target without a bone (ADR-0385).
    /// False by default.
    /// </summary>
    public bool InheritBoneRotation { get; set; }

    /// <summary>
    /// Read and adjust the offset in the rigid axes of <see cref="Bone"/>, or of the root of the target without a bone (ADR-0385),
    /// instead of world axes. False by default.
    /// </summary>
    public bool OffsetInBoneSpace { get; set; }

    /// <summary>
    /// The source of the rigid axes of the two options above (ADR-0396): the bone (default), the root of the target, or only the
    /// heading of the root. The position keeps its source.
    /// </summary>
    public EffectAnchorAxes Axes { get; set; }

    /// <summary>Optional world Y height in meters, applied to the anchor position after adding the offset.</summary>
    public float? GroundHeight { get; set; }

    /// <summary>The entities whose root positions are averaged, by name or <c>$role</c>. Empty when not used.</summary>
    public List<string> Targets { get; } = new();

    /// <summary>The frame of the camera of each view, or null (ADR-0412). Only the offset and its parameters go with it.</summary>
    public EffectCameraAnchorData? Camera { get; set; }

    /// <summary>
    /// The name of an image taken with the camera of the view, or null (ADR-0568): the mesh sits on the frame of its last drawing, origin
    /// at its centre, x to the right, y up and z towards the eye, in metres. Only the offset and its parameters go with it, and only a
    /// mesh takes it.
    /// </summary>
    public string? Capture { get; set; }

    /// <summary>The offset added to the source, in meters, or in the unit of <see cref="Camera"/>. Zero by default.</summary>
    public Vector3 Offset { get; set; }

    /// <summary>True (default) reads the source at every update; false reads it once when the element starts.</summary>
    public bool Follow { get; set; } = true;

    /// <summary>Three play parameter names (x, y, z) that multiply the offset axis by axis. Empty when not used.</summary>
    public List<string> OffsetScaleParameters { get; } = new();

    /// <summary>One play parameter name: degrees about world up or local +Y in bone space. Null when not used.</summary>
    public string? OffsetTurnParameter { get; set; }

    /// <summary>Three play parameter names (x, y, z) that are added to the offset. Empty when not used.</summary>
    public List<string> OffsetAddParameters { get; } = new();

    internal bool RequiresBonePose => InheritBoneRotation || OffsetInBoneSpace;

    internal bool HasExtendedPlacement => RequiresBonePose || GroundHeight.HasValue;

    internal bool HasSingleTarget => !string.IsNullOrWhiteSpace(Target) && !Position.HasValue && Targets.Count == 0 && Camera == null
        && Capture == null;

    internal bool HasSingleBone => HasSingleTarget && !string.IsNullOrWhiteSpace(Bone);

    /// <summary>A single target with a fixed bone or a bone walk.</summary>
    internal bool HasSingleBoneSource => HasSingleTarget && (!string.IsNullOrWhiteSpace(Bone) || !string.IsNullOrWhiteSpace(BoneWalk));

    /// <summary>The rigid axes of the root of the target (ADR-0385): the bone options without a bone nor a bone walk.</summary>
    internal bool UsesRootAxes => RequiresBonePose && Target != null && Bone == null && BoneWalk == null;
}

/// <summary>How a bone walk draws the rank of its next bone (ADR-0385).</summary>
public enum VisualEffectBoneWalkLaw
{
    /// <summary>A rank drawn in <c>[0, n - 1]</c>.</summary>
    Uniform,

    /// <summary>The previous rank plus an integer drawn in <c>[step_min, step_max]</c>, modulo n.</summary>
    Walk,
}

/// <summary>
/// A law that draws the bone of the anchors that name it (ADR-0385). The law draws a rank in the list of the candidate bones,
/// from 0 to n - 1: by default the skeleton bones of the skin of the target, sorted by increasing palette index, without the
/// declared attach points (ADR-0395); or the joints named by <see cref="Bones"/>, in that order. Each element that names the
/// walk draws one bone when it is activated, in the order of the activation steps, then of the element indices; the walk keeps
/// the previous rank between the draws of one play.
/// </summary>
public sealed class VisualEffectBoneWalk
{
    /// <summary>The name the anchors cite. Not empty, unique in the effect.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The entity whose skeleton is walked, by name or <c>$role</c>.</summary>
    public string Target { get; set; } = string.Empty;

    /// <summary>A slash-separated path to a descendant of <see cref="Target"/>, or null for the target itself.</summary>
    public string? ChildPath { get; set; }

    /// <summary>How the next rank is drawn.</summary>
    public VisualEffectBoneWalkLaw Law { get; set; } = VisualEffectBoneWalkLaw.Walk;

    /// <summary>The smallest step of the <see cref="VisualEffectBoneWalkLaw.Walk"/> law, 0 or more. 1 by default.</summary>
    public int StepMin { get; set; } = DefaultStepMin;

    /// <summary>The largest step of the <see cref="VisualEffectBoneWalkLaw.Walk"/> law, at least <see cref="StepMin"/>. Required by that law.</summary>
    public int? StepMax { get; set; }

    /// <summary>The "previous" rank before the first draw of the <see cref="VisualEffectBoneWalkLaw.Walk"/> law, 0 or more. 0 by default.</summary>
    public int Initial { get; set; }

    /// <summary>The candidate joints by name, in rank order, or null for the skeleton bones of the skin sorted by palette index. A list may name an attach point.</summary>
    public List<string>? Bones { get; set; }

    public const int DefaultStepMin = 1;
}

/// <summary>
/// One element of a visual effect. It lives from <see cref="StartSeconds"/> inclusive to <see cref="EndSeconds"/> exclusive
/// (ADR-0351 P3); its tracks animate its properties by time since the start of the effect.
/// </summary>
public abstract class VisualEffectElement
{
    public abstract VisualEffectElementType Type { get; }

    /// <summary>A label for the editor and the messages. May be empty.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>When the element starts, in seconds since the start of the effect. Zero or more.</summary>
    public double StartSeconds { get; set; }

    /// <summary>When the element ends (exclusive), or null for the end of the effect.</summary>
    public double? EndSeconds { get; set; }

    /// <summary>The animated properties, one track each, in file order.</summary>
    public List<VisualEffectPropertyTrack> Tracks { get; } = new();

    /// <summary>The track of <paramref name="property"/>, or null.</summary>
    public EffectTrack? FindTrack(VisualEffectProperty property)
    {
        for (int index = 0; index < Tracks.Count; index++)
        {
            if (Tracks[index].Property == property)
            {
                return Tracks[index].Track;
            }
        }

        return null;
    }
}

/// <summary>An element with two anchors: one on a path (ADR-0411) or a beam between them (ADR-0416).</summary>
public interface IVisualEffectTwoAnchorElement
{
    /// <summary>Where the element is placed, or null to take the anchor of the action: the start of its path, or the first end of a beam.</summary>
    EffectAnchorData? Anchor { get; set; }

    /// <summary>
    /// Where a path arrives, or the second end of a beam. Null is an element that stays on <see cref="Anchor"/>, except for a beam:
    /// a beam requires its second end, and the validator refuses one without it. Its <c>follow</c> is its own: true goes to where the
    /// target is now, false to where it was when the element started. It takes neither a rotation nor a bone walk nor a camera.
    /// </summary>
    EffectAnchorData? EndAnchor { get; set; }
}

/// <summary>An element that goes from one anchor to another (ADR-0411): the mesh and the particles elements.</summary>
public interface IVisualEffectPathElement : IVisualEffectTwoAnchorElement
{
    /// <summary>
    /// How the element goes from one anchor to the other, or null for a straight line over its life. Needs <see cref="EndAnchor"/>.
    /// </summary>
    EffectPathData? Path { get; set; }
}

/// <summary>
/// A static model drawn with an effect material: its blend mode, no lighting, the vertex colors of the model kept
/// (ADR-0351 P2 and P10).
/// </summary>
public sealed class VisualEffectMeshElement : VisualEffectElement, IVisualEffectPathElement
{
    public override VisualEffectElementType Type => VisualEffectElementType.Mesh;

    /// <summary>The asset id of the static model. Empty is refused by the validator.</summary>
    public Guid ModelAssetId { get; set; }

    /// <summary>The blend mode the mesh starts with; a <c>blend</c> track changes it.</summary>
    public RiggedMaterialBlendMode Blend { get; set; } = RiggedMaterialBlendMode.Alpha;

    /// <summary>True draws both faces of every triangle.</summary>
    public bool DoubleSided { get; set; }

    /// <summary>
    /// The orientation added to that of the model, in degrees about the world axes. A <c>rotation</c> track adds its angles to it,
    /// axis by axis (ADR-0384).
    /// </summary>
    public Vector3 RotationDegrees { get; set; }

    /// <summary>Where the mesh is placed, or null to take the anchor of the action.</summary>
    public EffectAnchorData? Anchor { get; set; }

    /// <inheritdoc />
    public EffectAnchorData? EndAnchor { get; set; }

    /// <inheritdoc />
    public EffectPathData? Path { get; set; }

    /// <summary>The cells of an atlas the mesh shows one after the other, or null to show its texture as it is (ADR-0384).</summary>
    public VisualEffectMeshFlipbook? Flipbook { get; set; }

    /// <summary>
    /// The layer the mesh is drawn in for the whole life of the element (ADR-0415): the default one, or the background of the view,
    /// after its sky and before every ordinary mesh (ADR-0367). An <c>opacity</c> track fades it over what is behind it.
    /// </summary>
    public MeshRenderLayer RenderLayer { get; set; }

    /// <summary>The group of a background mesh: higher priorities are drawn later, in front. 0 outside the background layer.</summary>
    public int BackgroundPriority { get; set; }

    /// <summary>The clip of morph weights the mesh plays, or null to keep the shape of the model (ADR-0410).</summary>
    public VisualEffectMeshMorph? Morph { get; set; }

    /// <summary>
    /// How the mesh faces the camera of each view that draws it (ADR-0412), its +Z side towards the camera. Its scale,
    /// <see cref="RotationDegrees"/> and its <c>rotation</c> track apply in the axes of the camera, so an angle about Z turns the
    /// mesh in the plane of the screen. Exclusive with an anchor that inherits a rotation.
    /// </summary>
    public CameraFacingMode Facing { get; set; }

    /// <summary>
    /// The name of the image shown in place of the texture of the model, or null (ADR-0568). The mesh is not drawn while there is no
    /// image.
    /// </summary>
    public string? TextureCapture { get; set; }

    /// <summary>
    /// Transparent by default. An opaque mesh is sorted by its depth like the scenery: a stand-in for the ground, or a shape that hides
    /// a part of itself. It takes no blend mode nor opacity.
    /// </summary>
    public VisualEffectMeshSurface Surface { get; set; }
}

/// <summary>
/// A morph clip of the model, played by a mesh element (ADR-0410): the clip is shown at <see cref="StartSeconds"/> + the age of the
/// element × <see cref="Speed"/>.
/// </summary>
public sealed class VisualEffectMeshMorph
{
    /// <summary>The name of a morph clip of the model. Required.</summary>
    public string Clip { get; set; } = string.Empty;

    /// <summary>The seconds of the clip played in one second of the effect, finite and above zero (default 1).</summary>
    public double Speed { get; set; } = 1.0;

    /// <summary>True plays the clip again when it ends; false (the default) holds its last shape.</summary>
    public bool Loop { get; set; }

    /// <summary>The time of the clip shown at the activation of the element, in seconds, 0 or more (default 0).</summary>
    public double StartSeconds { get; set; }
}

/// <summary>
/// The texture of a mesh played as a grid of cells (ADR-0384): <see cref="Columns"/> × <see cref="Rows"/> cells of one atlas, read
/// row by row from the top. The UV of the model cover one cell, 0 to 1. At the image <c>f</c> of the element
/// (<c>StartFrame + floor(age × FramesPerSecond)</c>, the age counted from the activation of the element), the cell in the page
/// is <c>f mod C</c> and the page <c>floor(f / N) mod (Columns × Rows / C)</c>, where C is <see cref="EffectiveCellsPerPage"/>
/// and N is <see cref="EffectiveFramesPerPage"/>; the cell of the atlas is <c>page × C + cell</c>.
/// </summary>
public sealed class VisualEffectMeshFlipbook
{
    /// <summary>The columns of the atlas, 1 or more (default 1).</summary>
    public int Columns { get; set; } = 1;

    /// <summary>The rows of the atlas, 1 or more (default 1).</summary>
    public int Rows { get; set; } = 1;

    /// <summary>The images per second, finite and above zero. Required.</summary>
    public double FramesPerSecond { get; set; }

    /// <summary>The cells of one page (C), or null for every cell of the atlas. <c>Columns × Rows</c> is a multiple of it.</summary>
    public int? CellsPerPage { get; set; }

    /// <summary>The images a page is shown for (N), or null for <see cref="EffectiveCellsPerPage"/>.</summary>
    public int? FramesPerPage { get; set; }

    /// <summary>The image shown at the activation of the element, 0 or more (default 0).</summary>
    public int StartFrame { get; set; }

    /// <summary>The cells of the atlas, <c>Columns × Rows</c>, or 0 when that is not a positive integer.</summary>
    public int CellCount
    {
        get
        {
            long cells = (long)Columns * Rows;
            return Columns > 0 && Rows > 0 && cells <= int.MaxValue ? (int)cells : 0;
        }
    }

    /// <summary>C: <see cref="CellsPerPage"/>, or <see cref="CellCount"/> when it is not set.</summary>
    public int EffectiveCellsPerPage => CellsPerPage ?? CellCount;

    /// <summary>N: <see cref="FramesPerPage"/>, or <see cref="EffectiveCellsPerPage"/> when it is not set.</summary>
    public int EffectiveFramesPerPage => FramesPerPage ?? EffectiveCellsPerPage;

    /// <summary>
    /// The cell of the atlas at image <paramref name="frame"/> (0 or more), for a valid flipbook: <c>page × C + frame mod C</c>.
    /// </summary>
    public int GetCell(long frame)
    {
        int cellsPerPage = EffectiveCellsPerPage;
        long pages = CellCount / cellsPerPage;
        long cell = frame % cellsPerPage;
        long page = frame / EffectiveFramesPerPage % pages;
        return (int)(page * cellsPerPage + cell);
    }
}

/// <summary>The rigid axes used to initialize the velocity of world-space particles (ADR-0373).</summary>
public sealed class EffectVelocityFrameData
{
    /// <summary>The source entity, by name or <c>$role</c>.</summary>
    public string Target { get; set; } = string.Empty;

    /// <summary>A slash-separated path to a descendant of <see cref="Target"/>, or null for the target itself.</summary>
    public string? ChildPath { get; set; }

    /// <summary>A bone of the resolved entity, or null for its root axes.</summary>
    public string? Bone { get; set; }

    /// <summary>True (default) reads the rotation at each update; false reads it once when the element activates.</summary>
    public bool Follow { get; set; } = true;
}

/// <summary>
/// What a visual effect gives one parameter of its particles: exactly one of a constant, a parameter of the effect for a number,
/// or one parameter of the effect for each component of a vector or a colour.
/// </summary>
public sealed class VisualEffectParticleParameter
{
    /// <summary>The constant: one number, x, y and z of a vector, or r, g, b and a of a colour from 0 to 1. Null otherwise.</summary>
    public float[]? Value { get; set; }

    /// <summary>The parameter of the effect that gives a number, or null.</summary>
    public string? Parameter { get; set; }

    /// <summary>
    /// The parameter of the effect of each component, three for a vector and four for a colour (a colour component from 0 to 1);
    /// an empty name keeps the default of that component. Null otherwise.
    /// </summary>
    public string[]? Parameters { get; set; }
}

/// <summary>A particle system (<c>.particle</c>) played by the effect.</summary>
public sealed class VisualEffectParticlesElement : VisualEffectElement, IVisualEffectPathElement
{
    public override VisualEffectElementType Type => VisualEffectElementType.Particles;

    /// <summary>The asset id of the particle effect. Empty is refused by the validator.</summary>
    public Guid ParticleAssetId { get; set; }

    /// <summary>The play parameter that replaces the camera offset of the renderer of the particles (ADR-0351 P9), or null.</summary>
    public string? CameraOffsetParameter { get; set; }

    /// <summary>
    /// What the effect gives the parameters of its particle effect, by their name (ADR-0657), read when the effect starts. A
    /// parameter it does not name keeps its default.
    /// </summary>
    public Dictionary<string, VisualEffectParticleParameter> Parameters { get; } = new(StringComparer.Ordinal);

    /// <summary>Where the particles are emitted, or null to take the anchor of the action.</summary>
    public EffectAnchorData? Anchor { get; set; }

    /// <inheritdoc />
    public EffectAnchorData? EndAnchor { get; set; }

    /// <inheritdoc />
    public EffectPathData? Path { get; set; }

    /// <summary>Overrides only the axes of initial velocity for ordinary world-space emitters, or null to keep the anchor axes.</summary>
    public EffectVelocityFrameData? VelocityFrame { get; set; }
}

/// <summary>
/// The skinned meshes carried by an entity (not those of its children). Its <c>visible</c> track sets the visibility of that
/// entity, children included. It puts back what it touched at its end unless <see cref="KeepAtEnd"/> is true.
/// </summary>
public sealed class VisualEffectBoundMeshesElement : VisualEffectElement
{
    public override VisualEffectElementType Type => VisualEffectElementType.BoundMeshes;

    /// <summary>The entity, by name or <c>$role</c>. Empty is refused by the validator.</summary>
    public string Target { get; set; } = string.Empty;

    /// <summary>A slash-separated path to a descendant of <see cref="Target"/>, or null for the target itself.</summary>
    public string? ChildPath { get; set; }

    /// <summary>Only the components with this name, or null for all the skinned meshes of the entity.</summary>
    public string? ComponentNameFilter { get; set; }

    /// <summary>True keeps the properties at the value they reached instead of putting back the value they had.</summary>
    public bool KeepAtEnd { get; set; }

    /// <summary>
    /// The size of the dissolve noise, in cells over the largest dimension of the bind box of the model (ADR-0386): the same
    /// value gives the same grain whatever the scale of the model. A finite number above 0; 8 when the file does not say.
    /// </summary>
    public float DissolveNoiseCells { get; set; } = SkinnedDissolve.DefaultNoiseCells;
}

/// <summary>
/// The tint of a render group of the world (ADR-0436): the models of the entities a <c>RenderGroupComponent</c> puts in
/// <see cref="Group"/> are drawn towards the colour of the <c>tint_color</c> track, by the <c>tint_amount</c> track. Both tracks
/// are required. The element has no anchor; its tint leaves with it.
/// </summary>
public sealed class VisualEffectGroupTintElement : VisualEffectElement
{
    public override VisualEffectElementType Type => VisualEffectElementType.GroupTint;

    /// <summary>The name of the render group, compared exactly. Empty is refused by the validator.</summary>
    public string Group { get; set; } = string.Empty;
}

/// <summary>
/// A full-view colour veil over every view of the world of the effect (ADR-0434 D7): a flash, repeated flashes, a held tint. Its
/// <c>color</c> track is required, its <c>opacity</c> is 1 without a track. The element has no anchor; its veil leaves with it.
/// </summary>
public sealed class VisualEffectScreenVeilElement : VisualEffectElement
{
    public override VisualEffectElementType Type => VisualEffectElementType.ScreenVeil;

    /// <summary>Alpha, the default, additive or subtractive. The opacity weighs the veil in the three.</summary>
    public SpriteBlendMode Blend { get; set; } = SpriteBlendMode.AlphaBlend;

    /// <summary>Under the interface, the default, or above it. Ignored while <see cref="SortOrder"/> is set.</summary>
    public ScreenEffectLayer Layer { get; set; } = ScreenEffectLayer.BelowUI;

    /// <summary>The order among the screen-space layers of the view (ADR-0391), or null for the order that follows from <see cref="Layer"/>.</summary>
    public int? SortOrder { get; set; }

    /// <summary>The blends a veil may have, in the order they are offered.</summary>
    public static IReadOnlyList<SpriteBlendMode> Blends { get; } = [SpriteBlendMode.AlphaBlend, SpriteBlendMode.Additive, SpriteBlendMode.Subtractive];

    /// <summary>The name of a blend in a <c>.vfx</c> file, or null for a blend a veil cannot have.</summary>
    public static string? GetBlendName(SpriteBlendMode blend)
    {
        return blend switch
        {
            SpriteBlendMode.AlphaBlend => "alpha",
            SpriteBlendMode.Additive => "additive",
            SpriteBlendMode.Subtractive => "subtractive",
            _ => null,
        };
    }

    /// <summary>The name of a layer in a <c>.vfx</c> file, or null for a value that is none.</summary>
    public static string? GetLayerName(ScreenEffectLayer layer)
    {
        return layer switch
        {
            ScreenEffectLayer.BelowUI => "below_ui",
            ScreenEffectLayer.AboveUI => "above_ui",
            _ => null,
        };
    }
}

/// <summary>How the texture of a trail is laid along the ribbon (ADR-0380).</summary>
public enum VisualEffectTrailTextureMode
{
    /// <summary>The rectangle is stretched once over the living ribbon: u0 at the most recent sample, u1 at the lifetime.</summary>
    Stretch,

    /// <summary>Each segment receives the whole rectangle.</summary>
    RepeatPerSegment,
}

/// <summary>
/// The part of a texture a trail draws: u runs along the ribbon (u0 at the most recent sample), v from the base (v0) to the tip
/// (v1). u0 greater than u1, or v0 greater than v1, flips the image.
/// </summary>
public readonly record struct VisualEffectUvRect(float U0, float V0, float U1, float V1)
{
    /// <summary>The whole texture, the default.</summary>
    public static VisualEffectUvRect Full { get; } = new(0f, 0f, 1f, 1f);
}

/// <summary>How a trail element makes its ribbon (ADR-0409).</summary>
public enum VisualEffectTrailMode
{
    /// <summary>Between two points of a bone, <see cref="VisualEffectTrailElement.Base"/> and <see cref="VisualEffectTrailElement.Tip"/> (the default).</summary>
    Band,

    /// <summary>Behind one point, with a width of its own, as the ribbon of a particle.</summary>
    Line,
}

/// <summary>
/// A ribbon drawn between two points, <see cref="Base"/> and <see cref="Tip"/>, fixed in the rigid axes of a bone (or of the root
/// of the entity without a bone) and sampled at each step of the effect clock (ADR-0380). A segment links two successive samples
/// and is drawn while its most recent sample is younger than <see cref="SegmentLifetimeSeconds"/>.
/// </summary>
public sealed class VisualEffectTrailElement : VisualEffectElement
{
    /// <summary>The fewest samples a trail can keep.</summary>
    public const int MinSamples = 2;

    /// <summary>The most samples a trail can keep.</summary>
    public const int MaxSamplesLimit = 256;

    /// <summary>The samples a trail keeps when the file does not say.</summary>
    public const int DefaultMaxSamples = 16;

    public override VisualEffectElementType Type => VisualEffectElementType.Trail;

    /// <summary>The shortest way a line moves before it keeps a point, in metres, when the file does not say.</summary>
    public const float DefaultMinVertexDistance = 0.05f;

    /// <summary>The width of a new line, in metres.</summary>
    public const float DefaultWidth = 0.1f;

    /// <summary>How the ribbon is made. <see cref="VisualEffectTrailMode.Band"/> by default.</summary>
    public VisualEffectTrailMode Mode { get; set; }

    /// <summary>Draws the ribbon along a curve through its samples (ADR-0418, v17), in both modes; null draws straight segments.</summary>
    public RibbonSmoothing Smoothing { get; set; }

    /// <summary>
    /// With <see cref="VisualEffectTrailMode.Line"/>, the name of the mesh or particles element of the effect the ribbon follows,
    /// in place of <see cref="Anchor"/>; null to follow the anchor.
    /// </summary>
    public string? SourceElement { get; set; }

    /// <summary>The width of a line, in metres.</summary>
    public float Width { get; set; } = DefaultWidth;

    /// <summary>The factor of <see cref="Width"/> from the head of a line (0) to its tail (1).</summary>
    public FloatCurve WidthOverTrail { get; set; } = FloatCurve.Constant(1f);

    /// <summary>How far a line moves before it keeps a point, in metres.</summary>
    public float MinVertexDistance { get; set; } = DefaultMinVertexDistance;

    /// <summary>The side of the width of a line: facing the camera, or along <see cref="WidthAxis"/>.</summary>
    public RibbonAlignment Alignment { get; set; }

    /// <summary>With <see cref="RibbonAlignment.Axis"/>, an axis of what the line follows, without its scale.</summary>
    public Vector3 WidthAxis { get; set; } = Vector3.Up;

    /// <summary>How far each point of a line but its head can be moved sideways, in metres.</summary>
    public float Jitter { get; set; }

    /// <summary>Seconds before the jitter is drawn again; 0 draws it once.</summary>
    public float JitterIntervalSeconds { get; set; }

    /// <summary>
    /// The bone or entity a band follows: only <see cref="EffectAnchorData.Target"/>, <see cref="EffectAnchorData.ChildPath"/>,
    /// <see cref="EffectAnchorData.Bone"/> and <see cref="EffectAnchorData.BonePoseSample"/> are allowed. A line takes a whole
    /// anchor, as a mesh does, that follows and is not a camera one. Required unless <see cref="SourceElement"/> is set: a trail
    /// does not take the anchor of the action.
    /// </summary>
    public EffectAnchorData? Anchor { get; set; }

    /// <summary>The first point of the ribbon, in meters, in the rigid axes of the bone (or of the root without a bone).</summary>
    public Vector3 Base { get; set; }

    /// <summary>The second point of the ribbon, in the same axes as <see cref="Base"/>. It cannot be equal to it.</summary>
    public Vector3 Tip { get; set; }

    /// <summary>The asset id of the texture, or null for a white ribbon.</summary>
    public Guid? TextureAssetId { get; set; }

    /// <summary>The part of the texture drawn. <see cref="VisualEffectUvRect.Full"/> by default.</summary>
    public VisualEffectUvRect UvRect { get; set; } = VisualEffectUvRect.Full;

    /// <summary>How the texture is laid along the ribbon.</summary>
    public VisualEffectTrailTextureMode TextureMode { get; set; }

    /// <summary>How long a segment is drawn, in seconds of the effect. Strictly positive.</summary>
    public double SegmentLifetimeSeconds { get; set; }

    /// <summary>How many samples the ribbon keeps, <see cref="MinSamples"/> to <see cref="MaxSamplesLimit"/>: at most one segment less.</summary>
    public int MaxSamples { get; set; } = DefaultMaxSamples;

    /// <summary>The blend mode the ribbon starts with: alpha or additive. A <c>blend</c> track changes it.</summary>
    public RiggedMaterialBlendMode Blend { get; set; } = RiggedMaterialBlendMode.Alpha;

    /// <summary>The colour (rgba) of a corner of age zero, or null for no age gradient. Set with <see cref="AgeColorEnd"/>.</summary>
    public Vector4? AgeColorStart { get; set; }

    /// <summary>The colour (rgba) of a corner at the end of the lifetime, or null for no age gradient. Set with <see cref="AgeColorStart"/>.</summary>
    public Vector4? AgeColorEnd { get; set; }
}
