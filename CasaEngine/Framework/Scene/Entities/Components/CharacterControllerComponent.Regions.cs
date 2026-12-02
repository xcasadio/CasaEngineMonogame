using CasaEngine.Framework.Scene.Regions;

namespace CasaEngine.Framework.Scene.Entities.Components;

public partial class CharacterControllerComponent
{
    /// <summary>
    /// Ground regions this character was in at the last evaluation, by increasing <see cref="GroundRegion.Order"/> (state of
    /// <see cref="GroundRegionSystem"/>, ADR-0255). Emptied, without any event, by a clone (it starts empty), by
    /// <see cref="RestoreStateSnapshot"/>, when <see cref="CharacterControllerSettings.RaisesRegionEvents"/> is false at an
    /// evaluation, and when the controller leaves the character motion system.
    /// </summary>
    internal List<GroundRegion> GroundRegionMemberships { get; } = new(4);

    /// <summary>Work list of <see cref="GroundRegionSystem"/>, swapped with <see cref="GroundRegionMemberships"/>.</summary>
    internal List<GroundRegion> GroundRegionMembershipsNext { get; } = new(4);
}
