using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Cutscenes;

public sealed class NavigateToCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.NavigateTo;

    public string EntityName { get; set; } = string.Empty;

    public Vector3 Destination { get; set; }

    public float StoppingDistance { get; set; } = 0.1f;

    public float TimeoutSeconds { get; set; }

    /// <summary>What the loader found malformed, by JSON key. The validator reports these.</summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
