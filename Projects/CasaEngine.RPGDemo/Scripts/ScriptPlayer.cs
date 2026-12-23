using CasaEngine.Engine.Physics;
using CasaEngine.Framework.AI.Messaging;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Assets.Data;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scripting;
using CasaEngine.Framework.Scene.World;
using CasaEngine.RPGDemo.Controllers;
using CasaEngine.RPGDemo.Controllers.PlayerState;
using CasaEngine.RPGDemo.Data;
using CasaEngine.RPGDemo.Weapons;
using Microsoft.Xna.Framework;
using Controller = CasaEngine.RPGDemo.Controllers.Controller;

namespace CasaEngine.RPGDemo.Scripts;

public class ScriptPlayer : GameplayProxy, IScriptCharacter
{
    public Character Character { get; private set; }
    public Controller Controller { get; private set; }

    public override void InitializeWithWorld(World world)
    {
        Character = new Character(Owner);
        Controller = new HumanPlayerController(Character, PlayerIndex.One);

        Character.AnimationPrefix = "swordman";
        Character.Initialize(world);
        Controller.Initialize(world);
        Character.AnimatedSpriteComponent.AnimationFinished += OnAnimationFinished;
    }

    public override void Update(float elapsedTime)
    {
        Controller.Update(elapsedTime);
        Character.Update(elapsedTime);
    }

    public override void Draw()
    {
    }

    public override void OnHit(Collision collision)
    {
        //Controller.OnHit(collision);
    }

    public override void OnHitEnded(Collision collision)
    {
        //Controller.OnHitEnded(collision);
    }

    public override void OnBeginPlay(World world)
    {
        // The schema of the document is declared by the plugin.
        using (var settings = world.Game.AssetContentManager.Acquire<TypedDataAsset>(AssetCatalog.Get("player_settings").Id))
        {
            Character.Settings = settings.Asset.ReadData<CharacterSettings>();
        }

        var animatedSprite = Owner.GetComponent<AnimatedSpriteComponent>();
        animatedSprite.SetCurrentAnimation("swordman_stand_right", true);

        //weapon: MeleeWeapon makes it a child of the player, so it is never added to the world's entity list
        //(World.SpawnEntity would): the world initializes a child added to one of its entities.
        var weaponEntity = world.Game.AssetContentManager.LoadCopy<Entity>(AssetCatalog.Get("weapon_sword").Id).Clone();
        Character.SetWeapon(new MeleeWeapon(world, weaponEntity));
        weaponEntity.IsVisible = false;
        weaponEntity.IsEnabled = false;
    }

    public override void OnEndPlay(World world)
    {

    }

    public override IGameplayProxy Clone()
    {
        return new ScriptPlayer();
    }

    private void OnAnimationFinished(object sender, Framework.Assets.Animations.Animation2d animation2d)
    {
        if (sender is EntityComponent component)
        {
            Controller.StateMachine.HandleMessage(new Message(component.Owner.Id, component.Owner.Id,
                (int)MessageType.AnimationChanged, 0.0f, animation2d));
        }
    }

    public void Dying()
    {
        var collisionComponent = Character.Owner.GetComponent<CollisionComponent>();
        collisionComponent.DisablePhysics();

        Controller.StateMachine.Transition(Controller.GetState((int)PlayerControllerState.Dying));
    }
}