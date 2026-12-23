using CasaEngine.Framework.Common;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Cutscenes;

public sealed class CutsceneAsset : ObjectBase
{
    /// <summary>The version of the format: 2 since durations are seconds only (ADR-0392).</summary>
    public const int CurrentVersion = 2;

    /// <summary>
    /// The rate at which the frames of a version 1 file become seconds when it is upgraded, unless the file declares another
    /// one with <c>frames_per_second</c> (ADR-0392).
    /// </summary>
    public const double Version1FramesPerSecond = 60d;

    public CutsceneAsset()
    {
        Name = $"Cutscene {Id}";
    }

    public int Version { get; set; } = CurrentVersion;

    public CutsceneActionData RootAction { get; set; }

    /// <summary>
    /// The roles the cutscene declares, in order (ADR-0302). An action targets one with <c>$name</c> in its entity field,
    /// and the game binds each role to an entity when it plays the asset. Empty for a cutscene without roles.
    /// </summary>
    public List<string> Roles { get; } = [];

    /// <summary>What the loader found malformed in the <c>roles</c> key, or null. The validator reports it.</summary>
    public string RolesFormatError { get; set; }

    /// <summary>The version of the file this asset was upgraded from when it was loaded, or null. Not saved.</summary>
    public int? UpgradedFrom { get; set; }

    /// <summary>What the upgrade of the file did, when <see cref="UpgradedFrom"/> is set; null otherwise. Not saved.</summary>
    public CutsceneUpgradeReport UpgradeReport { get; set; }

    /// <summary>
    /// What the loader found wrong with the key <c>frames_per_second</c>: not a finite number above 0 in a version 1 file, or
    /// present in a version 2 file. Null otherwise. The validator reports it.
    /// </summary>
    public string FramesPerSecondError { get; set; }

    public override void Load(JObject element)
    {
        base.Load(element);
        CutsceneAssetJsonSerializer.Load(this, element);
    }

    public CutsceneValidationResult Validate()
    {
        return CutsceneValidator.Validate(this);
    }
}