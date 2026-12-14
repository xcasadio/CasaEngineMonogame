namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Shows or hides an entity at once (ADR-0319). The entity is resolved when the action starts, by name or by <c>$role</c>
/// (ADR-0302), and its <see cref="CasaEngine.Framework.Scene.Entities.Entity.IsVisible"/> is set to <see cref="Visible"/>.
/// Visibility only affects rendering (ADR-0256): a hidden entity, its children, its shadow and its lights are not drawn, but it
/// still updates, animates and plays sounds. The action takes no time and ends at once.
/// </summary>
public sealed class SetVisibleCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.SetVisible;

    /// <summary>The entity that is shown or hidden: its name, or <c>$role</c> (ADR-0302). Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>True shows the entity, false hides it. Null when the file does not say, which the validator refuses.</summary>
    public bool? Visible { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
