namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Shows or hides an entity (ADR-0346) or a render group (ADR-0463) at once. The entity is resolved when the action starts, by
/// name or by <c>$role</c> (ADR-0302), and its <see cref="CasaEngine.Framework.Scene.Entities.Entity.IsVisible"/> is set to
/// <see cref="Visible"/>. Visibility only affects rendering (ADR-0256): a hidden entity, its children, its shadow and its lights
/// are not drawn, but it still updates, animates and plays sounds. The action takes no time and ends at once.
/// </summary>
/// <remarks>
/// A group is hidden by the play, not by its members, which keep their own visibility: an entity is drawn when it is visible and its
/// group is not hidden. The play gives the group back when it ends, however it ends.
/// </remarks>
public sealed class SetVisibleCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.SetVisible;

    /// <summary>The entity that is shown or hidden: its name, or <c>$role</c> (ADR-0302). Null or empty when the action names a <see cref="Group"/>.</summary>
    public string EntityName { get; set; }

    /// <summary>
    /// The render group that is shown or hidden (ADR-0436, ADR-0463), compared exactly, in place of <see cref="EntityName"/>. Null or
    /// empty when the action names an entity.
    /// </summary>
    public string Group { get; set; }

    /// <summary>True shows the target, false hides it. Null when the file does not say, which the validator refuses.</summary>
    public bool? Visible { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
