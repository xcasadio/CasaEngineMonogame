using System.Collections;
using System.ComponentModel;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Scene.Entities.Components;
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

//Entity is the base class for an Object that can be placed or spawned in a level.
public class Entity : ObjectBase
{
    private bool _isEnabled = true;
    private readonly List<EntityComponent> _components = [];
    private readonly List<EntityComponent> _componentsForUpdate = [];
    private readonly List<Entity> _children = [];
    private SceneComponent _rootComponent;
    public CasaEngine.Framework.Scene.World.World World { get; private set; }

    public bool IsInitialized { get; private set; }
    public Entity Parent { get; private set; }

    //The world whose entity list, or queue of entities to add, holds this entity. ADR-0076: an entity lives
    //either there or under a parent entity, never in both places.
    internal CasaEngine.Framework.Scene.World.World ListingWorld { get; set; }

    public IEnumerable<Entity> Children => _children;

    public IEnumerable<EntityComponent> Components => _components;

    internal IReadOnlyList<Entity> ChildList => _children;

    internal IReadOnlyList<EntityComponent> ComponentList => _components;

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
            if (_rootComponent != null)
            {
                _rootComponent.Detach();
                ComponentRemoved?.Invoke(this, _rootComponent);
            }

            _rootComponent = value;
            Policies.InvalidateConfiguredPolicySet();

            if (_rootComponent != null)
            {
                _rootComponent.Attach(this);
                ComponentAdded?.Invoke(this, _rootComponent);
            }
        }
    }

    public string GameplayProxyClassName { get; set; }
    public IGameplayProxy GameplayProxy { get; private set; }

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

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            _isEnabled = value;
            //Logs.WriteTrace($"Entity {Name} is {(_isEnabled ? "enabled" : "disabled")}");
            OnEnabledValueChange();
        }
    }

    public bool IsVisible { get; set; } = true;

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
        IsVisible = entity.IsVisible;
        Policies = entity.Policies.Clone();
        Parent = entity.Parent;
        RootComponent = entity.RootComponent?.CloneWithName() as SceneComponent;
        GameplayProxyClassName = entity.GameplayProxyClassName;
        GameplayProxy = entity.GameplayProxy?.Clone();
        _gameplayProxyState = entity._gameplayProxyState;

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

            if (GameplayProxy != null && _gameplayProxyState != null)
            {
                GameplayProxy.Load(_gameplayProxyState);
            }
        }

        GameplayProxy?.Initialize(this);

        IsInitialized = true;
    }

    public void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        World = world;

        RootComponent?.InitializeWithWorld(world);

        for (int i = 0; i < _components.Count; i++)
        {
            _components[i].InitializeWithWorld(world);
        }

        for (int i = 0; i < _children.Count; i++)
        {
            _children[i].InitializeWithWorld(world);
        }

        GameplayProxy?.InitializeWithWorld(world);
    }

    private void OnEnabledValueChange()
    {
        RootComponent?.OnEnabledValueChange();

        for (int i = 0; i < _components.Count; i++)
        {
            if (_components[i] is SceneComponent sceneComponent)
            {
                sceneComponent.OnEnabledValueChange();
            }
        }

        for (int i = 0; i < _children.Count; i++)
        {
            _children[i].OnEnabledValueChange();
        }
    }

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
        ChildAdded?.Invoke(this, actor);
    }

    public void RemoveChild(Entity actor)
    {
        _children.Remove(actor);
        actor.Parent = null;
        ChildRemoved?.Invoke(this, actor);
    }

    public void AddComponent(EntityComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);

        _components.Add(component);
        _componentsForUpdate.Add(component);
        component.Attach(this);

        if (IsInitialized)
        {
            component.Initialize();

            if (World != null)
            {
                component.InitializeWithWorld(World);
            }
        }

        Policies.InvalidateConfiguredPolicySet();
        ComponentAdded?.Invoke(this, component);
    }

    public void RemoveComponent(EntityComponent component)
    {
        _components.Remove(component);
        _componentsForUpdate.Remove(component);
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
    public BoundingBox GetBoundingBox()
    {
        bool hasExtent = TryGetEntityExtent(out BoundingBox extent);
        if (hasExtent && !HasDrawnContent())
        {
            return extent;
        }

        var boundingBox = BoundingBoxHelper.Create();
        if (RootComponent != null)
        {
            boundingBox = RootComponent.BoundingBox;
            RootComponent.ExpandByDrawableDescendants(ref boundingBox);
        }

        for (int i = 0; i < _components.Count; i++)
        {
            if (_components[i] is SceneComponent sceneComponent)
            {
                boundingBox.ExpandBy(sceneComponent.BoundingBox);
                sceneComponent.ExpandByDrawableDescendants(ref boundingBox);
            }
        }

        if (hasExtent)
        {
            boundingBox.ExpandBy(extent);
        }

        return boundingBox.Valid() ? boundingBox : new BoundingBox();
    }

    /// <summary>The union of the extents of the entity components that have one (<see cref="IEntityExtentSource"/>).</summary>
    private bool TryGetEntityExtent(out BoundingBox extent)
    {
        extent = BoundingBoxHelper.Create();
        bool hasExtent = false;

        for (int i = 0; i < _components.Count; i++)
        {
            if (_components[i] is IEntityExtentSource source && source.TryGetRenderExtent(out BoundingBox componentExtent))
            {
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

    public void ClearBoundingBoxDirty()
    {
        RootComponent?.ClearBoundingBoxDirtyRecursive();

        foreach (var component in Components)
        {
            if (component is SceneComponent sceneComponent)
            {
                sceneComponent.ClearBoundingBoxDirtyRecursive();
            }
        }
    }

    public void ReActivate()
    {
        ToBeRemoved = false;
        IsEnabled = true;
        IsVisible = true;
        Logs.WriteTrace($"Entity reactivated : {Name} {Id}");
    }

    public void Destroy()
    {
        StopAllOwnedCoroutines();
        ToBeRemoved = true;
        IsEnabled = false;
        IsVisible = false;
        Logs.WriteTrace($"Entity destroyed : {Name} {Id}");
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

    public void Update(float elapsedTime)
    {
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

    public void Draw(float elapsedTime)
    {
        Draw(elapsedTime, false);
    }

    /// <summary>
    /// Draws the entity and its children. An entity whose <see cref="IsVisible"/> is <c>false</c> is skipped, with its whole
    /// subtree, unless <paramref name="drawHidden"/> is <c>true</c>: a view that edits the world then shows it, and
    /// <see cref="IsVisible"/> is read, never written.
    /// </summary>
    public void Draw(float elapsedTime, bool drawHidden)
    {
        if (!IsVisible && !drawHidden)
        {
            return;
        }

        RootComponent?.Draw(elapsedTime);

        for (int i = 0; i < _components.Count; i++)
        {
            if (_components[i] is PrimitiveComponent sceneComponent)
            {
                sceneComponent.Draw(elapsedTime);
            }
        }

        for (int i = 0; i < _children.Count; i++)
        {
            _children[i].Draw(elapsedTime, drawHidden);
        }

        GameplayProxy?.Draw();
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
            UpdatesEnabled = element["updates_enabled"]!.GetBoolean();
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

        GameplayProxyClassName = element["script_class_name"].GetString();
        _gameplayProxyState = element["script"] as JObject;

        var node = element["root_component"];
        if (node.Type == JTokenType.Object)
        {
            RootComponent = ElementFactory.LoadComponent<SceneComponent>((JObject)node);
        }

        foreach (var componentNode in element["components"])
        {
            var entityComponent = ElementFactory.LoadComponent<EntityComponent>((JObject)componentNode);
            //_components.Add(entityComponent);
            AddComponent(entityComponent);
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