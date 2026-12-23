using System;
using System.Collections.Generic;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A dialogue bubble anchored above a walking character (ADR-0391 to ADR-0395): the box follows the character's head on
/// screen with a tail, types its line in a bitmap font at a speed in characters per second, slows down and pauses where
/// the line's markup says so, opens and closes with an animation, and a menu written in code declares a vertical
/// navigation, suspended while it fades in.
/// </summary>
public sealed class WorldDialogueDemo : Demo
{
    // Content/Fonts/dialogue-block.fnt, in Content/AssetInfos.json.
    private static readonly Guid FontAssetId = new("b68d658b-e747-442d-a269-320e654bef4e");
    private const string FontFamily = "dialogue-block";
    private const float WalkSpeed = 1.2f;
    private const float WalkHalfLength = 4f;

    private static readonly string[] Lines =
    {
        "Hello! I am walking, and this bubble follows me.",
        "I can talk [speed=6]very slowly[/speed], [pause=1/]wait a little, and go on at my usual speed.",
        "Press the key once to show the whole line at once, again to go on. The next one closes the bubble.",
    };

    private CasaEngineGame? _game;
    private Entity? _walker;
    private SkinnedMeshComponent? _walkerMesh;
    private float _walkX;
    private float _walkDirection = 1f;
    private IDisposable? _fontHold;
    private DialogueService? _service;
    private DialogueScreen? _bubble;
    private WorldDialogueMenuScreen? _menu;
    private bool _isBubbleShown;
    private bool _isMenuShown;
    private int _lineIndex;
    private bool _wasAdvanceDown;

    public override string Title => "World-Anchored Dialogue Demo";

    public override string Description =>
        "A dialogue bubble above a walking character: it follows him on screen with a tail, types its line in a bitmap " +
        "font, slows down and pauses where the line says so, and opens and closes with an animation. A menu written in " +
        "code navigates vertically and waits while it fades in.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        DemoControl.ForActions("show the whole line, go on, close or open the bubble (menu closed)", "WorldDialogue.Advance"),
        DemoControl.ForActions("open or close the menu written in code (bubble closed)", "WorldDialogue.Menu"),
        new("Mouse", "press the menu's buttons: nothing happens while it fades in"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The bubble stays above the character's head while he walks, and inside the screen.",
        "The second line slows down on two words, then waits one second.",
        "While the bubble or the menu opens, a click does nothing.",
    };

    public override string DocumentationPath => "docs/engine/dialogue-choices-and-bitmap-fonts.md";

    public override void Initialize(CasaEngineGame game)
    {
        _game = game;
        var world = game.GameManager.CurrentWorld;

        var ground = new Entity { Name = "Ground" };
        var groundMesh = new StaticModelComponent();
        ground.RootComponent = groundMesh;
        groundMesh.StaticModel = StaticModel.CreateFromPrimitive(new BoxPrimitive(20, 1, 20));
        groundMesh.StaticModel.Meshes[0].Initialize(game.GraphicsDevice);
        groundMesh.StaticModel.Meshes[0].Material = new LitDiffuseMaterial
        {
            DiffuseColor = new Color(170, 185, 150),
            SpecularColor = Vector3.Zero,
        };
        groundMesh.LocalPosition = new Vector3(0, -0.5f, 0);
        world.AddEntity(ground);

        var skinnedMesh = new SkinnedMesh();
        skinnedMesh.SetRiggedModel(SoldierLocomotionModelFactory.Create(game));
        _walkerMesh = new SkinnedMeshComponent
        {
            SkinnedMesh = skinnedMesh,
            CastShadows = false,
            ReceiveShadows = false,
        };
        _walkerMesh.PlayAnimation(SoldierLocomotionModelFactory.WalkClipName);
        _walker = new Entity { Name = "Walker", RootComponent = _walkerMesh };
        world.AddEntity(_walker);
        PlaceWalker();
    }

    public override void InitializeCamera(CameraComponent camera)
    {
        DemoCameraFraming.Frame(camera, new Vector3(0f, 3.5f, 9f), new Vector3(0f, 1.2f, 0f));

        var view = GetUIView();
        if (_game == null || _walker == null || view == null)
        {
            return;
        }

        // The bitmap font is held while the demo runs: every UI text engine gets it under its family name.
        _fontHold = _game.UIFonts.Acquire(FontAssetId);

        _service = new DialogueService();
        _bubble = new DialogueScreen(_service, OnBubbleClosed, FontFamily)
        {
            ShowCloseButton = false,
            CharactersPerSecond = 24f,
            // No camera: the bubble projects with the camera of the view that shows it.
            Anchor = DialogueAnchor.OnEntity(_walker, new Vector3(0f, 2.1f, 0f)),
            TailSide = DialogueTailSide.Left,
            Pivot = new Vector2(0.08f, 1f),
            MinWidth = 200,
            MaxWidth = 460,
            OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 0.35, Scale = 0.2f, Opacity = 0f, Easing = "BackOut" },
            CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 0.25, Scale = 0.6f, Opacity = 0f, Easing = "CubicIn" },
        };
        _menu = new WorldDialogueMenuScreen(CloseMenu);

        OpenBubble();
    }

    public override void Update(GameTime gameTime)
    {
        Walk((float)gameTime.ElapsedGameTime.TotalSeconds);

        // Read from the devices: while the modal bubble is open, the engine hands the keyboard to it alone, and the bubble
        // has no input of its own (the game decides when to skip or go on).
        bool isAdvanceDown = _game != null && _game.IsActive
            && DemoInput.IsBoundDown(_game, "WorldDialogue.Advance", Keyboard.GetState(), GamePad.GetState(PlayerIndex.One));
        if (isAdvanceDown && !_wasAdvanceDown)
        {
            Advance();
        }

        _wasAdvanceDown = isAdvanceDown;

        if (DemoInput.WasPressed(_game, "WorldDialogue.Menu") && !_isBubbleShown && _menu != null)
        {
            if (_isMenuShown)
            {
                CloseMenu();
            }
            else
            {
                GetUIView()?.PushScreen(_menu);
                _isMenuShown = true;
            }
        }
    }

    public override void OnScreenResized(CasaEngineGame game, int width, int height)
    {
        game.GameManager.ViewManager.ApplyBackBufferLayout(width, height);
    }

    public override void Clean()
    {
        var view = GetUIView();
        if (view != null)
        {
            if (_bubble != null)
            {
                view.RemoveScreen(_bubble);
            }

            if (_menu != null)
            {
                view.RemoveScreen(_menu);
            }
        }

        _bubble?.Dispose();
        _menu?.Dispose();
        _fontHold?.Dispose();
        _bubble = null;
        _menu = null;
        _fontHold = null;
        _service = null;
        _walker = null;
        _walkerMesh = null;
        _game = null;
        _isBubbleShown = false;
        _isMenuShown = false;
    }

    // Space: shows the whole line while it is typed, goes on to the next line, closes the bubble after the last one, or
    // opens it again. Nothing while the menu is open: Space presses its focused button.
    private void Advance()
    {
        if (_bubble == null || _service == null || _isMenuShown)
        {
            return;
        }

        if (!_isBubbleShown)
        {
            OpenBubble();
            return;
        }

        if (_bubble.IsOpening || _bubble.IsClosing)
        {
            return;
        }

        if (_bubble.IsRevealing)
        {
            _bubble.CompleteReveal();
            return;
        }

        _lineIndex++;
        if (_lineIndex < Lines.Length)
        {
            _service.ShowLine(YarnLineTextParser.Parse(Lines[_lineIndex]));
            return;
        }

        _bubble.Close();
    }

    private void OpenBubble()
    {
        if (_bubble == null || _service == null)
        {
            return;
        }

        _lineIndex = 0;
        _service.ShowLine(YarnLineTextParser.Parse(Lines[0]));
        GetUIView()?.PushScreen(_bubble);
        _isBubbleShown = true;
    }

    // The bubble asks to close at the end of its closing animation.
    private void OnBubbleClosed()
    {
        _service?.Close();
        if (_bubble != null)
        {
            GetUIView()?.RemoveScreen(_bubble);
        }

        _isBubbleShown = false;
    }

    private void CloseMenu()
    {
        if (_menu != null)
        {
            GetUIView()?.RemoveScreen(_menu);
        }

        _isMenuShown = false;
    }

    // Back and forth along X; the model faces -Z, so it is turned a quarter round Y towards where it walks.
    private void Walk(float seconds)
    {
        _walkX += _walkDirection * WalkSpeed * seconds;
        if (_walkX > WalkHalfLength || _walkX < -WalkHalfLength)
        {
            _walkX = Math.Clamp(_walkX, -WalkHalfLength, WalkHalfLength);
            _walkDirection = -_walkDirection;
        }

        PlaceWalker();
    }

    private void PlaceWalker()
    {
        if (_walkerMesh == null)
        {
            return;
        }

        _walkerMesh.LocalPosition = new Vector3(_walkX, 0.02f, 0f);
        _walkerMesh.LocalOrientation = Quaternion.CreateFromAxisAngle(Vector3.Up, -_walkDirection * MathHelper.PiOver2);
    }

    private IUIViewRuntime? GetUIView()
        => _game?.GameManager.ViewManager.GetActiveUIView();
}
