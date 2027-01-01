using System;
using System.Collections.Generic;
using System.Globalization;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Assets;
using CasaEngine.Framework.Audio;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Cutscenes;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Gameplay;
using CasaEngine.Framework.Input;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using Microsoft.Xna.Framework;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// Several dialogue boxes at once, placed on the screen, while the player walks and a clock runs (ADR-0569).
/// <list type="bullet">
///   <item>A cutscene opens two boxes: one counts down and waits for nobody, the other talks and waits for the player. It is data:
///   <c>Content/Cutscenes/placed_dialogue.cutscene</c>, which the cutscene editor opens and previews.</item>
///   <item>At its end, however it ends, this code opens a third box with a choice, by name, on <see cref="World.DialogueBoxes"/>.</item>
///   <item>The look of its answers is in <c>Content/Screens/placed-dialogue-box.xaml</c>, in a button named <c>btnChoice</c>; this code
///   chooses the answer marked at first and plays a sound when the mark moves (ADR-0613).</item>
///   <item>The clock belongs to the game: <see cref="Update"/> gives its value to the boxes, which only show it.</item>
/// </list>
/// Read <see cref="Update"/> first, then <see cref="OnCutsceneEnded"/>.
/// </summary>
public sealed class PlacedDialogueDemo : Demo
{
    // Content/Fonts/dialogue-pixel.fnt, in Content/AssetInfos.json: a cell of a glyph per design pixel.
    private static readonly Guid FontAssetId = new("c7ae2471-088a-4d5d-b7d7-e9f30ce82975");
    private const string FontFamily = "dialogue-pixel";

    // The markup of every box while this demo runs (ProjectSettings.DialogueScreenAsset), and the sound of the mark.
    private const string BoxScreenId = "e0c6a1c4-7f0b-4b7e-9f3d-5d3a1b8e6c27";
    private static readonly Guid MarkSoundAssetId = new("b41f0a6c-2d58-4a19-9f73-0c5e8a91d2b4");
    private const string CutsceneFileName = @"Cutscenes\placed_dialogue.cutscene";

    // The box of the cutscene that talks, and the one this code opens. The box of the clock never blocks the player.
    private const string TalkBox = "talk";
    private const string QuestionBox = "question";
    private const string ClockValue = "clock";

    // 960 x 672 is k = 3 of the design resolution, in which the boxes are placed.
    private const int VirtualWidth = 320;
    private const int VirtualHeight = 224;
    private const int WindowWidth = 960;
    private const int WindowHeight = 672;
    private const float StartSeconds = 60f;
    private const float AddedSeconds = 30f;
    private const float FieldHalfSize = 5f;

    private static readonly string[] Answers = { "Add 30 seconds", "I will manage" };
    private const int FirstMarkedAnswer = 1;

    // CASAENGINE_PLACED_DIALOGUE_SKIP=<seconds>: skips the cutscene at that time, as the key does, so that a capture without any input
    // shows the third box.
    private static readonly float? AutomationSkipSeconds = float.TryParse(
        Environment.GetEnvironmentVariable("CASAENGINE_PLACED_DIALOGUE_SKIP"), NumberStyles.Float, CultureInfo.InvariantCulture, out float skip) ? skip : null;

    private CasaEngineGame? _game;
    private World? _world;
    private Entity? _walker;
    private SkinnedMeshComponent? _walkerMesh;
    private CharacterControllerComponent? _character;
    private PlayerController? _player;
    private CutsceneAsset? _cutscene;
    private IDisposable? _fontHold;
    private AssetHandle<SoundAsset>? _markSound;
    private string? _previousDialogueScreen;
    private bool _isWalking;
    private bool _areBoxesBlocking;
    private float _secondsLeft;
    private float _elapsedSeconds;
    private VirtualResolutionSettings? _previousVirtualResolution;
    private DisplaySettings _previousDisplay;
    private bool _hasPreviousDisplay;

    public override string Title => "Placed dialogue boxes demo";

    public override string Description =>
        "Three dialogue boxes at their own places, two of them at once. A cutscene opens a box that counts down and a box that " +
        "talks; then a script opens a third one with a choice. The character walks under the arrows meanwhile, unless the " +
        "boxes block the player.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("walk", DemoInput.MoveLeft, DemoInput.MoveRight, DemoInput.MoveUp, DemoInput.MoveDown),
        new("Enter, Space or A", "show the whole line, go on, or pick the answer (the UI submit action)"),
        DemoControl.ForActions("block or free the player while a box talks", "PlacedDialogue.Block"),
        DemoControl.ForActions("skip the cutscene, or play it again", "PlacedDialogue.Skip"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The clock runs in both boxes: neither its box nor the line around it moves or types again.",
        "Enter goes on with the box that talks only; the clock waits for nobody.",
        "The question takes the arrows to move between its answers: the character stops until one is picked.",
        "Its second answer is marked first, with a square and a lighter background; a sound plays when the mark moves, not when it appears.",
        "Skipping the cutscene closes its two boxes at once, and the question opens.",
    };

    public override string DocumentationPath => "docs/engine/dialogue-choices-and-bitmap-fonts.md";

    /// <summary>A world in the layered mode at the design resolution (ADR-0333): 3D at the native resolution, a whole factor.</summary>
    public override World CreateWorld(CasaEngineGame game)
        => new()
        {
            VirtualResolution = new VirtualResolutionSettings
            {
                Width = VirtualWidth,
                Height = VirtualHeight,
                Mode = VirtualResolutionMode.LayeredIntegerFit,
            },
        };

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        _world = game.GameManager.CurrentWorld;
        UseDesignResolution(game);

        var ground = new Entity { Name = "Ground" };
        var groundMesh = new StaticModelComponent { StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(14f, 1f, 14f)) };
        ground.RootComponent = groundMesh;
        groundMesh.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
        groundMesh.StaticModel.Meshes[0].Material = new LitDiffuseMaterial
        {
            DiffuseColor = new Color(150, 175, 185),
            SpecularColor = Vector3.Zero,
        };
        groundMesh.LocalPosition = new Vector3(0f, -0.5f, 0f);
        _world.AddEntity(ground);

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(SoldierLocomotionModelFactory.Create(game));
        _walkerMesh = new SkinnedMeshComponent { SkinnedMesh = skinnedMesh, CastShadows = false, ReceiveShadows = false };
        _walkerMesh.PlayAnimation(SoldierLocomotionModelFactory.IdleClipName);
        _walkerMesh.LocalPosition = new Vector3(0f, 0.02f, 0f);
        _walker = new Entity { Name = "Walker", RootComponent = _walkerMesh };

        // No ground collider in this scene: no gravity and no ground snapping, the character slides on its plane.
        _character = new CharacterControllerComponent
        {
            Settings = new CharacterControllerSettings { MaxHorizontalSpeed = 1.6f, Acceleration = 20f, Deceleration = 25f, Gravity = 0f, GroundSnapDistance = 0f },
        };
        _walker.AddComponent(_character);
        _world.AddEntity(_walker);

        // The player, in the world: it gets its input and its view, so a box of that view can block it.
        _player = new PlayerController { Player = new LocalPlayer { ControllerId = PlayerIndex.One } };
        _world.AddPlayerController(_player);
        _player.Possess(_walker);

        AssetInfo cutscene = AssetCatalog.GetByFileName(CutsceneFileName)
            ?? throw new InvalidOperationException($"'{CutsceneFileName}' is missing from AssetInfos.json.");
        _cutscene = game.AssetContentManager.LoadCopy<CutsceneAsset>(cutscene.Id);
        _world.CutsceneDirector.Ended += OnCutsceneEnded;
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 5.5f, 10f), new Vector3(0f, 0.8f, 0f));
        if (_game == null || _world == null)
        {
            return;
        }

        // What the boxes of this world have when nobody says otherwise, those of the cutscene included.
        _fontHold = _game.UIFonts.Acquire(FontAssetId);
        _markSound = _game.AssetContentManager.Acquire<SoundAsset>(MarkSoundAssetId);
        _previousDialogueScreen = _game.RuntimeContext.ProjectSettings.DialogueScreenAsset;
        _game.RuntimeContext.ProjectSettings.DialogueScreenAsset = BoxScreenId;
        _world.DialogueBoxes.DefaultOptions = new DialogueBoxOptions
        {
            FontFamily = FontFamily,
            CharactersPerSecond = 30f,
            OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 0.2, Scale = 0.6f, Opacity = 0f, Easing = "CubicOut" },
            CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 0.15, Scale = 0.8f, Opacity = 0f, Easing = "CubicIn" },
        };

        PlayCutscene();
    }

    public override void Update(GameTime gameTime)
    {
        if (_game == null || _world == null)
        {
            return;
        }

        float seconds = (float)gameTime.ElapsedGameTime.TotalSeconds;

        // 1. The clock is the game's: the boxes that name it show the value it has now.
        _secondsLeft = Math.Max(0f, _secondsLeft - seconds);
        _world.DialogueBoxes.Values.Set(ClockValue, _secondsLeft);

        // 2. The commands of the demo. They do not go through the input of the player, so they work while a box blocks it.
        if (DemoInput.WasPressed(_game, "PlacedDialogue.Block"))
        {
            _areBoxesBlocking = !_areBoxesBlocking;
        }

        bool isSkipDue = AutomationSkipSeconds is { } skipSeconds && _elapsedSeconds < skipSeconds && _elapsedSeconds + seconds >= skipSeconds;
        _elapsedSeconds += seconds;
        if (isSkipDue || DemoInput.WasPressed(_game, "PlacedDialogue.Skip"))
        {
            SkipOrReplay();
        }

        // 3. Each box says whether the player is blocked while it is open.
        SetBlocking(TalkBox);
        SetBlocking(QuestionBox);

        // 4. The player walks when nothing blocks it.
        Walk();
    }

    public override void OnScreenResized(CasaEngineGame game, int width, int height)
    {
        game.GameManager.ViewManager.ApplyBackBufferLayout(width, height);
    }

    public override void Clean()
    {
        if (_world != null)
        {
            // First: the end of the cutscene would open the question again.
            _world.CutsceneDirector.Ended -= OnCutsceneEnded;
            _world.CutsceneDirector.Stop();
            _world.DialogueBoxes.Close(QuestionBox);
            if (_player != null)
            {
                _world.RemovePlayerController(_player);
            }
        }

        _fontHold?.Dispose();
        _markSound?.Dispose();
        if (_game != null)
        {
            if (_previousDialogueScreen != null)
            {
                _game.RuntimeContext.ProjectSettings.DialogueScreenAsset = _previousDialogueScreen;
            }

            RestoreDisplay(_game);
        }

        _fontHold = null;
        _markSound = null;
        _previousDialogueScreen = null;
        _cutscene = null;
        _player = null;
        _character = null;
        _walkerMesh = null;
        _walker = null;
        _world = null;
        _game = null;
        _isWalking = false;
        _areBoxesBlocking = false;
        _elapsedSeconds = 0f;
    }

    private void PlayCutscene()
    {
        _secondsLeft = StartSeconds;
        _world!.DialogueBoxes.Values.Set(ClockValue, _secondsLeft);
        _world.DialogueBoxes.Close(QuestionBox);
        _world.CutsceneDirector.Play(_cutscene!);
    }

    private void SkipOrReplay()
    {
        if (_world!.CutsceneDirector.IsPlaying)
        {
            // Closes the boxes the cutscene opened, and those only, then raises Ended.
            _world.CutsceneDirector.Stop();
        }
        else
        {
            PlayCutscene();
        }
    }

    /// <summary>The cutscene is over, read to its end or skipped: a script opens its own box, by its name.</summary>
    private void OnCutsceneEnded(object? sender, CutsceneEndedEventArgs e)
    {
        DialogueScreen? box = _world!.DialogueBoxes.Show(
            QuestionBox,
            "Guide: [value=clock format=time/] left. Do you need more time?",
            new DialogueBoxOptions { Placement = new Rectangle(70, 57, 180, 116) });
        if (box == null)
        {
            return;
        }

        box.Presenter.ShowChoices(Answers, FirstMarkedAnswer);
        box.Presenter.ChoiceSelected += OnAnswered;
        box.MarkedChoiceChanged += OnMarkMoved;
    }

    /// <summary>The player moved the mark to another answer. Nothing is told when the question opens.</summary>
    private void OnMarkMoved(object? sender, DialogueMarkedChoiceChangedEventArgs e)
    {
        if (_game?.AudioSystemComponent?.Service is { } audio && _markSound is { } sound)
        {
            audio.PlaySound(sound.Asset, _world);
        }
    }

    private void OnAnswered(object? sender, DialogueChoiceSelectedEventArgs e)
    {
        bool isTimeAdded = e.SelectedIndex == 0;
        if (isTimeAdded)
        {
            _secondsLeft += AddedSeconds;
        }

        // The next line, in the same box. Submit closes it.
        _world?.DialogueBoxes.Show(QuestionBox, isTimeAdded ? "Guide: Here you are. Tab or X plays the scene again." : "Guide: As you like. Tab or X plays the scene again.");
    }

    private void SetBlocking(string box)
    {
        if (_world!.DialogueBoxes.Find(box) is { } screen)
        {
            screen.BlocksPlayer = _areBoxesBlocking;
        }
    }

    // The input of the player is the gate: a box that blocks the player closes both devices, and the answers of a box take the keyboard.
    private void Walk()
    {
        if (_character == null || _walkerMesh == null || _player?.Input is not { } input)
        {
            return;
        }

        Vector2 intent = Vector2.Zero;
        bool isKeyboardOpen = input.IsKeyboardAvailable;
        if (isKeyboardOpen || (input.IsGamePadAvailable && input.IsGamePadConnected))
        {
            intent.X = Axis(isKeyboardOpen, DemoInput.MoveLeft, DemoInput.MoveRight);
            intent.Y = Axis(isKeyboardOpen, DemoInput.MoveDown, DemoInput.MoveUp);
        }

        // Inside the ground.
        Vector3 position = _walkerMesh.Position;
        intent.X = StayInside(position.X, intent.X);
        intent.Y = -StayInside(position.Z, -intent.Y);
        _character.SetMoveIntent(intent);

        bool isWalking = intent != Vector2.Zero;
        if (isWalking)
        {
            // The model faces -Z, where Y of the intent goes.
            _walkerMesh.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, MathF.Atan2(-intent.X, intent.Y));
        }

        if (isWalking != _isWalking)
        {
            _isWalking = isWalking;
            _walkerMesh.PlayAnimation(isWalking ? SoldierLocomotionModelFactory.WalkClipName : SoldierLocomotionModelFactory.IdleClipName);
        }
    }

    private float Axis(bool isKeyboardOpen, string negative, string positive)
        => (IsDown(isKeyboardOpen, positive) ? 1f : 0f) - (IsDown(isKeyboardOpen, negative) ? 1f : 0f);

    private bool IsDown(bool isKeyboardOpen, string action)
        => isKeyboardOpen ? DemoInput.IsDown(_game!, action) : DemoInput.IsButtonDown(_game!, action);

    private static float StayInside(float position, float direction)
        => (position > FieldHalfSize && direction > 0f) || (position < -FieldHalfSize && direction < 0f) ? 0f : direction;

    // The demos have no virtual resolution; this one takes ScaleUI from the project, which the world's block composes with (ADR-0087).
    // Put back in Clean, with the window size.
    private void UseDesignResolution(CasaEngineGame game)
    {
        _previousVirtualResolution = game.RuntimeContext.ProjectSettings.VirtualResolution;
        game.RuntimeContext.ProjectSettings.VirtualResolution = new VirtualResolutionSettings { Width = VirtualWidth, Height = VirtualHeight, ScaleUI = true };
        _previousDisplay = game.GetDisplaySettings();
        _hasPreviousDisplay = true;
        game.ApplyDisplaySettings(new DisplaySettings(WindowWidth, WindowHeight, false, _previousDisplay.IsVSyncEnabled), persistToProjectSettings: false);
    }

    private void RestoreDisplay(CasaEngineGame game)
    {
        game.RuntimeContext.ProjectSettings.VirtualResolution = _previousVirtualResolution;
        _previousVirtualResolution = null;
        if (!_hasPreviousDisplay)
        {
            return;
        }

        _hasPreviousDisplay = false;
        DisplaySettings current = game.GetDisplaySettings();
        if (current.Width != _previousDisplay.Width || current.Height != _previousDisplay.Height)
        {
            game.ApplyDisplaySettings(_previousDisplay, persistToProjectSettings: false);
        }
    }
}
