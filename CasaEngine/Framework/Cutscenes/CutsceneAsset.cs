using CasaEngine.Framework.Common;
using CasaEngine.Framework.Cutscenes.Serialization;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Cutscenes;

public sealed class CutsceneAsset : ObjectBase
{
    public const int CurrentVersion = 1;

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