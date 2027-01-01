namespace CasaEngine.Framework.Dialogue.UI;

/// <summary>What the bindings of <c>btnChoice</c> read for an answer (ADR-0613).</summary>
/// <param name="Text">The label of the answer.</param>
/// <param name="Index">Its index in the list, from 0.</param>
public sealed record DialogueChoiceItem(string Text, int Index);
