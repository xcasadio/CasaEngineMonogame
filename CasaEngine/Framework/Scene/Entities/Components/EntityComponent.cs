using System.Collections;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.ExceptionServices;
using CasaEngine.Core.Logging;
using CasaEngine.Framework.Scripting.Coroutines;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

public interface IWorldSystemDrivenComponent
{
}

//Entity Components (class EntityComponent) are most useful for abstract behaviors such as movement, 
//inventory or attribute management, and other non-physical concepts.
//Entity Components do not have a transform, meaning they do not have any physical location or rotation in the world.
public abstract class EntityComponent : ObjectBase
{
    public Entity Owner { get; private set; }

    protected EntityComponent()
    {
        //Do nothing
    }

    /// <summary>Additive constructor for callers assigning a deterministic id (see <see cref="ObjectBase(Guid)"/>).</summary>
    protected EntityComponent(Guid id) : base(id)
    {
        //Do nothing
    }

    protected EntityComponent(EntityComponent other)
    {
        Owner = other.Owner;
    }

    protected override void InitializePrivate()
    {
        base.InitializePrivate();
    }

    /// <summary>
    /// Called by the world when this component's entity was translated by <paramref name="offset"/> as part of a group shift
    /// (<c>World.ShiftEntities</c>, ADR-0290): every transform of the group is translated already, the component translates
    /// what it keeps in world coordinates. Not called for an entity that did not move. Does nothing by default.
    /// </summary>
    internal virtual void OnEntityShifted(Microsoft.Xna.Framework.Vector3 offset)
    {
    }

    public virtual void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        //if initialized

        //register event in blueprint like tick or BeginPlay
    }

    /// <summary>
    /// Legacy notification, kept for the games that override it: the engine still calls it when the enabled flag of the
    /// entity changes, before <see cref="OnEnable"/> or <see cref="OnDisable"/>, on the root component, the scene
    /// components under it, the scene components of the entity's list and those of its child entities. It does not tell
    /// whether the component is active (it ignores the parents of a child entity and the state of the world).
    /// </summary>
    [Obsolete("Override OnEnable and OnDisable instead: the engine raises them when the component becomes active or inactive, whatever the cause (entity or parent enabled flag, entry, exit, sleeping world). See ADR-0257.")]
    public virtual void OnEnabledValueChange()
    {
        //Do nothing
    }

    /// <summary>
    /// True while the engine considers this component active in a world: attached to an entity that has finished
    /// entering a world, is not leaving it, whose world is not asleep and whose
    /// <see cref="Entity.IsEnabledInHierarchy"/> is true. Owned by the engine; a component never sets it. It is true
    /// inside <see cref="OnEnable"/> and false inside <see cref="OnDisable"/> (ADR-0255).
    /// </summary>
    public bool IsActiveInWorld { get; internal set; }

    /// <summary>
    /// Called by the engine when this component becomes active (see <see cref="IsActiveInWorld"/>), after
    /// <see cref="InitializeWithWorld"/>; the place to register with a system. Always paired with <see cref="OnDisable"/>:
    /// never two in a row. Raised for every component, scene component or not (ADR-0255, ADR-0257).
    /// </summary>
    protected virtual void OnEnable()
    {
    }

    /// <summary>
    /// Called by the engine when this component stops being active, before <see cref="Detach"/> when it leaves a world;
    /// the place to unregister from a system. Always paired with <see cref="OnEnable"/>: it is only called on a component
    /// that received <see cref="OnEnable"/> (ADR-0255, ADR-0257).
    /// </summary>
    protected virtual void OnDisable()
    {
    }

    // The only place that raises OnEnable and OnDisable, and that flips IsActiveInWorld: the flag is the memory of the
    // last callback sent, so the two strictly alternate whatever path asks (ADR-0255). The flag changes before the
    // callback, so the component reads the state it is told about. An activation is refused unless the owner is active,
    // which keeps a component that a callback detached or an entity deactivated meanwhile from being enabled.
    // tolerateFailures logs an exception of the callback instead of letting it go up (rollback of a failed entry).
    internal void SetActiveInWorld(bool active, bool tolerateFailures)
    {
        if (active == IsActiveInWorld)
        {
            return;
        }

        if (active && (Owner == null || !Owner.IsActiveInWorld))
        {
            return;
        }

        IsActiveInWorld = active;

        if (active)
        {
            // What the component reads in OnEnable; OnVisibilityChanged only tells about a change from here (ADR-0256).
            _visibleInHierarchy = Owner.IsVisibleInHierarchy;
        }

        if (!tolerateFailures)
        {
            RaiseActivityCallback(active);
            return;
        }

        try
        {
            RaiseActivityCallback(active);
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
        }
    }

    // The visible state this component last read (at activation) or was told about, while active. It is the memory of the
    // last OnVisibilityChanged, like IsActiveInWorld is for the pair: a callback that changes the visibility again cannot
    // make a component receive the same state twice or an older one after a newer one.
    private bool _visibleInHierarchy;

    /// <summary>
    /// Tells this active component that the visibility its entity inherits changed (ADR-0256): the only place that raises
    /// <see cref="OnVisibilityChanged"/>. It reads <see cref="Entity.IsVisibleInHierarchy"/> at the time of the call and
    /// raises nothing for an inactive component or when that state is the one the component already has.
    /// <paramref name="tolerateFailures"/> logs an exception of the callback instead of letting it go up.
    /// </summary>
    internal virtual void NotifyVisibilityChanged(bool tolerateFailures)
    {
        var owner = Owner;
        if (!IsActiveInWorld || owner == null || owner.IsVisibleInHierarchy == _visibleInHierarchy)
        {
            return;
        }

        var visible = owner.IsVisibleInHierarchy;
        _visibleInHierarchy = visible;

        if (!tolerateFailures)
        {
            OnVisibilityChanged(visible);
            return;
        }

        try
        {
            OnVisibilityChanged(visible);
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
        }
    }

    // A deactivation never stops half way (ADR-0257): the cascades keep going when a callback throws, and the first
    // exception is kept to go up once the cascade is complete (the entity toggles), the next ones are logged. The exits
    // pass tolerateFailures, which logs every exception in SetActiveInWorld and so never gets here with one.
    internal static void KeepFirstFailure(ref ExceptionDispatchInfo first, Exception exception)
    {
        if (first == null)
        {
            first = ExceptionDispatchInfo.Capture(exception);
            return;
        }

        Logs.WriteException(exception);
    }

    private void RaiseActivityCallback(bool active)
    {
        if (active)
        {
            OnEnable();
        }
        else
        {
            OnDisable();
        }
    }

    /// <summary>
    /// Activates or deactivates this component and what hangs under it: a scene component activates before its children
    /// and deactivates after them, in the reverse order (<see cref="SceneComponent"/> overrides it).
    /// </summary>
    internal virtual void SetActiveTree(bool active, bool tolerateFailures)
    {
        SetActiveInWorld(active, tolerateFailures);
    }

    // Marks the entry of this component into the world while its entity is entering, and refuses a second one: a
    // component attached during the cascade of Entity.InitializeWithWorld is entered when it is attached, and the cascade
    // reaches it again afterwards. Outside the entry window (a game that calls InitializeWithWorld again to rebuild, a
    // component attached to an entered entity) nothing is refused. Attach clears the mark: a component attached again is
    // a new entry.
    private long _worldEntryToken;

    internal void InitializeWithWorldOnce(CasaEngine.Framework.Scene.World.World world)
    {
        var owner = Owner;
        if (owner != null && owner.WorldPhase == EntityWorldPhase.Entering)
        {
            if (_worldEntryToken == owner.EntryToken)
            {
                return;
            }

            _worldEntryToken = owner.EntryToken;
        }

        InitializeWithWorld(world);
    }

    /// <summary>
    /// Called by the engine on an active component when the visibility inherited by its entity changes
    /// (<see cref="Entity.IsVisibleInHierarchy"/>). Visibility only affects rendering (ADR-0256). Never called on an
    /// inactive component, nor when the component becomes active (read <see cref="Entity.IsVisibleInHierarchy"/> in
    /// <see cref="OnEnable"/>), once per change of the inherited state. An entity tells its components in the order they
    /// are activated, and the parent entity before its children.
    /// </summary>
    protected virtual void OnVisibilityChanged(bool isVisibleInHierarchy)
    {
    }

    public abstract EntityComponent Clone();

    /// <summary>
    /// Clones the component and gives the clone the name of the original. Clone() overrides either go through
    /// a copy constructor, which names the clone "Object &lt;id&gt;", or build a new object; this keeps the name in both cases.
    /// The clone keeps the new id it received.
    /// </summary>
    internal EntityComponent CloneWithName()
    {
        var clone = Clone();
        clone.Name = Name;
        return clone;
    }

    public virtual void Attach(Entity actor)
    {
        Owner = actor;
        _worldEntryToken = 0;
    }

    public virtual void Detach()
    {
        Owner?.World?.RuntimeSystems.CoroutineManager.StopAllCoroutines(this);
        Owner = null;
    }

    protected CoroutineHandle StartCoroutine(IEnumerator routine)
    {
        return GetCoroutineManager().StartCoroutine(routine, this);
    }

    protected CoroutineHandle StartCoroutine(IEnumerator routine, string name)
    {
        return GetCoroutineManager().StartCoroutine(routine, this, name);
    }

    protected void StopCoroutine(CoroutineHandle handle)
    {
        Owner?.World?.RuntimeSystems.CoroutineManager.StopCoroutine(handle);
    }

    protected void StopAllCoroutines()
    {
        Owner?.World?.RuntimeSystems.CoroutineManager.StopAllCoroutines(this);
    }

    private CoroutineManager GetCoroutineManager()
    {
        var coroutineManager = Owner?.World?.RuntimeSystems.CoroutineManager;
        if (coroutineManager == null)
        {
            throw new InvalidOperationException($"Component '{Name}' is not attached to an Entity in a World.");
        }

        return coroutineManager;
    }

    public virtual void Update(float elapsedTime)
    {

    }

    public override void Load(JObject element)
    {
        base.Load(element);
    }

    public string DisplayName => GetType().GetCustomAttribute<DisplayNameAttribute>()?.DisplayName;
}