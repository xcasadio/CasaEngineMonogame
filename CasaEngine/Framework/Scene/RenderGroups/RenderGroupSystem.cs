using CasaEngine.Core.Logging;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.RenderGroups;

/// <summary>
/// The render groups of a world (ADR-0436): the entities a <see cref="RenderGroupComponent"/> puts in a named group, and the tints
/// their models are drawn with. Each source (an effect, a cutscene, the game) holds its own tint of a group by a handle; the tints
/// of a group apply in the order they were added, and removing one gives back exactly the picture of the others. Nothing is
/// saved nor written back on the models.
/// </summary>
/// <remarks>Without a tint, a draw only tests <see cref="HasTints"/>. Nothing is allocated once the pool of tints is warm.</remarks>
public sealed class RenderGroupSystem
{
    private readonly List<RenderGroupComponent> _markers = [];
    private readonly Dictionary<Entity, RenderGroupComponent> _markerByEntity = [];
    private readonly List<RenderGroupContribution> _tints = [];
    private readonly Stack<RenderGroupContribution> _pool = new();

    internal RenderGroupSystem()
    {
    }

    /// <summary>The active markers of the world, in registration order.</summary>
    public IReadOnlyList<RenderGroupComponent> Markers => _markers;

    /// <summary>True when a source tints a group of this world.</summary>
    public bool HasTints => _tints.Count > 0;

    /// <summary>
    /// True while an image that must not hold the tints of the moment is drawn: a capture by a camera of its own (ADR-0413). Whoever
    /// sets it gives back the value it had.
    /// </summary>
    internal bool AreTintsLeftOut { get; set; }

    /// <summary>
    /// Tints the models of <paramref name="group"/> until the handle is given to <see cref="RemoveTint"/> or the world is cleared.
    /// The new tint applies after those the group already has. The group needs no member yet.
    /// </summary>
    /// <param name="group">The name of the group, compared exactly.</param>
    /// <param name="color">The target of the modulation colour, a display colour; a component below 0 or not finite becomes 0.</param>
    /// <param name="amount">From 0 (no effect) to 1, clamped.</param>
    /// <param name="renderClock">
    /// The clock of the logic that sets the tint, when its entities are drawn interpolated (ADR-0350): the tint of a step is then
    /// drawn with the poses of that step. Null to draw the tint as soon as it is set.
    /// </param>
    /// <exception cref="ArgumentException"><paramref name="group"/> is null or empty.</exception>
    public RenderGroupTintHandle AddTint(string group, Vector3 color, float amount, RenderInterpolationClock renderClock = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(group);
        if (!_pool.TryPop(out RenderGroupContribution contribution))
        {
            contribution = new RenderGroupContribution { System = this };

            // Every tint has its place in the pool, so removing one allocates nothing.
            _pool.EnsureCapacity(_tints.Count + 1);
        }

        contribution.Take(group, RenderGroupTint.Sanitize(color, amount), renderClock);
        _tints.Add(contribution);
        return new RenderGroupTintHandle(contribution, contribution.Generation);
    }

    /// <summary>Changes a tint, which keeps its rank in the group. False, without effect, for a stale handle.</summary>
    public bool SetTint(RenderGroupTintHandle handle, Vector3 color, float amount)
    {
        if (!Holds(handle))
        {
            return false;
        }

        handle.Contribution.Tint = RenderGroupTint.Sanitize(color, amount);
        return true;
    }

    /// <summary>Removes a tint at once, the steps of its render clock included. False, without effect, for a stale handle.</summary>
    public bool RemoveTint(RenderGroupTintHandle handle)
    {
        if (!Holds(handle))
        {
            return false;
        }

        _tints.Remove(handle.Contribution);
        GiveBack(handle.Contribution);
        return true;
    }

    /// <summary>
    /// The tint the logic gives to <paramref name="group"/>, all its sources together; <see cref="RenderGroupTint.None"/> without one.
    /// </summary>
    public RenderGroupTint GetTint(string group) => ComposeTint(group, drawn: false);

    private RenderGroupTint ComposeTint(string group, bool drawn)
    {
        RenderGroupTint tint = RenderGroupTint.None;
        if (string.IsNullOrEmpty(group))
        {
            return tint;
        }

        for (int index = 0; index < _tints.Count; index++)
        {
            RenderGroupContribution contribution = _tints[index];
            if (string.Equals(contribution.Group, group, StringComparison.Ordinal))
            {
                tint = tint.Then(drawn ? contribution.Drawn : contribution.Tint);
            }
        }

        return tint;
    }

    /// <summary>
    /// The group the models of <paramref name="entity"/> belong to: the one named by the nearest active marker, on the entity then
    /// on its parents. Null without a marker, and with a nearest marker that names no group.
    /// </summary>
    public string GetGroup(Entity entity)
    {
        if (_markerByEntity.Count == 0)
        {
            return null;
        }

        for (Entity current = entity; current != null; current = current.Parent)
        {
            if (_markerByEntity.TryGetValue(current, out RenderGroupComponent marker))
            {
                return marker.Group.Length == 0 ? null : marker.Group;
            }
        }

        return null;
    }

    /// <summary>True when an active marker names <paramref name="group"/>.</summary>
    public bool HasMembers(string group)
    {
        if (string.IsNullOrEmpty(group))
        {
            return false;
        }

        for (int index = 0; index < _markers.Count; index++)
        {
            RenderGroupComponent marker = _markers[index];
            if (string.Equals(marker.Group, group, StringComparison.Ordinal)
                && ReferenceEquals(_markerByEntity.GetValueOrDefault(marker.Owner), marker))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The tint to draw the models of <paramref name="entity"/> with: inside the render scope of a clock, a tint on this clock is
    /// the one of the drawn step (ADR-0436 D5). None while <see cref="AreTintsLeftOut"/> is true.
    /// </summary>
    internal RenderGroupTint GetDrawnTint(Entity entity) => HasTints && !AreTintsLeftOut ? ComposeTint(GetGroup(entity), drawn: true) : RenderGroupTint.None;

    internal void Register(RenderGroupComponent marker)
    {
        if (_markers.Contains(marker))
        {
            return;
        }

        _markers.Add(marker);
        Entity owner = marker.Owner;
        if (!_markerByEntity.TryAdd(owner, marker))
        {
            Logs.WriteWarning($"Entity '{owner.Name}' has more than one {nameof(RenderGroupComponent)}; '{marker.Name}' is ignored (ADR-0436).");
        }
    }

    internal void Unregister(RenderGroupComponent marker)
    {
        if (!_markers.Remove(marker))
        {
            return;
        }

        Entity owner = marker.Owner;
        if (owner == null || !ReferenceEquals(_markerByEntity.GetValueOrDefault(owner), marker))
        {
            return;
        }

        _markerByEntity.Remove(owner);
        for (int index = 0; index < _markers.Count; index++)
        {
            if (ReferenceEquals(_markers[index].Owner, owner))
            {
                _markerByEntity.Add(owner, _markers[index]);
                break;
            }
        }
    }

    /// <summary>Removes every tint, when the world is cleared; the markers leave with their entities.</summary>
    internal void Clear()
    {
        for (int index = 0; index < _tints.Count; index++)
        {
            GiveBack(_tints[index]);
        }

        _tints.Clear();
    }

    private bool Holds(RenderGroupTintHandle handle) => handle.IsValid && ReferenceEquals(handle.Contribution.System, this);

    private void GiveBack(RenderGroupContribution contribution)
    {
        contribution.GiveBack();
        _pool.Push(contribution);
    }
}
