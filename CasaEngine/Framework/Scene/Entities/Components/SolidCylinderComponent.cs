using System.ComponentModel;
using CasaEngine.Core.Serialization;
using GameWorld = CasaEngine.Framework.Scene.World.World;

namespace CasaEngine.Framework.Scene.Entities.Components;

/// <summary>
/// A solid cylinder (ADR-0269): the body a character on a walk mesh cannot walk through. It is a circle on the horizontal
/// plane of the walk mesh, <see cref="Radius"/> wide, with a vertical window of <see cref="HalfHeight"/> above and below the
/// root of the entity. When the component becomes active (<see cref="EntityComponent.OnEnable"/>) it registers in
/// <see cref="GameWorld.Solids"/>; it leaves the registry when it becomes inactive (<see cref="EntityComponent.OnDisable"/>: the
/// entity or a parent is disabled, the entity leaves the world, the world sleeps) or the world is cleared (ADR-0257).
/// <para/>
/// The registry is consulted only by a <see cref="CharacterControllerComponent"/> in walk mesh mode, after the obstacle probe of
/// the game (<see cref="GameWorld.MovementObstacleProbe"/>); a world without a walk mesh, or with a height grid field,
/// ignores it. A solid never blocks its own entity.
/// <para/>
/// JSON: <c>radius</c>, <c>half_height</c>, <c>is_solid</c>, <c>is_interactive</c>.
/// </summary>
[DisplayName("Solid Cylinder")]
public class SolidCylinderComponent : EntityComponent, IDisposable
{
    private GameWorld _world;

    /// <summary>Radius of the circle, in world units. Zero or more.</summary>
    [SerializedProperty("radius")]
    public float Radius { get; set; } = 0.5f;

    /// <summary>
    /// Half of the vertical window, in world units: a probe is inside it when its up coordinate is at most this far from the up
    /// coordinate of the root of the entity. Zero or more.
    /// </summary>
    [SerializedProperty("half_height")]
    public float HalfHeight { get; set; } = 1f;

    /// <summary>When false the solid stays in the registry but blocks nobody.</summary>
    [SerializedProperty("is_solid")]
    public bool IsSolid { get; set; } = true;

    /// <summary>
    /// When true the entity can be the target of <see cref="Solids.SolidRegistry.TryFindInteractionTarget"/> (the entity a character
    /// can talk to). It does not depend on <see cref="IsSolid"/>. False by default.
    /// </summary>
    [SerializedProperty("is_interactive")]
    public bool IsInteractive { get; set; }

    /// <summary>
    /// Raised once per step, after the move was tried, on every solid a controller that has
    /// <see cref="CharacterControllerSettings.RaisesPushOnContact"/> touched during that step; the arguments are this solid and the
    /// entity of the controller. It is raised by the controller after its move, never from an obstacle probe.
    /// </summary>
    public event Action<SolidCylinderComponent, Entity> Pushed;

    public SolidCylinderComponent()
    {
    }

    public SolidCylinderComponent(SolidCylinderComponent other) : base(other)
    {
        Radius = other.Radius;
        HalfHeight = other.HalfHeight;
        IsSolid = other.IsSolid;
        IsInteractive = other.IsInteractive;
    }

    public override SolidCylinderComponent Clone()
    {
        return new SolidCylinderComponent(this);
    }

    /// <exception cref="InvalidOperationException">The radius or the half height is negative or not finite.</exception>
    public override void InitializeWithWorld(GameWorld world)
    {
        base.InitializeWithWorld(world);

        if (!HasValidShape())
        {
            throw new InvalidOperationException(
                $"{nameof(SolidCylinderComponent)} '{Name}' of entity '{Owner?.Name}': 'radius' ({Radius}) and 'half_height' ({HalfHeight}) must be finite and not negative.");
        }

        Unregister();

        // A component that is already active when a game initializes it again gets no OnEnable: it takes its place again here.
        if (IsActiveInWorld)
        {
            Register(world);
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();

        // A solid whose shape failed the check of InitializeWithWorld stays out of the registry when it is enabled again.
        var world = Owner?.World;
        if (world != null && HasValidShape())
        {
            Register(world);
        }
    }

    private bool HasValidShape()
    {
        return Radius >= 0f && !float.IsInfinity(Radius) && HalfHeight >= 0f && !float.IsInfinity(HalfHeight);
    }

    protected override void OnDisable()
    {
        Unregister();
        base.OnDisable();
    }

    public override void Detach()
    {
        Unregister();
        base.Detach();
    }

    /// <summary>Removes the solid from the registry of its world. Safe to call more than once.</summary>
    public void Dispose()
    {
        Unregister();
    }

    internal void RaisePushed(Entity pusher)
    {
        Pushed?.Invoke(this, pusher);
    }

    private void Register(GameWorld world)
    {
        Unregister();
        world.Solids.Add(this);
        _world = world;
    }

    private void Unregister()
    {
        _world?.Solids.Remove(this);
        _world = null;
    }
}
