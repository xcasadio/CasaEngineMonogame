using CasaEngine.Framework.Cutscenes;

namespace CasaEngine.EditorServices.Cutscenes;

/// <summary>The kind of a row of the cutscene timeline (ADR-0137).</summary>
public enum CutsceneTimelineRowKind
{
    /// <summary>The ranges of the Repeat and RandomChoice actions.</summary>
    Loops,

    /// <summary>The actions that only make the sequence wait.</summary>
    Flow,

    /// <summary>The actions that target a role the cutscene declares (ADR-0314); one row per declared role.</summary>
    Role,

    /// <summary>The actions that target one entity; one row per entity.</summary>
    Entity,

    /// <summary>The actions that tint a render group of the world (ADR-0436).</summary>
    RenderGroups,

    Screen,
    Audio,
    WorldAndInput,

    /// <summary>Actions of an unknown type.</summary>
    Other,
}

/// <summary>How an item is drawn.</summary>
public enum CutsceneTimelineItemShape
{
    /// <summary>A bar with a duration.</summary>
    Bar,

    /// <summary>An instant, without duration.</summary>
    Marker,

    /// <summary>The span of a Repeat or of a RandomChoice.</summary>
    Range,

    /// <summary>A bar that stays open until the end of the cutscene.</summary>
    OpenBar,
}

/// <summary>What an item stands for.</summary>
public enum CutsceneTimelineItemRole
{
    /// <summary>The action itself.</summary>
    Action,

    /// <summary>The drawn lap of a Repeat; the item's action is the Repeat.</summary>
    RepeatLap,

    /// <summary>The laps of a Repeat after the drawn one; the item's action is the Repeat.</summary>
    RepeatMoreLaps,
}

/// <summary>A row of the timeline.</summary>
public sealed class CutsceneTimelineRow
{
    public CutsceneTimelineRow(CutsceneTimelineRowKind kind, string label, string? entityName, string? roleName = null)
    {
        Kind = kind;
        Label = label;
        EntityName = entityName;
        RoleName = roleName;
    }

    /// <summary>The role of a <see cref="CutsceneTimelineRowKind.Role"/> row, without its '$'; null for other rows (ADR-0314).</summary>
    public string? RoleName { get; }

    public CutsceneTimelineRowKind Kind { get; }

    public string Label { get; }

    /// <summary>
    /// The entity text of an <see cref="CutsceneTimelineRowKind.Entity"/> row, empty for the row of unnamed targets; the role reference
    /// ('$self') of a <see cref="CutsceneTimelineRowKind.Role"/> row.
    /// </summary>
    public string? EntityName { get; }

    /// <summary>The number of sub-rows that hold overlapping bars; at least 1.</summary>
    public int SubRowCount { get; internal set; } = 1;
}

/// <summary>An action, or the lap of a Repeat, placed in time.</summary>
public sealed class CutsceneTimelineItem
{
    internal CutsceneTimelineItem(
        CutsceneActionData action,
        CutsceneTimelineItemRole role,
        CutsceneTimelineItemShape shape,
        double start,
        double duration,
        string label,
        bool isEstimated,
        bool isMeasured)
    {
        Action = action;
        Role = role;
        Shape = shape;
        StartSeconds = start;
        DurationSeconds = duration;
        Label = label;
        Summary = label;
        IsEstimated = isEstimated;
        IsMeasured = isMeasured;
    }

    /// <summary>The action of the edited tree.</summary>
    public CutsceneActionData Action { get; }

    public CutsceneTimelineItemRole Role { get; }

    public CutsceneTimelineItemShape Shape { get; internal set; }

    /// <summary>The index of the row in <see cref="CutsceneTimelineLayout.Rows"/>.</summary>
    public int RowIndex { get; internal set; }

    /// <summary>The sub-row inside the row, 0 for the first.</summary>
    public int SubRow { get; internal set; }

    public double StartSeconds { get; }

    /// <summary>Zero for a marker.</summary>
    public double DurationSeconds { get; internal set; }

    /// <summary>The label drawn on the item: the clip of a PlayClip, the name of an Event (ADR-0314), else <see cref="CutsceneActionSummary"/>.</summary>
    public string Label { get; }

    /// <summary>The full summary of the action (<see cref="CutsceneActionSummary"/>), shown in the tooltip.</summary>
    public string Summary { get; internal init; }

    /// <summary>True when the duration is a guess: an unmeasured duration.</summary>
    public bool IsEstimated { get; internal set; }

    /// <summary>True when the duration comes from a play.</summary>
    public bool IsMeasured { get; }

    public double EndSeconds => StartSeconds + DurationSeconds;

    /// <summary>
    /// False for an action in a branch of a RandomChoice that the shown draws do not pick (ADR-0544): it is drawn dimmed, and
    /// counts neither in the duration nor as a time to snap to.
    /// </summary>
    public bool IsPicked { get; internal init; } = true;

    /// <summary>
    /// True for the item that stands for the action itself: every item except the "more laps" range of a Repeat. Only a
    /// primary item can be dragged in time (P5).
    /// </summary>
    public bool IsPrimary => Role != CutsceneTimelineItemRole.RepeatMoreLaps;

    internal CutsceneTimelineRowKind RowKind { get; init; }

    internal string? EntityKey { get; init; }
}

/// <summary>
/// A point of a <c>FollowPath</c> or a key of a track of an <c>AnimateTransform</c>, at its time in the cutscene (ADR-0638). Inside
/// a <c>Repeat</c> it is the one of the drawn lap.
/// </summary>
/// <param name="Key">The action, the kind and the index of the key.</param>
/// <param name="ActionStartSeconds">When its action starts in the cutscene.</param>
/// <param name="Seconds">When the key is reached in the cutscene.</param>
/// <param name="RowIndex">The row of the bar of its action in <see cref="CutsceneTimelineLayout.Rows"/>.</param>
/// <param name="IsPicked">False in a branch of a RandomChoice that the shown draws do not pick.</param>
public readonly record struct CutsceneTimelineKey(CutsceneMovementKey Key, double ActionStartSeconds, double Seconds, int RowIndex, bool IsPicked);

/// <summary>The rows and dated items of a cutscene, built by <see cref="CutsceneTimelineProjection"/>.</summary>
public sealed class CutsceneTimelineLayout
{
    private readonly IReadOnlyDictionary<CutsceneActionData, double>? _containerStarts;

    public static CutsceneTimelineLayout Empty { get; } = new([], [], 0, null, null);

    internal CutsceneTimelineLayout(
        IReadOnlyList<CutsceneTimelineRow> rows,
        IReadOnlyList<CutsceneTimelineItem> items,
        double durationSeconds,
        double? loopStartSeconds,
        double? loopEndSeconds,
        IReadOnlyDictionary<CutsceneActionData, double>? containerStarts = null,
        bool loopVaries = false,
        IReadOnlyList<CutsceneTimelineKey>? keys = null,
        double flowSeconds = 0)
    {
        FlowSeconds = flowSeconds;
        Keys = keys ?? [];
        LoopVaries = loopVaries;
        _containerStarts = containerStarts;
        Rows = rows;
        Items = items;
        DurationSeconds = durationSeconds;
        LoopStartSeconds = loopStartSeconds;
        LoopEndSeconds = loopEndSeconds;
    }

    public IReadOnlyList<CutsceneTimelineRow> Rows { get; }

    /// <summary>The items in drawing order: ranges, then bars, then markers.</summary>
    public IReadOnlyList<CutsceneTimelineItem> Items { get; }

    public double DurationSeconds { get; }

    /// <summary>
    /// How long the flow of the root action takes: when the play ends. An action that nothing waits for may be drawn past it.
    /// </summary>
    public double FlowSeconds { get; }

    /// <summary>The points and keys of the movement actions, in the order of the actions, of their kinds and of their indexes.</summary>
    public IReadOnlyList<CutsceneTimelineKey> Keys { get; }

    /// <summary>When the cutscene ends with an endless loop: where the drawn lap starts.</summary>
    public double? LoopStartSeconds { get; }

    /// <summary>When the cutscene ends with an endless loop: where the drawn lap ends.</summary>
    public double? LoopEndSeconds { get; }

    /// <summary>
    /// True when an endless loop, also one inside a Parallel, draws random branches or delays: its laps differ from the drawn one
    /// (ADR-0544).
    /// </summary>
    public bool LoopVaries { get; }

    /// <summary>
    /// The time at which a container (Sequence, Parallel, RandomChoice, Repeat or At), empty or not, starts in this layout. For a
    /// container inside a Repeat this is its start in the drawn lap. False for any other action, and for an action that is
    /// not in the layout.
    /// </summary>
    public bool TryGetContainerStart(CutsceneActionData container, out double startSeconds)
    {
        ArgumentNullException.ThrowIfNull(container);

        if (_containerStarts != null && _containerStarts.TryGetValue(container, out startSeconds))
        {
            return true;
        }

        startSeconds = 0;
        return false;
    }

    /// <summary>
    /// The playhead position for a play time. For an endless loop whose lap lasts, the time wraps onto the drawn lap
    /// (ADR-0137). When the laps of an endless loop differ, it stays at the end of what is drawn (ADR-0544). Otherwise it is
    /// the time itself.
    /// </summary>
    public double MapPlayTime(double seconds)
    {
        if (LoopVaries)
        {
            return Math.Min(seconds, DrawnEndSeconds);
        }

        if (LoopStartSeconds is not { } start || LoopEndSeconds is not { } end)
        {
            return seconds;
        }

        double lap = end - start;
        if (lap <= 0 || seconds <= start)
        {
            return seconds;
        }

        return start + ((seconds - start) % lap);
    }

    /// <summary>True when a play is in a lap that the timeline does not show, because each lap of an endless loop draws again.</summary>
    public bool IsPastDrawnLap(double seconds) => LoopVaries && seconds > DrawnEndSeconds;

    // Loops that run together have no common lap: the end of the whole drawing stands for it.
    private double DrawnEndSeconds => LoopEndSeconds ?? DurationSeconds;
}
