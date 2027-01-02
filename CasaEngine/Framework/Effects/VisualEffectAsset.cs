using CasaEngine.Framework.Common;
using CasaEngine.Framework.Effects.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Effects;

/// <summary>
/// A visual effect (ADR-0351): an ordered list of timed <see cref="Elements"/> (a mesh, a particle system, the meshes of an
/// entity, a trail, the tint of a render group), each with keyed property tracks. Version 6 adds the rotation track and the flipbook of a mesh (ADR-0384);
/// version 7 the anchors on the axes of the target root and the bone walks (ADR-0385); version 8 the dissolve tracks of the
/// meshes of an entity (ADR-0386); version 9 the axes source of an anchor and the position track of a mesh (ADR-0396); version 10
/// the colour track of a particles element (ADR-0397); version 11 the tint of a render group (ADR-0436) and
/// the screen veil (ADR-0434); version 12 the background layer of a mesh (ADR-0415); version 14 the named images and the opaque
/// surface of a mesh (ADR-0568); version 15 the beam (ADR-0416); version 16 the draw order (ADR-0590). The effect lives from 0 inclusive to
/// <see cref="DurationSeconds"/> exclusive.
/// An editor opens, previews and edits it; a game only triggers it.
/// </summary>
public sealed class VisualEffectAsset : ObjectBase
{
    public const int CurrentVersion = 18;
    internal const int LegacyWriteVersion = 1;
    internal const int ExtendedAnchorVersion = 2;
    internal const int VelocityFrameVersion = 3;
    internal const int BonePoseSampleVersion = 4;
    internal const int TrailVersion = 5;
    internal const int MeshMotionVersion = 6;
    internal const int AnchorDrawVersion = 7;
    internal const int DissolveVersion = 8;
    internal const int PlacementVersion = 9;
    internal const int ParticleColorVersion = 10;
    internal const int GroupTintVersion = 11;
    internal const int ScreenVeilVersion = 11;
    internal const int KeyCurveVersion = 11;
    internal const int ElementViewVersion = 12;
    internal const int CaptureVersion = 14;
    internal const int BeamVersion = 15;
    internal const int DrawOrderVersion = 16;
    internal const int LineTrailVersion = 17;
    internal const int ParticleParameterVersion = 18;

    /// <summary>The seed an effect has when its file does not say: the default seed of a particle instance.</summary>
    public const uint DefaultSeed = 1u;

    public VisualEffectAsset()
    {
        Name = $"Visual Effect {Id}";
    }

    public int Version { get; set; } = CurrentVersion;

    /// <summary>How long the effect lasts, in seconds. It covers the elements and the life of their particles.</summary>
    public double DurationSeconds { get; set; } = 1.0;

    /// <summary>The seed of the random draws of the effect: an effect is deterministic for a seed (the play parameter <c>seed</c> replaces it).</summary>
    public uint Seed { get; set; } = DefaultSeed;

    /// <summary>
    /// True to draw a new seed at each play that gives none (ADR-0416): each play then differs. False, the default, plays <see cref="Seed"/>.
    /// The new seed is drawn from the one of the cutscene that plays the effect, or of the director (<see cref="CasaEngine.Framework.Cutscenes.CutsceneDirector.RandomSeed"/>).
    /// </summary>
    public bool RandomSeed { get; set; }

    /// <summary>
    /// The order of the particles, trails and beams of the effect among the translucent objects of the view (ADR-0590), compared
    /// before the distance: the smaller value is drawn first. 0 by default. The meshes of the effect do not read it.
    /// </summary>
    public int DrawOrder { get; set; }

    /// <summary>The play parameters the effect reads, with the value each takes when the player does not supply it.</summary>
    public List<VisualEffectParameter> Parameters { get; } = new();

    /// <summary>The bone walks the anchors of the elements cite by name, in file order (ADR-0385).</summary>
    public List<VisualEffectBoneWalk> BoneWalks { get; } = new();

    /// <summary>The images the effect takes of the scene, cited by name by its meshes, in file order (ADR-0568).</summary>
    public List<VisualEffectCapture> Captures { get; } = new();

    /// <summary>The elements, in draw and update order.</summary>
    public List<VisualEffectElement> Elements { get; } = new();

    /// <summary>What the loader found malformed, by path of the offending key. The validator reports these.</summary>
    public List<VisualEffectValidationMessage> LoadErrors { get; } = new();

    public override void Load(JObject element)
    {
        base.Load(element);
        VisualEffectAssetJsonSerializer.Load(this, element);
    }

    public VisualEffectValidationResult Validate()
    {
        return VisualEffectValidator.Validate(this);
    }
}

/// <summary>A play parameter the effect reads (a named number, as the play parameters of a cutscene) and its default value.</summary>
public sealed class VisualEffectParameter
{
    public VisualEffectParameter()
    {
    }

    public VisualEffectParameter(string name, float defaultValue)
    {
        Name = name;
        DefaultValue = defaultValue;
    }

    /// <summary>ASCII letters, digits, <c>-</c> and <c>_</c>. The name <c>seed</c> is reserved (it carries the seed of the play).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The value the parameter takes when the play does not supply it.</summary>
    public float DefaultValue { get; set; }
}

/// <summary>One problem found in an effect: the path of the offending part (<c>elements[1].tracks.scale</c>) and what is wrong.</summary>
public sealed record VisualEffectValidationMessage(string Path, string Message);

/// <summary>The errors of <see cref="VisualEffectValidator"/>. Empty when the effect can be played.</summary>
public sealed class VisualEffectValidationResult
{
    private readonly List<VisualEffectValidationMessage> _errors = new();

    public IReadOnlyList<VisualEffectValidationMessage> Errors => _errors;

    public bool IsValid => _errors.Count == 0;

    public void AddError(string path, string message)
    {
        _errors.Add(new VisualEffectValidationMessage(path, message));
    }
}
