using System.Collections.Generic;
using CasaEngine.Engine.Input;
using CasaEngine.Engine.Physics;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Physics;
using CasaEngine.Framework.Scripting;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.RPGDemo.Scripts;

public class ScriptSign : GameplayProxy
{
    private InputComponent _inputComponent;
    private readonly List<InputMapping> _inputMappings = new();

    public override void InitializeWithWorld(World world)
    {
        _inputComponent = world.Game.InputComponent;
    }

    //The mappings live in the input manager of the game, which outlives the world: they are added at each begin of play
    //and taken back at the matching end of play, so that going back to this world does not pile them up.
    private void AddInputMapping(string name, Keys key, Buttons button)
    {
        var inputMapping = new InputMapping();
        inputMapping.Name = name;
        inputMapping.KeyButton = new KeyButton(key);
        inputMapping.AlternativeKeyButton = new KeyButton(button);
        inputMapping.ButtonBehavior = ButtonBehaviors.DigitalInput;
        _inputComponent.InputMappingManager.AddInputMapping(inputMapping);
        _inputMappings.Add(inputMapping);
    }

    public override void Update(float elapsedTime)
    {
    }

    public override void Draw()
    {
    }

    public override void OnHit(Collision collision)
    {
        var otherEntity = collision.ColliderA.Owner == Owner ? collision.ColliderB.Owner : collision.ColliderA.Owner;
        var playerController = Owner.World.GetPlayerController(otherEntity);

        if (playerController != null)
        {
            var actionPressed = playerController.Input != null
                ? playerController.Input.GetButtonState("Action").IsKeyPressed
                : _inputComponent.InputMappingManager.GetButtonState("Action").IsKeyPressed;

            if (actionPressed)
            {
                //create widget
                // TODO: when the sign widget exists, disable input here (playerController.IsInputEnable = false) and re-enable it when the widget closes. Disabling without a widget would freeze the player permanently now that PlayerInput enforces the gate.
                System.Diagnostics.Debug.WriteLine("Read sign");
            }
        }
    }

    public override void OnHitEnded(Collision collision)
    {
    }

    public override void OnBeginPlay(World world)
    {
        //TODO : remove do it somewhere else, only fot testing purpose
        AddInputMapping("Action", Keys.Enter, Buttons.A);
        AddInputMapping("MoveRight", Keys.D, Buttons.LeftThumbstickRight);
        AddInputMapping("MoveLeft", Keys.A, Buttons.LeftThumbstickLeft);
        AddInputMapping("MoveUp", Keys.W, Buttons.LeftThumbstickUp);
        AddInputMapping("MoveDown", Keys.S, Buttons.LeftThumbstickDown);
    }

    public override void OnEndPlay(World world)
    {
        foreach (var inputMapping in _inputMappings)
        {
            _inputComponent.InputMappingManager.RemoveInputMapping(inputMapping);
        }

        _inputMappings.Clear();
    }

    public override IGameplayProxy Clone()
    {
        return new ScriptSign();
    }
}