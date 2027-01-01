using System.Collections;
using System.ComponentModel;
using System.Runtime.ExceptionServices;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scripting;
using CasaEngine.Framework.Scripting.Coroutines;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;
using CasaEngine.Core.Logging;

namespace CasaEngine.Framework.Scene.Entities;

public sealed class EntityNameChangedEventArgs : EventArgs
{
    public EntityNameChangedEventArgs(string previousName, string newName)
    {
        PreviousName = previousName;
        NewName = newName;
    }

    public string PreviousName { get; }

    public string NewName { get; }
}

/// <summary>
/// Where an entity stands with a world (ADR-0255). The engine moves it; nothing else sets it. <c>Entering</c> starts when
/// <see cref="Entity.InitializeWithWorld"/> gives the entity its world and ends at the end of the entry path of the world;
/// <c>Leaving</c> starts at the beginning of every path out of a world and lasts until the entity enters again.
/// </summary>
internal enum EntityWorldPhase
{
    OutsideWorld,
    Entering,
    Entered,
    Leaving,
}

//Entity is the base class for an Object that can be placed or spawned in a level.
public class Entity : ObjectBase
{
    private static long s_entryTokenCounter;

    private bool _isEnabled = true;
    private bool _isVisible = true;
    private readonly List<EntityComponent> _components = [];
    private readonly List<EntityComponent> _componentsForUpdate = [];
    private readonly List<Entity> _children = [];
    private SceneComponent _rootComponent;
    public CasaEngine.Framework.Scene.World.World World { get; private set; }

    public bool IsInitialized { get; private set; }
    public Entity Parent
    {
        get => _parent;
        private set
        {
            _parent = value;
            _parentAttachment = null;
        }
    }

    private Entity _parent;
    private string _parentAttachmentName;
    private BoneAttachmentComponent _parentAttachment;

    /// <summary>
    /// The name of a <see cref="BoneAttachmentComponent"/> of the parent entity that places this entity instead of the root of
    /// the parent (ADR-0427); null or empty (the default) keeps the root of the parent. Resolved when the entity is initialized
    /// with its world, which fails when the parent has no bone attachment of that name. Read from <c>parent_attachment</c>.
    /// </summary>
    public string ParentAttachmentName
    {
        get => _parentAttachmentName;
        set
        {
            _parentAttachmentName = value;
            _parentAttachment = null;
        }
    }

    /// <summary>
    /// What places the components of this entity in the parent entity: the resolved parent attachment, otherwise the root of the
    /// parent, otherwise null.
    /// </summary>
    internal SceneComponent ParentSpaceComponent => (SceneComponent)_parentAttachment ?? _parent?.RootComponent;

    //The world whose entity list, or queue of entities to add, holds this entity. ADR-0076: an entity lives
    //either there or under a parent entity, never in both places.
    internal CasaEngine.Framework.Scene.World.World ListingWorld { get; set; }

    public IEnumerable<Entity> Children => _children;

    public IEnumerable<EntityComponent> Components => _components;

    internal IReadOnlyList<Entity> ChildList => _children;

    internal IReadOnlyList<EntityComponent> ComponentList => _components;

    /// <summary>
    /// The active camera occluder of this entity (ADR-0394), held by the camera occluder system while the marker is active;
    /// the meshes of the entity read it when they draw. Null when the entity has none.
    /// </summary>
    internal CameraOccluderComponent CameraOccluder { get; set; }

    /// <summary>
    /// The active parallax layer of this entity (ADR-0612), kept up to date by the component itself; the root sprite reads it
    /// when it draws. Null when the entity has none.
    /// </summary>
    internal ParallaxLayerComponent ParallaxLayer { get; set; }

    /// <summary>True for the entity of an element of a visual effect: an image an effect captures never shows one (ADR-0568).</summary>
    internal bool IsEffectElement { get; init; }

    public EntityPolicyState Policies { get; private set; } = new();

    public new string Name
    {
        get => base.Name;
        set
        {
            if (base.Name == value)
            {
                return;
            }

            var previousName = base.Name;
            base.Name = value;
            NameChanged?.Invoke(this, new EntityNameChangedEventArgs(previousName, value));
        }
    }

    public SceneComponent RootComponent
    {
        get => _rootComponent;
        set
        {
            // The root already in place is left alone: replacing it by itself would detach it without entering it
            // again (ADR-0250).
            if (ReferenceEquals(_rootComponent, value))
            {
                return;
            }

            if (_rootComponent != null)
            {
                // OnDisable before Detach (ADR-0255); a callback that throws is logged, the replacement goes on (ADR-0257).
                _rootComponent.SetActiveTree(false, true);
                _rootComponent.Detach();
                ComponentRemoved?.Invoke(this, _rootComponent);
            }

            _rootComponent = value;
            Policies.InvalidateConfiguredPolicySet();

            if (_rootComponent != null)
            {
                _rootComponent.Attach(this);
                EnterAttachedComponent(_rootComponent);
                ComponentAdded?.Invoke(this, _rootComponent);
            }
        }
    }

    public string GameplayProxyClassName { get; set; }
    public IGameplayProxy GameplayProxy { get; private set; }

    /// <summary>
    /// True once the proxy threw in its draw while its world was edited: it is not drawn again in editing. A new proxy, as the
    /// reload of the scripts makes, starts enabled (ADR-0516).
    /// </summary>
    internal bool IsGameplayProxyDrawDisabled { get; private set; }

    private ScriptDrawState _scriptDrawState;

    /// <summary>
    /// Sets the gameplay proxy of this entity from code, for an engine-owned script such as
    /// <see cref="CasaEngine.Framework.Scripting.ScriptArcBallCamera"/>: no name is looked up (ADR-0075).
    /// <see cref="GameplayProxyClassName"/> is set to the full name of the proxy type so that
    /// <see cref="Initialize"/> keeps this instance. Initializes the proxy at once when the entity is already initialized.
    /// </summary>
    public void SetGameplayProxy(IGameplayProxy proxy)
    {
        ArgumentNullException.ThrowIfNull(proxy);

        GameplayProxy = proxy;
        IsGameplayProxyDrawDisabled = false;
        GameplayProxyClassName = proxy.GetType().FullName;

        if (IsInitialized)
        {
            proxy.Initialize(this);
        }
    }

    //state loaded for the proxy, applied when the proxy is created; kept afterwards so
    //an entity saved before being initialized does not lose it
    internal JObject GameplayProxyState => _gameplayProxyState;
    private JObject _gameplayProxyState;

    /// <summary>The script class that saved <see cref="GameplayProxyState"/>. No other class is given that state (ADR-0543).</summary>
    internal string GameplayProxyStateClassName { get; private set; }

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            // Only a change is notified: a component that builds or releases a resource on this notification must
            // not do it again for a value it already has (ADR-0249).
            if (_isEnabled == value)
            {
                return;
            }

            ApplyEnabled(value, tolerateFailures: false);
        }
    }

    // The legacy notification first, then the inherited state and the OnEnable / OnDisable pair (ADR-0255). A toggle lets
    // an exception of a callback go up to the caller, after the deactivation went to its end; Destroy, which is a way
    // out of the world, tolerates them (ADR-0257).
    private void ApplyEnabled(bool value, bool tolerateFailures)
    {
        _isEnabled = value;
        //Logs.WriteTrace($"Entity {Name} is {(_isEnabled ? "enabled" : "disabled")}");

        if (!tolerateFailures)
        {
            OnEnabledValueChange();
            RefreshState();
            return;
        }

        try
        {
            OnEnabledValueChange();
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
        }

        RefreshState(tolerateFailures: true);
    }

    /// <summary>
    /// Whether this entity is drawn. A change updates <see cref="IsVisibleInHierarchy"/> of this entity and of its
    /// children (ADR-0255).
    /// </summary>
    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            if (_isVisible == value)
            {
                return;
            }

            _isVisible = value;
            RefreshState();
        }
    }

    /// <summary>
    /// True when this entity and all its parent entities are enabled. Cached in the entity and recalculated for the
    /// subtree on every change (flag, <see cref="AddChild"/>, <see cref="RemoveChild"/>), whatever the phase of the entity
    /// is: an entity outside any world reads <see cref="IsEnabled"/> when it has no parent (ADR-0255).
    /// </summary>
    public bool IsEnabledInHierarchy { get; internal set; } = true;

    /// <summary>
    /// True when this entity and all its parent entities are visible. Cached like <see cref="IsEnabledInHierarchy"/>.
    /// Only affects rendering (ADR-0256): <see cref="Draw"/> and the light collection read it, and a change is told to
    /// the active components through <c>OnVisibilityChanged</c>.
    /// </summary>
    public bool IsVisibleInHierarchy { get; internal set; } = true;

    /// <summary>
    /// The visibility in the hierarchy to draw (ADR-0378): for each entity of the chain whose root is drawn on a render clock
    /// whose scope is open, its visibility at the drawn step, captured with its root; for the others, <see cref="IsVisible"/>.
    /// Without any such entity in the chain, <see cref="IsVisibleInHierarchy"/>. Read by the draw paths only: the logic and the
    /// notifications (<c>OnVisibilityChanged</c>) keep <see cref="IsVisibleInHierarchy"/>. Allocates nothing, and reads only
    /// <see cref="IsVisibleInHierarchy"/> while no render scope is open.
    /// </summary>
    internal bool IsDrawnVisibleInHierarchy
    {
        get
        {
            if (!RenderInterpolationClock.IsAnyRenderScopeOpen)
            {
                // No scope open: no root of the chain gives a drawn visibility, so the walk below would return this.
                return IsVisibleInHierarchy;
            }

            bool drawnFound = false;
            bool visible = true;
            for (Entity entity = this; entity != null; entity = entity.Parent)
            {
                if (entity.RootComponent != null && entity.RootComponent.TryGetDrawnVisibility(out bool drawn))
                {
                    drawnFound = true;
                    visible &= drawn;
                }
                else
                {
                    visible &= entity._isVisible;
                }
            }

            return drawnFound ? visible : IsVisibleInHierarchy;
        }
    }

    /// <summary>True when the render group of this entity is hidden at the drawn step (ADR-0463). Its children follow their own group.</summary>
    internal bool IsGroupDrawnHidden => World?.RuntimeSystems.RenderGroups.IsDrawnHidden(this) ?? false;

    /// <summary>
    /// True when what this entity draws is drawn: it is visible in the hierarchy (<see cref="IsDrawnVisibleInHierarchy"/>) and its
    /// render group is not hidden (ADR-0463). Read by the draw paths only.
    /// </summary>
    internal bool IsDrawnVisible => IsDrawnVisibleInHierarchy && !IsGroupDrawnHidden;

    /// <summary>
    /// True when this entity has finished entering a world, is not leaving it, its world is not asleep and
    /// <see cref="IsEnabledInHierarchy"/> is true (ADR-0255). Held by the engine: the components of an active entity
    /// are active (<see cref="EntityComponent.IsActiveInWorld"/>). An entity initialized with a world but never entered
    /// through an entry path of the engine is never active.
    /// </summary>
    public bool IsActiveInWorld { get; internal set; }

    /// <summary>Where this entity stands with a world (ADR-0255, K2).</summary>
    internal EntityWorldPhase WorldPhase { get; private set; }

    /// <summary>
    /// How many times this entity started to leave a world, by itself or with its parent. Whoever follows an entity and only
    /// looks at it now and then keeps the value and compares it: an entity that left and came back in between is told apart
    /// from one that stayed. <see cref="EntryToken"/> cannot tell: it also changes when a game rebuilds an entity in place.
    /// </summary>
    internal int WorldExitCount { get; private set; }

    /// <summary>
    /// True from the <c>OnBeginPlay</c> of this entity's proxy until its <c>OnEndPlay</c> (ADR-0258). It is raised when the
    /// entity becomes active in a world whose game has begun, and lowered when the end of play is sent, so a deactivation
    /// keeps it and an entity that is activated again after its end begins again. Held whether or not a proxy exists.
    /// </summary>
    internal bool HasBegunPlay { get; private set; }

    /// <summary>
    /// Identifies the current entry of this entity into a world: a new value each time
    /// <see cref="InitializeWithWorld"/> runs. A component stamps itself with it while the entity is entering, so a
    /// component attached during the cascade of <see cref="InitializeWithWorld"/> is initialized with the world once.
    /// </summary>
    internal long EntryToken { get; private set; }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public EntityPolicySourceMode PolicySourceMode
    {
        get => Policies.PolicySourceMode;
        set => Policies.PolicySourceMode = value;
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public Mobility Mobility
    {
        get => Policies.Mobility;
        set => Policies.Mobility = value;
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public TickPolicy TickPolicy
    {
        get => Policies.TickPolicy;
        set => Policies.TickPolicy = value;
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public SpatialPolicy SpatialPolicy
    {
        get => Policies.SpatialPolicy;
        set => Policies.SpatialPolicy = value;
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public RenderDynamicPolicy RenderDynamicPolicy
    {
        get => Policies.RenderDynamicPolicy;
        set => Policies.RenderDynamicPolicy = value;
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    [Browsable(false)]
    [Obsolete("Use PolicySourceMode and TickPolicy instead of UpdatesEnabled.")]
    public bool UpdatesEnabled
    {
        get => EntityPolicyResolver.ResolveRuntimePolicies(this).ShouldUpdateThisFrame;
        set => Policies.SetLegacyUpdatesEnabledOverride(value);
    }

    public bool ToBeRemoved { get; private set; }

    public Entity()
    {
    }

    /// <summary>Additive constructor for callers assigning a deterministic id (see <see cref="ObjectBase(Guid)"/>).</summary>
    public Entity(Guid id) : base(id)
    {
    }

    public Entity(Entity entity) : base(entity)
    {
        World = entity.World;
        _isEnabled = entity._isEnabled;
        _isVisible = entity._isVisible;
        Policies = entity.Policies.Clone();
        Parent = entity.Parent;
        _parentAttachmentName = entity._parentAttachmentName;
        // The copy is outside any world: only the inherited flags are given, nothing is notified (ADR-0255).
        IsEnabledInHierarchy = _isEnabled && (Parent == null || Parent.IsEnabledInHierarchy);
        IsVisibleInHierarchy = _isVisible && (Parent == null || Parent.IsVisibleInHierarchy);
        RootComponent = entity.RootComponent?.CloneWithName() as SceneComponent;
        GameplayProxyClassName = entity.GameplayProxyClassName;
        GameplayProxy = entity.GameplayProxy?.Clone();
        _gameplayProxyState = entity._gameplayProxyState;
        GameplayProxyStateClassName = entity.GameplayProxyStateClassName;

        foreach (var component in entity._components)
        {
            AddComponent(component.CloneWithName());
        }

        foreach (var child in entity._children)
        {
            AddChild(child.Clone());
        }
    }

    public virtual Entity Clone()
    {
        return new Entity(this);
    }

    protected override void InitializePrivate()
    {
        base.InitializePrivate();

        RootComponent?.Initialize();

        for (int i = 0; i < _components.Count; i++)
        {
            _components[i].Initialize();
        }

        for (int i = 0; i < _children.Count; i++)
        {
            _children[i].Initialize();
        }

        //a proxy cloned or already carrying state must survive; recreate only when missing
        //or when the class name no longer matches (editor changed the script class). The name is a full name
        //(namespace included), compared as written; a name that does not resolve throws
        //ScriptTypeResolutionException, except in the editor preview, where the entity keeps no proxy (ADR-0075).
        if (!string.IsNullOrWhiteSpace(GameplayProxyClassName)
            && (GameplayProxy == null
                || !string.Equals(GameplayProxy.GetType().FullName, GameplayProxyClassName, StringComparison.Ordinal)))
        {
            GameplayProxy = ElementFactory.CreateScriptObject<GameplayProxy>(GameplayProxyClassName, "script_class_name", this);
            IsGameplayProxyDrawDisabled = false;

            if (GameplayProxy != null && _gameplayProxyState != null
                && string.Equals(GameplayProxyStateClassName, GameplayProxyClassName, StringComparison.Ordinal))
            {
                // A copy: the copies of this entity and the next save use the loaded state as it is (ADR-0543).
                GameplayProxy.Load((JObject)_gameplayProxyState.DeepClone());
            }
        }

        GameplayProxy?.Initialize(this);

        IsInitialized = true;
    }

    public void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        World = world;

        // The entity is entering from now until the end of the entry path of the world. An entity that has entered
        // stays so when a game calls this again to rebuild it (ADR-0255).
        if (WorldPhase != EntityWorldPhase.Entered)
        {
            WorldPhase = EntityWorldPhase.Entering;
        }

        EntryToken = Interlocked.Increment(ref s_entryTokenCounter);

        // Before the components, which read their world matrices when they enter.
        ResolveParentAttachment();

        RootComponent?.InitializeWithWorldOnce(world);

        for (int i = 0; i < _components.Count; i++)
        {
            _components[i].InitializeWithWorldOnce(world);
        }

        for (int i = 0; i < _children.Count; i++)
        {
            _children[i].InitializeWithWorld(world);
        }

        GameplayProxy?.InitializeWithWorld(world);
    }

    /// <summary>
    /// Finds the bone attachment named <see cref="ParentAttachmentName"/> in the parent entity (its root component tree, then its
    /// other components and their trees), ADR-0427. Throws when the name is set and nothing matches.
    /// </summary>
    private void ResolveParentAttachment()
    {
        _parentAttachment = null;
        if (string.IsNullOrEmpty(_parentAttachmentName))
        {
            return;
        }

        if (_parent == null)
        {
            throw new InvalidOperationException(
                $"Entity '{Name}' names the parent attachment '{_parentAttachmentName}' but has no parent entity.");
        }

        var found = FindBoneAttachment(_parent.RootComponent, _parentAttachmentName);
        for (int i = 0; found == null && i < _parent._components.Count; i++)
        {
            found = FindBoneAttachment(_parent._components[i] as SceneComponent, _parentAttachmentName);
        }

        _parentAttachment = found ?? throw new InvalidOperationException(
            $"Entity '{Name}': parent entity '{_parent.Name}' has no bone attachment component named '{_parentAttachmentName}'.");
    }

    private static BoneAttachmentComponent FindBoneAttachment(SceneComponent component, string name)
    {
        if (component == null)
        {
            return null;
        }

        if (component is BoneAttachmentComponent attachment && string.Equals(attachment.Name, name, StringComparison.Ordinal))
        {
            return attachment;
        }

        for (int i = 0; i < component.Children.Count; i++)
        {
            var found = FindBoneAttachment(component.Children[i], name);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    // ---- The state machine of ADR-0255 ----
    //
    // Three things hold the state of an entity: its phase (WorldPhase), the two inherited flags (IsEnabledInHierarchy,
    // IsVisibleInHierarchy) and IsActiveInWorld, which is the result: phase Entered, enabled in the hierarchy and a world
    // that is not asleep. A component is active when its entity is, and flips through
    // EntityComponent.SetActiveInWorld, the only place that calls OnEnable and OnDisable.
    //
    // Everything that can change the state goes through RefreshState (flags, parent, phase) and the two phase entry points
    // CompleteEntry and BeginLeaving. Seams for the next tasks:
    //   B3 (done): Entity.Update and Entity.Draw (and World.Update) read IsActiveInWorld; the coroutine manager and
    //       WorldLightCollector read it too.
    //   B4 (done): RefreshState tells the active components of an entity that stays active when its inherited visibility
    //       changes (NotifyVisibilityChanged, ADR-0256).
    //   B6 (done, ADR-0258): the begin of play is raised by the activation transition in RefreshState, after the OnEnable of
    //       the components and before the children; the end of play by Destroy and by BeginLeaving, before the OnDisable
    //       cascade, children before their parent. HasBegunPlay is the state between the two.
    //   B7 (done, ADR-0259): ShouldBeActive reads the sleeping state of the world; World.Sleep and World.Wake call
    //       RefreshState on each root entity. Sleeping is not an exit: no end of play, no Detach, no change of flag.

    /// <summary>
    /// Ends the entry of this entity and of its children: they are entered, and the entity becomes active when it is
    /// enabled in the hierarchy, which raises <c>OnEnable</c> on its components, the parent before its children. Called by
    /// the entry paths of the world once the entity is in the world, after the notification of <c>EntityAdded</c>.
    /// </summary>
    internal void CompleteEntry()
    {
        SetPhaseRecursive(EntityWorldPhase.Entered);
        RefreshState();
    }

    /// <summary>
    /// Starts the exit of this entity and of its children: the phase is leaving, and an active entity stops being so,
    /// which raises <c>OnDisable</c> on its components, the children before their parent. Called first by every path out
    /// of a world, before the components are detached. A callback that throws is logged and the exit goes to its end, so
    /// every other component gets its <c>OnDisable</c> and is detached after (ADR-0257).
    /// </summary>
    internal void BeginLeaving()
    {
        // An entity that leaves without being destroyed gets the end of play here, before the OnDisable cascade of the
        // components that are still active; one that Destroy already ended gets nothing (ADR-0258).
        EndPlayTree();
        SetPhaseRecursive(EntityWorldPhase.Leaving);
        RefreshState(tolerateFailures: true);
    }

    // ---- Begin and end of play (ADR-0258) ----

    // Sends OnBeginPlay to the proxy once, when this entity is active in a world whose game has begun. The state is raised
    // before the call, so the end of play is paired with it even when the callback throws. A caller that tolerates failures
    // (an exit path) logs the exception; the others let it go up.
    private void BeginPlayWhenDue(bool tolerateFailures)
    {
        var world = World;
        if (HasBegunPlay || !IsActiveInWorld || world == null || !world.HasBegunPlay)
        {
            return;
        }

        HasBegunPlay = true;

        if (GameplayProxy == null)
        {
            return;
        }

        if (!tolerateFailures)
        {
            GameplayProxy.OnBeginPlay(world);
            return;
        }

        try
        {
            GameplayProxy.OnBeginPlay(world);
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
        }
    }

    /// <summary>
    /// Sends <c>OnBeginPlay</c> to this entity and to its children, parent first, for the active ones that have not begun:
    /// what <c>World.BeginPlay</c> does for the entities that are active when the game begins. An inactive entity is left
    /// out with its children (they are inactive too); it begins at its first activation. Every entity is tried, then the
    /// first exception goes up.
    /// </summary>
    internal void BeginPlayActiveTree()
    {
        if (!IsActiveInWorld)
        {
            return;
        }

        ExceptionDispatchInfo failure = null;

        try
        {
            BeginPlayWhenDue(false);
        }
        catch (Exception exception)
        {
            EntityComponent.KeepFirstFailure(ref failure, exception);
        }

        for (var i = 0; i < _children.Count; i++)
        {
            try
            {
                _children[i].BeginPlayActiveTree();
            }
            catch (Exception exception)
            {
                EntityComponent.KeepFirstFailure(ref failure, exception);
            }
        }

        failure?.Throw();
    }

    /// <summary>
    /// Sends <c>OnEndPlay</c> to the entities of this tree that have begun, children before their parent, the last child
    /// first (the order of the <c>OnDisable</c> cascade), and lowers their state. Raised by <see cref="Destroy"/> and
    /// <see cref="BeginLeaving"/>, so once per begun play on every path out of a world. An exit never fails because of a
    /// callback: an exception is logged and the others are sent.
    /// </summary>
    internal void EndPlayTree()
    {
        for (var i = _children.Count - 1; i >= 0; i--)
        {
            if (i < _children.Count)
            {
                _children[i].EndPlayTree();
            }
        }

        if (!HasBegunPlay)
        {
            return;
        }

        HasBegunPlay = false;

        try
        {
            GameplayProxy?.OnEndPlay(World);
        }
        catch (Exception exception)
        {
            Logs.WriteException(exception);
        }
    }

    private void SetPhaseRecursive(EntityWorldPhase phase)
    {
        WorldPhase = phase;
        if (phase == EntityWorldPhase.Leaving)
        {
            WorldExitCount++;
        }

        for (int i = 0; i < _children.Count; i++)
        {
            _children[i].SetPhaseRecursive(phase);
        }
    }

    private bool ShouldBeActive()
    {
        // A world that sleeps has no active entity (ADR-0259); an entity of the phase Entered always has its world.
        return WorldPhase == EntityWorldPhase.Entered && IsEnabledInHierarchy && World is not { IsAsleep: true };
    }

    /// <summary>
    /// Brings the inherited flags and the activity of this entity up to date with its own flags, its parent and its
    /// phase, then does the same for its children. Nothing happens, and the children are not visited, when nothing changed.
    /// An entity that becomes active is marked first, then its components, then its children get <c>OnEnable</c> (parent
    /// first); an entity that stops being active is marked first, then its children and then its own components get
    /// <c>OnDisable</c> (children first). Allocates nothing; one visit per entity of the subtree that changed.
    /// </summary>
    internal void RefreshState(bool tolerateFailures = false)
    {
        var parent = Parent;
        var enabled = _isEnabled && (parent == null || parent.IsEnabledInHierarchy);
        var visible = _isVisible && (parent == null || parent.IsVisibleInHierarchy);
        var visibleChanged = visible != IsVisibleInHierarchy;
        var inheritedChanged = enabled != IsEnabledInHierarchy || visibleChanged;

        IsEnabledInHierarchy = enabled;
        IsVisibleInHierarchy = visible;

        var shouldBeActive = ShouldBeActive();
        if (shouldBeActive == IsActiveInWorld)
        {
            if (!inheritedChanged)
            {
                return;
            }

            // An entity that stays active tells its active components that its inherited visibility changed, parent entity
            // before its children (ADR-0256). An entity that is not active tells nothing: its components get no callback
            // and read IsVisibleInHierarchy in OnEnable. An exception of a handler goes up, as for OnEnable; the children
            // are refreshed first all the same, so their cached flags are right whatever a handler does.
            if (visibleChanged && shouldBeActive)
            {
                try
                {
                    NotifyVisibilityChanged(tolerateFailures);
                }
                finally
                {
                    RefreshChildren(false, tolerateFailures);
                }

                return;
            }

            RefreshChildren(false, tolerateFailures);
            return;
        }

        if (shouldBeActive)
        {
            IsActiveInWorld = true;
            SetComponentsActive(true, tolerateFailures);

            // OnBeginPlay of the proxy, after the OnEnable of the components and before the children (ADR-0258). An
            // exception goes up like one of OnEnable; the children are refreshed first all the same.
            try
            {
                BeginPlayWhenDue(tolerateFailures);
            }
            finally
            {
                RefreshChildren(false, tolerateFailures);
            }
        }
        else
        {
            IsActiveInWorld = false;

            // A callback that throws does not stop the deactivation: the children and the components that remain get
            // theirs, and the first exception goes up at the end, for a toggle (ADR-0257).
            ExceptionDispatchInfo failure = null;

            try
            {
                RefreshChildren(true, tolerateFailures);
            }
            catch (Exception exception)
            {
                EntityComponent.KeepFirstFailure(ref failure, exception);
            }

            try
            {
                SetComponentsActive(false, tolerateFailures);
            }
            catch (Exception exception)
            {
                EntityComponent.KeepFirstFailure(ref failure, exception);
            }

            failure?.Throw();
        }
    }

    // The root component and its scene components, then the components of the list, in the order of the activation. The
    // loop reads the count again: a callback may add or remove a component.
    private void NotifyVisibilityChanged(bool tolerateFailures)
    {
        _rootComponent?.NotifyVisibilityChanged(tolerateFailures);

        for (int i = 0; i < _components.Count; i++)
        {
            _components[i].NotifyVisibilityChanged(tolerateFailures);
        }
    }

    // The loops read the counts again: a callback may add or remove an entity or a component.
    private void RefreshChildren(bool reverse, bool tolerateFailures)
    {
        if (!reverse)
        {
            for (int i = 0; i < _children.Count; i++)
            {
                _children[i].RefreshState(tolerateFailures);
            }

            return;
        }

        ExceptionDispatchInfo failure = null;

        for (int i = _children.Count - 1; i >= 0; i--)
        {
            if (i < _children.Count)
            {
                try
                {
                    _children[i].RefreshState(tolerateFailures);
                }
                catch (Exception exception)
                {
                    EntityComponent.KeepFirstFailure(ref failure, exception);
                }
            }
        }

        failure?.Throw();
    }

    // Activation: the root and its scene components, then the components of the list, in order. Deactivation: the exact
    // reverse.
    private void SetComponentsActive(bool active, bool tolerateFailures)
    {
        if (active)
        {
            _rootComponent?.SetActiveTree(true, tolerateFailures);

            for (int i = 0; i < _components.Count && IsActiveInWorld; i++)
            {
                _components[i].SetActiveTree(true, tolerateFailures);
            }

            return;
        }

        ExceptionDispatchInfo failure = null;

        for (int i = _components.Count - 1; i >= 0; i--)
        {
            if (i < _components.Count)
            {
                try
                {
                    _components[i].SetActiveTree(false, tolerateFailures);
                }
                catch (Exception exception)
                {
                    EntityComponent.KeepFirstFailure(ref failure, exception);
                }
            }
        }

        try
        {
            _rootComponent?.SetActiveTree(false, tolerateFailures);
        }
        catch (Exception exception)
        {
            EntityComponent.KeepFirstFailure(ref failure, exception);
        }

        failure?.Throw();
    }

    /// <summary>
    /// Attaches again every component of this entity's tree that has no owner: the root component (the cascade
    /// reaches the scene components under it), the components of the list, and those of the child entities.
    /// A component loses its owner when the entity leaves a world (<c>Detach</c>, ADR-0037 and ADR-0248); the world
    /// calls this when the same objects come back, before <see cref="InitializeWithWorld"/>. A component that
    /// still has an owner is left alone, so an entity entering a world for the first time is not changed.
    /// </summary>
    internal void AttachDetachedComponents()
    {
        if (_rootComponent != null && _rootComponent.Owner == null)
        {
            _rootComponent.Attach(this);
        }

        for (int i = 0; i < _components.Count; i++)
        {
            if (_components[i].Owner == null)
            {
                _components[i].Attach(this);
            }
        }

        for (int i = 0; i < _children.Count; i++)
        {
            _children[i].AttachDetachedComponents();
        }
    }

    // The legacy notification (EntityComponent.OnEnabledValueChange, obsolete since ADR-0257), kept for the games that
    // override it: the engine's components no longer do. It goes parent scene component first, then its children, as the
    // override of SceneComponent used to forward it; the warning of the obsolete member is suppressed here, the only
    // place that calls it.
    private void OnEnabledValueChange()
    {
#pragma warning disable CS0618
        // Only the components attached to this entity are told: a detached component (the entity left a world)
        // reads Owner in its handler, and one still owned by another entity (a clone being built) is not ours yet.
        if (RootComponent != null && RootComponent.Owner == this)
        {
            NotifyEnabledValueChange(RootComponent);
        }

        for (int i = 0; i < _components.Count; i++)
        {
            if (_components[i] is SceneComponent sceneComponent && sceneComponent.Owner == this)
            {
                NotifyEnabledValueChange(sceneComponent);
            }
        }
#pragma warning restore CS0618

        for (int i = 0; i < _children.Count; i++)
        {
            _children[i].OnEnabledValueChange();
        }
    }

#pragma warning disable CS0618
    private static void NotifyEnabledValueChange(SceneComponent component)
    {
        component.OnEnabledValueChange();

        for (int i = 0; i < component.Children.Count; i++)
        {
            NotifyEnabledValueChange(component.Children[i]);
        }
    }
#pragma warning restore CS0618

    public void AddChild(Entity actor)
    {
        if (actor.ListingWorld != null)
        {
            throw new InvalidOperationException(
                $"Entity '{actor.Name}' is in the entity list of world '{actor.ListingWorld.Name}', so it cannot also be a child of '{Name}': " +
                "an entity lives either in a world's entity list or under a parent entity. Create the child without adding it to a world " +
                "(no World.SpawnEntity or World.AddEntity), then call AddChild: the world initializes a child added to one of its entities.");
        }

        _children.Add(actor);
        actor.Parent = this;

        // The inherited flags follow the new parent. The child is outside the world (or leaving it) until the world
        // handles ChildAdded, so this notifies nothing: the entry of the child does (ADR-0255, K3).
        actor.RefreshState();
        ChildAdded?.Invoke(this, actor);
        MarkChildEntitiesChanged();
    }

    /// <summary>
    /// Moves a child to <paramref name="index"/> among the children (an index past the end means the end): the editor gives an
    /// entity its place back when it undoes a deletion. Nobody is told: the child neither leaves nor enters.
    /// </summary>
    internal void MoveChild(Entity child, int index)
    {
        if (index >= 0 && _children.Remove(child))
        {
            _children.Insert(Math.Min(index, _children.Count), child);
        }
    }

    public void RemoveChild(Entity actor)
    {
        _children.Remove(actor);
        actor.Parent = null;

        try
        {
            // A child of the world leaves it here (ChildRemoved): its components get OnDisable from that exit.
            ChildRemoved?.Invoke(this, actor);
        }
        finally
        {
            // Only then do the inherited flags follow the loss of the parent: once the exit has begun, the change
            // notifies nothing, so a child of a disabled parent gets no OnEnable / OnDisable pair (ADR-0255, K3).
            actor.RefreshState();
            MarkChildEntitiesChanged();
        }
    }

    /// <summary>
    /// Takes back an <see cref="AddChild"/> whose <see cref="ChildAdded"/> handling failed (ADR-0251): the child leaves
    /// the children and its <see cref="Parent"/> is cleared, without raising <see cref="ChildRemoved"/>, since the
    /// world has already put the child's tree back as it was.
    /// </summary>
    internal void UndoAddChild(Entity actor)
    {
        _children.Remove(actor);
        actor.Parent = null;
        actor.RefreshState();
        MarkChildEntitiesChanged();
    }

    public void AddComponent(EntityComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);

        _components.Add(component);
        _componentsForUpdate.Add(component);
        component.Attach(this);
        EnterAttachedComponent(component);

        Policies.InvalidateConfiguredPolicySet();
        ComponentAdded?.Invoke(this, component);
    }

    /// <summary>
    /// Enters a component the engine has just attached to this entity (list, root, or child scene component): once the
    /// entity is initialized it initializes the component and, while the entity is entering or entered (the phases of
    /// ADR-0255), initializes it with the world. An entity that has not been entered, or is leaving, gives no world: a
    /// component attached then is not initialized with an old world (this replaces the <c>World != null</c> test of
    /// ADR-0250). Once the entity is active the component is activated right after, so it gets <c>OnEnable</c>; during
    /// the entry the end-of-entry pass raises it. An entity that is not initialized yet enters its components itself,
    /// through <see cref="Initialize"/> then <see cref="InitializeWithWorld"/>, so a clone, which carries
    /// <see cref="World"/> without being initialized, enters nothing here (ADR-0250).
    /// </summary>
    internal void EnterAttachedComponent(EntityComponent component)
    {
        if (!IsInitialized)
        {
            return;
        }

        component.Initialize();

        if (WorldPhase != EntityWorldPhase.Entering && WorldPhase != EntityWorldPhase.Entered)
        {
            return;
        }

        component.InitializeWithWorldOnce(World);
        ActivateEnteredComponent(component);
    }

    /// <summary>
    /// Raises <c>OnEnable</c> on a component of this entity that has just been initialized with the world, when the
    /// entity is active. Nothing while the entity is entering (the end-of-entry pass does) or inactive (its activation
    /// does).
    /// </summary>
    internal void ActivateEnteredComponent(EntityComponent component)
    {
        if (WorldPhase == EntityWorldPhase.Entered && IsActiveInWorld)
        {
            component.SetActiveTree(true, false);
        }
    }

    public void RemoveComponent(EntityComponent component)
    {
        _components.Remove(component);
        _componentsForUpdate.Remove(component);
        // OnDisable before Detach (ADR-0255); a callback that throws is logged, the removal goes to its end (ADR-0257).
        component.SetActiveTree(false, true);
        component.Detach();
        Policies.InvalidateConfiguredPolicySet();
        ComponentRemoved?.Invoke(this, component);
    }

    public T GetRequiredComponent<T>() where T : class
    {
        T component = GetComponent<T>();
        if (component == null)
        {
            throw new InvalidOperationException($"Component {typeof(T).Name} is missing on {Name}.");
        }

        return component;
    }

    public T GetComponent<T>() where T : class
    {
        static T FindSceneComponentRecursive(SceneComponent sceneComponent)
        {
            if (sceneComponent == null)
            {
                return null;
            }

            if (sceneComponent is T component)
            {
                return component;
            }

            for (int index = 0; index < sceneComponent.Children.Count; index++)
            {
                T childComponent = FindSceneComponentRecursive(sceneComponent.Children[index]);
                if (childComponent != null)
                {
                    return childComponent;
                }
            }

            return null;
        }

        T rootComponent = FindSceneComponentRecursive(RootComponent);
        if (rootComponent != null)
        {
            return rootComponent;
        }

        for (int i = 0; i < _components.Count; i++)
        {
            if (_components[i] is T component)
            {
                return component;
            }
        }

        return null;
    }

    /// <summary>
    /// The bounds the world tests to decide whether it draws this entity: its root component and its entity components,
    /// extended by their descendants that draw (ADR-0152). Physics components and what hangs under them are left out:
    /// they live in the physical world, not in render space.
    /// <para/>
    /// An entity component that has a place in render space, a walk mesh for instance (<see cref="IEntityExtentSource"/>), adds
    /// its extent (ADR-0274). When nothing of the entity draws (<see cref="SceneComponent.DrawsContent"/>), the bounds are that
    /// extent alone: the small box of a root that marks a place is not counted, since it would stretch the bounds to a point
    /// where the entity has nothing. An entity with no extent keeps the small box of its components, each centered on its own
    /// position, and an entity with no component at all has an empty box at the origin.
    /// </summary>
    public BoundingBox GetBoundingBox() => GetBoundingBox(out _);

    /// <summary>
    /// <see cref="GetBoundingBox()"/>, with <paramref name="hasUnusableBounds"/> set when one of the boxes it counts has no
    /// usable place (<see cref="IsUnusableBounds"/>): the world then keeps the entity out of its spatial index and draws it in
    /// every view (ADR-0573). Each box is checked, since the union drops a box it cannot compare.
    /// </summary>
    internal BoundingBox GetBoundingBox(out bool hasUnusableBounds)
    {
        hasUnusableBounds = false;
        bool hasExtent = TryGetEntityExtent(out BoundingBox extent, ref hasUnusableBounds);
        if (hasExtent && !HasDrawnContent())
        {
            return extent;
        }

        var boundingBox = BoundingBoxHelper.Create();
        if (RootComponent != null)
        {
            boundingBox = RootComponent.BoundingBox;
            hasUnusableBounds |= IsUnusableBounds(boundingBox);
            RootComponent.ExpandByDrawableDescendants(ref boundingBox, ref hasUnusableBounds);
        }

        for (int i = 0; i < _components.Count; i++)
        {
            if (_components[i] is SceneComponent sceneComponent)
            {
                BoundingBox componentBounds = sceneComponent.BoundingBox;
                hasUnusableBounds |= IsUnusableBounds(componentBounds);
                boundingBox.ExpandBy(componentBounds);
                sceneComponent.ExpandByDrawableDescendants(ref boundingBox, ref hasUnusableBounds);
            }
        }

        if (hasExtent)
        {
            boundingBox.ExpandBy(extent);
        }

        return boundingBox.Valid() ? boundingBox : new BoundingBox();
    }

    /// <summary>
    /// The bounds that decide whether this root entity is drawn: <see cref="GetBoundingBox()"/> and the bounds of its child
    /// entities at any depth (ADR-0575). A child that draws nothing and has no extent is not counted: the small box that marks
    /// its place would stretch the bounds to a point where it has nothing.
    /// </summary>
    /// <param name="hasUnusableBounds">Set when a box counted has no usable place (<see cref="IsUnusableBounds"/>).</param>
    /// <param name="unusableChild">The first child entity such a box belongs to, or null when it is this entity's own.</param>
    internal BoundingBox GetVisibilityBounds(out bool hasUnusableBounds, out Entity unusableChild)
    {
        unusableChild = null;
        if (_children.Count == 0)
        {
            return GetBoundingBox(out hasUnusableBounds);
        }

        hasUnusableBounds = false;
        var boundingBox = BoundingBoxHelper.Create();

        // An entity with nothing of its own has an empty box at the origin, which must not be joined to its children.
        if (HasOwnBounds())
        {
            boundingBox = GetBoundingBox(out hasUnusableBounds);
        }

        ExpandByChildEntities(ref boundingBox, ref hasUnusableBounds, ref unusableChild);
        return boundingBox.Valid() ? boundingBox : new BoundingBox();
    }

    private bool HasOwnBounds()
    {
        if (RootComponent != null)
        {
            return true;
        }

        for (int i = 0; i < _components.Count; i++)
        {
            if (_components[i] is SceneComponent || _components[i] is IEntityExtentSource)
            {
                return true;
            }
        }

        return false;
    }

    private void ExpandByChildEntities(ref BoundingBox boundingBox, ref bool hasUnusableBounds, ref Entity unusableChild)
    {
        for (int i = 0; i < _children.Count; i++)
        {
            Entity child = _children[i];
            bool isUnusable = false;
            if (child.HasDrawnContent())
            {
                boundingBox.ExpandBy(child.GetBoundingBox(out isUnusable));
            }
            else if (child.TryGetEntityExtent(out BoundingBox extent, ref isUnusable))
            {
                boundingBox.ExpandBy(extent);
            }

            if (isUnusable)
            {
                hasUnusableBounds = true;
                unusableChild ??= child;
            }

            child.ExpandByChildEntities(ref boundingBox, ref hasUnusableBounds, ref unusableChild);
        }
    }

    /// <summary>
    /// True for a box the spatial index cannot place: a component that is not a number, or an infinite component in a box
    /// that is not inverted. An inverted box means "empty" (<see cref="BoundingBoxHelper.Create"/>) and is no defect.
    /// </summary>
    internal static bool IsUnusableBounds(in BoundingBox bounds)
    {
        Vector3 min = bounds.Min;
        Vector3 max = bounds.Max;
        if (float.IsNaN(min.X) || float.IsNaN(min.Y) || float.IsNaN(min.Z)
            || float.IsNaN(max.X) || float.IsNaN(max.Y) || float.IsNaN(max.Z))
        {
            return true;
        }

        if (min.X > max.X || min.Y > max.Y || min.Z > max.Z)
        {
            return false;
        }

        return float.IsInfinity(min.X) || float.IsInfinity(min.Y) || float.IsInfinity(min.Z)
            || float.IsInfinity(max.X) || float.IsInfinity(max.Y) || float.IsInfinity(max.Z);
    }

    /// <summary>The union of the extents of the entity components that have one (<see cref="IEntityExtentSource"/>).</summary>
    private bool TryGetEntityExtent(out BoundingBox extent, ref bool hasUnusableBounds)
    {
        extent = BoundingBoxHelper.Create();
        bool hasExtent = false;

        for (int i = 0; i < _components.Count; i++)
        {
            if (_components[i] is IEntityExtentSource source && source.TryGetRenderExtent(out BoundingBox componentExtent))
            {
                hasUnusableBounds |= IsUnusableBounds(componentExtent);
                extent.ExpandBy(componentExtent);
                hasExtent = true;
            }
        }

        return hasExtent;
    }

    /// <summary>True when the root component, or an entity component that is a scene component, draws something.</summary>
    private bool HasDrawnContent()
    {
        if (RootComponent != null && RootComponent.HasDrawnContent())
        {
            return true;
        }

        for (int i = 0; i < _components.Count; i++)
        {
            if (_components[i] is SceneComponent sceneComponent && sceneComponent.HasDrawnContent())
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Tells every component of this entity (the list, the root component and the scene components under them, each one
    /// once) that the entity was translated by <paramref name="offset"/> as part of a group shift (ADR-0323), after the
    /// transforms of the whole group were translated. The entities under this one are not visited: the world visits each of
    /// them itself.
    /// </summary>
    internal void NotifyShifted(Vector3 offset)
    {
        var visited = new HashSet<EntityComponent>();
        for (int i = 0; i < _components.Count; i++)
        {
            NotifyShifted(_components[i], offset, visited);
        }

        if (RootComponent != null)
        {
            NotifyShifted(RootComponent, offset, visited);
        }
    }

    private static void NotifyShifted(EntityComponent component, Vector3 offset, HashSet<EntityComponent> visited)
    {
        if (!visited.Add(component))
        {
            return;
        }

        component.OnEntityShifted(offset);

        if (component is SceneComponent sceneComponent)
        {
            for (int i = 0; i < sceneComponent.Children.Count; i++)
            {
                NotifyShifted(sceneComponent.Children[i], offset, visited);
            }
        }
    }

    /// <summary>
    /// True while an owner holds the place of this entity in the spatial index of its world (<c>World.HoldSpatialBounds</c>): the world
    /// does not replace it with <see cref="GetBoundingBox"/>.
    /// </summary>
    internal bool AreSpatialBoundsHeld { get; set; }

    /// <summary>True while the world draws this entity in every view because its bounds have no usable place (ADR-0573).</summary>
    internal bool IsSpatiallyUnbounded { get; set; }

    /// <summary>The flat index that holds this entity, or null (ADR-0574).</summary>
    internal CasaEngine.Framework.Scene.World.FlatWorldSpatialIndex SpatialIndex { get; set; }

    /// <summary>The place of this entity in <see cref="SpatialIndex"/>.</summary>
    internal int SpatialSlot { get; set; }

    /// <summary>The world that queued this entity to move it in its spatial index, or null (ADR-0572).</summary>
    internal CasaEngine.Framework.Scene.World.World SpatialRefreshWorld { get; set; }

    /// <summary>
    /// The entity whose box in the index covers this one: the first, from this entity up its parents, that a world lists
    /// (<see cref="ListingWorld"/>), or the top one when none is listed. A copy of a child entity keeps the parent of its
    /// original without being one of its children, so a world that lists it stops there (ADR-0572).
    /// </summary>
    internal Entity FindBoundsOwner()
    {
        Entity owner = this;
        while (owner.ListingWorld == null && owner.Parent != null)
        {
            owner = owner.Parent;
        }

        return owner;
    }

    /// <summary>Queues the entity whose box covers this one, when a world lists it, to be moved in the spatial index at the
    /// next update. An entity that no world lists is never queued.</summary>
    internal void MarkSpatialBoundsChanged()
    {
        Entity owner = FindBoundsOwner();
        owner.ListingWorld?.QueueSpatialRefresh(owner);
    }

    /// <summary>True when a child entity was added or removed under this entity since its bounds were indexed.</summary>
    internal bool AreChildEntitiesChanged { get; private set; }

    //  A child that comes or goes marks no component: the entity remembers it, and its root is queued.
    private void MarkChildEntitiesChanged()
    {
        FindBoundsOwner().AreChildEntitiesChanged = true;
        MarkSpatialBoundsChanged();
    }

    public void ClearBoundingBoxDirty()
    {
        RootComponent?.ClearBoundingBoxDirtyRecursive();

        // Index loop: the world calls this at every update, and a foreach over Components would box its enumerator.
        for (var i = 0; i < _components.Count; i++)
        {
            if (_components[i] is SceneComponent sceneComponent)
            {
                sceneComponent.ClearBoundingBoxDirtyRecursive();
            }
        }

        AreChildEntitiesChanged = false;
        for (var i = 0; i < _children.Count; i++)
        {
            _children[i].ClearBoundingBoxDirty();
        }
    }

    public void ReActivate()
    {
        ToBeRemoved = false;
        IsEnabled = true;
        IsVisible = true;
        Logs.WriteTrace($"Entity reactivated : {Name} {Id}");
    }

    /// <summary>
    /// Clears the destroyed mark (<see cref="ToBeRemoved"/>) without touching <see cref="IsEnabled"/> or
    /// <see cref="IsVisible"/>, unlike <see cref="ReActivate"/>. The editor calls it when an entity that left a world
    /// comes back, then restores the flags itself once the entity has entered (ADR-0252): left set, the next world
    /// update would remove the entity again.
    /// </summary>
    internal void ClearToBeRemoved()
    {
        ToBeRemoved = false;
    }

    public void Destroy()
    {
        StopAllOwnedCoroutines();
        ToBeRemoved = true;

        // The end of play starts here, for the entity and its begun descendants, before the OnDisable cascade that disabling
        // the entity raises (ADR-0258). Destroy is a way out of the world: a callback that throws is logged and the cascade
        // goes to its end (ADR-0257).
        EndPlayTree();

        if (_isEnabled)
        {
            ApplyEnabled(false, tolerateFailures: true);
        }

        IsVisible = false;
        Logs.WriteTrace($"Entity destroyed : {Name} {Id}");

        // A child entity is not in the world's list, so the world's removal loop does not see it (ADR-0248).
        if (Parent != null)
        {
            World?.OnChildEntityDestroyed(this);
        }
    }

    public CoroutineHandle StartCoroutine(IEnumerator routine)
    {
        return GetCoroutineManager().StartCoroutine(routine, this);
    }

    public CoroutineHandle StartCoroutine(IEnumerator routine, string name)
    {
        return GetCoroutineManager().StartCoroutine(routine, this, name);
    }

    public void StopCoroutine(CoroutineHandle handle)
    {
        World?.RuntimeSystems.CoroutineManager.StopCoroutine(handle);
    }

    public void StopAllCoroutines()
    {
        World?.RuntimeSystems.CoroutineManager.StopAllCoroutines(this);
    }

    internal void StopAllOwnedCoroutines()
    {
        var coroutineManager = World?.RuntimeSystems.CoroutineManager;
        if (coroutineManager == null)
        {
            return;
        }

        coroutineManager.StopAllCoroutines(this);

        if (_rootComponent != null)
        {
            StopComponentCoroutines(_rootComponent, coroutineManager);
        }

        for (int i = 0; i < _components.Count; i++)
        {
            StopComponentCoroutines(_components[i], coroutineManager);
        }

        for (int i = 0; i < _children.Count; i++)
        {
            _children[i].StopAllOwnedCoroutines();
        }
    }

    private CoroutineManager GetCoroutineManager()
    {
        var coroutineManager = World?.RuntimeSystems.CoroutineManager;
        if (coroutineManager == null)
        {
            throw new InvalidOperationException($"Entity '{Name}' is not attached to a World.");
        }

        return coroutineManager;
    }

    private static void StopComponentCoroutines(EntityComponent component, CoroutineManager coroutineManager)
    {
        coroutineManager.StopAllCoroutines(component);

        if (component is SceneComponent sceneComponent)
        {
            for (int i = 0; i < sceneComponent.Children.Count; i++)
            {
                StopComponentCoroutines(sceneComponent.Children[i], coroutineManager);
            }
        }
    }

    /// <summary>
    /// Updates the components, the child entities and the gameplay proxy of this entity. An entity that is not active in a
    /// world (<see cref="IsActiveInWorld"/>: not entered, leaving, disabled in the hierarchy, or in a world that sleeps) is
    /// not updated, nor are its components, its children and its gameplay proxy (ADR-0256).
    /// </summary>
    public void Update(float elapsedTime)
    {
        if (!IsActiveInWorld)
        {
            return;
        }

        RootComponent?.Update(elapsedTime);

        for (int i = 0; i < _componentsForUpdate.Count; i++)
        {
            EntityComponent component = _componentsForUpdate[i];
            if (World != null && component is IWorldSystemDrivenComponent)
            {
                continue;
            }

            component.Update(elapsedTime);
        }

        for (int i = 0; i < _children.Count; i++)
        {
            if (!_children[i].IsActiveInWorld)
            {
                continue;
            }

            ResolvedEntityPolicies childPolicies = EntityPolicyResolver.ResolveRuntimePolicies(_children[i]);
            if (!childPolicies.ShouldUpdateThisFrame)
            {
                continue;
            }

            _children[i].Update(elapsedTime);
            _children[i].Policies.ClearConditionalUpdateRequest();
        }

        if (World?.ExecutionPolicy?.UpdateGameplayScripts ?? false)
        {
            GameplayProxy?.Update(elapsedTime);
        }
    }

    /// <summary>
    /// Draws the components and the child entities of this entity. An entity that is not active in a world
    /// (<see cref="IsActiveInWorld"/>) or not visible in the hierarchy (<see cref="IsDrawnVisibleInHierarchy"/>: itself or a
    /// parent is hidden, at the drawn step for an entity drawn on a render clock, ADR-0378) is not drawn, nor are its children
    /// and its gameplay proxy (ADR-0256). An entity whose render group is hidden is not drawn either, but its children follow
    /// their own group (ADR-0463).
    /// </summary>
    public void Draw(float elapsedTime)
    {
        Draw(elapsedTime, false);
    }

    /// <summary>
    /// Draws the entity and its children. An entity that is not active in a world is never drawn. An entity that is not
    /// visible in the hierarchy is skipped, with its whole subtree, unless <paramref name="drawHidden"/> is <c>true</c>: a view
    /// that edits the world then shows it, with the hidden render groups, and <see cref="IsVisible"/> is read, never written.
    /// </summary>
    public void Draw(float elapsedTime, bool drawHidden)
    {
        if (!IsActiveInWorld || (!drawHidden && !IsDrawnVisibleInHierarchy))
        {
            return;
        }

        bool isGroupHidden = !drawHidden && IsGroupDrawnHidden;
        if (!isGroupHidden)
        {
            RootComponent?.Draw(elapsedTime);

            for (int i = 0; i < _components.Count; i++)
            {
                if (_components[i] is PrimitiveComponent sceneComponent)
                {
                    sceneComponent.Draw(elapsedTime);
                }
            }
        }

        for (int i = 0; i < _children.Count; i++)
        {
            _children[i].Draw(elapsedTime, drawHidden);
        }

        if (!isGroupHidden && GameplayProxy != null)
        {
            DrawGameplayProxy();
        }
    }

    // While the world is edited, a script that fails is put aside and the rest of the scene is drawn (ADR-0516). Elsewhere the
    // exception leaves as it is (ADR-0503).
    private void DrawGameplayProxy()
    {
        if (World?.ExecutionPolicy?.IsolatesScriptDrawErrors != true)
        {
            GameplayProxy.Draw();
            return;
        }

        if (IsGameplayProxyDrawDisabled)
        {
            return;
        }

        _scriptDrawState ??= new ScriptDrawState();
        _scriptDrawState.Capture(World.Game?.SpriteBatch);
        var proxy = GameplayProxy;
        try
        {
            proxy.Draw();
        }
        catch (Exception exception)
        {
            IsGameplayProxyDrawDisabled = true;
            _scriptDrawState.Restore();
            Logs.WriteError($"Entity '{Name}': the draw of the script {proxy.GetType().FullName} failed. It is not drawn again until the scripts are compiled again. {exception}");
        }
    }

    /// <summary>
    /// Submits the shadow casters of the entity and of its children, under the rules of <see cref="Draw(float, bool)"/>, and
    /// nothing else: no colour submission, no <see cref="GameplayProxy"/>.
    /// </summary>
    internal void SubmitShadowCasters(bool drawHidden)
    {
        if (!IsActiveInWorld || (!drawHidden && !IsDrawnVisibleInHierarchy))
        {
            return;
        }

        if (drawHidden || !IsGroupDrawnHidden)
        {
            RootComponent?.SubmitShadowCasters();

            for (int i = 0; i < _components.Count; i++)
            {
                if (_components[i] is PrimitiveComponent sceneComponent)
                {
                    sceneComponent.SubmitShadowCasters();
                }
            }
        }

        for (int i = 0; i < _children.Count; i++)
        {
            _children[i].SubmitShadowCasters(drawHidden);
        }
    }

    public void OnScreenResized(int width, int height)
    {
        RootComponent?.OnScreenResized(width, height);

        for (int i = 0; i < _components.Count; i++)
        {
            if (_components[i] is SceneComponent sceneComponent)
            {
                sceneComponent.OnScreenResized(width, height);
            }
        }
    }

    // The name of the entity whose components are being read, for their messages.
    [ThreadStatic]
    internal static string? LoadingEntity;

    public override void Load(JObject element)
    {
        base.Load(element);

        if (element.ContainsKey("policy_source"))
        {
            Policies.PolicySourceMode = element["policy_source"]!.GetEnum<EntityPolicySourceMode>();
        }

        if (element.ContainsKey("mobility"))
        {
            Policies.Mobility = element["mobility"]!.GetEnum<Mobility>();
        }

        if (element.ContainsKey("tick_policy"))
        {
            Policies.TickPolicy = element["tick_policy"]!.GetEnum<TickPolicy>();
        }

        if (element.ContainsKey("spatial_policy"))
        {
            Policies.SpatialPolicy = element["spatial_policy"]!.GetEnum<SpatialPolicy>();
        }

        if (element.ContainsKey("render_dynamic_policy"))
        {
            Policies.RenderDynamicPolicy = element["render_dynamic_policy"]!.GetEnum<RenderDynamicPolicy>();
        }

        if (element.ContainsKey("updates_enabled"))
        {
            bool updatesEnabled = element["updates_enabled"]!.GetBoolean();
            UpdatesEnabled = updatesEnabled;
            Logs.WriteWarning($"Entity '{Name}' has the old key 'updates_enabled' ({(updatesEnabled ? "true" : "false")}). The editor drops it at the next save and in Play: to keep it, set Policy Source to Explicit and Tick Policy to {(updatesEnabled ? TickPolicy.EveryFrame : TickPolicy.Never)}.");
        }

        if (element.TryGetValue("is_visible", out var isVisibleNode))
        {
            if (isVisibleNode.Type != JTokenType.Boolean)
            {
                throw new InvalidDataException(
                    $"Entity '{Name}': invalid 'is_visible' {isVisibleNode.ToString(Newtonsoft.Json.Formatting.None)}: expected true or false.");
            }

            IsVisible = isVisibleNode.Value<bool>();
        }

        if (element.TryGetValue("is_enabled", out var isEnabledNode))
        {
            if (isEnabledNode.Type != JTokenType.Boolean)
            {
                throw new InvalidDataException(
                    $"Entity '{Name}': invalid 'is_enabled' {isEnabledNode.ToString(Newtonsoft.Json.Formatting.None)}: expected true or false.");
            }

            IsEnabled = isEnabledNode.Value<bool>();
        }

        if (element.TryGetValue("parent_attachment", out var parentAttachmentNode) && parentAttachmentNode.Type != JTokenType.Null)
        {
            if (parentAttachmentNode.Type != JTokenType.String)
            {
                throw new InvalidDataException(
                    $"Entity '{Name}': invalid 'parent_attachment' {parentAttachmentNode.ToString(Newtonsoft.Json.Formatting.None)}: expected a string.");
            }

            ParentAttachmentName = parentAttachmentNode.Value<string>();
        }

        var owner = $"entity '{Name}'";
        GameplayProxyClassName = element.ReadOptionalText("script_class_name", owner, string.Empty);
        _gameplayProxyState = element["script"] as JObject;
        GameplayProxyStateClassName = GameplayProxyClassName;

        // The components read their own keys and name the entity in their warnings; their errors get it here.
        string? previousLoadingEntity = LoadingEntity;
        LoadingEntity = Name;
        try
        {
            var node = element["root_component"];
            if (node == null)
            {
                Logs.WriteWarning($"The {owner} has no 'root_component'. It has no root.");
            }
            else if (node.Type == JTokenType.Object)
            {
                RootComponent = ElementFactory.LoadComponent<SceneComponent>((JObject)node);
            }

            foreach (var componentNode in element.ReadOptionalList("components", owner))
            {
                var entityComponent = ElementFactory.LoadComponent<EntityComponent>((JObject)componentNode);
                //_components.Add(entityComponent);
                AddComponent(entityComponent);
            }
        }
        catch (InvalidDataException exception)
        {
            throw new InvalidDataException($"Entity '{Name}': {exception.Message}", exception);
        }
        finally
        {
            LoadingEntity = previousLoadingEntity;
        }

        if (element.TryGetValue("children", out var childrenNode))
        {
            if (childrenNode is not JArray children)
            {
                throw new InvalidDataException($"Entity '{Name}': 'children' must be an array.");
            }

            var loadedChildren = new List<Entity>(children.Count);
            for (int i = 0; i < children.Count; i++)
            {
                if (children[i] is not JObject childNode)
                {
                    throw new InvalidDataException($"Entity '{Name}': children[{i}] must be an object.");
                }

                var child = new Entity();
                try
                {
                    child.Load(childNode);
                }
                catch (Exception exception) when (exception is not OutOfMemoryException and not StackOverflowException)
                {
                    throw new InvalidDataException($"Entity '{Name}': failed to load children[{i}].", exception);
                }

                loadedChildren.Add(child);
            }

            foreach (var child in loadedChildren)
            {
                AddChild(child);
            }
        }
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public void ApplyExplicitPolicies(EntityPolicySet policySet)
    {
        Policies.ApplyExplicitPolicies(policySet);
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public void UseEnginePolicyDefaults()
    {
        Policies.UseEnginePolicyDefaults();
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public void RequestConditionalUpdate()
    {
        Policies.RequestConditionalUpdate();
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public EntityPolicySet GetEffectivePolicySet()
    {
        return Policies.GetConfiguredPolicySet(this);
    }

    [EditorBrowsable(EditorBrowsableState.Never)]
    public ResolvedEntityPolicies GetResolvedPolicies()
    {
        return EntityPolicyResolver.ResolveRuntimePolicies(this);
    }

    internal IReadOnlyList<EntityComponent> AttachedComponents => _components;

    public event EventHandler<Entity> ChildAdded;
    public event EventHandler<Entity> ChildRemoved;

    public event EventHandler<EntityComponent> ComponentAdded;
    public event EventHandler<EntityComponent> ComponentRemoved;

    public event EventHandler<EntityNameChangedEventArgs> NameChanged;
}