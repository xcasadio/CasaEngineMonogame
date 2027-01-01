#nullable enable

using CasaEngine.EditorServices.Cutscenes;

namespace CasaEngine.Editor.Controls.Cutscenes;

/// <summary>
/// The <c>Source</c> of a key on the cutscene timeline (ADR-0638): the projected key and the instants a drag keeps it between,
/// written again when only the times change.
/// </summary>
internal sealed class CutsceneTimelineKeyInfo(CutsceneTimelineKey key)
{
    public CutsceneTimelineKey Key { get; set; } = key;

    /// <summary>The lowest instant of the cutscene the key can be dragged to: after the key before it, not before its action.</summary>
    public float LowestSeconds { get; set; }

    /// <summary>The highest one: before the key after it, without limit for the last key.</summary>
    public float HighestSeconds { get; set; }
}
