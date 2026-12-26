using CasaEngine.Framework.Animations;

namespace CasaEngine.Framework.Rendering.Models;

/// <summary>An animation of morph weights as the glTF reader reads it, before the import names its nodes (ADR-0410).</summary>
public sealed record RiggedMorphWeightClip(string Name, double DurationSeconds, IReadOnlyList<RiggedMorphWeightChannel> Channels);

/// <summary>The weights over time of the targets of the mesh of one node.</summary>
public sealed record RiggedMorphWeightChannel(RiggedModel.RiggedModelNode Node, AnimationInterpolationMode Interpolation, StaticMorphKey[] Keys);
