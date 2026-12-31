using System.Runtime.ExceptionServices;
using CasaEngine.Core.Math;
using CasaEngine.Framework.Assets;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.Interpolation;
using CasaEngine.Framework.Scene.Transform;
using Quaternion = Microsoft.Xna.Framework.Quaternion;
using Vector3 = Microsoft.Xna.Framework.Vector3;

namespace CasaEngine.Framework.Scene.Entities.Components;

//Scene Components (class USceneComponent, a child of UActorComponent) support location-based behaviors that do not require
//a geometric representation.
//This includes spring arms, cameras, physical forces and constraints (but not physical objects), and even audio.
public abstract class SceneComponent : EntityComponent, IBoundingBoxable, IComponentDrawable, ITransformableObject
{
    private const float MinimumInvertibleDeterminant = 1e-12f;

    // A stretch this small next to the largest one of the component is a crushed axis, left over by rounding.
    private const float CrushedStretchRatio = 1e-6f;

    private Matrix _lastWorldMatrix;
    private Matrix _lastWorldInvertTransposeMatrix;
    private LocalTransform _localTransform = null!;
    private EntityVisibilityRenderState _visibilityRenderState;
    private RenderInterpolationClock _visibilityOnlyClock;
    private bool _placementCapturePending;

    public LocalTransform LocalTransform
    {
        get => _localTransform;
        protected set => SetLocalTransform(value);
    }

    /** What we are currently attached to. If valid, RelativeLocation etc. are used relative to this object */
    public SceneComponent Parent { get; set; }
    public List<SceneComponent> Children { get; } = new();

    /// <summary>
    /// The one component this one is placed under: its parent component, else what places its entity in the parent entity,
    /// the bone attachment the entity names (ADR-0427) or the root of the parent entity. Every world value composes through it
    /// and nothing else, so the parent entity is applied once (ADR-0432).
    /// </summary>
    internal SceneComponent SpatialParent => Parent ?? Owner?.ParentSpaceComponent;

    // The three world matrices, the Position getter and the parent frame are virtual for BoneAttachmentComponent only
    // (ADR-0426), which puts the transform of a bone between its local matrix and its parent; every other component uses these
    // bodies.
    public virtual Matrix WorldMatrixWithScale => ComposeWorldMatrixWithScale(GetLocalMatrixWithScale());

    /// <summary>
    /// The matrix the physics bodies of this component are placed with: the rotation of <see cref="WorldMatrixNoScale"/> at
    /// <see cref="Position"/>, so a body is where its object is drawn and keeps its own size (ADR-0432).
    /// </summary>
    internal Matrix PhysicsWorldMatrix
    {
        get
        {
            var world = WorldMatrixNoScale;
            if (SpatialParent != null)
            {
                world.Translation = WorldMatrixWithScale.Translation;
            }

            return world;
        }
    }

    internal Matrix GetLocalMatrixWithScale() => TryGetPresentedLocalMatrix(out var presented)
        ? Matrix.CreateScale(LocalScale) * presented
        : LocalTransform.LocalMatrixWithScale;

    internal Matrix ComposeWorldMatrixWithScale(Matrix local)
    {
        if (SpatialParent is { } parent)
        {
            local *= parent.WorldMatrixWithScale;
        }

        return local;
    }

    public virtual Matrix WorldMatrixNoParentScale
    {
        get
        {
            var result = TryGetPresentedLocalMatrix(out var presented)
                ? Matrix.CreateScale(LocalScale) * presented
                : LocalTransform.LocalMatrixWithScale;

            if (SpatialParent is { } parent)
            {
                result *= parent.WorldMatrixNoScale;
            }

            return result;
        }
    }

    public virtual Matrix WorldMatrixNoScale => ComposeWorldMatrixNoScale(
        TryGetPresentedLocalMatrix(out var presented) ? presented : LocalTransform.LocalMatrixNoScale);

    internal virtual bool TryGetPresentedLocalMatrix(out Matrix matrix)
    {
        matrix = default;
        return false;
    }

    internal Matrix ComposeWorldMatrixNoScale(Matrix local)
    {
        if (SpatialParent is { } parent)
        {
            local *= parent.WorldMatrixNoScale;
        }

        return local;
    }

    public Matrix WorldInvertTransposeMatrix => WorldMatrixWithScale.Invert().Transpose();

    public Vector3 LocalPosition
    {
        get => LocalTransform.Position;
        set => LocalTransform.Position = value;
    }

    public Quaternion LocalOrientation
    {
        get => LocalTransform.Orientation;
        set => LocalTransform.Orientation = value;
    }

    public Vector3 LocalScale
    {
        get => LocalTransform.Scale;
        set => LocalTransform.Scale = value;
    }

    /// <summary>
    /// What the local matrix with scale is multiplied by to place this component, which has a spatial parent: the world matrix
    /// with scale of that parent, after the bone for a <see cref="BoneAttachmentComponent"/> (ADR-0547).
    /// </summary>
    private protected virtual Matrix ParentFrameWithScale => SpatialParent.WorldMatrixWithScale;

    /// <summary>
    /// Where the component is drawn: with a spatial parent, the translation of <see cref="WorldMatrixWithScale"/>, the scale of
    /// the parents included (ADR-0432). A write under a parent or a bone of zero scale, or almost zero (matrix
    /// determinant below the threshold of 1e-12), changes nothing.
    /// </summary>
    public virtual Vector3 Position
    {
        get
        {
            if (SpatialParent != null)
            {
                return WorldMatrixWithScale.Translation;
            }

            return TryGetPresentedLocalMatrix(out var presented) ? presented.Translation : LocalPosition;
        }
        set
        {
            if (SpatialParent == null)
            {
                LocalPosition = value;
                return;
            }

            var parentWorld = ParentFrameWithScale;
            if (MathF.Abs(parentWorld.Determinant()) < MinimumInvertibleDeterminant)
            {
                return;
            }

            Matrix.Invert(ref parentWorld, out var toLocal);
            LocalPosition = Vector3.Transform(value, toLocal);
        }
    }

    /// <summary>
    /// The world orientation (ADR-0428, ADR-0432). Without a spatial parent it is <see cref="LocalOrientation"/>, read and
    /// written exactly. Otherwise it is the rotation of <see cref="WorldMatrixNoScale"/>, normalized, the bone of a
    /// <see cref="BoneAttachmentComponent"/> included; writing it sets the local orientation so that it reads back the written
    /// value, normalized, to single precision rounding (Q or -Q), and keeps the local position and scale. While a render-time pose
    /// is presented (<see cref="TryGetPresentedLocalMatrix"/>), the getter reads the rotation of that pose composed with the parents,
    /// and the setter, a write made while the world is drawn (a developer error, ADR-0350), still writes the local
    /// orientation relative to the same parent frame. Allocation free.
    /// </summary>
    public Quaternion Orientation
    {
        get
        {
            if (TryGetPresentedLocalMatrix(out var presented))
            {
                return Quaternion.CreateFromRotationMatrix(ComposeWorldMatrixNoScale(presented));
            }

            if (SpatialParent == null)
            {
                return LocalOrientation;
            }

            return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(WorldMatrixNoScale));
        }
        set
        {
            if (SpatialParent == null)
            {
                LocalOrientation = value;
                return;
            }

            // The frame the local matrix is multiplied by: the spatial parent, and the bone of an attachment.
            // The local matrix is the presented one while a render-time pose is shown, as in WorldMatrixNoScale.
            var local = TryGetPresentedLocalMatrix(out var presented) ? presented : LocalTransform.LocalMatrixNoScale;
            var frame = Matrix.Invert(local) * WorldMatrixNoScale;
            var written = Matrix.CreateFromQuaternion(Quaternion.Normalize(value)) * Matrix.Invert(frame);
            LocalOrientation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(written));
        }
    }

    /// <summary>
    /// The world scale: the size the component is drawn with (ADR-0432). Without a spatial parent it is
    /// <see cref="LocalScale"/>. Otherwise each axis is the local scale times the stretch of that axis of the component by
    /// its parents, with the sign of the product of the parent scales on the axis of the same name. The sign does not change
    /// when a component turns, and the parity of the mirrors is right; under a turned child of a mirror, the axis that carries
    /// the minus is not always the one that looks flipped. Writing it divides by the same stretch, so it reads back the
    /// written value; an axis the parents crush to nothing is left unchanged. Allocation free.
    /// Under a <see cref="BoneAttachmentComponent"/> the stretch is that of the matrix (ADR-0547): the followed scale of the
    /// bone counts, for its size and not for its sign, and a world rule cuts what is above the attachment out. An attachment
    /// that takes its scale in world space reads and writes its <see cref="LocalScale"/>.
    /// </summary>
    public Vector3 Scale
    {
        get => SpatialParent is { } parent && !TakesScaleInWorldSpace ? LocalScale * GetParentStretch(parent) : LocalScale;
        set
        {
            if (SpatialParent is not { } parent || TakesScaleInWorldSpace)
            {
                LocalScale = value;
                return;
            }

            var stretch = GetParentStretch(parent);
            var smallest = CrushedStretchRatio
                * MathF.Max(MathF.Abs(stretch.X), MathF.Max(MathF.Abs(stretch.Y), MathF.Abs(stretch.Z)));
            var local = LocalScale;
            local.X = DivideAxis(value.X, stretch.X, smallest, local.X);
            local.Y = DivideAxis(value.Y, stretch.Y, smallest, local.Y);
            local.Z = DivideAxis(value.Z, stretch.Z, smallest, local.Z);
            LocalScale = local;
        }
    }

    private bool TakesScaleInWorldSpace => this is BoneAttachmentComponent { AbsoluteScale: true };

    // The size of the stretch comes from how the axes of this component are drawn; its sign, on each axis, from the product
    // of the parent scales on that axis, so that it stays the same while a component turns.
    // Parents that all scale the three axes alike stretch every axis by the product of those numbers, whatever the rotations.
    // So do parents of any scale when nothing under the top one is turned. Any other chain is measured. A chain that holds a
    // bone attachment is measured on the matrix, the only one to know the bone and the world rule.
    private Vector3 GetParentStretch(SceneComponent parent)
    {
        var product = 1f;
        var alike = true;
        var attached = this is BoneAttachmentComponent;
        for (var ancestor = parent; ancestor != null; ancestor = ancestor.SpatialParent)
        {
            var scale = ancestor.LocalScale;
            alike &= scale.X == scale.Y && scale.Y == scale.Z;
            product *= scale.X;
            attached |= ancestor is BoneAttachmentComponent;
        }

        if (attached)
        {
            return MeasureStretchThroughBone();
        }

        if (alike)
        {
            return new Vector3(product);
        }

        return TryMultiplyUnturnedScales(parent, out var scales) ? scales : MeasureParentStretch(parent);
    }

    // The rotation of the top component turns what the scales have already made, so it is not looked at. A presented pose may
    // differ from the local orientation: such a chain is measured.
    private bool TryMultiplyUnturnedScales(SceneComponent parent, out Vector3 product)
    {
        product = Vector3.One;
        for (var child = this; parent != null; child = parent, parent = parent.SpatialParent)
        {
            if (child.LocalOrientation != Quaternion.Identity || child.TryGetPresentedLocalMatrix(out _))
            {
                return false;
            }

            product *= parent.LocalScale;
        }

        return true;
    }

    // Follows the three axes of this component up the chain with the scales of the parents, which gives how long they are
    // drawn. The local matrices are the cached ones.
    private Vector3 MeasureParentStretch(SceneComponent parent)
    {
        var local = TryGetPresentedLocalMatrix(out var presented) ? presented : LocalTransform.LocalMatrixNoScale;
        Vector3 x = local.Right, y = local.Up, z = local.Backward;
        var signs = Vector3.One;

        for (var ancestor = parent; ancestor != null; ancestor = ancestor.SpatialParent)
        {
            var scale = ancestor.LocalScale;
            signs.X = scale.X < 0f ? -signs.X : signs.X;
            signs.Y = scale.Y < 0f ? -signs.Y : signs.Y;
            signs.Z = scale.Z < 0f ? -signs.Z : signs.Z;

            var scaled = ancestor.GetLocalMatrixWithScale();
            Vector3.TransformNormal(ref x, ref scaled, out x);
            Vector3.TransformNormal(ref y, ref scaled, out y);
            Vector3.TransformNormal(ref z, ref scaled, out z);
        }

        return signs * new Vector3(x.Length(), y.Length(), z.Length());
    }

    private Vector3 MeasureStretchThroughBone()
    {
        var local = TryGetPresentedLocalMatrix(out var presented) ? presented : LocalTransform.LocalMatrixNoScale;
        var frame = ParentFrameWithScale;
        Vector3 x = local.Right, y = local.Up, z = local.Backward;
        Vector3.TransformNormal(ref x, ref frame, out x);
        Vector3.TransformNormal(ref y, ref frame, out y);
        Vector3.TransformNormal(ref z, ref frame, out z);

        // With its rotation alone in world space, an attachment carries no mirror of its parents.
        var signs = this is BoneAttachmentComponent { AbsoluteRotation: true }
            ? Vector3.One
            : SpriteCollisionHelper.GetParentMirrorSigns(this);
        return signs * new Vector3(x.Length(), y.Length(), z.Length());
    }

    private static float DivideAxis(float value, float stretch, float smallest, float unchanged)
    {
        if (!(MathF.Abs(stretch) > smallest))
        {
            return unchanged;
        }

        var local = value / stretch;
        return float.IsFinite(local) ? local : unchanged;
    }

    public Vector3 Forward => Vector3.Transform(Vector3.Forward, Orientation);
    public Vector3 Up => Vector3.Transform(Vector3.Up, Orientation);

    private bool _isBoundingBoxDirty;

    //  Counts the times the bounds were marked, for a component that keeps a box and must know whether it is older than the mark.
    private protected int BoundsMarkCount { get; private set; }

    /// <summary>
    /// True while the bounds of this component may differ from those its world indexed. Becoming true queues the owner for
    /// its world, which moves it in the spatial index at its next update (ADR-0572).
    /// </summary>
    public bool IsBoundingBoxDirty
    {
        get => _isBoundingBoxDirty;
        protected set
        {
            bool marked = value && !_isBoundingBoxDirty;
            _isBoundingBoxDirty = value;
            if (value)
            {
                BoundsMarkCount++;
            }

            if (marked)
            {
                Owner?.MarkSpatialBoundsChanged();
            }
        }
    }

    public BoundingBox BoundingBox => GetBoundingBox();

    public virtual BoundingBox GetBoundingBox()
    {
        const float length = 0.5f;
        var localBounds = new BoundingBox(Vector3.One * -length, Vector3.One * length);
        return localBounds.Transform(WorldMatrixWithScale);
    }

    /// <summary>
    /// False for a component that draws nothing: its box only marks its place (ADR-0274), a light or a camera for instance.
    /// True by default, so a component that does not say otherwise is counted as content.
    /// </summary>
    internal virtual bool DrawsContent => true;

    /// <summary>
    /// True when this component, or a descendant outside physics, draws something (<see cref="DrawsContent"/>): what the bounds
    /// of an entity take in account when a walk mesh gives them an extent (ADR-0274).
    /// </summary>
    internal bool HasDrawnContent()
    {
        if (DrawsContent)
        {
            return true;
        }

        for (int i = 0; i < Children.Count; i++)
        {
            SceneComponent child = Children[i];
            if (child is not PhysicsBaseComponent && child.HasDrawnContent())
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Marks this component's bounding box as needing to be recomputed by whatever tracks it (for example
    /// a world's spatial index, which only inspects the root and entity-level components of an entity,
    /// see <see cref="CasaEngine.Framework.Scene.Entities.Entity"/>). Additive API for callers that move
    /// a component's world position without going through its own <see cref="LocalTransform"/> (which
    /// already sets <see cref="IsBoundingBoxDirty"/> on itself), such as
    /// <see cref="RenderProjectionComponent"/> marking the entity root dirty when its projected position
    /// changes.
    /// </summary>
    public void MarkBoundingBoxDirty()
    {
        IsBoundingBoxDirty = true;
    }

    /// <summary>
    /// Extends <paramref name="boundingBox"/> by the bounds of the descendants of this component that draw, at any depth
    /// (ADR-0152). A physics component and what hangs under it are skipped, as in <see cref="TransformComponent"/>.
    /// </summary>
    internal void ExpandByDrawableDescendants(ref BoundingBox boundingBox)
    {
        bool hasUnusableBounds = false;
        ExpandByDrawableDescendants(ref boundingBox, ref hasUnusableBounds);
    }

    /// <summary>Same, and sets <paramref name="hasUnusableBounds"/> when a box counted here has no usable place
    /// (<see cref="Entity.IsUnusableBounds"/>), which the union would silently drop.</summary>
    internal void ExpandByDrawableDescendants(ref BoundingBox boundingBox, ref bool hasUnusableBounds)
    {
        for (int i = 0; i < Children.Count; i++)
        {
            SceneComponent child = Children[i];
            if (child is PhysicsBaseComponent)
            {
                continue;
            }

            if (child is IComponentDrawable drawable)
            {
                BoundingBox drawn = drawable.GetBoundingBox();
                hasUnusableBounds |= Entity.IsUnusableBounds(drawn);
                boundingBox.ExpandBy(drawn);
            }

            child.ExpandByDrawableDescendants(ref boundingBox, ref hasUnusableBounds);
        }
    }

    /// <summary>
    /// True when a descendant of this component that can change the bounds of its entity is marked (ADR-0152): any
    /// descendant, physics components and what hangs under them excepted.
    /// </summary>
    internal bool HasBoundingBoxDirtyDescendant()
    {
        for (int i = 0; i < Children.Count; i++)
        {
            SceneComponent child = Children[i];
            if (child is PhysicsBaseComponent)
            {
                continue;
            }

            if (child.IsBoundingBoxDirty || child.HasBoundingBoxDirtyDescendant())
            {
                return true;
            }
        }

        return false;
    }

    public void ClearBoundingBoxDirtyRecursive()
    {
        IsBoundingBoxDirty = false;

        for (int i = 0; i < Children.Count; i++)
        {
            Children[i].ClearBoundingBoxDirtyRecursive();
        }
    }

    protected SceneComponent()
    {
        LocalTransform = new();
    }

    /// <summary>Additive constructor for callers assigning a deterministic id (see <see cref="ObjectBase(Guid)"/>).</summary>
    protected SceneComponent(Guid id) : base(id)
    {
        LocalTransform = new();
    }

    private void SetLocalTransform(LocalTransform localTransform)
    {
        ArgumentNullException.ThrowIfNull(localTransform);

        if (ReferenceEquals(_localTransform, localTransform))
        {
            return;
        }

        RenderInterpolationClock clock = RenderInterpolationClock;
        if (clock != null)
        {
            DetachLocalRenderInterpolation();
        }

        if (_localTransform != null)
        {
            _localTransform.PositionChanged -= OnLocalTransformChanged;
            _localTransform.OrientationChanged -= OnLocalTransformChanged;
            _localTransform.ScaleChanged -= OnLocalTransformChanged;
        }

        _localTransform = localTransform;
        _localTransform.PositionChanged += OnLocalTransformChanged;
        _localTransform.OrientationChanged += OnLocalTransformChanged;
        _localTransform.ScaleChanged += OnLocalTransformChanged;
        IsBoundingBoxDirty = true;

        if (clock != null)
        {
            // Already validated when it was attached: the new transform takes the attachment over as it is.
            AttachRenderInterpolationCore(clock);
        }
    }

    /// <summary>The render interpolation clock this component is attached to (ADR-0350), or null.</summary>
    public RenderInterpolationClock RenderInterpolationClock { get; private set; }

    /// <summary>
    /// Attaches this component to <paramref name="clock"/> (ADR-0350): at each step the clock's owner commits, the component
    /// keeps its local transform before and after the step, and while the clock's render scope is open its transform, and so
    /// its world matrices, return their interpolation. Outside the scope they return the logic state. Children and child
    /// entities follow through their parent, without being attached. Attaching starts without interpolation.
    /// </summary>
    /// <exception cref="InvalidOperationException">The component is attached to another clock.</exception>
    public void AttachRenderInterpolation(RenderInterpolationClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (ReferenceEquals(RenderInterpolationClock, clock))
        {
            ResetInterpolationState();
            return;
        }

        if (RenderInterpolationClock != null)
        {
            throw new InvalidOperationException($"The component '{Name}' is already attached to another render interpolation clock.");
        }

        ThrowIfARenderProjectionMovesAway();

        AttachRenderInterpolationCore(clock);
    }

    // A render projection that derives or snaps its place does it in Update from the logic position of the root: drawn under
    // an interpolated root, it would be off by the interpolation (ADR-0350). Under a policy that renders where it simulates,
    // it stays on its root and follows it.
    private void ThrowIfARenderProjectionMovesAway()
    {
        string refusal = FindRenderInterpolationRefusal();
        if (refusal != null)
        {
            throw new InvalidOperationException(refusal);
        }
    }

    /// <summary>
    /// Attaches this root to <paramref name="clock"/> when it can be drawn interpolated and is not attached to a clock yet
    /// (ADR-0350); otherwise leaves it as it is and gives why in <paramref name="refusal"/> (null when it is already attached).
    /// </summary>
    internal bool TryAttachRenderInterpolation(RenderInterpolationClock clock, out string refusal)
    {
        refusal = null;
        if (RenderInterpolationClock != null)
        {
            return false;
        }

        refusal = FindRenderInterpolationRefusal();
        if (refusal != null)
        {
            return false;
        }

        AttachRenderInterpolationCore(clock);
        return true;
    }

    private void AttachRenderInterpolationCore(RenderInterpolationClock clock)
    {
        // The visibility of the entity is captured with the transform of its root, by the same target of the clock (ADR-0378);
        // built once, kept across attachments. A visibility already drawn on this clock goes on with its two steps (ADR-0463).
        _visibilityRenderState ??= new EntityVisibilityRenderState(this);
        bool keepsVisibility = ReferenceEquals(_visibilityOnlyClock, clock);
        if (!keepsVisibility)
        {
            DetachVisibilityRendering(_visibilityOnlyClock);
            _visibilityRenderState.Reset();
        }

        _visibilityOnlyClock = null;
        _visibilityRenderState.Transform = _localTransform.AttachRenderScope(clock);
        clock.Attach(_visibilityRenderState);
        RenderInterpolationClock = clock;
        OnRenderInterpolationClockChanged(null);
        if (clock.CaptureSkinnedPosesSynchronously)
        {
            RefreshSkinnedRenderPoses(detach: false);
        }
    }

    /// <summary>
    /// The clock the visibility of the owner is drawn on: the clock of this root, else the one of
    /// <see cref="TryAttachVisibilityRendering"/>; null when the logic visibility is drawn.
    /// </summary>
    internal RenderInterpolationClock DrawnVisibilityClock => RenderInterpolationClock ?? _visibilityOnlyClock;

    /// <summary>
    /// Draws the visibility of the owner of this root with the steps of <paramref name="clock"/>, and nothing else (ADR-0463): the
    /// transform and the poses stay drawn at their logic state. Returns false, and changes nothing, when the visibility is
    /// already drawn on a clock. A later <see cref="AttachRenderInterpolation"/> takes the visibility over.
    /// </summary>
    internal bool TryAttachVisibilityRendering(RenderInterpolationClock clock)
    {
        if (DrawnVisibilityClock != null)
        {
            return false;
        }

        _visibilityRenderState ??= new EntityVisibilityRenderState(this);
        _visibilityRenderState.Reset();
        clock.Attach(_visibilityRenderState);
        _visibilityOnlyClock = clock;
        return true;
    }

    /// <summary>Ends <see cref="TryAttachVisibilityRendering"/> on <paramref name="clock"/>; ignored when it is not, or no longer, the case.</summary>
    internal void DetachVisibilityRendering(RenderInterpolationClock clock)
    {
        if (clock != null && ReferenceEquals(_visibilityOnlyClock, clock))
        {
            clock.Detach(_visibilityRenderState);
            _visibilityOnlyClock = null;
        }
    }

    private string FindRenderInterpolationRefusal()
    {
        // The child entities follow the root too, so a projection anywhere under the entity counts.
        var projection = FindRenderProjection(this) ?? (Owner != null ? FindRenderProjection(Owner) : null);

        if (projection == null)
        {
            return null;
        }

        string entityName = Owner?.Name ?? Name;
        var policy = Owner?.World?.PhysicsWorld?.SpacePolicy;
        if (policy == null)
        {
            return $"The entity '{entityName}' carries a {nameof(RenderProjectionComponent)}: attach it to a render interpolation clock once it is in a world with physics, whose space policy decides whether the projection follows its root (ADR-0350).";
        }

        if (projection.MovesAwayFromItsRoot(policy))
        {
            return $"The entity '{entityName}' cannot be drawn interpolated: its {nameof(RenderProjectionComponent)} places itself from the logic position of its root (space policy '{policy.Name}', snap to pixel {projection.SnapToPixel}) (ADR-0350).";
        }

        return null;
    }

    private static RenderProjectionComponent FindRenderProjection(Entity entity)
    {
        RenderProjectionComponent projection = entity.RootComponent != null ? FindRenderProjection(entity.RootComponent) : null;
        foreach (var component in entity.Components)
        {
            projection ??= component is SceneComponent sceneComponent ? FindRenderProjection(sceneComponent) : null;
        }

        var children = entity.ChildList;
        for (int index = 0; projection == null && index < children.Count; index++)
        {
            projection = FindRenderProjection(children[index]);
        }

        return projection;
    }

    private static RenderProjectionComponent FindRenderProjection(SceneComponent component)
    {
        if (component is RenderProjectionComponent projection)
        {
            return projection;
        }

        for (int index = 0; index < component.Children.Count; index++)
        {
            var found = FindRenderProjection(component.Children[index]);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>Detaches this component from its render interpolation clock: it is drawn at its logic state again.</summary>
    public void DetachRenderInterpolation()
    {
        if (RenderInterpolationClock == null)
        {
            return;
        }

        if (RenderInterpolationClock.CaptureSkinnedPosesSynchronously)
        {
            RefreshSkinnedRenderPoses(detach: true);
        }

        DetachLocalRenderInterpolation();
    }

    private void DetachLocalRenderInterpolation()
    {
        _localTransform.DetachRenderScope();
        if (_visibilityRenderState != null)
        {
            _visibilityRenderState.Transform = null;
            RenderInterpolationClock.Detach(_visibilityRenderState);
        }

        var previousClock = RenderInterpolationClock;
        RenderInterpolationClock = null;
        OnRenderInterpolationClockChanged(previousClock);
    }

    internal virtual void OnRenderInterpolationClockChanged(RenderInterpolationClock previousClock) { }

    /// <summary>
    /// Draws this component at its current logic state until the next step, without interpolating from the state before:
    /// for a teleport or an entry in the world (ADR-0350). On the root of an entity, the skeletons of its components are reset
    /// too, since their render pose follows the root's clock; without a clock nothing is reset. The call is also a cut of the
    /// cameras it moves, this component when it is a camera and, on the root of an entity, the cameras of the entity (its
    /// component list and the scene children of its components; not those of its child entities), with or without a clock: the scenery that gives way to them takes its final visibility at once (ADR-0394 D11).
    /// </summary>
    public void ResetInterpolation()
    {
        NoteCameraCuts();
        ResetInterpolationState();
    }

    /// <summary><see cref="ResetInterpolation"/> without the cut of the cameras: for a reset that is not a jump.</summary>
    internal void ResetInterpolationState()
    {
        ResetTransformInterpolation();
        RefreshSkinnedRenderPoses(detach: false);
    }

    private void NoteCameraCuts()
    {
        (this as CameraComponent)?.NoteCut();
        var owner = Owner;
        if (owner == null || !ReferenceEquals(owner.RootComponent, this))
        {
            return;
        }

        NoteSceneChildCameraCuts(this);
        var components = owner.ComponentList;
        for (int index = 0; index < components.Count; index++)
        {
            if (components[index] is CameraComponent camera && !ReferenceEquals(camera, this))
            {
                camera.NoteCut();
            }

            if (components[index] is SceneComponent sceneComponent && !ReferenceEquals(sceneComponent, this))
            {
                NoteSceneChildCameraCuts(sceneComponent);
            }
        }
    }

    // The cameras under a component of the entity, its scene children and theirs, as for the skinned meshes below. A camera of
    // a child entity is not one of them: it is cut by a reset of its own root.
    private static void NoteSceneChildCameraCuts(SceneComponent component)
    {
        var children = component.Children;
        for (int index = 0; index < children.Count; index++)
        {
            (children[index] as CameraComponent)?.NoteCut();
            NoteSceneChildCameraCuts(children[index]);
        }
    }

    private void RefreshSkinnedRenderPoses(bool detach)
    {
        var owner = Owner;
        if (owner == null || !ReferenceEquals(owner.RootComponent, this))
        {
            return;
        }

        RefreshSkinnedRenderPoses(this, detach);
        var components = owner.ComponentList;
        for (int index = 0; index < components.Count; index++)
        {
            if (components[index] is SceneComponent sceneComponent)
            {
                RefreshSkinnedRenderPoses(sceneComponent, detach);
            }
        }
    }

    // A skinned mesh of the entity, its component list or the scene children of the root, draws on the root's clock.
    private static void RefreshSkinnedRenderPoses(SceneComponent component, bool detach)
    {
        if (component is SkinnedMeshComponent skinnedMesh)
        {
            if (detach)
            {
                skinnedMesh.ReleaseSynchronousRenderPose();
            }
            else
            {
                skinnedMesh.ResetRenderPose();
            }
        }

        var children = component.Children;
        for (int index = 0; index < children.Count; index++)
        {
            RefreshSkinnedRenderPoses(children[index], detach);
        }
    }

    /// <summary>
    /// Notes on the skinned meshes of the entity that a gesture of no duration placed this root in this step, before the root
    /// is reset (ADR-0379): each one judges at the capture of the step whether its new pose compensates the jump of the root,
    /// and is then cut with it. On the root of an entity attached to a clock only. The meshes are those whose render pose
    /// follows this root, as for <see cref="ResetInterpolation"/>; the child entities are not walked.
    /// </summary>
    internal void NotePlacement()
    {
        RenderInterpolationClock clock = RenderInterpolationClock;
        var owner = Owner;
        if (clock == null || owner == null || !ReferenceEquals(owner.RootComponent, this)
            || !_localTransform.TryGetRenderStates(out RenderTransformSample previous, out RenderTransformSample current))
        {
            return;
        }

        // Outside a render scope: the logic matrices. A root without a volume places nothing to judge.
        Matrix rootWorld = WorldMatrixWithScale;
        float determinant = rootWorld.Determinant();
        if (determinant == 0f || !float.IsFinite(determinant))
        {
            return;
        }

        var placement = new SkinnedPlacement(clock, previous, current, _localTransform.LogicSample, Matrix.Invert(rootWorld));
        NoteSkinnedPlacements(this, this, placement);
        var components = owner.ComponentList;
        for (int index = 0; index < components.Count; index++)
        {
            if (components[index] is SceneComponent sceneComponent)
            {
                NoteSkinnedPlacements(this, sceneComponent, placement);
            }
        }
    }

    private readonly record struct SkinnedPlacement(
        RenderInterpolationClock Clock, RenderTransformSample Previous, RenderTransformSample Current, RenderTransformSample Placed, Matrix WorldToRoot);

    private static void NoteSkinnedPlacements(SceneComponent root, SceneComponent component, in SkinnedPlacement placement)
    {
        if (component is SkinnedMeshComponent skinnedMesh)
        {
            // The matrix of the mesh in the space of the root; the root itself is the identity.
            Matrix meshToRoot = ReferenceEquals(component, root) ? Matrix.Identity : skinnedMesh.WorldMatrixWithScale * placement.WorldToRoot;
            skinnedMesh.NotePlacement(placement.Clock, placement.Previous, placement.Current, placement.Placed, meshToRoot);
        }

        var children = component.Children;
        for (int index = 0; index < children.Count; index++)
        {
            NoteSkinnedPlacements(root, children[index], placement);
        }
    }

    /// <summary>Draws this component's transform at its current logic state until the next step; its skeletons are left as they are.</summary>
    internal virtual void ResetTransformInterpolation()
    {
        _localTransform?.ResetRenderInterpolation();
        if (RenderInterpolationClock != null)
        {
            _visibilityRenderState?.Reset();
        }
    }

    /// <summary>
    /// The visibility of the owner of this root at the drawn step, inside the render scope of <see cref="DrawnVisibilityClock"/> (ADR-0378); false
    /// without a clock or outside the scope, where the logic visibility is drawn.
    /// </summary>
    internal bool TryGetDrawnVisibility(out bool visible)
    {
        RenderInterpolationClock clock = DrawnVisibilityClock;
        if (clock == null || _visibilityRenderState == null || !clock.IsRenderScopeOpen)
        {
            visible = false;
            return false;
        }

        // A placement judged at the first drawing may cut the visibility with the body (ADR-0379): judged first.
        if (_placementCapturePending)
        {
            _placementCapturePending = false;
            ApplyPendingPlacementCaptures(clock);
        }

        visible = _visibilityRenderState.IsVisibleAt(clock.Alpha);
        return true;
    }

    /// <summary>
    /// The body of the entity was cut with this root at the step committed as <paramref name="commit"/> on
    /// <paramref name="clock"/> (ADR-0379): its drawn visibility is cut with it. Ignored when this root is not on that clock.
    /// </summary>
    internal void CutDrawnVisibility(RenderInterpolationClock clock, int commit)
    {
        if (ReferenceEquals(RenderInterpolationClock, clock))
        {
            _visibilityRenderState?.CutAt(commit);
        }
    }

    /// <summary>A skinned pose of the entity waits for the first drawing to judge a placement (ADR-0379).</summary>
    internal void MarkPlacementCapturePending()
    {
        _placementCapturePending = true;
    }

    private void ApplyPendingPlacementCaptures(RenderInterpolationClock clock)
    {
        var owner = Owner;
        if (owner == null || !ReferenceEquals(owner.RootComponent, this))
        {
            return;
        }

        ApplyPendingPlacementCaptures(this, clock);
        var components = owner.ComponentList;
        for (int index = 0; index < components.Count; index++)
        {
            if (components[index] is SceneComponent sceneComponent)
            {
                ApplyPendingPlacementCaptures(sceneComponent, clock);
            }
        }
    }

    private static void ApplyPendingPlacementCaptures(SceneComponent component, RenderInterpolationClock clock)
    {
        if (component is SkinnedMeshComponent skinnedMesh)
        {
            skinnedMesh.ApplyPendingPlacementCapture(clock);
        }

        var children = component.Children;
        for (int index = 0; index < children.Count; index++)
        {
            ApplyPendingPlacementCaptures(children[index], clock);
        }
    }

    private void OnLocalTransformChanged(object sender, EventArgs e)
    {
        IsBoundingBoxDirty = true;

        // The editor preview updates no physics component, so what this component places is told here (ADR-0442). Nowhere
        // else: a running world keeps its bodies up to date itself.
        if (Owner?.World?.ExecutionPolicy is { UseExternalViewManagement: true, UpdatePhysicsComponents: false })
        {
            NotifyDescendantsMoved();
        }
    }

    /// <summary>A component this one is placed under moved: its own local transform did not change.</summary>
    internal virtual void OnAncestorMoved()
    {
        IsBoundingBoxDirty = true;
        NotifyDescendantsMoved();
    }

    // Those whose SpatialParent is this component: the child components, and for the root of an entity the roots and the
    // entity components of its child entities. Allocation free: it runs on each move of a drag.
    private void NotifyDescendantsMoved()
    {
        for (int index = 0; index < Children.Count; index++)
        {
            Children[index].OnAncestorMoved();
        }

        if (Owner is not { } owner || !ReferenceEquals(owner.RootComponent, this))
        {
            return;
        }

        var entities = owner.ChildList;
        for (int index = 0; index < entities.Count; index++)
        {
            var child = entities[index];
            child.RootComponent?.OnAncestorMoved();

            var components = child.ComponentList;
            for (int componentIndex = 0; componentIndex < components.Count; componentIndex++)
            {
                if (components[componentIndex] is SceneComponent { Parent: null } component)
                {
                    component.OnAncestorMoved();
                }
            }
        }
    }

    protected SceneComponent(SceneComponent other) : base(other)
    {
        LocalTransform = new(other.LocalTransform);

        // The cloned children are not entered: the clone still carries the owner of the original (EntityComponent copy
        // constructor), so entering them here would run them in the original's world. The clone enters, with its
        // entity, when that entity does (ADR-0250).
        foreach (var child in other.Children)
        {
            AddChildComponentWithoutEntry(child.CloneWithName() as SceneComponent);
        }
    }

    public override void Attach(Entity actor)
    {
        base.Attach(actor);
        IsBoundingBoxDirty = true;
        // A component that was marked before it had an owner did not queue it.
        actor?.MarkSpatialBoundsChanged();

        for (int i = 0; i < Children.Count; i++)
        {
            Children[i].Attach(actor);
        }
    }

    public override void Detach()
    {
        // An entity that leaves its world leaves the clock of that world: the clock no longer keeps it nor captures it.
        DetachRenderInterpolation();
        DetachVisibilityRendering(_visibilityOnlyClock);
        base.Detach();
        IsBoundingBoxDirty = true;

        for (int i = 0; i < Children.Count; i++)
        {
            Children[i].Detach();
        }
    }

    protected override void InitializePrivate()
    {
        base.InitializePrivate();

        for (int i = 0; i < Children.Count; i++)
        {
            // Initialize, not InitializePrivate: the guard of the child is set, so a later Initialize (editor undo)
            // does not run its InitializePrivate again.
            Children[i].Initialize();
        }
    }

    public override void InitializeWithWorld(CasaEngine.Framework.Scene.World.World world)
    {
        base.InitializeWithWorld(world);

        for (int i = 0; i < Children.Count; i++)
        {
            Children[i].InitializeWithWorldOnce(world);
        }

        _lastWorldMatrix = WorldMatrixWithScale;
        _lastWorldInvertTransposeMatrix = _lastWorldMatrix.Invert().Transpose();
        IsBoundingBoxDirty = true;
    }

    // Activation goes parent then children, deactivation children then parent, the exact reverse (ADR-0255). The loops
    // read the count again: a callback may add or remove a child.
    internal override void SetActiveTree(bool active, bool tolerateFailures)
    {
        if (active)
        {
            SetActiveInWorld(true, tolerateFailures);

            for (int i = 0; i < Children.Count && IsActiveInWorld; i++)
            {
                Children[i].SetActiveTree(true, tolerateFailures);
            }

            return;
        }

        // A callback that throws does not stop the deactivation: the others get theirs, and the first exception goes up
        // at the end (ADR-0257).
        ExceptionDispatchInfo failure = null;

        for (int i = Children.Count - 1; i >= 0; i--)
        {
            if (i < Children.Count)
            {
                try
                {
                    Children[i].SetActiveTree(false, tolerateFailures);
                }
                catch (Exception exception)
                {
                    KeepFirstFailure(ref failure, exception);
                }
            }
        }

        try
        {
            SetActiveInWorld(false, tolerateFailures);
        }
        catch (Exception exception)
        {
            KeepFirstFailure(ref failure, exception);
        }

        failure?.Throw();
    }

    // Parent then children, like the activation (ADR-0256). The loop reads the count again: a callback may add or remove
    // a child.
    internal override void NotifyVisibilityChanged(bool tolerateFailures)
    {
        base.NotifyVisibilityChanged(tolerateFailures);

        for (int i = 0; i < Children.Count; i++)
        {
            Children[i].NotifyVisibilityChanged(tolerateFailures);
        }
    }

    public virtual void OnScreenResized(int width, int height)
    {
        for (int i = 0; i < Children.Count; i++)
        {
            Children[i].OnScreenResized(width, height);
        }
    }

    /// <summary>The number of the pass of <c>World.ApplySteppedBodyPoses</c> that last moved this component (ADR-0499).</summary>
    internal int PhysicsPoseStamp { get; set; }

    /// <summary>
    /// The write of a dynamic body moved this component after the update of the world: what it derived from its place in
    /// <see cref="Update"/> is derived again (ADR-0499). Called before the children.
    /// </summary>
    internal virtual void OnMovedByPhysics() => RefreshWorldMatrixCache();

    private void RefreshWorldMatrixCache()
    {
        if (_lastWorldMatrix != WorldMatrixWithScale)
        {
            _lastWorldMatrix = WorldMatrixWithScale;
            _lastWorldInvertTransposeMatrix = _lastWorldMatrix.Invert().Transpose();
            IsBoundingBoxDirty = true;
        }
    }

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);
        RefreshWorldMatrixCache();

        for (int i = 0; i < Children.Count; i++)
        {
            Children[i].Update(elapsedTime);
        }
    }

    public virtual void Draw(float elapsedTime)
    {
        for (int i = 0; i < Children.Count; i++)
        {
            Children[i].Draw(elapsedTime);
        }
    }

    /// <summary>
    /// Submits what this component and its children add to the shadow map, and nothing else: the walk of an entity that the
    /// camera does not see. Only the mesh components submit something. An engine component whose <see cref="Draw"/> override
    /// does not draw the children overrides this too.
    /// </summary>
    /// <remarks>
    /// The method is internal, so a game component cannot override it: what its <see cref="Draw"/> override decides does not
    /// apply to this walk. A game component that skips <c>base.Draw</c> under a condition draws nothing while the camera sees
    /// its entity, but the meshes it holds still cast their shadow once the entity leaves the view.
    /// </remarks>
    internal virtual void SubmitShadowCasters()
    {
        for (int i = 0; i < Children.Count; i++)
        {
            Children[i].SubmitShadowCasters();
        }
    }

    /// <summary>
    /// Adds <paramref name="component"/> under this component. When this component is attached to an entity that is
    /// initialized, the child is initialized, and initialized with the world of that entity when it has one: nothing
    /// else has to call <see cref="EntityComponent.InitializeWithWorld"/> (ADR-0250). Added to a component with no
    /// owner, or whose entity is not initialized yet, the child is entered with the rest of its entity.
    /// </summary>
    public void AddChildComponent(SceneComponent component)
    {
        AddChildComponentWithoutEntry(component);
        Owner?.EnterAttachedComponent(component);
    }

    /// <summary>Adds the child and attaches it to the owner of this component, without entering it.</summary>
    internal void AddChildComponentWithoutEntry(SceneComponent component)
    {
        component.Parent = this;
        Children.Add(component);
        component.Attach(Owner);
        Owner?.Policies.InvalidateConfiguredPolicySet();
    }

    public void RemoveChildComponent(SceneComponent component)
    {
        component.Parent = null;
        Children.Remove(component);
        // OnDisable before Detach (ADR-0255); a callback that throws is logged, the removal goes to its end (ADR-0257).
        component.SetActiveTree(false, true);
        component.Detach();
        Owner?.Policies.InvalidateConfiguredPolicySet();
    }

    public void CopyLocalTransformFrom(LocalTransform otherLocalTransform)
    {
        LocalTransform.CopyFrom(otherLocalTransform);
        IsBoundingBoxDirty = true;
    }

    public override void Load(JObject element)
    {
        base.Load(element);

        var localTransformNodeName = "local_transform";
        if (element.ContainsKey("coordinates"))
        {
            localTransformNodeName = "coordinates";
        }

        var owner = $"{GetType().Name} '{Name}' of entity '{Entity.LoadingEntity}'";

        if (element[localTransformNodeName] != null || !AllowsMissingSceneData)
        {
            LocalTransform = element.ReadOptional(localTransformNodeName, owner, JsonHelper.GetLocalTransform, LocalTransform);
        }

        if (element["children_component"] == null && AllowsMissingSceneData)
        {
            return;
        }

        foreach (var childComponentNode in element.ReadOptionalList("children_component", owner))
        {
            AddChildComponent(ElementFactory.LoadComponent<SceneComponent>((JObject)childComponentNode));
        }
    }

    /// <summary>
    /// True for a component that used to be saved without a transform and without children (before it became a
    /// scene component): <see cref="Load"/> then keeps the identity local transform and loads no child when
    /// <c>local_transform</c> / <c>children_component</c> are missing. False (the default) keeps the strict loading.
    /// </summary>
    protected virtual bool AllowsMissingSceneData => false;

}