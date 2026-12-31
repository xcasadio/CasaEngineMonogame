using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.CharacterMotion;
using CasaEngine.Framework.Scene.Solids;
using CasaEngine.Framework.Scene.WalkMeshes;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Heading mode of the character controller (<see cref="CharacterFieldMoveMode.HeadingDeflect"/>, ADR-0268, ADR-0283): active
/// while <see cref="CharacterControllerSettings.FieldMoveMode"/> is <c>HeadingDeflect</c> and
/// <see cref="Scene.World.World.CollisionField"/> is a <see cref="TriangleMeshCollisionField"/>.
/// </summary>
/// <remarks>
/// <para>In this mode the controller does not apply gravity, does not snap to the ground by footprint corners and does not
/// bisect against the field: the foot rests on the plane of the triangle under the center of the character (plus
/// <see cref="CharacterControllerSettings.GroundOffset"/>), and a step is resolved by <see cref="TriangleMeshLocator"/>.
/// The up axis and the two axes of the heading plane (a, b) are those of the field. A heading is an angle, in radians,
/// whose zero is the first heading axis <c>a</c> (<see cref="TriangleMeshCollisionField.HeadingAxisA"/>) and whose sense
/// <b>follows the winding</b> of the mesh (<see cref="TriangleMeshCollisionField.HeadingSign"/>): it grows clockwise
/// seen from +up on a counter-clockwise mesh, direction(h) = a cos h - b sin h, and counter-clockwise on a clockwise mesh,
/// direction(h) = a cos h + b sin h. A clockwise mesh is the mirror image of a counter-clockwise one, so a walker on it behaves
/// as the exact mirror image of the same walker on the counter-clockwise mesh, ties included, with headings of equal value.
/// With this sense the correction of a wall straight ahead (see below), which turns by the side of the wall edge in the
/// stored vertex order, makes the heading follow the wall on both windings. Every conversion between a heading and a
/// direction goes through <see cref="TriangleMeshCollisionField.GetHeadingDirection"/> and
/// <see cref="TriangleMeshCollisionField.GetHeadingOfDirection"/>.</para>
/// <para>Each step: the heading is the one of the current move intent; the step is the speed (the intent length times
/// <see cref="CharacterControllerSettings.MaxHorizontalSpeed"/>, reached at <see cref="CharacterControllerSettings.Acceleration"/>)
/// times the elapsed time, shortened by the slope; then up to <see cref="CharacterControllerSettings.MaxPasses"/> deflection
/// passes turn the heading away from the walls and the obstacles seen by a probe at +<see cref="CharacterControllerSettings.ProbeAngle"/>
/// from the heading (the "left" probe of the design, which lies on the right of the character on a counter-clockwise mesh, where the heading grows clockwise, and on its left on a clockwise one),
/// a probe at -ProbeAngle and a front probe. The deflection
/// lasts one step: the next step starts again from the intent. Without intent there is no step and
/// <see cref="CurrentHeading"/> does not change.</para>
/// <para>An obstacle is, at each probe, an obstacle of the game probe (<see cref="Scene.World.World.MovementObstacleProbe"/>, asked
/// first) or a solid of <see cref="Scene.World.World.Solids"/>, both tested at the position of the probe. The entities touched
/// during the step are listed in <see cref="CharacterControllerContactReport.WalkMeshObstacles"/>; with
/// <see cref="CharacterControllerSettings.RaisesPushOnContact"/> each one that has a <see cref="SolidCylinderComponent"/> gets
/// <see cref="SolidCylinderComponent.Pushed"/>, once, after the step, in that order.</para>
/// </remarks>
public partial class CharacterControllerComponent
{
    //  Added above the root when the triangle under it is looked up, so that a root exactly on its plane is not lost to rounding.
    private const float AcquireProbeMargin = 1e-3f;

    //  Deflection passes left after a touched no-slide segment, for the next step.
    private const int NoSlideMaxPasses = 2;

    private TriangleMeshCollisionField _walkMeshField;
    private int _currentTriangleId = GroundSample.NoTriangle;
    private int _requestedTriangleId = GroundSample.NoTriangle;
    private readonly List<Entity> _walkMeshObstacles = new(8);

    //  Segment trigger data of the last step (see SegmentTriggerSystem): where the step started, the last point it tried to
    //  reach (refused or not), and whether this update ran a step at all.
    private bool _segmentStepValid;
    private Vector3 _segmentStepStart;
    private Vector3 _segmentStepCandidate;

    //  Set by a touched no-slide segment: the next step runs with at most two deflection passes.
    private bool _limitNextStepPasses;
    private int _stepMaxPasses;

    private CharacterExternalMove _externalMove;

    /// <summary>
    /// Index of the triangle of the field the character stands on in the heading mode, or <see cref="GroundSample.NoTriangle"/> (-1)
    /// when there is none: another mode, no triangle field in the world, or no triangle under the character yet.
    /// </summary>
    public int CurrentTriangleId => _currentTriangleId;

    /// <summary>
    /// Heading of the last step, in radians, from the first heading axis, in the sense of the winding of the mesh (see the remarks of this partial class), after deflection. Not reset by a step
    /// refused or without intent.
    /// </summary>
    public float CurrentHeading { get; private set; }

    /// <summary>
    /// Places the character at <paramref name="position"/> on the triangle <paramref name="triangleId"/> (an index of the mesh;
    /// in the heading mode the root is put on the plane of that triangle), and clears the motion state like
    /// <see cref="Teleport(Vector3)"/>. With no triangle field in the world yet, or in another mode, the index is kept until the
    /// first update of the heading mode that finds a field; an index that mesh does not know is then ignored and the triangle is
    /// looked up under the character. An entity drawn interpolated is drawn at its new place, without interpolating the jump
    /// (ADR-0350).
    /// </summary>
    /// <exception cref="ArgumentException">A triangle field is installed and has no triangle with this index.</exception>
    public void Teleport(Vector3 position, int triangleId)
    {
        var rootComponent = ResolveRootComponent();
        var field = Owner.World?.CollisionField as TriangleMeshCollisionField;
        if (triangleId >= 0 && field != null && triangleId >= field.Mesh.TriangleCount)
        {
            throw new ArgumentException($"The triangle field has no triangle with index {triangleId} ({field.Mesh.TriangleCount} triangles).", nameof(triangleId));
        }

        rootComponent.Position = position;
        Stop();
        _lastCollisionHit = default;
        _fieldTriangle = -1;
        AcquireWalkMeshTriangleAfterPlacement(triangleId);

        // A teleport is a jump, not a movement: the entity is drawn at its new place until the next step (ADR-0350).
        rootComponent.ResetInterpolation();
    }

    /// <summary>
    /// The field of the world when this controller is in the heading mode (<see cref="CharacterFieldMoveMode.HeadingDeflect"/> and a
    /// <see cref="TriangleMeshCollisionField"/> in the world), otherwise null: the controller then runs the footprint path (ADR-0283).
    /// </summary>
    private TriangleMeshCollisionField ResolveHeadingField()
        => _settings.FieldMoveMode == CharacterFieldMoveMode.HeadingDeflect ? Owner?.World?.CollisionField as TriangleMeshCollisionField : null;

    /// <summary>The external move that drives the character (see <see cref="BeginExternalMove"/>), or null when the controller walks by itself.</summary>
    public CharacterExternalMove ExternalMove => _externalMove;

    /// <summary>
    /// Hands the position of the character to <paramref name="move"/> (a <see cref="JumpMove"/> or a <see cref="LadderMove"/>)
    /// until it is completed or <see cref="CancelExternalMove"/> is called. At each update of the controller that runs a step
    /// (so at the fixed step of the character motion system) the move writes the position and the current triangle; meanwhile the
    /// controller applies no gravity, does not look up the ground, does not test walls or obstacles, does not deflect, evaluates no
    /// segment event and leaves the heading, the orientation, the movement state and the ground information as they are. The move
    /// intent is not consumed: a <see cref="LadderMove"/> reads it. The motion of the controller is not part of
    /// <see cref="CaptureStateSnapshot"/>; <see cref="RestoreStateSnapshot"/> and <see cref="Teleport(Vector3, int)"/> cancel it.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="move"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The controller is not in the heading mode with a triangle field in the world, the character has no root, a move is already active, or <paramref name="move"/> was already used.</exception>
    /// <exception cref="ArgumentException">The move names a triangle the field does not know.</exception>
    public void BeginExternalMove(CharacterExternalMove move)
    {
        ArgumentNullException.ThrowIfNull(move);
        var walkMesh = ResolveHeadingField();
        if (walkMesh == null || Owner.RootComponent == null)
        {
            throw new InvalidOperationException(
                $"An external move needs a character with a root component, the field move mode {nameof(CharacterFieldMoveMode.HeadingDeflect)} and a triangle field in its world.");
        }

        if (_externalMove != null)
        {
            throw new InvalidOperationException($"Entity '{Owner.Name}' already has an active external move ({_externalMove.GetType().Name}): cancel it first.");
        }

        move.StartMove(this, walkMesh, Owner.RootComponent.Position);
        _externalMove = move;
    }

    /// <summary>Ends the active external move, if any, leaving the character where it is and on the triangle it has; the move is not completed.</summary>
    public void CancelExternalMove()
    {
        _externalMove = null;
    }

    /// <summary>Writes the position of the root and the current triangle: what an external move does at each step.</summary>
    internal void SetExternalPlacement(Vector3 position, int triangleId)
    {
        Owner.RootComponent.Position = position;
        _currentTriangleId = triangleId;
    }

    /// <summary>
    /// After the root was placed by <see cref="Teleport(Vector3, int)"/> or <see cref="RestoreStateSnapshot"/>: takes
    /// <paramref name="requestedTriangleId"/> when there is one (>= 0), else the triangle under the root.
    /// </summary>
    private void AcquireWalkMeshTriangleAfterPlacement(int requestedTriangleId)
    {
        _externalMove = null;
        _currentTriangleId = GroundSample.NoTriangle;
        _requestedTriangleId = requestedTriangleId;
        var walkMesh = ResolveHeadingField();
        if (walkMesh != null && Owner.RootComponent != null)
        {
            AcquireWalkMeshTriangle(Owner.RootComponent, walkMesh);
        }
    }

    /// <summary>True when the last update ran a step in the heading mode, so that <see cref="SegmentStepStart"/> and <see cref="SegmentStepCandidate"/> are set.</summary>
    internal bool SegmentStepValid => _segmentStepValid;

    /// <summary>Position of the root before the last step.</summary>
    internal Vector3 SegmentStepStart => _segmentStepStart;

    /// <summary>
    /// Last point the last step tried to reach: the final position when the step was accepted, the point of the last deflection
    /// pass when it was refused, the start when there was no step.
    /// </summary>
    internal Vector3 SegmentStepCandidate => _segmentStepCandidate;

    /// <summary>Segments this character touched at the last evaluation, by increasing id (state of <see cref="SegmentTriggerSystem"/>).</summary>
    internal List<SegmentTrigger> SegmentTouches { get; } = new(4);

    /// <summary>Work list of <see cref="SegmentTriggerSystem"/>, swapped with <see cref="SegmentTouches"/>.</summary>
    internal List<SegmentTrigger> SegmentTouchesNext { get; } = new(4);

    /// <summary>The next step of this character runs with at most two deflection passes (a touched no-slide segment).</summary>
    internal void LimitNextStepPasses() => _limitNextStepPasses = true;

    /// <summary>
    /// The two axes of the heading plane of the field of the world, as <see cref="TriangleMeshCollisionField.HeadingAxisA"/> and
    /// <see cref="TriangleMeshCollisionField.HeadingAxisB"/>, the frame in which <see cref="CurrentHeading"/> is expressed, and the
    /// field that gives the sense of the heading. False when this controller is not in the heading mode.
    /// </summary>
    internal bool TryGetWalkMeshAxes(out Vector3 axisA, out Vector3 axisB, out TriangleMeshCollisionField walkMeshField)
    {
        var walkMesh = ResolveHeadingField();
        if (walkMesh != null)
        {
            axisA = AxisVector(walkMesh.HeadingAxisA);
            axisB = AxisVector(walkMesh.HeadingAxisB);
            walkMeshField = walkMesh;
            return true;
        }

        axisA = default;
        axisB = default;
        walkMeshField = null;
        return false;
    }

    /// <summary>
    /// Up axis and the two horizontal axes (in the X, Y, Z order, as the intent maps onto them) a motion driver must use to
    /// turn a world displacement into a move intent: those of the field when the controller is in the heading mode, else those
    /// of the simulation space policy.
    /// </summary>
    internal void GetMotionAxes(out Vector3 up, out Vector3 horizontal1, out Vector3 horizontal2)
    {
        up = ResolveHeadingField() is { } walkMesh ? walkMesh.Up : ResolveUp();
        (horizontal1, horizontal2) = ResolveHorizontalAxes(up);
    }

    /// <summary>Whether the controller is in the heading mode: <see cref="CharacterFieldMoveMode.HeadingDeflect"/> with a triangle field in its world.</summary>
    internal bool IsOnWalkMeshWorld => ResolveHeadingField() != null;

    /// <summary>
    /// <see cref="Move"/> in the heading mode: the horizontal part of <paramref name="requestedDisplacement"/> is walked by
    /// the steps of the walk (walls, locked triangles, obstacles, deflection), its up part is ignored and the root stays on the
    /// plane of the triangle under it (ADR-0582). A displacement longer than the radius of the character is cut in steps of
    /// at most that length, so no obstacle is jumped over. <see cref="CurrentHeading"/>, the orientation, the velocity, the
    /// ground information and the segment step data are left as they are.
    /// </summary>
    private Vector3 MoveOnWalkMesh(SceneComponent rootComponent, TriangleMeshCollisionField walkMesh, Vector3 requestedDisplacement)
    {
        _walkMeshObstacles.Clear();

        if (!ReferenceEquals(_walkMeshField, walkMesh))
        {
            _currentTriangleId = GroundSample.NoTriangle;
        }

        var up = walkMesh.Up;
        var start = rootComponent.Position;
        var horizontal = requestedDisplacement - up * Vector3.Dot(requestedDisplacement, up);
        var length = horizontal.Length();
        var walked = Vector3.Zero;
        var accepted = true;

        // An external move owns the position of the character, and without a triangle there is no surface to stay on.
        if (_externalMove != null || (_currentTriangleId < 0 && !AcquireWalkMeshTriangle(rootComponent, walkMesh)))
        {
            accepted = false;
        }
        else if (length > 0f)
        {
            var axisA = AxisVector(walkMesh.HeadingAxisA);
            var axisB = AxisVector(walkMesh.HeadingAxisB);
            var heading = walkMesh.GetHeadingOfDirection(Vector3.Dot(horizontal, axisA) / length, Vector3.Dot(horizontal, axisB) / length);
            var stepCount = Math.Max(1, (int)MathF.Ceiling(length / _settings.Radius));
            var stepLength = length / stepCount;
            var currentHeading = CurrentHeading;
            var segmentCandidate = _segmentStepCandidate;
            _stepMaxPasses = _limitNextStepPasses ? Math.Min(NoSlideMaxPasses, _settings.MaxPasses) : _settings.MaxPasses;

            for (var step = 0; step < stepCount && accepted; step++)
            {
                var position = rootComponent.Position;
                accepted = TryWalkStep(walkMesh, up, axisA, axisB, position, stepLength, heading, out var target, out var triangleId, out var height, out var stepRequested);
                walked += stepRequested;
                if (accepted)
                {
                    _currentTriangleId = triangleId;
                    rootComponent.Position = target + up * (height + _settings.GroundOffset - Vector3.Dot(target, up));
                }
            }

            CurrentHeading = currentHeading;
            _segmentStepCandidate = segmentCandidate;
        }

        var actual = rootComponent.Position - start;
        var (h1, h2) = ResolveHorizontalAxes(up);
        _lastRequestedDisplacement = requestedDisplacement;
        _lastActualDisplacement = actual;
        _lastContact = _lastContact.WithDisplacement(
            Vector3.Dot(requestedDisplacement, up), Vector3.Dot(requestedDisplacement, h1), Vector3.Dot(requestedDisplacement, h2),
            Vector3.Dot(actual, up), Vector3.Dot(actual, h1), Vector3.Dot(actual, h2),
            !accepted || Math.Abs(Vector3.Dot(walked - actual, h1)) > 1e-4f,
            !accepted || Math.Abs(Vector3.Dot(walked - actual, h2)) > 1e-4f,
            false, null, null, _walkMeshObstacles);

        if (_settings.RaisesPushOnContact)
        {
            RaisePushedOnTouchedSolids();
        }

        return actual;
    }

    /// <summary>
    /// Moves the character to <paramref name="target"/> (its up coordinate is ignored) by walking the triangle field from the
    /// current triangle: the current triangle becomes the triangle of arrival and the root is put on its plane (plus
    /// <see cref="CharacterControllerSettings.GroundOffset"/>). Refused, with nothing changed, when there is no current
    /// triangle or when the walk reaches a wall or a locked triangle.
    /// </summary>
    internal bool TryJumpOnWalkMesh(Vector3 target)
    {
        var rootComponent = Owner?.RootComponent;
        var walkMesh = ResolveHeadingField();
        if (rootComponent == null
            || walkMesh == null
            || !ReferenceEquals(_walkMeshField, walkMesh)
            || _currentTriangleId < 0)
        {
            return false;
        }

        var up = walkMesh.Up;
        var start = rootComponent.Position;
        var destination = target + up * (Vector3.Dot(start, up) - Vector3.Dot(target, up));
        if (!walkMesh.Locator.TryWalk(_currentTriangleId, start, destination, out var arrival))
        {
            return false;
        }

        _currentTriangleId = arrival.TriangleId;
        rootComponent.Position = destination + up * (arrival.GroundHeight + _settings.GroundOffset - Vector3.Dot(destination, up));
        return true;
    }

    private bool AcquireWalkMeshTriangle(SceneComponent rootComponent, TriangleMeshCollisionField walkMesh)
    {
        _walkMeshField = walkMesh;
        _currentTriangleId = GroundSample.NoTriangle;

        var up = walkMesh.Up;
        var position = rootComponent.Position;
        if (_requestedTriangleId >= 0 && _requestedTriangleId < walkMesh.Mesh.TriangleCount)
        {
            _currentTriangleId = _requestedTriangleId;
        }
        else
        {
            var probe = position + up * (AcquireProbeMargin - _settings.GroundOffset);
            if (walkMesh.TrySampleGround(probe, float.MaxValue, out var sample))
            {
                _currentTriangleId = sample.TriangleId;
            }
        }

        _requestedTriangleId = GroundSample.NoTriangle;
        if (_currentTriangleId < 0)
        {
            return false;
        }

        PlaceOnPlane(rootComponent, walkMesh, up, position);
        return true;
    }

    /// <summary>
    /// Looks up the triangle of <paramref name="walkMesh"/> under a root at <paramref name="rootPosition"/>, the way
    /// <see cref="AcquireWalkMeshTriangle"/> does: from just above the foot point, downward with no limit.
    /// </summary>
    internal bool TryFindWalkMeshTriangle(Vector3 rootPosition, TriangleMeshCollisionField walkMesh, out int triangleId)
    {
        var probe = rootPosition + walkMesh.Up * (AcquireProbeMargin - _settings.GroundOffset);
        if (walkMesh.TrySampleGround(probe, float.MaxValue, out var sample))
        {
            triangleId = sample.TriangleId;
            return true;
        }

        triangleId = GroundSample.NoTriangle;
        return false;
    }

    /// <summary>
    /// The entity was translated by <paramref name="offset"/> as part of a group shift (<c>World.ShiftEntities</c>, ADR-0323),
    /// its root already moved. The controller keeps what it kept in world coordinates and finds its ground again at the new
    /// place, silently: the velocity, the movement state and the control mode are kept, and neither
    /// <see cref="GroundChanged"/>, <see cref="Landed"/> nor a ground region event is raised by the shift itself. In the heading
    /// mode the current triangle is looked up again under the root and the ground information is rebuilt from it (a character
    /// that finds no triangle there keeps its old information and falls at its next update, with the events of a fall); an
    /// external move in progress is shifted with the triangles it names, and cancelled when one of them is not found. The ground
    /// region memberships are those of the new position, so the next evaluation reports only presences.
    /// </summary>
    internal override void OnEntityShifted(Vector3 offset)
    {
        var rootComponent = Owner?.RootComponent;
        if (rootComponent == null)
        {
            return;
        }

        _segmentStepStart += offset;
        _segmentStepCandidate += offset;
        if (_lastCollisionHit.Succeeded)
        {
            _lastCollisionHit.Point += offset;
        }

        if (_stepSupportHit.Succeeded)
        {
            _stepSupportHit.Point += offset;
        }

        _fieldTriangle = -1;

        var walkMesh = ResolveHeadingField();
        if (walkMesh != null)
        {
            ShiftOnWalkMesh(rootComponent, walkMesh, offset);
        }

        Owner.World?.GroundRegions.RefreshMemberships(this, rootComponent.Position);
    }

    private void ShiftOnWalkMesh(SceneComponent rootComponent, TriangleMeshCollisionField walkMesh, Vector3 offset)
    {
        _requestedTriangleId = GroundSample.NoTriangle;

        if (_externalMove != null)
        {
            if (_externalMove.Shift(offset, this, walkMesh))
            {
                // In the air or on a ladder: the root is not on the plane of a triangle, and stays where the move put it.
                _currentTriangleId = TryFindWalkMeshTriangle(rootComponent.Position, walkMesh, out var triangleId)
                    ? triangleId
                    : GroundSample.NoTriangle;
                return;
            }

            _externalMove = null;
        }

        if (!AcquireWalkMeshTriangle(rootComponent, walkMesh) || !_groundInfo.IsGrounded)
        {
            return;
        }

        var normal = walkMesh.Mesh.GetNormal(_currentTriangleId);
        var slopeAngle = MathHelper.ToDegrees(MathF.Acos(MathHelper.Clamp(Vector3.Dot(normal, walkMesh.Up), -1f, 1f)));
        _groundInfo = new CharacterControllerGroundInfo(true, normal, null, slopeAngle);
        _lastContact = _lastContact.WithGround(true, normal, walkMesh.Mesh.GetTriangle(_currentTriangleId).SurfaceTag, null);
    }

    /// <summary>Puts the root at <paramref name="position"/> with its up coordinate on the plane of the current triangle.</summary>
    private void PlaceOnPlane(SceneComponent rootComponent, TriangleMeshCollisionField walkMesh, Vector3 up, Vector3 position)
    {
        var height = walkMesh.Mesh.GetHeight(_currentTriangleId, position) + _settings.GroundOffset;
        var placed = position + up * (height - Vector3.Dot(position, up));
        if (placed != rootComponent.Position)
        {
            rootComponent.Position = placed;
        }
    }

    private void UpdateOnWalkMesh(SceneComponent rootComponent, TriangleMeshCollisionField walkMesh, float elapsedTime)
    {
        _settings.Validate();
        _lastCollisionHit = default;
        _hasStepSupportHit = false;
        _stepSupportHit = default;
        _walkMeshObstacles.Clear();
        _stepMaxPasses = _limitNextStepPasses ? Math.Min(NoSlideMaxPasses, _settings.MaxPasses) : _settings.MaxPasses;
        _limitNextStepPasses = false;

        if (!ReferenceEquals(_walkMeshField, walkMesh))
        {
            _currentTriangleId = GroundSample.NoTriangle;
        }

        if (_externalMove != null)
        {
            UpdateExternalMove(rootComponent, walkMesh, elapsedTime);
            return;
        }

        if (_currentTriangleId < 0 && !AcquireWalkMeshTriangle(rootComponent, walkMesh))
        {
            Velocity = Vector3.Zero;
            _lastRequestedDisplacement = Vector3.Zero;
            _lastActualDisplacement = Vector3.Zero;
            SetGroundInfo(CharacterControllerGroundInfo.None);
            MovementState = CharacterMovementState.Falling;
            return;
        }

        var up = walkMesh.Up;
        var axisA = AxisVector(walkMesh.HeadingAxisA);
        var axisB = AxisVector(walkMesh.HeadingAxisB);
        var start = rootComponent.Position;
        _segmentStepValid = true;
        _segmentStepStart = start;
        _segmentStepCandidate = start;

        var requested = Vector3.Zero;
        var actual = Vector3.Zero;
        var accepted = true;

        if (_moveIntent != Vector2.Zero)
        {
            var (h1, h2) = ResolveHorizontalAxes(up);
            var intentDirection = h1 * _moveIntent.X - h2 * _moveIntent.Y;
            var heading = walkMesh.GetHeadingOfDirection(Vector3.Dot(intentDirection, axisA), Vector3.Dot(intentDirection, axisB));
            if (_moveIntentSource == MoveIntentSource.Player)
            {
                heading += _settings.InputHeadingOffset;
            }

            CurrentHeading = heading;

            var horizontalSpeed = (Velocity - up * Vector3.Dot(Velocity, up)).Length();
            var speed = MoveTowardsScalar(horizontalSpeed, _moveIntent.Length() * _settings.MaxHorizontalSpeed, _settings.Acceleration * elapsedTime);
            var distance = speed * elapsedTime;
            if (distance > _settings.MinMoveDistance)
            {
                accepted = TryWalkStep(walkMesh, up, axisA, axisB, start, distance, heading, out var target, out var targetTriangleId, out var targetHeight, out requested);
                if (accepted)
                {
                    _currentTriangleId = targetTriangleId;
                    rootComponent.Position = target + up * (targetHeight + _settings.GroundOffset - Vector3.Dot(target, up));
                    actual = rootComponent.Position - start;
                }
            }

            if (_settings.OrientToHeading)
            {
                rootComponent.Orientation = Quaternion.CreateFromAxisAngle(up, -walkMesh.HeadingSign * CurrentHeading);
            }
        }

        if (actual == Vector3.Zero)
        {
            PlaceOnPlane(rootComponent, walkMesh, up, rootComponent.Position);
            actual = rootComponent.Position - start;
        }

        var (reportH1, reportH2) = ResolveHorizontalAxes(up);
        var requestedH1 = Vector3.Dot(requested, reportH1);
        var requestedH2 = Vector3.Dot(requested, reportH2);
        var actualH1 = Vector3.Dot(actual, reportH1);
        var actualH2 = Vector3.Dot(actual, reportH2);
        _lastRequestedDisplacement = requested;
        _lastActualDisplacement = actual;
        _lastContact = _lastContact.WithDisplacement(
            0f, requestedH1, requestedH2,
            Vector3.Dot(actual, up), actualH1, actualH2,
            !accepted || Math.Abs(requestedH1 - actualH1) > 1e-6f,
            !accepted || Math.Abs(requestedH2 - actualH2) > 1e-6f,
            false, null, null, _walkMeshObstacles);

        Velocity = actual / elapsedTime;
        MovementState = CharacterMovementState.Grounded;
        var normal = walkMesh.Mesh.GetNormal(_currentTriangleId);
        var slopeAngle = MathHelper.ToDegrees(MathF.Acos(MathHelper.Clamp(Vector3.Dot(normal, up), -1f, 1f)));
        SetGroundInfo(new CharacterControllerGroundInfo(true, normal, null, slopeAngle), walkMesh.Mesh.GetTriangle(_currentTriangleId).SurfaceTag);

        if (_settings.RaisesPushOnContact)
        {
            RaisePushedOnTouchedSolids();
        }
    }

    /// <summary>One step of the active external move: it writes the position and the triangle, nothing else of the walk applies.</summary>
    private void UpdateExternalMove(SceneComponent rootComponent, TriangleMeshCollisionField walkMesh, float elapsedTime)
    {
        var start = rootComponent.Position;
        var move = _externalMove;
        move.Step(this, walkMesh, elapsedTime);
        if (move.IsCompleted)
        {
            _externalMove = null;
        }

        var up = walkMesh.Up;
        var actual = rootComponent.Position - start;
        var (h1, h2) = ResolveHorizontalAxes(up);
        var actualH1 = Vector3.Dot(actual, h1);
        var actualH2 = Vector3.Dot(actual, h2);
        _lastRequestedDisplacement = actual;
        _lastActualDisplacement = actual;
        _lastContact = _lastContact.WithDisplacement(
            Vector3.Dot(actual, up), actualH1, actualH2,
            Vector3.Dot(actual, up), actualH1, actualH2,
            false, false, false, null, null, _walkMeshObstacles);
        Velocity = actual / elapsedTime;
    }

    /// <summary>Raises <see cref="SolidCylinderComponent.Pushed"/> on the solid of each entity touched during the step, in order.</summary>
    private void RaisePushedOnTouchedSolids()
    {
        for (var i = 0; i < _walkMeshObstacles.Count; i++)
        {
            _walkMeshObstacles[i].GetComponent<SolidCylinderComponent>()?.RaisePushed(Owner);
        }
    }

    /// <summary>
    /// One step of <paramref name="distance"/> from <paramref name="start"/>, with the deflection passes. Returns false when
    /// the step is refused (the position does not change). <paramref name="requested"/> is the displacement of the first pass.
    /// </summary>
    private bool TryWalkStep(
        TriangleMeshCollisionField walkMesh,
        Vector3 up,
        Vector3 axisA,
        Vector3 axisB,
        Vector3 start,
        float distance,
        float heading,
        out Vector3 target,
        out int targetTriangleId,
        out float targetHeight,
        out Vector3 requested)
    {
        target = start;
        targetTriangleId = _currentTriangleId;
        targetHeight = 0f;
        requested = Vector3.Zero;

        var locator = walkMesh.Locator;
        var gameProbe = Owner.World.MovementObstacleProbe;
        var normal = walkMesh.Mesh.GetNormal(_currentTriangleId);
        var normalUp = Vector3.Dot(normal, up);
        var normalA = Vector3.Dot(normal, axisA);
        var normalB = Vector3.Dot(normal, axisB);
        float factorA;
        float factorB;
        switch (_settings.SlopeMode)
        {
            case WalkMeshSlopeMode.PerAxis:
                factorA = MathF.Abs(normalUp) / MathF.Sqrt(normalA * normalA + normalUp * normalUp);
                factorB = MathF.Abs(normalUp) / MathF.Sqrt(normalB * normalB + normalUp * normalUp);
                break;
            case WalkMeshSlopeMode.Uniform:
                factorA = MathF.Abs(normalUp) / normal.Length();
                factorB = factorA;
                break;
            default:
                factorA = 1f;
                factorB = 1f;
                break;
        }

        var radius = _settings.Radius;
        var upCoordinate = Vector3.Dot(start, up);
        var solids = Owner.World.Solids;
        var moverRadius = solids.Count > 0 ? Owner.GetComponent<SolidCylinderComponent>()?.Radius ?? radius : radius;
        var h = heading;
        var firstPass = true;
        for (var pass = 0; pass < _stepMaxPasses; pass++)
        {
            walkMesh.GetHeadingDirection(h, out var directionA, out var directionB);
            var displacement = axisA * (directionA * distance * factorA) + axisB * (directionB * distance * factorB);
            if (firstPass)
            {
                requested = displacement;
                firstPass = false;
            }

            var candidate = start + displacement;
            _segmentStepCandidate = candidate;

            ProbeAt(locator, gameProbe, solids, moverRadius, false, up, axisA, axisB, start, candidate, h + _settings.ProbeAngle, radius, upCoordinate, out var wallPlus, out _, out var obstaclePlus);
            ProbeAt(locator, gameProbe, solids, moverRadius, false, up, axisA, axisB, start, candidate, h - _settings.ProbeAngle, radius, upCoordinate, out var wallMinus, out _, out var obstacleMinus);
            ProbeAt(locator, gameProbe, solids, moverRadius, true, up, axisA, axisB, start, candidate, h, radius, upCoordinate, out var wallFront, out var frontSide, out var obstacleFront);
            obstacleFront &= !wallFront;

            var obstacleTouched = obstaclePlus || obstacleMinus || obstacleFront;
            if (!wallPlus && !wallMinus && !wallFront && !obstacleTouched)
            {
                CurrentHeading = h;
                if (!locator.TryWalk(_currentTriangleId, start, candidate, out var arrival))
                {
                    return false;
                }

                target = candidate;
                targetTriangleId = arrival.TriangleId;
                targetHeight = arrival.GroundHeight;
                return true;
            }

            if (_settings.ObstacleContactStops && obstacleTouched)
            {
                break;
            }

            var turned = false;
            if (_settings.FrontWallDeflects)
            {
                if (wallFront && !wallPlus && !wallMinus)
                {
                    h -= frontSide * _settings.DeflectStep;
                    turned = true;
                }
                else if (obstacleFront && !obstaclePlus && !obstacleMinus)
                {
                    h -= _settings.DeflectStep;
                    turned = true;
                }
            }

            if (wallPlus && wallMinus)
            {
                break;
            }

            if (wallPlus || obstaclePlus)
            {
                h -= _settings.DeflectStep;
                turned = true;
            }
            else if (wallMinus || obstacleMinus)
            {
                h += _settings.DeflectStep;
                turned = true;
            }

            if (!turned)
            {
                //  Nothing turns the heading: every remaining pass would give the same result.
                break;
            }
        }

        CurrentHeading = h;
        return false;
    }

    /// <summary>
    /// One probe of a deflection pass: the point at <paramref name="radius"/> from <paramref name="candidate"/> in the
    /// direction of <paramref name="probeHeading"/>, reached by a walk from <paramref name="start"/> in the current
    /// triangle, and tested at that point against the obstacle probe of the game, then against the solids of the world. What it
    /// touches is added to the entities touched during the step, except when this is the front probe
    /// (<paramref name="isFrontProbe"/>) and it is on a wall: a front obstacle counts only if the front is not a wall.
    /// </summary>
    private void ProbeAt(
        TriangleMeshLocator locator,
        IMovementObstacleProbe gameProbe,
        SolidRegistry solids,
        float moverRadius,
        bool isFrontProbe,
        Vector3 up,
        Vector3 axisA,
        Vector3 axisB,
        Vector3 start,
        Vector3 candidate,
        float probeHeading,
        float radius,
        float upCoordinate,
        out bool wall,
        out int wallSide,
        out bool obstacle)
    {
        _walkMeshField.GetHeadingDirection(probeHeading, out var probeA, out var probeB);
        var point = candidate + axisA * (probeA * radius) + axisB * (probeB * radius);
        var arrived = locator.TryWalk(_currentTriangleId, start, point, out var result);
        wall = !arrived;
        wallSide = result.WallSide;

        obstacle = false;
        if (gameProbe != null || solids.Count > 0)
        {
            var height = wall ? upCoordinate : result.GroundHeight + _settings.GroundOffset;
            var obstaclePosition = point + up * (height - Vector3.Dot(point, up));
            var record = !(isFrontProbe && wall);
            if (gameProbe != null && gameProbe.TryFindObstacle(Owner, obstaclePosition, out var gameObstacle))
            {
                obstacle = true;
                if (record)
                {
                    AddTouchedEntity(gameObstacle);
                }
            }

            if (solids.Count > 0 && solids.Touches(Owner, obstaclePosition, moverRadius, _walkMeshField.UpAxis, record ? _walkMeshObstacles : null))
            {
                obstacle = true;
            }
        }
    }

    private void AddTouchedEntity(Entity entity)
    {
        for (var i = 0; i < _walkMeshObstacles.Count; i++)
        {
            if (ReferenceEquals(_walkMeshObstacles[i], entity))
            {
                return;
            }
        }

        _walkMeshObstacles.Add(entity);
    }

    private static float MoveTowardsScalar(float current, float target, float maxDelta)
    {
        if (target - current <= maxDelta)
        {
            return target;
        }

        return current + maxDelta;
    }
}
