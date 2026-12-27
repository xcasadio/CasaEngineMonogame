namespace CasaEngine.Framework.Cutscenes;

public abstract class CutsceneActionData
{
    public abstract string Type { get; }

    /// <summary>
    /// How likely the action is to be picked when it is a direct child of a <c>RandomChoice</c>, next to the weights of its
    /// siblings (ADR-0544): 1 when the file does not say, 0 to never pick it. Without effect, and not saved, anywhere else.
    /// </summary>
    public float Weight { get; set; } = 1f;

    /// <summary>What the loader found malformed in <c>weight</c>, or null. The validator reports it.</summary>
    public string WeightFormatError { get; set; }
}