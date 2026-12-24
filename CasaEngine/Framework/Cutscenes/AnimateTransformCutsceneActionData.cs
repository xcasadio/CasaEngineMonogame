using CasaEngine.Framework.Effects;

namespace CasaEngine.Framework.Cutscenes;

/// <summary>The axes the position offsets of an <c>AnimateTransform</c> are read in.</summary>
public enum TransformOffsetAxes
{
    /// <summary>The axes of the entity when the action starts, as the offset of <c>MoveBy</c>.</summary>
    Entity,

    /// <summary>The axes of the parent of the entity, those of the world for an entity without a parent.</summary>
    Parent,
}

/// <summary>What an <c>AnimateTransform</c> leaves behind.</summary>
public enum AnimateTransformEnd
{
    /// <summary>The entity keeps the pose it reached, even when the play is stopped (the rule of ADR-0303).</summary>
    Keep,

    /// <summary>The entity gets back the start pose of the animated properties, one step after the last key or as soon as the play ends.</summary>
    Restore,
}

/// <summary>
/// Animates the local transform of an entity with keyed tracks (ADR-0405): <c>position</c>, <c>rotation</c> and <c>scale</c>, one at
/// least, in the format of the tracks of a <c>.vfx</c> effect. The values are relative to the pose the root component has when the
/// action starts: an offset in meters, three angles in degrees applied in the axes of the entity, and a factor above zero. Neutral
/// values (0, 0, 1) give the exact start pose. The action lasts until its last key, on the play clock, and writes only the properties
/// that have a track.
/// </summary>
public sealed class AnimateTransformCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.AnimateTransform;

    /// <summary>The properties an action may animate, in the order they are written and offered.</summary>
    public static IReadOnlyList<VisualEffectProperty> Properties { get; } =
        [VisualEffectProperty.Position, VisualEffectProperty.Rotation, VisualEffectProperty.Scale];

    /// <summary>The entity to animate: its name, or <c>$role</c> (ADR-0302). Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>The axes of the position offsets. <see cref="TransformOffsetAxes.Entity"/> by default.</summary>
    public TransformOffsetAxes Axes { get; set; }

    /// <summary>What the action leaves behind. <see cref="AnimateTransformEnd.Keep"/> by default.</summary>
    public AnimateTransformEnd AtEnd { get; set; }

    /// <summary>The tracks, one per animated property. Their <c>scale_by</c> names a play parameter.</summary>
    public List<VisualEffectPropertyTrack> Tracks { get; } = new();

    /// <summary>What the loader found malformed, by JSON key or, for a track, by path. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();

    /// <summary>The time of the last key of the tracks, in seconds: how long the action lasts.</summary>
    public double DurationSeconds
    {
        get
        {
            double last = 0d;
            for (int index = 0; index < Tracks.Count; index++)
            {
                last = Math.Max(last, Tracks[index].Track.LastKeyTime);
            }

            return last;
        }
    }

    /// <summary>The track of a property, or null when the action leaves that property alone.</summary>
    public EffectTrack FindTrack(VisualEffectProperty property)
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
