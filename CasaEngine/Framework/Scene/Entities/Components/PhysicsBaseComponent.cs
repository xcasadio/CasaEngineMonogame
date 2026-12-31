using CasaEngine.Core.Serialization;
using CasaEngine.Core.Logging;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Application.Components.Physics;
using CasaEngine.Framework.Physics;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scene.Entities.Components;

public abstract class PhysicsBaseComponent : SceneComponent, ICollideableComponent
{
    protected IPhysicsWorld PhysicsWorld;
    private BoundingBox _boundingBox;

    //  What _boundingBox was computed from: it is good while neither the mark count nor the matrix changed. Reading it leaves
    //  IsBoundingBoxDirty as it is, for the world that has to move the entity in its index (ADR-0572).
    private Matrix _boundingBoxMatrix;
    private int _boundingBoxMark = -1;

    //  The mark count the bodies were last put back in place for, in a world that manages its views itself (editor preview).
    private int _appliedBoundsMark = -1;
    private bool _lock;
    private bool _disabledWhileRebuilding;
    private bool _simulatePhysics = true;

    // The world whose step end this component waits for to apply SimulatePhysics, and what it asked it to call.
    private Application.Components.Physics.PhysicsWorld _awaitedStep;
    private Action _applyAfterStep;

    // A dynamic body without mass is reported once, whatever the number of times its bodies are built.
    private bool _reportedNoMass;

    // True while bodies are wanted but the component has no size on an axis: Update builds them once it has one.
    private bool _awaitsSize;

    // The mirrors the bodies were built with: those of the spatial parents, and their product with those of the component's
    // own scale, which the fixtures of the bodies carry.
    private Vector3 _parentMirrorSigns = Vector3.One;
    private Vector3 _bodyMirrorSigns = Vector3.One;

    // A size under this is zero.
    private const float NullBodyScale = 1e-6f;

    // The last write of a dynamic body to the scene: the pose of the body, where that left this component, and the mirrors
    // it was written under. While none of them changes there is nothing to write (ADR-0499).
    private Matrix _writtenBodyPose;
    private Matrix _writtenScenePose;
    private Vector3 _writtenMirrorSigns;

    // The number of spatial ancestors, so that a parent is written before what hangs under it.
    internal int PoseDepth { get; set; }
    // The update of the world this component was last queued in: once per update, however often it is updated.
    private int _queuedPoseWrite;

    //dynamic object
    private Vector3 _velocity;
    //The velocity a game gives a dynamic component before its body exists (a script initialized with the entity runs before
    //OnEnable builds the bodies, ADR-0257): the body takes it when it is built.
    private Vector3 _pendingDynamicVelocity;
    private float _maxSpeed;
    private float _maxForce;
    private float _maxTurnRate;

    //One body per collision profile used by the fixtures of this component.
    protected readonly List<PhysicsBody> _bodies = new();
    private readonly List<FixtureGroup> _fixtureGroups = new();

    public IReadOnlyList<PhysicsBody> Bodies => _bodies;

    public HashSet<Collision> Collisions { get; } = new();
    public PhysicsType PhysicsType => PhysicsDefinition.PhysicsType;
    public PhysicsDefinition PhysicsDefinition { get; }

    /// <summary>
    /// Whether the component has bodies while it is active. A change during play creates or removes them at once, or at the
    /// end of the physics step when it comes from one (a contact callback), since a step cannot lose a body (ADR-0585).
    /// </summary>
    [SerializedProperty("simulate_physics")]
    public bool SimulatePhysics
    {
        get => _simulatePhysics;
        set
        {
            if (_simulatePhysics == value)
            {
                return;
            }

            _simulatePhysics = value;
            ApplySimulatePhysics();
        }
    }

    /// <summary>
    /// The single body of a dynamic component, the only one physics may write back to the scene.
    /// </summary>
    protected PhysicsBody DynamicBody => PhysicsType == PhysicsType.Dynamic && _bodies.Count > 0 ? _bodies[0] : null;

    public Vector3 Velocity
    {
        get
        {
            var dynamicBody = DynamicBody;
            if (dynamicBody != null)
            {
                return dynamicBody.LinearVelocity;
            }

            return PhysicsType switch
            {
                PhysicsType.Kinetic => _velocity,
                PhysicsType.Dynamic => _pendingDynamicVelocity,
                _ => Vector3.Zero
            };
        }
        set
        {
            var dynamicBody = DynamicBody;
            if (dynamicBody != null)
            {
                dynamicBody.LinearVelocity = value;
                return;
            }

            if (PhysicsType == PhysicsType.Kinetic)
            {
                _velocity = value;
            }
            else if (PhysicsType == PhysicsType.Dynamic)
            {
                _pendingDynamicVelocity = value;
            }
        }
    }

    protected PhysicsBaseComponent()
    {
        PhysicsDefinition = new();
        PhysicsDefinition.PhysicsType = PhysicsType.Static;
    }

    /// <summary>Additive constructor for callers assigning a deterministic id (see <see cref="ObjectBase(Guid)"/>).</summary>
    protected PhysicsBaseComponent(Guid id) : base(id)
    {
        PhysicsDefinition = new();
        PhysicsDefinition.PhysicsType = PhysicsType.Static;
    }

    protected PhysicsBaseComponent(PhysicsBaseComponent other) : base(other)
    {
        _velocity = other._velocity;
        _maxSpeed = other._maxSpeed;
        _maxForce = other._maxForce;
        _maxTurnRate = other._maxTurnRate;
        PhysicsDefinition = new(other.PhysicsDefinition);
        SimulatePhysics = other.SimulatePhysics;
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);

        //A repeated entry first gives back what the previous one holds, from the world that holds it (ADR-0250).
        DestroyPhysicsObject();
        UnsubscribeTransformHandlers();

        PhysicsWorld = world.PhysicsWorld;
        System.Diagnostics.Debug.Assert(PhysicsWorld != null);

        if (world.ExecutionPolicy.UseExternalViewManagement)
        {
            LocalTransform.PositionChanged += OnPositionChanged;
            LocalTransform.OrientationChanged += OnOrientationChanged;
        }

        //The world constrains its bodies before they are built: the definition is consumed at creation.
        PhysicsWorld?.SpacePolicy?.ApplyDefaultConstraints(PhysicsDefinition);

        //The bodies are OnEnable's (ADR-0257): an entity that enters, enabled or not, has none until it is active. A component that
        //is already active when a game initializes it again has no OnEnable coming, so it takes its bodies back here.
        if (IsActiveInWorld)
        {
            CreatePhysicsObject();
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        CreatePhysicsObject();
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        DestroyPhysicsObject();
    }

    protected abstract BoundingBox ComputeBoundingBox();

    public override BoundingBox GetBoundingBox()
    {
        Matrix world = Owner != null ? WorldMatrixWithScale : Matrix.Identity;
        if (_boundingBoxMark != BoundsMarkCount || world != _boundingBoxMatrix)
        {
            _boundingBox = ComputeBoundingBox();

            if (Owner != null)
            {
                _boundingBox = _boundingBox.Transform(world);
            }

            _boundingBoxMatrix = world;
            _boundingBoxMark = BoundsMarkCount;
        }

        return _boundingBox;
    }

    public override void Attach(Entity actor)
    {
        base.Attach(actor);
        ComputeBoundingBox();
    }

    public override void Detach()
    {
        UnsubscribeTransformHandlers();
        DestroyPhysicsObject();
        PhysicsWorld = null;

        //After the release: the base reads the owner to stop the coroutines, then clears it and detaches the children.
        base.Detach();
    }

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);

        if (_awaitsSize && HasSize())
        {
            CreatePhysicsObject();
        }

        if (_bodies.Count > 0 && PhysicsType != PhysicsType.Dynamic)
        {
            FollowParentMirrors();

            // Rebuilding ends the contacts, and a script told so may remove this component.
            if (Owner?.World == null)
            {
                return;
            }
        }

        if (!Owner.World.ExecutionPolicy.UpdatePhysicsComponents)
        {
            if (Owner.World.ExecutionPolicy.UseExternalViewManagement && _appliedBoundsMark != BoundsMarkCount)
            {
                _appliedBoundsMark = BoundsMarkCount;
                ApplyPhysicsWorldTransform();
            }

            return;
        }

        if (PhysicsType == PhysicsType.Kinetic)
        {
            SyncTransformFromScene();
            return;
        }

        //Only a dynamic body drives the scene: static and kinetic components are driven by gameplay.
        var dynamicBody = DynamicBody;

        if (dynamicBody != null && Parent != null)
        {
            // Here for what the scripts of this update read, and after the step for what is drawn (ADR-0499).
            WriteBodyPoseIfChanged(dynamicBody.WorldTransform);
            var world = Owner.World;
            if (_queuedPoseWrite != world.UpdateSequence)
            {
                _queuedPoseWrite = world.UpdateSequence;
                world.QueueDynamicPoseWrite(this);
            }
        }
    }

    // A kinetic volume carried by a moved entity goes with it, so that it is not left a step behind what is drawn.
    internal override void OnMovedByPhysics()
    {
        base.OnMovedByPhysics();

        if (PhysicsType == PhysicsType.Kinetic && _bodies.Count > 0 && Owner.World.ExecutionPolicy.UpdatePhysicsComponents)
        {
            SyncTransformFromScene();
        }
    }

    /// <summary>
    /// Writes the pose of the dynamic body to the scene after a step of the physics (ADR-0499). False when there is nothing
    /// to write: no dynamic body any more, or neither the body nor this component moved since the last write.
    /// </summary>
    internal bool WriteSteppedBodyPose()
    {
        var dynamicBody = DynamicBody;
        if (dynamicBody == null || Parent == null)
        {
            return false;
        }

        return WriteBodyPoseIfChanged(dynamicBody.WorldTransform);
    }

    // The scene pose is part of the key: an ancestor written since (a dynamic parent), or a script, moved this component
    // though its body stayed.
    private bool WriteBodyPoseIfChanged(Matrix pose)
    {
        var mirrorSigns = SpriteCollisionHelper.GetParentMirrorSigns(this);
        if (pose == _writtenBodyPose && mirrorSigns == _writtenMirrorSigns && PhysicsWorldMatrix == _writtenScenePose)
        {
            return false;
        }

        if (SpriteCollisionHelper.HasMirroringParent(this))
        {
            WriteBodyPoseToMirroredParent(pose);
        }
        else
        {
            WriteBodyPoseToParent(pose);
        }

        _writtenBodyPose = pose;
        _writtenMirrorSigns = mirrorSigns;
        _writtenScenePose = PhysicsWorldMatrix;
        return true;
    }

    // A parent mirrored in play: a static or kinetic body is built again with its fixtures on the side of the image. Where
    // the mirror moves no fixture, the body and its contacts are kept and only turned. A dynamic body keeps its bodies, and
    // with them its motion.
    private void FollowParentMirrors()
    {
        var parentSigns = SpriteCollisionHelper.GetParentMirrorSigns(this);
        if (parentSigns == _parentMirrorSigns)
        {
            return;
        }

        for (int groupIndex = 0; groupIndex < _fixtureGroups.Count; groupIndex++)
        {
            var fixtures = _fixtureGroups[groupIndex].Fixtures;
            for (int i = 0; i < fixtures.Count; i++)
            {
                if (!fixtures[i].HasIdentityPose)
                {
                    ReCreatePhysicsObject();
                    return;
                }
            }
        }

        // A sign is its own inverse: the mirror of the component's own scale stays in the product.
        _bodyMirrorSigns *= _parentMirrorSigns * parentSigns;
        _parentMirrorSigns = parentSigns;
        ApplyPhysicsWorldTransform();
    }

    /// <summary>
    /// Gives the parent component the local pose that puts this component where the body is (ADR-0431). The target is the
    /// absolute pose of the body, so a body at rest does not drift. The scales are not written.
    /// </summary>
    private void WriteBodyPoseToParent(Matrix body)
    {
        body.Decompose(out _, out var rotation, out var position);

        //A component without an offset whose parent has nothing above it: the pose of the body is the local pose, to the bit.
        if (Parent.SpatialParent == null && LocalPosition == Vector3.Zero && LocalOrientation == Quaternion.Identity)
        {
            Parent.LocalTransform.Position = position;
            Parent.LocalTransform.Orientation = rotation;
            return;
        }

        //The rotation first: it moves the offset this component stands at, which the translation then measures.
        Parent.Orientation = rotation * Quaternion.Inverse(LocalOrientation);
        Parent.Position += position - Position;
    }

    /// <summary>
    /// <see cref="WriteBodyPoseToParent"/> under a mirroring parent (ADR-0461): the exact inverse of the turn a dynamic body
    /// is built with, <see cref="SpriteCollisionHelper.GetMirroredOrientation"/>, so that a body at rest does not turn its
    /// parent, under parents scaled unevenly too.
    /// </summary>
    private void WriteBodyPoseToMirroredParent(Matrix body)
    {
        body.Decompose(out _, out var rotation, out var position);

        var own = SpriteCollisionHelper.Conjugate(Matrix.CreateFromQuaternion(LocalOrientation),
            SpriteCollisionHelper.GetParentMirrorSigns(this));
        var parentTurn = Matrix.Transpose(own) * Matrix.CreateFromQuaternion(rotation);
        var frame = SpriteCollisionHelper.GetMirroredFrame(Parent, out var signs);
        var local = SpriteCollisionHelper.Conjugate(parentTurn * Matrix.Transpose(frame), signs);

        Parent.LocalOrientation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(local));
        Parent.Position += position - Position;
    }

    /// <summary>
    /// The matrix the bodies are placed with: <see cref="SceneComponent.PhysicsWorldMatrix"/>, and under a mirroring parent
    /// its place with another turn (ADR-0461). A static or kinetic body takes the axes of the drawn matrix, the mirrors its
    /// fixtures carry taken back; a dynamic one, which drives the scene, takes a turn that can be written back.
    /// </summary>
    private Matrix GetBodyWorldMatrix()
    {
        var world = PhysicsWorldMatrix;
        if (!SpriteCollisionHelper.HasMirroringParent(this))
        {
            return world;
        }

        Matrix orientation;
        if (PhysicsType == PhysicsType.Dynamic)
        {
            orientation = SpriteCollisionHelper.GetMirroredOrientation(this);
        }
        else
        {
            var drawnWorld = WorldMatrixWithScale;
            if (!SpriteCollisionHelper.TryGetDrawnOrientation(in drawnWorld, _bodyMirrorSigns.X, _bodyMirrorSigns.Y,
                    out orientation))
            {
                return world;
            }
        }

        orientation.Translation = world.Translation;
        return orientation;
    }

    /// <summary>The mirrors the fixtures of the bodies of this component carry, or would carry if they were built now.</summary>
    internal Vector3 BodyMirrorSigns => _bodies.Count > 0
        ? _bodyMirrorSigns
        : SpriteCollisionHelper.GetMirrorSigns(LocalScale) * SpriteCollisionHelper.GetParentMirrorSigns(this);

    private void ApplySimulatePhysics()
    {
        if (PhysicsWorld is Application.Components.Physics.PhysicsWorld { IsStepping: true } stepping)
        {
            if (_awaitedStep == null)
            {
                _awaitedStep = stepping;
                _applyAfterStep ??= ApplyAwaitedSimulatePhysics;
                stepping.Stepped += _applyAfterStep;
            }

            return;
        }

        if (_simulatePhysics)
        {
            CreatePhysicsObject();
        }
        else
        {
            DestroyPhysicsObject();
        }
    }

    private void ApplyAwaitedSimulatePhysics()
    {
        _awaitedStep.Stepped -= _applyAfterStep;
        _awaitedStep = null;
        ApplySimulatePhysics();
    }

    public void DisablePhysics()
    {
        _disabledWhileRebuilding = true;
        DestroyPhysicsObject();
    }

    private void CreatePhysicsObject()
    {
        //One set of bodies at most, and only while the component is active in its world (ADR-0257).
        if (PhysicsWorld == null || !SimulatePhysics || !IsActiveInWorld || _bodies.Count > 0)
        {
            return;
        }

        var fixtures = GetFixtures();
        if (fixtures == null || fixtures.Count == 0)
        {
            return;
        }

        //A shape cannot take a zero scale (ADR-0458).
        _awaitsSize = !HasSize();
        if (_awaitsSize)
        {
            return;
        }

        BuildFixtureGroups(fixtures);

        if (PhysicsType == PhysicsType.Dynamic && _fixtureGroups.Count > 1)
        {
            int profileCount = _fixtureGroups.Count;
            _fixtureGroups.Clear();
            throw new InvalidOperationException(
                $"Entity '{Owner?.Name}': the dynamic collision component '{Name}' must use a single collision profile, it uses {profileCount} of them.");
        }

        //A shape takes the size of the scale; a negative axis, of the component or of a parent, mirrors the poses of the
        //fixtures (ADR-0458, ADR-0461).
        var scale = LocalScale;
        var bodyScale = new Vector3(MathF.Abs(scale.X), MathF.Abs(scale.Y), MathF.Abs(scale.Z));
        _parentMirrorSigns = SpriteCollisionHelper.GetParentMirrorSigns(this);
        var signs = SpriteCollisionHelper.GetMirrorSigns(scale) * _parentMirrorSigns;
        _bodyMirrorSigns = signs;
        var worldMatrix = GetBodyWorldMatrix();

        for (int i = 0; i < _fixtureGroups.Count; i++)
        {
            var group = _fixtureGroups[i];
            if (signs != Vector3.One)
            {
                for (int fixtureIndex = 0; fixtureIndex < group.Fixtures.Count; fixtureIndex++)
                {
                    group.Fixtures[fixtureIndex] = group.Fixtures[fixtureIndex].Mirrored(signs.X, signs.Y, signs.Z);
                }
            }

            _bodies.Add(CreateBody(group, bodyScale, ref worldMatrix));
        }

        if (PhysicsType == PhysicsType.Dynamic && PhysicsDefinition.Mass == 0f && !_reportedNoMass)
        {
            _reportedNoMass = true;
            Logs.WriteWarning($"Entity '{Owner?.Name}': the dynamic collision component '{Name}' has no mass, so it does not move.");
        }

        if (_pendingDynamicVelocity != Vector3.Zero && DynamicBody is { } dynamicBody)
        {
            dynamicBody.LinearVelocity = _pendingDynamicVelocity;
        }

        _pendingDynamicVelocity = Vector3.Zero;
    }

    private bool HasSize()
    {
        var scale = LocalScale;
        return MathF.Abs(scale.X) > NullBodyScale && MathF.Abs(scale.Y) > NullBodyScale && MathF.Abs(scale.Z) > NullBodyScale;
    }

    private PhysicsBody CreateBody(FixtureGroup group, Vector3 bodyScale, ref Matrix worldMatrix)
    {
        var fixtures = group.Fixtures;
        var singleFixture = fixtures.Count == 1 && fixtures[0].HasIdentityPose ? fixtures[0] : null;

        switch (PhysicsType)
        {
            case PhysicsType.Static:
                return singleFixture != null
                    ? PhysicsWorld.AddStaticObject(singleFixture.Shape, bodyScale, ref worldMatrix, this, PhysicsDefinition, group.ProfileId, singleFixture.Tag)
                    : PhysicsWorld.AddStaticObject(fixtures, bodyScale, ref worldMatrix, this, PhysicsDefinition, group.ProfileId);

            case PhysicsType.Kinetic:
                return singleFixture != null
                    ? PhysicsWorld.AddGhostObject(singleFixture.Shape, bodyScale, ref worldMatrix, this, group.ProfileId, singleFixture.Tag)
                    : PhysicsWorld.AddGhostObject(fixtures, bodyScale, ref worldMatrix, this, group.ProfileId);

            default:
                return singleFixture != null
                    ? PhysicsWorld.AddRigidBody(singleFixture.Shape, bodyScale, ref worldMatrix, this, PhysicsDefinition, group.ProfileId, singleFixture.Tag)
                    : PhysicsWorld.AddRigidBody(fixtures, bodyScale, ref worldMatrix, this, PhysicsDefinition, group.ProfileId);
        }
    }

    /// <summary>
    /// Splits the fixtures per resolved collision profile, keeping the fixture order inside each group.
    /// </summary>
    private void BuildFixtureGroups(IReadOnlyList<ColliderFixture> fixtures)
    {
        _fixtureGroups.Clear();

        var collisionProfiles = GameSettings.PhysicsEngineSettings.CollisionProfiles;
        int componentProfileId = collisionProfiles.ResolveProfileId(PhysicsDefinition);

        for (int i = 0; i < fixtures.Count; i++)
        {
            var fixture = fixtures[i];
            if (fixture.Shape == null)
            {
                throw new InvalidOperationException(
                    $"Entity '{Owner?.Name}': collider fixture {i} of the collision component '{Name}' has no shape.");
            }

            int profileId = string.IsNullOrEmpty(fixture.ProfileName)
                ? componentProfileId
                : collisionProfiles.GetProfileId(fixture.ProfileName);

            FixtureGroup group = null;
            for (int groupIndex = 0; groupIndex < _fixtureGroups.Count; groupIndex++)
            {
                if (_fixtureGroups[groupIndex].ProfileId == profileId)
                {
                    group = _fixtureGroups[groupIndex];
                    break;
                }
            }

            if (group == null)
            {
                group = new FixtureGroup(profileId);
                _fixtureGroups.Add(group);
            }

            group.Fixtures.Add(fixture);
        }
    }

    protected abstract IReadOnlyList<ColliderFixture> GetFixtures();

    private void DestroyPhysicsObject()
    {
        _awaitsSize = false;
        _writtenBodyPose = default;
        _queuedPoseWrite = 0;

        if (PhysicsWorld == null)
        {
            return;
        }

        for (int i = 0; i < _bodies.Count; i++)
        {
            var body = _bodies[i];
            if (body.IsRigidBody)
            {
                PhysicsWorld.RemoveRigidBody(body);
            }
            else
            {
                PhysicsWorld.RemoveCollisionObject(body);
            }

            body.Dispose();
        }

        _bodies.Clear();
        _fixtureGroups.Clear();

        PhysicsWorld.ClearCollisionDataFrom(this);
    }

    public void ApplyImpulse(Vector3 impulse, Vector3 relativePosition)
    {
        //Only a dynamic body answers impulses.
        DynamicBody?.ApplyImpulse(impulse, relativePosition);
    }

    public void AdvanceKinematic(float elapsedTime)
    {
        if (PhysicsType != PhysicsType.Kinetic || Parent == null)
        {
            return;
        }

        Parent.LocalTransform.Position += _velocity * elapsedTime;
        SyncTransformFromScene();
    }

    public void SyncTransformFromScene()
    {
        if (_bodies.Count == 0)
        {
            return;
        }

        ApplyPhysicsWorldTransform();
        IsBoundingBoxDirty = true;
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        if (element["physics_definition"] is not JObject definition)
        {
            throw new InvalidDataException($"Collision component '{Name}' has no 'physics_definition'.");
        }

        PhysicsDefinition.Load(definition);
    }

    protected void ReCreatePhysicsObject()
    {
        if (_lock)
        {
            return;
        }

        _lock = true;
        _disabledWhileRebuilding = false;

        try
        {
            try
            {
                DestroyPhysicsObject();
            }
            finally
            {
                // A script told that a contact ended may have disabled the physics. One that throws leaves the bodies
                // destroyed: they are built before its exception goes up.
                if (!_disabledWhileRebuilding)
                {
                    CreatePhysicsObject();
                }
            }
        }
        finally
        {
            _lock = false;
        }
    }

    private void UnsubscribeTransformHandlers()
    {
        LocalTransform.PositionChanged -= OnPositionChanged;
        LocalTransform.OrientationChanged -= OnOrientationChanged;
    }

    private void OnPositionChanged(object sender, EventArgs e)
    {
        ApplyPhysicsWorldTransform();
        IsBoundingBoxDirty = true;
    }

    private void OnOrientationChanged(object sender, EventArgs e)
    {
        ApplyPhysicsWorldTransform();
        IsBoundingBoxDirty = true;
    }

    /// <summary>
    /// A group shift (ADR-0323) moves the pose of every body by the offset and keeps its velocity (and, for a body whose
    /// translation is locked on an axis, the position it is held at), then refreshes the broad phase bounds, whatever the
    /// mobility: a dynamic body would otherwise write its old pose back to the scene, a kinetic one is resynchronized from the
    /// scene by its next update, and a static one is never moved by anything but gameplay. Under a policy that manages the
    /// views itself the scene is the authority and a shifted root already pushed its pose through the transform handlers: the
    /// pose is taken from the scene again, so that it is not moved twice.
    /// </summary>
    internal override void OnEntityShifted(Vector3 offset)
    {
        if (_bodies.Count == 0)
        {
            return;
        }

        if (Owner?.World?.ExecutionPolicy.UseExternalViewManagement == true)
        {
            ApplyPhysicsWorldTransform();
            return;
        }

        for (int i = 0; i < _bodies.Count; i++)
        {
            var body = _bodies[i];
            body.Translate(offset);
            PhysicsWorld?.RefreshBodyAabb(body);
        }
    }

    internal override void OnAncestorMoved()
    {
        base.OnAncestorMoved();
        ApplyPhysicsWorldTransform();
    }

    private void ApplyPhysicsWorldTransform()
    {
        if (_bodies.Count == 0)
        {
            return;
        }

        Matrix worldTransform = GetBodyWorldMatrix();

        for (int i = 0; i < _bodies.Count; i++)
        {
            var body = _bodies[i];
            body.WorldTransform = worldTransform;
            PhysicsWorld?.RefreshBodyAabb(body);
        }
    }

    private sealed class FixtureGroup
    {
        public FixtureGroup(int profileId)
        {
            ProfileId = profileId;
        }

        public int ProfileId { get; }

        public List<ColliderFixture> Fixtures { get; } = new();
    }
}