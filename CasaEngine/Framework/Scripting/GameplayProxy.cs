using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scene.Entities;
using Newtonsoft.Json.Linq;

namespace CasaEngine.Framework.Scripting;

public abstract class GameplayProxy : ObjectBase, IGameplayProxy
{
    protected Entity Owner { get; private set; }

    /// <summary>
    /// Whether <see cref="OnEndPlay"/> was sent to this proxy as the proxy of a world (ADR-0167): the world sends it at its
    /// first <c>Clear</c> after the proxy was created, and the mark is lowered when <c>World.BeginPlay</c> starts a new play
    /// with the same proxy. Kept on the proxy, which <c>LoadContent</c> recreates, so a second <c>Clear</c> does not call it
    /// again. Not used for the proxy of an entity, whose state lives in the entity.
    /// </summary>
    internal bool EndPlaySent { get; set; }

    public void Initialize(Entity owner)
    {
        Owner = owner;
        InitializePrivate();
    }

    public abstract void InitializeWithWorld(Scene.World.World world);

    public abstract void Update(float elapsedTime);
    public abstract void Draw();

    public abstract void OnHit(Collision collision);
    public abstract void OnHitEnded(Collision collision);
    /// <summary>
    /// Called when the game begins for the owner of this proxy (ADR-0167). For the proxy of an entity: when the entity becomes
    /// active in a world whose game has begun (<c>World.BeginPlay</c> ran with the policy's <c>RunBeginPlay</c>), after the
    /// <c>OnEnable</c> of its components. That covers an entity present at the start, an entity added during the game, a child
    /// entity, and an entity that was disabled at the start, at its first activation. For the proxy of a world: at
    /// <c>World.BeginPlay</c>, under the same policy.
    /// An entity is told again if it ends play (see <see cref="OnEndPlay"/>) and becomes active again in a world whose game has begun.
    /// An exception raised here reaches whoever activated the entity (an entry rolls back, a toggle of <c>IsEnabled</c> throws).
    /// </summary>
    public abstract void OnBeginPlay(Scene.World.World world);

    /// <summary>
    /// Called once per <see cref="OnBeginPlay"/> of an entity's proxy, never without one (ADR-0167): when the entity is destroyed
    /// (<c>Entity.Destroy</c> and everything that destroys, children before their parent, before the <c>OnDisable</c> of the
    /// components), or leaves the world without being destroyed (before the <c>OnDisable</c> of the components that are still
    /// active), or when its world is cleared. Disabling an entity is not an end of play. An exception raised here is logged
    /// and the exit goes on.
    /// For the proxy of a world: once per proxy, at the first <c>World.Clear</c> after its creation, even if the game never
    /// began, before the ends of the entities. <c>LoadContent</c> creates a new proxy, which gets its own end.
    /// </summary>
    public abstract void OnEndPlay(Scene.World.World world);

    public abstract IGameplayProxy Clone();

    /// <summary>
    /// Restores the state written by <see cref="Save"/>. Overrides must call the base method.
    /// A state node written without the base keys is tolerated so a partial node
    /// never fails the entity or world load.
    /// </summary>
    public override void Load(JObject element)
    {
        if (element["id"] != null && element["name"] != null)
        {
            base.Load(element);
        }
    }

    /// <summary>
    /// Writes the state of the proxy into the "script" node of its entity or world document.
    /// Overrides must call the base method, which writes the keys <see cref="ObjectBase.Load"/> reads.
    /// </summary>
    public virtual void Save(JObject element)
    {
        element.Add("id", Id.ToString());
        element.Add("name", Name);
    }
}
