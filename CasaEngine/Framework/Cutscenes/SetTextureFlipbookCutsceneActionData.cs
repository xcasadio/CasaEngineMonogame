namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Shows a named image of a texture flipbook of an entity, or lets its sequence play again (ADR-0610). Instantaneous. The
/// entity is resolved when the action starts, by name or by <c>$role</c> (ADR-0302), and the mesh is the one <c>PlayClip</c>
/// would use. A file gives <see cref="Image"/> or <c>"play": true</c>, one and only one. The image stays after the play.
/// </summary>
public sealed class SetTextureFlipbookCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.SetTextureFlipbook;

    /// <summary>The entity: its name, or <c>$role</c>. Null when the file does not say, which the validator refuses.</summary>
    public string EntityName { get; set; }

    /// <summary>The texture name of the flipbook. Null when the file does not say, which the validator refuses.</summary>
    public string Texture { get; set; }

    /// <summary>The name of the image to show and hold, or null or empty when the action resumes the sequence.</summary>
    public string Image { get; set; }

    /// <summary>True to remove the held image and let the sequence play again.</summary>
    public bool Play { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
