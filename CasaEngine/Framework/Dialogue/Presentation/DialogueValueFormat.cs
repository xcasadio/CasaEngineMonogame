namespace CasaEngine.Framework.Dialogue.Presentation;

/// <summary>How a dialogue line writes a live value (<see cref="DialogueValueTag"/>).</summary>
public enum DialogueValueFormat
{
    /// <summary>A rounded whole number: <c>format=number</c>, the default.</summary>
    Number,

    /// <summary>Whole elapsed minutes and seconds, <c>mm:ss</c>, never under <c>00:00</c>: <c>format=time</c>.</summary>
    Time,
}
