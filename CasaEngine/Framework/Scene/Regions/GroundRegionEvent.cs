using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;

namespace CasaEngine.Framework.Scene.Regions;

/// <summary>
/// What a character did with a ground region during one step. The values are in the order the events of a character are raised
/// by <see cref="GroundRegionSystem"/>: all the exits, then all the entries, then all the presences.
/// </summary>
public enum GroundRegionEventKind
{
    /// <summary>The character was in the region at the previous evaluation and is not now (it moved out, the region was made inactive, or removed).</summary>
    Exited = 0,

    /// <summary>The character is in the region and was not at the previous evaluation.</summary>
    Entered = 1,

    /// <summary>The character is in the region at this evaluation, including the one of <see cref="Entered"/>.</summary>
    Inside = 2,
}

/// <summary>An event of <see cref="GroundRegionSystem.EventRaised"/>. Passed by value: raising it allocates nothing.</summary>
public readonly struct GroundRegionEvent
{
    internal GroundRegionEvent(GroundRegionEventKind kind, GroundRegion region, CharacterControllerComponent controller)
    {
        Kind = kind;
        Region = region;
        Controller = controller;
    }

    public GroundRegionEventKind Kind { get; }

    /// <summary>The region. For an <see cref="GroundRegionEventKind.Exited"/> caused by a removal, the region that was removed.</summary>
    public GroundRegion Region { get; }

    /// <summary>The controller of the character the event is about.</summary>
    public CharacterControllerComponent Controller { get; }

    /// <summary>The entity of <see cref="Controller"/>.</summary>
    public Entity Entity => Controller.Owner;
}
