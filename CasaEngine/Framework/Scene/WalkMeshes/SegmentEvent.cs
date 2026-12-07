using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Scene.WalkMeshes;

/// <summary>
/// What a character did with a trigger segment during one step. The values are in the order the events of a segment are raised
/// by <see cref="SegmentTriggerSystem"/>.
/// </summary>
public enum SegmentEventKind
{
    /// <summary>The character touched the segment and went from one side of its line to the other.</summary>
    Crossed = 0,

    /// <summary>The character touches the segment and did not at the previous step.</summary>
    TouchBegin = 1,

    /// <summary>The character does not touch the segment any more (it moved away, or the segment became inactive or was removed).</summary>
    TouchEnd = 2,

    /// <summary>The character touches the segment at this step, including the step of <see cref="TouchBegin"/>.</summary>
    Touching = 3,

    /// <summary>The character touches the segment and its heading points toward it.</summary>
    Facing = 4,
}

/// <summary>An event of <see cref="SegmentTriggerSystem.EventRaised"/>. Passed by value: raising it allocates nothing.</summary>
public readonly struct SegmentEvent
{
    internal SegmentEvent(SegmentEventKind kind, SegmentTrigger segment, CharacterControllerComponent controller)
    {
        Kind = kind;
        Segment = segment;
        Controller = controller;
    }

    public SegmentEventKind Kind { get; }

    /// <summary>The segment. For a <see cref="SegmentEventKind.TouchEnd"/> caused by a removal, the segment that was removed.</summary>
    public SegmentTrigger Segment { get; }

    /// <summary>The controller of the character the event is about.</summary>
    public CharacterControllerComponent Controller { get; }

    /// <summary>The entity of <see cref="Controller"/>.</summary>
    public Entity Entity => Controller.Owner;
}
