namespace CasaEngine.Framework.Cutscenes;

/// <summary>
/// Tells the game that something happens at this point of the cutscene, by raising
/// <see cref="CutsceneDirector.EventRaised"/> (ADR-0302). Takes no time: the sequence goes on in the same update. The
/// game decides what the name means.
/// </summary>
public sealed class EventCutsceneActionData : CutsceneActionData
{
    public override string Type => CutsceneActionTypes.Event;

    /// <summary>The name the game answers to. Null when the file does not say, which the validator refuses.</summary>
    public string Name { get; set; }

    /// <summary>Free text handed to the game with the event, for example a damage kind. Null when there is none.</summary>
    public string Payload { get; set; }

    /// <summary>
    /// What the loader found malformed, by JSON key: a field left out stays null and is not listed here.
    /// The validator reports these.
    /// </summary>
    public Dictionary<string, string> FormatErrors { get; } = new();
}
