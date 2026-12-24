using System;
using System.Collections.Generic;
using CasaEngine.Engine.Primitives.ThreeD;
using CasaEngine.Framework.Application;
using CasaEngine.Framework.Configuration.Project;
using CasaEngine.Framework.Dialogue.Runtime;
using CasaEngine.Framework.Dialogue.UI;
using CasaEngine.Framework.Dialogue.Yarn;
using CasaEngine.Framework.Rendering.Models;
using CasaEngine.Framework.Scene.Entities;
using CasaEngine.Framework.Scene.Entities.Components;
using CasaEngine.Framework.Scene.World;
using CasaEngine.Framework.UI;
using Microsoft.Xna.Framework;

namespace CasaEngine.Demos.Demos;

/// <summary>
/// A dialogue bubble anchored above a walking character (ADR-0391 to ADR-0394 and ADR-0414): the box follows the character's head on
/// screen with a tail, types its line in a bitmap font at a speed in characters per second, slows down and pauses where
/// the line's markup says so, opens and closes with an animation, and a menu written in code declares a vertical
/// navigation, suspended while it fades in.
/// <para/>
/// The world is drawn at a design resolution of 320 x 224 in the layered mode (ADR-0333), with <c>ScaleUI</c>: the bubble
/// follows the whole factor of the view (ADR-0411), and goes on with the UI submit action of the demos' UI input mapping
/// (ADR-0410), so the demo reads no device for it.
/// </summary>
public sealed class WorldDialogueDemo : Demo
{
    // Content/Fonts/dialogue-pixel.fnt, in Content/AssetInfos.json: a cell of a glyph per design pixel.
    private static readonly Guid FontAssetId = new("c7ae2471-088a-4d5d-b7d7-e9f30ce82975");
    private const string FontFamily = "dialogue-pixel";

    // 960 x 672 is k = 3 of the design resolution. Resizing the window changes k (1280 x 896 is k = 4).
    private const int VirtualWidth = 320;
    private const int VirtualHeight = 224;
    private const int WindowWidth = 960;
    private const int WindowHeight = 672;
    private const float WalkSpeed = 1.2f;
    private const float WalkHalfLength = 4f;

    private static readonly string[] Lines =
    {
        "Hello! I am walking, and this bubble follows me.",
        "I can talk [speed=6]very slowly[/speed], [pause=1/]wait a little, and go on at my usual speed.",
        "Press Enter or Space once to show the whole line at once, again to go on. The next press closes the bubble.",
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
    private VirtualResolutionSettings? _previousVirtualResolution;
    private DisplaySettings _previousDisplay;
    private bool _hasPreviousDisplay;

    public override string Title => "World-Anchored Dialogue Demo";

    public override string Description =>
        "A dialogue bubble above a walking character, in a pixel world of 320 x 224 drawn at a whole factor: the bubble " +
        "follows him on screen with a tail at the same factor, types its line in a bitmap font, slows down and pauses where " +
        "the line says so, opens and closes with an animation, and goes on with the UI submit action. A menu written in " +
        "code navigates vertically, waits while it fades in, and closes on the UI cancel action.";

    public override IReadOnlyList<DemoControl> Controls { get; } = new DemoControl[]
    {
        new("Enter, Space or A", "show the whole line, go on, or close the bubble (the UI submit action)"),
        DemoControl.ForActions("open the bubble again (bubble and menu closed)", "WorldDialogue.Advance"),
        DemoControl.ForActions("open or close the menu written in code (bubble closed)", "WorldDialogue.Menu"),
        new("B (gamepad)", "close the menu written in code (the UI cancel action); Escape and Back are also the UI cancel action, but leave the demo as well"),
        new("Mouse", "press the menu's buttons: nothing happens while it fades in"),
    };

    public override IReadOnlyList<string> Highlights { get; } = new[]
    {
        "The bubble stays above the character's head while he walks, and inside the screen.",
        "The bubble is drawn at the factor of the scene; resize the window and both follow.",
        "The second line slows down on two words, then waits one second.",
        "While the bubble or the menu opens, a click does nothing.",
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
        var world = game.GameManager.CurrentWorld;

        // The demos have no virtual resolution; this one takes ScaleUI from the project, which the world's block composes with
        // (ADR-0087). Put back in Clean, with the window size.
        _previousVirtualResolution = game.RuntimeContext.ProjectSettings.VirtualResolution;
        game.RuntimeContext.ProjectSettings.VirtualResolution = new VirtualResolutionSettings
        {
            Width = VirtualWidth,
            Height = VirtualHeight,
            ScaleUI = true,
        };
        _previousDisplay = game.GetDisplaySettings();
        _hasPreviousDisplay = true;
        game.ApplyDisplaySettings(
            new DisplaySettings(WindowWidth, WindowHeight, false, _previousDisplay.IsVSyncEnabled),
            persistToProjectSettings: false);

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
        // The character low in the frame: the bubble, at the factor of the view, needs the room above his head.
        DemoCameraFraming.Frame(camera, new Vector3(0f, 3.4f, 10f), new Vector3(0f, 2.6f, 0f));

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
            // Pixels of the box, design pixels here: drawn at the factor of the view.
            MinWidth = 80,
            MaxWidth = 170,
            OpenAnimation = new DialogueWindowAnimation { DurationSeconds = 0.35, Scale = 0.2f, Opacity = 0f, Easing = "BackOut" },
            CloseAnimation = new DialogueWindowAnimation { DurationSeconds = 0.25, Scale = 0.6f, Opacity = 0f, Easing = "CubicIn" },
        };
        _bubble.ContinueRequested += OnContinueRequested;
        _menu = new WorldDialogueMenuScreen(CloseMenu);

        OpenBubble();
    }

    public override void Update(GameTime gameTime)
    {
        Walk((float)gameTime.ElapsedGameTime.TotalSeconds);

        // While the modal bubble is open the game reads no key: the bubble goes on with the UI submit action itself (ADR-0410)
        // and asks for what follows (OnContinueRequested). Closed, the gameplay action opens it again.
        if (!_isBubbleShown && !_isMenuShown && DemoInput.WasPressed(_game, "WorldDialogue.Advance"))
        {
            OpenBubble();
        }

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

        if (_bubble != null)
        {
            _bubble.ContinueRequested -= OnContinueRequested;
        }

        _bubble?.Dispose();
        _menu?.Dispose();
        _fontHold?.Dispose();
        if (_game != null)
        {
            RestoreDisplay(_game);
        }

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

    /// <summary>Puts back the project's virtual resolution and the window size this demo changed.</summary>
    private void RestoreDisplay(CasaEngineGame game)
    {
        game.RuntimeContext.ProjectSettings.VirtualResolution = _previousVirtualResolution;
        _previousVirtualResolution = null;
        if (!_hasPreviousDisplay)
        {
            return;
        }

        _hasPreviousDisplay = false;
        var current = game.GetDisplaySettings();
        if (current.Width != _previousDisplay.Width || current.Height != _previousDisplay.Height)
        {
            game.ApplyDisplaySettings(_previousDisplay, persistToProjectSettings: false);
        }
    }

    // The bubble asks for what follows a whole line (ADR-0410): the next line, or the end of the bubble after the last one.
    private void OnContinueRequested(object? sender, EventArgs e)
    {
        if (_bubble == null || _service == null)
        {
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
