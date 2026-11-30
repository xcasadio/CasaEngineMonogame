#pragma warning disable CS0618, CS0672 // the legacy OnEnabledValueChange hook is exercised on purpose (obsolete since ADR-0182)
using System.Reflection;
using System.Runtime.CompilerServices;
using CasaEngine.Engine.Geometry;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using Microsoft.Xna.Framework;
using Xunit;
using World = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Tests.Physics;

/// <summary>
/// ADR-0174 and ADR-0175 for the physics components: entering again never leaves a second set of bodies or a second
/// pair of transform handlers, an entity that enters disabled has no body, <c>Detach</c> releases everything and runs
/// the base <c>Detach</c>, and <c>Entity.IsEnabled</c> notifies only a change.
/// </summary>
public class PhysicsComponentReentryTests
{
    /// <summary>A physics world that counts the body pose refreshes (one per body each time the component applies its transform) and relays everything.</summary>
    public class CountingPhysicsWorld : DispatchProxy
    {
        public IPhysicsWorld Target { get; set; } = null!;
        public int RefreshCount { get; private set; }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod!.Name == nameof(IPhysicsWorld.RefreshBodyAabb))
            {
                RefreshCount++;
            }

            try
            {
                return targetMethod.Invoke(Target, args);
            }
            catch (TargetInvocationException exception) when (exception.InnerException != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
                throw;
            }
        }
    }

    private sealed class Rig : IDisposable
    {
        public Rig(GameplayExecutionPolicy policy)
        {
            Physics = new PhysicsWorld(useExternalViewManagement: policy.UseExternalViewManagement);
            Counting = DispatchProxy.Create<IPhysicsWorld, CountingPhysicsWorld>();
            ((CountingPhysicsWorld)(object)Counting).Target = Physics;

            World = new World();
            Game = (CasaEngineGame)RuntimeHelpers.GetUninitializedObject(typeof(CasaEngineGame));
            Game.ExecutionPolicy = policy;
            SetProperty(World, nameof(World.Game), Game);
            SetProperty(World, nameof(World.PhysicsWorld), Counting);
        }

        public PhysicsWorld Physics { get; }
        public IPhysicsWorld Counting { get; }
        public CasaEngineGame Game { get; }
        public World World { get; }
        public int Refreshes => ((CountingPhysicsWorld)(object)Counting).RefreshCount;

        public void Dispose() => Physics.Dispose();
    }

    private sealed class TestSceneComponent : SceneComponent
    {
        public TestSceneComponent()
        {
        }

        private TestSceneComponent(TestSceneComponent other) : base(other)
        {
        }

        public override TestSceneComponent Clone() => new(this);
    }

    /// <summary>Counts the activation notifications it receives.</summary>
    private sealed class EnabledCountingComponent : SceneComponent
    {
        public int Notifications { get; private set; }

        public EnabledCountingComponent()
        {
        }

        private EnabledCountingComponent(EnabledCountingComponent other) : base(other)
        {
        }

        public override EnabledCountingComponent Clone() => new(this);

        public override void OnEnabledValueChange()
        {
            Notifications++;
            base.OnEnabledValueChange();
        }
    }

    private static CollisionComponent CreateStaticCollision(int fixtureCount = 1)
    {
        var collision = new CollisionComponent();
        collision.PhysicsDefinition.PhysicsType = PhysicsType.Static;
        collision.Fixtures.Add(new ColliderFixture(new Box()));
        if (fixtureCount > 1)
        {
            collision.Fixtures.Add(new ColliderFixture(new Sphere()) { ProfileName = CollisionProfileNames.Trigger });
        }

        return collision;
    }

    /// <summary>An entity: a root scene component and the collision component as its scene child. It has not entered the world yet.</summary>
    private static Entity CreateEntity(Rig rig, CollisionComponent collision, bool enabled = true)
    {
        var entity = new Entity();
        entity.IsEnabled = enabled;

        var root = new TestSceneComponent();
        entity.RootComponent = root;
        root.AddChildComponent(collision);
        return entity;
    }

    /// <summary>The entry of the engine (ADR-0180), so that the bodies of an enabled entity are built by <c>OnEnable</c> (ADR-0182).</summary>
    private static void Enter(Rig rig, Entity entity) => ManualEntityEntry.Enter(entity, rig.World);

    private static void SetProperty<TTarget, TValue>(TTarget target, string propertyName, TValue value)
    {
        var property = typeof(TTarget).GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        Assert.NotNull(property);
        property!.SetValue(target, value);
    }

    [Fact]
    public void EnteringTwiceUnderTheRuntimePolicy_KeepsOneSetOfBodies()
    {
        using var rig = new Rig(GameplayExecutionPolicies.Runtime);
        var collision = CreateStaticCollision(fixtureCount: 2);
        Enter(rig, CreateEntity(rig, collision));
        Assert.Equal(2, collision.Bodies.Count);
        Assert.Equal(2, rig.Physics.CollisionObjectCount);

        // A game that initializes the live component again (no OnEnable comes): still one set.
        collision.InitializeWithWorld(rig.World);

        Assert.Equal(2, collision.Bodies.Count);
        Assert.Equal(2, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void EnteringTwiceUnderAnEditorPolicy_KeepsOneSetOfBodies()
    {
        using var rig = new Rig(GameplayExecutionPolicies.EditorPreview);
        var collision = CreateStaticCollision(fixtureCount: 2);
        Enter(rig, CreateEntity(rig, collision));
        collision.InitializeWithWorld(rig.World);

        Assert.Equal(2, collision.Bodies.Count);
        Assert.Equal(2, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void EnteringUnderTheRuntimePolicyThenAnEditorPolicy_KeepsOneSetOfBodies()
    {
        using var rig = new Rig(GameplayExecutionPolicies.Runtime);
        var collision = CreateStaticCollision();
        Enter(rig, CreateEntity(rig, collision));
        collision.InitializeWithWorld(rig.World);
        Assert.Single(collision.Bodies);

        rig.Game.ExecutionPolicy = GameplayExecutionPolicies.EditorPreview;
        collision.InitializeWithWorld(rig.World);
        collision.InitializeWithWorld(rig.World);

        Assert.Single(collision.Bodies);
        Assert.Equal(1, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void EnteringAnotherWorld_ReleasesTheBodiesOfTheFirstOne()
    {
        using var first = new Rig(GameplayExecutionPolicies.EditorPreview);
        using var second = new Rig(GameplayExecutionPolicies.EditorPreview);
        var collision = CreateStaticCollision();
        Enter(first, CreateEntity(first, collision));
        Assert.Equal(1, first.Physics.CollisionObjectCount);

        // A game initializes the live component with another world: what the first one holds goes back, the second one is served.
        collision.InitializeWithWorld(second.World);

        Assert.Equal(0, first.Physics.CollisionObjectCount);
        Assert.Equal(1, second.Physics.CollisionObjectCount);
        Assert.Single(collision.Bodies);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnEntityThatEntersDisabled_HasNoBody_UntilItIsEnabled(bool editorPolicy)
    {
        using var rig = new Rig(editorPolicy ? GameplayExecutionPolicies.EditorPreview : GameplayExecutionPolicies.Runtime);
        var collision = CreateStaticCollision();
        var entity = CreateEntity(rig, collision, enabled: false);

        Enter(rig, entity);
        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);

        // Initialized again, still disabled: still none.
        collision.InitializeWithWorld(rig.World);
        Assert.Empty(collision.Bodies);

        entity.IsEnabled = true;
        Assert.Single(collision.Bodies);
        Assert.Equal(1, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void AnEntityThatEntersAgainWhileDisabled_ReleasesTheBodiesItHeld()
    {
        using var rig = new Rig(GameplayExecutionPolicies.EditorPreview);
        var collision = CreateStaticCollision();
        var entity = CreateEntity(rig, collision);
        Enter(rig, entity);
        Assert.Single(collision.Bodies);

        // The flag changes while the entity is out of the world, as in an editor move, and it enters again disabled.
        ManualEntityEntry.Leave(entity);
        Assert.Empty(collision.Bodies);
        entity.IsEnabled = false;
        entity.AttachDetachedComponents();
        Enter(rig, entity);

        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void AssigningIsEnabledTrueTwice_KeepsTheSameBodies()
    {
        using var rig = new Rig(GameplayExecutionPolicies.Runtime);
        var collision = CreateStaticCollision(fixtureCount: 2);
        var entity = CreateEntity(rig, collision);
        Enter(rig, entity);
        var bodies = collision.Bodies.ToArray();

        entity.IsEnabled = true;
        entity.IsEnabled = true;

        Assert.Equal(bodies, collision.Bodies);
        Assert.Equal(2, rig.Physics.CollisionObjectCount);

        // After a real disable and enable, twice: one set again, rebuilt once.
        entity.IsEnabled = false;
        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);
        entity.IsEnabled = true;
        entity.IsEnabled = true;

        Assert.Equal(2, collision.Bodies.Count);
        Assert.Equal(2, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void ANotificationWhileAlreadyEnabled_BuildsNothingMore()
    {
        // The path of a parent entity being toggled: the child entity's components are told while the child keeps its flag.
        using var rig = new Rig(GameplayExecutionPolicies.Runtime);
        var collision = CreateStaticCollision();
        Enter(rig, CreateEntity(rig, collision));
        var body = Assert.Single(collision.Bodies);

        // The legacy notification does nothing to the bodies any more (ADR-0182: the pair OnEnable and OnDisable does).
        collision.OnEnabledValueChange();
        collision.OnEnabledValueChange();

        Assert.Same(body, Assert.Single(collision.Bodies));
        Assert.Equal(1, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void EnteringTwiceThenMovingTheTransform_AppliesItOnce()
    {
        using var rig = new Rig(GameplayExecutionPolicies.EditorPreview);
        var collision = CreateStaticCollision();
        Enter(rig, CreateEntity(rig, collision));
        collision.InitializeWithWorld(rig.World);
        int before = rig.Refreshes;

        collision.LocalTransform.Position = new Vector3(3f, 0f, 0f);

        // One handler, one body: one refresh. Two handlers or two bodies would give two or four.
        Assert.Equal(1, rig.Refreshes - before);
    }

    [Fact]
    public void AfterDetach_MovingTheTransformAppliesNothing()
    {
        using var rig = new Rig(GameplayExecutionPolicies.EditorPreview);
        var collision = CreateStaticCollision();
        Enter(rig, CreateEntity(rig, collision));
        collision.InitializeWithWorld(rig.World);

        collision.Detach();
        int before = rig.Refreshes;
        collision.LocalTransform.Position = new Vector3(3f, 0f, 0f);

        Assert.Equal(before, rig.Refreshes);
    }

    [Fact]
    public void Detach_ReleasesTheBodies_ClearsTheOwner_AndDetachesTheSceneChildren()
    {
        using var rig = new Rig(GameplayExecutionPolicies.Runtime);
        var collision = CreateStaticCollision(fixtureCount: 2);
        var entity = CreateEntity(rig, collision);
        var sceneChild = new TestSceneComponent();
        collision.AddChildComponent(sceneChild);
        Enter(rig, entity);
        Assert.Same(entity, collision.Owner);
        Assert.Same(entity, sceneChild.Owner);
        Assert.Equal(2, rig.Physics.CollisionObjectCount);

        collision.Detach();

        Assert.Null(collision.Owner);
        Assert.Null(sceneChild.Owner);
        Assert.Empty(collision.Bodies);
        Assert.Equal(0, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void ADetachedComponentBuildsNothing_AndEnteringAgainBuildsOneSet()
    {
        using var rig = new Rig(GameplayExecutionPolicies.Runtime);
        var collision = CreateStaticCollision();
        var entity = CreateEntity(rig, collision);
        Enter(rig, entity);

        ManualEntityEntry.Leave(entity);
        collision.OnEnabledValueChange(); // no owner, no world: nothing to build
        Assert.Empty(collision.Bodies);

        entity.AttachDetachedComponents();
        Enter(rig, entity);
        collision.InitializeWithWorld(rig.World);

        Assert.Single(collision.Bodies);
        Assert.Equal(1, rig.Physics.CollisionObjectCount);
    }

    [Fact]
    public void ThePhysicsComponentHasNoFinalizer()
    {
        var finalizer = typeof(PhysicsBaseComponent).GetMethod("Finalize", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        Assert.Null(finalizer);
    }

    [Fact]
    public void AssigningTheSameIsEnabledValue_NotifiesNoComponent_ARealChangeNotifiesOnce()
    {
        var entity = new Entity();
        var root = new EnabledCountingComponent();
        entity.RootComponent = root;
        var listed = new EnabledCountingComponent();
        entity.AddComponent(listed);
        var child = new Entity();
        var childRoot = new EnabledCountingComponent();
        child.RootComponent = childRoot;
        entity.AddChild(child);
        Assert.True(entity.IsEnabled);

        entity.IsEnabled = true;

        Assert.Equal(0, root.Notifications);
        Assert.Equal(0, listed.Notifications);
        Assert.Equal(0, childRoot.Notifications);

        entity.IsEnabled = false;
        entity.IsEnabled = false;

        Assert.Equal(1, root.Notifications);
        Assert.Equal(1, listed.Notifications);
        Assert.Equal(1, childRoot.Notifications);
        Assert.False(entity.IsEnabled);

        entity.IsEnabled = true;

        Assert.Equal(2, root.Notifications);
        Assert.Equal(2, listed.Notifications);
        Assert.Equal(2, childRoot.Notifications);
    }

    [Fact]
    public void DestroyAndReActivate_NotifyOnlyARealChange()
    {
        var entity = new Entity();
        var root = new EnabledCountingComponent();
        entity.RootComponent = root;

        entity.ReActivate(); // already enabled
        Assert.Equal(0, root.Notifications);

        entity.Destroy();
        entity.Destroy(); // already disabled
        Assert.Equal(1, root.Notifications);

        entity.ReActivate();
        entity.ReActivate();
        Assert.Equal(2, root.Notifications);
    }
}
