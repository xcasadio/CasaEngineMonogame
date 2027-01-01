using System.Runtime.ExceptionServices;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.AI.Messaging;
using CasaEngine.Framework.DebugTools;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Rendering.Environment;
using CasaEngine.Framework.UI;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.Shadows;
using CasaEngine.Framework.Rendering.Draw;
using CasaEngine.Framework.Scripting;
using CasaEngine.Framework.Scripting.Coroutines;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Regions;
using CasaEngine.Framework.Scene.Solids;
using CasaEngine.Framework.Scene.Transform;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.World;

public sealed class World : ObjectBase
{
    private readonly List<EntityReference> _entityReferences = [];

    /// <summary>The entities the world file lists, for the editor that writes it.</summary>
    internal IReadOnlyList<EntityReference> EntityReferences => _entityReferences;
    private readonly List<Entity> _entities = [];
    private readonly List<Entity> _baseObjectsToAdd = [];
    private readonly List<WorldUIComponent> _worldUiComponents = [];
    private readonly List<TileMapSurfaceComponent> _tileMapSurfaces = [];
    private readonly HashSet<Entity> _observedEntities = [];

    // Child entities destroyed since the last update (ADR-0248): the next update removes them from their parent.
    // Kept and cleared, so the update allocates nothing for it.
    private readonly List<Entity> _destroyedChildEntities = [];

    // Entities that the current update removes. Kept and cleared, so the update allocates nothing for it.
    private readonly List<Entity> _entitiesToRemove = [];
    private readonly HashSet<Guid> _warnedPolicyEntities = [];

    private readonly List<Entity> _entitiesVisible = new(1000);

    // ADR-0412: the entities whose pose is in the frame of the camera of each view. They have no place in the world, so they are
    // never in the spatial index and every view draws them.
    private readonly List<Entity> _viewEntities = new();

    // ADR-0573: the entities whose bounds are not finite. The spatial index cannot place them, so every view draws them.
    private readonly List<Entity> _unboundedEntities = new();
    private readonly HashSet<Guid> _warnedUnboundedEntities = [];

    // ADR-0584, ADR-0612: the components whose picture may be out of their bounds: the particle effects with an "Always
    // Visible" emitter and the parallax layers. Their entity stays in the spatial index, so queries still find it, and every
    // view draws it too. The second set is the work of one view.
    private readonly HashSet<EntityComponent> _alwaysDrawnComponents = [];
    private readonly HashSet<Entity> _alwaysDrawnEntities = [];

    // ADR-0585: the tile maps that have collision bodies, to follow the ones that move.
    private readonly List<TileMapComponent> _tileMapsWithBodies = [];

    //  The root entities whose bounds were marked since their last move in the spatial index (ADR-0572).
    private readonly List<Entity> _spatialRefreshQueue = new();

    // ADR-0499: what the update of this frame left to do once the physics has stepped. Emptied by ApplySteppedBodyPoses.
    private readonly List<PhysicsBaseComponent> _dynamicPoseWrites = new();
    private readonly List<PhysicsBaseComponent> _unorderedPoseWrites = new();
    private int[] _poseDepthSlots = new int[8];
    private readonly List<IPhysicsPoseFollower> _poseFollowers = new();
    private int _poseStamp;
    private Vector3[] _warpCullingCorners;
    // The entities found in the volume of the shadow map, and those already drawn; kept and cleared, so no draw allocates.
    private readonly List<Entity> _shadowCandidates = new();
    private readonly HashSet<Entity> _drawnEntities = [];
    private BoundingFrustum _viewFrustum;
    private Vector3[] _frozenCorners;
    private BoundingFrustum _shadowFrustum;
    // How many times a draw searched the index for shadow casters: none while the shadows of the view are inactive.
    internal int ShadowCasterQueryCount { get; private set; }
    private readonly List<VideoSpriteComponent> _viewBackgrounds = new();

    private readonly List<PlayerController> _playerControllers = [];

    // ADR-0323: the shifts asked during Update, applied at its end; true while Update runs its body.
    private readonly List<PendingEntityShift> _pendingEntityShifts = [];
    private bool _isUpdating;
    private float _updatingSeconds;

    private readonly record struct PendingEntityShift(Entity[] Entities, Vector3 Offset);

    public CasaEngineGame Game { get; private set; }

    private GameplayExecutionPolicy _executionPolicyOverride;

    /// <summary>
    /// Execution policy this world runs under instead of the one of its game, or null to follow the game.
    /// It can only be set while the world has no game, so before <see cref="LoadContent(CasaEngineGame)"/>
    /// runs: the load-time rules are read during that call. Setting it afterwards throws an
    /// <see cref="InvalidOperationException"/>. It is NOT serialized and is NOT copied with the world.
    /// </summary>
    public GameplayExecutionPolicy ExecutionPolicyOverride
    {
        get => _executionPolicyOverride;
        set
        {
            if (Game != null)
            {
                throw new InvalidOperationException(
                    "The execution policy of a world can only be overridden before the world is loaded into a game.");
            }

            _executionPolicyOverride = value;
        }
    }

    /// <summary>
    /// Policy the world runs under: <see cref="ExecutionPolicyOverride"/> when it is set, otherwise the policy of
    /// <see cref="Game"/>. It is null when the world has neither an override nor a game.
    /// </summary>
    public GameplayExecutionPolicy ExecutionPolicy => _executionPolicyOverride ?? Game?.ExecutionPolicy;

    public IPhysicsWorld PhysicsWorld { get; private set; } = null!;
    public IList<Entity> Entities => _entities;
    public string GameplayProxyClassName { get; set; }

    /// <summary>
    /// Simulation space policy this world declares, by name. Empty means the project default.
    /// It is resolved when the physics context of the world is created, so it must be set before
    /// <see cref="LoadContent(CasaEngineGame)"/> runs.
    /// </summary>
    public string SpacePolicyName { get; set; } = string.Empty;

    /// <summary>
    /// Duration in seconds of the fixed step of the character motion of this world (see
    /// <see cref="CharacterMotionSystem.FixedTimeStep"/>); 0 keeps the variable step. Read from the <c>character_motion_fixed_step</c>
    /// key of the .world and written only when it is positive; a world file without the key leaves the value as the code set it.
    /// </summary>
    public float CharacterMotionFixedTimeStep
    {
        get => RuntimeSystems.CharacterMotion.FixedTimeStep;
        set => RuntimeSystems.CharacterMotion.FixedTimeStep = value;
    }

    /// <summary>
    /// Collision field of this world, or null when it has none. A field carries dense environment
    /// data (ground height, walkability, surface tag) sampled analytically; it is never expressed as
    /// collision geometry and never inserted into <see cref="PhysicsWorld"/>.
    /// It is NOT serialized: a field comes from code or from converted data, never from the world file.
    /// Ownership of the reset follows the two clearing paths: <see cref="Clear"/> drops it as part of
    /// the full teardown, while <see cref="ClearEntities"/> leaves it untouched, so loading a world
    /// does not silently discard a field assigned from code.
    /// </summary>
    public ICollisionField CollisionField { get; set; }

    /// <summary>
    /// Optional probe of dynamic movement obstacles, consulted by the field stage of
    /// <see cref="CharacterControllerComponent"/> before <see cref="CollisionField"/> (ADR-0047), or null.
    /// It is NOT serialized: it comes from code. Same reset rules as <see cref="CollisionField"/>:
    /// <see cref="Clear"/> drops it, <see cref="ClearEntities"/> leaves it untouched.
    /// </summary>
    public IMovementObstacleProbe MovementObstacleProbe { get; set; }

    /// <summary>
    /// The trigger segments and named points of this world: the ones of a loaded walk mesh and the ones the game adds at run
    /// time. It is NOT serialized. <see cref="Clear"/> empties it; <see cref="ClearEntities"/> leaves it, except for what a
    /// component loaded, which that component removes when it leaves the world.
    /// </summary>
    public SegmentTriggerSystem SegmentTriggers { get; } = new();

    /// <summary>
    /// The polygonal ground regions of this world, added by the game at run time (ADR-0285); they work with any collision field, or
    /// none. It is NOT serialized. <see cref="Clear"/> empties it; <see cref="ClearEntities"/> leaves it.
    /// </summary>
    public GroundRegionSystem GroundRegions { get; } = new();

    /// <summary>
    /// The solid cylinders of this world (<see cref="SolidCylinderComponent"/>), which a character controller in walk mesh mode
    /// cannot walk through (ADR-0269). Each component adds itself in OnEnable and removes itself in OnDisable (ADR-0257), so a
    /// disabled entity or a sleeping edit world has none; <see cref="Clear"/> and <see cref="ClearEntities"/> empty it. It is NOT serialized.
    /// </summary>
    public SolidRegistry Solids { get; } = new();

    public GameplayProxy GameplayProxy { get; private set; }

    /// <summary>
    /// True from <see cref="BeginPlay"/> (when the execution policy runs it) until <see cref="Clear"/>: an entity that becomes
    /// active in this world then begins play at its activation, and ends it when it exits (ADR-0258). False for a world
    /// that never began, such as an editor preview.
    /// </summary>
    internal bool HasBegunPlay { get; private set; }

    //state loaded for the proxy, applied when the proxy is created; kept afterwards so
    //a world saved before its content is loaded does not lose it
    internal JObject GameplayProxyState => _gameplayProxyState;
    private JObject _gameplayProxyState;

    /// <summary>The script class that saved <see cref="GameplayProxyState"/>. No other class is given that state (ADR-0543).</summary>
    internal string GameplayProxyStateClassName { get; private set; }
    public Guid PlayerStartupSettingsAssetId { get; set; } = Guid.Empty;
    public PlayerStartupSettings PlayerStartupSettings { get; private set; } = new();
    private AssetHandle<PlayerStartupSettings> _playerStartupSettingsHandle;
    public Guid GameplayModeAssetId { get; set; } = Guid.Empty;

    /// <summary>
    /// Id of the cutscene asset played when this world begins play (ADR-0088), or <see cref="Guid.Empty"/> for none.
    /// Read from the <c>startup_cutscene_asset_id</c> key of the .world; absent means none, also on a reload.
    /// </summary>
    public Guid StartupCutsceneAssetId { get; set; } = Guid.Empty;

    /// <summary>
    /// True for a demo world (ADR-0313): a world made for the editor, which opens, edits and plays it, and which the game
    /// refuses to load (<see cref="GameplayExecutionPolicy.RefusesDemoWorlds"/>). Read from the <c>demo_world</c> key of the
    /// .world; absent means false, also on a reload.
    /// </summary>
    public bool IsDemoWorld { get; set; }

    /// <summary>
    /// The design resolution and mode this world declares (ADR-0087), or null to keep the project's
    /// <see cref="Configuration.Project.ProjectSettings.VirtualResolution"/>. Its <c>ScaleUI</c> is not read here: it
    /// stays a project setting.
    /// </summary>
    public Configuration.Project.VirtualResolutionSettings VirtualResolution { get; set; }

    /// <summary>
    /// True when the world declares <c>{ "mode": "Window" }</c> (ADR-0300): it uses the whole window and follows its size,
    /// whatever the project's <see cref="Configuration.Project.ProjectSettings.VirtualResolution"/>. <see cref="VirtualResolution"/>
    /// is then null.
    /// </summary>
    public bool UsesWindowResolution { get; set; }

    public GameplayModeRunner GameplayModeRunner { get; } = new();
    public GameplayEventBus GameplayEvents => GameplayModeRunner.Events;
    public int UpdateSequence { get; private set; }

    /// <summary>
    /// The scaled time of the update that runs now, and zero outside an update: what a component already updated in it has counted,
    /// and the others still have to.
    /// </summary>
    internal float UpdatingSeconds => _isUpdating ? _updatingSeconds : 0f;

    /// <summary>
    /// Scaled time, in seconds, this world has been updated for: the sum of the <see cref="FrameTime.DeltaTime"/> of every
    /// <see cref="Update(FrameTime)"/>, in double precision. It stops when the game is paused (time scale 0) and while the world
    /// is not updated (asleep, or in the editor outside Play). The clock of the animated texture coordinates of its static models
    /// (ADR-0324).
    /// </summary>
    public double ScaledTime { get; private set; }
    public WorldSpatialServices SpatialServices { get; }
    public WorldEnvironmentSettings EnvironmentSettings { get; } = new();
    public ReflectionProbeCollection ReflectionProbes { get; } = new();
    public IReadOnlyList<PlayerController> PlayerControllers => _playerControllers;
    public IWorldMessageBus MessageBus { get; }
    public WorldRuntimeSystems RuntimeSystems { get; }
    public CharacterMotionSystem CharacterMotion => RuntimeSystems.CharacterMotion;
    public CoroutineManager CoroutineManager => RuntimeSystems.CoroutineManager;
    public CutsceneDirector CutsceneDirector => RuntimeSystems.CutsceneDirector;

    /// <summary>
    /// The named dialogue boxes of the world, opened over the view of the game, and the values their lines show (ADR-0569). They
    /// close when the world is cleared or when their view goes away.
    /// </summary>
    public DialogueBoxes DialogueBoxes => RuntimeSystems.DialogueBoxes;

    public EntityPolicyDiagnosticsSnapshot PolicyDiagnostics { get; private set; } = EntityPolicyDiagnosticsSnapshot.Empty;
    public RenderFrame? CurrentRenderFrame { get; private set; }

    public bool DisplaySpacePartitioning { get; set; }

    /// <summary>Draws what the camera occluders tested in the last game view (ADR-0394 D13); not saved.</summary>
    public bool DisplayCameraOccluders { get; set; }


    public event EventHandler EntitiesClear;
    public event EventHandler EntitiesCleared;
    public event EventHandler<Entity> EntityAdded;
    public event EventHandler<Entity> EntityRemoved;

    // ADR-0260: nested count of the clearings in progress (Clear, ClearEntities). Entities that leave while it is above
    // zero are leaving for good: their cameras must not make a view look for another camera.
    private int _clearDepth;

    /// <summary>True while <see cref="Clear"/> or <see cref="ClearEntities"/> runs: every entity is being thrown away.</summary>
    internal bool IsBeingCleared => _clearDepth > 0;

    /// <summary>True once <see cref="Clear"/> ran, until the world loads its content again.</summary>
    internal bool IsCleared { get; private set; }

    /// <summary>
    /// True when the active state of this world's cameras changes for a reason that is not a camera going away for
    /// the game: the world is being cleared or it is asleep. <c>GameManager</c> does not rebind a view then (ADR-0260).
    /// </summary>
    internal bool SuspendsViewRebinding => IsBeingCleared || IsAsleep;

    /// <summary>
    /// True while the world sleeps (ADR-0259): no entity of it is active, so no component is updated, drawn or registered
    /// anywhere, and the world keeps its entities, their flags, their resources and its proxy. The editor puts the edit
    /// world to sleep while the play copy runs, and a game can keep a world asleep while another one plays
    /// (ADR-0293, <see cref="Application.GameManager.ResumeWorld"/>). Set by <see cref="Sleep"/> and <see cref="Wake"/> only.
    /// </summary>
    public bool IsAsleep { get; private set; }

    // The material reloads the world had seen when it went to sleep, until it takes the later ones (GameManager).
    internal long? MaterialReloadStampAtSleep { get; set; }

    /// <summary>
    /// Puts the world to sleep (ADR-0259): every active entity stops being active, which raises <c>OnDisable</c> on its
    /// active components, the children before their parent, as a disabled entity does. Nothing is detached, no flag of an
    /// entity or of a component changes, and it is not an end of play (<c>OnEndPlay</c> is not sent, and <c>HasBegunPlay</c>
    /// stays). An entity that enters or is enabled while the world sleeps stays inactive. Does nothing when the world is
    /// already asleep. A callback that throws is logged and the others are called. The named sounds of its cutscenes pause until
    /// the first update after it wakes (ADR-0419); its other voices go on.
    /// <para/>
    /// To leave a world and come back to it (ADR-0293): put it to sleep, install the other world with
    /// <see cref="Application.GameManager.SetWorldToLoad(World)"/> (a world loaded by the caller, not by name:
    /// <see cref="Application.GameManager.SetWorldToLoad(string)"/> throws while the current world sleeps), then give the
    /// sleeping world back with <see cref="Application.GameManager.ResumeWorld"/>, which wakes it. The caller owns the sleeping
    /// world meanwhile: the engine clears only the current world, so a caller that abandons it, or whose game closes while
    /// the other world plays, calls <see cref="Clear"/> on it itself.
    /// </summary>
    public void Sleep()
    {
        if (IsAsleep)
        {
            return;
        }

        IsAsleep = true;
        MaterialReloadStampAtSleep = Game?.MaterialReloadStamp;
        RefreshEntitiesState();
        RuntimeSystems.RefreshHeldSoundPauses();
    }

    /// <summary>
    /// Wakes the world (ADR-0259): every entity is evaluated again by the rule of ADR-0255, so an entity that is entered and
    /// enabled in its hierarchy becomes active and raises <c>OnEnable</c> on its components, the parent before its children,
    /// and one that was disabled while the world slept gets nothing. Does nothing when the world is not asleep.
    /// A callback that throws is logged and the others are called. <see cref="Application.GameManager.ResumeWorld"/> wakes
    /// the world it resumes.
    /// </summary>
    public void Wake()
    {
        if (!IsAsleep)
        {
            return;
        }

        IsAsleep = false;
        RefreshEntitiesState();
    }

    // The queued entities (not entered yet) are out of the pass: they are inactive, and their entry evaluates them. Index
    // loop: a callback may add or remove an entity, which does not change this pass.
    private void RefreshEntitiesState()
    {
        for (var index = 0; index < _entities.Count; index++)
        {
            _entities[index].RefreshState(tolerateFailures: true);
        }
    }

    /// <summary>
    /// Raised by <see cref="CameraComponent"/> when it stops being active, in <c>OnDisable</c>. <c>GameManager</c> listens to
    /// it for its current world (ADR-0260).
    /// </summary>
    internal event Action<CameraComponent> CameraDeactivated;

    internal void NotifyCameraDeactivated(CameraComponent camera)
        => CameraDeactivated?.Invoke(camera);


    public World()
        : this(null)
    {
    }

    public World(Func<World, WorldSpatialServices> spatialServicesFactory)
    {
        MessageBus = new WorldMessageBus();
        Func<World, WorldSpatialServices> resolvedSpatialServicesFactory = spatialServicesFactory ?? (world => WorldSpatialServices.CreateDefault(world));
        SpatialServices = resolvedSpatialServicesFactory(this);
        RuntimeSystems = new WorldRuntimeSystems(this);
    }

    public void Clear()
    {
        _clearDepth++;
        try
        {
            ClearCore();
        }
        finally
        {
            IsCleared = true;
            _clearDepth--;
        }
    }

    private void ClearCore()
    {
        // Mirror BeginPlay: notify scripts before destroying anything (ADR-0258). The proxy of the world first, once per
        // proxy and even if the game never began (the mark lives on the proxy, which LoadContent recreates); then the
        // entities that have begun, which ClearEntities would also end, but later, once the systems are cleared. An exit
        // does not fail because of a callback: an exception is logged and the clear goes on.
        var worldProxy = GameplayProxy;
        if (worldProxy != null && !worldProxy.EndPlaySent)
        {
            worldProxy.EndPlaySent = true;

            try
            {
                worldProxy.OnEndPlay(this);
            }
            catch (Exception exception)
            {
                Logs.WriteException(exception);
            }
        }

        // Index loop: a callback may add or remove an entity; the entities queued by one are never entered.
        for (var index = 0; index < _entities.Count; index++)
        {
            _entities[index].EndPlayTree();
        }

        HasBegunPlay = false;

        GameplayModeRunner.Stop();
        RuntimeSystems.Clear();

        // The veils over the views of this world must not survive it (ADR-0434 D6).
        Game?.ScreenEffectComponent?.Service.RemoveVeilsOf(this);

        // Voices started by this world must not survive it: leaving a world silences its sounds,
        // while voices with another owner (UI, editor preview) keep playing.
        Game?.AudioSystemComponent?.Service.StopVoicesOwnedBy(this);

        foreach (var worldUiComponent in _worldUiComponents)
        {
            worldUiComponent.Dispose();
        }

        _worldUiComponents.Clear();

        foreach (var tileMapSurface in _tileMapSurfaces)
        {
            tileMapSurface.Dispose();
        }

        _tileMapSurfaces.Clear();

        // The controllers possess entities of the content that goes away. A callback that throws does not stop the clear.
        while (_playerControllers.Count > 0)
        {
            try
            {
                ClearPlayerControllers();
            }
            catch (Exception exception)
            {
                Logs.WriteException(exception);
            }
        }

        // An entity that fails to leave does not keep what the world holds: the rest is released, then its error goes on.
        try
        {
            ClearEntities(true);
        }
        finally
        {
            CollisionField = null;
            MovementObstacleProbe = null;
            SegmentTriggers.Clear();
            GroundRegions.Clear();
            DisposePhysicsWorldContext();
            ReleasePlayerStartupSettings();
        }
    }

    public Entity SpawnEntity<T>(string assetName) where T : Entity
    {
        var assetInfo = AssetCatalog.Get(assetName);
        var entity = Game.AssetContentManager.LoadCopy<Entity>(assetInfo.Id).Clone();
        AddEntity(entity);
        return entity;
    }

    public T SpawnEntity<T>(Guid id) where T : Entity
    {
        var entity = (T)Game.AssetContentManager.LoadCopy<T>(id).Clone();
        AddEntity(entity);
        return entity;
    }

    /// <summary>
    /// Queues an entity, which enters the world at its next update. An entity that this world already lists or has queued is
    /// left as it is, with a warning (ADR-0574).
    /// </summary>
    /// <exception cref="InvalidOperationException">The entity is a child entity, or another world still lists it.</exception>
    public void AddEntity(Entity entity)
    {
        System.Diagnostics.Debug.Assert(entity != null, "AddEntity() : Actor can't be null");
        ThrowIfChildEntity(entity);
        if (!CanList(entity))
        {
            return;
        }

        Logs.WriteTrace($"Entity waiting to be added : {entity.Name} {entity.Id}");
        _baseObjectsToAdd.Add(entity);
        entity.ListingWorld = this;
    }

    //ADR-0076: an entity lives either in a world's entity list or under a parent entity, never in both places.
    private void ThrowIfChildEntity(Entity entity)
    {
        var parent = entity.Parent;
        if (parent != null && parent.ChildList.Contains(entity))
        {
            throw new InvalidOperationException(
                $"Entity '{entity.Name}' is a child of '{parent.Name}', so it cannot also be added to the entity list of world '{Name}': " +
                "an entity lives either in a world's entity list or under a parent entity. Call RemoveChild first to make it a root entity.");
        }
    }

    //  ADR-0574: an entity is listed once, by one world. Checked before any effect, so a refusal leaves the entity where it is.
    private bool CanList(Entity entity)
    {
        if (entity.ListingWorld == null)
        {
            return true;
        }

        if (ReferenceEquals(entity.ListingWorld, this))
        {
            Logs.WriteWarning($"Entity '{entity.Name}' is already in the entity list of world '{Name}': the second addition is ignored.");
            return false;
        }

        throw new InvalidOperationException(
            $"Entity '{entity.Name}' is still in the entity list of world '{entity.ListingWorld.Name}', so it cannot be added to world '{Name}': " +
            "remove it from the first world, and let that world apply the removal, before adding it to another one.");
    }

    private void ReleaseListing(Entity entity)
    {
        if (ReferenceEquals(entity.ListingWorld, this))
        {
            entity.ListingWorld = null;
        }

        _viewEntities.Remove(entity);
    }

    /// <summary>True for an entity posed in the frame of the camera of each view (ADR-0412).</summary>
    internal bool IsViewEntity(Entity entity) => _viewEntities.Count != 0 && _viewEntities.Contains(entity);

    /// <summary>
    /// Moves an entity in the spatial index now, when its bounds changed, for an owner that moves it after the entity loop of the
    /// update (the elements of a visual effect, ADR-0351 P8): the next picture finds it where it is, not where it was one update
    /// before. Ends a hold (<see cref="HoldSpatialBounds"/>). Does nothing for an entity posed in the frame of a view. Allocates nothing.
    /// </summary>
    internal void RefreshSpatialBounds(Entity entity)
    {
        if (!IsViewEntity(entity) && (entity.AreSpatialBoundsHeld || IsBoundingBoxDirty(entity)))
        {
            entity.AreSpatialBoundsHeld = false;
            RefreshSpatialBoundsFromEntity(entity);
        }
    }

    /// <summary>
    /// Moves an entity in the spatial index now and holds it there, for an owner that knows better than the logic state where the
    /// entity is drawn (between two steps of a render clock, ADR-0378): neither the updates nor a change of origin replaces
    /// <paramref name="bounds"/> with the box of the logic, until the next call or <see cref="RefreshSpatialBounds"/>. Does nothing for
    /// an entity posed in the frame of a view. Allocates nothing.
    /// </summary>
    internal void HoldSpatialBounds(Entity entity, BoundingBox bounds)
    {
        if (!IsViewEntity(entity))
        {
            entity.AreSpatialBoundsHeld = true;
            SetSpatialBounds(entity, bounds, Entity.IsUnusableBounds(bounds));
        }
    }

    /// <summary>Queues an entity to be moved in the spatial index by the update, once however often it is marked. Allocates nothing
    /// once the queue has its size.</summary>
    internal void QueueSpatialRefresh(Entity entity)
    {
        if (!ReferenceEquals(entity.SpatialRefreshWorld, this))
        {
            entity.SpatialRefreshWorld = this;
            _spatialRefreshQueue.Add(entity);
        }
    }

    private void ClearSpatialRefreshQueue()
    {
        for (int index = 0; index < _spatialRefreshQueue.Count; index++)
        {
            if (ReferenceEquals(_spatialRefreshQueue[index].SpatialRefreshWorld, this))
            {
                _spatialRefreshQueue[index].SpatialRefreshWorld = null;
            }
        }

        _spatialRefreshQueue.Clear();
    }

    //  Moves the queued entities in the spatial index; an entity marked while this runs waits for the next call.
    private void RefreshQueuedSpatialBounds()
    {
        int count = _spatialRefreshQueue.Count;
        for (int index = 0; index < count; index++)
        {
            Entity entity = _spatialRefreshQueue[index];

            // An entity that left this world since it was queued, or entered another one, is not ours to move.
            if (!ReferenceEquals(entity.SpatialRefreshWorld, this))
            {
                continue;
            }

            entity.SpatialRefreshWorld = null;
            if (!ReferenceEquals(entity.ListingWorld, this))
            {
                continue;
            }

            // An entity is queued again only when one of its boxes goes from read to changed: one that is not read here has
            // its marks cleared, or it would never be queued again. A destroyed entity is read like another one, as it can be
            // reactivated before the world removes it; one not entered yet has no box to read.
            if (!IsIndexed(entity) || entity.AreSpatialBoundsHeld || IsViewEntity(entity))
            {
                entity.ClearBoundingBoxDirty();
            }
            else if (IsBoundingBoxDirty(entity))
            {
                RefreshSpatialBoundsFromEntity(entity);
            }
        }

        _spatialRefreshQueue.RemoveRange(0, count);
    }

    private static bool IsIndexed(Entity entity) => entity.SpatialIndex != null || entity.IsSpatiallyUnbounded;

    private void RefreshSpatialBoundsFromEntity(Entity entity)
    {
        BoundingBox bounds = entity.GetVisibilityBounds(out bool isUnusable, out Entity unusableChild);
        SetSpatialBounds(entity, bounds, isUnusable, unusableChild);
    }

    //  The index only ever receives boxes it can place; an entity without one waits in _unboundedEntities (ADR-0573).
    private void SetSpatialBounds(Entity entity, in BoundingBox bounds, bool isUnusable, Entity unusableChild = null)
    {
        BoundingBox placed = Placeable(in bounds);
        if (!entity.IsSpatiallyUnbounded)
        {
            if (!isUnusable)
            {
                if (SpatialServices.WorldIndex.Move(entity, placed))
                {
                    FrameProfiler.Count(FrameCounter.ReindexedEntities, 1);
                }
            }
            else if (SpatialServices.WorldIndex.Remove(entity))
            {
                AddUnbounded(entity, unusableChild);
            }
        }
        else if (!isUnusable)
        {
            entity.IsSpatiallyUnbounded = false;
            _unboundedEntities.Remove(entity);
            SpatialServices.WorldIndex.Add(entity, placed);
            FrameProfiler.Count(FrameCounter.ReindexedEntities, 1);
        }

        entity.ClearBoundingBoxDirty();
    }

    //  An inverted box means "empty" and is no defect, but the index takes finite boxes only: it is stored as a point.
    private static BoundingBox Placeable(in BoundingBox bounds)
        => bounds.Min.X <= bounds.Max.X && bounds.Min.Y <= bounds.Max.Y && bounds.Min.Z <= bounds.Max.Z ? bounds : new BoundingBox();

    private void AddUnbounded(Entity entity, Entity unusableChild)
    {
        entity.IsSpatiallyUnbounded = true;
        _unboundedEntities.Add(entity);

        // Once per entity, and never each frame: a position that is not a number is marked again by every update.
        if (_warnedUnboundedEntities.Add(entity.Id))
        {
            Logs.WriteWarning(
                $"Entity '{entity.Name}' has bounds that are not finite (NaN or infinite position, scale or size)"
                + (unusableChild == null ? ". " : $", from its child entity '{unusableChild.Name}'. ")
                + "It stays out of the spatial index and is drawn in every view until its bounds are finite again.");
        }
    }

    public void RemoveEntity(Entity entity)
    {
        entity.Destroy();
    }

    /// <summary>
    /// Moves <paramref name="entities"/> by <paramref name="offset"/> in one frame, as a change of origin: the group is
    /// translated as a whole, whatever its members were doing, and what is not in the group does not move (ADR-0323).
    /// The root component of each entity is translated and the spatial index is updated, static entities included. An
    /// entity listed with one of its ancestors follows that ancestor and is not translated a second time; a child entity
    /// of a member follows it too, without being listed.
    /// <para>
    /// The call has three modes. Outside <see cref="Update(FrameTime)"/> the shift is applied at once. During it (the
    /// normal case: a component, a proxy, a mode or a system moves the group) the request is queued and applied at the
    /// end of the update, after the loop over the entities, so that no code ever sees the group moved half way through an
    /// update; the queued requests are applied in the order they were made. During a step of the physics engine, whose
    /// callbacks cannot move bodies, the call is refused.
    /// </para>
    /// </summary>
    /// <param name="entities">The entities to move; the list is copied, the caller may change it afterwards.</param>
    /// <param name="offset">The translation, in world units.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entities"/> is null or holds a null entity.</exception>
    /// <exception cref="ArgumentException"><paramref name="offset"/> is not finite, or an entity is not in this world.</exception>
    /// <exception cref="InvalidOperationException">The call comes from a step of the physics engine.</exception>
    public void ShiftEntities(IReadOnlyList<Entity> entities, Vector3 offset)
    {
        ArgumentNullException.ThrowIfNull(entities);

        if (!float.IsFinite(offset.X) || !float.IsFinite(offset.Y) || !float.IsFinite(offset.Z))
        {
            throw new ArgumentException($"The offset of a shift must be finite, got {offset}.", nameof(offset));
        }

        if (PhysicsWorld is CasaEngine.Framework.Application.Components.Physics.PhysicsWorld { IsStepping: true })
        {
            throw new InvalidOperationException(
                $"World '{Name}': entities cannot be shifted during a step of the physics engine. Ask for the shift from " +
                "an update instead: it is applied at the end of the update, before the next physics step.");
        }

        var copy = new Entity[entities.Count];
        for (int i = 0; i < copy.Length; i++)
        {
            Entity entity = entities[i] ?? throw new ArgumentNullException(nameof(entities), "The group of a shift holds a null entity.");
            if (!ReferenceEquals(entity.World, this))
            {
                throw new ArgumentException($"Entity '{entity.Name}' is not in world '{Name}', so it cannot be shifted with it.", nameof(entities));
            }

            copy[i] = entity;
        }

        if (copy.Length == 0 || offset == Vector3.Zero)
        {
            return;
        }

        if (_isUpdating)
        {
            _pendingEntityShifts.Add(new PendingEntityShift(copy, offset));
            return;
        }

        ApplyEntityShift(copy, offset);
    }

    private void ApplyPendingEntityShifts()
    {
        if (_pendingEntityShifts.Count == 0)
        {
            return;
        }

        // Taken out of the queue first: a failing shift is not played again at the next update.
        var pending = _pendingEntityShifts.ToArray();
        _pendingEntityShifts.Clear();

        for (int i = 0; i < pending.Length; i++)
        {
            ApplyEntityShift(pending[i].Entities, pending[i].Offset);
        }
    }

    private void ApplyEntityShift(Entity[] entities, Vector3 offset)
    {
        var group = new HashSet<Entity>(entities);
        var shifted = false;
        HashSet<Entity> translated = null;

        foreach (var entity in group)
        {
            // An entity that left the world since the request has nothing to move; one under a member moves with it; the pose
            // of a view entity does not depend on the origin of the world.
            if (!ReferenceEquals(entity.World, this) || entity.ToBeRemoved || entity.RootComponent == null || HasAncestorIn(entity, group) || IsViewEntity(entity))
            {
                continue;
            }

            // A translation of the root moves the whole entity, its child components and its child entities. Position, not
            // LocalPosition: the root of a child entity shifted without its parent moves by the same world vector as its bodies.
            entity.RootComponent.Position += offset;
            shifted = true;
            translated ??= new HashSet<Entity>();
            CollectWithDescendants(entity, translated);

            // Only the entities of the world's list are in the index; a child entity is covered by its root entity, which is
            // updated when a child is shifted alone too. Bounds held by an owner stay: a render clock draws the entity where it
            // was until its next step.
            Entity root = entity.FindBoundsOwner();
            if (IsIndexed(root) && !root.AreSpatialBoundsHeld && !IsViewEntity(root))
            {
                RefreshSpatialBoundsFromEntity(root);
            }
        }

        if (!shifted)
        {
            return;
        }

        // Every transform is translated before any component is told: a component that looks the world up again at its new
        // place (the character controller) reads the final positions of the whole group (ADR-0323).
        foreach (var entity in translated)
        {
            entity.NotifyShifted(offset);
        }

        RuntimeSystems.CharacterMotion.ShiftMoveToRequests(translated, offset);

        for (int i = 0; i < _poseFollowers.Count; i++)
        {
            _poseFollowers[i].OnShifted(translated, offset);
        }
    }

    private static void CollectWithDescendants(Entity entity, HashSet<Entity> set)
    {
        if (!set.Add(entity))
        {
            return;
        }

        var children = entity.ChildList;
        for (int i = 0; i < children.Count; i++)
        {
            CollectWithDescendants(children[i], set);
        }
    }

    private static bool HasAncestorIn(Entity entity, HashSet<Entity> group)
    {
        for (var ancestor = entity.Parent; ancestor != null; ancestor = ancestor.Parent)
        {
            if (group.Contains(ancestor))
            {
                return true;
            }
        }

        return false;
    }

    public void SetGameplayMode(GameplayMode mode)
    {
        ArgumentNullException.ThrowIfNull(mode);

        GameplayModeRunner.Start(mode, new GameplayContext(this, GameplayModeRunner.Events));
    }

    /// <summary>
    /// Releases what an entity's components own, for an entity this world is throwing away: every entity when
    /// the world is cleared (<see cref="ClearEntities"/>, whose callers tear the world down or reload the world
    /// asset over itself), an entity removed during play once it was <c>Destroy</c>ed (the removal in
    /// <see cref="Update(FrameTime)"/>), and, since ADR-0248, every other way an entity leaves the world:
    /// <see cref="RemoveEntityImmediate"/> (the editor's delete) and the removal of a child entity from an
    /// entity of the world (<see cref="OnEntityChildRemoved"/>, which a destroyed child reaches at the next update).
    ///
    /// The whole tree is detached (ADR-0037): the root component, which is kept apart from the entity's
    /// component list and whose <c>Detach</c> cascades to the scene components under it; the other
    /// components; and the child entities, recursively. Each component is detached once: one that is no
    /// longer attached (no owner) is skipped. Before this, only the component list was detached, so a tile
    /// map placed as the root component - the Alundra port places it there - never released anything.
    ///
    /// <c>Entity.Destroy</c> only raises flags - it never detaches - so before this, a component holding
    /// GPU or engine resources kept them for the lifetime of the process. That is what
    /// <c>TileMapComponent</c> does with its per-chunk vertex and index buffers: they are built lazily on
    /// the first draw of each world, released only from <c>InitializeWithWorld</c> and <c>Detach</c>, and
    /// a world switch builds fresh components, so the previous map's buffers became unreachable while
    /// staying registered on the graphics device. Several map changes in, allocation degrades and the
    /// tile draw abandons whole chunks - silently, since none of its three bail-out paths logs - which
    /// shows up as growing black patches over the map. Animated sprites, character controllers and sound
    /// emitters all override <c>Detach</c> for their own resources too, so this covers the family rather
    /// than one symptom.
    ///
    /// Since ADR-0255 every exit gives <c>OnDisable</c> to the active components first (<see cref="Entity.BeginLeaving"/>,
    /// children before parents), then calls this: <c>OnDisable</c> always precedes <c>Detach</c>.
    ///
    /// Ordering: this runs while the physics world and the runtime systems are still alive
    /// (<see cref="Clear"/> disposes them after <see cref="ClearEntities"/>), which is what
    /// <c>TileMapComponent.Detach</c> needs to remove its collision objects.
    /// </summary>
    private static void DetachComponentsOfDiscardedEntity(Entity entity, bool tolerateFailures = false)
    {
        DetachIfAttached(entity.RootComponent, tolerateFailures);

        // Snapshot: Detach may mutate the entity's own component collection.
        var components = entity.AttachedComponents.ToArray();
        for (var index = 0; index < components.Length; index++)
        {
            DetachIfAttached(components[index], tolerateFailures);
        }

        var children = entity.ChildList.ToArray();
        for (var index = 0; index < children.Length; index++)
        {
            DetachComponentsOfDiscardedEntity(children[index], tolerateFailures);
        }
    }

    // tolerateFailures: the rollback of a failed entry (ADR-0251) already has an exception to report; a Detach that
    // throws on a half-entered component is logged so the other components are still detached and the first
    // exception is the one that goes up.
    private static void DetachIfAttached(EntityComponent component, bool tolerateFailures)
    {
        if (component?.Owner == null)
        {
            return;
        }

        if (!tolerateFailures)
        {
            component.Detach();
            return;
        }

        try
        {
            component.Detach();
        }
        catch (Exception e)
        {
            Logs.WriteException(e);
        }
    }

    public void ClearEntities(bool clearReferences = false)
    {
        _clearDepth++;
        try
        {
            ClearEntitiesCore(clearReferences);
        }
        finally
        {
            _clearDepth--;
        }
    }

    private void ClearEntitiesCore(bool clearReferences)
    {
        // One entity that fails to leave does not keep the others: the first error comes back once the world is empty.
        ExceptionDispatchInfo firstError = null;
        foreach (var entity in _entities)
        {
            // The exit comes first (ADR-0255): Destroy disables the entity, which gives OnDisable to its active
            // components, children first; the phase becomes leaving; then the world lets the entity go and its
            // components are detached.
            try
            {
                entity.Destroy();
                entity.BeginLeaving();
                MessageBus.UnregisterEntity(entity);
                UnsubscribeEntityTree(entity);
                DetachComponentsOfDiscardedEntity(entity);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                if (firstError == null)
                {
                    firstError = ExceptionDispatchInfo.Capture(exception);
                }
                else
                {
                    Logs.WriteError($"The entity '{entity.Name}' failed to leave the world: {exception.Message}");
                }

                MessageBus.UnregisterEntity(entity);
                UnsubscribeEntityTree(entity);
            }

            ReleaseListing(entity);
        }

        foreach (var entity in _baseObjectsToAdd)
        {
            ReleaseListing(entity);
        }

        _entities.Clear();
        _baseObjectsToAdd.Clear();
        Solids.Clear();
        _viewBackgrounds.Clear();
        _destroyedChildEntities.Clear();
        SpatialServices.WorldIndex.Clear();
        ClearSpatialRefreshQueue();
        for (int index = 0; index < _unboundedEntities.Count; index++)
        {
            _unboundedEntities[index].IsSpatiallyUnbounded = false;
        }

        _unboundedEntities.Clear();
        _warnedUnboundedEntities.Clear();
        _alwaysDrawnComponents.Clear();
        _observedEntities.Clear();
        _warnedPolicyEntities.Clear();
        // The world time runs on after a clear: the delays asked from now on count from it.
        MessageBus.Reset(ScaledTime);
        PolicyDiagnostics = EntityPolicyDiagnosticsSnapshot.Empty;

        if (clearReferences)
        {
            _entityReferences.Clear();
        }

        EntitiesClear?.Invoke(this, EventArgs.Empty);
        EntitiesCleared?.Invoke(this, EventArgs.Empty);

        firstError?.Throw();
    }

    public void LoadContent(CasaEngineGame game)
    {
        Game = game;
        IsCleared = false;
        InitializePhysicsWorldContext();
        LoadContent(AssetCatalog.IsLoaded);
        game.RuntimeContext?.WorldContentLoaded?.Invoke(this);
    }

    private void InitializePhysicsWorldContext()
    {
        DisposePhysicsWorldContext();
        PhysicsWorld = Game.PhysicsSystemComponent.GetOrCreateContext(this);
    }

    private void DisposePhysicsWorldContext()
    {
        if (Game?.PhysicsSystemComponent == null)
        {
            return;
        }

        Game.PhysicsSystemComponent.ReleaseContext(this);
        PhysicsWorld = null!;
    }

    private void LoadContent(bool withReference)
    {
        LoadPlayerStartupSettings();

        if (withReference)
        {
            foreach (var entityReference in _entityReferences)
            {
                LoadFromEntityReference(entityReference);
            }
        }

        //after everything initialized entities are added
        InternalAddEntities();

        ConnectPlayerControllerInputs();

        if (ExecutionPolicy.InitializePlayerControllers)
        {
            InitializePlayerControllers();
        }

        CreateGameplayProxy();

        if (ExecutionPolicy.InitializeGameplayOnLoad)
        {
            // The entities the world script makes appear are created under the same tolerance as the rest.
            using var tolerance = OpenScriptTypeResolutionTolerance();
            GameplayProxy?.Initialize(null);
            GameplayProxy?.InitializeWithWorld(this);
        }

        //Maybe GameplayProxy.InitializeWithWorld() will add some entities
        //TODO : check if we have to do it only once just here
        InternalAddEntities();
    }

    /// <summary>For a world that is closed for good, before its script assembly is unloaded.</summary>
    internal void ReleaseGameplayProxy() => GameplayProxy = null;

    //internal so tests can drive proxy creation without a full game behind the world
    internal void CreateGameplayProxy()
    {
        if (string.IsNullOrWhiteSpace(GameplayProxyClassName))
        {
            return;
        }

        using var tolerance = OpenScriptTypeResolutionTolerance();
        GameplayProxy = ElementFactory.CreateScriptObject<GameplayProxy>(GameplayProxyClassName, "script_class_name", this);

        if (GameplayProxy != null && _gameplayProxyState != null
            && string.Equals(GameplayProxyStateClassName, GameplayProxyClassName, StringComparison.Ordinal))
        {
            // A copy: the next save uses the loaded state as it is (ADR-0543).
            GameplayProxy.Load((JObject)_gameplayProxyState.DeepClone());
        }
    }

    /// <summary>
    /// Acquires the world's player startup settings through a handle held for the world's lifetime
    /// (ADR-0037) and given back in <see cref="Clear"/>. Any previously held settings are released
    /// first, so a world reloaded over itself does not leak the earlier handle. Public so the editor
    /// reloads the settings after changing the world's game mode.
    /// </summary>
    public void LoadPlayerStartupSettings()
    {
        ReleasePlayerStartupSettings();

        if (PlayerStartupSettingsAssetId != Guid.Empty)
        {
            _playerStartupSettingsHandle = Game.AssetContentManager.Acquire<PlayerStartupSettings>(PlayerStartupSettingsAssetId);
            PlayerStartupSettings = _playerStartupSettingsHandle.Asset;
        }
        else
        {
            PlayerStartupSettings = new PlayerStartupSettings();
        }
    }

    /// <summary>Gives back the player startup settings handle acquired by <see cref="LoadPlayerStartupSettings"/>,
    /// if any. Internal so tests can drive it without a full game behind the world.</summary>
    internal void ReleasePlayerStartupSettings()
    {
        _playerStartupSettingsHandle?.Dispose();
        _playerStartupSettingsHandle = null;
        PlayerStartupSettings = new PlayerStartupSettings();
    }

    private void InitializePlayerControllers()
    {
        if (PlayerStartupSettings.DefaultPawnAssetId == Guid.Empty)
        {
            return;
        }

        var playerIndices = CollectLocalPlayerIndices(_entities);
        foreach (var playerIndex in playerIndices)
        {
            var pawn = SpawnEntity<Entity>(PlayerStartupSettings.DefaultPawnAssetId);
            CreateLocalPlayerController(playerIndex, pawn, FindPlayerStart(_entities, playerIndex));
        }

        InternalAddEntities();
    }

    /// <summary>
    /// Collects the distinct <see cref="PlayerIndex"/> values declared by the
    /// <see cref="PlayerStartComponent"/>s among <paramref name="entities"/>, sorted ascending.
    /// Returns a list containing only <see cref="PlayerIndex.One"/> when none are found.
    /// </summary>
    internal static IReadOnlyList<PlayerIndex> CollectLocalPlayerIndices(IReadOnlyList<Entity> entities)
    {
        var playerIndices = new List<PlayerIndex>();

        for (int i = 0; i < entities.Count; i++)
        {
            var playerStartComponent = entities[i].GetComponent<PlayerStartComponent>();
            if (playerStartComponent == null)
            {
                continue;
            }

            if (!playerIndices.Contains(playerStartComponent.PlayerIndex))
            {
                playerIndices.Add(playerStartComponent.PlayerIndex);
            }
        }

        if (playerIndices.Count == 0)
        {
            playerIndices.Add(PlayerIndex.One);
            return playerIndices;
        }

        playerIndices.Sort((a, b) => ((int)a).CompareTo((int)b));
        return playerIndices;
    }

    /// <summary>
    /// Finds the first <see cref="PlayerStartComponent"/> among <paramref name="entities"/> whose
    /// <see cref="PlayerStartComponent.PlayerIndex"/> matches <paramref name="playerIndex"/>, or null.
    /// </summary>
    internal static PlayerStartComponent FindPlayerStart(IReadOnlyList<Entity> entities, PlayerIndex playerIndex)
    {
        for (int i = 0; i < entities.Count; i++)
        {
            var playerStartComponent = entities[i].GetComponent<PlayerStartComponent>();
            if (playerStartComponent != null && playerStartComponent.PlayerIndex == playerIndex)
            {
                return playerStartComponent;
            }
        }

        return null;
    }

    /// <summary>
    /// Adds a player controller made by game code: it gets the input of its player and, when this world is the current world,
    /// a view of the game, like a controller the engine creates. Set <see cref="PlayerController.Player"/> before: it gives the
    /// player. A controller added before the world loads is connected when it loads; the controllers of the default pawn are
    /// created all the same, whatever was added. The pawn is up to the caller (<see cref="Controller.Possess"/>).
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="playerController"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The controller is already in this world.</exception>
    public void AddPlayerController(PlayerController playerController)
    {
        ArgumentNullException.ThrowIfNull(playerController);

        if (_playerControllers.Contains(playerController))
        {
            throw new InvalidOperationException($"The player controller is already in the world '{Name}'.");
        }

        _playerControllers.Add(playerController);
        ConnectPlayerControllerInput(playerController);
        AssignViewsToPlayers();
    }

    /// <summary>
    /// Removes a player controller: it leaves its pawn, its input and its view. The pawn stays in the world. Returns false when
    /// the controller is not in this world.
    /// </summary>
    public bool RemovePlayerController(PlayerController playerController)
    {
        if (playerController == null || !_playerControllers.Remove(playerController))
        {
            return false;
        }

        ReleasePlayerController(playerController);
        AssignViewsToPlayers();
        return true;
    }

    /// <summary>Removes every player controller of this world, as <see cref="RemovePlayerController"/> does for one.</summary>
    public void ClearPlayerControllers()
    {
        while (_playerControllers.Count > 0)
        {
            var playerController = _playerControllers[^1];
            _playerControllers.RemoveAt(_playerControllers.Count - 1);
            ReleasePlayerController(playerController);
        }
    }

    private void ReleasePlayerController(PlayerController playerController)
    {
        playerController.UnPossess();
        playerController.Input = null;
        playerController.AssignedViewId = ViewId.Empty;
        playerController.UIView = null;

        // The other worlds of the game do not own the assignment of the players.
        if (IsCurrentWorld)
        {
            Game.InputComponent?.InputRouter?.UnassignPlayer(playerController.PlayerIndex);
        }
    }

    /// <summary>Gives their input to the controllers added while the world had no game. Internal so that a test can run it.</summary>
    internal void ConnectPlayerControllerInputs()
    {
        foreach (var playerController in _playerControllers)
        {
            ConnectPlayerControllerInput(playerController);
        }
    }

    private void ConnectPlayerControllerInput(PlayerController playerController)
    {
        if (playerController.Input == null && Game?.InputComponent != null)
        {
            playerController.Input = new PlayerInput(playerController, Game.InputComponent);
        }
    }

    private bool IsCurrentWorld => Game?.GameManager != null && ReferenceEquals(Game.GameManager.CurrentWorld, this);

    private void AssignViewsToPlayers()
    {
        if (IsCurrentWorld)
        {
            Game.GameManager.SyncPlayerViewAssignments();
        }
    }

    internal PlayerController CreateLocalPlayerController(PlayerIndex playerIndex, Entity pawn, PlayerStartComponent playerStart)
    {
        // Empty = the engine's PlayerController, created by code; otherwise the full name of a class of the
        // gameplay assembly (ADR-0075). The controller is not created in the editor preview, so no tolerance here.
        var playerController = string.IsNullOrWhiteSpace(PlayerStartupSettings.PlayerControllerClass)
            ? new PlayerController()
            : ElementFactory.CreateScriptObject<PlayerController>(PlayerStartupSettings.PlayerControllerClass, "player_controller_class", PlayerStartupSettings);
        playerController.Player = new LocalPlayer { ControllerId = playerIndex };
        playerController.Possess(pawn);
        AddPlayerController(playerController);

        if (playerStart != null)
        {
            pawn.RootComponent?.LocalTransform.CopyFrom(playerStart.LocalTransform);
        }

        return playerController;
    }

    public CameraComponent CreateDefaultCamera()
    {
        var entityCamera = new Entity();
        var camera = new PerspectiveCameraComponent();
        entityCamera.RootComponent = camera;
        camera.SetPositionAndTarget(Vector3.Forward * -10, Vector3.Zero);

        entityCamera.Initialize();
        entityCamera.InitializeWithWorld(this);
        Logs.WriteWarning($"No camera found in the world {Name}. Create default one");

        return camera;
    }

    private void LoadFromEntityReference(EntityReference entityReference)
    {
        entityReference.Load(Game.AssetContentManager);
        AddEntity(entityReference.Entity);
    }

    public void BeginPlay()
    {
        if (!ExecutionPolicy.RunBeginPlay)
        {
            return;
        }

        StartGameplayModeAsset();

        // From here an entity that becomes active begins play at its activation: entities added later, children, entities
        // that were disabled now (ADR-0258).
        HasBegunPlay = true;

        // A callback that throws does not stop the others: every active entity begins, then the first exception goes up
        // and the startup cutscene is not started.
        System.Runtime.ExceptionServices.ExceptionDispatchInfo failure = null;

        if (GameplayProxy != null)
        {
            GameplayProxy.EndPlaySent = false;

            try
            {
                GameplayProxy.OnBeginPlay(this);
            }
            catch (Exception exception)
            {
                failure = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception);
            }
        }

        // Index loop: a callback may add an entity; one that enters during the loop has begun at its activation.
        for (var index = 0; index < _entities.Count; index++)
        {
            try
            {
                _entities[index].BeginPlayActiveTree();
            }
            catch (Exception exception)
            {
                EntityComponent.KeepFirstFailure(ref failure, exception);
            }
        }

        failure?.Throw();

        StartStartupCutscene();
    }

    private void StartStartupCutscene()
    {
        if (StartupCutsceneAssetId == Guid.Empty)
        {
            return;
        }

        CutsceneAsset cutscene;
        try
        {
            // ADR-0037: a cutscene is read as a copy that the director's play owns.
            cutscene = Game.AssetContentManager.LoadCopy<CutsceneAsset>(StartupCutsceneAssetId);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException(
                $"World '{Name}': cannot load the startup cutscene with asset id '{StartupCutsceneAssetId}'. {exception.Message}",
                exception);
        }

        CutsceneDirector.Play(cutscene);

        CutsceneDebugSnapshot snapshot = CutsceneDirector.GetDebugSnapshot();
        if (snapshot.State == CutsceneRuntimeState.Invalid)
        {
            var messages = new System.Text.StringBuilder();
            for (int index = 0; index < snapshot.ValidationMessages.Count; index++)
            {
                CutsceneValidationMessage message = snapshot.ValidationMessages[index];
                messages.Append(" | ").Append(message.Severity).Append(' ').Append(message.Path).Append(": ").Append(message.Message);
            }

            Logs.WriteError($"World '{Name}': the startup cutscene '{cutscene.Name}' ({StartupCutsceneAssetId}) is invalid and was not played.{messages}");
        }
    }

    private void StartGameplayModeAsset()
    {
        if (GameplayModeAssetId == Guid.Empty)
        {
            return;
        }

        // ADR-0037: only the CreateMode call needs the asset; the created GameplayMode owns whatever it
        // needs afterwards, so the handle is not held past this method.
        using var gameplayModeAssetHandle = Game.AssetContentManager.Acquire<GameplayModeAsset>(GameplayModeAssetId);
        GameplayMode mode = gameplayModeAssetHandle.Asset.CreateMode();

        if (mode != null)
        {
            SetGameplayMode(mode);
        }
    }

    public void Update(float elapsedTime)
    {
        Update(FrameTime.FromElapsedTime(elapsedTime, UpdateSequence + 1L));
    }

    public void Update(FrameTime frameTime)
    {
        _isUpdating = true;
        try
        {
            UpdateBody(frameTime);
        }
        finally
        {
            _isUpdating = false;
        }

        // ADR-0323: a shift asked from the code that ran above lands here, after the entity loop and the proxy, so it never
        // cuts an update in two; the physics step and the render that follow see the entities at their new place.
        ApplyPendingEntityShifts();

        // ADR-0585: what moved a tile map during this update is done moving; the physics steps after the world.
        FollowMovedTileMaps();
    }

    /// <summary>A dynamic component updated in this frame: its pose is written again after the step (ADR-0499).</summary>
    internal void QueueDynamicPoseWrite(PhysicsBaseComponent component) => _dynamicPoseWrites.Add(component);

    /// <summary>
    /// Something posed from an entity in this frame, to be posed again if a dynamic body moves in the step (ADR-0499). Followers
    /// are applied in the order they were first queued.
    /// </summary>
    internal void QueuePoseFollower(IPhysicsPoseFollower follower)
    {
        if (!_poseFollowers.Contains(follower))
        {
            _poseFollowers.Add(follower);
        }
    }

    /// <summary>True when the last <see cref="ApplySteppedBodyPoses"/> moved this component (ADR-0499).</summary>
    internal bool WasMovedByStep(SceneComponent component) => component != null && component.PhysicsPoseStamp == _poseStamp;

    /// <summary>
    /// Writes the pose of the dynamic bodies to their entities after the step of the physics, so that the frame that is drawn
    /// shows what the physics holds: what hangs under a written component derives its values again, those entities are moved
    /// in the spatial index and the followers are applied again (ADR-0499). Does nothing when nothing moved. Allocates nothing.
    /// </summary>
    internal void ApplySteppedBodyPoses()
    {
        bool moved = false;
        _poseStamp++;
        SortPoseWritesByDepth();
        for (int i = 0; i < _dynamicPoseWrites.Count; i++)
        {
            var component = _dynamicPoseWrites[i];
            if (component.Owner?.World != this || !component.WriteSteppedBodyPose())
            {
                continue;
            }

            moved = true;
            var entity = component.Owner;
            MoveSubtree(component.Parent);
            MoveChildEntitiesUnder(entity, component.Parent);
            entity = entity.FindBoundsOwner();
            if (IsIndexed(entity) && !entity.AreSpatialBoundsHeld && IsBoundingBoxDirty(entity) && !IsViewEntity(entity))
            {
                RefreshSpatialBoundsFromEntity(entity);
            }
        }

        _dynamicPoseWrites.Clear();

        if (moved)
        {
            for (int i = 0; i < _poseFollowers.Count; i++)
            {
                _poseFollowers[i].FollowPhysicsPose();
            }
        }

        _poseFollowers.Clear();
    }

    // Counting sort by depth: stable and linear, and its buffers only grow. A queue already in order, the usual case, is left
    // as it is.
    private void SortPoseWritesByDepth()
    {
        int count = _dynamicPoseWrites.Count;
        int maxDepth = 0;
        int previousDepth = 0;
        bool ordered = true;
        for (int i = 0; i < count; i++)
        {
            var component = _dynamicPoseWrites[i];
            int depth = 0;
            for (var parent = component.SpatialParent; parent != null; parent = parent.SpatialParent)
            {
                depth++;
            }

            component.PoseDepth = depth;
            ordered &= depth >= previousDepth;
            previousDepth = depth;
            maxDepth = Math.Max(maxDepth, depth);
        }

        if (ordered)
        {
            return;
        }

        if (_poseDepthSlots.Length <= maxDepth)
        {
            _poseDepthSlots = new int[Math.Max(maxDepth + 1, _poseDepthSlots.Length * 2)];
        }

        Array.Clear(_poseDepthSlots, 0, maxDepth + 1);
        for (int i = 0; i < count; i++)
        {
            _poseDepthSlots[_dynamicPoseWrites[i].PoseDepth]++;
        }

        // From the number of components of each depth to the first slot of that depth.
        int start = 0;
        for (int depth = 0; depth <= maxDepth; depth++)
        {
            int ofDepth = _poseDepthSlots[depth];
            _poseDepthSlots[depth] = start;
            start += ofDepth;
        }

        _unorderedPoseWrites.AddRange(_dynamicPoseWrites);
        for (int i = 0; i < count; i++)
        {
            var component = _unorderedPoseWrites[i];
            _dynamicPoseWrites[_poseDepthSlots[component.PoseDepth]++] = component;
        }

        _unorderedPoseWrites.Clear();
    }

    private void MoveSubtree(SceneComponent component)
    {
        if (!component.IsActiveInWorld)
        {
            return;
        }

        component.PhysicsPoseStamp = _poseStamp;
        component.OnMovedByPhysics();
        for (int i = 0; i < component.Children.Count; i++)
        {
            MoveSubtree(component.Children[i]);
        }
    }

    // The child entities that hang under the moved component, and theirs.
    private void MoveChildEntitiesUnder(Entity entity, SceneComponent moved)
    {
        var children = entity.ChildList;
        for (int i = 0; i < children.Count; i++)
        {
            var child = children[i];
            var attachment = child.ParentSpaceComponent;
            while (attachment != null && attachment != moved)
            {
                attachment = attachment.Parent;
            }

            if (attachment == moved && child.RootComponent != null)
            {
                MoveSubtree(child.RootComponent);
                MoveChildEntitiesUnder(child, child.RootComponent);
            }
        }
    }

    private void UpdateBody(FrameTime frameTime)
    {
        UpdateSequence++;
        _dynamicPoseWrites.Clear();
        _poseFollowers.Clear();

        float elapsedTime = frameTime.DeltaTime;
        _updatingSeconds = 0.0f;
        if (float.IsFinite(elapsedTime) && elapsedTime > 0.0f)
        {
            _updatingSeconds = elapsedTime;
            ScaledTime += elapsedTime;
        }

        // ADR-0350: the render interpolation clocks advance before anything of the update can commit a step.
        RuntimeSystems.AdvanceRenderInterpolationClocks(frameTime);
        GameplayModeRunner.Update(frameTime);

        var diagnosticsBuilder = new EntityPolicyDiagnosticsBuilder(this);
        bool invalidateOnDemandViews = false;

        InternalAddEntities();
        // Delayed messages reach their receivers on the scaled time of the world, the entities that just entered included.
        MessageBus.DispatchDueMessages(ScaledTime);
        SpatialServices.SteeringIndex.PrepareForWorldUpdate();
        SpatialServices.NeighborhoodService.PrepareForWorldUpdate();
        FrameProfiler.Begin("systems");
        RuntimeSystems.Update(frameTime);
        FrameProfiler.End();

        // One step for all the entities, their scripts and animations included: never one step per object.
        FrameProfiler.Begin("entities");

        // An entity can enter during this loop (a script that plays a visual effect enters the entities of its elements at once,
        // AddRuntimeEntityImmediate): the loop walks the entities that were there when it began, the new ones are updated
        // from the next update.
        var entityCountAtStart = _entities.Count;
        _entitiesToRemove.Clear();
        for (var entityIndex = 0; entityIndex < entityCountAtStart && entityIndex < _entities.Count; entityIndex++)
        {
            var entity = _entities[entityIndex];
            if (entity.ToBeRemoved)
            {
                _entitiesToRemove.Add(entity);
                RemoveFromSpacePartitioning(entity);
            }
            else
            {
                ResolvedEntityPolicies runtimePolicies = EntityPolicyResolver.ResolveRuntimePolicies(entity);
                diagnosticsBuilder.Record(entity, runtimePolicies);
                invalidateOnDemandViews |= runtimePolicies.RequiresOnDemandViewInvalidation;

                // ADR-0256: an inactive entity (disabled, not entered, leaving, world asleep) is not updated; it is not counted
                // as updated, and a conditional update request waits for it to be active again.
                if (runtimePolicies.ShouldUpdateThisFrame && entity.IsActiveInWorld)
                {
                    entity.Update(elapsedTime);
                    entity.Policies.ClearConditionalUpdateRequest();
                    diagnosticsBuilder.MarkUpdated();
                }
            }
        }

        foreach (var entity in _entitiesToRemove)
        {
            // Destroy has already disabled the entity, so its components got OnDisable; the phase is leaving from here.
            entity.BeginLeaving();
            entity.StopAllOwnedCoroutines();
            MessageBus.UnregisterEntity(entity);
            UnsubscribeEntityTree(entity);
            _entities.Remove(entity);
            ReleaseListing(entity);
            NotifyEntityRemovedRecursive(entity);

            // ADR-0037: a destroyed entity gives back what its components hold, as it would at world teardown.
            DetachComponentsOfDiscardedEntity(entity);
        }

        _entitiesToRemove.Clear();
        RemoveDestroyedChildEntities();

        RefreshQueuedSpatialBounds();
        PolicyDiagnostics = diagnosticsBuilder.Build();
        FrameProfiler.End();

        // ADR-0355 P7: the camera shots are posed after every entity of this update.
        RuntimeSystems.PoseCameraShots(frameTime);

        if (invalidateOnDemandViews)
        {
            InvalidateOnDemandViews();
        }

        if (ExecutionPolicy?.UpdateGameplayScripts ?? false)
        {
            if (GameplayProxy != null)
            {
                FrameProfiler.Begin("world_script");
                GameplayProxy.Update(elapsedTime);
                FrameProfiler.End();
            }
        }
    }

    //  The components whose bounds make the bounds of the entity (Entity.GetBoundingBox): the root, the entity
    //  components, and their descendants outside physics (ADR-0152).
    private bool IsBoundingBoxDirty(Entity actor)
    {
        if (actor.AreChildEntitiesChanged)
        {
            return true;
        }

        SceneComponent root = actor.RootComponent;
        if (root != null && (root.IsBoundingBoxDirty || root.HasBoundingBoxDirtyDescendant()))
        {
            return true;
        }

        // Index loop: a foreach over Entity.Components would box its enumerator at every update.
        var components = actor.ComponentList;
        for (var index = 0; index < components.Count; index++)
        {
            if (components[index] is SceneComponent sceneComponent
                && (sceneComponent.IsBoundingBoxDirty || sceneComponent.HasBoundingBoxDirtyDescendant()))
            {
                return true;
            }
        }

        IReadOnlyList<Entity> children = actor.ChildList;
        for (var index = 0; index < children.Count; index++)
        {
            if (IsBoundingBoxDirty(children[index]))
            {
                return true;
            }
        }

        return false;
    }

    private void InvalidateOnDemandViews()
    {
        var views = Game?.GameManager.ViewManager.Views;
        if (views == null)
        {
            return;
        }

        for (int index = 0; index < views.Count; index++)
        {
            RenderView view = views[index];
            if (!ReferenceEquals(view.World, this) || view.UpdateMode != ViewUpdateMode.OnDemand)
            {
                continue;
            }

            view.Invalidate();
        }
    }

    private void LogPolicyWarning(Entity entity, string reason, EntityPolicySet policySet)
    {
        if (!_warnedPolicyEntities.Add(entity.Id))
        {
            return;
        }

        Logs.WriteWarning(
            $"Entity '{entity.Name}' uses a suspect policy combination: {reason} "
            + $"(source={entity.Policies.PolicySourceMode}, mobility={policySet.Mobility}, tick={policySet.TickPolicy}, spatial={policySet.SpatialPolicy}, render={policySet.RenderDynamicPolicy}).");
    }

    private struct EntityPolicyDiagnosticsBuilder
    {
        private readonly World _world;
        private int _totalEntities;
        private int _explicitPolicyEntities;
        private int _defaultPolicyEntities;
        private int _updatedEntities;
        private int _mobilityStaticEntities;
        private int _mobilityMovableEntities;
        private int _tickNeverEntities;
        private int _tickConditionalEntities;
        private int _tickEveryFrameEntities;
        private int _spatialStaticEntities;
        private int _spatialDynamicEntities;
        private int _renderStaticEntities;
        private int _renderMaterialAnimatedEntities;
        private int _renderGeometryAnimatedEntities;
        private int _dynamicRenderEntities;
        private int _suspectCombinationCount;

        public EntityPolicyDiagnosticsBuilder(World world)
        {
            _world = world;
            _totalEntities = 0;
            _explicitPolicyEntities = 0;
            _defaultPolicyEntities = 0;
            _updatedEntities = 0;
            _mobilityStaticEntities = 0;
            _mobilityMovableEntities = 0;
            _tickNeverEntities = 0;
            _tickConditionalEntities = 0;
            _tickEveryFrameEntities = 0;
            _spatialStaticEntities = 0;
            _spatialDynamicEntities = 0;
            _renderStaticEntities = 0;
            _renderMaterialAnimatedEntities = 0;
            _renderGeometryAnimatedEntities = 0;
            _dynamicRenderEntities = 0;
            _suspectCombinationCount = 0;
        }

        public void Record(Entity entity, ResolvedEntityPolicies runtimePolicies)
        {
            _totalEntities++;

            if (runtimePolicies.SourceMode == EntityPolicySourceMode.Explicit)
            {
                _explicitPolicyEntities++;
            }
            else
            {
                _defaultPolicyEntities++;
            }

            switch (runtimePolicies.PolicySet.Mobility)
            {
                case Mobility.Static:
                    _mobilityStaticEntities++;
                    break;
                case Mobility.Movable:
                    _mobilityMovableEntities++;
                    break;
            }

            switch (runtimePolicies.PolicySet.TickPolicy)
            {
                case TickPolicy.Never:
                    _tickNeverEntities++;
                    break;
                case TickPolicy.Conditional:
                    _tickConditionalEntities++;
                    break;
                case TickPolicy.EveryFrame:
                    _tickEveryFrameEntities++;
                    break;
            }

            switch (runtimePolicies.PolicySet.SpatialPolicy)
            {
                case SpatialPolicy.StaticIndex:
                    _spatialStaticEntities++;
                    break;
                case SpatialPolicy.DynamicIndex:
                    _spatialDynamicEntities++;
                    break;
            }

            switch (runtimePolicies.PolicySet.RenderDynamicPolicy)
            {
                case RenderDynamicPolicy.Static:
                    _renderStaticEntities++;
                    break;
                case RenderDynamicPolicy.MaterialAnimated:
                    _renderMaterialAnimatedEntities++;
                    _dynamicRenderEntities++;
                    break;
                case RenderDynamicPolicy.GeometryAnimated:
                    _renderGeometryAnimatedEntities++;
                    _dynamicRenderEntities++;
                    break;
            }

            string suspectReason = EntityPolicyResolver.GetSuspectCombinationReason(runtimePolicies.PolicySet);
            if (suspectReason != null)
            {
                _suspectCombinationCount++;
                _world.LogPolicyWarning(entity, suspectReason, runtimePolicies.PolicySet);
            }
        }

        public void MarkUpdated()
        {
            _updatedEntities++;
        }

        public EntityPolicyDiagnosticsSnapshot Build()
        {
            return new EntityPolicyDiagnosticsSnapshot(
                _totalEntities,
                _explicitPolicyEntities,
                _defaultPolicyEntities,
                _updatedEntities,
                _mobilityStaticEntities,
                _mobilityMovableEntities,
                _tickNeverEntities,
                _tickConditionalEntities,
                _tickEveryFrameEntities,
                _spatialStaticEntities,
                _spatialDynamicEntities,
                _renderStaticEntities,
                _renderMaterialAnimatedEntities,
                _renderGeometryAnimatedEntities,
                _dynamicRenderEntities,
                _suspectCombinationCount);
        }
    }

    /// <summary>
    /// Opens the editor-preview tolerance (ADR-0075, D9): while it is open, a script type name that does not resolve
    /// is logged as a warning and the object is created without its script. Closed (a no-op) when the world has no
    /// game or its execution policy says to throw.
    /// </summary>
    private ScriptTypeResolutionTolerance.Scope OpenScriptTypeResolutionTolerance()
    {
        return Game != null && !ExecutionPolicy.ThrowOnScriptTypeResolution
            ? ScriptTypeResolutionTolerance.Open(FileName)
            : default;
    }

    /// <summary>Enters the entities added since the last drain, without moving the time of the world.</summary>
    internal void EnterPendingEntities() => InternalAddEntities();

    private void InternalAddEntities()
    {
        if (_baseObjectsToAdd.Count == 0)
        {
            return;
        }

        // Covers the four callers (LoadContent, InitializePlayerControllers, Update, the editor's additions).
        using var tolerance = OpenScriptTypeResolutionTolerance();
        var entitiesToAdd = new List<Entity>(_baseObjectsToAdd);
        _baseObjectsToAdd.Clear();

        for (var index = 0; index < entitiesToAdd.Count; index++)
        {
            var entity = entitiesToAdd[index];
            var addNotificationStarted = false;

            try
            {
                entity.AttachDetachedComponents();
                entity.Initialize();
                entity.InitializeWithWorld(this);
                MessageBus.RegisterEntity(entity);
                AddInSpacePartitioning(entity);
                _entities.Add(entity);
                SubscribeEntityTree(entity);
                Logs.WriteDebug($"Entity added : {entity.Name} {entity.Id}");
                addNotificationStarted = true;
                NotifyEntityAddedRecursive(entity);

                // The end of the entry: the entity is entered, and active when enabled (OnEnable, parent first).
                entity.CompleteEntry();
            }
            catch (ScriptTypeResolutionException e)
            {
                // An inline entity knows no file of its own: the world completes the message, then the failure
                // goes up (ADR-0075, D7).
                e.CompleteFileName(FileName);
                RollBackFailedEntry(entity, addNotificationStarted);

                // ADR-0251: the entities after the failing one were not tried; they stay queued, ahead of what was
                // queued meanwhile, and enter at the next drain. The ones before it stay entered.
                var queuePosition = 0;
                for (var next = index + 1; next < entitiesToAdd.Count; next++)
                {
                    _baseObjectsToAdd.Insert(queuePosition++, entitiesToAdd[next]);
                }

                throw;
            }
            catch (Exception e) when (e is not ScriptTypeResolutionException)
            {
                Logs.WriteException(e);

                // ADR-0251: the entity that failed has left the queue and the world is as it was for it.
                RollBackFailedEntry(entity, addNotificationStarted);
            }
        }
    }

    /// <summary>
    /// ADR-0251: puts the world back as it was for an entity whose entry failed, whatever step threw (the entry of an
    /// entity is several steps, and a failure leaves any prefix of them done). Every step is safe for an entity that
    /// never reached it: out of the bus, the subscriptions, the spatial index and the list, the listing released, the
    /// coroutines stopped, and the whole tree detached, so a component that acquired something before the throw is
    /// told. When the <c>EntityAdded</c> notification had started (<paramref name="addNotificationStarted"/>: a handler
    /// threw, so the handlers before it saw the entity and the ones after it may not have), <c>EntityRemoved</c> is
    /// raised for the tree, before the detach and in the order of the removal in <see cref="Update(FrameTime)"/>, so
    /// the systems that registered the entity let it go; they tolerate a removal of an entity they did not see.
    /// A handler that throws on that removal is logged. When the notification never started, nothing is raised.
    /// The same objects can come back later: <see cref="Entity.AttachDetachedComponents"/> attaches them again.
    /// </summary>
    private void RollBackFailedEntry(Entity entity, bool addNotificationStarted)
    {
        // The components that received OnEnable get OnDisable, children first, and no other (ADR-0255): the exit begins
        // the rollback, as in every path out of a world. A callback that throws is logged, so the first exception goes up.
        entity.BeginLeaving();

        MessageBus.UnregisterEntity(entity);
        UnsubscribeEntityTree(entity);
        RemoveFromSpacePartitioning(entity);
        _entities.Remove(entity);
        ReleaseListing(entity);
        entity.StopAllOwnedCoroutines();

        if (addNotificationStarted)
        {
            try
            {
                NotifyEntityRemovedRecursive(entity);
            }
            catch (Exception e)
            {
                Logs.WriteException(e);
            }
        }

        DetachComponentsOfDiscardedEntity(entity, tolerateFailures: true);
    }

    private void AddInSpacePartitioning(Entity actor)
    {
        if (IsViewEntity(actor))
        {
            return;
        }

        actor.AreSpatialBoundsHeld = false;
        BoundingBox bounds = actor.GetVisibilityBounds(out bool isUnusable, out Entity unusableChild);
        if (isUnusable)
        {
            AddUnbounded(actor, unusableChild);
        }
        else
        {
            SpatialServices.WorldIndex.Add(actor, Placeable(in bounds));
        }

        actor.ClearBoundingBoxDirty();
    }

    private void RemoveFromSpacePartitioning(Entity entity)
    {
        if (ReferenceEquals(entity.SpatialRefreshWorld, this))
        {
            // Its place in the queue is skipped; entering again, it can be queued again.
            entity.SpatialRefreshWorld = null;
        }

        if (entity.IsSpatiallyUnbounded)
        {
            entity.IsSpatiallyUnbounded = false;
            _unboundedEntities.Remove(entity);
        }
        else if (!IsViewEntity(entity))
        {
            SpatialServices.WorldIndex.Remove(entity);
        }
    }

    /// <summary>Registers a film placed as the background of the view; <see cref="Draw"/> submits it to the view background renderer.</summary>
    internal void RegisterViewBackground(VideoSpriteComponent component)
    {
        if (!_viewBackgrounds.Contains(component))
        {
            _viewBackgrounds.Add(component);
        }
    }

    internal void UnregisterViewBackground(VideoSpriteComponent component)
    {
        _viewBackgrounds.Remove(component);
    }

    // The first registered background whose entity is visible and has a picture; the renderer draws one picture per view.
    private void SubmitViewBackground()
    {
        var renderer = Game?.ViewBackgroundRendererComponent;
        if (renderer == null)
        {
            return;
        }

        for (var i = 0; i < _viewBackgrounds.Count; i++)
        {
            if (_viewBackgrounds[i].TrySubmitBackground(renderer))
            {
                return;
            }
        }
    }

    public void Draw(in RenderFrame frame)
    {
        Draw(in frame, false);
    }

    /// <summary>
    /// Draws the world for <paramref name="frame"/>. With <paramref name="drawHiddenEntities"/> set, the entities whose
    /// <see cref="Entity.IsVisible"/> is <c>false</c> are drawn too, without changing it: only a view that edits the world
    /// asks for it, the game never does. The camera occluders are tested for the view first, and only a view of the game
    /// makes them give way (ADR-0394).
    /// </summary>
    public void Draw(in RenderFrame frame, bool drawHiddenEntities)
    {
        CurrentRenderFrame = frame;

        try
        {
            RuntimeSystems.CameraOccluders.BeginView(in frame, drawHiddenEntities);
            SubmitViewBackground();

            _viewFrustum ??= new BoundingFrustum(frame.ViewProjection);
            _viewFrustum.Matrix = frame.CullingViewProjection ?? frame.ViewProjection;

            // The depth warp (ADR-0322) draws a point lower or higher than it is stored: with it active, the frustum would
            // cull an entity that the warp brings into view, so the volume tested is the horizontal extent of the frustum.
            FrameProfiler.Begin("visibility");
            if (DepthWarpView.Create(in frame).IsActive)
            {
                _warpCullingCorners ??= new Vector3[BoundingFrustum.CornerCount];
                SpatialServices.WorldIndex.Query(DepthWarp.GetCullingBounds(_viewFrustum, _warpCullingCorners), _entitiesVisible);
            }
            else
            {
                SpatialServices.WorldIndex.Query(_viewFrustum, _entitiesVisible);
            }

            FrameProfiler.End();
            FrameProfiler.Count(FrameCounter.Views, 1);
            FrameProfiler.Count(FrameCounter.KeptForViews, _entitiesVisible.Count);
            FrameProfiler.Count(FrameCounter.IndexedEntities, SpatialServices.WorldIndex.Count);
            FrameProfiler.Count(FrameCounter.UnboundedEntities, _unboundedEntities.Count);

            CollectAlwaysDrawnEntities();

            foreach (var entityBase in _entitiesVisible)
            {
                if (_alwaysDrawnEntities.Count != 0)
                {
                    // Drawn here, so not a second time below.
                    _alwaysDrawnEntities.Remove(entityBase);
                }

                if (entityBase.RootComponent != null)
                {
                    entityBase.Draw(0f, drawHiddenEntities);
                }
            }

            // What is left here is drawn on top of what the index kept (ADR-0584).
            FrameProfiler.Count(FrameCounter.KeptForViews, _alwaysDrawnEntities.Count);

            foreach (Entity entity in _alwaysDrawnEntities)
            {
                entity.Draw(0f, drawHiddenEntities);
            }

            for (var index = 0; index < _viewEntities.Count; index++)
            {
                _viewEntities[index].Draw(0f, drawHiddenEntities);
            }

            for (var index = 0; index < _unboundedEntities.Count; index++)
            {
                if (_unboundedEntities[index].RootComponent != null)
                {
                    _unboundedEntities[index].Draw(0f, drawHiddenEntities);
                }
            }

            SubmitOffScreenShadowCasters(in frame, drawHiddenEntities);

            if (frame.CullingViewProjection.HasValue)
            {
                DrawFrozenVolume(Game?.Line3dRendererComponent);
            }

            if (DisplaySpacePartitioning)
            {
                SpatialServices.WorldIndex.DebugDraw(Game.Line3dRendererComponent);
            }

            if (DisplayCameraOccluders)
            {
                RuntimeSystems.CameraOccluders.DebugDraw(Game?.Line3dRendererComponent);
            }
        }
        finally
        {
            RuntimeSystems.CameraOccluders.EndView();
            _entitiesVisible.Clear();
            _shadowCandidates.Clear();
            _drawnEntities.Clear();
            _alwaysDrawnEntities.Clear();
            CurrentRenderFrame = null;
        }
    }

    // The limits of the volume the debug tools froze: its near and far rectangles and the edges between them.
    private void DrawFrozenVolume(Line3dRendererComponent lines)
    {
        if (lines is null)
        {
            return;
        }

        _frozenCorners ??= new Vector3[BoundingFrustum.CornerCount];
        _viewFrustum.GetCorners(_frozenCorners);
        for (int i = 0; i < 4; i++)
        {
            int next = (i + 1) % 4;
            lines.AddLine(_frozenCorners[i], _frozenCorners[next], Color.Yellow);
            lines.AddLine(_frozenCorners[4 + i], _frozenCorners[4 + next], Color.Yellow);
            lines.AddLine(_frozenCorners[i], _frozenCorners[4 + i], Color.Yellow);
        }
    }

    // The camera does not see what stands behind it, but its shadow can fall in view: the index is queried a second time
    // with the volume of the shadow map, and what the first query missed submits its casters and nothing else.
    private void SubmitOffScreenShadowCasters(in RenderFrame frame, bool drawHiddenEntities)
    {
        if (!ShadowPass.TryCreateShadowLight(frame.Shadows, frame.Lighting, frame.CameraPosition, out ShadowLight shadowLight))
        {
            return;
        }

        _shadowFrustum ??= new BoundingFrustum(shadowLight.LightViewProjection);
        _shadowFrustum.Matrix = shadowLight.LightViewProjection;
        ShadowCasterQueryCount++;

        // Same widening as the camera volume: the depth warp draws a caster elsewhere than where it is stored.
        FrameProfiler.Begin("shadow_visibility");
        if (DepthWarpView.Create(in frame).IsActive)
        {
            _warpCullingCorners ??= new Vector3[BoundingFrustum.CornerCount];
            SpatialServices.WorldIndex.Query(DepthWarp.GetCullingBounds(_shadowFrustum, _warpCullingCorners), _shadowCandidates);
        }
        else
        {
            SpatialServices.WorldIndex.Query(_shadowFrustum, _shadowCandidates);
        }

        FrameProfiler.End();

        for (int i = 0; i < _entitiesVisible.Count; i++)
        {
            _drawnEntities.Add(_entitiesVisible[i]);
        }

        // They submitted their casters with their draw.
        foreach (Entity entity in _alwaysDrawnEntities)
        {
            _drawnEntities.Add(entity);
        }

        for (int i = 0; i < _shadowCandidates.Count; i++)
        {
            Entity entity = _shadowCandidates[i];
            if (entity.RootComponent != null && !_drawnEntities.Contains(entity))
            {
                FrameProfiler.Count(FrameCounter.AddedForShadows, 1);
                entity.SubmitShadowCasters(drawHiddenEntities);
            }
        }
    }

    internal void RegisterTileMapBodies(TileMapComponent map)
    {
        if (!_tileMapsWithBodies.Contains(map))
        {
            _tileMapsWithBodies.Add(map);
        }
    }

    internal void UnregisterTileMapBodies(TileMapComponent map) => _tileMapsWithBodies.Remove(map);

    /// <summary>Puts the collision bodies of the tile maps that moved since they were placed where the maps are (ADR-0585).</summary>
    internal void FollowMovedTileMaps()
    {
        // Backwards: a map that builds its bodies again leaves the list and joins its end.
        for (int index = _tileMapsWithBodies.Count - 1; index >= 0; index--)
        {
            _tileMapsWithBodies[index].FollowMovedCollisions();
        }
    }

    internal void RegisterAlwaysDrawn(EntityComponent component) => _alwaysDrawnComponents.Add(component);

    internal void UnregisterAlwaysDrawn(EntityComponent component) => _alwaysDrawnComponents.Remove(component);

    //  The component may be on a child entity: the entity to draw is the one the world lists. An unbounded or view entity is
    //  already drawn by every view.
    private void CollectAlwaysDrawnEntities()
    {
        if (_alwaysDrawnComponents.Count == 0)
        {
            return;
        }

        foreach (EntityComponent component in _alwaysDrawnComponents)
        {
            Entity owner = component.Owner?.FindBoundsOwner();
            if (owner?.RootComponent != null && ReferenceEquals(owner.ListingWorld, this) && owner.SpatialIndex != null)
            {
                _alwaysDrawnEntities.Add(owner);
            }
        }
    }

    public void QueryEntities(BoundingBox bounds, List<Entity> results, Func<Entity, bool> filter = null)
    {
        ArgumentNullException.ThrowIfNull(results);
        SpatialServices.WorldIndex.Query(bounds, results, filter);
    }

    public void RegisterWorldUI(WorldUIComponent worldUiComponent)
    {
        ArgumentNullException.ThrowIfNull(worldUiComponent);

        if (!_worldUiComponents.Contains(worldUiComponent))
        {
            _worldUiComponents.Add(worldUiComponent);
        }
    }

    public void UnregisterWorldUI(WorldUIComponent worldUiComponent)
    {
        ArgumentNullException.ThrowIfNull(worldUiComponent);
        _worldUiComponents.Remove(worldUiComponent);
    }

    public void DrawWorldUIToTextures()
    {
        foreach (var worldUiComponent in _worldUiComponents)
        {
            worldUiComponent.DrawToTexture();
        }
    }

    /// <summary>Registers a tile map surface so that its offscreen pass runs before the world draw.</summary>
    public void RegisterTileMapSurface(TileMapSurfaceComponent tileMapSurface)
    {
        ArgumentNullException.ThrowIfNull(tileMapSurface);

        if (!_tileMapSurfaces.Contains(tileMapSurface))
        {
            _tileMapSurfaces.Add(tileMapSurface);
        }
    }

    public void UnregisterTileMapSurface(TileMapSurfaceComponent tileMapSurface)
    {
        ArgumentNullException.ThrowIfNull(tileMapSurface);
        _tileMapSurfaces.Remove(tileMapSurface);
    }

    /// <summary>
    /// Runs the offscreen tile map passes. Called once per frame before the world is drawn so the
    /// produced textures are up to date when the quads consuming them are rendered.
    /// </summary>
    public void DrawTileMapSurfacesToTextures()
    {
        for (var index = 0; index < _tileMapSurfaces.Count; index++)
        {
            _tileMapSurfaces[index].DrawToTexture();
        }
    }

    /// <summary>
    /// Replaces the render frame seen by components during their draw and returns the previous value,
    /// so that an offscreen pass can install its own frame and restore the caller's one afterwards.
    /// </summary>
    internal RenderFrame? SetCurrentRenderFrame(RenderFrame? frame)
    {
        var previousFrame = CurrentRenderFrame;
        CurrentRenderFrame = frame;
        return previousFrame;
    }

    public void UpdateWorldUI(GameTime gameTime)
    {
        foreach (var worldUiComponent in _worldUiComponents)
        {
            worldUiComponent.Update(gameTime);
        }
    }

    public void OnScreenResized(int width, int height)
    {
        foreach (var entity in Entities)
        {
            entity.OnScreenResized(width, height);
        }
    }

    // A controller whose pawn is in the content that a reload replaces leaves with it. One that code added without such a
    // pawn stays: it is connected when the world loads.
    private void RemoveControllersOfTheContent()
    {
        for (var index = _playerControllers.Count - 1; index >= 0; index--)
        {
            var pawn = _playerControllers[index].Pawn;
            while (pawn?.Parent != null)
            {
                pawn = pawn.Parent;
            }

            if (pawn != null && (pawn.ListingWorld == this || pawn.World == this))
            {
                RemovePlayerController(_playerControllers[index]);
            }
        }
    }

    public override void Load(JObject element)
    {
        RemoveControllersOfTheContent();
        ClearEntities(true);
        base.Load(element);
        EnvironmentSettings.ResetToDefaults();

        var owner = $"world '{Name}'";
        foreach (var entityReferenceNode in element.ReadOptionalList("entity_references", owner))
        {
            var entityReference = new EntityReference();
            entityReference.Load((JObject)entityReferenceNode);
            _entityReferences.Add(entityReference);
        }

        GameplayProxyClassName = element.ReadOptionalText("script_class_name", owner, string.Empty);
        _gameplayProxyState = element["script"] as JObject;
        GameplayProxyStateClassName = GameplayProxyClassName;

        SpacePolicyName = element["space_policy"]?.Value<string>() ?? string.Empty;

        if (element["character_motion_fixed_step"] is { } fixedStepToken)
        {
            CharacterMotionFixedTimeStep = Math.Max(0f, fixedStepToken.Value<float>());
        }

        // Absent means absent: a reload never keeps the modes of the previous document. The fixed step of the character
        // motion is not reset: a world without its key keeps the value set by code (ADR-0268).
        PlayerStartupSettingsAssetId = Guid.Empty;
        GameplayModeAssetId = Guid.Empty;

        if (element.ContainsKey("game_mode_asset_id"))
        {
            PlayerStartupSettingsAssetId = element["game_mode_asset_id"].GetGuid();
        }

        if (element.ContainsKey("player_startup_settings_asset_id"))
        {
            PlayerStartupSettingsAssetId = element["player_startup_settings_asset_id"].GetGuid();
        }

        if (element.ContainsKey("gameplay_mode_asset_id"))
        {
            GameplayModeAssetId = element["gameplay_mode_asset_id"].GetGuid();
        }

        // Absent means absent: a reload never keeps the id of the previous document.
        StartupCutsceneAssetId = element.ContainsKey("startup_cutscene_asset_id")
            ? element["startup_cutscene_asset_id"].GetGuid()
            : Guid.Empty;

        // Absent means absent: a reload never keeps the flag of the previous document.
        IsDemoWorld = DemoWorldFlag.Read(element[DemoWorldFlag.Key], Name);

        if (SettingsBlock.ReadBlock(element, $"world '{Name}'", "environment") is { } environmentNode)
        {
            EnvironmentSettings.Load(environmentNode);
        }

        // Absent means absent: a reload never keeps the block of the previous document.
        VirtualResolution = WorldVirtualResolutionReader.Read(element["virtual_resolution"], Name, out bool usesWindow);
        UsesWindowResolution = usesWindow;
        WorldVirtualResolutionReader.ThrowIfUnsupportedEnvironment(VirtualResolution, EnvironmentSettings.ColorPipeline, Name);
    }

    public bool IsPlayerController(Entity entity)
    {
        return GetPlayerController(entity) != null;
    }

    public PlayerController GetPlayerController(Entity entity)
    {
        foreach (var playerController in _playerControllers)
        {
            if (playerController.Pawn == entity)
            {
                return playerController;
            }
        }

        return null;
    }

    internal IEnumerable<ITransformableObject> GetTransformableObjects()
    {
        var selectables = new List<ITransformableObject>();

        foreach (var entity in _entities)
        {
            AddSelectablesFromActor(entity, selectables);
        }

        return selectables;
    }

    private void AddSelectablesFromActor(Entity actor, List<ITransformableObject> selectables)
    {
        if (actor.RootComponent != null)
        {
            selectables.Add(actor.RootComponent);

            foreach (var actorComponent in actor.Components)
            {
                if (actorComponent is SceneComponent sceneComponent)
                {
                    selectables.Add(sceneComponent);
                }
            }
        }

        foreach (var child in actor.Children)
        {
            AddSelectablesFromActor(child, selectables);
        }
    }

    /// <summary>
    /// Moves a listed entity to <paramref name="index"/> of the list, and its entity reference, if it has one, to
    /// <paramref name="referenceIndex"/>: the editor gives an entity its place back when it undoes a deletion. A negative index
    /// leaves that list as it is, and an index past the end means the end.
    /// </summary>
    internal void MoveListedEntity(Entity entity, int index, int referenceIndex)
    {
        if (index >= 0 && _entities.Remove(entity))
        {
            _entities.Insert(Math.Min(index, _entities.Count), entity);
        }

        var current = _entityReferences.FindIndex(reference => ReferenceEquals(reference.Entity, entity));
        if (referenceIndex < 0 || current < 0)
        {
            return;
        }

        var moved = _entityReferences[current];
        _entityReferences.RemoveAt(current);
        _entityReferences.Insert(Math.Min(referenceIndex, _entityReferences.Count), moved);
    }

    internal void AddEntityReferenceImmediate(EntityReference entityReference, Entity entity)
    {
        ThrowIfChildEntity(entity);
        if (!CanList(entity))
        {
            return;
        }

        _entityReferences.Add(entityReference);
        var addNotificationStarted = false;

        try
        {
            entity.AttachDetachedComponents();
            entity.Initialize();
            _entities.Add(entity);
            entity.ListingWorld = this;
            entity.InitializeWithWorld(this);
            MessageBus.RegisterEntity(entity);
            AddInSpacePartitioning(entity);
            SubscribeEntityTree(entity);
            addNotificationStarted = true;
            NotifyEntityAddedRecursive(entity);
            entity.CompleteEntry();
        }
        catch (Exception)
        {
            // ADR-0251: the editor's entry leaves the world as it was (no entity reference, not listed, no bus
            // endpoint), and the exception goes up, so the failed command never reaches the history.
            RollBackFailedEntry(entity, addNotificationStarted);
            _entityReferences.Remove(entityReference);
            throw;
        }
    }

    /// <summary>
    /// Enters a runtime entity at once, the way <see cref="AddEntityReferenceImmediate"/> does, without an entity reference: the
    /// entity is not part of what the world saves (ADR-0351, the elements of a visual effect). It is active at the end of the call
    /// when it is enabled, so that an owner that advances its components in the same step finds them active. It leaves the world
    /// through <see cref="Entity.Destroy"/> like any other entity.
    /// </summary>
    /// <param name="entity">The entity to enter.</param>
    /// <param name="posedInView">
    /// True when the pose of the entity is in the frame of the camera of each view (ADR-0412): it has no place in the world, so it is
    /// not in the spatial index, no change of origin moves it, and every view draws it once.
    /// </param>
    internal void AddRuntimeEntityImmediate(Entity entity, bool posedInView = false)
    {
        System.Diagnostics.Debug.Assert(entity != null, "AddRuntimeEntityImmediate() : entity can't be null");
        ThrowIfChildEntity(entity);
        if (!CanList(entity))
        {
            return;
        }

        var addNotificationStarted = false;
        if (posedInView)
        {
            _viewEntities.Add(entity);
        }

        try
        {
            entity.AttachDetachedComponents();
            entity.Initialize();
            _entities.Add(entity);
            entity.ListingWorld = this;
            entity.InitializeWithWorld(this);
            MessageBus.RegisterEntity(entity);
            AddInSpacePartitioning(entity);
            SubscribeEntityTree(entity);
            addNotificationStarted = true;
            NotifyEntityAddedRecursive(entity);
            entity.CompleteEntry();
        }
        catch (Exception)
        {
            RollBackFailedEntry(entity, addNotificationStarted);
            throw;
        }
    }

    internal void RemoveEntityImmediate(Entity entity)
    {
        var entitiesToRemove = new List<EntityReference>();

        foreach (var entityReference in _entityReferences)
        {
            if (entityReference.Entity.Id == entity.Id)
            {
                entitiesToRemove.Add(entityReference);
                break;
            }
        }

        foreach (var entityReference in entitiesToRemove)
        {
            _entityReferences.Remove(entityReference);
        }

        // The exit comes first (ADR-0255): Destroy disables the entity, which gives OnDisable to its active components,
        // children first, and the phase becomes leaving.
        entity.Destroy();
        entity.BeginLeaving();

        MessageBus.UnregisterEntity(entity);
        UnsubscribeEntityTree(entity);
        _entities.Remove(entity);
        RemoveFromSpacePartitioning(entity);
        ReleaseListing(entity);
        NotifyEntityRemovedRecursive(entity);

        // ADR-0248: the editor's delete gives back what the components hold, as the removal in Update does.
        DetachComponentsOfDiscardedEntity(entity);
    }

    /// <summary>
    /// Called by <see cref="Entity.Destroy"/> on a child entity: noted here, removed from its parent (and so
    /// detached) at the next <see cref="Update(FrameTime)"/>. An entity this world does not observe is not noted.
    /// </summary>
    internal void OnChildEntityDestroyed(Entity child)
    {
        if (_observedEntities.Contains(child))
        {
            _destroyedChildEntities.Add(child);
        }
    }

    /// <summary>
    /// Removes the child entities destroyed since the last update from their parent, which detaches them
    /// (<see cref="OnEntityChildRemoved"/>). An entry is skipped when the entity is no longer under a parent
    /// (already removed, for instance by the editor's delete), is no longer destroyed (re-activated by an undo),
    /// or is no longer observed by this world (an ancestor left it): it is never detached twice.
    /// </summary>
    private void RemoveDestroyedChildEntities()
    {
        // Index loop: a Detach run by a removal may destroy another child, which appends to the list.
        for (var index = 0; index < _destroyedChildEntities.Count; index++)
        {
            var child = _destroyedChildEntities[index];
            var parent = child.Parent;

            if (parent != null && child.ToBeRemoved && _observedEntities.Contains(child))
            {
                parent.RemoveChild(child);
            }
        }

        _destroyedChildEntities.Clear();
    }

    private void SubscribeEntityTree(Entity entity)
    {
        if (!_observedEntities.Add(entity))
        {
            return;
        }

        entity.ChildAdded += OnEntityChildAdded;
        entity.ChildRemoved += OnEntityChildRemoved;

        foreach (var child in entity.Children)
        {
            SubscribeEntityTree(child);
        }
    }

    private void UnsubscribeEntityTree(Entity entity)
    {
        if (!_observedEntities.Remove(entity))
        {
            return;
        }

        entity.ChildAdded -= OnEntityChildAdded;
        entity.ChildRemoved -= OnEntityChildRemoved;

        foreach (var child in entity.Children)
        {
            UnsubscribeEntityTree(child);
        }
    }

    private void OnEntityChildAdded(object sender, Entity child)
    {
        var addNotificationStarted = false;

        try
        {
            child.AttachDetachedComponents();
            child.Initialize();
            child.InitializeWithWorld(this);
            SubscribeEntityTree(child);
            MessageBus.RegisterEntity(child);
            addNotificationStarted = true;
            NotifyEntityAddedRecursive(child);
            child.CompleteEntry();
        }
        catch (Exception)
        {
            // ADR-0251: the child's entry leaves the world as it was, and the exception goes up to the caller of
            // AddChild. The child is taken out of its parent without ChildRemoved: the rollback already did its work.
            RollBackFailedEntry(child, addNotificationStarted);
            ((Entity)sender).UndoAddChild(child);
            throw;
        }
    }

    private void OnEntityChildRemoved(object sender, Entity child)
    {
        // The exit begins here (ADR-0255): the child and its children leave, and their active components get OnDisable.
        child.BeginLeaving();

        UnsubscribeEntityTree(child);
        MessageBus.UnregisterEntity(child);
        child.StopAllOwnedCoroutines();
        NotifyEntityRemovedRecursive(child);

        // ADR-0248: a child that leaves an entity of the world leaves the world.
        DetachComponentsOfDiscardedEntity(child);
    }

    private void NotifyEntityAddedRecursive(Entity entity)
    {
        EntityAdded?.Invoke(this, entity);

        foreach (var child in entity.Children)
        {
            NotifyEntityAddedRecursive(child);
        }
    }

    private void NotifyEntityRemovedRecursive(Entity entity)
    {
        EntityRemoved?.Invoke(this, entity);

        foreach (var child in entity.Children)
        {
            NotifyEntityRemovedRecursive(child);
        }
    }
}