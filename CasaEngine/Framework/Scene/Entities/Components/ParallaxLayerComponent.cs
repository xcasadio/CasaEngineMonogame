using System.ComponentModel;
using CasaEngine.Core.Logging;
using CasaEngine.Core.Serialization;
using CasaEngine.Framework.Rendering;
using CasaEngine.Framework.Rendering.ParallaxLayers;
using Microsoft.Xna.Framework;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// Makes a layer of the static sprite that is the root of this entity (ADR-0612): the layer keeps a share of the movement of
/// the view, scrolls alone and repeats over the view. The image, the blend, the tint and the order stay those of the sprite; nothing else of the entity is changed.
/// <para/>
/// Every setting is measured along the axes of the sprite, x towards its right and y towards its top, in world units that the
/// scale of the sprite does not change. With the default settings the sprite is drawn as without the component.
/// </summary>
[DisplayName("Parallax Layer")]
public class ParallaxLayerComponent : EntityComponent
{
    private const string CategoryName = "Parallax Layer";

    private Vector2 _viewShare = Vector2.One;
    private Vector2 _offset;
    private Vector2 _repeatSize;
    private LayerScroll _scroll;
    private bool _cutImageReported;
    private World.World _alwaysDrawnWorld;

    public ParallaxLayerComponent()
    {
    }

    public ParallaxLayerComponent(ParallaxLayerComponent other) : base(other)
    {
        SerializedProperties.Copy(other, this);
    }

    public override ParallaxLayerComponent Clone() => new(this);

    /// <summary>
    /// The share of the movement of the view the layer keeps on the screen: 1, the default, moves as the world does, 0 stays
    /// in front of the view, above 1 moves as something closer, below 0 goes the other way. The layer is at the place of its
    /// sprite when the middle of the view is over it. The shakes of the camera are not a movement of the view.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is infinite or not a number.</exception>
    [SerializedProperty("view_share"), Category(CategoryName), DisplayName("View Share")]
    [Description("Share of the movement of the view the layer keeps: 1 moves as the world, 0 stays in front of the view, between them it looks farther.")]
    public Vector2 ViewShare
    {
        get => _viewShare;
        set
        {
            _viewShare = CheckFinite(value);
            Refresh();
        }
    }

    /// <summary>
    /// How fast the layer moves alone, in world units per second of the time of the world: a pause stops it. Writing it replaces
    /// a <see cref="StartScrollSpeed"/> in progress. The layer never jumps: it goes on from where it is.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is infinite or not a number.</exception>
    [SerializedProperty("scroll_speed"), Category(CategoryName), DisplayName("Scroll Speed")]
    [Description("World units per second the layer moves alone, along the axes of the sprite.")]
    public Vector2 ScrollSpeed
    {
        get => _scroll.Speed;
        set
        {
            _scroll.Speed = CheckFinite(value);
            Refresh();
        }
    }

    /// <summary>
    /// How far the layer has scrolled, in world units. On an axis that repeats, whole cells are taken out of it: the picture is
    /// the same. Not saved, and not copied by <see cref="Clone"/>.
    /// </summary>
    [Browsable(false)]
    public Vector2 Scroll => _scroll.Distance;

    /// <summary>Moves the layer from the place of its sprite, in world units; <see cref="ViewShare"/> does not multiply it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is infinite or not a number.</exception>
    [SerializedProperty("offset"), Category(CategoryName), DisplayName("Offset")]
    [Description("World units added to the place of the sprite, along its axes.")]
    public Vector2 Offset
    {
        get => _offset;
        set
        {
            _offset = CheckFinite(value);
            Refresh();
        }
    }

    /// <summary>
    /// The distance between two copies of the image, in world units; 0 or less, the default, for no repetition on that axis.
    /// The copies cover all the view sees of the plane of the sprite. A distance above the size of the image leaves a gap, one
    /// below it cuts the image. The placed copy does not move when the distance changes.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is infinite or not a number.</exception>
    [SerializedProperty("repeat_size"), Category(CategoryName), DisplayName("Repeat Size")]
    [Description("World units between two copies of the image, over the whole view; 0 for no repetition on that axis.")]
    public Vector2 RepeatSize
    {
        get => _repeatSize;
        set
        {
            _repeatSize = CheckFinite(value);
            Refresh();
        }
    }

    /// <summary>True when the image is repeated on one axis at least.</summary>
    internal bool IsRepeated => _repeatSize.X > 0f || _repeatSize.Y > 0f;

    /// <summary>True when the settings leave the sprite where it is.</summary>
    internal bool IsNeutral => _viewShare == Vector2.One && _offset == Vector2.Zero && !IsRepeated && _scroll.IsStill;

    /// <summary>
    /// Brings <see cref="ScrollSpeed"/> to <paramref name="target"/> in a straight line over <paramref name="seconds"/> of the
    /// time of the world, at once for 0. Replaces a change in progress, from the speed it has reached.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="target"/> is not finite, or <paramref name="seconds"/> is
    /// not a finite number of at least 0.</exception>
    public void StartScrollSpeed(Vector2 target, float seconds)
    {
        CheckFinite(target);
        if (!(seconds >= 0f) || float.IsInfinity(seconds))
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "The duration must be a finite number of at least 0.");
        }

        _scroll.ChangeSpeed(target, seconds);
        Refresh();
    }

    /// <summary>Puts the layer back where it was before it scrolled. Its speed does not change.</summary>
    public void ResetScroll()
    {
        _scroll.Reset();
        Refresh();
    }

    /// <summary>Scrolls the layer, hidden or not.</summary>
    public override void Update(float elapsedTime)
    {
        base.Update(elapsedTime);
        _scroll.Advance(elapsedTime, _repeatSize);
    }

    /// <summary>
    /// Where <paramref name="frame"/> shows the layer whose sprite lies in <paramref name="plane"/>, as a movement from the
    /// place of the sprite. An edit view that shows the layers in place leaves the view share out.
    /// </summary>
    /// <returns>False when the view gives no finite place.</returns>
    internal bool TryGetShift(in LayerPlane plane, in RenderFrame frame, out Vector3 shift)
        => LayerPlacement.TryGetShift(in plane, frame.UnshakenView, frame.PictureProjection,
            frame.ShowsParallaxLayersInPlace ? Vector2.One : _viewShare, _offset + _scroll.Distance, out shift);

    /// <summary>Warns, once, when the copies are closer than the size of the image, in world units: each one is cut.</summary>
    internal void CheckImageSize(float width, float height)
    {
        if (_cutImageReported || !(IsCut(_repeatSize.X, width) || IsCut(_repeatSize.Y, height)))
        {
            return;
        }

        _cutImageReported = true;
        Logs.WriteWarning(FormattableString.Invariant(
            $"Entity '{Owner?.Name}', {nameof(ParallaxLayerComponent)} '{Name}': repeat_size ({_repeatSize.X}, {_repeatSize.Y}) is smaller than the image ({width}, {height}): the image is cut (ADR-0612)."));
    }

    // A thousandth is a rounding of the scale of the sprite.
    private static bool IsCut(float repeatSize, float imageSize) => repeatSize > 0f && repeatSize < imageSize * 0.999f;

    /// <summary>
    /// Why this layer does not act as its settings say, or null: the root of the entity is not a static sprite, another static
    /// sprite of the entity stays where it is, or another layer of the entity is applied instead of this one.
    /// </summary>
    internal string FindSetupProblem()
    {
        Entity owner = Owner;
        if (owner == null)
        {
            return null;
        }

        if (owner.RootComponent is not StaticSpriteComponent)
        {
            return "The root component of the entity must be a Static Sprite: this layer has no effect.";
        }

        IReadOnlyList<EntityComponent> components = owner.ComponentList;
        for (int index = 0; index < components.Count; index++)
        {
            if (components[index] is ParallaxLayerComponent other && !ReferenceEquals(other, this))
            {
                return "The entity has more than one Parallax Layer: only the first one is applied.";
            }
        }

        for (int index = 0; index < components.Count; index++)
        {
            if (components[index] is SceneComponent component && HasStaticSprite(component))
            {
                return OtherSpriteProblem;
            }
        }

        IReadOnlyList<SceneComponent> children = owner.RootComponent.Children;
        for (int index = 0; index < children.Count; index++)
        {
            if (HasStaticSprite(children[index]))
            {
                return OtherSpriteProblem;
            }
        }

        return null;
    }

    private const string OtherSpriteProblem =
        "The entity has another Static Sprite: only the root one is a layer. Use one entity per image.";

    protected override void OnEnable()
    {
        base.OnEnable();

        // The first one of the list, whatever the order they become active in.
        Owner.ParallaxLayer = FindFirstActive(Owner);
        Refresh();
        if (FindSetupProblem() is { } problem)
        {
            Logs.WriteWarning($"Entity '{Owner.Name}', {nameof(ParallaxLayerComponent)} '{Name}': {problem} (ADR-0612).");
        }
    }

    protected override void OnDisable()
    {
        Owner.ParallaxLayer = FindFirstActive(Owner);
        _alwaysDrawnWorld?.UnregisterAlwaysDrawn(this);
        _alwaysDrawnWorld = null;

        base.OnDisable();
    }

    // A component that stops being active is not active any more when this is called.
    private static ParallaxLayerComponent FindFirstActive(Entity owner)
    {
        IReadOnlyList<EntityComponent> components = owner.ComponentList;
        for (int index = 0; index < components.Count; index++)
        {
            if (components[index] is ParallaxLayerComponent { IsActiveInWorld: true } layer)
            {
                return layer;
            }
        }

        return null;
    }

    private static bool HasStaticSprite(SceneComponent component)
    {
        if (component is StaticSpriteComponent)
        {
            return true;
        }

        for (int index = 0; index < component.Children.Count; index++)
        {
            if (HasStaticSprite(component.Children[index]))
            {
                return true;
            }
        }

        return false;
    }

    // The box of the sprite says where it is placed, not where a view shows the layer: every view draws its entity (ADR-0584).
    // Done when a setting or the activation changes, since a world open in the editor has no update.
    private void Refresh()
    {
        World.World world = IsActiveInWorld && !IsNeutral ? Owner.World : null;
        if (!ReferenceEquals(_alwaysDrawnWorld, world))
        {
            _alwaysDrawnWorld?.UnregisterAlwaysDrawn(this);
            _alwaysDrawnWorld = world;
        }

        world?.RegisterAlwaysDrawn(this);
    }

    private static Vector2 CheckFinite(Vector2 value)
    {
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Each component must be finite.");
        }

        return value;
    }
}
