namespace CasaEngine.Framework.Dialogue.Runtime;

/// <summary>
/// The mark of a dialogue box went from an answer to another (<see cref="UI.DialogueScreen.MarkedChoiceChanged"/>).
/// </summary>
public sealed class DialogueMarkedChoiceChangedEventArgs : EventArgs
{
    public DialogueMarkedChoiceChangedEventArgs(int previousIndex, int index, string label)
    {
        PreviousIndex = previousIndex;
        Index = index;
        Label = label;
    }

    /// <summary>The index of the answer that was marked.</summary>
    public int PreviousIndex { get; }

    /// <summary>The index of the answer that is marked now.</summary>
    public int Index { get; }

    /// <summary>The label of the answer that is marked now.</summary>
    public string Label { get; }
}
