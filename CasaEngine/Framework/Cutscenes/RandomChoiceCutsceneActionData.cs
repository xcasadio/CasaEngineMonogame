namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Plays one of its children each time it runs, picked at random by their <see cref="CutsceneActionData.Weight"/>, and ends with
/// it (ADR-0544). A child that holds several actions is a <c>Sequence</c>; an empty one is a branch that does nothing.
/// </summary>
public sealed class RandomChoiceCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.RandomChoice;

    public List<CutsceneActionData> Actions { get; } = [];
}
