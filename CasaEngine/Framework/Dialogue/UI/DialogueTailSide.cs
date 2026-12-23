namespace CasaEngine.Framework.Dialogue.UI;

/// <summary>The side of the tail of a <see cref="DialogueScreen"/>, chosen by the game (ADR-0393).</summary>
public enum DialogueTailSide
{
    /// <summary>No tail is shown.</summary>
    None,

    /// <summary>The element <c>imgTailLeft</c> is shown.</summary>
    Left,

    /// <summary>The element <c>imgTailRight</c> is shown.</summary>
    Right,
}
