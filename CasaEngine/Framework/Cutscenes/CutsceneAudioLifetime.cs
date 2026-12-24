namespace CasaEngine.Framework.Cutscenes;

/// <summary>How long the voice started by a <c>PlaySound</c> or <c>PlayMusic</c> action lives (ADR-0161).</summary>
public enum CutsceneAudioLifetime
{
    /// <summary>Owned by the current world: it stops when that world is cleared, for instance by a world change.</summary>
    World = 0,

    /// <summary>Owned by no world: it keeps playing across world changes.</summary>
    Game = 1,

    /// <summary>
    /// Bound to the play of the cutscene (ADR-0479): it stops when that play ends, is stopped, fails or is replaced, and with the
    /// world as <see cref="World"/> does. For <c>PlaySound</c> only.
    /// </summary>
    Cutscene = 2,
}
