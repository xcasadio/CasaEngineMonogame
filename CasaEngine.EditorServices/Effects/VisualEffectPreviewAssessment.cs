#nullable enable

using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Effects;
using CasaEngine.Framework.Effects.Serialization;
using CasaEngine.Framework.Particles.Authoring;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.EditorServices.Effects;

public enum VisualEffectPreviewState
{
    Unchecked,
    Ready,
    Degraded,
    Blocked,
}

public sealed record VisualEffectPreviewAssessment(
    VisualEffectPreviewState State, VisualEffectAsset? PlayableAsset, IReadOnlyList<string> Problems)
{
    public static VisualEffectPreviewAssessment Unchecked { get; } = new(VisualEffectPreviewState.Unchecked, null, []);

    /// <param name="contextError">Why the preview context is incomplete (a stand-in that cannot be loaded), or null; degrades the preview.</param>
    /// <param name="clipProblem">Why the chosen preview clip cannot play on the stand-in (ADR-0377), or null; degrades the preview, which plays on.</param>
    /// <param name="hasDrivenClip">True when a preview clip is driven on a stepped clock, which produces the pose of <c>step_start</c> anchors.</param>
    public static VisualEffectPreviewAssessment Check(VisualEffectAsset asset, Func<VisualEffectAsset, string?> probe,
        AssetContentManager assets, string? contextError = null, string? clipProblem = null, bool hasDrivenClip = false)
    {
        var messages = new List<string>();
        if (contextError != null)
        {
            messages.Add(contextError);
        }

        if (clipProblem != null)
        {
            messages.Add(clipProblem);
        }

        bool hasSeparateRoles = false;
        if (asset.Elements.Exists(static element => element is VisualEffectParticlesElement { VelocityFrame: not null }))
        {
            messages.Add("Preview uses one stand-in hierarchy for all roles. Verify separate entities in the runtime.");
            hasSeparateRoles = asset.Elements.Exists(HasSeparateSpawnRoles);
        }

        bool hasStepStart = !hasDrivenClip
            && asset.Elements.Exists(static element => GetAnchor(element)?.BonePoseSample == EffectBonePoseSample.StepStart
                || element is IVisualEffectTwoAnchorElement { EndAnchor.BonePoseSample: EffectBonePoseSample.StepStart });
        if (hasStepStart)
        {
            messages.Add("Preview uses the current logical pose for Step start anchors: the stand-in has no driven clip. "
                + "Changing the preview cadence does not produce a clip sample; choose a Preview clip at a stepped cadence.");
        }

        int contextMessageCount = messages.Count;
        var validation = asset.Validate();
        if (!validation.IsValid)
        {
            foreach (var error in validation.Errors)
            {
                messages.Add($"{error.Path}: {error.Message}");
            }

            return new(VisualEffectPreviewState.Blocked, null, messages);
        }

        string? wholeFailure = probe(asset);
        var badResources = new bool[asset.Elements.Count];
        for (int index = 0; index < asset.Elements.Count; index++)
        {
            if (asset.Elements[index] is not VisualEffectParticlesElement particles)
            {
                continue;
            }

            try
            {
                using var particle = assets.Acquire<ParticleEffectAsset>(particles.ParticleAssetId);
                foreach (string error in ParticlePreviewResources.Check(particle.Asset, assets))
                {
                    messages.Add($"{Describe(index, particles)}: {error}");
                    badResources[index] = true;
                }
            }
            catch (Exception exception)
            {
                messages.Add($"{Describe(index, particles)}: particle effect {particles.ParticleAssetId} cannot be loaded: {exception.Message}");
                badResources[index] = true;
            }
        }

        if (wholeFailure == null && !Array.Exists(badResources, static bad => bad))
        {
            return new(contextError == null && clipProblem == null && !hasSeparateRoles && !hasStepStart
                ? VisualEffectPreviewState.Ready : VisualEffectPreviewState.Degraded, asset, messages);
        }

        var document = new JObject();
        VisualEffectAssetJsonSerializer.Save(asset, document);
        VisualEffectAsset Copy()
        {
            var copy = new VisualEffectAsset { FileName = asset.FileName, AssetId = asset.AssetId };
            copy.Load(document);
            return copy;
        }

        var candidate = Copy();
        int firstOmitted = candidate.Elements.Count;
        bool wouldShiftIndices = false;
        for (int index = 0; index < asset.Elements.Count; index++)
        {
            VisualEffectElement element = asset.Elements[index];
            bool usable = !badResources[index];
            if (wholeFailure != null)
            {
                var single = Copy();
                VisualEffectElement copyElement = single.Elements[index];
                single.Elements.Clear();
                single.Elements.Add(copyElement);
                string? failure = probe(single);
                if (failure != null)
                {
                    string label = Describe(index, element);
                    messages.Add($"{label}: {failure}");
                    usable = false;

                    // A ribbon has no neutral place: a trail or a beam whose anchor fails is only reported (ADR-0380, ADR-0416).
                    if (copyElement is not VisualEffectParticlesElement { VelocityFrame: not null } and not VisualEffectTrailElement and not VisualEffectBeamElement
                        && GetAnchor(copyElement) is { HasExtendedPlacement: false, BonePoseSample: EffectBonePoseSample.CurrentLogicalPose } anchor
                        && (anchor.Target != null || anchor.Targets.Count > 0))
                    {
                        anchor.Target = null;
                        anchor.Targets.Clear();
                        anchor.ChildPath = null;
                        anchor.Bone = null;
                        anchor.BoneWalk = null;
                        anchor.Position = Vector3.Zero;
                        string? neutralFailure = probe(single);
                        if (neutralFailure != null)
                        {
                            messages.Add($"{label}: neutral placement also failed: {neutralFailure}");
                        }
                        else if (!badResources[index])
                        {
                            usable = true;
                            candidate.Elements[index] = copyElement;
                            messages.Add($"{label}: drawing at the neutral position in this preview.");
                        }
                    }
                }
            }

            if (!usable)
            {
                firstOmitted = Math.Min(firstOmitted, index);
            }
            else if (index > firstOmitted)
            {
                wouldShiftIndices = true;
            }
        }

        if (wouldShiftIndices || firstOmitted == 0)
        {
            if (wouldShiftIndices)
            {
                messages.Add("Removing failed elements would shift the indices of other elements.");
            }

            return new(VisualEffectPreviewState.Blocked, null, messages);
        }

        if (firstOmitted < candidate.Elements.Count)
        {
            candidate.Elements.RemoveRange(firstOmitted, candidate.Elements.Count - firstOmitted);
            messages.Add("Failed trailing elements are not shown in this preview.");
        }

        bool sameComposition = firstOmitted == asset.Elements.Count && messages.Count == contextMessageCount;
        string? compositionFailure = sameComposition ? wholeFailure : probe(candidate);
        if (compositionFailure != null)
        {
            messages.Add($"The composed preview cannot start: {compositionFailure}");
            return new(VisualEffectPreviewState.Blocked, null, messages);
        }

        return new(VisualEffectPreviewState.Degraded, candidate, messages);
    }

    private static EffectAnchorData? GetAnchor(VisualEffectElement element) => element switch
    {
        VisualEffectMeshElement mesh => mesh.Anchor,
        VisualEffectParticlesElement particles => particles.Anchor,
        VisualEffectTrailElement trail => trail.Anchor,
        VisualEffectBeamElement beam => beam.Anchor,
        _ => null,
    };

    private static bool HasSeparateSpawnRoles(VisualEffectElement element)
    {
        if (element is not VisualEffectParticlesElement { VelocityFrame: { } frame, Anchor: { } anchor }
            || !CutsceneRoles.IsRoleReference(frame.Target))
        {
            return false;
        }

        return IsOtherRole(anchor.Target) || anchor.Targets.Exists(IsOtherRole);

        bool IsOtherRole(string? target) => CutsceneRoles.IsRoleReference(target) && target != frame.Target;
    }

    private static string Describe(int index, VisualEffectElement element)
    {
        string label = string.IsNullOrEmpty(element.Name) ? $"Element {index + 1}" : $"Element {index + 1} ({element.Name})";
        var anchor = GetAnchor(element);
        string? target = element is VisualEffectBoundMeshesElement bound ? bound.Target : anchor?.Target;
        string? childPath = element is VisualEffectBoundMeshesElement boundElement ? boundElement.ChildPath : anchor?.ChildPath;
        if (anchor?.Targets.Count > 0)
        {
            target = string.Join(", ", anchor.Targets);
        }

        if (element is VisualEffectGroupTintElement tint)
        {
            label += $" tinting the render group '{tint.Group}'";
        }

        if (target != null)
        {
            label += $" targeting {target}";
        }

        if (childPath != null)
        {
            label += $" at {childPath}";
        }

        return anchor?.Bone == null ? label : $"{label}, bone {anchor.Bone}";
    }
}
