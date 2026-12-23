using System.Runtime.ExceptionServices;
using CasaEngine.Core.Math;
using CasaEngine.Framework.Assets;
using Microsoft.Xna.Framework;
using Newtonsoft.Json.Linq;

using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Scene.Transform;
using Quaternion = Microsoft.Xna.Framework.Quaternion;
using Vector3 = Microsoft.Xna.Framework.Vector3;

namespace CasaEngine.Framework.Scene.Entities.Components;

//Scene Components (class USceneComponent, a child of UActorComponent) support location-based behaviors that do not require
//a geometric representation.
//This includes spring arms, cameras, physical forces and constraints (but not physical objects), and even audio.
public abstract class SceneComponent : EntityComponent, IBoundingBoxable, IComponentDrawable, ITransformableObject
{
    private Matrix _lastWorldMatrix;
    private Matrix _lastWorldInvertTransposeMatrix;
    private LocalTransform _localTransform = null!;

    public LocalTransform LocalTransform
    {
        get => _localTransform;
        protected set => SetLocalTransform(value);
    }

    /** What we are currently attached to. If valid, RelativeLocation etc. are used relative to this object */
    public SceneComponent Parent { get; set; }
    public List<SceneComponent> Children { get; } = new();

    // The three world matrices and the Position getter are virtual for BoneAttachmentComponent only (ADR-0353), which puts the
    // transform of a bone between its local matrix and its parent; every other component uses these bodies.
    public virtual Matrix WorldMatrixWithScale => ToWorldWithScale(LocalTransform.LocalMatrixWithScale);

    public virtual Matrix WorldMatrixNoParentScale => ToWorldNoParentScale(LocalTransform.LocalMatrixWithScale);

    public virtual Matrix WorldMatrixNoScale => ToWorldNoParentScale(LocalTransform.LocalMatrixNoScale);

    /// <summary>
    /// <paramref name="result"/>, a matrix in the space of this component's parent, times the world matrix with scale of the
    /// parent, then of what places this entity in its parent entity: the root of the parent entity, or the bone attachment the
    /// entity names (ADR-0354).
    /// </summary>
    private protected Matrix ToWorldWithScale(Matrix result)
    {
        if (Parent != null)
        {
            result *= Parent.WorldMatrixWithScale;
        }

        if (Owner?.ParentSpaceComponent != null)
        {
            result *= Owner.ParentSpaceComponent.WorldMatrixWithScale;
        }

        return result;
    }

    /// <summary>Same as <see cref="ToWorldWithScale"/> with the world matrices without scale of the parent and the parent entity root.</summary>
    private protected Matrix ToWorldNoParentScale(Matrix result)
    {
        if (Parent != null)
        {
            result *= Parent.WorldMatrixNoScale;
        }

        if (Owner?.ParentSpaceComponent != null)
        {
            result *= Owner.ParentSpaceComponent.WorldMatrixNoScale;
        }

        return result;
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

    public virtual Vector3 Position
    {
        get
        {
            var position = LocalPosition;

            if (Parent != null)
            {
                position += Parent.Position;
            }

            if (Owner?.ParentSpaceComponent != null)
            {
                position += Owner.ParentSpaceComponent.Position;
            }

            return position;
        }
        set
        {
            var position = Vector3.Zero;

            if (Parent != null)
            {
                position += Parent.Position;
            }

            if (Owner?.ParentSpaceComponent != null)
            {
                position += Owner.ParentSpaceComponent.Position;
            }

            LocalPosition = value - position;
        }
    }

    /// <summary>
    /// The world orientation (ADR-0358). Without a parent and without a parent entity space it is <see cref="LocalOrientation"/>,
    /// read and written exactly. Otherwise it is the rotation of <see cref="WorldMatrixNoScale"/>, normalized, the bone of a
    /// <see cref="BoneAttachmentComponent"/> included; writing it sets the local orientation so that it reads back the written
    /// value, normalized, to single precision rounding (Q or -Q), and keeps the local position and scale. Allocation free.
    /// </summary>
    public Quaternion Orientation
    {
        get
        {
            if (!HasParentFrame)
            {
                return LocalOrientation;
            }

            return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(WorldMatrixNoScale));
        }
        set
        {
            if (!HasParentFrame)
            {
                LocalOrientation = value;
                return;
            }

            // The frame the local matrix is multiplied by: the parents, the parent entity space, and the bone of an attachment.
            var frame = Matrix.Invert(LocalTransform.LocalMatrixNoScale) * WorldMatrixNoScale;
            var local = Matrix.CreateFromQuaternion(Quaternion.Normalize(value)) * Matrix.Invert(frame);
            LocalOrientation = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(local));
        }
    }

    private bool HasParentFrame => Parent != null || Owner?.ParentSpaceComponent != null;

    public Vector3 Scale
    {
        get
        {
            var scale = LocalScale;

            if (Parent != null)
            {
                scale *= Parent.Scale;
            }

            if (Owner?.ParentSpaceComponent != null)
            {
                scale *= Owner.ParentSpaceComponent.Scale;
            }

            return scale;
        }
        set
        {
            var scale = Vector3.One;

            if (Parent != null)
            {
                scale *= Parent.Scale;
            }

            if (Owner?.ParentSpaceComponent != null)
            {
                scale *= Owner.ParentSpaceComponent.Scale;
            }

            LocalScale = value / scale;
        }
    }

    public Vector3 Forward => Vector3.Transform(Vector3.Forward, Orientation);
    public Vector3 Up => Vector3.Transform(Vector3.Up, Orientation);

    public bool IsBoundingBoxDirty { get; protected set; }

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
        for (int i = 0; i < Children.Count; i++)
        {
            SceneComponent child = Children[i];
            if (child is PhysicsBaseComponent)
            {
                continue;
            }

            if (child is IComponentDrawable drawable)
            {
                boundingBox.ExpandBy(drawable.GetBoundingBox());
            }

            child.ExpandByDrawableDescendants(ref boundingBox);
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
    }

    private void OnLocalTransformChanged(object sender, EventArgs e)
    {
        IsBoundingBoxDirty = true;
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

        for (int i = 0; i < Children.Count; i++)
        {
            Children[i].Attach(actor);
        }
    }

    public override void Detach()
    {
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

    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);

        if (_lastWorldMatrix != WorldMatrixWithScale)
        {
            _lastWorldMatrix = WorldMatrixWithScale;
            _lastWorldInvertTransposeMatrix = _lastWorldMatrix.Invert().Transpose();
            IsBoundingBoxDirty = true;
        }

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
    }

    public void RemoveChildComponent(SceneComponent component)
    {
        component.Parent = null;
        Children.Remove(component);
        // OnDisable before Detach (ADR-0255); a callback that throws is logged, the removal goes to its end (ADR-0257).
        component.SetActiveTree(false, true);
        component.Detach();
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

        var localTransformNode = element[localTransformNodeName];

        if (localTransformNode != null || !AllowsMissingSceneData)
        {
            LocalTransform = localTransformNode.GetLocalTransform();
        }

        var childrenNode = element["children_component"];

        if (childrenNode == null && AllowsMissingSceneData)
        {
            return;
        }

        foreach (var childComponentNode in childrenNode)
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