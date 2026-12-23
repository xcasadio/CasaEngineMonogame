using System;
using System.Collections.Generic;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Moves made with several presses: a double tap, directions followed by a button, a rotation, repeated presses. The engine
/// recognizes them; the game reads each one by its name, like an action. They are declared in
/// <c>Content/input-sequences.buttonsMapping</c>, next to the actions they use.
/// Read <see cref="ReadMoves"/> first.
/// </summary>
public class InputSequenceDemo : Demo
{
    private const string MappingFileName = "input-sequences.buttonsMapping";

    // How old a press may be when the game takes it, in seconds: a press made a little too early is not lost.
    private const float Tolerance = 0.1f;

    private const float GroundLimit = 7f;
    private const float DashDistance = 3.5f;
    private const float MoveSpeed = 18f;
    private const float ColorSeconds = 0.5f;
    private const int HistoryLength = 6;

    private static readonly Color CubeColor = new(150, 150, 150);
    private static readonly Color DashColor = new(70, 130, 230);
    private static readonly Color FireballColor = new(240, 120, 30);
    private static readonly Color RushColor = new(220, 60, 60);
    private static readonly Color SpinColor = new(60, 200, 110);
    private static readonly Color StruggleColor = new(240, 210, 60);
    private static readonly Color PunchColor = new(230, 230, 230);
    private static readonly Color LampInputOn = new(60, 220, 90);
    private static readonly Color LampInputOff = new(200, 60, 50);

    private readonly string[] _history = new string[HistoryLength];
    private int _moveCount;
    private float _targetX;
    private float _colorTime;

    private CasaEngineGame? _game;
    private PlayerController? _player;
    private PlayerInput? _input;
    private StaticModelComponent? _cube;
    private LitDiffuseMaterial? _cubeMaterial;
    private LitDiffuseMaterial? _lampMaterial;

    public override string Title => "Input sequence demo";

    public override string Description =>
        "A cube, a pillar, and moves made with several presses. The engine recognizes them and dates them in real seconds; " +
        "the game reads them by name, chooses between those that end on the same press, and cuts the input as a pause menu would.";

    // The actions of this demo belong to its own player mapping, so their keys are written here.
    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        new("Left Left or Right Right", "dash", "D-pad or left stick"),
        new("Down, toward the pillar, Space", "fireball", "D-pad or left stick, A"),
        new("Toward the pillar, Space", "rush", "D-pad or left stick, A"),
        new("Up Right Down Left Up", "spin", "Turn the left stick once, clockwise"),
        new("Space six times", "break free", "A six times"),
        new("Space", "punch", "A"),
        DemoControl.ForActions("enable or disable the input of the player", "PlayerInput.ToggleInput"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "Top left, the last moves, the newest first. The cube takes the colour of the move.",
        "A fireball also ends a rush and a punch, on the same press. The game asks for the fireball first and takes the press: the others are not played.",
        "Dash past the pillar: the fireball and the rush now go the other way. Each side is a sequence of its own.",
        "Cut the input in the middle of a move (the lamp turns red), give it back, then finish the move: nothing happens, the first half was forgotten.",
    };

    public override string DocumentationPath => "docs/engine/input-sequences.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        World world = game.GameManager.CurrentWorld;

        StaticModelComponent ground = AddBox(world, "ground", new Vector3(18f, 1f, 8f), new Vector3(0f, -0.5f, 0f), Color.White);
        ((LitDiffuseMaterial)ground.StaticModel.Meshes[0].Material).BasColor = game.AssetContentManager.LoadFromFile<Texture2D>("checkboard.png");
        AddBox(world, "pillar", new Vector3(0.6f, 3f, 0.6f), new Vector3(0f, 1.5f, -1.5f), new Color(110, 90, 160));

        _targetX = -DashDistance;
        _cube = AddBox(world, "player cube", Vector3.One, new Vector3(_targetX, 0.5f, 0f), CubeColor);
        _cubeMaterial = (LitDiffuseMaterial)_cube.StaticModel.Meshes[0].Material;
        _lampMaterial = (LitDiffuseMaterial)AddBox(world, "input lamp", new Vector3(3f, 0.6f, 0.6f), new Vector3(0f, 4f, -3f), LampInputOn).StaticModel.Meshes[0].Material;

        // A project names its player mapping once, in its settings (PlayerInputMapping), and the engine loads one copy for each
        // player. The project of the demos names none, so this demo loads its own, and forgets it in Clean.
        AssetInfo asset = AssetCatalog.GetByFileName(MappingFileName)
            ?? throw new InvalidOperationException($"Input sequence demo: '{MappingFileName}' is missing from Content/AssetInfos.json.");
        game.InputComponent.PlayerInputMappings.Load(() => game.AssetContentManager.LoadCopy<ButtonsMapping>(asset.Id));

        // Built after the mapping is loaded: the last facade of a player tells the engine when the input of that player is cut.
        _player = new PlayerController { Player = new LocalPlayer { ControllerId = PlayerIndex.One } };
        _input = new PlayerInput(_player, game.InputComponent);
    }

    private StaticModelComponent AddBox(World world, string name, Vector3 size, Vector3 position, Color color)
    {
        StaticModel model = StaticModel.CreateFromPrimitive(new BoxPrimitive(size.X, size.Y, size.Z));
        model.Meshes[0].Initialize(_game!.GraphicsDevice);
        model.Meshes[0].Material = new LitDiffuseMaterial { DiffuseColor = color };

        var entity = new Entity { Name = name };
        var component = new StaticModelComponent { StaticModel = model };
        entity.RootComponent = component;
        component.Position = position;
        world.AddEntity(entity);
        return component;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 7f, 14f), new Vector3(0f, 1f, 0f));
    }

    public override void Update(GameTime gameTime)
    {
        if (_game == null || _player == null || _cube == null)
        {
            return;
        }

        // A command of the demo, not of the player: it works while the input of the player is cut, as a pause menu does.
        if (DemoInput.WasPressed(_game, "PlayerInput.ToggleInput"))
        {
            _player.IsInputEnable = !_player.IsInputEnable;
        }

        ReadMoves();
        ShowState((float)gameTime.ElapsedGameTime.TotalSeconds);
    }

    /// <summary>The moves, from the most important to the least one: the first one taken uses the press.</summary>
    private void ReadMoves()
    {
        // The engine does not mirror the directions. The game asks for the sequence of the side the cube faces.
        bool isFacingRight = _targetX < 0f;
        float forward = isFacingRight ? 1f : -1f;

        if (_input!.TryConsumeAction("Struggle", Tolerance))
        {
            Play("Break free", StruggleColor, 0f);
        }
        else if (_input.TryConsumeAction(isFacingRight ? "FireballRight" : "FireballLeft", Tolerance))
        {
            Play("Fireball", FireballColor, 0f);
        }
        else if (_input.TryConsumeAction(isFacingRight ? "RushRight" : "RushLeft", Tolerance))
        {
            Play("Rush", RushColor, forward);
        }
        else if (_input.TryConsumeAction("Attack", Tolerance))
        {
            Play("Punch", PunchColor, 0f);
        }

        if (_input.TryConsumeAction("Spin", Tolerance))
        {
            Play("Spin", SpinColor, 0f);
        }

        if (_input.TryConsumeAction("DashRight", Tolerance))
        {
            Play("Dash right", DashColor, DashDistance);
        }
        else if (_input.TryConsumeAction("DashLeft", Tolerance))
        {
            Play("Dash left", DashColor, -DashDistance);
        }
    }

    private void Play(string move, Color color, float distance)
    {
        Array.Copy(_history, 0, _history, 1, HistoryLength - 1);
        _history[0] = $"{++_moveCount}  {move}";
        _targetX = MathHelper.Clamp(_targetX + distance, -GroundLimit, GroundLimit);
        _cubeMaterial!.DiffuseColor = color;
        _colorTime = ColorSeconds;
    }

    private void ShowState(float elapsedSeconds)
    {
        Vector3 position = _cube!.Position;
        float step = MoveSpeed * elapsedSeconds;
        position.X += MathHelper.Clamp(_targetX - position.X, -step, step);
        _cube.Position = position;

        _colorTime -= elapsedSeconds;
        if (_colorTime <= 0f)
        {
            _cubeMaterial!.DiffuseColor = CubeColor;
        }

        _lampMaterial!.DiffuseColor = _player!.IsInputEnable ? LampInputOn : LampInputOff;
    }

    public override void PostDraw(CasaEngineGame game, GameTime gameTime)
    {
        var spriteBatch = game.Renderer2DComponent?.SpriteBatch;
        if (spriteBatch == null)
        {
            return;
        }

        var font = game.FontSystem.GetFont(20);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        font.DrawText(spriteBatch, _moveCount == 0 ? "No move yet" : "Last moves", new Vector2(10f, 10f), Color.White);
        for (int i = 0; i < HistoryLength && _history[i] != null; i++)
        {
            font.DrawText(spriteBatch, _history[i], new Vector2(10f, 38f + i * 24f), i == 0 ? Color.Yellow : Color.LightGray);
        }

        spriteBatch.End();
    }

    public override void Clean()
    {
        _game?.InputComponent.PlayerInputMappings.Clear();
        Array.Clear(_history);
        _moveCount = 0;
        _colorTime = 0f;
        _game = null;
        _player = null;
        _input = null;
        _cube = null;
        _cubeMaterial = null;
        _lampMaterial = null;
    }
}
